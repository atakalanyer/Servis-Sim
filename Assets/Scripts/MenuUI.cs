using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum MenuScreen { Intro, Login, Home, Modes, Levels, Garage, Stats, Missions, Achievements, Records, Settings, HowTo, Credits, Controls }

/// <summary>
/// Ana menü sistemi (çekirdek): arka plan, sahne geçişleri, üst çubuk.
/// Ekranlar MenuUI.Main.cs / MenuUI.Meta.cs / MenuUI.Misc.cs dosyalarındadır.
/// </summary>
public partial class MenuUI : MonoBehaviour
{
    public static bool introSeen;

    /// <summary>Haritadaki gerçek 3B sahne arka plan olarak kullanılabiliyor mu?</summary>
    static bool use3D { get { return MapRuntime.I != null && MapRuntime.I.HasCar; } }

    Canvas canvas;
    RectTransform root, host;
    CanvasGroup hostCg;
    Image dim;
    float dimTarget;
    RawImage stars, dash;
    readonly RawImage[] layers = new RawImage[3];
    readonly float[] layerOff = new float[3];
    readonly float[] layerH = { 430f, 470f, 520f };
    readonly RectTransform[] clouds = new RectTransform[4];
    readonly float[] cloudSpeed = { 14f, 9f, 20f, 6f };
    float dashOff, driveSpeed = 1f;

    readonly Stack<MenuScreen> history = new Stack<MenuScreen>();
    readonly List<Action> tickers = new List<Action>();
    MenuScreen cur = (MenuScreen)(-1);
    bool transitioning;
    TMP_Text coinTxt, starTxt;
    int shownCoins = -1;
    UIModal modal;
    UIModal freeModal;      // Serbest Mod ayar penceresi (açıkken arka plan kamerası döner)

    void Awake()
    {
        Fonts.Init();
        UIAudio.Ensure();
        UIInput.EnsureEventSystem();
        GameData.EnsureMissions();
        GameData.ApplySettings();
    }

    void Start()
    {
        canvas = Ui.MakeCanvas("MenuCanvas2", 10);
        canvas.transform.SetParent(transform, false);
        root = (RectTransform)canvas.transform;
        BuildBackground();
        host = Ui.NewRt("Host", root);
        host.Fill();
        hostCg = host.gameObject.AddComponent<CanvasGroup>();
        hostCg.alpha = 0f;

        MenuScreen first;
        if (!introSeen) first = MenuScreen.Intro;
        else first = GameData.HasProfile ? MenuScreen.Home : MenuScreen.Login;
        UIAudio.PlayMusic();
        Go(first, false);
    }

    // ------------------------------------------------------------------ arka plan
    void BuildBackground()
    {
        var bg = Ui.NewRt("Background", root);
        bg.Fill();

        if (use3D)
        {
            // arkada canlı 3B şehir var: sadece okunabilirlik için yumuşak gölgeler
            var top = Ui.Img(bg, "TopShade", Sprites.White(), Color.white);
            top.rectTransform.StretchX(1f, 0f, 300f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f);
            top.gameObject.AddComponent<UIGradient>().Set(new Color(0.02f, 0.03f, 0.1f, 0.75f), new Color(0.02f, 0.03f, 0.1f, 0f));
            var bot = Ui.Img(bg, "BottomShade", Sprites.White(), Color.white);
            bot.rectTransform.StretchX(0f, 0f, 380f);
            bot.rectTransform.pivot = new Vector2(0.5f, 0f);
            bot.gameObject.AddComponent<UIGradient>().Set(new Color(0.02f, 0.03f, 0.1f, 0f), new Color(0.02f, 0.03f, 0.1f, 0.85f));
            var side = Ui.Glow(bg, new Color(0.02f, 0.03f, 0.1f, 0.88f), 2200f);
            side.rectTransform.At(0f, 0.5f, 100f, 0f, 2200f, 2200f);
            dim = Ui.Img(bg, "Dim", Sprites.White(), new Color(0.02f, 0.03f, 0.1f, 0f));
            dim.rectTransform.Fill();
            var vg3 = Ui.Img(bg, "Vignette", Sprites.Vignette(), new Color(0f, 0f, 0f, 0.5f));
            vg3.rectTransform.Fill();
            return;
        }

        var sky = Ui.Raw(bg, "Sky", Sprites.SkyTex());
        sky.rectTransform.Fill();
        stars = Ui.Raw(bg, "Stars", Sprites.StarsTex());
        stars.rectTransform.anchorMin = new Vector2(0f, 0.38f);
        stars.rectTransform.anchorMax = new Vector2(1f, 1f);
        stars.rectTransform.offsetMin = stars.rectTransform.offsetMax = Vector2.zero;
        stars.color = new Color(1f, 1f, 1f, 0.7f);

        var sun = Ui.Glow(bg, new Color(1f, 0.68f, 0.28f, 0.55f), 1500f);
        sun.rectTransform.At(0.72f, 0.4f, 0f, 0f, 1500f, 1500f);

        for (int i = 0; i < clouds.Length; i++)
        {
            var c = Ui.Img(bg, "Cloud" + i, Sprites.Cloud(), new Color(1f, 0.85f, 0.9f, 0.16f));
            float w = 360f + i * 90f;
            c.rectTransform.At(0f, 0.5f, i * 520f - 200f, 120f + i * 70f, w, w * 0.5f);
            clouds[i] = c.rectTransform;
        }

        for (int i = 0; i < 3; i++)
        {
            var l = Ui.Raw(bg, "Skyline" + i, Sprites.SkylineTex(i));
            l.rectTransform.anchorMin = new Vector2(0f, 0f);
            l.rectTransform.anchorMax = new Vector2(1f, 0f);
            l.rectTransform.pivot = new Vector2(0.5f, 0f);
            l.rectTransform.sizeDelta = new Vector2(0f, layerH[i]);
            l.rectTransform.anchoredPosition = new Vector2(0f, 150f - i * 20f);
            l.uvRect = new Rect(i * 0.31f, 0f, 480f / layerH[i], 1f);
            layers[i] = l;
        }

        // yol
        var road = Ui.Img(bg, "Road", Sprites.White(), Color.white);
        road.rectTransform.StretchX(0f, 0f, 190f);
        road.rectTransform.pivot = new Vector2(0.5f, 0f);
        road.rectTransform.anchoredPosition = Vector2.zero;
        road.gameObject.AddComponent<UIGradient>().Set(new Color(0.16f, 0.17f, 0.24f), new Color(0.06f, 0.07f, 0.12f));
        var edge = Ui.Img(bg, "RoadEdge", Sprites.White(), new Color(1f, 0.78f, 0.1f, 0.9f));
        edge.rectTransform.StretchX(0f, 188f, 5f);
        edge.rectTransform.pivot = new Vector2(0.5f, 0f);
        dash = Ui.Raw(bg, "Dash", Sprites.DashTex());
        dash.rectTransform.anchorMin = new Vector2(0f, 0f);
        dash.rectTransform.anchorMax = new Vector2(1f, 0f);
        dash.rectTransform.pivot = new Vector2(0.5f, 0f);
        dash.rectTransform.sizeDelta = new Vector2(0f, 8f);
        dash.rectTransform.anchoredPosition = new Vector2(0f, 62f);
        dash.color = new Color(1f, 1f, 1f, 0.55f);
        dash.uvRect = new Rect(0f, 0f, 7.5f, 1f);

        dim = Ui.Img(bg, "Dim", Sprites.White(), new Color(0.02f, 0.03f, 0.1f, 0f));
        dim.rectTransform.Fill();
        var vg = Ui.Img(bg, "Vignette", Sprites.Vignette(), new Color(0f, 0f, 0f, 0.55f));
        vg.rectTransform.Fill();
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        driveSpeed = Mathf.Lerp(driveSpeed, cur == MenuScreen.Home || cur == MenuScreen.Intro ? 1f : 0.35f, 1f - Mathf.Exp(-3f * dt));
        float[] spd = { 0.0035f, 0.009f, 0.022f };
        for (int i = 0; i < 3; i++)
        {
            if (layers[i] == null) continue;
            layerOff[i] = Mathf.Repeat(layerOff[i] + spd[i] * driveSpeed * dt, 1f);
            Rect r = layers[i].uvRect;
            r.x = layerOff[i] + i * 0.31f;
            layers[i].uvRect = r;
        }
        if (dash != null)
        {
            dashOff = Mathf.Repeat(dashOff + 0.55f * driveSpeed * dt, 1f);
            dash.uvRect = new Rect(dashOff, 0f, 7.5f, 1f);
        }
        for (int i = 0; i < clouds.Length; i++)
        {
            if (clouds[i] == null) continue;
            var p = clouds[i].anchoredPosition;
            p.x += cloudSpeed[i] * dt;
            if (p.x > 2200f) p.x = -700f;
            clouds[i].anchoredPosition = p;
        }
        if (stars != null) stars.color = new Color(1f, 1f, 1f, 0.55f + 0.2f * Mathf.Sin(Time.unscaledTime * 1.7f));
        if (dim != null)
        {
            Color c = dim.color;
            c.a = Mathf.MoveTowards(c.a, dimTarget, dt * 1.6f);
            dim.color = c;
        }

        if (coinTxt != null && shownCoins != GameData.D.coins)
        {
            shownCoins = GameData.D.coins;
            coinTxt.text = Ui.Num(shownCoins);
        }
        // 3B arka plan sabit; yalnızca Serbest Mod penceresi açıkken şehir etrafında yavaşça döner (kapanınca durur)
        if (use3D) MapRuntime.I.MenuOrbit = freeModal != null && freeModal.IsOpen;
        for (int i = 0; i < tickers.Count; i++)
        {
            try { tickers[i](); }
            catch (MissingComponentException) { }
            catch (MissingReferenceException) { }
            catch (NullReferenceException) { }
        }

        if (UIInput.Down(UIKey.Escape) && !transitioning)
        {
            if (modal != null && modal.IsOpen) modal.Close();
            else if (cur == MenuScreen.Home) ConfirmQuit();
            else if (cur != MenuScreen.Intro && cur != MenuScreen.Login) Back();
        }
    }

    // ------------------------------------------------------------------ gezinme
    public void Go(MenuScreen s, bool push = true)
    {
        if (transitioning) return;
        if (push && cur != (MenuScreen)(-1) && cur != MenuScreen.Intro && cur != MenuScreen.Login) history.Push(cur);
        StartCoroutine(Switch(s));
    }

    public void Back()
    {
        if (history.Count > 0) Go(history.Pop(), false);
        else Go(MenuScreen.Home, false);
    }

    IEnumerator Switch(MenuScreen s)
    {
        transitioning = true;
        float t = 0f;
        if (hostCg.alpha > 0.01f)
        {
            while (t < 0.14f) { t += Time.unscaledDeltaTime; hostCg.alpha = 1f - Mathf.Clamp01(t / 0.14f); yield return null; }
        }
        tickers.Clear();
        coinTxt = null;
        starTxt = null;
        shownCoins = -1;
        for (int i = host.childCount - 1; i >= 0; i--) Destroy(host.GetChild(i).gameObject);
        yield return null;

        cur = s;
        if (use3D) MapRuntime.I.SetMenuShot(ShotFor(s));
        dimTarget = (s == MenuScreen.Home || s == MenuScreen.Intro || s == MenuScreen.Login) ? 0.22f : 0.5f;
        var page = Ui.NewRt("Page", host);
        page.Fill();
        try { BuildScreen(s, page); }
        catch (Exception ex)
        {
            Debug.LogError("Menü ekranı kurulamadı (" + s + "): " + ex);
            for (int i = page.childCount - 1; i >= 0; i--) Destroy(page.GetChild(i).gameObject);
            tickers.Clear();
            BuildErrorScreen(page, s, ex);
        }
        try { Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(page); }
        catch (Exception) { }
        UIAudio.Whoosh();

        t = 0f;
        page.anchoredPosition = new Vector2(60f, 0f);
        while (t < 0.28f)
        {
            t += Time.unscaledDeltaTime;
            float k = UITween.OutCubic(Mathf.Clamp01(t / 0.28f));
            hostCg.alpha = k;
            page.anchoredPosition = new Vector2(60f * (1f - k), 0f);
            yield return null;
        }
        hostCg.alpha = 1f;
        page.anchoredPosition = Vector2.zero;
        transitioning = false;
    }

    /// <summary>Bir ekran kurulurken hata olursa boş kalmasın: hatayı gösterir, geri dönmeyi sağlar.</summary>
    void BuildErrorScreen(RectTransform p, MenuScreen s, Exception ex)
    {
        var card = Ui.Card(p, "Error", Theme.Bg1, 36);
        card.At(0.5f, 0.5f, 0f, 0f, 1300f, 620f);
        var t = Ui.Txt(card, "BU EKRAN AÇILAMADI", 56, Theme.Red, TextAlignmentOptions.Center, true);
        t.rectTransform.At(0.5f, 1f, 0f, -34f, 1200f, 80f);
        string msg = ex.GetType().Name + ": " + ex.Message;
        var m = Ui.Txt(card, "Ekran: " + s + "\n" + msg, 28, Color.white, TextAlignmentOptions.Center, false, true);
        m.rectTransform.At(0.5f, 1f, 0f, -130f, 1180f, 230f);
        var h = Ui.Txt(card, "Bu yazının ekran görüntüsünü gönderirsen hemen düzeltirim.", 26, Theme.Dim, TextAlignmentOptions.Center, false, true);
        h.rectTransform.At(0.5f, 1f, 0f, -380f, 1180f, 40f);
        var back = Ui.Button(card, "GERİ", BtnStyle.Yellow, 360f, 96f, () => { history.Clear(); Go(MenuScreen.Home, false); }, "back", 40);
        back.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 40f, 360f, 96f);
    }

    static int ShotFor(MenuScreen s)
    {
        switch (s)
        {
            case MenuScreen.Intro: return 3;
            case MenuScreen.Login:
            case MenuScreen.Home: return 0;
            case MenuScreen.Garage: return 2;
            default: return 1;
        }
    }

    void BuildScreen(MenuScreen s, RectTransform p)
    {
        switch (s)
        {
            case MenuScreen.Intro: BuildIntro(p); break;
            case MenuScreen.Login: BuildLogin(p); break;
            case MenuScreen.Home: BuildHome(p); break;
            case MenuScreen.Modes: BuildModes(p); break;
            case MenuScreen.Levels: BuildLevels(p); break;
            case MenuScreen.Garage: BuildGarage(p); break;
            case MenuScreen.Stats: BuildStats(p); break;
            case MenuScreen.Missions: BuildMissions(p); break;
            case MenuScreen.Achievements: BuildAchievements(p); break;
            case MenuScreen.Records: BuildRecords(p); break;
            case MenuScreen.Settings: BuildSettings(p); break;
            case MenuScreen.HowTo: BuildHowTo(p); break;
            case MenuScreen.Credits: BuildCredits(p); break;
            case MenuScreen.Controls: BuildControls(p); break;
        }
    }

    // ------------------------------------------------------------------ ortak parçalar
    /// <summary>Alt ekranlar için üst çubuk: geri düğmesi + başlık + altın/yıldız.</summary>
    RectTransform Header(RectTransform p, string title, bool showStars = true)
    {
        var back = Ui.IconButton(p, "back", 90f, BtnStyle.Dark, Back);
        back.GetComponent<RectTransform>().At(0f, 1f, 40f, -30f, 90f, 90f);
        var t = Ui.Txt(p, title, 68, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.At(0.5f, 1f, 0f, -34f, 1100f, 90f);
        TopCounters(p, showStars);
        return p;
    }

    void TopCounters(RectTransform p, bool showStars)
    {
        TMP_Text ct;
        var coin = Ui.Pill(p, "coin", Ui.Num(GameData.D.coins), Color.white, out ct, 270f, 72f);
        coin.At(1f, 1f, -40f, -38f, 270f, 72f);
        coinTxt = ct;
        shownCoins = GameData.D.coins;
        if (showStars)
        {
            TMP_Text st;
            var star = Ui.Pill(p, "star", GameData.TotalStars() + "/" + (GameConfig.TotalLevels * 3), Color.white, out st, 260f, 72f);
            star.At(1f, 1f, -330f, -38f, 260f, 72f);
            starTxt = st;
        }
    }

    TMP_Text Label(Transform parent, string text, int size, Color c, TextAlignmentOptions al = TextAlignmentOptions.Center, bool heavy = true)
    {
        return Ui.Txt(parent, text, size, c, al, heavy);
    }

    void Toast(string msg, string icon = "info", bool bad = false)
    {
        UIToast.Show(msg, icon, bad ? Theme.Red : Theme.Yellow);
    }

    void ConfirmQuit()
    {
        if (modal != null && modal.IsOpen) return;
        modal = UIModal.Open(root, "ÇIKIŞ", 760f, 420f);
        var m = modal;
        var t = Ui.Txt(m.content, "Oyundan çıkmak istiyor musun?", 38, Color.white, TextAlignmentOptions.Center, true, true);
        t.rectTransform.At(0.5f, 1f, 0f, 0f, 640f, 110f);
        var row = Ui.HBox(m.content, "Row", 24f);
        row.At(0.5f, 0f, 0f, 20f, 660f, 100f);
        Ui.Button(row, "VAZGEÇ", BtnStyle.Green, 310f, 96f, () => m.Close(), null, 36);
        Ui.Button(row, "ÇIK", BtnStyle.Red, 310f, 96f, () =>
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }, "power", 36);
    }

    /// <summary>Küçük başlık etiketi (bölüm başlıkları).</summary>
    RectTransform SectionTitle(Transform parent, string text, float w)
    {
        var rt = Ui.NewRt("Section", parent);
        rt.sizeDelta = new Vector2(w, 64f);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = 64f;
        var bar = Ui.Panel(rt, "Bar", 4, Theme.Yellow);
        bar.rectTransform.At(0f, 0.5f, 0f, 0f, 8f, 40f);
        var t = Ui.Txt(rt, text, 40, Color.white, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.Fill(24f, 0f, 0f, 0f);
        return rt;
    }

    static string Stars(int n)
    {
        return n + "/3";
    }
}
