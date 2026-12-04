using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Yön tabanlı harita akışı (görev şehri "City" sahnesi).
///
/// Mevcut yapı: CityBuilder şehri "City" kökü altında "Chunk_City_XX_YY" (300 m) / "Chunk_Outer_XX_YY" (900 m) parçalarına böler;
/// her parçanın altında kategori düğümleri (Roads, Sidewalks, RoadMarkings, Buildings, StreetProps, Vegetation) ve onların altında
/// ~26 bin prefab örneği (yol parçası, bina, ağaç...) vardır. Prefablar bölünmez, sahne referansları değişmez.
///
/// Bu bileşen çalışma anında o örnekleri (bounds'larına göre) <see cref="cellSize"/> m'lik hücrelere + kategoriye göre "birim"lere ayırır
/// ve birimleri oyuncuya göre GameObject.SetActive ile açar/kapatır:
///  * Bölge elips: seyir yönünde ileri (forward + hıza bağlı ek), arkada back (&lt; forward), yanlarda side. Yön, oyuncunun GERÇEK hareketinden
///    (konum farkı) bulunur, araç yönünden değil; durunca/geri giderken simetrik bölgeye yumuşakça geçilir.
///  * Yol/kaldırım/çizgi/bina için her yönde coreRadius yarıçaplı çekirdek HER ZAMAN yüklüdür (trafik: despawn 360 m, farDistance 220 m).
///  * Histerezis (kapatma bölgesi hysteresis kadar büyük) + minLoadedSeconds ile hücre sınırında aç/kapa titremesi olmaz.
///  * Açma/kapama kare başına bütçeli (maxTogglesPerFrame / maxMillisPerFrame) ve en yakın hücre önce açılır: takılma yok.
///  * Sabitlenenler (kapatılmaz): fiziği açık NPC araçların (TrafficVehicle.Far == false) ve görev nesnelerinin (ServiceStop, yakındaki
///    MissionObstacle / FuelStation) çevresindeki hücreler. Işınlanma / PlaceCar'da çevre senkron olarak yüklenir (EnsureLoaded).
///  * Menü kamerası (camState != Play) iken her şey geri açılır; sahne kapanınca da.
/// Ayarlar Inspector'dan değişir: sahneye bu bileşeni elle eklersen otomatik oluşturulan kopya kurulmaz.
/// </summary>
public class WorldStreamer : MonoBehaviour
{
    public static WorldStreamer I { get; private set; }

    public enum Cat { Road, Walk, Marks, Build, Props, Veg, Other }

    [System.Serializable]
    public class Zone
    {
        [Tooltip("Seyir yönünde yükleme mesafesi (m, dünya).")] public float forward = 900f;
        [Tooltip("Arkada tutulan mesafe (m). forward'dan küçük tutulur.")] public float back = 450f;
        [Tooltip("Yanlarda yükleme mesafesi (m).")] public float side = 500f;
        public Zone() { }
        public Zone(float f, float b, float s) { forward = f; back = b; side = s; }
    }

    [Header("Genel")]
    public bool streamingEnabled = true;
    [Tooltip("Hücre boyu (m, dünya). Küçük = daha ince akış, daha çok birim.")] public float cellSize = 120f;
    [Tooltip("Bölge değerlendirme aralığı (sn).")] public float updateInterval = 0.25f;
    [Tooltip("Yatay boyutu bunu aşan tek parçalar (zemin, uzun köprü) akışa alınmaz, hep açık kalır (m).")] public float bigObjectSize = 200f;

    /// <summary>
    /// Bir grafik kalitesinin akış profili. Seviye mevcut ayardan gelir: GameData.GfxLevel (0 düşük, 1 orta, 2 yüksek; menüden ve oyun içi
    /// ayardan değişir, her güncellemede yeniden okunur → sahne yeniden başlatmadan uygulanır).
    /// </summary>
    [System.Serializable]
    public class Profile
    {
        [Tooltip("Yol/kaldırım/çizgi/bina için HER yönde daima yüklü yarıçap (m). Trafik (despawn 360 m) için >= 360 tut.")] public float coreRadius = 450f;
        [Tooltip("Hıza bağlı ek ileri mesafenin üst sınırı (m).")] public float maxLead = 250f;
        [Tooltip("Kamera uzak düzlemi / sis bu mesafeyle sınırlanır (m): akış sınırı sisle gizlenir. 0 = dokunma (sahnenin kendi değeri).")] public float visibleDistance = 0f;
        [Tooltip("Kaldırım / yol çizgisi için daima yüklü yarıçap (m). 0 veya eksi = coreRadius. Trafik bunlara ihtiyaç duymaz (yol coreRadius ile kalır).")] public float detailCore = -1f;
        [Tooltip("Bina için daima yüklü yarıçap (m). 0 veya eksi = coreRadius.")] public float buildCore = -1f;
        public Zone road, walk, marks, buildings, props, vegetation;
    }

    static Profile MakeProfile(float core, float lead, float vis, Zone r, Zone b, Zone p, Zone v, Zone w = null, float detailCore = -1f, float buildCore = -1f)
    {
        if (w == null) w = new Zone(r.forward, r.back, r.side);
        return new Profile { coreRadius = core, maxLead = lead, visibleDistance = vis, road = r, walk = w,
                             marks = new Zone(w.forward, w.back, w.side), buildings = b, props = p, vegetation = v,
                             detailCore = detailCore, buildCore = buildCore };
    }

    [Header("Mesafeler (dünya metresi) - kalite profilleri")]
    [Tooltip("Hızla orantılı ek ileri yükleme (sn x m/s).")] public float lookAheadSeconds = 6f;
    [Tooltip("Kapatma bölgesi = yükleme bölgesi x (1 + bu). Sınırda titremeyi önler.")] public float hysteresis = 0.2f;
    [Tooltip("Bir birim açıldıktan sonra en az bu kadar sn kapatılmaz.")] public float minLoadedSeconds = 4f;
    // Düşük (YENİ, zayıf telefon / kararlı kare hızı öncelikli): sis/uzak düzlem 400 m (sis ucu 380 m). YOL çekirdeği 360 m kalır (trafik despawn 360 m,
    // fiziği açık NPC'ler zaten sabitlenir); kaldırım/çizgi çekirdeği 260 m, bina çekirdeği 200 m. Yol ileri 400 / geri 330 / yan 350; bina 380/160/240;
    // kaldırım+çizgi 400/280/300; süs (prop) 150/60/90; bitki 170/70/100. Hıza bağlı ek ileri mesafe en çok 40 m.
    public Profile low = MakeProfile(360f, 40f, 400f, new Zone(400f, 330f, 350f), new Zone(380f, 160f, 240f), new Zone(150f, 60f, 90f), new Zone(170f, 70f, 100f),
                                     new Zone(400f, 280f, 300f), 260f, 200f);
    // Orta (= ESKİ Düşük profili, değişmedi): sis/uzak düzlem 540 m. Yol ileri 520 / geri 330 / yan 360.
    public Profile medium = MakeProfile(360f, 120f, 540f, new Zone(520f, 330f, 360f), new Zone(500f, 230f, 340f), new Zone(190f, 90f, 120f), new Zone(220f, 100f, 140f));
    // Yüksek: uzak manzara. Sis/uzak düzlem 1250 m (sahne ~1400). Yol ileri 1000 / geri 500 / yan 600.
    public Profile high = MakeProfile(450f, 250f, 1250f, new Zone(1000f, 500f, 600f), new Zone(1150f, 520f, 700f), new Zone(380f, 190f, 250f), new Zone(440f, 220f, 300f));
    [Tooltip("Test için: -1 = oyun ayarındaki grafik kalitesi (GameData.GfxLevel); 0/1/2 = sabit profil.")] public int forceLevel = -1;

    Profile Cur { get { return level == 0 ? low : (level == 1 ? medium : high); } }
    int level = -1;

    [Header("Bütçe / güvenlik")]
    [Tooltip("Kare başına en çok SetActive sayısı (oyun sırasında). Küçük = daha pürüzsüz, yeni alan biraz daha geç dolar.")] public int maxTogglesPerFrame = 48;
    [Tooltip("Kare başına açma/kapama için zaman payı (ms). Her SetActive sonrası ölçülür.")] public float maxMillisPerFrame = 1.2f;
    [Tooltip("Bir karede değerlendirilen en çok birim sayısı (bölge testi kareler arasına yayılır).")] public int unitsPerFrame = 600;
    [Tooltip("Tek aralıkta bu kadar (m) sıçrayan oyuncu ışınlanmış sayılır: çevre senkron yüklenir.")] public float teleportDistance = 80f;
    [Tooltip("Senkron yükleme yarıçapı (m).")] public float teleportLoadRadius = 250f;
    [Tooltip("Sabitleme (kapatma) çevresi (m): hücre bloğu bu kadar genişler.")] public float pinRadius = 45f;
    public float pinScanInterval = 1.5f;
    [Tooltip("MissionObstacle / FuelStation oyuncuya bu kadar yakınsa sabitlenir (m). ServiceStop her zaman.")] public float pinNearDistance = 700f;
    [Tooltip("Başlangıçta sınır hesabı için kare başına işlenen nesne sayısı.")] public int indexPerFrame = 500;
    public bool logStats = false;

    // ------------------------------------------------------------------ veri
    class Unit
    {
        public Cat cat;
        public int cx, cz;
        public readonly List<GameObject> objs = new List<GameObject>();
        public float minX, minZ, maxX, maxZ;
        public bool hasB;
        public bool want = true, applied = true, dirty, inWork;
        public int cursor = -1;
        public float changedAt;
        public float prio;
    }

    struct LeafRef { public GameObject go; public Cat cat; }

    readonly List<Unit> units = new List<Unit>();
    readonly Dictionary<long, Unit> unitMap = new Dictionary<long, Unit>();
    readonly List<Unit> work = new List<Unit>();
    readonly HashSet<long> pinnedCells = new HashSet<long>();
    readonly List<Vector3> staticPins = new List<Vector3>();
    readonly Zone[] zones = new Zone[7];
    readonly float[] effF = new float[7], effB = new float[7], effS = new float[7];
    readonly System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
    static readonly List<Renderer> rbuf = new List<Renderer>();
    static readonly List<Collider> cbuf = new List<Collider>();

    bool ready, workDirty, restored = true, failed;
    int leafTotal, leafAlwaysOn;
    float tickT, pinScanT, lastTickTime, stopped, lastLogT;
    bool haveLast, dirInit;
    Vector3 lastPos, dir = Vector3.forward;
    float dirAngle;

    // Birim değerlendirmesi kareler arasına yayılır (tek karede binlerce birim taranmaz)
    bool evalActive;
    int evalCursor;
    float evalNow, evalHy;
    Vector2 evalP, evalD2;
    static readonly System.Comparison<Unit> WorkCmp = CompareWork;     // her Sort'ta yeni delegate (GC) üretilmesin

    // Görev nesneleri: sahne taraması pahalı + dizi üretir; ayrı (seyrek) aralıkta yenilenir, sabitleme taraması önbellekten yapılır
    ServiceStop[] stopsC = new ServiceStop[0];
    MissionObstacle[] obsC = new MissionObstacle[0];
    FuelStation[] fuelC = new FuelStation[0];
    float findT = -99f;
    public float pinFindInterval = 5f;

    // ------------------------------------------------------------------ oluşturma
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;      // alan yeniden yüklemesi kapalıyken çift abonelik olmasın
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode mode) { TryCreate(s); }

    static void TryCreate(Scene s)
    {
        if (s.name != SceneRouter.MissionScene) return;                       // yalnızca chunk'lı görev şehri
        if (I != null) return;
        if (Object.FindFirstObjectByType<WorldStreamer>() != null) return;    // sahneye elle konmuş
        new GameObject("WorldStreamer").AddComponent<WorldStreamer>();
    }

    /// <summary>Verilen noktanın çevresini (yol/kaldırım/çizgi/bina) hemen, aynı karede yükler. Işınlama / PlaceCar öncesi çağrılır.</summary>
    public static void EnsureLoaded(Vector3 pos, float radius = -1f)
    {
        if (I != null && I.ready) I.EnsureLoadedImmediate(pos, radius > 0f ? radius : I.teleportLoadRadius);
    }

    void Awake() { if (I == null) I = this; }

    void OnDestroy()
    {
        RestoreVisual(MapRuntime.I != null && MapRuntime.I.Cam != null ? MapRuntime.I.Cam : Camera.main);
        RestoreAllImmediate();
        if (I == this) I = null;
    }

    IEnumerator Start()
    {
        if (I != this) { enabled = false; yield break; }
        yield return null;                                  // diğer Start'lar (MapRuntime, GameManager) çalışsın
        var root = FindCityRoot();
        if (root == null) { Debug.Log("[WorldStreamer] 'City' kökü / Chunk_* bulunamadı: akış kapalı."); enabled = false; yield break; }

        // 1) yaprakları topla: Chunk_* > kategori > yaprak (prefab örneği)
        var leaves = new List<LeafRef>(32768);
        foreach (Transform chunk in root)
        {
            if (!chunk.name.StartsWith("Chunk_")) continue;
            foreach (Transform catT in chunk)
            {
                var cat = Classify(catT.name);
                foreach (Transform leaf in catT) leaves.Add(new LeafRef { go = leaf.gameObject, cat = cat });
            }
        }
        leafTotal = leaves.Count;
        if (leafTotal == 0) { Debug.Log("[WorldStreamer] yaprak nesne yok: akış kapalı."); enabled = false; yield break; }

        // 2) bounds -> hücre/kategori birimleri (zaman dilimli; bu sürede her şey açık kalır)
        int per = Mathf.Max(50, indexPerFrame);
        for (int i = 0; i < leaves.Count; i++)
        {
            var lr = leaves[i];
            if (lr.go != null) IndexLeaf(lr);
            if (i % per == per - 1) yield return null;
        }
        for (int i = 0; i < units.Count; i++) units[i].changedAt = Time.unscaledTime;
        ClampZones();
        ready = true;
        Debug.Log("[WorldStreamer] hazır: " + leafTotal + " nesne, " + units.Count + " birim (" + cellSize.ToString("F0") + " m hücre), " + leafAlwaysOn +
                  " büyük nesne hep açık. Profiller (yol ileri/geri/yan): düşük " + low.road.forward + "/" + low.road.back + "/" + low.road.side +
                  ", orta " + medium.road.forward + "/" + medium.road.back + "/" + medium.road.side + ", yüksek " + high.road.forward + "/" + high.road.back + "/" + high.road.side + " m.");
    }

    static Transform FindCityRoot()
    {
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name != "City") continue;
            var t = roots[i].transform;
            for (int k = 0; k < t.childCount; k++) if (t.GetChild(k).name.StartsWith("Chunk_")) return t;
        }
        return null;
    }

    static Cat Classify(string n)
    {
        switch (n)
        {
            case "Roads": return Cat.Road;
            case "Sidewalks": return Cat.Walk;
            case "RoadMarkings": return Cat.Marks;
            case "Buildings": return Cat.Build;
            case "StreetProps": return Cat.Props;
            case "Vegetation": return Cat.Veg;
        }
        return Cat.Other;
    }

    static bool LeafBounds(GameObject go, out Bounds b)
    {
        b = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;
        go.GetComponentsInChildren(true, rbuf);
        for (int i = 0; i < rbuf.Count; i++)
        {
            var r = rbuf[i];
            if (r == null) continue;
            var rb = r.bounds;
            if (!has) { b = rb; has = true; } else b.Encapsulate(rb);
        }
        rbuf.Clear();
        if (!has)
        {
            go.GetComponentsInChildren(true, cbuf);
            for (int i = 0; i < cbuf.Count; i++)
            {
                var c = cbuf[i];
                if (c == null) continue;
                var cb = c.bounds;
                if (!has) { b = cb; has = true; } else b.Encapsulate(cb);
            }
            cbuf.Clear();
        }
        if (has && (float.IsNaN(b.center.x) || float.IsNaN(b.center.z) || float.IsNaN(b.size.x) || float.IsNaN(b.size.z))) has = false;
        if (!has) b = new Bounds(go.transform.position, Vector3.zero);
        return has;
    }

    void IndexLeaf(LeafRef lr)
    {
        Bounds b;
        LeafBounds(lr.go, out b);
        if (Mathf.Max(b.size.x, b.size.z) > bigObjectSize) { leafAlwaysOn++; return; }     // zemin / uzun parça: hep açık
        int cx = Mathf.FloorToInt(b.center.x / cellSize), cz = Mathf.FloorToInt(b.center.z / cellSize);
        long key = (((long)(cx + 32768)) << 40) | (((long)(cz + 32768)) << 8) | (long)lr.cat;
        Unit u;
        if (!unitMap.TryGetValue(key, out u))
        {
            u = new Unit { cat = lr.cat, cx = cx, cz = cz };
            unitMap[key] = u;
            units.Add(u);
        }
        u.objs.Add(lr.go);
        float x0 = b.min.x, z0 = b.min.z, x1 = b.max.x, z1 = b.max.z;
        if (!u.hasB) { u.minX = x0; u.minZ = z0; u.maxX = x1; u.maxZ = z1; u.hasB = true; }
        else { if (x0 < u.minX) u.minX = x0; if (z0 < u.minZ) u.minZ = z0; if (x1 > u.maxX) u.maxX = x1; if (z1 > u.maxZ) u.maxZ = z1; }
    }

    /// <summary>Geri mesafe her zaman ileriden küçük (ve ileri/yan pozitif) tutulur.</summary>
    void ClampZones()
    {
        Profile[] ps = { low, medium, high };
        for (int p = 0; p < ps.Length; p++)
        {
            var pr = ps[p];
            if (pr == null) continue;
            Zone[] all = { pr.road, pr.walk, pr.marks, pr.buildings, pr.props, pr.vegetation };
            for (int i = 0; i < all.Length; i++)
            {
                var z = all[i];
                if (z == null) continue;
                z.forward = Mathf.Max(50f, z.forward);
                z.side = Mathf.Max(50f, z.side);
                z.back = Mathf.Clamp(z.back, 25f, z.forward * 0.9f);
            }
        }
    }

    void OnValidate() { if (low != null && medium != null && high != null) ClampZones(); }

    Zone ZoneOf(Cat c)
    {
        var p = Cur;
        switch (c)
        {
            case Cat.Road: return p.road;
            case Cat.Walk: return p.walk;
            case Cat.Marks: return p.marks;
            case Cat.Props: return p.props;
            case Cat.Veg: return p.vegetation;
        }
        return p.buildings;
    }

    int WantedLevel() { return forceLevel >= 0 ? Mathf.Clamp(forceLevel, 0, 2) : GameData.GfxLevel; }

    // ---- kamera uzak düzlemi / sis: kaliteye göre sınırla (yalnızca düşürür; sahnenin kendi değerini hatırlar ve geri verir)
    float origFar, lastFar = -1f, origFogEnd, origFogStart, lastFogEnd = -1f, lastFogStart = -1f;

    void ApplyVisual(Camera cam, float cap)
    {
        if (cam == null) return;
        if (lastFar < 0f || !Mathf.Approximately(cam.farClipPlane, lastFar)) origFar = cam.farClipPlane;   // başkası değiştirdiyse yeni "orijinal"
        float far = cap > 0f ? Mathf.Min(origFar, cap) : origFar;
        if (!Mathf.Approximately(cam.farClipPlane, far)) cam.farClipPlane = far;
        lastFar = far;

        if (!RenderSettings.fog) { lastFogEnd = -1f; return; }
        if (lastFogEnd < 0f || !Mathf.Approximately(RenderSettings.fogEndDistance, lastFogEnd) || !Mathf.Approximately(RenderSettings.fogStartDistance, lastFogStart))
        { origFogEnd = RenderSettings.fogEndDistance; origFogStart = RenderSettings.fogStartDistance; }   // hava / seviye ortamı yeniden yazdı
        float end = Mathf.Min(origFogEnd, far * 0.95f);
        float start = end < origFogEnd ? Mathf.Min(origFogStart, end * 0.35f) : origFogStart;
        RenderSettings.fogEndDistance = end; RenderSettings.fogStartDistance = start;
        lastFogEnd = end; lastFogStart = start;
    }

    void RestoreVisual(Camera cam)
    {
        if (lastFar >= 0f && cam != null && Mathf.Approximately(cam.farClipPlane, lastFar)) cam.farClipPlane = origFar;
        if (lastFogEnd >= 0f && RenderSettings.fog && Mathf.Approximately(RenderSettings.fogEndDistance, lastFogEnd) && Mathf.Approximately(RenderSettings.fogStartDistance, lastFogStart))
        { RenderSettings.fogEndDistance = origFogEnd; RenderSettings.fogStartDistance = origFogStart; }
        lastFar = -1f; lastFogEnd = -1f;
    }

    // ------------------------------------------------------------------ her kare
    void Update()
    {
        if (!ready || failed) return;
        try
        {
            float now = Time.unscaledTime;
            if (!evalActive && now >= tickT)
            {
                tickT = now + Mathf.Max(0.05f, updateInterval);
                Tick(now);
            }
            if (evalActive) EvalSlice();
            Process();
        }
        catch (System.Exception e)
        {
            failed = true;
            Debug.LogWarning("[WorldStreamer] hata, akış kapatıldı ve dünya geri açıldı: " + e);
            RestoreVisual(MapRuntime.I != null && MapRuntime.I.Cam != null ? MapRuntime.I.Cam : Camera.main);
            RestoreAllImmediate();
        }
    }

    bool InPlay(MapRuntime mr) { return streamingEnabled && mr != null && mr.camState == MapRuntime.CamState.Play && mr.HasCar; }

    void Tick(float now)
    {
        var mr = MapRuntime.I;
        int wl = WantedLevel();                                  // mevcut grafik ayarı (Düşük/Orta/Yüksek); oyun içinde değişirse bir sonraki aralıkta uygulanır
        if (wl != level)
        {
            if (level >= 0) Debug.Log("[WorldStreamer] grafik kalitesi " + level + " -> " + wl + ": akış profili değişti (sahne yeniden başlatılmaz).");
            level = wl;
        }
        if (!InPlay(mr))
        {
            evalActive = false;
            haveLast = false; dirInit = false; stopped = 0f;
            RestoreVisual(mr != null ? mr.Cam : null);
            if (!restored) RestoreAll(now);
            return;
        }
        restored = false;
        ApplyVisual(mr.Cam, Cur.visibleDistance);

        float dt = Mathf.Max(0.02f, now - lastTickTime);
        lastTickTime = now;
        Vector3 car = mr.Car.position;
        Vector2 p = new Vector2(car.x, car.z);

        // gerçek hareket: konum farkı (araç dondurulmuş/kinematik olsa da çalışır)
        Vector2 vel = Vector2.zero;
        if (haveLast)
        {
            Vector2 d = p - new Vector2(lastPos.x, lastPos.z);
            if (d.magnitude > teleportDistance)
            {
                EnsureLoadedImmediate(car, teleportLoadRadius);   // ışınlanma: çevre hemen yüklensin
                dirInit = false; stopped = 0f;
                findT = -99f; pinScanT = 0f;                       // görev nesneleri yeniden bulunsun
            }
            else vel = d / dt;
        }
        lastPos = car; haveLast = true;
        float speed = vel.magnitude;

        if (speed > 2f)
        {
            float target = Mathf.Atan2(vel.x, vel.y) * Mathf.Rad2Deg;     // d = (sin a, cos a): XZ düzleminde x,z
            dirAngle = dirInit ? Mathf.LerpAngle(dirAngle, target, 1f - Mathf.Exp(-2.5f * dt)) : target;
            dirInit = true; stopped = 0f;
        }
        else
        {
            stopped += dt;
            if (!dirInit)
            {
                Vector3 f = mr.Car.forward;
                dirAngle = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; dirInit = true;
            }
        }
        float ar = dirAngle * Mathf.Deg2Rad;
        Vector2 d2 = new Vector2(Mathf.Sin(ar), Mathf.Cos(ar));            // seyir yönü (x, z)

        // durunca simetrik bölgeye yumuşak geçiş (geri vites / U dönüşü için her yön yüklü)
        float sym = Mathf.Clamp01((stopped - 1f) / 2f);
        float lead = Mathf.Min(speed * lookAheadSeconds, Cur.maxLead);
        for (int c = 0; c < 7; c++)
        {
            var z = ZoneOf((Cat)c);
            float mid = 0.5f * (z.forward + z.back);
            effF[c] = Mathf.Lerp(z.forward + lead, mid, sym);
            effB[c] = Mathf.Lerp(z.back, mid, sym);
            effS[c] = z.side;
        }

        // sabitlenen hücreler
        pinnedCells.Clear();
        if (now >= pinScanT) { pinScanT = now + Mathf.Max(0.5f, pinScanInterval); ScanPins(p, now); }
        for (int i = 0; i < staticPins.Count; i++) AddPin(staticPins[i]);
        var ts = TrafficSystem.I;
        if (ts != null)
        {
            var vs = ts.Vehicles;
            for (int i = 0; i < vs.Count; i++)
            {
                var v = vs[i];
                if (v != null && !v.Far) AddPin(v.Position);      // fiziği açık NPC: altında yol olmalı
            }
        }

        // birim kararları: parametreler burada sabitlenir, değerlendirme EvalSlice ile kareler arasına yayılır
        evalHy = 1f + Mathf.Max(0f, hysteresis);
        evalNow = now; evalP = p; evalD2 = d2;
        evalCursor = 0; evalActive = true;

        if (logStats && now - lastLogT > 10f)
        {
            lastLogT = now;
            int on = 0; for (int i = 0; i < units.Count; i++) if (units[i].want) on++;
            Debug.Log("[WorldStreamer] aktif birim " + on + "/" + units.Count + ", bekleyen " + work.Count + ", hız " + speed.ToString("F1") + " m/s, yön " + dirAngle.ToString("F0") + "°");
        }
    }

    /// <summary>Birim kararlarının bir dilimi (en çok unitsPerFrame birim). Mantık eski tek-geçiş döngüyle aynıdır; yalnızca kareye yayılır.</summary>
    void EvalSlice()
    {
        int end = Mathf.Min(units.Count, evalCursor + Mathf.Max(100, unitsPerFrame));
        Vector2 p = evalP, d2 = evalD2;
        float now = evalNow, hy = evalHy;
        bool anyPin = pinnedCells.Count > 0;
        for (int i = evalCursor; i < end; i++)
        {
            var u = units[i];
            float qx = Mathf.Clamp(p.x, u.minX, u.maxX), qz = Mathf.Clamp(p.y, u.minZ, u.maxZ);
            float rx = qx - p.x, rz = qz - p.y;
            u.prio = rx * rx + rz * rz;
            int c = (int)u.cat;
            bool pinned = anyPin && pinnedCells.Contains(CellKey(u.cx, u.cz));
            bool want;
            if (pinned) want = true;
            else if (u.want)
            {
                want = true;
                if (now - u.changedAt >= minLoadedSeconds && !Inside(rx, rz, d2, c, hy, u.cat)) want = false;
            }
            else want = Inside(rx, rz, d2, c, 1f, u.cat);
            SetWant(u, want, now);
        }
        evalCursor = end;
        if (workDirty) { work.Sort(WorkCmp); workDirty = false; }
        if (end >= units.Count) evalActive = false;
    }

    /// <summary>Kategorinin daima yüklü yarıçapı (m); çekirdeği olmayan kategoriler (süs, bitki) için 0.</summary>
    float CoreOf(Cat cat)
    {
        var p = Cur;
        switch (cat)
        {
            case Cat.Road:
            case Cat.Other: return p.coreRadius;
            case Cat.Walk:
            case Cat.Marks: return p.detailCore > 0f ? Mathf.Min(p.detailCore, p.coreRadius) : p.coreRadius;
            case Cat.Build: return p.buildCore > 0f ? Mathf.Min(p.buildCore, p.coreRadius) : p.coreRadius;
        }
        return 0f;
    }

    /// <summary>Elips bölge testi: (rx, rz) oyuncudan birimin en yakın noktasına vektör; d2 seyir yönü.</summary>
    bool Inside(float rx, float rz, Vector2 d2, int c, float k, Cat cat)
    {
        float cr = CoreOf(cat);
        if (cr > 0f && rx * rx + rz * rz <= cr * cr * k * k) return true;
        float l = rx * d2.x + rz * d2.y;                                   // seyir yönündeki bileşen
        float w = rx * d2.y - rz * d2.x;                                   // yan bileşen
        float f = (l >= 0f ? effF[c] : effB[c]) * k, s = effS[c] * k;
        return (l * l) / (f * f) + (w * w) / (s * s) <= 1f;
    }

    static long CellKey(int cx, int cz) { return (((long)(cx + 32768)) << 20) | (long)(cz + 32768); }

    void AddPin(Vector3 pos)
    {
        int cx = Mathf.FloorToInt(pos.x / cellSize), cz = Mathf.FloorToInt(pos.z / cellSize);
        int rad = Mathf.Max(1, Mathf.CeilToInt(pinRadius / cellSize));
        for (int x = -rad; x <= rad; x++)
            for (int z = -rad; z <= rad; z++) pinnedCells.Add(CellKey(cx + x, cz + z));
    }

    /// <summary>Görev nesnelerinin konumları: ServiceStop her zaman; MissionObstacle / FuelStation oyuncuya yakınsa.</summary>
    void ScanPins(Vector2 p, float now)
    {
        if (now >= findT)
        {
            // sahne taraması (dizi üretir, pahalı) seyrek; konum süzmesi aşağıda her taramada önbellekten yapılır
            findT = now + Mathf.Max(1f, pinFindInterval);
            stopsC = Object.FindObjectsByType<ServiceStop>(FindObjectsSortMode.None);
            obsC = Object.FindObjectsByType<MissionObstacle>(FindObjectsSortMode.None);
            fuelC = Object.FindObjectsByType<FuelStation>(FindObjectsSortMode.None);
        }
        staticPins.Clear();
        var stops = stopsC;
        for (int i = 0; i < stops.Length; i++) if (stops[i] != null) staticPins.Add(stops[i].transform.position);
        float r2 = pinNearDistance * pinNearDistance;
        var obs = obsC;
        for (int i = 0; i < obs.Length; i++)
        {
            if (obs[i] == null) continue;
            Vector3 q = obs[i].transform.position;
            if ((new Vector2(q.x, q.z) - p).sqrMagnitude <= r2) staticPins.Add(q);
        }
        var fuel = fuelC;
        for (int i = 0; i < fuel.Length; i++)
        {
            if (fuel[i] == null) continue;
            Vector3 q = fuel[i].transform.position;
            if ((new Vector2(q.x, q.z) - p).sqrMagnitude <= r2) staticPins.Add(q);
        }
    }

    // ------------------------------------------------------------------ açma / kapama
    static int CompareWork(Unit a, Unit b)
    {
        if (a.want != b.want) return a.want ? -1 : 1;          // önce açılacaklar
        return a.prio.CompareTo(b.prio);                       // en yakın önce
    }

    void SetWant(Unit u, bool w, float now)
    {
        if (u.want == w) return;
        u.want = w;
        u.changedAt = now;
        u.dirty = true;
        if (u.cursor >= 0) u.cursor = 0;                        // yarım uygulanıyordu: yeni hedefle baştan
        if (!u.inWork) { u.inWork = true; work.Add(u); }
        workDirty = true;
    }

    void Process()
    {
        if (work.Count == 0) return;
        var mr = MapRuntime.I;
        bool play = InPlay(mr);
        int budget = play ? Mathf.Max(10, maxTogglesPerFrame) : Mathf.Max(10, maxTogglesPerFrame) * 4;
        double limit = (play ? maxMillisPerFrame : maxMillisPerFrame * 3f);
        sw.Restart();
        int wi = 0;
        while (wi < work.Count && budget > 0)
        {
            var u = work[wi];
            if (u.cursor < 0) u.cursor = 0;
            bool w = u.want;
            var objs = u.objs;
            while (u.cursor < objs.Count && budget > 0)
            {
                var go = objs[u.cursor++];
                // zaman payı her gerçek SetActive'ten sonra ölçülür (bina gibi ağır nesneler 8'li gruplar halinde bütçeyi aşıyordu)
                if (go != null && go.activeSelf != w)
                {
                    go.SetActive(w); budget--;
                    if (sw.Elapsed.TotalMilliseconds > limit) budget = 0;
                }
                else if ((u.cursor & 63) == 0 && sw.Elapsed.TotalMilliseconds > limit) budget = 0;
            }
            if (u.cursor >= objs.Count)
            {
                u.applied = w; u.cursor = -1; u.dirty = false; u.inWork = false;
                work.RemoveAt(wi);
            }
            else break;
        }
    }

    void ApplyNow(Unit u, bool w)
    {
        for (int i = 0; i < u.objs.Count; i++)
        {
            var go = u.objs[i];
            if (go != null && go.activeSelf != w) go.SetActive(w);
        }
        u.applied = w; u.cursor = -1; u.dirty = false;
    }

    void EnsureLoadedImmediate(Vector3 pos, float radius)
    {
        float now = Time.unscaledTime;
        float r2 = radius * radius;
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            if (u.cat == Cat.Props || u.cat == Cat.Veg) continue;      // görsel süs: normal akışla gelir
            float qx = Mathf.Clamp(pos.x, u.minX, u.maxX), qz = Mathf.Clamp(pos.z, u.minZ, u.maxZ);
            float dx = qx - pos.x, dz = qz - pos.z;
            if (dx * dx + dz * dz > r2) continue;
            u.want = true; u.changedAt = now;
            if (u.applied && u.cursor < 0 && !u.dirty) continue;
            ApplyNow(u, true);
        }
    }

    void RestoreAll(float now)
    {
        for (int i = 0; i < units.Count; i++) SetWant(units[i], true, now);
        if (workDirty) { work.Sort(WorkCmp); workDirty = false; }
        restored = true;
    }

    void RestoreAllImmediate()
    {
        for (int i = 0; i < units.Count; i++)
        {
            var u = units[i];
            u.want = true; u.inWork = false;
            ApplyNow(u, true);
        }
        work.Clear();
        restored = true;
    }
}
