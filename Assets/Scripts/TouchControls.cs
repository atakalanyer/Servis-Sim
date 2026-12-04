using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Basılı tutulan düğme (gaz, fren, ok, korna...). Çoklu dokunmayı destekler.</summary>
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public Action<bool> onHold;
    public RectTransform visual;
    public bool Held { get; private set; }
    float k;

    public void OnPointerDown(PointerEventData e) { Set(true); }
    public void OnPointerUp(PointerEventData e) { Set(false); }
    void OnDisable() { if (Held) Set(false); }
    void OnApplicationFocus(bool focus) { if (!focus && Held) Set(false); }

    void Set(bool v)
    {
        if (Held == v) return;
        Held = v;
        if (v) UIAudio.Hover();
        if (onHold != null) onHold(v);
    }

    void Update()
    {
        k = Mathf.MoveTowards(k, Held ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        if (visual != null) visual.localScale = Vector3.one * (1f - 0.07f * k);
    }
}

/// <summary>Sürüklenerek çevrilen direksiyon simidi. value: -1 (sol) .. +1 (sağ)</summary>
public class SteeringWheel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public RectTransform area;      // dönmeyen dokunma alanı
    public RectTransform wheel;     // dönen görsel
    public float maxAngle = 150f;
    public float sensitivity = 1f;
    public float value;
    float angle, lastPointer;
    bool held;

    float PointerAngle(PointerEventData e)
    {
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out local);
        local -= area.rect.center;
        return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
    }

    public void OnPointerDown(PointerEventData e)
    {
        held = true;
        lastPointer = PointerAngle(e);
    }

    public void OnDrag(PointerEventData e)
    {
        float a = PointerAngle(e);
        float delta = Mathf.DeltaAngle(lastPointer, a);
        lastPointer = a;
        angle = Mathf.Clamp(angle + delta, -maxAngle, maxAngle);
    }

    public void OnPointerUp(PointerEventData e) { held = false; }
    void OnDisable() { held = false; angle = 0f; value = 0f; }

    void Update()
    {
        if (!held) angle = Mathf.MoveTowards(angle, 0f, (260f + Mathf.Abs(angle) * 2.2f) * Time.unscaledDeltaTime);
        if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, angle);
        value = Mathf.Clamp(-angle / maxAngle * sensitivity, -1f, 1f);
    }
}

/// <summary>
/// Ekrandaki sürüş kontrolleri: direksiyon simidi / ok tuşları / eğim + gaz, fren, el freni, korna, sinyaller.
/// Değerleri UIDrive'a yazar; CarController okur. Boyut, saydamlık, sol elli yerleşim ayarlardan gelir.
/// </summary>
public class TouchControls : MonoBehaviour
{
    public Action<bool> onSignal;
    public Action onHazard;                 // dörtlü flaşör düğmesi (UIManager.ToggleHazard'a bağlanır)
    public Image sigLIcon, sigRIcon, hazIcon;

    RectTransform root;
    CanvasGroup cg;
    bool preview;
    int scheme;
    float S;
    bool leftHand;
    SteeringWheel wheel;
    HoldButton leftBtn, rightBtn, gasBtn, brakeBtn, handBtn, hornBtn;
    RectTransform tiltPhone;
    TMP_Text tiltTxt;
    float steerSm;

    public static TouchControls Create(RectTransform parent, bool previewOnly)
    {
        var rt = Ui.NewRt("TouchControls", parent);
        rt.Fill();
        var tc = rt.gameObject.AddComponent<TouchControls>();
        tc.root = rt;
        tc.preview = previewOnly;
        tc.Build();
        return tc;
    }

    // ------------------------------------------------------------------ kurulum
    void Place(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
    {
        if (leftHand) { ax = 1f - ax; x = -x; }
        rt.At(ax, ay, x * S, y * S, w * S, h * S);
    }

    void Build()
    {
        var d = GameData.D;
        scheme = GameData.Ctrl;
        S = d.ctrlScale;
        leftHand = d.leftHanded;
        cg = root.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = d.ctrlOpacity;

        // --- sol taraf: direksiyon
        if (scheme == 1) BuildArrows();
        else if (scheme == 2) BuildWheel();
        else if (scheme == 3) BuildTilt();

        // --- sağ taraf: pedallar
        gasBtn = MakePedal("GAZ", "up", 190f, 320f, -40f, 40f, Theme.Hex("#5BEA9B"), Theme.Hex("#1FA85B"));
        brakeBtn = MakePedal("FREN", "down", 190f, 240f, -250f, 40f, Theme.Hex("#FF7A7A"), Theme.Hex("#D63030"));
        handBtn = MakeRound("EL FRENİ", null, 190f, 84f, -250f, 300f, Theme.Hex("#FFA24F"), Theme.Hex("#E0600F"), 26, 28);
        hornBtn = MakeRound(null, "sound", 112f, 112f, -40f, 380f, Theme.Hex("#FFD84A"), Theme.Hex("#FFB300"), 26, 56);

        // --- sinyaller
        var sl = MakeSignal("sig_l", 50f, 470f, true);
        var sr = MakeSignal("sig_r", 160f, 470f, false);
        sigLIcon = sl;
        sigRIcon = sr;

        // dörtlü flaşör: sinyallerin yanında (PC'deki "warning" düğmesiyle aynı simge ve aynı UIManager.ToggleHazard işlevi)
        var hz = Ui.IconButton(root, "warning", 86f * S, BtnStyle.Dark, () => { if (onHazard != null) onHazard(); });
        Place(hz.GetComponent<RectTransform>(), 0f, 0f, 270f, 470f, 86f, 86f);
        hazIcon = hz.icon;
    }

    RectTransform NewZone(string name, float ax, float ay, float x, float y, float w, float h)
    {
        var rt = Ui.NewRt(name, root);
        Place(rt, ax, ay, x, y, w, h);
        return rt;
    }

    void Face(RectTransform parent, int radius, Color top, Color bottom, bool shadow = true)
    {
        if (shadow)
        {
            var sh = Ui.Img(parent, "Shadow", Sprites.Soft(radius, 16), new Color(0f, 0f, 0f, 0.45f), true);
            sh.rectTransform.Fill(-16f, -16f, -6f, -22f);
        }
        var f = Ui.GradPanel(parent, "Face", radius, top, bottom);
        f.rectTransform.Fill();
        f.raycastTarget = true;
        var ol = Ui.Img(parent, "Outline", Sprites.Outline(radius, 3), new Color(1f, 1f, 1f, 0.32f), true);
        ol.rectTransform.Fill();
    }

    HoldButton MakePedal(string label, string icon, float w, float h, float x, float y, Color top, Color bottom)
    {
        var zone = NewZone("Pedal_" + label, 1f, 0f, x, y, w, h);
        var vis = Ui.NewRt("Visual", zone);
        vis.Fill();
        Face(vis, 40, top, bottom);
        var ic = Ui.Icon(vis, icon, 72f * S, new Color(1f, 1f, 1f, 0.95f));
        ic.rectTransform.At(0.5f, 0.62f, 0f, 0f, 72f * S, 72f * S);
        var t = Ui.Txt(vis, label, Mathf.RoundToInt(36 * S), Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.At(0.5f, 0.22f, 0f, 0f, w * S, 50f * S);
        return Hold(zone, vis, null);
    }

    HoldButton MakeRound(string label, string icon, float w, float h, float x, float y, Color top, Color bottom, int radius, int fontOrIcon)
    {
        var zone = NewZone("Btn_" + (label ?? icon), 1f, 0f, x, y, w, h);
        var vis = Ui.NewRt("Visual", zone);
        vis.Fill();
        Face(vis, radius, top, bottom);
        if (icon != null)
        {
            var ic = Ui.Icon(vis, icon, fontOrIcon * S, Color.white);
            ic.rectTransform.At(0.5f, 0.5f, 0f, 0f, fontOrIcon * S, fontOrIcon * S);
        }
        if (label != null)
        {
            var t = Ui.Txt(vis, label, Mathf.RoundToInt(fontOrIcon * S), Color.white, TextAlignmentOptions.Center, true);
            t.rectTransform.Fill();
        }
        return Hold(zone, vis, null);
    }

    HoldButton Hold(RectTransform zone, RectTransform vis, Action<bool> cb)
    {
        var hit = Ui.Img(zone, "Hit", Sprites.White(), new Color(0f, 0f, 0f, 0f), false, true);
        hit.rectTransform.Fill();
        var hb = hit.gameObject.AddComponent<HoldButton>();
        hb.visual = vis;
        hb.onHold = cb;
        return hb;
    }

    void BuildArrows()
    {
        var zl = NewZone("ArrowL", 0f, 0f, 40f, 40f, 230f, 230f);
        var vl = Ui.NewRt("Visual", zl);
        vl.Fill();
        Face(vl, 52, Theme.Hex("#4A5CB0"), Theme.Hex("#2A346A"));
        var il = Ui.Icon(vl, "sig_l", 110f * S, Color.white);
        il.rectTransform.At(0.5f, 0.5f, 0f, 0f, 110f * S, 110f * S);
        leftBtn = Hold(zl, vl, null);

        var zr = NewZone("ArrowR", 0f, 0f, 290f, 40f, 230f, 230f);
        var vr = Ui.NewRt("Visual", zr);
        vr.Fill();
        Face(vr, 52, Theme.Hex("#4A5CB0"), Theme.Hex("#2A346A"));
        var ir = Ui.Icon(vr, "sig_r", 110f * S, Color.white);
        ir.rectTransform.At(0.5f, 0.5f, 0f, 0f, 110f * S, 110f * S);
        rightBtn = Hold(zr, vr, null);
    }

    void BuildWheel()
    {
        var zone = NewZone("Wheel", 0f, 0f, 40f, 30f, 400f, 400f);
        var disc = Ui.Img(zone, "Disc", Sprites.Circle(), new Color(0f, 0f, 0f, 0.28f), false, true);
        disc.rectTransform.Fill(10f, 10f, 10f, 10f);
        var wr = Ui.NewRt("WheelImg", zone);
        wr.Fill(14f, 14f, 14f, 14f);
        var img = Ui.Img(wr, "Img", Sprites.SteeringWheel(), Color.white);
        img.rectTransform.Fill();
        // üst işaret (ortada)
        var mark = Ui.Img(wr, "Mark", Sprites.White(), Theme.Yellow);
        mark.rectTransform.At(0.5f, 1f, 0f, -22f, 14f, 44f);
        var sw = zone.gameObject.AddComponent<SteeringWheel>();
        sw.area = zone;
        sw.wheel = wr;
        sw.sensitivity = GameData.D.steerSens;
        wheel = sw;
    }

    void BuildTilt()
    {
        if (!preview) UIDrive.ResetTiltNeutral();      // oyuna girişte elde tutulan duruş nötr olsun (SIFIRLA ile yeniden ayarlanabilir)
        var zone = NewZone("Tilt", 0f, 0f, 40f, 40f, 420f, 190f);
        var card = Ui.Card(zone, "Card", new Color(0.04f, 0.06f, 0.16f, 0.8f), 34);
        card.Fill();
        var ph = Ui.Icon(card, "phone", 110f * S, Theme.Teal);
        ph.rectTransform.At(0f, 0.5f, 70f * S, 0f, 110f * S, 110f * S);
        tiltPhone = ph.rectTransform;
        tiltTxt = Ui.Txt(card, "EĞİM DİREKSİYONU", Mathf.RoundToInt(26 * S), Color.white, TextAlignmentOptions.Center, true);
        tiltTxt.rectTransform.At(1f, 1f, -20f, -26f, 250f * S, 36f * S);
        var cal = Ui.Button(card, "SIFIRLA", BtnStyle.Teal, 190f * S, 64f * S, () => { UIDrive.CalibrateTilt(); UIAudio.Click(); }, null, Mathf.RoundToInt(26 * S));
        cal.GetComponent<RectTransform>().At(1f, 0f, -30f, 28f, 190f * S, 64f * S);
    }

    Image MakeSignal(string icon, float x, float y, bool leftSide)
    {
        var b = Ui.IconButton(root, icon, 86f * S, BtnStyle.Dark, () => { if (onSignal != null) onSignal(leftSide); });
        Place(b.GetComponent<RectTransform>(), 0f, 0f, x, y, 86f, 86f);
        return b.icon;
    }

    // ------------------------------------------------------------------ her kare
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float steer = 0f;
        if (scheme == 1)
        {
            float t = ((rightBtn != null && rightBtn.Held) ? 1f : 0f) - ((leftBtn != null && leftBtn.Held) ? 1f : 0f);
            float rate = Mathf.Abs(t) < 0.01f ? 7f : 3.2f * GameData.D.steerSens;
            steerSm = Mathf.MoveTowards(steerSm, t, rate * dt);
            steer = steerSm;
        }
        else if (scheme == 2 && wheel != null) { wheel.sensitivity = GameData.D.steerSens; steer = wheel.value; }
        else if (scheme == 3)
        {
            steerSm = Mathf.Lerp(steerSm, UIDrive.Tilt() * GameData.D.steerSens, 1f - Mathf.Exp(-12f * dt));
            steer = steerSm;
            if (tiltPhone != null) tiltPhone.localRotation = Quaternion.Euler(0f, 0f, -steer * 50f);
        }

        if (preview) return;

        float throttle = 0f;
        bool gas = gasBtn != null && gasBtn.Held;
        bool brake = brakeBtn != null && brakeBtn.Held;
        if (gas) throttle = 1f;
        else if (GameData.D.autoGas && !brake) throttle = 1f;
        if (brake) throttle = -1f;

        UIDrive.Steer = steer;
        UIDrive.Throttle = throttle;
        UIDrive.Handbrake = handBtn != null && handBtn.Held;
        UIDrive.Horn = hornBtn != null && hornBtn.Held;
    }

    void OnDisable()
    {
        if (!preview) UIDrive.ClearTouch();
    }

    void OnDestroy()
    {
        if (!preview) UIDrive.ClearTouch();
    }
}
