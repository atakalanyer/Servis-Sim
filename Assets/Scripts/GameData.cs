using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Genel sabitler. İki mod: Görev Modu (Salih'in City haritası, 100 level) ve Serbest Mod (SampleScene).</summary>
public static class GameConfig
{
    public const int Modes = 2;          // 0 Görev Modu, 1 Serbest Mod
    public const int LevelModes = 1;     // bölümlü modlar (sadece 0)
    public const int FreeMode = 1;
    public const int Levels = 100;       // Görev Modu bölüm sayısı (üst sınır; asıl sayı LevelCatalog'dan gelir)
    public const int TotalLevels = LevelModes * Levels;
    public const string Version = "v4.0";
    public const string Group = "GRUP 2";
}

public struct LevelDef
{
    public string name;
    public float time;
    public int passengers;
    public int difficulty;
}

public class RunResult
{
    public int mode, level, score, stars, passengers, maxCombo, meters, seconds, coins, xp;
    public bool won, damaged, newRecord, levelUp;
    public int newVehicle = -1;      // bu koşuda açılan araç (yoksa -1)
}

public class AchDef
{
    public string id, title, desc, icon;
    public int reward;
    public float target;
    public Func<SaveData, float> value;

    public AchDef(string id, string title, string desc, string icon, int reward, float target, Func<SaveData, float> value)
    {
        this.id = id; this.title = title; this.desc = desc; this.icon = icon;
        this.reward = reward; this.target = target; this.value = value;
    }
}

public class MissionDef
{
    public string title, desc, kind;
    public int target, reward;

    public MissionDef(string title, string desc, string kind, int target, int reward)
    {
        this.title = title; this.desc = desc; this.kind = kind; this.target = target; this.reward = reward;
    }
}

[Serializable]
public class DecalPlace
{
    public int design, color, zone;      // zone: 0 kaput, 1 sol yan, 2 sağ yan, 3 arka
    public float u, v, size = 1f, rot;   // yüzey üzerinde kaydırma (m), büyüklük çarpanı, dönüş (derece)
}

[Serializable]
public class SaveData
{
    public string name = "";
    public int avatar;
    public int coins, totalCoins, xp;
    public int color;
    public List<int> owned = new List<int> { 0 };
    public int finish;
    public List<int> ownedFinish = new List<int> { 0 };
    // garaj v2: satın alınan parçalar ("rim3", "tint2", "decal5", "neon1", "head2") ve seçimler
    public List<string> items = new List<string>();
    public int rim, tint, head, neon, horn, kitMask, ledColor;
    public List<DecalPlace> decals = new List<DecalPlace>();
    public int tuneMotor, tuneBrake, tuneTire;   // 0-3 seviye
    public string plate = "34 DLM 034";
    public float master = 1f, sfx = 1f, music = 0.35f;
    public int quality = -1;
    public bool fullscreen = true, vsync = true, showFps;
    public int saveVer;
    public int vehicle;              // seçili araç (Vehicles.cs)
    public int[] unlocked = { 1 };
    public int[] bestScore = new int[GameConfig.TotalLevels];
    public int[] bestStars = new int[GameConfig.TotalLevels];
    public int games, wins, passengers, score, seconds, meters, maxCombo, cleanWins, freeMeters;
    // kontrol ayarları (-1 = ilk açılışta cihaza göre otomatik)
    public int ctrl = -1;            // 0 Klavye/Gamepad, 1 Ok tuşları, 2 Direksiyon, 3 Eğim
    public float ctrlScale = 1f, ctrlOpacity = 0.85f, steerSens = 1f;
    public bool leftHanded, autoGas, haptics = true, mapRotate = true;
    public int camMode;              // 0 takip, 1 uzak, 2 yüksek, 3 kaput, 4 kabin, 5 sinematik
    public int freeTime;             // 0 gündüz, 1 akşam, 2 gece
    public bool freeStops = true;
    public List<int> history = new List<int>();
    public string dailyDate = "";
    public int dailyStreak;
    public string missionDate = "";
    public int[] missionIdx = new int[3];
    public int[] missionProg = new int[3];
    public bool[] missionDone = new bool[3];
    public List<string> ach = new List<string>();
    public int mode;
    public int level = 1;
}

/// <summary>Kalıcı oyuncu verisi (isim, altın, garaj, bölümler, istatistik, görevler, başarımlar).</summary>
public static class GameData
{
    const string Key = "ServisSim_Save_v2";
    static SaveData d;

    public static SaveData D { get { if (d == null) Load(); return d; } }
    public static event Action<AchDef> OnAchievement;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { d = null; OnAchievement = null; }

    // ------------------------------------------------------------ kayıt
    public static void Load()
    {
        try
        {
            string j = PlayerPrefs.GetString(Key, "");
            d = string.IsNullOrEmpty(j) ? new SaveData() : JsonUtility.FromJson<SaveData>(j);
        }
        catch (Exception) { d = null; }
        if (d == null) d = new SaveData();
        Fix();
    }

    /// <summary>Garajda önizleme sırasında true: kayıt yazılmaz (vazgeçilirse eski hâl geri gelir).</summary>
    public static bool Preview;

    public static string Snapshot() { return JsonUtility.ToJson(D); }

    /// <summary>Önizleme iptal: kayıt nesnesini anlık görüntüden geri yükler.</summary>
    public static void Restore(string json)
    {
        try
        {
            var n = JsonUtility.FromJson<SaveData>(json);
            if (n != null) { d = n; Fix(); }
        }
        catch (Exception) { }
    }

    public static void Save()
    {
        if (Preview) return;
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(D));
        PlayerPrefs.Save();
    }

    static void Fix()
    {
        // v4: bölüm sistemi değişti (100 görev). Eski ilerleme sıfırlanır; altın, garaj ve ayarlar korunur.
        if (d.saveVer < 4)
        {
            d.saveVer = 4;
            d.unlocked = new[] { 1 };
            d.bestScore = new int[GameConfig.TotalLevels];
            d.bestStars = new int[GameConfig.TotalLevels];
            d.mode = 0;
            d.level = 1;
            d.vehicle = 0;
        }
        if (d.unlocked == null || d.unlocked.Length < GameConfig.LevelModes) d.unlocked = new[] { 1 };
        d.unlocked[0] = Mathf.Clamp(d.unlocked[0], 1, GameConfig.Levels);
        // gerçek ilerleme: bölüm, ancak bir önceki bölüm kazanıldıysa açık sayılır
        for (int m = 0; m < GameConfig.LevelModes; m++)
        {
            int earned = 1;
            for (int l = 1; l <= GameConfig.Levels; l++)
            {
                int ix = m * GameConfig.Levels + (l - 1);
                bool won = d.bestStars != null && ix < d.bestStars.Length && d.bestStars[ix] > 0
                           || d.bestScore != null && ix < d.bestScore.Length && d.bestScore[ix] > 0;
                if (won) earned = Mathf.Min(GameConfig.Levels, l + 1); else break;
            }
            d.unlocked[m] = Mathf.Min(d.unlocked[m], earned);
        }
        d.bestScore = Resize(d.bestScore, GameConfig.TotalLevels);
        d.bestStars = Resize(d.bestStars, GameConfig.TotalLevels);
        if (d.owned == null || d.owned.Count == 0) d.owned = new List<int> { 0 };
        if (d.ownedFinish == null || d.ownedFinish.Count == 0) d.ownedFinish = new List<int> { 0 };
        if (d.items == null) d.items = new List<string>();
        d.rim = Mathf.Clamp(d.rim, 0, Garage.Rims.Length - 1);
        d.tint = Mathf.Clamp(d.tint, 0, Garage.Tints.Length - 1);
        d.head = Mathf.Clamp(d.head, 0, Garage.Heads.Length - 1);
        d.neon = Mathf.Clamp(d.neon, 0, Garage.Neons.Length - 1);
        if (d.horn < 0 || d.horn >= Garage.HornNames.Length) d.horn = 0;
        if (d.horn > 0 && !d.items.Contains(Garage.HornKey(d.horn))) d.horn = 0;   // sahip olunmayan korna seçili kalmasın
        d.ledColor = Mathf.Clamp(d.ledColor, 0, Garage.LedColors.Length - 1);
        d.kitMask &= (1 << Garage.KitNames.Length) - 1;
        if (d.decals == null) d.decals = new List<DecalPlace>();
        for (int i = d.decals.Count - 1; i >= 0; i--)
        {
            var dp = d.decals[i];
            if (dp == null) { d.decals.RemoveAt(i); continue; }
            dp.design = Mathf.Clamp(dp.design, 0, Garage.DecalNames.Length - 1);
            dp.color = Mathf.Clamp(dp.color, 0, Garage.DecalColors.Length - 1);
            dp.zone = Mathf.Clamp(dp.zone, 0, 3);
            dp.size = Mathf.Clamp(dp.size <= 0f ? 1f : dp.size, 0.4f, 2.5f);
        }
        while (d.decals.Count > Garage.MaxDecals) d.decals.RemoveAt(d.decals.Count - 1);
        d.tuneMotor = Mathf.Clamp(d.tuneMotor, 0, 3); d.tuneBrake = Mathf.Clamp(d.tuneBrake, 0, 3); d.tuneTire = Mathf.Clamp(d.tuneTire, 0, 3);
        if (d.history == null) d.history = new List<int>();
        if (d.ach == null) d.ach = new List<string>();
        if (d.missionIdx == null || d.missionIdx.Length < 3) d.missionIdx = new int[3];
        if (d.missionProg == null || d.missionProg.Length < 3) d.missionProg = new int[3];
        if (d.missionDone == null || d.missionDone.Length < 3) d.missionDone = new bool[3];
        if (d.plate == null) d.plate = "34 DLM 034";
        d.color = Mathf.Clamp(d.color, 0, Colors.Length - 1);
        d.finish = Mathf.Clamp(d.finish, 0, FinishNames.Length - 1);
        d.mode = Mathf.Clamp(d.mode, 0, GameConfig.Modes - 1);
        d.level = Mathf.Clamp(d.level, 1, GameConfig.Levels);
        d.ctrlScale = Mathf.Clamp(d.ctrlScale <= 0f ? 1f : d.ctrlScale, 0.6f, 1.5f);
        d.ctrlOpacity = Mathf.Clamp(d.ctrlOpacity <= 0f ? 0.85f : d.ctrlOpacity, 0.3f, 1f);
        d.steerSens = Mathf.Clamp(d.steerSens <= 0f ? 1f : d.steerSens, 0.5f, 1.6f);
        d.camMode = Mathf.Clamp(d.camMode, 0, 5);
        d.vehicle = Mathf.Clamp(d.vehicle, 0, Vehicles.Count - 1);
        d.freeTime = Mathf.Clamp(d.freeTime, 0, 2);
        if (d.ctrl < -1 || d.ctrl > 3) d.ctrl = -1;
    }

    static int[] Resize(int[] a, int n)
    {
        if (a != null && a.Length == n) return a;
        var r = new int[n];
        if (a != null) Array.Copy(a, r, Mathf.Min(a.Length, n));
        return r;
    }

    /// <summary>Kontrol şeması: kaydedilmemişse mobilde direksiyon, bilgisayarda klavye.</summary>
    public static int Ctrl
    {
        get { return D.ctrl >= 0 ? D.ctrl : (Application.isMobilePlatform ? 2 : 0); }
        set { D.ctrl = Mathf.Clamp(value, 0, 3); }
    }

    public static bool TouchScheme { get { return Ctrl != 0; } }

    /// <summary>Grafik kalitesi: 0 düşük, 1 orta, 2 yüksek (kaydedilmemişse bilgisayarda yüksek, mobilde orta).</summary>
    public static int GfxLevel
    {
        get { return D.quality >= 0 ? Mathf.Clamp(D.quality, 0, 2) : (Application.isMobilePlatform ? 1 : 2); }
    }

    public static void ApplySettings()
    {
        AudioListener.volume = D.master;
        ApplyQuality();
        QualitySettings.vSyncCount = Application.isMobilePlatform ? 0 : (D.vsync ? 1 : 0);
        UIDrive.SteerScale = D.steerSens;
    }

    static void SetProp(object o, string name, object value)
    {
        if (o == null) return;
        try
        {
            var p = o.GetType().GetProperty(name);
            if (p == null || !p.CanWrite) return;
            if (p.PropertyType.IsEnum) value = System.Enum.ToObject(p.PropertyType, value);
            p.SetValue(o, value, null);
        }
        catch (System.Exception) { }
    }

    /// <summary>
    /// Kalite hazır ayarı: kare sınırı, gölge, kenar yumuşatma, post-process, LOD. Proje dosyalarına (URP asset) dokunmaz.
    /// Kalite seviyesi / render pipeline asset'i ve doku mip sınırı çalışırken DEĞİŞTİRİLMEZ (görüntü bozulması ve takılma yapıyordu).
    /// </summary>
    public static void ApplyQuality()
    {
        int g = GfxLevel;
        try
        {
            // Düşük (yeni, en agresif) 0.4; Orta = eski Düşük 0.6; Yüksek 1.6 (değişmedi)
            float lod = g == 0 ? 0.4f : (g == 1 ? 0.6f : 1.6f);
            if (!Mathf.Approximately(QualitySettings.lodBias, lod)) QualitySettings.lodBias = lod;
            var af = g <= 1 ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            if (QualitySettings.anisotropicFiltering != af) QualitySettings.anisotropicFiltering = af;
            // Kare sınırı grafik kalitesinden bağımsız: Düşük ve Orta 60 (eskiden Düşük 30'a kilitliyordu), Yüksek mobilde 60, PC'de 120.
            int fps = g == 2 && !Application.isMobilePlatform ? 120 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }
        catch (System.Exception e) { Debug.LogWarning("Kalite ayarı uygulanamadı: " + e.Message); }

        bool pipelineOk = ApplyPipeline(g);

        try { PostFx.Apply(g); }
        catch (System.Exception e) { Debug.LogWarning("PostFx ayarı uygulanamadı: " + e.Message); }

        // URP kamera ayarları (asset dosyasını değiştirmez); sahne kamerası yoksa sessizce geçilir
        try
        {
            var t = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (t == null) return;
            var cams = new List<Camera>();
            if (Camera.main != null) cams.Add(Camera.main);
            if (MapRuntime.I != null && MapRuntime.I.Cam != null && !cams.Contains(MapRuntime.I.Cam)) cams.Add(MapRuntime.I.Cam);
            for (int i = 0; i < cams.Count; i++)
            {
                var data = cams[i].GetComponent(t);
                if (data == null) continue;
                // Düşük ve Orta (eski Düşük): gölge ve post-process kapalı; yalnızca Yüksek açık
                SetProp(data, "renderShadows", g >= 2);
                // MSAA URP asset'ten gelir; FXAA/SMAA görüntüyü yumuşatıp bulanıklaştırdığı için asset varken kapalı
                SetProp(data, "antialiasing", pipelineOk ? 0 : (g >= 2 ? 2 : 0));
                SetProp(data, "renderPostProcessing", g >= 2);
            }
        }
        catch (System.Exception e) { Debug.LogWarning("Kamera kalite ayarı uygulanamadı: " + e.Message); }
    }

    /// <summary>
    /// Netlik: URP asset'inin render ölçeği ve MSAA'sı (asset'i değiştirmez/yeniden atamaz, sadece değerlerini ayarlar).
    /// Düşük (yeni): mobilde 0.65x, bilgisayarda 0.85x, MSAA yok, mobilde HDR kapalı. Orta (eski Düşük): mobilde 0.8x, bilgisayarda 1x, MSAA yok.
    /// Yüksek: bilgisayarda 1.25x süper örnekleme + MSAA 4x (değişmedi).
    /// Mobilde ekran 1080p'den büyükse render ölçeği kısa kenar 1080 piksel olacak şekilde sınırlanır (hem net hem akıcı).
    /// </summary>
    static bool? hdrOrig;

    static bool ApplyPipeline(int g)
    {
        try
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp == null) return false;
            bool mob = Application.isMobilePlatform;
            float rs = g == 0 ? (mob ? 0.65f : 0.85f) : (g == 1 ? (mob ? 0.8f : 1f) : (mob ? 1f : 1.25f));
            // HDR ara belleği mobil GPU'da pahalı: Düşük/Orta'da (post-process kapalıyken) kapatılır, Yüksek'te asset'in kendi değerine döner
            if (mob)
            {
                if (hdrOrig == null) hdrOrig = urp.supportsHDR;
                bool hdr = g >= 2 && hdrOrig.Value;
                if (urp.supportsHDR != hdr) urp.supportsHDR = hdr;
            }
            if (mob)
            {
                float shortSide = Mathf.Max(1f, Mathf.Min(Screen.width, Screen.height));
                if (shortSide > 1080f) rs = Mathf.Min(rs, 1080f / shortSide);
            }
            if (mob) rs *= ScaleMul;
            rs = Mathf.Clamp(rs, 0.5f, 1.5f);
            if (!Mathf.Approximately(urp.renderScale, rs)) urp.renderScale = rs;
            int ms = g <= 1 ? 1 : 4;
            if (urp.msaaSampleCount != ms) urp.msaaSampleCount = ms;
            return true;
        }
        catch (System.Exception e) { Debug.LogWarning("Netlik ayarı uygulanamadı: " + e.Message); return false; }
    }

    /// <summary>Mobilde otomatik netlik/akıcılık dengesi: kare hızı düşerse render ölçeği kademeli düşer, rahatlayınca geri yükselir.</summary>
    public static float ScaleMul = 1f;

    class AutoQuality : MonoBehaviour
    {
        float acc, since, cool, lastRaiseT = -999f, ceilT = -999f;
        float ceil = 1f;
        int frames, goodWindows;

        void Update()
        {
            if (Time.timeScale < 0.01f) return;
            float dt = Time.unscaledDeltaTime;
            acc += dt; since += dt; frames++;
            if (since < 3f) return;
            float fps = frames / Mathf.Max(0.001f, acc);
            since = 0f; acc = 0f; frames = 0;
            if (cool > 0f) { cool -= 3f; return; }
            float now = Time.unscaledTime;
            if (now - ceilT > 180f) ceil = 1f;
            // Render ölçeği her değişiminde ara bellekler yeniden oluşur (kare takılması): düşürme hızlı, yükseltme yavaş ve
            // "yükselt-düşür" salınımına karşı tavanlı (yükseltme hemen geri düşürülürse o seviye 3 dk denenmez).
            if (fps < 42f)
            {
                goodWindows = 0;
                if (ScaleMul > 0.66f)
                {
                    ScaleMul = Mathf.Max(0.65f, ScaleMul - 0.1f); ApplyPipeline(GfxLevel); cool = 3f;
                    if (now - lastRaiseT < 45f) { ceil = ScaleMul; ceilT = now; }
                }
            }
            else if (fps > 57f && ScaleMul < Mathf.Min(0.99f, ceil - 0.001f))
            {
                if (++goodWindows >= 4)
                {
                    goodWindows = 0;
                    ScaleMul = Mathf.Min(Mathf.Min(1f, ceil), ScaleMul + 0.1f); ApplyPipeline(GfxLevel); cool = 9f; lastRaiseT = now;
                }
            }
            else goodWindows = 0;
        }
    }

    /// <summary>Mobil cihaz ilk kurulumu: ekran hep açık, yatay yön, kare sınırı. Masaüstünde hiçbir şey yapmaz.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void MobileBoot()
    {
        if (!Application.isMobilePlatform) return;
        try
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            var go = new GameObject("AutoQuality");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<AutoQuality>();
        }
        catch (System.Exception e) { Debug.LogWarning("Mobil kurulum: " + e.Message); }
    }

    public static void ResetAll()
    {
        string keepName = D.name;
        d = new SaveData();
        d.name = keepName;
        Fix();
        Save();
    }

    // ------------------------------------------------------------ profil
    public static bool HasProfile { get { return !string.IsNullOrWhiteSpace(D.name); } }
    public static string PlayerName { get { return D.name; } }

    public static readonly Color[] AvatarColors =
    {
        new Color(1f, 0.78f, 0.1f), new Color(0.3f, 0.65f, 1f), new Color(0.3f, 0.85f, 0.5f),
        new Color(1f, 0.45f, 0.45f), new Color(0.75f, 0.5f, 1f), new Color(1f, 0.6f, 0.2f)
    };

    public static int PlayerLevel(out int cur, out int need)
    {
        int xp = D.xp, lvl = 1, req = 100;
        while (xp >= req) { xp -= req; lvl++; req = 100 + (lvl - 1) * 50; }
        cur = xp; need = req;
        return lvl;
    }

    public static int PlayerLevel() { int c, n; return PlayerLevel(out c, out n); }

    // ------------------------------------------------------------ seçili mod / bölüm
    public static int Mode { get { return D.mode; } set { D.mode = Mathf.Clamp(value, 0, GameConfig.Modes - 1); } }
    public static int CurrentLevel { get { return D.level; } set { D.level = Mathf.Clamp(value, 1, GameConfig.Levels); } }

    public static string ModeName(int m) { return m == 0 ? "GÖREV MODU" : "SERBEST MOD"; }
    public static string ModeShort(int m) { return m == 0 ? "Görev Modu" : "Serbest Mod"; }
    public static bool IsFree(int mode) { return mode >= GameConfig.LevelModes; }

    /// <summary>Bölüm tanımı: Görev Modu'nda Salih'in level verisinden (LevelCatalog) gelir.</summary>
    public static LevelDef GetLevel(int mode, int level)
    {
        mode = Mathf.Clamp(mode, 0, GameConfig.Modes - 1);
        if (IsFree(mode))
        {
            LevelDef f;
            f.name = "Serbest Sürüş";
            f.time = 0f;
            f.passengers = 0;
            f.difficulty = 1;
            return f;
        }
        level = Mathf.Clamp(level, 1, GameConfig.Levels);
        return Missions.Def(level);
    }

    /// <summary>Bitirilen en yüksek görev (araç kilitleri bununla açılır).</summary>
    public static int HighestWon()
    {
        int best = 0;
        for (int l = 1; l <= GameConfig.Levels; l++)
        {
            int ix = l - 1;
            if (ix < D.bestStars.Length && (D.bestStars[ix] > 0 || D.bestScore[ix] > 0)) best = l;
        }
        return best;
    }

    public static int WonCount()
    {
        int n = 0;
        for (int l = 0; l < GameConfig.Levels && l < D.bestStars.Length; l++) if (D.bestStars[l] > 0 || D.bestScore[l] > 0) n++;
        return n;
    }

    static int Idx(int mode, int level) { return mode * GameConfig.Levels + (level - 1); }
    public static int BestScore(int mode, int level) { return IsFree(mode) ? 0 : D.bestScore[Idx(mode, level)]; }
    public static int BestStars(int mode, int level) { return IsFree(mode) ? 0 : D.bestStars[Idx(mode, level)]; }
    public static bool IsUnlocked(int mode, int level) { return IsFree(mode) || level <= D.unlocked[mode]; }

    public static int TotalStars()
    {
        int s = 0;
        for (int i = 0; i < D.bestStars.Length; i++) s += D.bestStars[i];
        return s;
    }

    public static int StarsInMode(int mode)
    {
        int s = 0;
        if (IsFree(mode)) return 0;
        for (int l = 1; l <= GameConfig.Levels; l++) s += BestStars(mode, l);
        return s;
    }

    static void Unlock(int mode, int level)
    {
        if (IsFree(mode)) return;
        if (level <= GameConfig.Levels && level > D.unlocked[mode]) D.unlocked[mode] = level;
    }

    // ------------------------------------------------------------ garaj
    public static readonly string[] ColorNames =
    {
        "Dolmuş Sarısı", "İnci Beyaz", "Ateş Kırmızı", "Okyanus Mavisi", "Orman Yeşili", "Gece Siyahı", "Turuncu", "Mor",
        "Bordo", "Lacivert", "Gümüş", "Kömür Gri", "Pembe", "Turkuaz", "Limon", "Bej", "Bronz", "Neon Yeşil"
    };
    public static readonly Color[] Colors =
    {
        new Color(1f, 0.78f, 0.1f), new Color(0.95f, 0.95f, 0.97f), new Color(0.86f, 0.14f, 0.14f), new Color(0.13f, 0.42f, 0.9f),
        new Color(0.14f, 0.62f, 0.3f), new Color(0.13f, 0.13f, 0.16f), new Color(1f, 0.5f, 0.1f), new Color(0.5f, 0.25f, 0.85f),
        new Color(0.45f, 0.06f, 0.14f), new Color(0.06f, 0.12f, 0.38f), new Color(0.72f, 0.74f, 0.78f), new Color(0.3f, 0.32f, 0.35f),
        new Color(1f, 0.45f, 0.7f), new Color(0.1f, 0.78f, 0.78f), new Color(0.82f, 0.95f, 0.2f), new Color(0.85f, 0.78f, 0.62f),
        new Color(0.6f, 0.4f, 0.2f), new Color(0.2f, 1f, 0.4f)
    };
    public static readonly int[] ColorPrices = { 0, 100, 150, 200, 250, 300, 350, 500, 220, 260, 320, 280, 400, 450, 380, 180, 600, 700 };

    public static readonly string[] FinishNames = { "Mat", "Parlak", "Metalik", "Seramik" };
    public static readonly int[] FinishPrices = { 0, 80, 160, 300 };
    public static readonly float[] FinishSmooth = { 0.12f, 0.78f, 0.92f, 0.98f };
    public static readonly float[] FinishMetal = { 0f, 0.1f, 0.85f, 0.4f };

    public static Color SelectedColor { get { return Colors[D.color]; } }
    public static bool IsColorOwned(int i) { return D.owned.Contains(i); }
    public static bool IsFinishOwned(int i) { return D.ownedFinish.Contains(i); }

    public static bool BuyColor(int i)
    {
        if (IsColorOwned(i)) return true;
        if (D.coins < ColorPrices[i]) return false;
        D.coins -= ColorPrices[i];
        D.owned.Add(i);
        CheckAchievements();
        Save();
        return true;
    }

    public static bool BuyFinish(int i)
    {
        if (IsFinishOwned(i)) return true;
        if (D.coins < FinishPrices[i]) return false;
        D.coins -= FinishPrices[i];
        D.ownedFinish.Add(i);
        Save();
        return true;
    }

    // ---- garaj v2 (jant, cam filmi, far, neon, stiker, performans)
    public static bool HasItem(string key, int price) { return price <= 0 || D.items.Contains(key); }
    public static bool BuyItem(string key, int price)
    {
        if (HasItem(key, price)) return true;
        if (D.coins < price) return false;
        D.coins -= price;
        D.items.Add(key);
        Save();
        return true;
    }
    public static int TuneLevel(int kind) { return kind == 0 ? D.tuneMotor : (kind == 1 ? D.tuneBrake : D.tuneTire); }
    public static bool BuyTune(int kind)
    {
        int lv = TuneLevel(kind);
        if (lv >= 3) return false;
        int price = Garage.TunePrices[lv];
        if (D.coins < price) return false;
        D.coins -= price;
        if (kind == 0) D.tuneMotor++; else if (kind == 1) D.tuneBrake++; else D.tuneTire++;
        Save();
        return true;
    }

    public static void SelectColor(int i) { D.color = Mathf.Clamp(i, 0, Colors.Length - 1); Save(); }
    public static void SelectFinish(int i) { D.finish = Mathf.Clamp(i, 0, FinishNames.Length - 1); Save(); }

    // ------------------------------------------------------------ oyun sonucu
    public static RunResult RegisterRun(int mode, int level, bool won, int score, int stars, int passengers, int maxCombo, float meters, float seconds, float health)
    {
        var s = D;
        var r = new RunResult();
        r.mode = mode; r.level = level; r.won = won; r.score = score; r.stars = stars;
        r.passengers = passengers; r.maxCombo = maxCombo; r.meters = Mathf.RoundToInt(meters); r.seconds = Mathf.RoundToInt(seconds);
        r.damaged = health < 0.999f;

        s.games++;
        if (won) s.wins++;
        s.passengers += passengers;
        s.score += score;
        s.seconds += r.seconds;
        s.meters += r.meters;
        s.maxCombo = Mathf.Max(s.maxCombo, maxCombo);
        if (won && !r.damaged) s.cleanWins++;

        bool free = IsFree(mode);
        int winsBefore = WonCount();
        if (free) s.freeMeters += r.meters;
        if (won && !free)
        {
            int idx = Idx(mode, level);
            if (score > s.bestScore[idx]) { s.bestScore[idx] = score; r.newRecord = true; }
            if (stars > s.bestStars[idx]) s.bestStars[idx] = stars;
            Unlock(mode, level + 1);
            int winsAfter = WonCount();
            for (int vi = 0; vi < Vehicles.Count; vi++)
                if (Vehicles.Get(vi).unlockWins > winsBefore && Vehicles.Get(vi).unlockWins <= winsAfter) r.newVehicle = vi;
        }

        s.history.Add(score);
        while (s.history.Count > 10) s.history.RemoveAt(0);

        if (free)
        {
            r.coins = Mathf.RoundToInt(score * 0.08f);
            r.xp = score / 4 + 10;
        }
        else
        {
            r.coins = Mathf.RoundToInt(score * 0.18f) + (won ? 8 * stars : 0);
            r.xp = score / 2 + (won ? 40 : 10);
        }
        int before = PlayerLevel();
        s.coins += r.coins;
        s.totalCoins += r.coins;
        s.xp += r.xp;
        r.levelUp = PlayerLevel() > before;

        EnsureMissions();
        for (int i = 0; i < 3; i++)
        {
            var m = MissionPool[Mathf.Clamp(s.missionIdx[i], 0, MissionPool.Length - 1)];
            int p = s.missionProg[i];
            switch (m.kind)
            {
                case "pass": p += passengers; break;
                case "score": p += score; break;
                case "win": if (won) p += 1; break;
                case "meters": p += r.meters; break;
                case "combo": p = Mathf.Max(p, maxCombo); break;
            }
            s.missionProg[i] = Mathf.Min(p, m.target);
        }

        CheckAchievements();
        Save();
        return r;
    }

    // ------------------------------------------------------------ günlük ödül
    public static readonly int[] DailyRewards = { 30, 40, 60, 80, 100, 150, 250 };

    public static string Today() { return DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    static string Yesterday() { return DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

    public static bool DailyAvailable { get { return D.dailyDate != Today(); } }

    /// <summary>Takvimde "alınmış" gösterilecek gün sayısı (0..7).</summary>
    public static int DailyClaimedCount()
    {
        if (DailyAvailable)
        {
            bool cont = D.dailyDate == Yesterday();
            return (cont ? D.dailyStreak : 0) % 7;
        }
        return ((D.dailyStreak - 1) % 7) + 1;
    }

    public static int ClaimDaily()
    {
        if (!DailyAvailable) return 0;
        bool cont = D.dailyDate == Yesterday();
        D.dailyStreak = cont ? D.dailyStreak + 1 : 1;
        int reward = DailyRewards[(D.dailyStreak - 1) % 7];
        D.coins += reward;
        D.totalCoins += reward;
        D.dailyDate = Today();
        CheckAchievements();
        Save();
        return reward;
    }

    // ------------------------------------------------------------ günlük görevler
    public static readonly MissionDef[] MissionPool =
    {
        new MissionDef("Yolcu Taşı", "8 yolcu indir", "pass", 8, 60),
        new MissionDef("Yolcu Taşı", "15 yolcu indir", "pass", 15, 110),
        new MissionDef("Puan Avcısı", "300 puan topla", "score", 300, 80),
        new MissionDef("Puan Avcısı", "600 puan topla", "score", 600, 140),
        new MissionDef("Görev Bitir", "2 görev tamamla", "win", 2, 100),
        new MissionDef("Uzun Yol", "2000 metre yol yap", "meters", 2000, 70),
        new MissionDef("Kombo Ustası", "3'lü kombo yap", "combo", 3, 90)
    };

    public static void EnsureMissions()
    {
        string today = Today();
        if (D.missionDate == today) return;
        var rnd = new System.Random(DateTime.Now.Year * 400 + DateTime.Now.DayOfYear);
        var idx = new List<int>();
        for (int i = 0; i < MissionPool.Length; i++) idx.Add(i);
        for (int i = idx.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); int t = idx[i]; idx[i] = idx[j]; idx[j] = t; }
        for (int i = 0; i < 3; i++) { D.missionIdx[i] = idx[i]; D.missionProg[i] = 0; D.missionDone[i] = false; }
        D.missionDate = today;
        Save();
    }

    public static bool MissionComplete(int i)
    {
        var m = MissionPool[Mathf.Clamp(D.missionIdx[i], 0, MissionPool.Length - 1)];
        return D.missionProg[i] >= m.target;
    }

    public static int ClaimMission(int i)
    {
        if (D.missionDone[i] || !MissionComplete(i)) return 0;
        var m = MissionPool[Mathf.Clamp(D.missionIdx[i], 0, MissionPool.Length - 1)];
        D.missionDone[i] = true;
        D.coins += m.reward;
        D.totalCoins += m.reward;
        CheckAchievements();
        Save();
        return m.reward;
    }

    public static int ClaimableMissions()
    {
        EnsureMissions();
        int n = 0;
        for (int i = 0; i < 3; i++) if (!D.missionDone[i] && MissionComplete(i)) n++;
        return n;
    }

    public static TimeSpan TimeToReset() { return TimeSpan.FromHours(24) - DateTime.Now.TimeOfDay; }

    // ------------------------------------------------------------ başarımlar
    static int ThreeStarLevels(SaveData s) { int n = 0; for (int i = 0; i < s.bestStars.Length; i++) if (s.bestStars[i] >= 3) n++; return n; }
    static int StarSum(SaveData s) { int n = 0; for (int i = 0; i < s.bestStars.Length; i++) n += s.bestStars[i]; return n; }
    static int ModeDone(SaveData s, int mode) { int n = 0; for (int l = 0; l < GameConfig.Levels; l++) if (s.bestStars[mode * GameConfig.Levels + l] > 0) n++; return n; }

    public static readonly AchDef[] Achievements =
    {
        new AchDef("first_ride", "İlk Sefer", "Bir göreve başla", "flag", 25, 1, s => s.games),
        new AchDef("pass10", "Güler Yüz", "10 yolcu indir", "people", 50, 10, s => s.passengers),
        new AchDef("pass100", "Hat Ustası", "100 yolcu indir", "people", 200, 100, s => s.passengers),
        new AchDef("first_win", "Görev Fatihi", "Bir görevi tamamla", "trophy", 50, 1, s => s.wins),
        new AchDef("wins10", "Seri Şoför", "10 görev tamamla", "trophy", 150, 10, s => s.wins),
        new AchDef("star_any", "Mükemmel Sürüş", "Bir görevi 3 yıldızla bitir", "star_w", 75, 1, s => ThreeStarLevels(s)),
        new AchDef("star15", "Yıldız Avcısı", "Toplam 15 yıldız topla", "star_w", 150, 15, s => StarSum(s)),
        new AchDef("rich", "Dolmuş Patronu", "Toplam 1000 altın kazan", "coin", 100, 1000, s => s.totalCoins),
        new AchDef("collector", "Koleksiyoncu", "4 farklı renge sahip ol", "bus", 75, 4, s => s.owned.Count),
        new AchDef("combo5", "Kombo Ustası", "5'li kombo yap", "bolt", 75, 5, s => s.maxCombo),
        new AchDef("distance", "Yol Arkadaşı", "Toplam 10 km yol yap", "pin", 100, 10, s => s.meters / 1000f),
        new AchDef("clean", "Temiz Sürüş", "Hasarsız bir görev bitir", "shield", 100, 1, s => s.cleanWins),
        new AchDef("mission10", "Çaylak Şoför", "10 görev tamamla", "medal", 150, 10, s => ModeDone(s, 0)),
        new AchDef("mission50", "Hat Kahramanı", "50 görev tamamla", "medal", 400, 50, s => ModeDone(s, 0)),
        new AchDef("mission100", "Efsane Şoför", "Tüm görevleri tamamla", "medal", 1000, GameConfig.Levels, s => ModeDone(s, 0)),
        new AchDef("explorer", "Şehir Kaşifi", "Serbest modda 3 km yol yap", "pin", 100, 3, s => s.freeMeters / 1000f)
    };

    public static bool HasAchievement(string id) { return D.ach.Contains(id); }

    public static void CheckAchievements()
    {
        for (int i = 0; i < Achievements.Length; i++)
        {
            var a = Achievements[i];
            if (D.ach.Contains(a.id)) continue;
            if (a.value(D) >= a.target)
            {
                D.ach.Add(a.id);
                D.coins += a.reward;
                D.totalCoins += a.reward;
                if (OnAchievement != null) OnAchievement(a);
            }
        }
    }

    // ------------------------------------------------------------ geliştirici kısayolu
    public static void DevUnlockAll()
    {
        D.unlocked = new[] { GameConfig.Levels };
        D.coins += 1000;
        Save();
    }
}
