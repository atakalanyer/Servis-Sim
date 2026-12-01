using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Çubukları büyüten küçük animasyon bileşeni.</summary>
public class UIChartAnim : MonoBehaviour
{
    public List<RectTransform> bars = new List<RectTransform>();
    public List<RectTransform> labels = new List<RectTransform>();
    public List<float> targets = new List<float>();
    float t;

    void OnEnable() { t = 0f; }

    void Update()
    {
        if (t >= 1.2f) return;
        t += Time.unscaledDeltaTime / 0.8f;
        for (int i = 0; i < bars.Count; i++)
        {
            float k = UITween.OutCubic(Mathf.Clamp01(t - i * 0.05f));
            float h = targets[i] * k;
            if (bars[i] != null) bars[i].sizeDelta = new Vector2(bars[i].sizeDelta.x, h);
            if (labels[i] != null) labels[i].anchoredPosition = new Vector2(labels[i].anchoredPosition.x, h + 4f);
        }
    }
}

/// <summary>Hazır grafik kurucuları: çubuk, çizgi, halka.</summary>
public static class UICharts
{
    static float NiceMax(float max)
    {
        if (max <= 0f) return 1f;
        float step = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(max)));
        float h = step * 0.5f;
        return Mathf.Max(1f, Mathf.Ceil(max / h) * h);
    }

    static string AxisLabel(float v)
    {
        if (v >= 10f) return Ui.Num(Mathf.RoundToInt(v));
        return v.ToString("0.#");
    }

    /// <summary>Izgara + eksen etiketleri; çizim alanını (plot) döndürür.</summary>
    static RectTransform Frame(Transform parent, string name, float w, float h, float niceMax, out RectTransform root)
    {
        root = Ui.NewRt(name, parent);
        root.sizeDelta = new Vector2(w, h);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;
        var plot = Ui.NewRt("Plot", root);
        plot.Fill(84f, 12f, 28f, 46f);
        for (int i = 0; i <= 4; i++)
        {
            float f = i / 4f;
            var line = Ui.Img(plot, "Grid", Sprites.White(), new Color(1f, 1f, 1f, i == 0 ? 0.22f : 0.07f));
            line.rectTransform.StretchX(f, 0f, 2f);
            var t = Ui.Txt(root, AxisLabel(niceMax * f), 22, Theme.Dim, TextAlignmentOptions.MidlineRight, false);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 0f);
            t.rectTransform.pivot = new Vector2(1f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(70f, 30f);
            t.rectTransform.anchoredPosition = new Vector2(74f, 46f + f * (h - 28f - 46f));
        }
        return plot;
    }

    public static RectTransform Bars(Transform parent, string name, float w, float h, string[] labels, float[] values, Color color, Color[] perBar = null)
    {
        float max = 0f;
        for (int i = 0; i < values.Length; i++) max = Mathf.Max(max, values[i]);
        float nice = NiceMax(max);
        RectTransform root;
        var plot = Frame(parent, name, w, h, nice, out root);
        float pw = w - 84f - 12f, ph = h - 28f - 46f;
        int n = Mathf.Max(1, values.Length);
        float slot = pw / n, bw = Mathf.Min(70f, slot * 0.56f);
        var anim = root.gameObject.AddComponent<UIChartAnim>();
        for (int i = 0; i < values.Length; i++)
        {
            float cx = slot * (i + 0.5f);
            Color c = perBar != null && i < perBar.Length ? perBar[i] : color;
            var bar = Ui.Panel(plot, "Bar" + i, 10, c);
            bar.gameObject.AddComponent<UIGradient>().Set(Color.Lerp(c, Color.white, 0.28f), c);
            var rt = bar.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(cx, 0f);
            rt.sizeDelta = new Vector2(bw, 0f);
            var vt = Ui.Txt(plot, Ui.Num(Mathf.RoundToInt(values[i])), 24, Color.white, TextAlignmentOptions.Bottom, true);
            vt.rectTransform.anchorMin = vt.rectTransform.anchorMax = new Vector2(0f, 0f);
            vt.rectTransform.pivot = new Vector2(0.5f, 0f);
            vt.rectTransform.sizeDelta = new Vector2(slot, 30f);
            vt.rectTransform.anchoredPosition = new Vector2(cx, 4f);
            anim.bars.Add(rt);
            anim.labels.Add(vt.rectTransform);
            anim.targets.Add(ph * (nice <= 0f ? 0f : values[i] / nice));
            if (labels != null && i < labels.Length)
            {
                var lt = Ui.Txt(root, labels[i], 24, Theme.Dim, TextAlignmentOptions.Top, false);
                lt.rectTransform.anchorMin = lt.rectTransform.anchorMax = new Vector2(0f, 0f);
                lt.rectTransform.pivot = new Vector2(0.5f, 0f);
                lt.rectTransform.sizeDelta = new Vector2(slot, 34f);
                lt.rectTransform.anchoredPosition = new Vector2(84f + cx, 4f);
            }
        }
        return root;
    }

    public static RectTransform Line(Transform parent, string name, float w, float h, string[] labels, float[] values, Color color)
    {
        float max = 0f;
        for (int i = 0; i < values.Length; i++) max = Mathf.Max(max, values[i]);
        float nice = NiceMax(max);
        RectTransform root;
        var plot = Frame(parent, name, w, h, nice, out root);
        float pw = w - 84f - 12f, ph = h - 28f - 46f;
        int n = values.Length;

        // çizgi: dönmüş ince dikdörtgenler (özel Graphic yok -> ekran boş kalma hatası olmaz)
        for (int i = 0; i < n - 1; i++)
        {
            Vector2 p0 = new Vector2((float)i / (n - 1) * pw, (nice <= 0f ? 0f : values[i] / nice) * ph);
            Vector2 p1 = new Vector2((float)(i + 1) / (n - 1) * pw, (nice <= 0f ? 0f : values[i + 1] / nice) * ph);
            Vector2 dv = p1 - p0;
            // altındaki yarı saydam dolgu: iki nokta arası dikey şerit
            var fill = Ui.Img(plot, "Fill", Sprites.White(), new Color(color.r, color.g, color.b, 0.16f));
            var fr = fill.rectTransform;
            fr.anchorMin = fr.anchorMax = new Vector2(0f, 0f);
            fr.pivot = new Vector2(0f, 0f);
            fr.anchoredPosition = new Vector2(p0.x, 0f);
            fr.sizeDelta = new Vector2(Mathf.Max(1f, dv.x), Mathf.Min(p0.y, p1.y));
            fill.raycastTarget = false;
            var seg = Ui.Img(plot, "Seg", Sprites.White(), color);
            seg.raycastTarget = false;
            var sr = seg.rectTransform;
            sr.anchorMin = sr.anchorMax = new Vector2(0f, 0f);
            sr.pivot = new Vector2(0f, 0.5f);
            sr.anchoredPosition = p0;
            sr.sizeDelta = new Vector2(dv.magnitude, 7f);
            sr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dv.y, dv.x) * Mathf.Rad2Deg);
        }
        for (int i = 0; i < n; i++)
        {
            float x = (n == 1 ? 0.5f : (float)i / (n - 1)) * pw;
            float y = (nice <= 0f ? 0f : values[i] / nice) * ph;
            var dot = Ui.Img(plot, "Dot", Sprites.Circle(), Color.white);
            dot.rectTransform.At(0f, 0f, x, y, 20f, 20f);
            dot.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var core = Ui.Img(dot.rectTransform, "Core", Sprites.Circle(), color);
            core.rectTransform.At(0.5f, 0.5f, 0f, 0f, 11f, 11f);
            if (labels != null && i < labels.Length)
            {
                var lt = Ui.Txt(root, labels[i], 22, Theme.Dim, TextAlignmentOptions.Top, false);
                lt.rectTransform.At(0f, 0f, 84f + x, 4f, 120f, 34f);
                lt.rectTransform.pivot = new Vector2(0.5f, 0f);
            }
        }
        return root;
    }

    /// <summary>Halka grafik + ortada büyük/küçük yazı. Döndürülen RT, size×size kare.</summary>
    public static RectTransform Donut(Transform parent, string name, float size, float[] values, Color[] colors, string centerBig, string centerSmall)
    {
        var root = Ui.NewRt(name, parent);
        root.sizeDelta = new Vector2(size, size);
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size;
        le.preferredHeight = size;
        float total = 0f;
        for (int i = 0; i < values.Length; i++) total += Mathf.Max(0f, values[i]);
        var track = Ui.Img(root, "Track", Sprites.Ring(96), new Color(1f, 1f, 1f, 0.08f));
        track.rectTransform.Fill();
        track.raycastTarget = false;
        if (total > 0f)
        {
            float cum = 0f;
            for (int i = 0; i < values.Length; i++)
            {
                float v = Mathf.Max(0f, values[i]);
                if (v <= 0f) continue;
                float share = v / total;
                var seg = Ui.Img(root, "Seg" + i, Sprites.Ring(96), colors[i % colors.Length]);
                seg.raycastTarget = false;
                seg.rectTransform.Fill();
                seg.type = Image.Type.Filled;
                seg.fillMethod = Image.FillMethod.Radial360;
                seg.fillOrigin = 2;
                seg.fillClockwise = true;
                seg.fillAmount = Mathf.Max(0.001f, share - (values.Length > 1 ? 0.006f : 0f));
                seg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -cum * 360f);
                cum += share;
            }
        }
        var big = Ui.Txt(root, centerBig, Mathf.RoundToInt(size * 0.2f), Color.white, TextAlignmentOptions.Center, true);
        big.rectTransform.At(0.5f, 0.5f, 0f, size * 0.06f, size * 0.6f, size * 0.26f);
        var small = Ui.Txt(root, centerSmall, Mathf.RoundToInt(size * 0.095f), Theme.Dim, TextAlignmentOptions.Center, false);
        small.rectTransform.At(0.5f, 0.5f, 0f, -size * 0.12f, size * 0.6f, size * 0.14f);
        return root;
    }
}
