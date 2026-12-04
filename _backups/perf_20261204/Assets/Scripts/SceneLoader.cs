using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyun akışı (tek sahne): yükleme ekranı ile menü ↔ oyun geçişi yapar.
/// Harita sahnesi hiç yeniden yüklenmez; servis başlangıca konur, rota üretilir, HUD kurulur.
/// </summary>
public static class SceneLoader
{
    static Canvas canvas;
    static bool busy;

    public static readonly string[] Tips =
    {
        "İpucu: Yolcuyu durağa yavaşça yaklaşarak alın, ani fren yapmayın.",
        "İpucu: Kombo zinciri koparsa çarpan sıfırlanır. Temiz sürün!",
        "İpucu: Yakıt göstergesi kırmızıya girmeden istasyona uğrayın.",
        "İpucu: Ok her zaman bir sonraki durağa giden YOLU gösterir.",
        "İpucu: Garajdan servisin rengini ve cilasını değiştirebilirsiniz.",
        "İpucu: Her gün giriş yaparak artan günlük ödülleri toplayın.",
        "İpucu: Görevleri tamamlayarak ekstra altın kazanın.",
        "İpucu: Hasar aldıkça servis yavaşlar; çarpışmalardan kaçının.",
        "İpucu: Devrilirsen sol üstteki sıfırla düğmesi seni yola koyar.",
        "İpucu: Kontrolleri Ayarlar > Kontroller bölümünden değiştirebilirsin."
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { canvas = null; busy = false; }

    public static bool Busy { get { return busy; } }

    public static void StartGame()
    {
        if (busy) return;
        UITween.Run(RunGame());
    }

    public static void Restart() { StartGame(); }

    public static void ToMenu()
    {
        if (busy) return;
        UITween.Run(RunMenu());
    }

    static void Build()
    {
        if (canvas != null) return;
        Fonts.Init();
        canvas = Ui.MakeCanvas("LoadingCanvas", 1000);
        Object.DontDestroyOnLoad(canvas.gameObject);
        UIInput.EnsureEventSystem();
    }

    class Overlay
    {
        public RectTransform root;
        public CanvasGroup cg;
        public UIBar bar;
        public TMP_Text pct;
    }

    static Overlay MakeOverlay(string title)
    {
        var o = new Overlay();
        var root = Ui.NewRt("Loading", canvas.transform);
        root.Fill();
        o.root = root;
        o.cg = root.gameObject.AddComponent<CanvasGroup>();
        o.cg.alpha = 0f;

        var bg = Ui.Img(root, "Bg", Sprites.White(), Theme.Bg0, false, true);
        bg.rectTransform.Fill();
        var grad = Ui.Img(root, "Grad", Sprites.White(), Color.white);
        grad.rectTransform.Fill();
        grad.gameObject.AddComponent<UIGradient>().Set(new Color(0.16f, 0.22f, 0.5f, 1f), new Color(0.04f, 0.06f, 0.16f, 1f));
        var glow = Ui.Glow(root, new Color(1f, 0.78f, 0.1f, 0.25f), 1400f);
        glow.rectTransform.At(0.5f, 0.5f, 0f, 120f, 1400f, 1400f);

        var bus = BusView.Create(root, 640f, GameData.SelectedColor, GameData.D.finish);
        bus.GetComponent<RectTransform>().At(0.5f, 0.5f, 0f, 90f, 640f, 320f);
        bus.spin = 360f;

        var t = Ui.Txt(root, title, 64, Theme.Yellow, TextAlignmentOptions.Center, true);
        t.rectTransform.At(0.5f, 0.5f, 0f, 330f, 1400f, 90f);

        o.bar = Ui.Bar(root, 900f, 26f, Theme.Yellow);
        o.bar.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 190f, 900f, 26f);
        o.bar.speed = 3f;
        o.pct = Ui.Txt(root, "%0", 30, Theme.Dim, TextAlignmentOptions.Center, true);
        o.pct.rectTransform.At(0.5f, 0f, 0f, 150f, 400f, 40f);
        var tip = Ui.Txt(root, Tips[Random.Range(0, Tips.Length)], 30, Color.white, TextAlignmentOptions.Center, false, true);
        tip.rectTransform.At(0.5f, 0f, 0f, 80f, 1500f, 50f);
        return o;
    }

    static IEnumerator FadeIn(Overlay o)
    {
        float t = 0f;
        while (t < 0.3f) { t += Time.unscaledDeltaTime; o.cg.alpha = Mathf.Clamp01(t / 0.3f); yield return null; }
        o.cg.alpha = 1f;
    }

    static IEnumerator Progress(Overlay o, float minTime)
    {
        float shown = 0f, elapsed = 0f;
        while (shown < 0.999f || elapsed < minTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float target = Mathf.Min(1f, elapsed / minTime);
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 1.2f);
            o.bar.Value = shown;
            o.pct.text = "%" + Mathf.RoundToInt(shown * 100f);
            yield return null;
        }
    }

    // aşamalı yükleme göstergesi: ağır adımlar arasında ekran güncellenir, yüzde ve durum yazısı ilerler
    static float stageTarget, shownProgress;
    static string stageText = "";
    static bool animating;

    static void Stage(float target, string text)
    {
        stageTarget = Mathf.Max(stageTarget, target);
        stageText = text;
    }

    static IEnumerator Animate(Overlay o)
    {
        while (animating && o != null && o.bar != null && o.pct != null)
        {
            shownProgress = Mathf.MoveTowards(shownProgress, stageTarget, Time.unscaledDeltaTime * 0.7f);
            o.bar.Value = shownProgress;
            o.pct.text = "%" + Mathf.RoundToInt(shownProgress * 100f) + (string.IsNullOrEmpty(stageText) ? "" : "  •  " + stageText);
            yield return null;
        }
    }

    static IEnumerator FadeOut(Overlay o)
    {
        float t = 0f;
        while (t < 0.4f) { t += Time.unscaledDeltaTime; o.cg.alpha = 1f - Mathf.Clamp01(t / 0.4f); yield return null; }
        Object.Destroy(o.root.gameObject);
    }

    // ------------------------------------------------------------------ sahne geçişi
    static bool loadOk;

    /// <summary>İstenen harita sahnesi yüklü değilse yükler. loadOk=false ise yüklenemedi.</summary>
    static IEnumerator EnterScene(string scene)
    {
        loadOk = true;
        if (SceneRouter.IsLoaded(scene)) yield break;
        if (!SceneRouter.CanLoad(scene)) { loadOk = false; yield break; }
        Session.Loading = true;
        Stage(0.05f, "Harita yükleniyor (ilk açılış uzun sürebilir)");
        Application.backgroundLoadingPriority = ThreadPriority.High;   // yükleme daha hızlı ilerlesin
        var op = SceneRouter.Load(scene);
        if (op == null) { Session.Loading = false; Application.backgroundLoadingPriority = ThreadPriority.Normal; loadOk = false; yield break; }
        while (!op.isDone)
        {
            Stage(0.05f + 0.5f * Mathf.Clamp01(op.progress / 0.9f), "Harita yükleniyor (ilk açılış uzun sürebilir)");
            yield return null;
        }
        Application.backgroundLoadingPriority = ThreadPriority.Normal;
        yield return null;
        yield return null;
        Session.Loading = false;
        Time.timeScale = 1f;
        UIInput.EnsureEventSystem();
        Stage(0.58f, "Yol ağı hazırlanıyor");
        yield return null;
        MapRuntime.Ensure();
        yield return null;
    }

    static IEnumerator Abort(Overlay o, string message)
    {
        animating = false;
        UIBootstrap.TeardownRun();
        UIBootstrap.DestroyMenu();
        var map = MapRuntime.Ensure();
        if (map != null && map.HasCar)
        {
            map.SetVehicle(Vehicles.Selected);
            map.Freeze(true);
            map.ResetToSpawn();
            map.SetTimeOfDay(0);
            map.SetWeather(0);
            map.EnterMenuCamera(0);
        }
        UIBootstrap.StartMenu();
        UIAudio.PlayMusic();
        UIToast.Show(message, "warning", Theme.Red);
        yield return FadeOut(o);
        busy = false;
    }

    // ------------------------------------------------------------------ menü → oyun
    static IEnumerator RunGame()
    {
        busy = true;
        Build();
        Time.timeScale = 1f;
        var o = MakeOverlay("SERVİS SİMÜLATÖR");
        stageTarget = 0.03f; shownProgress = 0f; stageText = "Hazırlanıyor"; animating = true;
        UITween.Run(Animate(o));
        yield return FadeIn(o);
        UIAudio.StopMusic();

        UIBootstrap.TeardownRun();
        UIBootstrap.DestroyMenu();
        yield return null;

        int mode = GameData.Mode, level = GameData.CurrentLevel;
        bool mission = !GameData.IsFree(mode);
        if (mission && !Missions.Available)
        {
            yield return Abort(o, "Görev leveli bulunamadı. Unity'de ServisMap > Generate Levels ve Tools > Servis Kurulum çalıştır.");
            yield break;
        }

        yield return EnterScene(SceneRouter.SceneForMode(mode));
        if (!loadOk)
        {
            yield return Abort(o, (mission ? "Görev haritası (City)" : "Serbest harita (SampleScene)") + " yüklenemedi. Sahneyi Build Settings'e ekle.");
            yield break;
        }

        Stage(0.66f, "Araç kuruluyor");
        yield return null;
        var map = MapRuntime.Ensure();
        if (mission) map.PrepareMission(level);
        map.SetVehicle(Vehicles.Selected);
        if (!map.HasCar && Vehicles.Selected != 0) map.SetVehicle(0);
        if (map == null || !map.HasCar)
        {
            yield return Abort(o, "Araç oluşturulamadı: haritada araç (CarController) yok.");
            yield break;
        }

        map.Freeze(true);
        map.ResetToSpawn();
        map.SetTimeOfDay(MapRuntime.TimeForLevel(mode, level));
        if (!mission) map.SetWeather(0);
        yield return null;

        Stage(0.8f, mission ? "Görev rotası hazırlanıyor" : "Hazırlanıyor");
        yield return null;
        RoutePlan plan = null;
        if (mission) plan = RouteBuilder.BuildMission(level, map);

        Stage(0.92f, "Arayüz kuruluyor");
        yield return null;
        GameManager.Create(mode, level, plan);
        UIManager.Create();
        map.EnterPlayCamera();
        if (mission) TrafficSystem.Begin(level);          // NPC trafiği (sadece Görev haritası)
        GameData.ApplyQuality();
        yield return null;
        yield return null;

        Stage(1f, "Başlıyor");
        float wait = 0f;
        while ((shownProgress < 0.999f || wait < 0.5f) && wait < 4f) { wait += Time.unscaledDeltaTime; yield return null; }
        animating = false;
        yield return FadeOut(o);
        busy = false;
    }

    // ------------------------------------------------------------------ oyun → menü
    static IEnumerator RunMenu()
    {
        busy = true;
        Build();
        Time.timeScale = 1f;
        var o = MakeOverlay("ANA MENÜ");
        yield return FadeIn(o);

        UIBootstrap.TeardownRun();
        yield return null;

        // menü her zaman Serbest Mod haritasında (SampleScene) açılır; yüklenemezse bulunulan sahnede açılır
        yield return EnterScene(SceneRouter.FreeScene);
        var map = MapRuntime.Ensure();
        if (map != null && map.HasCar)
        {
            map.SetVehicle(Vehicles.Selected);
            map.Freeze(true);
            map.ResetToSpawn();
            map.SetTimeOfDay(0);
            map.SetWeather(0);
            map.EnterMenuCamera(0);
        }
        UIBootstrap.StartMenu();
        UIAudio.PlayMusic();
        yield return Progress(o, 0.9f);
        yield return FadeOut(o);
        busy = false;
    }
}
