using System;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum BtnStyle { Yellow, Green, Blue, Red, Dark, Teal, Orange, Light }

/// <summary>RectTransform için kısa yerleşim yardımcıları.</summary>
public static class RtX
{
    /// <summary>Üst nesneyi tamamen doldurur (l,r,t,b = iç boşluklar).</summary>
    public static RectTransform Fill(this RectTransform rt, float l = 0f, float r = 0f, float t = 0f, float b = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    /// <summary>Çapa ve pivot (ax,ay) noktasında; konum (x,y), boyut (w,h).</summary>
    public static RectTransform At(this RectTransform rt, float ax, float ay, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(ax, ay);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    /// <summary>Yatay uzar; dikeyde ay noktasında, yükseklik h.</summary>
    public static RectTransform StretchX(this RectTransform rt, float ay, float y, float h, float l = 0f, float r = 0f)
    {
        rt.anchorMin = new Vector2(0f, ay);
        rt.anchorMax = new Vector2(1f, ay);
        rt.pivot = new Vector2(0.5f, ay);
        rt.sizeDelta = new Vector2(-(l + r), h);
        rt.anchoredPosition = new Vector2((l - r) * 0.5f, y);
        return rt;
    }

    /// <summary>Dikey uzar; yatayda ax noktasında, genişlik w.</summary>
    public static RectTransform StretchY(this RectTransform rt, float ax, float x, float w, float t = 0f, float b = 0f)
    {
        rt.anchorMin = new Vector2(ax, 0f);
        rt.anchorMax = new Vector2(ax, 1f);
        rt.pivot = new Vector2(ax, 0.5f);
        rt.sizeDelta = new Vector2(w, -(t + b));
        rt.anchoredPosition = new Vector2(x, (b - t) * 0.5f);
        return rt;
    }

    public static RectTransform Size(this RectTransform rt, float w, float h)
    {
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }
}

/// <summary>Kod ile arayüz üretmek için ortak yardımcılar.</summary>
public static class Ui
{
    static PropertyInfo wrapNew, wrapOld;
    static bool wrapInit;

    // ------------------------------------------------------------------ temel
    public static Canvas MakeCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static RectTransform NewRt(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.localScale = Vector3.one;
        return rt;
    }

    public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced = false, bool raycast = false)
    {
        var rt = NewRt(name, parent);
        var im = rt.gameObject.AddComponent<Image>();
        im.sprite = sprite;
        im.color = color;
        im.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        im.raycastTarget = raycast;
        return im;
    }

    public static Image Panel(Transform parent, string name, int radius, Color color, bool raycast = false)
    {
        return Img(parent, name, Sprites.Round(radius), color, true, raycast);
    }

    public static Image GradPanel(Transform parent, string name, int radius, Color top, Color bottom)
    {
        var im = Panel(parent, name, radius, Color.white);
        im.gameObject.AddComponent<UIGradient>().Set(top, bottom);
        return im;
    }

    public static RawImage Raw(Transform parent, string name, Texture tex)
    {
        var rt = NewRt(name, parent);
        var ri = rt.gameObject.AddComponent<RawImage>();
        ri.texture = tex;
        ri.raycastTarget = false;
        return ri;
    }

    public static Image Icon(Transform parent, string icon, float size, Color color)
    {
        var im = Img(parent, "Icon_" + icon, Sprites.Icon(icon), color);
        im.preserveAspect = true;
        im.rectTransform.sizeDelta = new Vector2(size, size);
        var le = im.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size;
        le.preferredHeight = size;
        return im;
    }

    public static Image Glow(Transform parent, Color color, float size)
    {
        var im = Img(parent, "Glow", Sprites.Glow(), color);
        im.rectTransform.sizeDelta = new Vector2(size, size);
        return im;
    }

    // ------------------------------------------------------------------ yazı
    public static void Wrap(TMP_Text t, bool on)
    {
        if (!wrapInit)
        {
            wrapInit = true;
            wrapNew = typeof(TMP_Text).GetProperty("textWrappingMode");
            wrapOld = typeof(TMP_Text).GetProperty("enableWordWrapping");
        }
        try
        {
            if (wrapNew != null) wrapNew.SetValue(t, Enum.ToObject(wrapNew.PropertyType, on ? 1 : 0), null);
            else if (wrapOld != null) wrapOld.SetValue(t, on, null);
        }
        catch (Exception) { }
    }

    public static TextMeshProUGUI Txt(Transform parent, string text, int size, Color color, TextAlignmentOptions al = TextAlignmentOptions.Center, bool heavy = false, bool wrap = false)
    {
        Fonts.Init();
        var rt = NewRt("Txt", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = heavy ? Fonts.Heavy : Fonts.Body;
        if (Fonts.FakeBold) t.fontStyle = FontStyles.Bold;
        t.fontSize = size;
        t.color = color;
        t.alignment = al;
        t.raycastTarget = false;
        t.richText = true;
        t.overflowMode = TextOverflowModes.Overflow;
        Wrap(t, wrap);
        t.text = text;
        rt.sizeDelta = new Vector2(Mathf.Max(100f, size * 0.62f * Mathf.Max(1, text.Length)), size * 1.35f);
        return t;
    }

    // ------------------------------------------------------------------ kartlar
    /// <summary>Gölgeli, çerçeveli kart. İçerik, dönen nesnenin çocuğu olarak eklenir.</summary>
    public static RectTransform Card(Transform parent, string name, Color? fill = null, int radius = 26, bool shadow = true, bool outline = true)
    {
        var root = NewRt(name, parent);
        if (shadow)
        {
            const int blur = 20;
            var sh = Img(root, "Shadow", Sprites.Soft(radius, blur), new Color(0f, 0f, 0f, 0.5f), true);
            sh.rectTransform.Fill(-blur, -blur, -blur + 10f, -blur - 10f);
        }
        var body = Panel(root, "Body", radius, fill ?? Theme.Card, true);
        body.rectTransform.Fill();
        if (outline)
        {
            var o = Img(root, "Outline", Sprites.Outline(radius, 2), new Color(1f, 1f, 1f, 0.09f), true);
            o.rectTransform.Fill();
        }
        return root;
    }

    public static Image Divider(Transform parent, float w, float h = 2f)
    {
        var im = Img(parent, "Divider", Sprites.White(), new Color(1f, 1f, 1f, 0.08f));
        im.rectTransform.sizeDelta = new Vector2(w, h);
        var le = im.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        return im;
    }

    public static RectTransform Spacer(Transform parent, float w, float h)
    {
        var rt = NewRt("Spacer", parent);
        rt.sizeDelta = new Vector2(w, h);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        return rt;
    }

    // ------------------------------------------------------------------ düzen
    public static RectTransform VBox(Transform parent, string name, float spacing, TextAnchor align = TextAnchor.UpperCenter, int pad = 0)
    {
        var rt = NewRt(name, parent);
        var g = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        g.spacing = spacing;
        g.childAlignment = align;
        g.padding = new RectOffset(pad, pad, pad, pad);
        g.childControlWidth = false;
        g.childControlHeight = false;
        g.childForceExpandWidth = false;
        g.childForceExpandHeight = false;
        return rt;
    }

    public static RectTransform HBox(Transform parent, string name, float spacing, TextAnchor align = TextAnchor.MiddleCenter, int pad = 0)
    {
        var rt = NewRt(name, parent);
        var g = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        g.spacing = spacing;
        g.childAlignment = align;
        g.padding = new RectOffset(pad, pad, pad, pad);
        g.childControlWidth = false;
        g.childControlHeight = false;
        g.childForceExpandWidth = false;
        g.childForceExpandHeight = false;
        return rt;
    }

    public static RectTransform Grid(Transform parent, string name, float cw, float ch, float sx, float sy, int cols, TextAnchor align = TextAnchor.UpperCenter)
    {
        var rt = NewRt(name, parent);
        var g = rt.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(cw, ch);
        g.spacing = new Vector2(sx, sy);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = cols;
        g.childAlignment = align;
        var f = rt.gameObject.AddComponent<ContentSizeFitter>();
        f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        f.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        return rt;
    }

    public static void Rebuild(RectTransform rt)
    {
        if (rt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
    }

    /// <summary>Kaydırılabilir alan. sr.content içine çocuk ekleyin.</summary>
    public static ScrollRect Scroll(Transform parent, string name, bool vertical, float spacing = 20f, int pad = 0, TextAnchor align = TextAnchor.UpperCenter)
    {
        var root = NewRt(name, parent);
        root.Fill();
        var sr = root.gameObject.AddComponent<ScrollRect>();
        var vp = NewRt("Viewport", root);
        vp.Fill();
        vp.gameObject.AddComponent<RectMask2D>();
        var hit = vp.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        var content = NewRt("Content", vp);
        if (vertical)
        {
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var g = content.gameObject.AddComponent<VerticalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = false;
            g.childControlHeight = false;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            var f = content.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        else
        {
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.sizeDelta = Vector2.zero;
            var g = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childAlignment = align;
            g.childControlWidth = false;
            g.childControlHeight = false;
            g.childForceExpandWidth = false;
            g.childForceExpandHeight = false;
            var f = content.gameObject.AddComponent<ContentSizeFitter>();
            f.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
        sr.viewport = vp;
        sr.content = content;
        sr.horizontal = !vertical;
        sr.vertical = vertical;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.scrollSensitivity = 45f;
        sr.inertia = true;
        sr.decelerationRate = 0.12f;
        return sr;
    }

    // ------------------------------------------------------------------ butonlar
    public static void StyleColors(BtnStyle st, out Color top, out Color bottom, out Color lip, out Color text)
    {
        switch (st)
        {
            case BtnStyle.Green:
                top = Theme.Hex("#5BEA9B"); bottom = Theme.Hex("#25B866"); lip = Theme.Hex("#167A43"); text = Color.white; break;
            case BtnStyle.Blue:
                top = Theme.Hex("#6FA6FF"); bottom = Theme.Hex("#3A6FE0"); lip = Theme.Hex("#2347A0"); text = Color.white; break;
            case BtnStyle.Red:
                top = Theme.Hex("#FF7A7A"); bottom = Theme.Hex("#E03A3A"); lip = Theme.Hex("#962222"); text = Color.white; break;
            case BtnStyle.Dark:
                top = Theme.Hex("#3A4888"); bottom = Theme.Hex("#2A346A"); lip = Theme.Hex("#161D44"); text = Color.white; break;
            case BtnStyle.Teal:
                top = Theme.Hex("#4FE8DB"); bottom = Theme.Hex("#12B3A6"); lip = Theme.Hex("#0B7A72"); text = Theme.Ink; break;
            case BtnStyle.Orange:
                top = Theme.Hex("#FFA24F"); bottom = Theme.Hex("#F0600F"); lip = Theme.Hex("#A33C05"); text = Color.white; break;
            case BtnStyle.Light:
                top = Color.white; bottom = Theme.Hex("#D5DBEE"); lip = Theme.Hex("#8C95B8"); text = Theme.Ink; break;
            default:
                top = Theme.Hex("#FFD84A"); bottom = Theme.Hex("#FFB300"); lip = Theme.Hex("#C77700"); text = Theme.Ink; break;
        }
    }

    public static UIButton Button(Transform parent, string label, BtnStyle st, float w, float h, Action click, string icon = null, int fontSize = 34)
    {
        var root = NewRt("Btn_" + label, parent);
        root.sizeDelta = new Vector2(w, h);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        int r = Mathf.RoundToInt(h * 0.3f);
        float lip = Mathf.Clamp(Mathf.Round(h * 0.09f), 4f, 9f);

        var lipImg = root.gameObject.AddComponent<Image>();
        lipImg.sprite = Sprites.Round(r);
        lipImg.type = Image.Type.Sliced;
        lipImg.raycastTarget = true;

        var face = NewRt("Face", root);
        face.Fill();
        face.offsetMin = new Vector2(0f, lip);
        var fimg = face.gameObject.AddComponent<Image>();
        fimg.sprite = Sprites.Round(r);
        fimg.type = Image.Type.Sliced;
        fimg.raycastTarget = false;
        var grad = face.gameObject.AddComponent<UIGradient>();

        var shine = Img(face, "Shine", Sprites.Outline(r, 2), new Color(1f, 1f, 1f, 0.28f), true);
        shine.rectTransform.Fill();

        var content = HBox(face, "Content", 10f);
        content.Fill(12f, 12f, 0f, 0f);
        var hg = content.GetComponent<HorizontalLayoutGroup>();
        hg.childControlWidth = true;
        hg.childControlHeight = true;

        var b = root.gameObject.AddComponent<UIButton>();
        b.onClick = click;
        b.face = face;
        b.grad = grad;
        b.lipImg = lipImg;
        b.lip = lip;

        if (!string.IsNullOrEmpty(icon))
        {
            b.icon = Icon(content, icon, h * 0.46f, Color.white);
        }
        if (!string.IsNullOrEmpty(label))
        {
            var t = Txt(content, label, fontSize, Color.white, TextAlignmentOptions.Center, true);
            b.label = t;
        }
        b.SetStyle(st);
        return b;
    }

    /// <summary>Yuvarlak ikon butonu.</summary>
    public static UIButton IconButton(Transform parent, string icon, float size, BtnStyle st, Action click)
    {
        var root = NewRt("IconBtn_" + icon, parent);
        root.sizeDelta = new Vector2(size, size);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size;
        le.preferredHeight = size;
        float lip = Mathf.Clamp(Mathf.Round(size * 0.09f), 4f, 8f);

        var lipImg = root.gameObject.AddComponent<Image>();
        lipImg.sprite = Sprites.Circle();
        lipImg.raycastTarget = true;

        var face = NewRt("Face", root);
        face.Fill();
        face.offsetMin = new Vector2(0f, lip);
        var fimg = face.gameObject.AddComponent<Image>();
        fimg.sprite = Sprites.Circle();
        fimg.raycastTarget = false;
        var grad = face.gameObject.AddComponent<UIGradient>();

        var ic = Icon(face, icon, size * 0.52f, Color.white);
        ic.rectTransform.At(0.5f, 0.5f, 0f, 0f, size * 0.52f, size * 0.52f);

        var b = root.gameObject.AddComponent<UIButton>();
        b.onClick = click;
        b.face = face;
        b.grad = grad;
        b.lipImg = lipImg;
        b.lip = lip;
        b.icon = ic;
        b.SetStyle(st);
        return b;
    }

    // ------------------------------------------------------------------ giriş öğeleri
    public static UISwitch Switch(Transform parent, bool value, Action<bool> changed)
    {
        var rt = NewRt("Switch", parent);
        rt.sizeDelta = new Vector2(100f, 52f);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 100f;
        le.preferredHeight = 52f;
        var track = rt.gameObject.AddComponent<Image>();
        track.sprite = Sprites.Round(26);
        track.type = Image.Type.Sliced;
        var knobRt = NewRt("Knob", rt);
        knobRt.At(0.5f, 0.5f, 0f, 0f, 42f, 42f);
        var kimg = knobRt.gameObject.AddComponent<Image>();
        kimg.sprite = Sprites.Circle();
        kimg.raycastTarget = false;
        var sw = rt.gameObject.AddComponent<UISwitch>();
        sw.track = track;
        sw.knob = knobRt;
        sw.onChanged = changed;
        sw.SetInstant(value);
        return sw;
    }

    public static UIBar Bar(Transform parent, float w, float h, Color fillColor, Color? trackColor = null)
    {
        var rt = NewRt("Bar", parent);
        rt.sizeDelta = new Vector2(w, h);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        int r = Mathf.Max(2, Mathf.RoundToInt(h * 0.5f));
        var track = rt.gameObject.AddComponent<Image>();
        track.sprite = Sprites.Round(r);
        track.type = Image.Type.Sliced;
        track.color = trackColor ?? new Color(0f, 0f, 0f, 0.38f);
        track.raycastTarget = false;
        var fillRt = NewRt("Fill", rt);
        fillRt.anchorMin = new Vector2(0f, 0f);
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 0.5f);
        fillRt.anchoredPosition = Vector2.zero;
        fillRt.sizeDelta = Vector2.zero;
        var fill = fillRt.gameObject.AddComponent<Image>();
        fill.sprite = Sprites.Round(r);
        fill.type = Image.Type.Sliced;
        fill.color = fillColor;
        fill.raycastTarget = false;
        var bar = rt.gameObject.AddComponent<UIBar>();
        bar.track = track;
        bar.fill = fill;
        bar.fillRt = fillRt;
        return bar;
    }

    public static Slider SliderBar(Transform parent, float w, float value, Action<float> changed)
    {
        var rt = NewRt("Slider", parent);
        rt.sizeDelta = new Vector2(w, 48f);
        var le = rt.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = 48f;

        var bg = Panel(rt, "Track", 9, new Color(0f, 0f, 0f, 0.4f), true);
        bg.rectTransform.StretchX(0.5f, 0f, 18f);

        var fillArea = NewRt("FillArea", rt);
        fillArea.StretchX(0.5f, 0f, 18f, 0f, 0f);
        var fill = Panel(fillArea, "Fill", 9, Theme.Yellow);
        fill.rectTransform.anchorMin = new Vector2(0f, 0f);
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        var slide = NewRt("HandleArea", rt);
        slide.Fill(22f, 22f, 0f, 0f);
        var hshadow = Img(slide, "HandleShadow", Sprites.Soft(20, 8), new Color(0f, 0f, 0f, 0.45f), true);
        hshadow.rectTransform.sizeDelta = new Vector2(60f, 60f);
        var handle = Img(slide, "Handle", Sprites.Circle(), Color.white, false, true);
        handle.rectTransform.sizeDelta = new Vector2(44f, 44f);
        hshadow.rectTransform.SetParent(handle.rectTransform, false);
        hshadow.rectTransform.SetAsFirstSibling();
        hshadow.rectTransform.anchoredPosition = new Vector2(0f, -4f);
        hshadow.rectTransform.anchorMin = hshadow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        var core = Img(handle.rectTransform, "Core", Sprites.Circle(), Theme.Yellow);
        core.rectTransform.At(0.5f, 0.5f, 0f, 0f, 20f, 20f);

        var s = rt.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        var nav = new Navigation();
        nav.mode = Navigation.Mode.None;
        s.navigation = nav;
        s.SetValueWithoutNotify(value);
        if (changed != null) s.onValueChanged.AddListener(v => changed(v));
        return s;
    }

    /// <summary>Üstte ikon + sayı gösteren hap şeklinde sayaç (altın, XP, yıldız...).</summary>
    public static RectTransform Pill(Transform parent, string icon, string text, Color iconColor, out TMP_Text label, float w = 210f, float h = 60f)
    {
        var root = NewRt("Pill", parent);
        root.sizeDelta = new Vector2(w, h);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        var bg = Panel(root, "Bg", Mathf.RoundToInt(h * 0.5f), new Color(0f, 0f, 0f, 0.45f));
        bg.rectTransform.Fill();
        var o = Img(root, "Outline", Sprites.Outline(Mathf.RoundToInt(h * 0.5f), 2), new Color(1f, 1f, 1f, 0.14f), true);
        o.rectTransform.Fill();
        var ic = Icon(root, icon, h * 0.62f, iconColor);
        ic.rectTransform.At(0f, 0.5f, h * 0.22f, 0f, h * 0.62f, h * 0.62f);
        var t = Txt(root, text, Mathf.RoundToInt(h * 0.48f), Color.white, TextAlignmentOptions.MidlineRight, true);
        t.rectTransform.Fill(h * 0.95f, h * 0.35f, 0f, 0f);
        label = t;
        return root;
    }

    /// <summary>Yazı giriş kutusu (isim, plaka...).</summary>
    public static TMP_InputField Input(Transform parent, float w, float h, string placeholder, string text, int maxLen)
    {
        Fonts.Init();
        var root = NewRt("Input", parent);
        root.sizeDelta = new Vector2(w, h);
        root.gameObject.SetActive(false);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        int r = Mathf.RoundToInt(h * 0.3f);
        var bg = root.gameObject.AddComponent<Image>();
        bg.sprite = Sprites.Round(r);
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0f, 0f, 0f, 0.45f);
        var ol = Img(root, "Outline", Sprites.Outline(r, 2), new Color(1f, 1f, 1f, 0.16f), true);
        ol.rectTransform.Fill();

        var vp = NewRt("Viewport", root);
        vp.Fill(24f, 24f, 6f, 6f);
        vp.gameObject.AddComponent<RectMask2D>();
        int fs = Mathf.RoundToInt(h * 0.46f);
        var txt = Txt(vp, "", fs, Color.white, TextAlignmentOptions.MidlineLeft, true);
        txt.rectTransform.Fill();
        var ph = Txt(vp, placeholder, fs, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.MidlineLeft, false);
        ph.rectTransform.Fill();

        var inp = root.gameObject.AddComponent<TMP_InputField>();
        inp.textViewport = vp;
        inp.textComponent = txt;
        inp.placeholder = ph;
        inp.targetGraphic = bg;
        inp.characterLimit = maxLen;
        inp.customCaretColor = true;
        inp.caretColor = Theme.Yellow;
        inp.caretWidth = 3;
        inp.selectionColor = new Color(1f, 0.78f, 0.1f, 0.35f);
        inp.text = text ?? "";
        root.gameObject.SetActive(true);
        return inp;
    }

    // ------------------------------------------------------------------ biçim
    public static string Num(int v)
    {
        string s = Mathf.Abs(v).ToString();
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0 && (s.Length - i) % 3 == 0) sb.Append('.');
            sb.Append(s[i]);
        }
        return (v < 0 ? "-" : "") + sb;
    }

    public static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    public static string Duration(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        int h = s / 3600, m = (s % 3600) / 60;
        if (h > 0) return h + " sa " + m + " dk";
        if (m > 0) return m + " dk " + (s % 60) + " sn";
        return s + " sn";
    }
}
