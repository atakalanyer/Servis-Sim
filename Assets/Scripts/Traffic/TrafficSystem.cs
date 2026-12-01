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
    static void ResetStatics() { I = null; cachedGraph = null; cachedScene = null; }

    public float Rng() { return (float)rng.NextDouble(); }

    /// <summary>Kavşak sinyali: node'a bu yönden gelen araç için kırmızı mı? (3+ yollu kavşaklarda iki eksen dönüşümlü yeşil)</summary>
    public bool SignalRed(int node, Vector3 dir)
    {
        if (!st.useSignals || graph == null || !graph.nodes[node].signal) return false;
        float G = st.signalGreen, C = st.signalClear;
        float cycle = 2f * (G + C);
        float t = Mathf.Repeat(Time.time + node * 3.7f, cycle);
        int axis = Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? 0 : 1;
        bool green = axis == 0 ? t < G : (t >= G + C && t < 2f * G + C);
        return !green;
    }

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
        Vector3 p0 = PlayerPos();
        playerS = ProjectOnRoute(p0, out _);
        SpawnAll();
        Debug.Log("[Traffic] " + vehicles.Count + "/" + targetCount + " NPC araç doğdu (oyuncu merkezli, " + samples.Count + " aday nokta).");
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
        v.SetFar(d > st.farDistance && !Visible(q));
    }

    TrafficVehicle CreateVehicle()
    {
        var prefab = prefabs[rng.Next(prefabs.Length)];
        var go = Instantiate(prefab, transform);
        go.name = "NPC_" + prefab.name + "_" + vehicles.Count;
        go.SetActive(true);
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
            if (rng.NextDouble() < 0.5) ok = v.Place(s.a, s.b, s.t);
            else ok = v.Place(s.b, s.a, 1f - s.t);                        // karşı yönden gelen trafik
            if (!ok) continue;
            Physics.SyncTransforms();
            if (!v.AreaFree()) continue;
            // yerleşen araç (şerit kayması dahil) görünür bölgeye girdiyse geri al
            if (!initial && Visible(v.Position) && Flat(v.Position - pp).sqrMagnitude < popD2) continue;
            return true;
        }
        return false;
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
                bool seen = d < st.popInDistance && Visible(q) && v.WantTime < 10f;   // 10 sn'den uzun süredir takılı araç görünse de taşınır
                if (!seen || (v.WantsRespawn && v.BlockedTime > st.stuckTimes.y * 3f))   // gözün önünde ışınlama yok
                {
                    if (TrySpawn(v, pp, false)) { respawned++; UpdateFar(v, pp); continue; }
                }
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
            Debug.Log("[Traffic] toplam " + vehicles.Count + ", hareketli " + moving + ", <150m: " + n150 + ", <300m: " + n300 + ", rotada önde: " + aheadRoute + ", karşıdan gelen: " + oncoming + ", bu turda geri dönüştürülen: " + respawned);
        }
#endif
    }

    void OnDestroy() { if (I == this) I = null; }
}
