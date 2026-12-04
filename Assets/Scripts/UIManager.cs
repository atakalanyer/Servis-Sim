using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Telefon çentiği / köşe yuvarlaklığı için güvenli alana oturur.</summary>
public class SafeAreaFitter : MonoBehaviour
{
    Rect last;
    Vector2Int lastScreen;

    void Update()
    {
        var sa = Screen.safeArea;
        var sz = new Vector2Int(Screen.width, Screen.height);
        if (sa == last && sz == lastScreen) return;
        last = sa;
        lastScreen = sz;
        if (Screen.width <= 0 || Screen.height <= 0) return;
        var rt = (RectTransform)transform;
        rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}

/// <summary>
/// Oyun içi arayüz (HUD): süre, puan (sağ üst), kombo, hız göstergesi, yakıt, can, yolcu sayacı, hedef oku, minimap,
/// dokunmatik kontroller, duraklatma ve bölüm sonu ekranı. Tamamen kodla üretilir.
/// Arkadaşların kullanacağı: UIManager.Instance.ShowMessage / SetObjective / SetStopInfo
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    GameManager gm;
    Canvas canvas;
    RectTransform root, hud;
    bool touch;
    TouchControls controls;
    MinimapView minimap;

    TMP_Text coinChipTxt, timeTxt, scoreTxt, comboTxt, speedTxt, dirTxt, passTxt, boardTxt, objTxt, msgTxt, stopLbl, distTxt, countTxt, fuelPct, hpPct, hintTxt, levelNameTxt;
    Image lightsIcon, lightsIcon2, radioIcon, speedFill, damageImg, sigLIcon, sigRIcon, hazIcon, arrowImg, timeIcon, fuelIcon, hpIcon;
    UIBar fuelBar, hpBar, timeBar, comboBar, stopBar;
    RectTransform scoreCard, timeCard, msgRt, stopGroup, arrowWrap, comboChip;
    CanvasGroup msgCg, stopCg, hintCg, comboCg, arrowCg;
    Image[] pips = new Image[0];
    UIModal pauseModal, endModal, mapModal, radioModal;
    UIButton[] timeBtns;

    bool sigL, sigR, blinkOn, endShown;
    float blinkT, dispScore, speedShown, damageA, hintT, scorePulse, hornPulse;
    int lastTickSec = -1, msgToken;
    string customObjective = "";
    float externalDist = -1f;
    string externalName = "";
    float stopProg;
    string stopText = "";
    bool hornHasCarAudio;
    bool photo;
    int lastScore;

    // yol rehberi (hedefe giden gerçek yol)
    ServiceStop guideStop;
    float[] guideField;
    float guideTimer;
    float roadDist = -1f;
    Vector3 guideDir;
    bool hasGuideDir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    public static UIManager Create()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("UIManager");
        return go.AddComponent<UIManager>();
    }

    // ------------------------------------------------------------------ dış API
    public void ShowMessage(string text, bool good = false)
    {
        if (msgTxt == null) return;
        msgTxt.text = text;
        msgTxt.color = good ? Theme.Green : Color.white;
        int token = ++msgToken;
        msgCg.alpha = 1f;
        UITween.Pop(msgRt, 0.3f, 0.7f);
        UITween.Wait(1.6f, () => { if (token == msgToken && msgCg != null) UITween.Fade(msgCg, 0f, 0.4f); });
    }

    public void SetObjective(string text) { customObjective = text ?? ""; }

    public void SetStopInfo(string stopName, float distanceMeters)
    {
        externalName = stopName ?? "";
        externalDist = distanceMeters;
    }

    public void SetStopProgress(float p, string text)
    {
        stopProg = Mathf.Clamp01(p);
        stopText = text ?? "";
    }

    public void FlashDamage(float strength) { damageA = Mathf.Max(damageA, Mathf.Clamp01(strength) * 0.7f + 0.15f); }
    public void PulseScore() { scorePulse = 1f; }

    // ------------------------------------------------------------------ yaşam döngüsü
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Fonts.Init();
        UIAudio.Ensure();
        UIInput.EnsureEventSystem();
    }

    void Start()
    {
        gm = GameManager.Instance;
        if (gm == null) { Debug.LogWarning("UIManager: GameManager bulunamadı."); return; }
        touch = GameData.TouchScheme;
        UIDrive.SteerScale = GameData.D.steerSens;
        lastScore = gm.score;
        hornHasCarAudio = GameObject.Find("HornAudio") != null || GameObject.Find("VS_Horn") != null;
        Build();
        StartCoroutine(Intro());
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (CarRadio.I != null) CarRadio.I.TurnOff();
    }

    IEnumerator Intro()
    {
        yield return new WaitForSecondsRealtime(0.35f);
        UIAudio.Whoosh();
        ShowMessage(gm.IsFree ? "SERBEST MOD" : gm.def.name, false);
        yield return new WaitForSecondsRealtime(1.1f);
        for (int i = 3; i >= 1; i--)
        {
            countTxt.text = i.ToString();
            countTxt.color = Theme.Yellow;
            UITween.Pop(countTxt.rectTransform, 0.4f, 1.8f);
            UIAudio.Tick();
            yield return new WaitForSecondsRealtime(0.85f);
        }
        countTxt.text = "BAŞLA!";
        countTxt.color = Theme.Green;
        UITween.Pop(countTxt.rectTransform, 0.4f, 1.6f);
        UIAudio.Go();
        gm.BeginPlay();
        yield return new WaitForSecondsRealtime(0.8f);
        countTxt.text = "";
    }

    // ------------------------------------------------------------------ kurulum
    void Build()
    {
        canvas = Ui.MakeCanvas("GameCanvas", 100);
        canvas.transform.SetParent(transform, false);
        root = (RectTransform)canvas.transform;

        damageImg = Ui.Img(root, "Damage", Sprites.Vignette(), new Color(1f, 0.1f, 0.1f, 0f));
        damageImg.rectTransform.Fill();

        hud = Ui.NewRt("SafeArea", root);
        hud.Fill();
        hud.gameObject.AddComponent<SafeAreaFitter>();

        if (touch)
        {
            controls = TouchControls.Create(hud, false);
            controls.onSignal = ToggleSignal;
            controls.onHazard = ToggleHazard;
            sigLIcon = controls.sigLIcon;
            sigRIcon = controls.sigRIcon;
            hazIcon = controls.hazIcon;
        }

        BuildTop();
        BuildStatus();
        BuildPassengers();
        BuildSpeedo();
        BuildCenter();
        BuildMinimap();
        if (mirrors == null) mirrors = SideMirrors.Create(transform);
    }

    void BuildTop()
    {
        // sol üst: duraklat, kamera, aracı yola koy, far, radyo (kompakt, ama dokunması rahat: 72 px)
        const float B = 72f, G = 8f;
        var pause = Ui.IconButton(hud, "pause", B, BtnStyle.Dark, TogglePause);
        pause.GetComponent<RectTransform>().At(0f, 1f, 30f, -30f, B, B);
        var cam = Ui.IconButton(hud, "camera", B, BtnStyle.Dark, CycleCamera);
        cam.GetComponent<RectTransform>().At(0f, 1f, 30f + (B + G), -30f, B, B);
        var rec = Ui.IconButton(hud, "bus", B, BtnStyle.Orange, () => { if (gm != null) gm.RequestRecover(); });
        rec.GetComponent<RectTransform>().At(0f, 1f, 30f + (B + G) * 2f, -30f, B, B);

        var lt = Ui.IconButton(hud, "lights", B, BtnStyle.Dark, ToggleLights);
        lt.GetComponent<RectTransform>().At(0f, 1f, 30f + (B + G) * 3f, -30f, B, B);
        lightsIcon = lt.icon;
        var rdb = Ui.IconButton(hud, "music", B, BtnStyle.Dark, OpenRadio);
        rdb.GetComponent<RectTransform>().At(0f, 1f, 30f + (B + G) * 4f, -30f, B, B);
        radioIcon = rdb.icon;

        // bölüm bilgisi
        var lv = Ui.Card(hud, "LevelCard", Theme.Card, 22);
        lv.At(0f, 1f, 30f + (B + G) * 5f + 4f, -30f, 240f, B);
        string l1s = gm.IsFree ? "SERBEST MOD" : GameData.ModeShort(gm.Mode).ToUpper(new System.Globalization.CultureInfo("tr-TR")) + " • " + gm.Level;
        var l1 = Ui.Txt(lv, l1s, 18, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l1.rectTransform.StretchX(1f, -6f, 24f, 20f, 10f);
        levelNameTxt = Ui.Txt(lv, gm.def.name, 26, Color.white, TextAlignmentOptions.MidlineLeft, true);
        levelNameTxt.enableAutoSizing = true;
        levelNameTxt.fontSizeMin = 14f;
        levelNameTxt.fontSizeMax = 26f;
        levelNameTxt.rectTransform.StretchX(0f, 6f, 36f, 20f, 10f);

        // süre
        timeCard = Ui.Card(hud, "TimeCard", Theme.Card, 24);
        timeCard.At(0.5f, 1f, 0f, -26f, 270f, 80f);
        timeIcon = Ui.Icon(timeCard, "clock", 42f, Theme.Teal);
        timeIcon.rectTransform.At(0f, 0.5f, 24f, 0f, 42f, 42f);
        timeTxt = Ui.Txt(timeCard, Ui.Clock(gm.IsFree ? 0f : gm.def.time), 52, Color.white, TextAlignmentOptions.Center, true);
        timeTxt.rectTransform.Fill(76f, 16f, 0f, 0f);
        timeBar = Ui.Bar(hud, 270f, 10f, Theme.Teal);
        timeBar.GetComponent<RectTransform>().At(0.5f, 1f, 0f, -114f, 270f, 10f);
        timeBar.SetInstant(1f);
        if (gm.IsFree) timeBar.gameObject.SetActive(false);

        // hedef cümlesi
        var obj = Ui.Panel(hud, "ObjBg", 23, new Color(0f, 0f, 0f, 0.5f));
        obj.rectTransform.At(0.5f, 1f, 0f, -134f, 720f, 46f);
        objTxt = Ui.Txt(obj.rectTransform, "", 26, Color.white, TextAlignmentOptions.Center, true);
        objTxt.rectTransform.Fill(10f, 10f, 0f, 0f);

        // yön oku
        arrowWrap = Ui.NewRt("ArrowWrap", hud);
        arrowWrap.At(0.5f, 1f, 0f, -190f, 80f, 80f);
        arrowCg = arrowWrap.gameObject.AddComponent<CanvasGroup>();
        var ab = Ui.Img(arrowWrap, "ArrowBg", Sprites.Circle(), new Color(0f, 0f, 0f, 0.45f));
        ab.rectTransform.Fill();
        arrowImg = Ui.Icon(arrowWrap, "arrow", 52f, Theme.Yellow);
        arrowImg.rectTransform.At(0.5f, 0.5f, 0f, 0f, 52f, 52f);
        distTxt = Ui.Txt(hud, "", 26, Color.white, TextAlignmentOptions.Center, true);
        distTxt.rectTransform.At(0.5f, 1f, 0f, -274f, 600f, 34f);

        // puan: küçük yan çip (sağ üst köşe artık harita; harita BuildMinimap'te)
        scoreCard = Ui.Card(hud, "ScoreCard", Theme.Card, 22);
        scoreCard.At(1f, 1f, -30f - MapSize - 12f, -30f, 200f, 62f);
        var ico = Ui.Icon(scoreCard, "star_w", 34f, Theme.Yellow);
        ico.rectTransform.At(0f, 0.5f, 18f, 0f, 34f, 34f);
        scoreTxt = Ui.Txt(scoreCard, "0", 42, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        scoreTxt.rectTransform.Fill(60f, 18f, 4f, 4f);

        // kombo
        comboChip = Ui.Card(hud, "ComboChip", Theme.Card2, 20);
        comboChip.At(1f, 1f, -30f - MapSize - 12f, -148f, 200f, 62f);
        comboCg = comboChip.gameObject.AddComponent<CanvasGroup>();
        comboCg.alpha = 0f;
        var bolt = Ui.Icon(comboChip, "bolt", 32f, Theme.Orange);
        bolt.rectTransform.At(0f, 0.5f, 14f, 4f, 32f, 32f);
        comboTxt = Ui.Txt(comboChip, "KOMBO x2", 26, Color.white, TextAlignmentOptions.MidlineLeft, true);
        comboTxt.rectTransform.Fill(54f, 8f, 0f, 10f);
        comboBar = Ui.Bar(comboChip, 160f, 6f, Theme.Orange);
        comboBar.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 8f, 160f, 6f);
    }

    float MapSize { get { return touch ? 220f : 250f; } }

    void BuildStatus()
    {
        var card = Ui.Card(hud, "StatusCard", Theme.Card, 28);
        if (touch) card.At(0f, 1f, 30f, -118f, 330f, 104f);
        else card.At(0f, 0f, 30f, 30f, 330f, 104f);

        fuelIcon = Ui.Icon(card, "fuel", 34f, Theme.Orange);
        fuelIcon.rectTransform.At(0f, 1f, 18f, -14f, 34f, 34f);
        fuelBar = Ui.Bar(card, 190f, 18f, Theme.Orange);
        fuelBar.GetComponent<RectTransform>().At(0f, 1f, 64f, -22f, 190f, 18f);
        fuelBar.SetInstant(gm.fuel);
        fuelPct = Ui.Txt(card, "100%", 24, Color.white, TextAlignmentOptions.MidlineRight, true);
        fuelPct.rectTransform.At(1f, 1f, -16f, -14f, 84f, 34f);

        hpIcon = Ui.Icon(card, "heart", 34f, Theme.Red);
        hpIcon.rectTransform.At(0f, 1f, 18f, -56f, 34f, 34f);
        hpBar = Ui.Bar(card, 190f, 18f, Theme.Red);
        hpBar.GetComponent<RectTransform>().At(0f, 1f, 64f, -64f, 190f, 18f);
        hpBar.SetInstant(gm.health);
        hpPct = Ui.Txt(card, "100%", 24, Color.white, TextAlignmentOptions.MidlineRight, true);
        hpPct.rectTransform.At(1f, 1f, -16f, -56f, 84f, 34f);
        if (gm.IsFree) card.gameObject.SetActive(false);

        // kontrol ipucu
        var hint = Ui.Card(hud, "Hint", new Color(0.04f, 0.06f, 0.16f, 0.9f), 24);
        string hs;
        if (touch)
        {
            hint.At(0.5f, 0f, 0f, 400f, 700f, 64f);
            hs = "<b>Direksiyonu çevir</b>, sağdan <b>GAZ</b>'a bas.  Durakta yavaşla!";
        }
        else
        {
            hint.At(0f, 0f, 30f, 146f, 540f, 128f);
            hs = "<b>W / S</b> Gaz - Fren     <b>A / D</b> Direksiyon\n<b>Boşluk</b> El freni     <b>H</b> Korna     <b>Q / E</b> Sinyal\n<b>L</b> Far   <b>X</b> Dörtlü   <b>T</b> Radyo   <b>R</b> Yola koy\n<b>1-6</b> Kamera     <b>M</b> Harita     <b>Esc</b> Duraklat";
        }
        hintCg = hint.gameObject.AddComponent<CanvasGroup>();
        hintTxt = Ui.Txt(hint, hs, touch ? 22 : 20, Theme.Dim, touch ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft, false, true);
        hintTxt.rectTransform.Fill(22f, 16f, 10f, 10f);
        hintT = 0f;
    }

    void BuildPassengers()
    {
        float w = touch ? 480f : 520f;
        var card = Ui.Card(hud, "PassCard", Theme.Card, 24);
        card.At(0.5f, 0f, 0f, 28f, w, 96f);
        var t = Ui.Txt(card, gm.IsFree ? "TESLİM EDİLEN" : "YOLCU TESLİMİ", 20, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.At(0f, 1f, 22f, -10f, 260f, 28f);
        passTxt = Ui.Txt(card, gm.IsFree ? "0" : "0 / " + gm.def.passengers, 36, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        passTxt.rectTransform.At(1f, 1f, -22f, -4f, 200f, 44f);
        boardTxt = Ui.Txt(card, "", 20, Theme.Teal, TextAlignmentOptions.MidlineLeft, true);
        boardTxt.rectTransform.At(0f, 1f, 22f, -38f, 280f, 26f);

        int n = gm.IsFree ? 0 : Mathf.Clamp(gm.def.passengers, 1, 14);
        pips = new Image[n];
        float step = Mathf.Min(44f, (w - 60f) / Mathf.Max(1, n));
        float x0 = -(n - 1) * step * 0.5f;
        for (int i = 0; i < n; i++)
        {
            var p = Ui.Img(card, "Pip" + i, Sprites.Circle(), new Color(1f, 1f, 1f, 0.14f));
            p.rectTransform.At(0.5f, 0f, x0 + i * step, 12f, 28f, 28f);
            pips[i] = p;
        }

        stopGroup = Ui.NewRt("StopGroup", hud);
        stopGroup.At(0.5f, 0.5f, 0f, -170f, 600f, 80f);
        stopCg = stopGroup.gameObject.AddComponent<CanvasGroup>();
        stopCg.alpha = 0f;
        stopLbl = Ui.Txt(stopGroup, "", 30, Color.white, TextAlignmentOptions.Center, true);
        stopLbl.rectTransform.At(0.5f, 1f, 0f, 0f, 600f, 40f);
        stopBar = Ui.Bar(stopGroup, 460f, 20f, Theme.Green);
        stopBar.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 6f, 460f, 20f);
    }

    void BuildSpeedo()
    {
        const float S = 380f;
        var sp = Ui.NewRt("Speedo", hud);
        if (touch)
        {
            // mobil: araç önünü kapatmasın diye sol üst bölgeye, küçük (~190 px) ve güvenli alana (hud = SafeArea) bağlı.
            // Üstteki düğme sırasının (pause...radyo) ve durum kartının (yakıt/can) altına yerleşir; serbest modda durum kartı yok.
            float top = gm != null && gm.IsFree ? -118f : -232f;
            sp.At(0f, 1f, 30f, top, S, S);
            sp.localScale = Vector3.one * 0.5f;
        }
        else
        {
            sp.At(1f, 0f, -30f, 30f, S, S);
            sp.localScale = Vector3.one * 0.6f;   // kompakt gösterge (≈228 px)
        }
        var disc = Ui.Img(sp, "Disc", Sprites.Circle(), new Color(0.04f, 0.06f, 0.16f, 0.82f));
        disc.rectTransform.At(0.5f, 0.5f, 0f, 0f, S * 0.94f, S * 0.94f);

        var tr = Ui.Img(sp, "Track", Sprites.Ring(36), new Color(1f, 1f, 1f, 0.13f));
        tr.rectTransform.At(0.5f, 0.5f, 0f, 0f, S, S);
        SetupArc(tr);
        speedFill = Ui.Img(sp, "Fill", Sprites.Ring(36), Theme.Teal);
        speedFill.rectTransform.At(0.5f, 0.5f, 0f, 0f, S, S);
        SetupArc(speedFill);
        speedFill.fillAmount = 0f;

        float rad = S * 0.5f - 62f;
        for (int i = 0; i < 10; i++)
        {
            float a = 225f - 30f * i;
            float ar = a * Mathf.Deg2Rad;
            bool major = i % 3 == 0;
            var tk = Ui.Img(sp, "Tick" + i, Sprites.White(), new Color(1f, 1f, 1f, major ? 0.7f : 0.35f));
            tk.rectTransform.At(0.5f, 0.5f, Mathf.Cos(ar) * rad, Mathf.Sin(ar) * rad, 4f, major ? 20f : 12f);
            tk.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a - 90f);
        }

        speedTxt = Ui.Txt(sp, "0", 112, Color.white, TextAlignmentOptions.Center, true);
        speedTxt.rectTransform.At(0.5f, 0.5f, 0f, 26f, 260f, 130f);
        var unit = Ui.Txt(sp, "km/sa", 30, Theme.Dim, TextAlignmentOptions.Center, true);
        unit.rectTransform.At(0.5f, 0.5f, 0f, -44f, 200f, 40f);
        dirTxt = Ui.Txt(sp, "", 26, Theme.Teal, TextAlignmentOptions.Center, true);
        dirTxt.rectTransform.At(0.5f, 0.5f, 0f, -84f, 220f, 34f);

        if (touch) return;

        // bilgisayar: sinyal + korna + far + flaşör düğmeleri, göstergenin soluna tek sıra (Q sol sinyal, H korna, E sağ sinyal)
        float xr = -(30f + S * 0.6f + 16f);
        const float gap = 10f;
        var right = Ui.IconButton(hud, "sig_r", 64f, BtnStyle.Dark, () => ToggleSignal(false));
        right.GetComponent<RectTransform>().At(1f, 0f, xr, 30f, 64f, 64f);
        sigRIcon = right.icon;
        KeyCap("E", xr - 14f, 98f);
        xr -= 64f + gap;
        var horn = Ui.IconButton(hud, "sound", 80f, BtnStyle.Yellow, Honk);
        horn.GetComponent<RectTransform>().At(1f, 0f, xr, 30f, 80f, 80f);
        KeyCap("H", xr - 22f, 114f);
        xr -= 80f + gap;
        var left = Ui.IconButton(hud, "sig_l", 64f, BtnStyle.Dark, () => ToggleSignal(true));
        left.GetComponent<RectTransform>().At(1f, 0f, xr, 30f, 64f, 64f);
        sigLIcon = left.icon;
        KeyCap("Q", xr - 14f, 98f);
        xr -= 64f + gap;
        var hz = Ui.IconButton(hud, "warning", 64f, BtnStyle.Dark, ToggleHazard);
        hz.GetComponent<RectTransform>().At(1f, 0f, xr, 30f, 64f, 64f);
        KeyCap("X", xr - 14f, 98f);
        xr -= 64f + gap;
        var lb = Ui.IconButton(hud, "lights", 64f, BtnStyle.Dark, ToggleLights);
        lb.GetComponent<RectTransform>().At(1f, 0f, xr, 30f, 64f, 64f);
        lightsIcon2 = lb.icon;
        KeyCap("L", xr - 14f, 98f);
    }

    void KeyCap(string k, float x, float y)
    {
        var c = Ui.Panel(hud, "Key" + k, 9, new Color(0f, 0f, 0f, 0.6f));
        c.rectTransform.At(1f, 0f, x, y, 36f, 30f);
        var t = Ui.Txt(c.rectTransform, k, 22, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.Fill();
    }

    void Honk()
    {
        hornPulse = 0.4f;
        if (!hornHasCarAudio && GameData.D.horn == 0) UIAudio.Horn();
    }

    static void SetupArc(Image im)
    {
        im.type = Image.Type.Filled;
        im.fillMethod = Image.FillMethod.Radial360;
        im.fillOrigin = (int)Image.Origin360.Bottom;
        im.fillClockwise = true;
        im.fillAmount = 0.75f;
        im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
    }

    void BuildCenter()
    {
        var pill = Ui.Panel(hud, "Msg", 44, new Color(0f, 0f, 0f, 0.55f));
        msgRt = pill.rectTransform;
        msgRt.At(0.5f, 0.5f, 0f, 200f, 1000f, 100f);
        msgCg = msgRt.gameObject.AddComponent<CanvasGroup>();
        msgCg.alpha = 0f;
        msgTxt = Ui.Txt(msgRt, "", 56, Color.white, TextAlignmentOptions.Center, true);
        msgTxt.rectTransform.Fill(20f, 20f, 0f, 0f);

        countTxt = Ui.Txt(hud, "", 220, Theme.Yellow, TextAlignmentOptions.Center, true);
        countTxt.rectTransform.At(0.5f, 0.5f, 0f, 0f, 900f, 300f);
    }

    void BuildMinimap()
    {
        var map = MapRuntime.I;
        if (map == null || map.Graph == null || map.MinimapTex == null) return;
        float size = MapSize;
        minimap = MinimapView.Create(hud, size, true);
        minimap.GetComponent<RectTransform>().At(1f, 1f, -30f, -30f, size, size);
        TMP_Text ct;
        var chip = Ui.Pill(hud, "coin", "0", Color.white, out ct, 200f, 54f);
        chip.At(1f, 1f, -30f - size - 12f, -30f - 62f - 8f, 200f, 54f);
        coinChipTxt = ct;
    }

    // ------------------------------------------------------------------ güncelleme
    void ToggleSignal(bool leftSide)
    {
        var vl = VehicleLights.Cur;
        if (vl != null) vl.ToggleSignal(leftSide);
        else { if (leftSide) { sigL = !sigL; if (sigL) sigR = false; } else { sigR = !sigR; if (sigR) sigL = false; } UIAudio.Click(); }
    }

    void ToggleHazard()
    {
        var vl = VehicleLights.Cur;
        if (vl != null) { vl.ToggleHazard(); ShowMessage(vl.Signal == 2 ? "Dörtlü flaşör açık" : "Dörtlü flaşör kapalı", false); }
    }

    void OpenRadio()
    {
        if (radioModal != null && radioModal.IsOpen) { radioModal.Close(); return; }
        var rd = CarRadio.Ensure();
        radioModal = UIModal.Open(root, "RADYO", 1400f, 820f);
        var mm = radioModal;
        var c = mm.content;
        var info = Ui.Txt(c, "", 30, Theme.Teal, TextAlignmentOptions.MidlineLeft, true);
        info.rectTransform.At(0f, 1f, 10f, 0f, 1000f, 50f);
        Action refreshInfo = () => info.text = rd.Station < 0 ? "Radyo kapalı — bir parça seç" : "Çalıyor: " + rd.SongTitle + "  •  " + rd.StationName + "  (" + rd.Genre + ")";
        refreshInfo();
        var buttons = new List<UIButton>();
        for (int i = 0; i < MusicSynth.Count; i++)
        {
            int idx = i;
            int col = i % 2, row = i / 2;
            var b = Ui.Button(c, (i + 1) + ".  " + MusicSynth.Titles[i] + "  •  " + MusicSynth.Genres[i], rd.Station == i ? BtnStyle.Teal : BtnStyle.Dark, 640f, 100f, null, "music", 30);
            b.GetComponent<RectTransform>().At(0f, 1f, 10f + col * 660f, -70f - row * 114f, 640f, 100f);
            buttons.Add(b);
            b.onClick = () => { rd.Play(idx); refreshInfo(); UIAudio.Click(); mm.Close(); ShowMessage("RADYO • " + rd.StationName + " — " + rd.SongTitle, true); };
        }
        var off = Ui.Button(c, "RADYOYU KAPAT", BtnStyle.Red, 640f, 96f, () => { rd.TurnOff(); mm.Close(); ShowMessage("Radyo kapalı", false); }, "close", 32);
        off.GetComponent<RectTransform>().At(0.5f, 0f, 0f, 20f, 640f, 96f);
        var tip = Ui.Txt(c, "Parçalar oyun içinde üretilen telifsiz müziklerdir. Klavyede T: bu ekran, Y: sonraki parça.", 24, Theme.Dim, TextAlignmentOptions.Center, false, true);
        tip.rectTransform.At(0.5f, 0f, 0f, 124f, 1300f, 40f);
    }

    void RadioNext(bool forward)
    {
        var rd = CarRadio.Ensure();
        if (forward) rd.Next(); else rd.Prev();
        if (rd.Station < 0) ShowMessage("Radyo kapalı", false);
        else ShowMessage("RADYO • " + rd.StationName + " — " + rd.SongTitle + " (" + rd.Genre + ")", true);
        UIAudio.Click();
    }

    void ToggleLights()
    {
        var vl = VehicleLights.Cur;
        if (vl == null) return;
        vl.CycleHeadlights();
        string[] n = { "Farlar kapalı", "Kısa farlar", "Uzun farlar" };
        ShowMessage(n[vl.HeadMode], false);
    }

    void CycleCamera()
    {
        int n = (GameData.D.camMode + 1) % MapRuntime.CamCount;
        // iç kamera yalnızca kabini olan araçlarda
        if (n == 4 && (MapRuntime.I == null || !MapRuntime.I.CabinAvailable)) n = (n + 1) % MapRuntime.CamCount;
        SetCamera(n);
    }

    void SetCamera(int i)
    {
        i = Mathf.Clamp(i, 0, MapRuntime.CamCount - 1);
        if (i == 4 && (MapRuntime.I == null || !MapRuntime.I.CabinAvailable))
        {
            // bu araçta iç kamera yok: sessizce kaput kamerasına geçip 4 ile 5'i aynı yapma
            ShowMessage("Bu araçta iç kamera yok", false);
            UIAudio.Error();
            return;
        }
        GameData.D.camMode = i;
        GameData.Save();
        if (MapRuntime.I != null) { MapRuntime.I.ApplyCamPreset(i); i = MapRuntime.I.CamMode; }
        ShowMessage((i + 1) + " • " + MapRuntime.CamNames[i] + " kamerası", false);
        UIAudio.Click();
    }

    SideMirrors mirrors;
    int shownTimeSec = -999, shownScore = -999, shownSpeed = -999, shownFuel = -999, shownHp = -999, shownPass = -999, shownBoard = -999, shownCoins = -999, shownDist = -999;
    string shownDistName;

    static void SetText(TMP_Text t, string s)
    {
        if (t != null && !string.Equals(t.text, s)) t.text = s;
    }

    void Update()
    {
        if (gm == null || root == null) return;

        if (UIInput.Down(UIKey.Escape) || UIInput.Down(UIKey.P)) TogglePause();
        if (gm.state == GameManager.State.Playing)
        {
            if (UIInput.Down(UIKey.H) && !hornHasCarAudio && GameData.D.horn == 0) UIAudio.Horn();
            if (UIInput.Down(UIKey.Q)) ToggleSignal(true);
            if (UIInput.Down(UIKey.E)) ToggleSignal(false);
            if (UIInput.Down(UIKey.R)) gm.RequestRecover();
            if (UIInput.Down(UIKey.C)) CycleCamera();
            if (UIInput.Down(UIKey.L)) ToggleLights();
            if (UIInput.Down(UIKey.X)) ToggleHazard();
            if (UIInput.Down(UIKey.T)) OpenRadio();
            if (UIInput.Down(UIKey.Y)) RadioNext(true);
            if (UIInput.Down(UIKey.N1)) SetCamera(0);
            if (UIInput.Down(UIKey.N2)) SetCamera(1);
            if (UIInput.Down(UIKey.N3)) SetCamera(2);
            if (UIInput.Down(UIKey.N4)) SetCamera(3);
            if (UIInput.Down(UIKey.N5)) SetCamera(4);
            if (UIInput.Down(UIKey.N6)) SetCamera(5);
            if (UIInput.Down(UIKey.M)) OpenMap(true);
            if (UIInput.Down(UIKey.Tab) && !touch) { photo = !photo; hud.gameObject.SetActive(!photo); }
        }

        // PC'de ekran korna düğmesi: kısa süre korna çaldır
        if (!touch)
        {
            if (hornPulse > 0f) { hornPulse -= Time.unscaledDeltaTime; UIDrive.Horn = true; }
            else if (UIDrive.Horn && gm.state == GameManager.State.Playing) UIDrive.Horn = false;
        }

        float dt = Time.unscaledDeltaTime;

        // süre
        if (gm.IsFree)
        {
            int es = Mathf.FloorToInt(gm.elapsed);
            if (es != shownTimeSec) { shownTimeSec = es; timeTxt.text = Ui.Clock(gm.elapsed); }
            timeTxt.color = Color.white;
        }
        else
        {
            int ts = Mathf.CeilToInt(gm.timeLeft);
            if (ts != shownTimeSec) { shownTimeSec = ts; timeTxt.text = Ui.Clock(gm.timeLeft); }
            bool low = gm.timeLeft <= 15f && gm.state == GameManager.State.Playing;
            Color tc = low ? Color.Lerp(Color.white, Theme.Red, Mathf.PingPong(Time.unscaledTime * 3f, 1f)) : Color.white;
            timeTxt.color = tc;
            timeIcon.color = low ? Theme.Red : Theme.Teal;
            timeBar.Value = gm.def.time <= 0f ? 0f : gm.timeLeft / gm.def.time;
            timeBar.SetColor(low ? Theme.Red : Theme.Teal);
            int sec = Mathf.CeilToInt(gm.timeLeft);
            if (low && sec != lastTickSec && sec <= 10 && sec > 0) UIAudio.Tick();
            lastTickSec = sec;
        }

        // puan kazanınca yukarı uçan +N yazısı
        if (gm.score > lastScore) FloatScore(gm.score - lastScore);
        lastScore = gm.score;

        // puan
        dispScore = Mathf.MoveTowards(dispScore, gm.score, Mathf.Max(120f, Mathf.Abs(gm.score - dispScore) * 4f) * dt);
        int scoreInt = Mathf.RoundToInt(dispScore);
        if (scoreInt != shownScore) { shownScore = scoreInt; scoreTxt.text = Ui.Num(scoreInt); }
        scorePulse = Mathf.MoveTowards(scorePulse, 0f, dt * 3f);
        scoreCard.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(scorePulse * Mathf.PI));

        // kombo
        bool showCombo = gm.combo >= 2 || (gm.combo >= 1 && gm.comboTimer > 0f);
        comboCg.alpha = Mathf.MoveTowards(comboCg.alpha, showCombo ? 1f : 0f, dt * 5f);
        if (showCombo)
        {
            comboTxt.text = "KOMBO x" + Mathf.Max(1, gm.combo);
            comboBar.Value = Mathf.Clamp01(gm.comboTimer / GameManager.ComboWindow);
        }

        // hız
        float target = Mathf.Min(gm.SpeedKmh, 140f);
        speedShown = Mathf.Lerp(speedShown, target, 1f - Mathf.Exp(-8f * dt));
        int speedInt = Mathf.RoundToInt(speedShown);
        if (speedInt != shownSpeed) { shownSpeed = speedInt; speedTxt.text = speedInt.ToString(); }
        float k = Mathf.Clamp01(speedShown / 120f);
        speedFill.fillAmount = 0.75f * k;
        speedFill.color = k < 0.55f ? Color.Lerp(Theme.Teal, Theme.Yellow, k / 0.55f) : Color.Lerp(Theme.Yellow, Theme.Red, (k - 0.55f) / 0.45f);
        SetText(dirTxt, DirText());

        // yakıt ve can
        if (!gm.IsFree)
        {
            fuelBar.Value = gm.fuel;
            hpBar.Value = gm.health;
            int fp = Mathf.RoundToInt(gm.fuel * 100f), hp = Mathf.RoundToInt(gm.health * 100f);
            if (fp != shownFuel) { shownFuel = fp; fuelPct.text = fp + "%"; }
            if (hp != shownHp) { shownHp = hp; hpPct.text = hp + "%"; }
            bool fuelLow = gm.fuel < 0.2f;
            Color fc = fuelLow ? Color.Lerp(Theme.Red, Theme.Orange, Mathf.PingPong(Time.unscaledTime * 3f, 1f)) : Theme.Orange;
            fuelBar.SetColor(fc);
            fuelIcon.color = fc;
            hpBar.SetColor(gm.health < 0.3f ? Theme.Red : Color.Lerp(Theme.Red, Theme.Green, Mathf.Clamp01((gm.health - 0.3f) / 0.7f)));
        }

        // yolcu
        int pk = gm.delivered * 1000 + (gm.IsFree ? 0 : gm.def.passengers);
        if (pk != shownPass) { shownPass = pk; passTxt.text = gm.IsFree ? gm.delivered.ToString() : gm.delivered + " / " + gm.def.passengers; }
        if (gm.onboard != shownBoard) { shownBoard = gm.onboard; boardTxt.text = gm.onboard > 0 ? "Araçta: " + gm.onboard + " yolcu" : ""; }
        for (int i = 0; i < pips.Length; i++)
        {
            Color pc = new Color(1f, 1f, 1f, 0.14f);
            if (i < gm.delivered) pc = Theme.Green;
            else if (i < gm.delivered + gm.onboard) pc = Theme.Teal;
            pips[i].color = Color.Lerp(pips[i].color, pc, 1f - Mathf.Exp(-12f * dt));
        }

        if (coinChipTxt != null && gm.coinsTaken != shownCoins) { shownCoins = gm.coinsTaken; coinChipTxt.text = shownCoins.ToString(); }

        // hedef / ok
        UpdateObjective();
        if (minimap != null) minimap.Refresh(gm);

        // durak ilerlemesi
        bool showStop = stopText.Length > 0;
        stopCg.alpha = Mathf.MoveTowards(stopCg.alpha, showStop ? 1f : 0f, dt * 6f);
        if (showStop)
        {
            SetText(stopLbl, stopText);
            stopBar.Value = stopProg;
        }

        // sinyaller (gerçek durum VehicleLights'ta)
        {
            var vl = VehicleLights.Cur;
            bool bl = vl != null && vl.BlinkOn;
            bool l = vl != null && vl.LeftOn, r = vl != null && vl.RightOn;
            if (sigLIcon != null) sigLIcon.color = l && bl ? Theme.Green : Color.white;
            if (sigRIcon != null) sigRIcon.color = r && bl ? Theme.Green : Color.white;
            if (hazIcon != null) hazIcon.color = vl != null && vl.Signal == 2 ? (bl ? Theme.Red : Theme.Orange) : Color.white;   // açıkken turuncu/kırmızı yanıp söner
            Color lc = vl == null || vl.HeadMode == 0 ? Color.white : (vl.HeadMode == 1 ? Theme.Green : Theme.Blue);
            if (lightsIcon != null) lightsIcon.color = lc;
            if (lightsIcon2 != null) lightsIcon2.color = lc;
            if (radioIcon != null) radioIcon.color = CarRadio.I != null && CarRadio.I.Station >= 0 ? Theme.Teal : Color.white;
        }

        // hasar
        damageA = Mathf.MoveTowards(damageA, 0f, dt * 1.2f);
        damageImg.color = new Color(1f, 0.1f, 0.1f, damageA);
        if (!gm.IsFree && gm.health < 0.25f && gm.state == GameManager.State.Playing)
            damageImg.color = new Color(1f, 0.1f, 0.1f, Mathf.Max(damageA, 0.12f + 0.1f * Mathf.Sin(Time.unscaledTime * 4f)));

        // ipucu
        if (gm.state == GameManager.State.Playing)
        {
            hintT += dt;
            hintCg.alpha = hintT < 9f ? 1f : Mathf.Clamp01(1f - (hintT - 9f));
        }
    }

    void FloatScore(int delta)
    {
        if (hud == null || delta <= 0) return;
        var t = Ui.Txt(hud, "+" + delta, delta >= 100 ? 64 : 50, Theme.Yellow, TextAlignmentOptions.Center, true);
        t.raycastTarget = false;
        t.rectTransform.At(1f, 1f, -470f, -70f, 240f, 80f);
        StartCoroutine(FloatRoutine(t));
    }

    IEnumerator FloatRoutine(TMP_Text t)
    {
        float k = 0f;
        var rt = t.rectTransform;
        Vector2 p0 = rt.anchoredPosition;
        while (k < 1f && t != null)
        {
            k += Time.unscaledDeltaTime / 1.3f;
            rt.anchoredPosition = p0 + new Vector2(0f, -90f * UITween.OutCubic(Mathf.Clamp01(k)));
            float a = k < 0.7f ? 1f : Mathf.Clamp01((1f - k) / 0.3f);
            t.color = new Color(Theme.Yellow.r, Theme.Yellow.g, Theme.Yellow.b, a);
            float sc = 1f + 0.35f * Mathf.Sin(Mathf.Clamp01(k * 3f) * Mathf.PI);
            rt.localScale = Vector3.one * sc;
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    string DirText()
    {
        if (gm.player == null || gm.playerRb == null || gm.playerRb.isKinematic) return "";
        if (speedShown < 2f) return "DURUYOR";
        float dot = Vector3.Dot(gm.playerRb.linearVelocity, gm.player.forward);
        return dot >= 0f ? "İLERİ" : "GERİ";
    }

    /// <summary>Hedef durağa giden yolu bulur (yol ağındaki mesafe alanı). Hedef değişince yeniden hesaplanır.</summary>
    void UpdateGuide(ServiceStop s)
    {
        var map = MapRuntime.I;
        hasGuideDir = false;
        roadDist = -1f;
        if (s == null || map == null || map.Graph == null || !map.Graph.Valid || gm.player == null) { guideStop = null; guideField = null; return; }
        var g = map.Graph;
        if (s != guideStop)
        {
            guideStop = s;
            int tn = g.Nearest(s.transform.position);
            guideField = tn >= 0 ? g.Distances(tn) : null;
            guideTimer = 0f;
        }
        if (guideField == null) return;
        int pn = g.Nearest(gm.player.position);
        if (pn < 0) return;
        float d = guideField[pn];
        if (float.IsPositiveInfinity(d)) return;
        roadDist = d;
        int ahead = g.Ahead(pn, guideField, 7);
        Vector3 dir = g.P[ahead] - gm.player.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 4f) { guideDir = dir.normalized; hasGuideDir = true; }
    }

    void UpdateObjective()
    {
        string o = customObjective;
        ServiceStop s = gm.NearestStop();
        float dist = -1f;
        string stopName = externalName;
        Vector3 targetPos = Vector3.zero;
        bool hasTarget = false;
        guideTimer -= Time.unscaledDeltaTime;
        if (s != null && gm.player != null)
        {
            targetPos = s.transform.position;
            Vector3 dv = targetPos - gm.player.position;
            dv.y = 0f;
            dist = dv.magnitude;
            stopName = s.stopName;
            hasTarget = true;
            if (string.IsNullOrEmpty(o))
                o = s.kind == ServiceStop.Kind.Pickup ? "Yolcu al: " + s.stopName : (s.kind == ServiceStop.Kind.Arrive ? "Varış noktasına git: " + s.stopName : "Yolcuları bırak: " + s.stopName);
            if (guideTimer <= 0f || s != guideStop)
            {
                guideTimer = 0.3f;
                UpdateGuide(s);
            }
            if (roadDist >= 0f) dist = roadDist;
        }
        else
        {
            guideStop = null;
            hasGuideDir = false;
            if (externalDist >= 0f) dist = externalDist;
        }
        if (string.IsNullOrEmpty(o))
        {
            if (gm.IsFree) o = GameData.D.freeStops ? "Yeni yolcu görevi geliyor..." : "Serbest sürüş: şehri keşfet";
            else o = gm.onboard > 0 ? "Yolcuları hedefe ulaştır" : "Yolcu almak için durağa git";
        }
        SetText(objTxt, o);

        int distInt = dist >= 0f ? Mathf.RoundToInt(dist) : -1;
        if (distInt != shownDist || stopName != shownDistName)
        {
            shownDist = distInt; shownDistName = stopName;
            if (distInt >= 0) distTxt.text = (string.IsNullOrEmpty(stopName) ? "" : stopName + "  •  ") + distInt + " m";
            else distTxt.text = "";
        }

        arrowCg.alpha = Mathf.MoveTowards(arrowCg.alpha, hasTarget ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        if (hasTarget)
        {
            Camera cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : gm.player.forward;
            fwd.y = 0f;
            Vector3 to = hasGuideDir ? guideDir : (targetPos - gm.player.position);
            to.y = 0f;
            if (fwd.sqrMagnitude > 0.001f && to.sqrMagnitude > 0.001f)
            {
                float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
                arrowImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -ang);
            }
        }
    }

    // ------------------------------------------------------------------ duraklatma
    void PauseSlider(RectTransform card, int i, string label, float value01, Action<float> changed, Func<float, string> fmt)
    {
        float y = -76f - i * 84f;
        var l = Ui.Txt(card, label, 30, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 34f, y, 250f, 56f);
        var pct = Ui.Txt(card, fmt(value01), 28, Theme.Yellow, TextAlignmentOptions.MidlineRight, true);
        pct.rectTransform.At(1f, 1f, -28f, y, 90f, 56f);
        var sl = Ui.SliderBar(card, 400f, value01, v => { pct.text = fmt(v); changed(v); });
        sl.GetComponent<RectTransform>().At(1f, 1f, -126f, y - 4f, 400f, 48f);
    }

    UIButton[] PauseSegment(RectTransform card, int i, string label, string[] names, int sel, Action<int> changed)
    {
        float y = -76f - i * 84f;
        var l = Ui.Txt(card, label, 30, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 34f, y, 250f, 56f);
        int n = names.Length;
        float w = (520f - (n - 1) * 8f) / n;
        var btns = new UIButton[n];
        for (int k = 0; k < n; k++)
        {
            int idx = k;
            btns[k] = Ui.Button(card, names[k], k == sel ? BtnStyle.Yellow : BtnStyle.Dark, w, 64f, () =>
            {
                for (int j = 0; j < btns.Length; j++) if (btns[j] != null) btns[j].SetStyle(j == idx ? BtnStyle.Yellow : BtnStyle.Dark);
                changed(idx);
            }, null, 24);
            btns[k].GetComponent<RectTransform>().At(1f, 1f, -28f - (n - 1 - k) * (w + 8f), y - 4f, w, 64f);
        }
        return btns;
    }

    void TogglePause()
    {
        if (gm == null || endShown) return;
        if (mapModal != null && mapModal.IsOpen) { mapModal.Close(); return; }
        if (gm.state == GameManager.State.Ready) return;
        if (pauseModal != null && pauseModal.IsOpen) { pauseModal.Close(); return; }
        if (gm.state != GameManager.State.Playing) return;
        gm.Pause();
        bool free = gm.IsFree;
        pauseModal = UIModal.Open(root, "DURAKLATILDI", 1500f, 860f, true, () => { GameData.Save(); if (gm != null) gm.Resume(); });
        var mm = pauseModal;
        var c = mm.content;

        // sol: eylemler
        var box = Ui.VBox(c, "Buttons", 18f);
        box.At(0f, 1f, 0f, 0f, 560f, 700f);
        Ui.Button(box, "DEVAM ET", BtnStyle.Green, 540f, 100f, () => mm.Close(), "play", 42);
        Ui.Button(box, "HARİTA", BtnStyle.Teal, 540f, 88f, () => OpenMap(false), "pin", 36);
        if (free) Ui.Button(box, "SÜRÜŞÜ BİTİR", BtnStyle.Orange, 540f, 88f, () => { mm.root.gameObject.SetActive(false); gm.Resume(); gm.FinishFree(); }, "flag", 34);
        else Ui.Button(box, "YENİDEN BAŞLA", BtnStyle.Blue, 540f, 88f, () => { mm.root.gameObject.SetActive(false); SceneLoader.Restart(); }, "restart", 34);
        Ui.Button(box, "ANA MENÜ", BtnStyle.Red, 540f, 88f, () => { GameData.Save(); mm.root.gameObject.SetActive(false); SceneLoader.ToMenu(); }, "home", 34);
        var tip = Ui.Txt(box, touch ? "Kontrol türü: Ana menü > Ayarlar > Kontroller" : "Esc: devam   •   R: yola koy   •   M: harita", 24, Theme.Dim, TextAlignmentOptions.Center, false, true);
        tip.rectTransform.sizeDelta = new Vector2(520f, 70f);

        // sağ: ayarlar
        var card = Ui.Card(c, "Settings", Theme.Card, 30);
        card.At(1f, 1f, 0f, 0f, 840f, 700f);
        var st = Ui.Txt(card, "AYARLAR", 34, Theme.Yellow, TextAlignmentOptions.MidlineLeft, true);
        st.rectTransform.At(0f, 1f, 34f, -14f, 400f, 50f);

        var d = GameData.D;
        PauseSlider(card, 0, "Genel ses", d.master, v => { GameData.D.master = v; GameData.ApplySettings(); }, v => Mathf.RoundToInt(v * 100f) + "%");
        PauseSlider(card, 1, "Müzik", d.music, v => { GameData.D.music = v; UIAudio.Refresh(); }, v => Mathf.RoundToInt(v * 100f) + "%");
        PauseSlider(card, 2, "Efektler", d.sfx, v => { GameData.D.sfx = v; }, v => Mathf.RoundToInt(v * 100f) + "%");
        PauseSlider(card, 3, "Hassasiyet", Mathf.InverseLerp(0.5f, 1.6f, d.steerSens), v =>
        {
            GameData.D.steerSens = Mathf.Lerp(0.5f, 1.6f, v);
            UIDrive.SteerScale = GameData.D.steerSens;
        }, v => "x" + Mathf.Lerp(0.5f, 1.6f, v).ToString("0.0"));
        PauseSegment(card, 4, "Kamera", new[] { "1", "2", "3", "4", "5", "6" }, d.camMode, i =>
        {
            GameData.D.camMode = i;
            GameData.Save();
            if (MapRuntime.I != null) MapRuntime.I.ApplyCamPreset(i);
        });
        PauseSegment(card, 5, "Grafik", new[] { "DÜŞÜK", "ORTA", "YÜKSEK" }, GameData.GfxLevel, i =>
        {
            GameData.D.quality = i;
            GameData.ApplyQuality();
            GameData.Save();
        });
        if (free)
        {
            PauseSegment(card, 6, "Gün saati", new[] { "GÜNDÜZ", "AKŞAM", "GECE" }, MapRuntime.I != null ? MapRuntime.I.TimeOfDay : 0, i =>
            {
                GameData.D.freeTime = i;
                if (MapRuntime.I != null) MapRuntime.I.SetTimeOfDay(i);
            });
        }
    }

    /// <summary>Tüm haritayı gösterir. fromGame: oyundan (M tuşu) açıldıysa oyun durdurulur, kapanınca devam eder.</summary>
    void OpenMap(bool fromGame)
    {
        if (gm == null || endShown) return;
        if (mapModal != null && mapModal.IsOpen) return;
        var map = MapRuntime.I;
        if (map == null || map.Graph == null || map.MinimapTex == null)
        {
            UIToast.Show("Bu haritada yol ağı okunamadı", "warning", Theme.Red);
            return;
        }
        bool wasPlaying = gm.state == GameManager.State.Playing;
        if (wasPlaying) gm.Pause();
        System.Action closed = null;
        if (fromGame && wasPlaying) closed = () => { if (gm != null) gm.Resume(); };
        mapModal = UIModal.Open(root, "ŞEHİR HARİTASI", 1000f, 980f, true, closed);
        var big = MinimapView.Create(mapModal.content, 760f, false);
        big.GetComponent<RectTransform>().At(0.5f, 1f, 0f, 0f, 760f, 760f);
        mapBig = big;
        var legend = Ui.Txt(mapModal.content, "<color=#FFC61A>●</color> Yolcu alma    <color=#3DDC84>●</color> Bırakma    <color=#FF7A1A>■</color> Yakıt    <color=#FFC61A>▲</color> Sen", 30, Color.white, TextAlignmentOptions.Center, true);
        legend.rectTransform.At(0.5f, 0f, 0f, 10f, 900f, 44f);
    }

    MinimapView mapBig;

    void LateUpdate()
    {
        if (mapBig != null && mapModal != null && mapModal.IsOpen && gm != null) mapBig.Refresh(gm);
    }

    // ------------------------------------------------------------------ bölüm sonu
    public void ShowEnd(RunResult r, string reason)
    {
        if (endShown || root == null) return;
        endShown = true;
        if (pauseModal != null && pauseModal.IsOpen) pauseModal.root.gameObject.SetActive(false);
        if (mapModal != null && mapModal.IsOpen) mapModal.root.gameObject.SetActive(false);
        StartCoroutine(EndRoutine(r, reason));
    }

    IEnumerator EndRoutine(RunResult r, string reason)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        bool free = gm.IsFree;
        string title = free ? "SÜRÜŞ ÖZETİ" : (r.won ? "BÖLÜM TAMAMLANDI!" : "BÖLÜM BAŞARISIZ");
        var m = UIModal.Open(root, title, 1320f, 900f, false);
        endModal = m;
        var c = m.content;

        if (r.won) UIConfetti.Burst(root, free ? 50 : 110);

        // yıldızlar
        var stars = new Image[3];
        if (!free)
        {
            var starRow = Ui.HBox(c, "Stars", 24f);
            starRow.At(0.5f, 1f, 0f, 0f, 520f, 130f);
            for (int i = 0; i < 3; i++)
            {
                var bg = Ui.Icon(starRow, "star_off", 120f, Color.white);
                var fg = Ui.Icon(bg.rectTransform, "star", 120f, Color.white);
                fg.rectTransform.At(0.5f, 0.5f, 0f, 0f, 120f, 120f);
                fg.rectTransform.localScale = Vector3.zero;
                stars[i] = fg;
            }
        }
        var reasonTxt = Ui.Txt(c, reason, 34, r.won ? Theme.Green : Theme.Red, TextAlignmentOptions.Center, true);
        reasonTxt.rectTransform.At(0.5f, 1f, 0f, free ? -10f : -140f, 1100f, 48f);

        // istatistik kartı
        var left = Ui.Card(c, "Stats", Theme.Card, 26);
        left.At(0f, 1f, 0f, -205f, 610f, 340f);
        var scoreV = Row(left, 0, "Puan", "0");
        Row(left, 1, free ? "Teslim edilen" : "Yolcu", free ? r.passengers.ToString() : r.passengers + " / " + gm.def.passengers);
        Row(left, 2, "En yüksek kombo", "x" + r.maxCombo);
        Row(left, 3, "Mesafe", Ui.Num(r.meters) + " m");
        Row(left, 4, "Süre", Ui.Duration(r.seconds));

        // grafik kartı
        var right = Ui.Card(c, "History", Theme.Card, 26);
        right.At(1f, 1f, 0f, -205f, 610f, 340f);
        var ct = Ui.Txt(right, "SON OYUNLAR (PUAN)", 24, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        ct.rectTransform.At(0f, 1f, 26f, -14f, 400f, 34f);
        var hist = GameData.D.history;
        int n = hist.Count;
        float[] vals = new float[n];
        string[] labs = new string[n];
        for (int i = 0; i < n; i++) { vals[i] = hist[i]; labs[i] = (i + 1).ToString(); }
        if (n > 0)
        {
            var chart = UICharts.Line(right, "Chart", 560f, 270f, labs, vals, Theme.Teal);
            chart.At(0.5f, 0f, 0f, 10f, 560f, 270f);
        }

        // ödül çipleri
        var chips = Ui.HBox(c, "Chips", 22f);
        chips.At(0.5f, 0f, 0f, 112f, 1200f, 66f);
        TMP_Text coinT, xpT;
        Ui.Pill(chips, "coin", "+" + r.coins, Color.white, out coinT, 230f, 62f);
        Ui.Pill(chips, "bolt", "+" + r.xp + " XP", Theme.Teal, out xpT, 250f, 62f);
        if (r.newRecord) Badge(chips, "YENİ REKOR!", Theme.Orange, "trophy");
        if (r.levelUp) Badge(chips, "SEVİYE ATLADIN!", Theme.Green, "up");
        if (r.newVehicle >= 0) Badge(chips, "YENİ ARAÇ: " + Vehicles.Get(r.newVehicle).short_.ToUpper(new System.Globalization.CultureInfo("tr-TR")), Theme.Blue, "bus");

        // düğmeler
        var row = Ui.HBox(c, "Buttons", 24f);
        row.At(0.5f, 0f, 0f, 0f, 1240f, 100f);
        var mm = m;
        Ui.Button(row, free ? "YENİ SÜRÜŞ" : "TEKRAR", BtnStyle.Yellow, 380f, 96f, () => { mm.root.gameObject.SetActive(false); SceneLoader.Restart(); }, "restart", 36);
        if (!free && r.won && gm.Level < (Missions.Available ? Missions.Count : GameConfig.Levels))
        {
            Ui.Button(row, "SONRAKİ", BtnStyle.Green, 380f, 96f, () =>
            {
                GameData.CurrentLevel = gm.Level + 1;
                GameData.Save();
                mm.root.gameObject.SetActive(false);
                SceneLoader.Restart();
            }, "next", 36);
        }
        Ui.Button(row, "ANA MENÜ", BtnStyle.Dark, 380f, 96f, () => { mm.root.gameObject.SetActive(false); SceneLoader.ToMenu(); }, "home", 34);

        // animasyonlar
        UITween.Count(scoreV, 0, r.score, 1.1f, "", "", 0.3f);
        for (int i = 0; i < r.stars && !free; i++)
        {
            int idx = i;
            UITween.Wait(0.5f + i * 0.45f, () =>
            {
                if (stars[idx] == null) return;
                UIAudio.Star(idx);
                UITween.Pop(stars[idx].transform, 0.45f, 0.1f);
            });
        }
        yield return null;
    }

    TMP_Text Row(RectTransform card, int i, string label, string value)
    {
        float y = -20f - i * 60f;
        var l = Ui.Txt(card, label, 32, Theme.Dim, TextAlignmentOptions.MidlineLeft, true);
        l.rectTransform.At(0f, 1f, 30f, y, 300f, 52f);
        var v = Ui.Txt(card, value, 38, i == 0 ? Theme.Yellow : Color.white, TextAlignmentOptions.MidlineRight, true);
        v.rectTransform.At(1f, 1f, -30f, y, 300f, 52f);
        if (i < 4)
        {
            var d = Ui.Img(card, "Line", Sprites.White(), new Color(1f, 1f, 1f, 0.07f));
            d.rectTransform.StretchX(1f, y - 56f, 2f, 24f, 24f);
        }
        return v;
    }

    void Badge(Transform parent, string text, Color col, string icon)
    {
        var rt = Ui.NewRt("Badge", parent);
        rt.sizeDelta = new Vector2(330f, 62f);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 330f;
        le.preferredHeight = 62f;
        var bg = Ui.Panel(rt, "Bg", 31, col);
        bg.rectTransform.Fill();
        var ic = Ui.Icon(rt, icon, 36f, Theme.Ink);
        ic.rectTransform.At(0f, 0.5f, 22f, 0f, 36f, 36f);
        var t = Ui.Txt(rt, text, 28, Theme.Ink, TextAlignmentOptions.Center, true);
        t.rectTransform.Fill(60f, 14f, 0f, 0f);
        UITween.Pop(rt, 0.5f, 0.3f, 0.9f);
    }
}
