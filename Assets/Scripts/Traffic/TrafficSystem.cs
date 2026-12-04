using System.Collections.Generic;
using ServisMap.Levels;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// NPC trafik yöneticisi (sadece Görev haritası / City sahnesinde).
///
/// Akış:  SceneLoader → TrafficSystem.Begin(level)  →  yol ağı (TrafficGraph) kurulur  →  araçlar doğar
///        → oyun boyunca uzak / sıkışmış araçlar oyuncunun yakınına taşınır  →  TrafficSystem.End() (menüye dönüş / yeniden başlatma).
///
/// Genişletme:
///  * Yeni araç:  prefabı  Assets/Resources/Traffic/Cars  klasörüne at (Collider'ı yoksa otomatik eklenir).
///  * Yeni rota:  sahnede TrafficRoute bileşeni (ServisMap ▸ Traffic ▸ Create Route).
///  * Ayarlar:    Assets/Resources/Traffic/TrafficSettings.asset (araç sayıları, hızlar, şerit, mesafeler).
/// </summary>
public class TrafficSystem : MonoBehaviour
{
    public static TrafficSystem I { get; private set; }

    public TrafficGraph Graph { get { return graph; } }
    public int VehicleCount { get { return vehicles.Count; } }

    TrafficGraph graph;
    TrafficSettings st;
    GameObject[] prefabs;
    readonly List<TrafficVehicle> vehicles = new List<TrafficVehicle>();
    System.Random rng;
    float nextRecycle;
    int targetCount;

    // ---- NPC katmanı: yalnızca NPC-NPC fiziksel çarpışması kapatılır (oyuncu, yol ve çevre ile çarpışma aynen sürer)
    public const int NpcLayer = 31;
    bool npcLayerOn, ignoreSet, prevIgnore;

    // ---- kamera görünürlüğü (kare başına bir kez frustum hesaplanır)
    readonly Plane[] frustum = new Plane[6];
    Camera frustumCam;
    int frustumFrame = -1;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    int devRecycled, devRecycledTerminal, devDeferredSeen, devOccluded, devSpawnFail;
#endif

    // ---- oyuncu / rota merkezli doğma verisi (level başına)
    struct Sample { public Vector3 pos; public int a, b; public float t, routeDist, routeS, stopDist; }
    readonly List<Sample> samples = new List<Sample>();
    Vector3[] route; float[] routeCum; float routeLen;
    Vector3[] stopPos;
    float playerS;                       // oyuncunun rota üzerindeki ilerlemesi (m)
    Vector3 playerFwd = Vector3.forward;
    readonly List<int> cand = new List<int>();
    readonly List<float> candW = new List<float>();

    // yol ağı sahne başına bir kez kurulur (level'ler arası aynı harita)
    static TrafficGraph cachedGraph;
    static string cachedScene = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; cachedGraph = null; cachedScene = null; IntersectionController.ResetStatics(); }

    public float Rng() { return (float)rng.NextDouble(); }

    // ================================================================== trafik ışıkları: sensörlü, uyarlanabilir (bkz. IntersectionController)
    // Her kavşağın kendi denetleyicisi vardır (ortak zamanlayıcı yok). Eski sabit 6-1-6-1 döngü ve konum tabanlı doluluk (TickLights/CountOcc/MaxClearHold)
    // kaldırıldı: yerine sensörlerle kayıt edilen doluluk, gap-out / min / max yeşil ve sarı + hepsi-kırmızı geçişi var.
    public static bool LightsEnabled = true;
    public const float StopLine = 12f;                  // araç merkezinin kavşak düğümünden durma mesafesi (m); araç burnu kutunun dışında kalır
    public const float BoxRadius = 9f;                  // bu mesafenin içi "kavşağın içi" sayılır (durma çizgisini geçmiş araç durmaz, çıkar)
    public const float EntryCenter = StopLine - 3f;     // araç merkezi bu mesafeden içeri girince "kavşağa girdi" sayılır (araçtaki "inside" eşiğiyle aynı)

    IntersectionController[] ctls;
    readonly List<IntersectionController> ctlList = new List<IntersectionController>();
    Transform sensorRoot;

    /// <summary>Tüm NPC araçlar (salt okunur kullanım).</summary>
    public IList<TrafficVehicle> Vehicles { get { return vehicles; } }
    public Vector3 PlayerPosition() { return PlayerPos(); }

    /// <summary>Kavşak = 3+ komşulu düğüm. Eksen: kollardan z eksenine en yakın olanı "dikey" ana eksen; ona ±45° içindeki kollar dikey, kalanlar yatay.
    /// Her eksende en az 2 kol (karşılıklı geçiş) yoksa kavşak ışıksız bırakılır (T'nin sapı düz devam edemez; çakışan trafik yok).</summary>
    void BuildLights()
    {
        ctls = new IntersectionController[graph.nodes.Count];
        ctlList.Clear();
        var rootGo = new GameObject("IntersectionSensors");
        rootGo.transform.SetParent(transform, false);
        sensorRoot = rootGo.transform;
        int total = 0, sensors = 0;
        var dirs = new List<Vector3>();
        for (int n = 0; n < graph.nodes.Count; n++)
        {
            var nd = graph.nodes[n];
            if (nd.nbr.Count < 3) continue;
            total++;
            dirs.Clear();
            Vector3 axis = Vector3.forward; float bestZ = -1f;
            for (int k = 0; k < nd.nbr.Count; k++)
            {
                Vector3 d = Flat(graph.nodes[nd.nbr[k]].pos - nd.pos);
                if (d.sqrMagnitude < 0.01f) continue;
                d.Normalize();
                dirs.Add(d);
                if (Mathf.Abs(d.z) > bestZ + 1e-4f) { bestZ = Mathf.Abs(d.z); axis = d; }
            }
            int vArms = 0, hArms = 0;
            for (int k = 0; k < dirs.Count; k++) { if (OnAxis(axis, dirs[k])) vArms++; else hArms++; }
            if (vArms < 2 || hArms < 2) continue;          // belirsiz / geçişsiz: ışık yok (güvenli)
            var c = new IntersectionController(this, st, n, nd.pos, axis, dirs, sensorRoot);
            ctls[n] = c; ctlList.Add(c); sensors += c.SensorCount;
        }
        Debug.Log("[IntersectionSensor] sensörlü uyarlanabilir ışık: " + ctlList.Count + " ışıklı kavşak / " + total + " kavşak, " + sensors + " sensör (min " + st.minGreen.ToString("F0") +
                  " s, max " + st.maxGreen.ToString("F0") + " s, gap-out " + st.gapOut.ToString("F1") + " s, sarı " + st.yellowTime.ToString("F1") + " s, allRed >= " + st.allRedMin.ToString("F1") + " s).");
    }

    public static bool OnAxis(Vector3 axis, Vector3 dir) { return Mathf.Abs(Vector3.Dot(axis, dir)) >= 0.7071f; }

    public bool IsControlled(int node)
    {
        return LightsEnabled && ctls != null && node >= 0 && node < ctls.Length && ctls[node] != null;
    }

    /// <summary>node'a <paramref name="dir"/> (hareket yönü, düz, normalize) ile gelen araç için ışık kırmızı mı? (sarı da "dur" sayılır; duramayan araç mevcut committed mantığıyla geçer)</summary>
    public bool LightRed(int node, Vector3 dir)
    {
        if (!IsControlled(node)) return false;
        var c = ctls[node];
        return !c.IsGreenFor(OnAxis(c.Axis, dir) ? 0 : 1);
    }

    /// <summary>Eski çağrı noktası: yeni denetleyiciye yönlenir.</summary>
    public bool SignalRed(int node, Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return false;
        return LightRed(node, dir.normalized);
    }

    void TickLights(float dt)
    {
        if (!LightsEnabled) return;
        for (int i = 0; i < ctlList.Count; i++) ctlList[i].Tick(dt);
    }

    /// <summary>Araç (yeniden) doğduktan sonra: kavşak kutusunun içine düştüyse giriş sensörü olayı üretmeyeceği için doğrudan kaydedilir.</summary>
    void NotifyPlaced(TrafficVehicle v)
    {
        if (ctls == null || v == null) return;
        int a = v.FromNode, b = v.ToNode;
        if (a >= 0 && a < ctls.Length && ctls[a] != null) ctls[a].RegisterIfInside(v);
        if (b != a && b >= 0 && b < ctls.Length && ctls[b] != null) ctls[b].RegisterIfInside(v);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Kavşağın durum özeti (teşhis).</summary>
    public string DiagNode(int n)
    {
        if (ctls == null || n < 0 || n >= ctls.Length || ctls[n] == null) return "ışıksız";
        return ctls[n].Describe();
    }
#endif

    // ------------------------------------------------------------------ yaşam döngüsü
    /// <summary>Görev başlarken çağrılır. Görev haritasında değilse hiçbir şey yapmaz.</summary>
    public static void Begin(int level)
    {
        End();
        if (!SceneRouter.InMissionScene) return;
        var go = new GameObject("TrafficSystem");
        I = go.AddComponent<TrafficSystem>();
        try { I.Setup(level); }
        catch (System.Exception e) { Debug.LogWarning("TrafficSystem kurulamadı: " + e.Message + "\n" + e.StackTrace); }
    }

    /// <summary>Tüm NPC araçları ve yöneticiyi siler.</summary>
    public static void End()
    {
        if (I != null)
        {
            var go = I.gameObject;
            I = null;
            if (go != null) Object.DestroyImmediate(go);
        }
    }

    void Setup(int level)
    {
        st = TrafficSettings.Get();
        rng = new System.Random(level * 7919 + 13);
        SetupNpcLayer();
        prefabs = Resources.LoadAll<GameObject>("Traffic/Cars");
        if (prefabs == null || prefabs.Length == 0)
        {
            Debug.LogWarning("TrafficSystem: Assets/Resources/Traffic/Cars klasöründe araç prefabı yok.");
            return;
        }

        string sceneHandle = SceneManager.GetActiveScene().name;
        if (cachedGraph == null || cachedScene != sceneHandle)
        {
            cachedGraph = TrafficGraph.Build(CollectPaths(), st);
            cachedScene = sceneHandle;
            Debug.Log("[Traffic] yol ağı: " + cachedGraph.nodes.Count + " düğüm, " + cachedGraph.totalLength.ToString("F0") + " m yol");
        }
        graph = cachedGraph;
        if (!graph.Valid) { Debug.LogWarning("TrafficSystem: yol ağı kurulamadı (level rotaları bulunamadı?)."); return; }

        levelNo = level;
        var d = Missions.Get(level);
        targetCount = st.CountFor(d != null ? d.traffic : TrafficDensity.Low);
        BuildLevelData(d);
        BuildLights();
        Vector3 p0 = PlayerPos();
        playerS = ProjectOnRoute(p0, out _);
        SpawnAll();
        Debug.Log("[Traffic] " + vehicles.Count + "/" + targetCount + " NPC araç doğdu (oyuncu merkezli, " + samples.Count + " aday nokta).");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log(DiagNpcLayerSummary(true));
#endif
    }

    /// <summary>
    /// NPC katmanını (31) doğrulayıp etkinleştirir. Doğrulama: katman 31, diğer hiçbir katmanla çarpışmayı kapatmamış olmalı
    /// ve sahnede 31. katmanı kullanan başka collider olmamalı. Doğrulanamazsa katman kullanılmaz (eski davranış: NPC'ler fiziksel çarpışır).
    /// Ayar yalnızca çalışma zamanında yapılır; ProjectSettings'e dokunulmaz, sistem yok edilince eski değer geri yazılır.
    /// </summary>
    void SetupNpcLayer()
    {
        npcLayerOn = false;
        for (int l = 0; l < 31; l++)
        {
            if (Physics.GetIgnoreLayerCollision(NpcLayer, l))
            {
                Debug.LogWarning("[Traffic] NPC katmanı kullanılmadı: katman 31 ile " + l + " arasındaki çarpışma zaten kapalı (çarpışma matrisi).");
                return;
            }
        }
        var cols = FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int used = 0;
        for (int i = 0; i < cols.Length; i++) if (cols[i] != null && cols[i].gameObject.layer == NpcLayer) used++;
        if (used > 0)
        {
            Debug.LogWarning("[Traffic] NPC katmanı kullanılmadı: sahnede katman 31'i kullanan " + used + " collider var.");
            return;
        }
        prevIgnore = Physics.GetIgnoreLayerCollision(NpcLayer, NpcLayer);
        Physics.IgnoreLayerCollision(NpcLayer, NpcLayer, true);
        ignoreSet = true;
        npcLayerOn = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[Traffic] NPC katmanı 31 etkin: (31,31) çarpışma kapalı=" + Physics.GetIgnoreLayerCollision(NpcLayer, NpcLayer) + ", (31,0) çarpışma kapalı=" + Physics.GetIgnoreLayerCollision(NpcLayer, 0) + ", " + cols.Length + " collider tarandı; ön tarama: katman 31'i kullanan collider yok (NPC'ler bu noktada henüz doğmadı; atama CreateVehicle'da yapılır, doğrulama: aşağıdaki [Traffic] NPC katman doğrulaması).");
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Teşhis: NPC katman doğrulaması. İşlenen araç, 31. katmandaki ve dışında kalan collider sayısı; sample=true ise örnek araç hiyerarşisi (her Transform: katman + collider türleri).</summary>
    string DiagNpcLayerSummary(bool sample)
    {
        int veh = 0, assigned = 0, outside = 0;
        var list = new List<Collider>();
        string firstOutside = null;
        for (int i = 0; i < vehicles.Count; i++)
        {
            var v = vehicles[i];
            if (v == null) continue;
            veh++;
            v.GetComponentsInChildren(true, list);
            for (int k = 0; k < list.Count; k++)
            {
                var c = list[k];
                if (c.gameObject.layer == NpcLayer) assigned++;
                else { outside++; if (firstOutside == null) firstOutside = v.name + "/" + c.name + " layer=" + c.gameObject.layer; }
            }
        }
        var sb = new System.Text.StringBuilder();
        sb.Append("[Traffic] NPC katman doğrulaması: işlenen araç=").Append(veh).Append(", katman 31'deki collider=").Append(assigned).Append(", katman 31 DIŞINDA kalan=").Append(outside)
          .Append(", npcLayerOn=").Append(npcLayerOn).Append(", (31,31) çarpışma kapalı=").Append(Physics.GetIgnoreLayerCollision(NpcLayer, NpcLayer))
          .Append(outside > 0 ? " | İLK DIŞARIDA: " + firstOutside : "");
        if (sample)
        {
            TrafficVehicle first = null;
            for (int i = 0; i < vehicles.Count && first == null; i++) first = vehicles[i];
            if (first != null)
            {
                sb.Append("\n  örnek hiyerarşi ").Append(first.name).Append(":");
                var trs = first.GetComponentsInChildren<Transform>(true);
                int shown = 0;
                for (int i = 0; i < trs.Length && shown < 24; i++)
                {
                    var cs = trs[i].GetComponents<Collider>();
                    if (cs.Length == 0 && trs[i] != first.transform) continue;      // yalnızca kök ve collider taşıyan Transform'lar
                    shown++;
                    sb.Append("\n    ").Append(trs[i] == first.transform ? "(kök) " : "").Append(trs[i].name).Append(" layer=").Append(trs[i].gameObject.layer);
                    for (int k = 0; k < cs.Length; k++) sb.Append(" [").Append(cs[k].GetType().Name).Append(cs[k].isTrigger ? " trigger" : "").Append("]");
                }
            }
        }
        return sb.ToString();
    }
#endif

    static void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        for (int i = 0; i < t.childCount; i++) SetLayerRecursive(t.GetChild(i), layer);
    }

    static IEnumerable<IList<Vector3>> CollectPaths()
    {
        int n = Missions.Count;
        for (int i = 1; i <= n; i++)
        {
            var d = Missions.Get(i);
            if (d == null) continue;
            if (d.routePath != null && d.routePath.Count > 1) yield return d.routePath;
            else yield return new List<Vector3>(d.RoutePositions());
        }
    }

    /// <summary>Kavşağa (node) yaklaşan / içindeki, <paramref name="dir"/> eksenine dik giden başka araç var mı? Kırmızıda yalnızca bu durumda beklenir.</summary>
    public bool CrossTrafficNear(int node, Vector3 dir, TrafficVehicle self)
    {
        if (graph == null) return false;
        Vector3 n = graph.nodes[node].pos;
        for (int i = 0; i < vehicles.Count; i++)
        {
            var v = vehicles[i];
            if (v == null || v == self || v.Far) continue;
            Vector3 off = v.Position - n; off.y = 0f;
            if (off.sqrMagnitude > 35f * 35f) continue;
            Vector3 f = v.Body.transform.forward; f.y = 0f;
            if (Mathf.Abs(Vector3.Dot(f, dir)) > 0.6f) continue;     // aynı eksen: kesişmiyor
            if (Vector3.Dot(off, f) > 8f) continue;                  // kavşağı geçmiş
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ doğma
    Vector3 PlayerPos()
    {
        var m = MapRuntime.I;
        if (m != null && m.Car != null) return m.Car.position;
        var d = Missions.Get(levelNo);
        return d != null ? d.start.position : Vector3.zero;
    }

    int levelNo;

    /// <summary>Aktif level'in rotası, durakları ve yol ağı üzerindeki aday doğma noktaları (her ~15 m'de bir).</summary>
    void BuildLevelData(LevelData d)
    {
        var pts = new List<Vector3>();
        if (d != null)
        {
            if (d.routePath != null && d.routePath.Count > 1) pts.AddRange(d.routePath);
            else pts.AddRange(d.RoutePositions());
        }
        route = pts.ToArray();
        routeCum = new float[route.Length];
        for (int i = 1; i < route.Length; i++) routeCum[i] = routeCum[i - 1] + Flat(route[i] - route[i - 1]).magnitude;
        routeLen = route.Length > 0 ? routeCum[route.Length - 1] : 0f;
        var sp = new List<Vector3>();
        if (d != null)
        {
            sp.Add(d.start.position);
            for (int i = 0; i < d.stops.Count; i++) sp.Add(d.stops[i].position);
            sp.Add(d.destination.position);
        }
        stopPos = sp.ToArray();

        samples.Clear();
        const float step = 15f;
        for (int a = 0; a < graph.nodes.Count; a++)
        {
            var na = graph.nodes[a];
            for (int k = 0; k < na.nbr.Count; k++)
            {
                int b = na.nbr[k];
                if (b < a) continue;                      // her kenar bir kez
                Vector3 A = na.pos, B = graph.nodes[b].pos;
                float L = Flat(B - A).magnitude;
                int n = Mathf.Max(1, Mathf.CeilToInt(L / step));
                for (int j = 0; j < n; j++)
                {
                    float t = (j + 0.5f) / n;
                    var smp = new Sample { pos = Vector3.Lerp(A, B, t), a = a, b = b, t = t };
                    float rs;
                    smp.routeDist = DistToRoute(smp.pos, out rs);
                    smp.routeS = rs;
                    float sd = float.MaxValue;
                    for (int q = 0; q < stopPos.Length; q++) sd = Mathf.Min(sd, Flat(stopPos[q] - smp.pos).magnitude);
                    smp.stopDist = sd;
                    samples.Add(smp);
                }
            }
        }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// <summary>p noktasının rotaya uzaklığı ve en yakın noktanın rota boyunca konumu (m).</summary>
    float DistToRoute(Vector3 p, out float s)
    {
        s = 0f;
        if (route == null || route.Length < 2) return float.MaxValue;
        float best = float.MaxValue;
        for (int i = 0; i < route.Length - 1; i++)
        {
            Vector3 A = route[i], B = route[i + 1];
            Vector3 ab = Flat(B - A);
            float l2 = ab.sqrMagnitude;
            float u = l2 < 1e-4f ? 0f : Mathf.Clamp01(Vector3.Dot(Flat(p - A), ab) / l2);
            Vector3 c = A + (B - A) * u;
            float d = Flat(p - c).magnitude;
            if (d < best) { best = d; s = routeCum[i] + Mathf.Sqrt(l2) * u; }
        }
        return best;
    }

    float ProjectOnRoute(Vector3 p, out float dist)
    {
        float s;
        dist = DistToRoute(p, out s);
        return s;
    }

    void SpawnAll()
    {
        Vector3 pp = PlayerPos();
        RefreshPlayer(pp);
        int failures = 0, created = 0;
        while (vehicles.Count < targetCount && created < targetCount * 3 && failures < targetCount)
        {
            var v = CreateVehicle();
            created++;
            if (v == null) break;
            if (TrySpawn(v, pp, true)) { vehicles.Add(v); UpdateFar(v, pp); continue; }
            Object.DestroyImmediate(v.gameObject);
            failures++;
        }
        if (vehicles.Count < targetCount) Debug.LogWarning("[Traffic] hedef " + targetCount + ", doğan " + vehicles.Count + " (yol ağı kısa ya da çok boşluk bulunamadı).");
    }

    void RefreshPlayer(Vector3 pp)
    {
        var m = MapRuntime.I;
        if (m != null && m.Car != null)
        {
            Vector3 f = Flat(m.Car.forward);
            if (f.sqrMagnitude > 0.01f) playerFwd = f.normalized;
        }
        float dist;
        float s = ProjectOnRoute(pp, out dist);
        if (dist < 45f) playerS = s;      // rotadan çok uzaktaysa son ilerleme korunur
    }

    void UpdateFar(TrafficVehicle v, Vector3 pp)
    {
        Vector3 q = v.Position;
        float d = new Vector2(q.x - pp.x, q.z - pp.z).magnitude;
        v.SetFar(d > st.farDistance && !IsSeen(v));
    }

    TrafficVehicle CreateVehicle()
    {
        var prefab = prefabs[rng.Next(prefabs.Length)];
        var go = Instantiate(prefab, transform);
        go.name = "NPC_" + prefab.name + "_" + vehicles.Count;
        go.SetActive(true);
        if (npcLayerOn) SetLayerRecursive(go.transform, NpcLayer);
        var rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        var v = go.GetComponent<TrafficVehicle>();
        if (v == null) v = go.AddComponent<TrafficVehicle>();
        v.Init(this, graph, st, rng);
        return v;
    }

    /// <summary>Örneğin ağırlığı: aktif rota, oyuncunun önündeki rota bölümü, duraklar ve bakış yönü öne alınır.</summary>
    float Weight(ref Sample s, Vector3 pp)
    {
        float w = 1f;
        if (s.routeDist < 14f)
        {
            w += 3f;
            float ahead = s.routeS - playerS;
            if (ahead > 20f && ahead < st.routeAheadWindow) w += 5f;
        }
        if (s.stopDist < st.stopDensityRadius) w += 3f;
        if (Vector3.Dot(playerFwd, Flat(s.pos - pp)) > 0f) w += 1.5f;
        return w;
    }

    /// <summary>
    /// Aracı oyuncunun çevresindeki yol ağı noktalarından birine koyar (havuzdan yeniden kullanım de aynı yolu izler).
    /// Başlangıçta: initialMinDistance..spawnRing.y, görünür olabilir. Oyun sırasında: spawnRing, kamera görüşünde ve
    /// popInDistance'dan yakınsa doğmaz. Yön rastgele seçilir: aynı yön ya da karşı şerit.
    /// </summary>
    bool TrySpawn(TrafficVehicle v, Vector3 pp, bool initial)
    {
        float minD = initial ? st.initialMinDistance : st.spawnRing.x;
        float maxD = st.spawnRing.y;
        cand.Clear(); candW.Clear();
        float total = 0f;
        float minD2 = minD * minD, maxD2 = maxD * maxD;
        for (int i = 0; i < samples.Count; i++)
        {
            var s = samples[i];
            float dx = s.pos.x - pp.x, dz = s.pos.z - pp.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < minD2 || d2 > maxD2) continue;
            total += Weight(ref s, pp);
            cand.Add(i); candW.Add(total);
        }
        if (cand.Count == 0) return false;
        v.SaveState();            // başarısız denemelerde araç denenen son adayda (belki görünür) kalmasın
        bool placedAny = false;
        float popD2 = st.popInDistance * st.popInDistance;
        for (int k = 0; k < 24; k++)
        {
            float r = (float)rng.NextDouble() * total;
            int lo = 0, hi = candW.Count - 1;
            while (lo < hi) { int mid = (lo + hi) >> 1; if (candW[mid] < r) lo = mid + 1; else hi = mid; }
            var s = samples[cand[lo]];
            Vector3 p = s.pos;
            if (!initial)
            {
                float dx = p.x - pp.x, dz = p.z - pp.z;
                if (dx * dx + dz * dz < popD2 && Visible(p)) continue;   // gözün önünde belirme yok
            }
            if (TooCloseToOthers(p, v)) continue;
            bool ok;
            placedAny = true;
            if (rng.NextDouble() < 0.5) ok = v.Place(s.a, s.b, s.t);
            else ok = v.Place(s.b, s.a, 1f - s.t);                        // karşı yönden gelen trafik
            if (!ok) continue;
            Physics.SyncTransforms();
            if (!v.AreaFree()) continue;
            // yerleşen araç (şerit kayması dahil) görünür bölgeye girdiyse geri al
            if (!initial && Visible(v.Position) && Flat(v.Position - pp).sqrMagnitude < popD2) continue;
            NotifyPlaced(v);       // kavşak kutusunun içine doğduysa doluluk kaydı (giriş sensörü olayı üretmez)
            return true;
        }
        if (placedAny) v.RestoreState();
        return false;
    }

    /// <summary>
    /// Araç oyuncu kamerasında görünüyor mu? Güvenli taraf: şüphede "görünüyor" döner (araç yeniden doğurulmaz).
    /// Araç sınırları (bounds) kameranın görüş hacmiyle test edilir (+2 m pay); kameraya çok yakın araç, eski nokta testi
    /// ve iç kamerada (yan aynalar) oyuncunun yakını da görünür sayılır. Mesafe tek başına görünürlüğü kaldırmaz.
    /// </summary>
    public bool IsSeen(TrafficVehicle v)
    {
        if (v == null) return false;
        var cam = MapRuntime.I != null && MapRuntime.I.Cam != null ? MapRuntime.I.Cam : Camera.main;
        if (cam == null) return true;                                   // kamera bilinmiyor: asla yeniden doğurma
        if (frustumFrame != Time.frameCount || frustumCam != cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, frustum);
            frustumCam = cam; frustumFrame = Time.frameCount;
        }
        Bounds b = v.WorldBounds;
        b.Expand(4f);
        if (GeometryUtility.TestPlanesAABB(frustum, b)) return true;
        Vector3 cp = cam.transform.position;
        Vector3 off = b.center - cp;
        if (off.sqrMagnitude < 15f * 15f) return true;                  // kameranın hemen yanında
        if (Visible(v.Position) && off.sqrMagnitude < cam.farClipPlane * cam.farClipPlane) return true;   // eski nokta testi (ek güvence; far clip ötesi çizilmez)
        var m = MapRuntime.I;
        if (m != null && m.CabinCameraActive && m.Car != null)          // iç kamera: yan aynalar arkayı gösterir
        {
            Vector3 po = v.Position - m.Car.position; po.y = 0f;
            if (po.sqrMagnitude < 120f * 120f) return true;
        }
        return false;
    }

    /// <summary>
    /// Yeniden doğurma kararı için görünürlük: <see cref="IsSeen"/> + bina/arazi perdelemesi. Kamera görüş hacmi şehirde binaların
    /// arkasını da kapsadığı için sıkışmış araç "görünüyor" sayılıp sonsuza dek kalıyordu. Burada araç, kameradan sınır kutusunun
    /// 9 noktasının (merkez + 8 köşe) HEPSİNE giden ışın statik bir perde (arazi ya da >=5 m yüksekliğinde render edilen statik collider)
    /// tarafından kesiliyorsa gizli sayılır. Şüphede (kameraya 30 m'den yakın, iç kamera 120 m yan ayna bölgesi, tek nokta bile açık) görünür kalır.
    /// </summary>
    bool IsSeenForRecycle(TrafficVehicle v)
    {
        if (!IsSeen(v)) return false;
        var m = MapRuntime.I;
        if (m != null && m.CabinCameraActive && m.Car != null)
        {
            Vector3 po = v.Position - m.Car.position; po.y = 0f;
            if (po.sqrMagnitude < 120f * 120f) return true;             // yan aynalar: kamera ışını ile perdelenmez
        }
        var cam = m != null && m.Cam != null ? m.Cam : Camera.main;
        if (cam == null) return true;
        if (!IsOccluded(cam, v)) return true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        devOccluded++;
#endif
        return false;
    }

    readonly RaycastHit[] occHits = new RaycastHit[16];

    bool IsOccluded(Camera cam, TrafficVehicle v)
    {
        Bounds b = v.WorldBounds;
        b.Expand(0.4f);
        Vector3 cp = cam.transform.position;
        if ((b.center - cp).sqrMagnitude < 30f * 30f) return false;
        Vector3 c = b.center, e = b.extents;
        for (int i = 0; i < 9; i++)
        {
            Vector3 p = c;
            if (i > 0)
            {
                int j = i - 1;
                p.x += (j & 1) != 0 ? e.x : -e.x;
                p.y += (j & 2) != 0 ? e.y : -e.y;
                p.z += (j & 4) != 0 ? e.z : -e.z;
            }
            Vector3 d = p - cp;
            float dist = d.magnitude;
            if (dist < 1f) return false;
            int n = Physics.RaycastNonAlloc(cp, d / dist, occHits, dist - 0.3f, ~0, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int k = 0; k < n && !blocked; k++)
            {
                var col = occHits[k].collider;
                if (col == null || col.attachedRigidbody != null || col.transform.IsChildOf(v.transform)) continue;   // araçlar / dinamik cisimler perde değil
                if (col is TerrainCollider || (col.bounds.size.y >= 5f && col.GetComponentInParent<Renderer>() != null)) blocked = true;
            }
            if (!blocked) return false;                                  // bir nokta bile açıksa görünür
        }
        return true;
    }

    bool TooCloseToOthers(Vector3 p, TrafficVehicle self)
    {
        float s2 = st.vehicleSpacing * st.vehicleSpacing;
        for (int i = 0; i < vehicles.Count; i++)
        {
            if (vehicles[i] == self) continue;
            Vector3 q = vehicles[i].Position;
            float dx = q.x - p.x, dz = q.z - p.z;
            if (dx * dx + dz * dz < s2) return true;
        }
        return false;
    }

    public bool Visible(Vector3 p)
    {
        var cam = MapRuntime.I != null && MapRuntime.I.Cam != null ? MapRuntime.I.Cam : Camera.main;
        if (cam == null) return false;
        Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up);
        return vp.z > 0f && vp.x > -0.15f && vp.x < 1.15f && vp.y > -0.15f && vp.y < 1.15f;
    }

    // ------------------------------------------------------------------ yeniden kullanım (havuz)
    float nextLog;

    void Update()
    {
        if (graph != null && Time.timeScale > 0f) TickLights(Time.deltaTime);   // ışık döngüsü her karede (geri dönüşüm kısıtından bağımsız)
        if (graph == null || Time.timeScale <= 0f || Time.time < nextRecycle) return;
        nextRecycle = Time.time + 0.35f;
        Vector3 pp = PlayerPos();
        RefreshPlayer(pp);

        // eksik araç varsa (başlangıçta doğamayanlar) tamamla
        if (vehicles.Count < targetCount)
        {
            var nv = CreateVehicle();
            if (nv != null)
            {
                if (TrySpawn(nv, pp, false)) { vehicles.Add(nv); UpdateFar(nv, pp); }
                else Object.DestroyImmediate(nv.gameObject);
            }
        }

        int respawned = 0, moving = 0, n150 = 0, n300 = 0, aheadRoute = 0, oncoming = 0;
        for (int i = 0; i < vehicles.Count; i++)
        {
            var v = vehicles[i];
            if (v == null) continue;
            Vector3 q = v.Position;
            Vector3 off = Flat(q - pp);
            float d = off.magnitude;
            bool behind = Vector3.Dot(playerFwd, off) < 0f;
            if (v.Speed > 1f) moving++;
            if (d < 150f) n150++;
            if (d < 300f) n300++;

            bool stale = d > st.despawnDistance || (behind && d > st.behindDespawnDistance) || v.WantsRespawn;
            if (stale && respawned < st.maxRespawnsPerTick)
            {
                // Kesin kural: görünür araç asla taşınmaz / geri alınmaz; mesafe ve takılı kalma süresi bunu geçersiz kılamaz.
                // Sıkışma / terminal isteği (WantsRespawn) için perdelenmiş araç da gizli sayılır; yalnızca mesafe nedeniyle taşınanlar düz IsSeen kullanır.
                if (!(v.WantsRespawn ? IsSeenForRecycle(v) : IsSeen(v)))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    bool wasTerminal = v.AtTerminal;
#endif
                    if (TrySpawn(v, pp, false))
                    {
                        respawned++; UpdateFar(v, pp);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                        devRecycled++; if (wasTerminal) devRecycledTerminal++;
#endif
                        continue;
                    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    devSpawnFail++;
#endif
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                else devDeferredSeen++;
#endif
            }
            UpdateFar(v, pp);
            if (!behind && d < 320f)
            {
                float rs, rd = DistToRoute(q, out rs);
                if (rd < 14f && rs - playerS > 0f && rs - playerS < st.routeAheadWindow) aheadRoute++;
                if (d < 220f && Vector3.Dot(v.Body != null ? Flat(v.Body.transform.forward) : Vector3.zero, playerFwd) < -0.3f) oncoming++;
            }
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Time.unscaledTime > nextLog)
        {
            nextLog = Time.unscaledTime + 15f;
            Debug.Log("[Traffic] toplam " + vehicles.Count + ", hareketli " + moving + ", <150m: " + n150 + ", <300m: " + n300 + ", rotada önde: " + aheadRoute + ", karşıdan gelen: " + oncoming + ", bu turda geri dönüştürülen: " + respawned +
                      " | son 15 sn: yeniden doğan " + devRecycled + " (T-ucu/çıkmaz: " + devRecycledTerminal + "), görünür olduğu için ertelenen kontrol " + devDeferredSeen +
                      " | takılı şu an: " + TrafficVehicle.DiagStalledNow + ", yol verme zaman aşımı (toplam): " + TrafficVehicle.DiagGhostPass +
                      " | ışık: faz geçişi " + IntersectionController.DiagTransitions + " (gap-out " + IntersectionController.DiagGapOuts + ", max-green " + IntersectionController.DiagMaxGreens +
                      "), kayıt kurtarma " + IntersectionController.DiagRecoveries +
                      " | binaların arkasında gizli sayılan: " + devOccluded + ", gizli ama doğurma başarısız: " + devSpawnFail +
                      "\n[Traffic] " + TrafficVehicle.DiagStopSummaryAndReset() + "\n" + DiagNpcLayerSummary(false));
            devRecycled = devRecycledTerminal = devDeferredSeen = devOccluded = devSpawnFail = 0;
        }
#endif
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        if (ignoreSet)
        {
            Physics.IgnoreLayerCollision(NpcLayer, NpcLayer, prevIgnore);   // global fizik ayarını eski haline getir
            ignoreSet = false;
        }
    }
}
