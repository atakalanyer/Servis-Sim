using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyun kuralları: süre, puan, kombo, yolcu, yakıt, can. İki mod:
///  0 Görev Modu  : Salih'in 100 level'i (LevelData). Duraklar sırayla açılır; gidişte yolcu alınır ve varışta bırakılır,
///                  dönüşte yolcular araçta başlar, duraklarda iner. Varış noktasına ulaşınca görev biter.
///  1 Serbest Mod : süre / yakıt / hasar baskısı yok; istersen yolcu görevleri sürekli gelir.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum State { Ready, Playing, Paused, Ended }

    public static GameManager Instance { get; private set; }

    public State state = State.Ready;
    public int Mode, Level;
    public bool IsFree;
    public LevelDef def;
    public RoutePlan plan;

    public float timeLeft, elapsed;
    [Range(0f, 1f)] public float fuel = 1f;
    [Range(0f, 1f)] public float health = 1f;
    public int score, combo, maxCombo, delivered, onboard, picked, coinsTaken;
    public float meters;
    public float comboTimer;
    public const float ComboWindow = 22f;

    public Transform player;
    public Rigidbody playerRb;
    public RunResult result;
    public string endReason = "";

    public readonly List<ServiceStop> stops = new List<ServiceStop>();
    public readonly List<FuelStation> pumps = new List<FuelStation>();

    Transform stopRoot;
    Vector3 lastPos;
    float fuelDrain = 1f;
    float flipTimer, safeTimer, freeSpawnTimer;
    Vector3 lastSafePos;
    Quaternion lastSafeRot = Quaternion.identity;
    bool haveSafe;
    System.Random freeRnd;

    static RoutePlan pendingPlan;
    static int pendingMode, pendingLevel;

    public int TargetPassengers { get { return def.passengers; } }
    public bool IsPlaying { get { return state == State.Playing; } }

    /// <summary>Anlık hız (km/sa).</summary>
    public float SpeedKmh
    {
        get
        {
            if (playerRb == null || playerRb.isKinematic) return 0f;
            return playerRb.linearVelocity.magnitude * 3.6f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; pendingPlan = null; }

    public static GameManager Create(int mode, int level, RoutePlan plan)
    {
        if (Instance != null) { DestroyImmediate(Instance.gameObject); Instance = null; }
        pendingMode = mode;
        pendingLevel = level;
        pendingPlan = plan;
        var go = new GameObject("GameManager");
        return go.AddComponent<GameManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        Mode = pendingMode;
        Level = pendingLevel;
        plan = pendingPlan;
        IsFree = GameData.IsFree(Mode);
        def = GameData.GetLevel(Mode, Level);
        if (plan != null && !IsFree) def.time = plan.timeLimit;
        timeLeft = def.time;
        // yakıt: görev süresine göre ölçeklenir (uzun görevde de depo yetsin), zorlukla biraz artar
        fuelDrain = IsFree ? 0f : Mathf.Clamp(150f / Mathf.Max(60f, def.time), 0.15f, 1.2f) * (1f + (def.difficulty - 1) * 0.08f);
        freeRnd = new System.Random(System.Environment.TickCount);
        Time.timeScale = 0f;
        UIDrive.Locked = true;
        UIDrive.ClearTouch();
        UIDrive.PowerScale = 1f;

        var map = MapRuntime.I;
        if (map != null && map.HasCar) SetPlayer(map.Car);
        SpawnWorld();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        UIDrive.Locked = true;
        UIDrive.ClearTouch();
        UIDrive.PowerScale = 1f;
        Time.timeScale = 1f;
        if (stopRoot != null) Destroy(stopRoot.gameObject);
    }

    // ------------------------------------------------------------------ oyuncu
    public void SetPlayer(Transform t)
    {
        player = t;
        playerRb = t != null ? t.GetComponent<Rigidbody>() : null;
        if (t != null)
        {
            lastPos = t.position;
            if (t.GetComponent<VehicleCollisionReporter>() == null) t.gameObject.AddComponent<VehicleCollisionReporter>();
            if (t.GetComponent<VehicleColorApplier>() == null) t.gameObject.AddComponent<VehicleColorApplier>();
        }
    }

    // ------------------------------------------------------------------ dünya (duraklar, istasyonlar)
    void SpawnWorld()
    {
        stopRoot = new GameObject("RunWorld").transform;
        var cgo = new GameObject("Collectibles");
        cgo.transform.SetParent(stopRoot, false);
        cgo.AddComponent<Collectibles>().Init(this, IsFree ? 40 : 14, IsFree ? 50 : 25, IsFree);

        if (!IsFree)
        {
            for (int i = 0; i < MapRuntimeFuelCount(); i++)
            {
                var go = new GameObject("FuelStation" + i);
                go.transform.SetParent(stopRoot, false);
                go.transform.position = MapRuntime.I.FuelSpots[i];
                pumps.Add(go.AddComponent<FuelStation>());
            }
        }

        if (IsFree) { if (GameData.D.freeStops) SpawnFreePair(); return; }
        if (plan == null || !plan.mission) return;
        SpawnMission();
    }

    /// <summary>Görev: duraklar sırayla açılır; dönüş seferinde yolcular araçta başlar; engeller yerleştirilir.</summary>
    void SpawnMission()
    {
        if (plan.startOnboard > 0) { onboard = plan.startOnboard; picked = plan.startOnboard; }
        var made = new List<ServiceStop>();
        for (int i = 0; i < plan.stops.Count; i++)
        {
            var sp = plan.stops[i];
            float radius = Mathf.Clamp(sp.radius, 6f, 10f);
            var s = MakeStop(sp, i == 0, radius);
            s.useYaw = true;
            s.yaw = sp.yaw;
            s.isFinal = sp.isFinal;
            s.holdTime = Mathf.Clamp(sp.dwell * 0.3f, 1.2f, 2.6f);
            made.Add(s);
        }
        for (int i = 0; i < made.Count - 1; i++) made[i].next = made[i + 1];
        try { MissionObstacle.BuildAll(stopRoot, plan.level); }
        catch (System.Exception e) { Debug.LogWarning("Engeller kurulamadı: " + e.Message); }
    }

    int MapRuntimeFuelCount() { return MapRuntime.I != null ? MapRuntime.I.FuelSpots.Count : 0; }

    ServiceStop MakeStop(StopPlan sp, bool active, float radius)
    {
        var go = new GameObject("Stop_" + sp.name);
        go.transform.SetParent(stopRoot, false);
        go.transform.position = sp.pos;
        var s = go.AddComponent<ServiceStop>();
        s.kind = sp.kind;
        s.stopName = sp.name;
        s.count = sp.count;
        s.radius = radius;
        s.startActive = active;
        return s;
    }

    void SpawnFreePair()
    {
        var map = MapRuntime.I;
        if (map == null || player == null) return;
        var pair = RouteBuilder.BuildFreePair(map, player.position, freeRnd);
        var a = MakeStop(pair.stops[0], true, 9f);
        var b = MakeStop(pair.stops[1], false, 9f);
        a.next = b;
    }

    // ------------------------------------------------------------------ akış
    /// <summary>Geri sayım bitince UIManager çağırır.</summary>
    public void BeginPlay()
    {
        if (state != State.Ready) return;
        state = State.Playing;
        Time.timeScale = 1f;
        UIDrive.Locked = false;
        var map = MapRuntime.I;
        if (map != null) map.Freeze(false);
        if (player != null) { lastPos = player.position; lastSafePos = player.position; lastSafeRot = player.rotation; haveSafe = true; }
    }

    public void Pause()
    {
        if (state != State.Playing) return;
        state = State.Paused;
        Time.timeScale = 0f;
        UIDrive.Locked = true;
        UIDrive.ClearTouch();
    }

    public void Resume()
    {
        if (state != State.Paused) return;
        state = State.Playing;
        Time.timeScale = 1f;
        UIDrive.Locked = false;
    }

    void Update()
    {
        if (state != State.Playing) return;

        float dt = Time.deltaTime;
        elapsed += dt;
        if (!IsFree) timeLeft -= dt;

        if (comboTimer > 0f)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f) combo = 0;
        }

        if (player != null)
        {
            Vector3 p = player.position;
            Vector3 d = p - lastPos;
            d.y = 0f;
            float m = d.magnitude;
            if (m < 20f) meters += m;
            lastPos = p;
            WatchCar(dt);
        }

        float speed = SpeedKmh;
        if (!IsFree) fuel = Mathf.Max(0f, fuel - (0.0022f + speed * 0.00006f) * fuelDrain * dt);

        // hasar arttıkça motor gücü düşer
        UIDrive.PowerScale = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(health / 0.6f));

        // serbest mod: yolcu görevleri bitince yenisi gelir
        if (IsFree && GameData.D.freeStops)
        {
            if (ActiveStopCount() == 0)
            {
                freeSpawnTimer += dt;
                if (freeSpawnTimer > 2.5f) { freeSpawnTimer = 0f; SpawnFreePair(); }
            }
            else freeSpawnTimer = 0f;
        }

        if (IsFree) return;

        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            End(false, "Süre doldu!");
        }
        else if (fuel <= 0f)
        {
            End(false, "Yakıt bitti!");
        }
        else if (health <= 0f)
        {
            End(false, "Servis çok hasar aldı!");
        }
    }

    /// <summary>Devrilme ve dünyadan düşme kontrolü: servis sıkışmasın.</summary>
    void WatchCar(float dt)
    {
        var map = MapRuntime.I;
        if (map == null || !map.HasCar) return;

        // fizik bozulduysa (NaN / sonsuz) aracı güvenli konuma al
        Vector3 pp = player.position;
        if (float.IsNaN(pp.x) || float.IsNaN(pp.y) || float.IsNaN(pp.z) || float.IsInfinity(pp.x) || float.IsInfinity(pp.y) || float.IsInfinity(pp.z))
        {
            if (haveSafe) map.PlaceCar(lastSafePos + Vector3.up * 1.5f, lastSafeRot);
            else map.ResetToSpawn();
            return;
        }

        // devrildi mi?
        if (player.up.y < 0.25f && SpeedKmh < 6f)
        {
            flipTimer += dt;
            if (flipTimer > 3.5f)
            {
                flipTimer = 0f;
                map.RecoverCar();
                if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Servis düzeltildi", false);
            }
        }
        else flipTimer = 0f;

        // güvenli son konum
        safeTimer += dt;
        if (safeTimer > 1f)
        {
            safeTimer = 0f;
            if (player.up.y > 0.8f && SpeedKmh > 1f)
            {
                lastSafePos = player.position;
                lastSafeRot = Quaternion.Euler(0f, player.eulerAngles.y, 0f);
                haveSafe = true;
            }
        }

        // dünyadan düştü mü?
        float floor = (map.Graph != null && map.Graph.Valid) ? map.SpawnPos.y - 40f : -60f;
        if (player.position.y < floor)
        {
            if (haveSafe) map.PlaceCar(lastSafePos + Vector3.up * 1.5f, lastSafeRot);
            else map.ResetToSpawn();
            if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Servis yola geri alındı", false);
        }
    }

    /// <summary>Oyuncu "aracı sıfırla" düğmesine basınca.</summary>
    public void RequestRecover()
    {
        if (state != State.Playing) return;
        var map = MapRuntime.I;
        if (map == null) return;
        map.RecoverCar();
        if (!IsFree) AddScore(-25);
        UIAudio.Click();
        if (UIManager.Instance != null) UIManager.Instance.ShowMessage(IsFree ? "Servis yola konuldu" : "Servis yola konuldu  -25 puan", false);
    }

    // ------------------------------------------------------------------ dış sistemlerin çağıracağı metotlar
    public void PassengerPickedUp(int count = 1)
    {
        if (state != State.Playing) return;
        onboard += count;
        picked += count;
        score += 10 * count;
        UIAudio.Coin();
        if (UIManager.Instance != null) UIManager.Instance.ShowMessage("+" + count + " yolcu bindi", false);
    }

    public void PassengerDropped(int count = 1)
    {
        if (state != State.Playing) return;
        count = Mathf.Min(count, onboard);
        if (count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            onboard--;
            delivered++;
            combo++;
            maxCombo = Mathf.Max(maxCombo, combo);
            comboTimer = ComboWindow;
            int pts = 50 + 15 * (Mathf.Min(combo, 10) - 1);
            score += pts;
        }
        UIAudio.Success();
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowMessage(combo > 1 ? "Kombo x" + combo + "!" : "Yolcu indi!", true);
            UIManager.Instance.PulseScore();
        }
        if (!IsFree && plan != null && !plan.mission && delivered >= def.passengers) CompleteLevel();
    }

    /// <summary>Yoldaki altın para toplandı.</summary>
    public void CoinTaken(int pts)
    {
        if (state != State.Playing) return;
        coinsTaken++;
        score = Mathf.Max(0, score + pts);
        if (UIManager.Instance != null) UIManager.Instance.PulseScore();
    }

    public void AddScore(int pts)
    {
        if (state != State.Playing) return;
        score = Mathf.Max(0, score + pts);
    }

    public void SetFuel(float v) { fuel = Mathf.Clamp01(v); }

    public void Refuel(float amount = 1f)
    {
        fuel = Mathf.Clamp01(fuel + amount);
        UIAudio.Coin();
        if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Yakıt dolduruldu", false);
    }

    /// <summary>0..1 arası hasar. Kombo sıfırlanır. Serbest modda hasar yoktur.</summary>
    public void TakeDamage(float amount)
    {
        if (state != State.Playing) return;
        if (UIManager.Instance != null) UIManager.Instance.FlashDamage(Mathf.Clamp01(amount * 6f));
#if UNITY_ANDROID || UNITY_IOS
        // Handheld.Vibrate yalnızca Android / iOS'ta vardır; WebGL'de (mobil tarayıcı dahil) bu çağrı derlenmez, titreşim atlanır.
        if (GameData.D.haptics && Application.isMobilePlatform) Handheld.Vibrate();
#endif
        if (IsFree) return;
        health = Mathf.Clamp01(health - Mathf.Max(0f, amount));
        if (combo > 0) combo = 0;
        score = Mathf.Max(0, score - Mathf.RoundToInt(amount * 100f));
    }

    public void Repair(float amount) { health = Mathf.Clamp01(health + amount); }

    /// <summary>Varış noktasına ulaşıldı: görev biter.</summary>
    public void MissionArrived() { if (state == State.Playing) End(true, "Varış noktasına ulaştın!"); }

    public void CompleteLevel() { End(true, IsFree ? "Serbest sürüş bitti" : "Tüm yolcular hedefe ulaştı!"); }
    public void FailLevel(string reason) { End(false, reason); }

    /// <summary>Serbest modda oyuncu "Bitir" derse.</summary>
    public void FinishFree() { if (IsFree) End(true, "Serbest sürüş bitti"); }

    // ------------------------------------------------------------------ bitiş
    public int CalcStars()
    {
        if (IsFree) return 0;
        float tr = def.time <= 0f ? 0f : timeLeft / def.time;
        int s = 1;
        if (tr > 0.2f && health > 0.5f) s = 2;
        if (tr > 0.35f && health > 0.75f) s = 3;
        return s;
    }

    void End(bool won, string reason)
    {
        if (state == State.Ended) return;
        state = State.Ended;
        endReason = reason;
        UIDrive.Locked = true;
        UIDrive.ClearTouch();
        if (won && !IsFree) score += Mathf.RoundToInt(timeLeft) * 2 + Mathf.RoundToInt(health * 100f);
        int stars = won ? CalcStars() : 0;
        result = GameData.RegisterRun(Mode, Level, won, score, stars, delivered, maxCombo, meters, elapsed, health);
        Time.timeScale = 0f;
        if (won) UIAudio.Success(); else UIAudio.Fail();
        if (UIManager.Instance != null) UIManager.Instance.ShowEnd(result, reason);
    }

    // ------------------------------------------------------------------ duraklar
    public void RegisterStop(ServiceStop s) { if (s != null && !stops.Contains(s)) stops.Add(s); }
    public void UnregisterStop(ServiceStop s) { stops.Remove(s); }

    public int ActiveStopCount()
    {
        int n = 0;
        for (int i = 0; i < stops.Count; i++) if (stops[i] != null && stops[i].Active) n++;
        return n;
    }

    public ServiceStop NearestStop()
    {
        if (player == null) return null;
        ServiceStop best = null;
        float bd = float.MaxValue;
        for (int i = 0; i < stops.Count; i++)
        {
            var s = stops[i];
            if (s == null || !s.Active) continue;
            if (s.kind == ServiceStop.Kind.Dropoff && onboard <= 0) continue;
            float d = (s.transform.position - player.position).sqrMagnitude;
            if (d < bd) { bd = d; best = s; }
        }
        return best;
    }
}

/// <summary>Araca çarpışma hasarı verir. GameManager oyuncuya otomatik ekler.</summary>
public class VehicleCollisionReporter : MonoBehaviour
{
    float cooldown;

    void Update() { if (cooldown > 0f) cooldown -= Time.deltaTime; }

    void OnCollisionEnter(Collision c)
    {
        if (cooldown > 0f || GameManager.Instance == null) return;
        float v = c.relativeVelocity.magnitude;
        if (v < 4f) return;
        bool ground = true;
        for (int i = 0; i < c.contactCount; i++)
        {
            if (c.GetContact(i).normal.y < 0.7f) { ground = false; break; }
        }
        if (ground) return;
        cooldown = 0.6f;
        GameManager.Instance.TakeDamage(Mathf.Clamp((v - 3f) * 0.018f, 0.01f, 0.25f));
        UIAudio.Error();
    }
}
