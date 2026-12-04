using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Haritayı (SampleScene) oyuna bağlar: aracı ve kamerayı bulur, yol ağını çıkarır, aracı dondurur / yerleştirir,
/// menü kamerasını (dönen sinematik çekimler) ve oyun kamerasını yönetir, gün batımı / gece ayarını uygular.
/// </summary>
public class MapRuntime : MonoBehaviour
{
    public static MapRuntime I { get; private set; }

    public Transform Car;
    public Rigidbody Rb;
    public Camera Cam;
    public CameraFollow Follow;
    [System.NonSerialized] public RoadGraph Graph;
    public int SpawnNode = -1;
    public Vector3 SpawnPos;
    public Quaternion SpawnRot = Quaternion.identity;
    public Texture2D MinimapTex;
    public readonly List<Vector3> FuelSpots = new List<Vector3>();
    public Vector3 MapCenter;

    public bool HasCar { get { return Car != null && Rb != null; } }
    public bool Frozen { get { return frozen; } }

    public enum CamState { Menu, Play }
    public CamState camState = CamState.Menu;

    bool frozen;
    float pivotHeight = 1f;
    const float Lift = 0.01f;
    Vector3 initPos;
    Quaternion initRot;
    float origDist = 8f, origHeight = 4f, baseFov = 60f;
    Light sun;
    Quaternion sunRot;
    float sunIntensity = 1f;
    Color sunColor = Color.white;
    float ambientIntensity = 1f;
    Material skyMat;
    float skyExposure = 1f;
    Color skyTint = Color.gray;
    int timeOfDay;
    Color bgColor;
    CameraClearFlags clearFlags;

    // menü kamerası
    int menuShot;
    float angle = 25f;
    float curR = 13f, curH = 4.2f, curFov = 42f, curShift = 3.6f, curLookY = 1.3f, curSpeed = 6f;
    Vector3 curCenter;
    bool camInit;
    // oyun içi kamera modları
    public static readonly string[] CamNames = { "Takip", "Uzak", "Yüksek", "Kaput", "Kabin", "Sinematik" };
    public const int CamCount = 6;
    int camMode;
    float baseNear = 0.3f;
    float cineT;
    CarDims dims;
    bool dimsOk;
    Transform sceneVan;          // sahnede hazır duran servis (Serbest Mod haritası)
    Transform steerPivot;        // iç kamerada dönen direksiyon
    Vector3 steerAxis = Vector3.back;
    public bool InMission;       // Görev haritası (City) mi?
    public Vector3 SpawnBase;    // başlangıç noktasının zemini
    public int VehicleId { get; private set; }
    public VehicleSpec Spec { get { return Vehicles.Get(VehicleId); } }
    // hava
    Transform rainGo;
    ParticleSystem rainPs;
    bool fogOn;
    FogMode fogMode0;
    Color fogColor0;
    float fogStart0, fogEnd0;
    AmbientMode ambMode0;
    Color ambLight0;
    int weather;
    Vector3 smoothCamPos;
    float camDist;

    struct Shot { public float r, h, fov, speed, shift, lookY; public int center; }
    // center: 0 araç, 1 şehir merkezi
    static readonly Shot[] Shots =
    {
        new Shot { r = 17f,  h = 5.2f, fov = 40f, speed = 4f,  shift = 2.7f, lookY = 1.2f, center = 0 },   // 0 ana sayfa
        new Shot { r = 46f,  h = 26f,  fov = 55f, speed = 3.5f, shift = 0f,   lookY = 0f,   center = 0 },   // 1 geniş
        new Shot { r = 13.5f, h = 3.4f, fov = 38f, speed = 9f, shift = -3.3f, lookY = 1.2f, center = 0 },   // 2 garaj (araç solda, sağda panel)
        new Shot { r = 175f, h = 100f, fov = 50f, speed = 3.5f, shift = 0f,  lookY = 0f,   center = 1 },   // 3 giriş (şehir üstü)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; }

    public static MapRuntime Ensure()
    {
        if (I != null) return I;
        var go = new GameObject("MapRuntime");
        I = go.AddComponent<MapRuntime>();
        I.Init();
        PostFx.Ensure();
        return I;
    }

    // ------------------------------------------------------------------ kurulum
    void Init()
    {
        InMission = SceneRouter.InMissionScene;

        // sahnede hazır araç (Serbest Mod haritası)
        GameObject tagged = null;
        try { tagged = GameObject.FindWithTag("Player"); } catch (UnityException) { }
        var cc = Object.FindFirstObjectByType<CarController>();
        Transform found = null;
        if (cc != null) found = cc.transform;
        else if (tagged != null && tagged.GetComponent<Rigidbody>() != null) found = tagged.transform;
        if (found != null && found.GetComponent<Rigidbody>() == null) found = null;

        // kamera
        Cam = Camera.main;
        if (Cam == null) Cam = Object.FindFirstObjectByType<Camera>();
        if (Cam != null)
        {
            Follow = Cam.GetComponent<CameraFollow>();
            if (Follow == null) { Follow = Cam.gameObject.AddComponent<CameraFollow>(); Follow.enabled = false; }
            baseFov = Cam.fieldOfView;
            baseNear = Cam.nearClipPlane;
            bgColor = Cam.backgroundColor;
            clearFlags = Cam.clearFlags;
            origDist = Follow.distance; origHeight = Follow.height;
            if (Object.FindFirstObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();
        }

        // güneş
        sun = RenderSettings.sun;
        if (sun == null)
        {
            var ls = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < ls.Length; i++) if (ls[i].type == LightType.Directional) { sun = ls[i]; break; }
        }
        if (sun != null) { sunRot = sun.transform.rotation; sunIntensity = sun.intensity; sunColor = sun.color; }
        ambientIntensity = RenderSettings.ambientIntensity;
        ambMode0 = RenderSettings.ambientMode;
        ambLight0 = RenderSettings.ambientLight;
        fogOn = RenderSettings.fog; fogMode0 = RenderSettings.fogMode; fogColor0 = RenderSettings.fogColor;
        fogStart0 = RenderSettings.fogStartDistance; fogEnd0 = RenderSettings.fogEndDistance;
        if (RenderSettings.skybox != null)
        {
            skyMat = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyMat;
            if (skyMat.HasProperty("_Exposure")) skyExposure = skyMat.GetFloat("_Exposure");
            if (skyMat.HasProperty("_Tint")) skyTint = skyMat.GetColor("_Tint");
        }

        if (InMission)
        {
            // Görev haritasında araç yoktur; level başlarken VehicleFactory ile kurulur. Yol ağı level rotalarından çıkarılır.
            BuildMissionGraph();
            SetTimeOfDay(0);
            return;
        }

        if (found == null)
        {
            Debug.LogWarning("MapRuntime: araç bulunamadı (CarController / Player etiketi). Arayüz menü modunda çalışacak.");
            return;
        }
        sceneVan = found;
        initPos = found.position;
        initRot = found.rotation;
        BindCar(found);
        Freeze(true);

        // yol ağı
        Graph = new RoadGraph();
        bool ok = false;
        try { ok = Graph.Build(Car); }
        catch (System.Exception e) { Debug.LogWarning("RoadGraph hatası: " + e.Message); ok = false; }

        SpawnRot = Quaternion.Euler(0f, initRot.eulerAngles.y, 0f);
        if (ok)
        {
            SpawnNode = Graph.Nearest(initPos);
            if (SpawnNode < 0) ok = false;
        }
        if (ok)
        {
            SpawnBase = Graph.P[SpawnNode];
            MapCenter = new Vector3(Graph.MinX + Graph.Span * 0.5f, Graph.P[SpawnNode].y, Graph.MinZ + Graph.Span * 0.5f);
            RefreshSpawn();
            MinimapTex = Graph.BuildMinimap(1024);
            FindFuelSpots();
        }
        else
        {
            RaycastHit h;
            Vector3 gp = initPos - Vector3.up * pivotHeight;
            if (Physics.Raycast(new Vector3(initPos.x, initPos.y + 200f, initPos.z), Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(Car))
                gp = h.point;
            SpawnBase = gp;
            RefreshSpawn();
            MapCenter = gp;
            Graph = null;
        }
        PlaceCar(SpawnPos, SpawnRot);
        if (Cam != null) { camInit = false; }
        SetTimeOfDay(0);
    }

    /// <summary>Görev şehrinin yol ağı: tüm level rotaları + durak noktaları.</summary>
    void BuildMissionGraph()
    {
        Graph = null;
        try
        {
            var paths = new List<List<Vector3>>();
            int n = Missions.Count;
            for (int i = 1; i <= n; i++)
            {
                var d = Missions.Get(i);
                if (d == null) continue;
                var pl = new List<Vector3>();
                if (d.routePath != null && d.routePath.Count > 1) pl.AddRange(d.routePath);
                else pl.AddRange(d.RoutePositions());
                paths.Add(pl);
            }
            var g = new RoadGraph();
            if (paths.Count > 0 && g.BuildFromPaths(paths))
            {
                Graph = g;
                MapCenter = new Vector3(g.MinX + g.Span * 0.5f, 0f, g.MinZ + g.Span * 0.5f);
                MinimapTex = g.BuildMinimap(1024);
                var d1 = Missions.Get(1);
                SpawnBase = d1 != null ? d1.start.position : Vector3.zero;
                SpawnNode = g.Nearest(SpawnBase);
                RefreshSpawn();
                FindFuelSpots();
            }
            else Debug.LogWarning("Görev haritası için yol ağı kurulamadı (level katalogu bulunamadı mı?).");
        }
        catch (System.Exception e) { Debug.LogWarning("Görev yol ağı hatası: " + e.Message); Graph = null; }
    }

    /// <summary>Aracı oyuna bağlar: fizik düzeltmeleri, ışık, boya, ses, direksiyon, kamera hedefi.</summary>
    void BindCar(Transform car)
    {
        Car = car;
        Rb = car.GetComponent<Rigidbody>();
        if (Rb == null) { Car = null; return; }
        var vi = car.GetComponent<VehicleInfo>();
        if (vi == null) { vi = car.gameObject.AddComponent<VehicleInfo>(); vi.id = 0; }
        VehicleId = vi.id;
        FixWheels();
        pivotHeight = Mathf.Max(0.05f, MeasurePivotHeight());
        dims = CarDims.Measure(Car); dimsOk = true;
        if (Car.GetComponent<VehicleColorApplier>() == null) Car.gameObject.AddComponent<VehicleColorApplier>();
        if (Car.GetComponent<VehicleCollisionReporter>() == null) Car.gameObject.AddComponent<VehicleCollisionReporter>();
        VehicleLights.Ensure(Car);
        VehicleSound.Attach(Car);
        steerPivot = null;
        try { steerPivot = VehicleCabin.BuildSteering(Car, Spec, out steerAxis); }
        catch (System.Exception e) { Debug.LogWarning("Direksiyon bağlanamadı: " + e.Message); steerPivot = null; }
        if (Follow != null) Follow.target = Car;
        RefreshSpawn();
        RefreshCarLook();
    }

    /// <summary>Zemin noktası + aracın alt yüksekliği = doğma konumu.</summary>
    void RefreshSpawn() { SpawnPos = SpawnBase + Vector3.up * (pivotHeight + Lift); }

    // ------------------------------------------------------------------ araç seçimi
    /// <summary>Seçili aracı sahneye koyar (yoksa kurar, farklıysa değiştirir). Model yoksa mevcut araç kalır.</summary>
    public void SetVehicle(int id)
    {
        id = Mathf.Clamp(id, 0, Vehicles.Count - 1);
        if (HasCar && VehicleId == id && (id != 0 || Car == sceneVan || sceneVan == null)) return;

        Vector3 pos = HasCar ? Car.position : SpawnPos;
        Quaternion rot = HasCar ? Quaternion.Euler(0f, Car.eulerAngles.y, 0f) : SpawnRot;
        bool wasFrozen = !HasCar || frozen;

        Transform made = null;
        if (id == 0 && sceneVan != null)
        {
            made = sceneVan;
            made.gameObject.SetActive(true);
        }
        else
        {
            made = VehicleFactory.Create(id, pos + Vector3.up * 0.5f, rot);
            if (made == null) { UIToast.Show(Vehicles.Get(id).name + " modeli bulunamadı (glb dosyasını içe aktar).", "warning", Theme.Red); return; }
        }

        var old = Car;
        if (old != null && old != made)
        {
            old.gameObject.SetActive(false);
            if (old != sceneVan) Destroy(old.gameObject);
        }
        BindCar(made);
        if (!HasCar) return;
        PlaceCar(old != null ? pos : SpawnPos, rot);
        Freeze(wasFrozen);
        SetTimeOfDay(timeOfDay);
        if (camState == CamState.Play) ApplyCamPreset(camMode);
    }

    public bool CabinAvailable { get { return HasCar && Spec.cabin; } }

    /// <summary>Oyun kamerası şu an iç kamera (kabin) mı? Yan aynalar yalnızca bu durumda çizilir.</summary>
    public bool CabinCameraActive { get { return camState == CamState.Play && camMode == 4 && CabinAvailable; } }

    /// <summary>Görev başlamadan: level başlangıç noktası, yönü ve dünyayı (saat, hava) hazırlar.</summary>
    public void PrepareMission(int level)
    {
        var d = Missions.Get(level);
        if (d == null) return;
        Vector3 s = d.start.position;
        Vector3 gp = s;
        RaycastHit h;
        if (Physics.Raycast(new Vector3(s.x, s.y + 200f, s.z), Vector3.down, out h, 600f, ~0, QueryTriggerInteraction.Ignore) && (Car == null || !h.collider.transform.IsChildOf(Car)))
            gp = h.point;
        SpawnBase = gp;
        SpawnRot = Quaternion.Euler(0f, Missions.StartYaw(d), 0f);
        SpawnNode = Graph != null && Graph.Valid ? Graph.Nearest(s) : -1;
        RefreshSpawn();
        SetTimeOfDay(Missions.TimeOfDayIndex(d));
        SetWeather(d.weather == ServisMap.Levels.Weather.Clear ? 0 : (d.weather == ServisMap.Levels.Weather.Rain ? 1 : 2));
    }

    /// <summary>
    /// Haritadaki aracın tekerlek ayarları eksik olabiliyor (Suspension Distance = 0 ise süspansiyon çalışmaz ve fizik çöker).
    /// Değerler geçersizse makul değerlerle düzeltir.
    /// </summary>
    void FixWheels()
    {
        if (Rb.mass < 300f) Rb.mass = 2500f;
        var wcs = Car.GetComponentsInChildren<WheelCollider>(true);
        float corner = Rb.mass * 9.81f * 0.25f;   // tekerlek başına statik yük
        for (int i = 0; i < wcs.Length; i++)
        {
            var wc = wcs[i];
            if (wc.suspensionDistance < 0.05f) wc.suspensionDistance = 0.4f;
            var sp = wc.suspensionSpring;
            // yay: araç kendi ağırlığı altında süspansiyon yolunun tam ortasında dursun (araç havada / yerde kalmaz)
            sp.targetPosition = 1f;
            sp.spring = 2f * corner / wc.suspensionDistance;
            sp.damper = 0.4f * 2f * Mathf.Sqrt(sp.spring * corner / 9.81f);
            wc.suspensionSpring = sp;
            if (wc.mass < 1f) wc.mass = 20f;
            if (wc.radius < 0.05f) wc.radius = 0.4f;
        }
        Rb.interpolation = RigidbodyInterpolation.Interpolate;
        Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }

    /// <summary>Pivot noktasından en alttaki tekerleğin yere değdiği noktaya kadar yükseklik (dinlenme konumunda).</summary>
    float MeasurePivotHeight()
    {
        var wcs = Car.GetComponentsInChildren<WheelCollider>();
        if (wcs.Length >= 2)
        {
            float low = float.MaxValue;
            for (int i = 0; i < wcs.Length; i++)
            {
                var wc = wcs[i];
                float sy = Mathf.Abs(wc.transform.lossyScale.y);
                float cy = wc.transform.TransformPoint(wc.center).y;
                float bottom = cy - wc.suspensionDistance * 0.5f * sy - wc.radius * sy;
                if (bottom < low) low = bottom;
            }
            float h = Car.position.y - low;
            if (h > 0.05f && h < 6f) return h;
        }
        var rs = Car.GetComponentsInChildren<Renderer>();
        bool has = false;
        Bounds b = new Bounds();
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] is ParticleSystemRenderer || rs[i] is TrailRenderer) continue;
            if (!has) { b = rs[i].bounds; has = true; } else b.Encapsulate(rs[i].bounds);
        }
        if (!has) return 1f;
        return Car.position.y - b.min.y;
    }

    void FindFuelSpots()
    {
        FuelSpots.Clear();
        var rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var centers = new List<Vector3>();
        for (int i = 0; i < rs.Length; i++)
        {
            Transform t = rs[i].transform;
            int depth = 0;
            bool match = false;
            while (t != null && depth < 4)
            {
                string n = t.name;
                if (n.IndexOf("gas_station", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("gas station", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("benzin", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("petrol", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("akaryak", System.StringComparison.OrdinalIgnoreCase) >= 0) { match = true; break; }
                t = t.parent;
                depth++;
            }
            if (match)
            {
                Vector3 bc = rs[i].bounds.center;
                bool dup = false;
                for (int k = 0; k < centers.Count; k++) { Vector3 dd = centers[k] - bc; dd.y = 0f; if (dd.sqrMagnitude < 1600f) { dup = true; break; } }
                if (!dup && centers.Count < 60) centers.Add(bc);
            }
        }
        foreach (var c in centers)
        {
            int n = Graph.Nearest(c);
            if (n < 0) continue;
            Vector3 p = Graph.P[n];
            Vector3 d = p - c; d.y = 0f;
            if (d.magnitude > 90f) continue;
            bool near = false;
            for (int k = 0; k < FuelSpots.Count; k++)
            {
                Vector3 q = FuelSpots[k] - p; q.y = 0f;
                if (q.magnitude < 70f) { near = true; break; }
            }
            if (!near) FuelSpots.Add(p);
            if (FuelSpots.Count >= 3) break;
        }
        // yetersizse: birbirinden uzak noktalar
        int guard = 0;
        while (FuelSpots.Count < 3 && guard++ < 6)
        {
            int best = -1;
            float bs = -1f;
            for (int i = 0; i < Graph.Count; i += 7)
            {
                if (Graph.Comp[i] != Graph.MainComp || Graph.Margin[i] < 0.3f) continue;
                float m = Vector3.Distance(Graph.P[i], SpawnPos);
                for (int k = 0; k < FuelSpots.Count; k++) m = Mathf.Min(m, Vector3.Distance(Graph.P[i], FuelSpots[k]));
                if (m > bs) { bs = m; best = i; }
            }
            if (best < 0) break;
            FuelSpots.Add(Graph.P[best]);
        }
    }

    // ------------------------------------------------------------------ araç
    public void Freeze(bool v)
    {
        frozen = v;
        if (!HasCar) return;
        if (v)
        {
            Rb.isKinematic = false;
            Rb.linearVelocity = Vector3.zero;
            Rb.angularVelocity = Vector3.zero;
            Rb.isKinematic = true;
        }
        else
        {
            Rb.isKinematic = false;
            Rb.linearVelocity = Vector3.zero;
            Rb.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>4 tekerleğin altındaki zemini ölçer; araç zemine paralel ve tekerlekler yola değecek şekilde konumlanır.</summary>
    void AlignToGround(ref Vector3 pos, ref Quaternion rot)
    {
        var all = Car.GetComponentsInChildren<WheelCollider>(false);
        var wl = new System.Collections.Generic.List<WheelCollider>();
        for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].gameObject.name.StartsWith("WC_")) wl.Add(all[i]);
        if (wl.Count < 4) { wl.Clear(); wl.AddRange(all); }
        var wcs = wl.ToArray();
        if (wcs.Length < 4) return;
        Quaternion yawRot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
        Vector3[] pts = new Vector3[4];
        bool[] fr = new bool[4], rt = new bool[4];
        int n = 0;
        for (int i = 0; i < wcs.Length && n < 4; i++)
        {
            if (wcs[i] == null) continue;
            Vector3 lp = Car.InverseTransformPoint(wcs[i].transform.position);
            lp.y = 0f;
            Vector3 wp = pos + yawRot * lp;
            var hits = Physics.RaycastAll(wp + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool found = false; Vector3 hp = wp;
            for (int h = 0; h < hits.Length; h++)
            {
                if (hits[h].collider.transform.IsChildOf(Car)) continue;
                if (hits[h].normal.y < 0.6f) continue;
                if (hits[h].distance < best) { best = hits[h].distance; hp = hits[h].point; found = true; }
            }
            if (!found) return;
            fr[n] = lp.z > (dims.axleF + dims.axleR) * 0.5f; rt[n] = lp.x > 0f; pts[n++] = hp;
        }
        if (n < 4) return;
        // wcs sırası: ön/arka, sol/sağ karışık olabilir; düzlemi en küçük kareler yerine iki çaprazdan kur
        Vector3 center = (pts[0] + pts[1] + pts[2] + pts[3]) * 0.25f;
        Vector3 fwdV = Vector3.zero, rightV = Vector3.zero;
        for (int i = 0; i < 4; i++)
        {
            fwdV += fr[i] ? pts[i] : -pts[i];
            rightV += rt[i] ? pts[i] : -pts[i];
        }
        Vector3 normal = Vector3.Cross(fwdV, rightV);
        if (normal.sqrMagnitude < 1e-6f) return;
        normal.Normalize();
        if (normal.y < 0f) normal = -normal;
        if (normal.y < 0.85f) normal = Vector3.Slerp(Vector3.up, normal, 0.5f).normalized;
        rot = Quaternion.FromToRotation(Vector3.up, normal) * yawRot;
        pos = center + normal * (pivotHeight + Lift);
    }

    public void PlaceCar(Vector3 pos, Quaternion rot)
    {
        if (!HasCar) return;
        try { AlignToGround(ref pos, ref rot); } catch (System.Exception) { }
        bool wasFrozen = frozen;
        Rb.isKinematic = false;
        Rb.linearVelocity = Vector3.zero;
        Rb.angularVelocity = Vector3.zero;
        Rb.position = pos;
        Rb.rotation = rot;
        Car.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
        if (wasFrozen) { Rb.isKinematic = true; snapFrames = 4; }
    }

    int snapFrames;

    /// <summary>
    /// Donuk (bekleyen) araçta tekerlek görüntüsünün lastik altını gerçek zemine oturtur. Tekerlek collider yarıçapı ile lastik modeli
    /// farklıysa ya da süspansiyon donukken uzamışsa araç havada görünüyordu; ölçüp aracı o kadar indirir/kaldırır.
    /// </summary>
    void GroundSnapStep()
    {
        if (snapFrames <= 0) return;
        snapFrames--;
        if (snapFrames > 0 || !HasCar || !frozen) return;
        var cc = Car.GetComponent<CarController>();
        if (cc == null) return;
        Transform[] ms = { cc.frontLeftMesh, cc.frontRightMesh, cc.rearLeftMesh, cc.rearRightMesh };
        float sum = 0f; int n = 0;
        for (int i = 0; i < ms.Length; i++)
        {
            if (ms[i] == null) continue;
            var rs = ms[i].GetComponentsInChildren<Renderer>();
            bool has = false; float low = 0f;
            for (int k = 0; k < rs.Length; k++)
            {
                if (rs[k] is ParticleSystemRenderer || rs[k] is TrailRenderer) continue;
                float y = rs[k].bounds.min.y;
                if (!has || y < low) { low = y; has = true; }
            }
            if (!has) continue;
            var c = ms[i].position;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(c.x, low + 1.5f, c.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue, gy = 0f; bool found = false;
            for (int h = 0; h < hits.Length; h++)
            {
                if (hits[h].collider.transform.IsChildOf(Car) || hits[h].normal.y < 0.6f) continue;
                if (hits[h].distance < best) { best = hits[h].distance; gy = hits[h].point.y; found = true; }
            }
            if (!found) continue;
            sum += low - gy; n++;
        }
        if (n < 2) return;
        float gap = sum / n;
        if (Mathf.Abs(gap) < 0.008f || Mathf.Abs(gap) > 0.5f) return;
        Vector3 p = Car.position - Vector3.up * gap;
        Rb.position = p;
        Car.position = p;
        Physics.SyncTransforms();
    }

    public void ResetToSpawn() { PlaceCar(SpawnPos, SpawnRot); }

    /// <summary>Aracı bulunduğu yolun üstüne, düz olarak koyar (devrilince / sıkışınca).</summary>
    public void RecoverCar()
    {
        if (!HasCar) return;
        Vector3 pos = Car.position;
        float yaw = Car.eulerAngles.y;
        if (Graph != null && Graph.Valid)
        {
            int n = Graph.Nearest(pos);
            if (n >= 0) pos = Graph.P[n] + Vector3.up * (pivotHeight + Lift);
            else pos += Vector3.up * 2f;
        }
        else pos += Vector3.up * 2f;
        PlaceCar(pos, Quaternion.Euler(0f, yaw, 0f));
    }

    /// <summary>Garajda seçili stikeri ekranda sürüklenen mesafeye göre kaydırır.</summary>
    public void MoveDecal(int index, Vector2 px)
    {
        if (!HasCar) return;
        var a = Car.GetComponent<VehicleColorApplier>();
        if (a != null) a.MoveDecal(index, ScreenDragToWorld(px));
    }

    /// <summary>Stiker konum/boyut/dönüş değişti: nesneleri yerinde güncelle.</summary>
    public void RefreshDecals()
    {
        if (!HasCar) return;
        var a = Car.GetComponent<VehicleColorApplier>();
        if (a != null) a.RefreshDecalPlacement();
    }

    public void RefreshCarLook()
    {
        if (!HasCar) return;
        var a = Car.GetComponent<VehicleColorApplier>();
        if (a != null) a.Apply();
    }

    // ------------------------------------------------------------------ kamera
    public void SetMenuShot(int shot)
    {
        int ns = Mathf.Clamp(shot, 0, Shots.Length - 1);
        if (ns != menuShot) GarageReset();
        menuShot = ns;
    }

    // ---- garajda elle döndürme (fare / dokunmatik sürükleme)
    public bool GarageManual;
    float manualAngle, manualH, manualZoom = 1f;

    public void GarageReset() { GarageManual = false; manualH = 0f; manualZoom = 1f; }

    /// <summary>Sürükleme: yatay = aracın etrafında 360°, dikey = kamera yüksekliği.</summary>
    public void GarageRotate(float dAngle, float dHeight)
    {
        if (!GarageManual) { GarageManual = true; manualAngle = angle; }
        manualAngle += dAngle;
        manualH = Mathf.Clamp(manualH + dHeight, -1.8f, 6f);
    }

    public void GarageZoom(float delta)
    {
        if (!GarageManual) { GarageManual = true; manualAngle = angle; }
        manualZoom = Mathf.Clamp(manualZoom * (1f - delta), 0.45f, 1.5f);
    }

    /// <summary>Kamerayı aracın bir yüzüne çevirir: 0 kaput, 1 sol, 2 sağ, 3 arka.</summary>
    public void GarageFaceZone(int zone)
    {
        if (!HasCar) return;
        float y = Car.eulerAngles.y;
        GarageManual = true;
        manualZoom = 0.62f;
        switch (zone)
        {
            case 0: manualAngle = y; manualH = 2.2f; break;
            case 1: manualAngle = y - 90f; manualH = 0.2f; break;
            case 2: manualAngle = y + 90f; manualH = 0.2f; break;
            default: manualAngle = y + 180f; manualH = 0.2f; break;
        }
        manualAngle = Mathf.Round(manualAngle * 100f) / 100f;
    }

    /// <summary>Ekranda sürüklenen piksel mesafesini aracın bulunduğu derinlikte dünya uzayına çevirir.</summary>
    public Vector3 ScreenDragToWorld(Vector2 px)
    {
        if (Cam == null || !HasCar) return Vector3.zero;
        float dist = Vector3.Distance(Cam.transform.position, Car.position);
        float mpp = 2f * dist * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1f, Screen.height);
        return (Cam.transform.right * px.x + Cam.transform.up * px.y) * mpp;
    }

    float ManualClear(Vector3 tgt, Vector3 pos)
    {
        Vector3 d = pos - tgt;
        float len = d.magnitude;
        if (len < 0.5f) return 1f;
        int n = Physics.SphereCastNonAlloc(tgt, 0.5f, d / len, clearHits, len, ~0, QueryTriggerInteraction.Ignore);
        float best = len;
        for (int i = 0; i < n; i++)
        {
            var hh = clearHits[i];
            if (hh.collider == null || hh.distance <= 0.01f) continue;
            if (Car != null && hh.collider.transform.IsChildOf(Car)) continue;
            if (hh.normal.y > 0.7f) continue;
            if (hh.distance < best) best = hh.distance;
        }
        return Mathf.Clamp(best / len - 0.04f, 0.3f, 1f);
    }

    public void EnterMenuCamera(int shot)
    {
        SetMenuShot(shot);
        MenuOrbit = false;
        camState = CamState.Menu;
        if (Follow != null) Follow.enabled = false;
        if (Cam != null) { Cam.clearFlags = clearFlags; Cam.nearClipPlane = baseNear; }
    }

    public void EnterPlayCamera()
    {
        camState = CamState.Play;
        MenuOrbit = false;
        if (Cam == null) return;
        ApplyCamPreset(GameData.D.camMode);
        SnapFollow();
    }

    public int CamMode { get { return camMode; } }

    /// <summary>0 Takip, 1 Uzak, 2 Yüksek, 3 Kaput, 4 Kabin, 5 Sinematik</summary>
    public void ApplyCamPreset(int mode)
    {
        camMode = Mathf.Clamp(mode, 0, CamCount - 1);
        if (camMode == 4 && !CabinAvailable) camMode = 3;   // bu araçta iç kamera yok: kaput kamerası
        bool chase = camMode <= 2;
        if (Follow != null)
        {
            float bd = VehicleSpec.ChaseDist, bh = VehicleSpec.ChaseHeight;
            if (camMode == 1) { Follow.distance = bd * 1.7f; Follow.height = bh * 1.5f; }
            else if (camMode == 2) { Follow.distance = bd * 0.9f; Follow.height = bh * 2.4f; }
            else { Follow.distance = bd; Follow.height = bh; }
            Follow.target = Car;
            Follow.enabled = chase && camState == CamState.Play;
        }
        if (Cam != null) Cam.nearClipPlane = camMode == 4 ? 0.04f : (camMode == 3 ? 0.08f : baseNear);
        if (camState == CamState.Play)
        {
            if (chase) SnapFollow(); else { smoothCamPos = Cam != null ? Cam.transform.position : Vector3.zero; PositionCustomCamera(0f, true); }
        }
    }

    /// <summary>Kaput / Kabin / Sinematik kameraları.</summary>
    void PositionCustomCamera(float dt, bool snap)
    {
        if (!HasCar || Cam == null) return;
        if (!dimsOk) { dims = CarDims.Measure(Car); dimsOk = true; }
        Transform c = Cam.transform;
        float steer = Car.GetComponent<CarController>() != null ? Car.GetComponent<CarController>().SteerSmoothed : 0f;
        if (camMode == 3)
        {
            Vector3 lp = new Vector3(0f, dims.lowY + 1.12f, dims.front - 0.1f);
            c.position = Car.TransformPoint(lp);
            c.rotation = Car.rotation * Quaternion.Euler(3f, steer * 5f, 0f);
        }
        else if (camMode == 4)
        {
            var sp = Spec;
            c.position = Car.TransformPoint(sp.eye);
            c.rotation = Car.rotation * Quaternion.Euler(sp.eyePitch, steer * 7f, -steer * 1.2f);
        }
        else
        {
            cineT += dt;
            float yaw = Car.eulerAngles.y + 180f + Mathf.Sin(cineT * 0.22f) * 75f;
            float r = 8.5f + Mathf.Sin(cineT * 0.17f) * 2.5f;
            float h = 2.2f + (Mathf.Sin(cineT * 0.13f) * 0.5f + 0.5f) * 2.6f;
            Vector3 center = Car.position + Vector3.up * 1.2f;
            Vector3 want = center + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * r + Vector3.up * h;
            smoothCamPos = snap ? want : Vector3.Lerp(smoothCamPos, want, 1f - Mathf.Exp(-4f * dt));
            // araç ile kamera arasında duvar varsa yaklaş
            Vector3 dirTo = smoothCamPos - center;
            float len = dirTo.magnitude;
            Vector3 pos = smoothCamPos;
            RaycastHit hit;
            if (len > 0.5f && Physics.SphereCast(center, 0.4f, dirTo / len, out hit, len, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(Car))
                pos = center + dirTo / len * Mathf.Max(2.5f, hit.distance - 0.3f);
            c.position = pos;
            c.rotation = Quaternion.LookRotation(center - pos);
        }
    }

    void SnapFollow()
    {
        if (Cam == null || Follow == null || Car == null) return;
        Vector3 desired = Car.position - Car.forward * Follow.distance + Vector3.up * Follow.height;
        Cam.transform.position = desired;
        Vector3 look = Car.position + Vector3.up * 1.5f;
        Cam.transform.rotation = Quaternion.LookRotation(look - desired);
        Cam.fieldOfView = baseFov;
    }

    int giApplied;
    bool giDirty;

    void LateUpdate()
    {
        GroundSnapStep();
        if (giDirty)
        {
            giDirty = false;
            try { DynamicGI.UpdateEnvironment(); } catch (System.Exception) { }
        }
        if (Cam == null) return;
        float dt = Time.unscaledDeltaTime;
        if (camState == CamState.Menu) UpdateMenuCamera(dt);
        else
        {
            // hıza göre görüş açısı
            float spd = HasCar && !Rb.isKinematic ? Rb.linearVelocity.magnitude * 3.6f : 0f;
            if (camMode >= 3) PositionCustomCamera(dt, false);
            if (steerPivot != null)
            {
                var cc2 = Car != null ? Car.GetComponent<CarController>() : null;
                float st = cc2 != null ? cc2.SteerSmoothed : 0f;
                steerPivot.localRotation = Quaternion.AngleAxis(st * 450f, steerAxis);   // sağa çevirince direksiyon sürücüye göre saat yönünde
            }
            if (rainGo != null && Cam != null) rainGo.position = Cam.transform.position + Vector3.up * 14f;
            float fovBase = camMode == 3 ? 72f : (camMode == 4 ? Spec.eyeFov : (camMode == 5 ? baseFov - 6f : baseFov));
            float target = fovBase + Mathf.Clamp(spd, 0f, 120f) * (camMode == 4 ? 0.05f : 0.09f);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, target, 1f - Mathf.Exp(-3f * dt));
        }
    }

    static readonly RaycastHit[] clearHits = new RaycastHit[24];

    /// <summary>Hedeften kameraya yol ne kadar açık (0-1). Bellek ayırmaz.</summary>
    float Clearance(Vector3 center, Vector3 tgt, float ang, float r, float h)
    {
        float a = ang * Mathf.Deg2Rad;
        Vector3 pos = center + new Vector3(Mathf.Sin(a) * r, h, Mathf.Cos(a) * r);
        Vector3 d = pos - tgt;
        float dist = d.magnitude;
        if (dist < 0.5f) return 1f;
        int n = Physics.SphereCastNonAlloc(tgt, 0.8f, d / dist, clearHits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = dist;
        for (int i = 0; i < n; i++)
        {
            var hh = clearHits[i];
            if (hh.collider == null || hh.distance <= 0.01f) continue;
            if (Car != null && hh.collider.transform.IsChildOf(Car)) continue;
            if (hh.normal.y > 0.7f) continue; // zemin/yol
            if (hh.distance < best) best = hh.distance;
        }
        return Mathf.Clamp01((best - 0.5f) / dist);
    }

    // Menü kamerası: engelsiz açıları bir kez tarar; engelsiz yay tam daireyse yavaşça döner,
    // değilse o yay içinde yumuşakça sağa-sola salınır. Karede fizik taraması yapılmaz, yön ani değişmez.
    /// <summary>Menü kamerasının şehir etrafında yavaşça dönmesine izin verir (yalnızca Serbest Mod ekranı açıkken MenuUI açar).</summary>
    public bool MenuOrbit;
    int arcShot = -1;
    Vector3 arcCenter;
    bool arcOrbit = true;
    float arcMid, arcAmp, swayPhase, cachedClear = 1f;

    void ComputeArc(Shot s, Vector3 center)
    {
        arcShot = menuShot;
        arcCenter = center;
        arcOrbit = true; arcAmp = 0f; cachedClear = 1f; swayPhase = 0f;
        if (s.center == 1 || !HasCar) return;   // şehir üstü çekimde engel yok
        Vector3 tgt = center + Vector3.up * (s.lookY + 0.8f);
        const int N = 36;
        float[] c = new float[N];
        int clearCount = 0;
        int bestIdx = 0;
        for (int i = 0; i < N; i++)
        {
            c[i] = Clearance(center, tgt, i * (360f / N), s.r, s.h);
            if (c[i] >= 0.97f) clearCount++;
            if (c[i] > c[bestIdx]) bestIdx = i;
        }
        if (clearCount == N) return;   // her yön açık: tam daire
        arcOrbit = false;
        if (clearCount == 0)
        {
            arcMid = bestIdx * (360f / N);
            cachedClear = c[bestIdx];   // en açık yön, mesafe kısalır
            return;
        }
        // en uzun açık yay (dairesel)
        int bestStart = -1, bestLen = 0;
        for (int st = 0; st < N; st++)
        {
            if (c[st] < 0.97f || c[(st + N - 1) % N] >= 0.97f) continue;   // yayın başlangıcı
            int len = 0;
            while (len < N && c[(st + len) % N] >= 0.97f) len++;
            if (len > bestLen) { bestLen = len; bestStart = st; }
        }
        float step = 360f / N;
        float span = (bestLen - 1) * step;
        arcMid = bestStart * step + span * 0.5f;
        arcAmp = Mathf.Clamp(span * 0.5f - step, 0f, 70f);   // uçlardan bir adım içeride kal
    }

    void UpdateMenuCamera(float dt)
    {
        var s = Shots[menuShot];
        Vector3 center = s.center == 1 ? MapCenter : (HasCar ? Car.position : MapCenter);
        float k = 1f - Mathf.Exp(-2.2f * dt);
        bool justInit = !camInit;
        if (!camInit)
        {
            camInit = true;
            arcShot = -1;
            curR = s.r; curH = s.h; curFov = s.fov; curShift = s.shift; curLookY = s.lookY; curSpeed = s.speed;
            curCenter = center;
        }
        curR = Mathf.Lerp(curR, s.r, k);
        curH = Mathf.Lerp(curH, s.h, k);
        curFov = Mathf.Lerp(curFov, s.fov, k);
        curShift = Mathf.Lerp(curShift, s.shift, k);
        curLookY = Mathf.Lerp(curLookY, s.lookY, k);
        curSpeed = Mathf.Lerp(curSpeed, s.speed, k);
        curCenter = Vector3.Lerp(curCenter, center, k);
        if (arcShot != menuShot || (center - arcCenter).sqrMagnitude > 9f)
        {
            ComputeArc(s, center);
            if (justInit && !arcOrbit) angle = arcMid;   // ilk girişte engelsiz yaya doğrudan oturur
        }

        bool manual = menuShot == 2 && GarageManual;
        // Arka plan sabit: kamera yalnızca Serbest Mod ekranı açıkken (MenuOrbit) ya da garajda (araç vitrini, menuShot 2) döner.
        bool orbit = MenuOrbit || menuShot == 2;
        if (manual) angle = Mathf.LerpAngle(angle, manualAngle, 1f - Mathf.Exp(-9f * dt));
        else if (arcOrbit) { if (orbit) angle += curSpeed * dt; }
        else
        {
            float wantA = arcMid;
            if (orbit && arcAmp > 0.5f)
            {
                swayPhase += dt * Mathf.Max(0.5f, curSpeed * 0.6f) / Mathf.Max(arcAmp, 8f);
                wantA = arcMid + Mathf.Sin(swayPhase) * arcAmp;
            }
            angle = Mathf.LerpAngle(angle, wantA, 1f - Mathf.Exp(-2.5f * dt));
        }

        Vector3 tgt = curCenter + Vector3.up * (curLookY + 0.8f);
        float a = angle * Mathf.Deg2Rad;
        float rUse = manual ? curR * manualZoom : curR;
        float hUse = manual ? curH + manualH : curH;
        Vector3 pos = curCenter + new Vector3(Mathf.Sin(a) * rUse, hUse, Mathf.Cos(a) * rUse);
        {
            Vector3 toCam = pos - tgt;
            float want = manual ? ManualClear(tgt, pos) : Mathf.Clamp(cachedClear, 0.55f, 1f);
            camDist = camDist <= 0f ? want : Mathf.Lerp(camDist, want, 1f - Mathf.Exp(-(manual ? 9f : 4f) * dt));
            pos = tgt + toCam * camDist;
        }
        Vector3 dir = (curCenter - pos);
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        Vector3 look = curCenter + Vector3.up * curLookY - right * curShift;
        Cam.transform.position = pos;
        Cam.transform.rotation = Quaternion.LookRotation(look - pos);
        Cam.fieldOfView = curFov;
    }

    // ------------------------------------------------------------------ gün batımı / gece
    /// <summary>0 gündüz, 1 akşam, 2 gece</summary>
    public void SetTimeOfDay(int t)
    {
        timeOfDay = Mathf.Clamp(t, 0, 2);
        float sunX, intensityMul, ambient, exposure;
        Color col;
        switch (timeOfDay)
        {
            case 1: sunX = 9f; intensityMul = 0.8f; ambient = 0.65f; exposure = 0.7f; col = new Color(1f, 0.66f, 0.4f); break;
            case 2: sunX = -35f; intensityMul = 0.12f; ambient = 0.22f; exposure = 0.08f; col = new Color(0.45f, 0.55f, 1f); break;
            default: sunX = 0f; intensityMul = 1f; ambient = 1f; exposure = 1f; col = Color.white; break;
        }
        if (sun != null)
        {
            if (timeOfDay == 0) { sun.transform.rotation = sunRot; sun.color = sunColor; }
            else
            {
                Vector3 e = sunRot.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(sunX < 0f ? 30f : sunX, e.y, 0f);
                sun.color = col;
            }
            sun.intensity = sunIntensity * intensityMul * (weather == 2 ? 0.6f : (weather == 1 ? 0.78f : 1f));
        }
        if (ambMode0 == AmbientMode.Flat) RenderSettings.ambientLight = ambLight0 * ambient;
        else RenderSettings.ambientIntensity = ambientIntensity * ambient;
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.2f, 1f, ambient);
        if (skyMat != null && skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", skyExposure * exposure);
        if (skyMat != null && skyMat.HasProperty("_Tint"))
            skyMat.SetColor("_Tint", timeOfDay != 0 ? Color.Lerp(skyTint, col * 0.5f, 0.5f) : skyTint);
        if (Cam != null && RenderSettings.skybox == null)
        {
            Cam.backgroundColor = Color.Lerp(bgColor, new Color(0.02f, 0.03f, 0.08f), timeOfDay == 2 ? 0.9f : (timeOfDay == 1 ? 0.35f : 0f));
        }
        // DynamicGI.UpdateEnvironment Editor'de çok pahalıdır (saniyeler sürebilir): yalnızca saat değiştiyse ve kare başına bir kez çağrılır
        if (timeOfDay != giApplied) { giApplied = timeOfDay; giDirty = true; }
        SetHeadlights(timeOfDay > 0);
    }

    public int TimeOfDay { get { return timeOfDay; } }

    void SetHeadlights(bool on)
    {
        if (!HasCar) return;
        var vl = VehicleLights.Ensure(Car);
        if (vl != null) vl.AutoForTime(timeOfDay);
    }

    /// <summary>Bölümün saati: Görev level'inin kendi verisinden; Serbest Modda ayardan.</summary>
    public static int TimeForLevel(int mode, int level)
    {
        if (GameData.IsFree(mode)) return GameData.D.freeTime;
        return Missions.TimeOfDayIndex(Missions.Get(level));
    }

    // ------------------------------------------------------------------ hava (yağmur / sis)
    public int Weather { get { return weather; } }

    /// <summary>0 açık, 1 yağmur, 2 sağanak.</summary>
    public void SetWeather(int w)
    {
        weather = Mathf.Clamp(w, 0, 2);
        if (weather == 0)
        {
            RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode0; RenderSettings.fogColor = fogColor0;
            RenderSettings.fogStartDistance = fogStart0; RenderSettings.fogEndDistance = fogEnd0;
            if (rainPs != null) { var em0 = rainPs.emission; em0.rateOverTime = 0f; rainPs.Stop(); }
            SetTimeOfDay(timeOfDay);
            return;
        }
        bool heavy = weather == 2;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = timeOfDay == 2 ? new Color(0.03f, 0.04f, 0.06f) : new Color(0.55f, 0.58f, 0.62f);
        RenderSettings.fogStartDistance = 10f;
        float far = Cam != null ? Cam.farClipPlane * 0.95f : 600f;
        RenderSettings.fogEndDistance = Mathf.Min(heavy ? 260f : 520f, far);
        EnsureRain();
        if (rainPs != null)
        {
            var em = rainPs.emission;
            em.rateOverTime = heavy ? 2600f : 1200f;
            if (!rainPs.isPlaying) rainPs.Play();
        }
        SetTimeOfDay(timeOfDay);
    }

    void EnsureRain()
    {
        if (rainGo != null) return;
        try
        {
            var go = new GameObject("RainFx");
            rainGo = go.transform;
            rainGo.position = (Cam != null ? Cam.transform.position : Vector3.zero) + Vector3.up * 14f;
            rainPs = go.AddComponent<ParticleSystem>();
            rainPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rainPs.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = 0.06f;
            main.startColor = new Color(0.8f, 0.86f, 0.95f, 0.45f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4500;
            main.gravityModifier = 0f;
            var vel = rainPs.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(-24f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var shape = rainPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(42f, 1f, 42f);
            var em = rainPs.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 2.2f;
            pr.velocityScale = 0.04f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            if (sh != null)
            {
                var mat = new Material(sh);
                Color rc = new Color(0.8f, 0.86f, 0.95f, 0.5f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", rc);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", rc);
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
                pr.sharedMaterial = mat;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("Yağmur efekti kurulamadı: " + e.Message); rainGo = null; rainPs = null; }
    }
}
