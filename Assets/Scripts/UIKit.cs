using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Renk paleti.</summary>
public static class Theme
{
    public static Color Hex(string h)
    {
        Color c;
        if (!ColorUtility.TryParseHtmlString(h, out c)) c = Color.magenta;
        return c;
    }

    public static readonly Color Bg0 = Hex("#0A0F24");
    public static readonly Color Bg1 = Hex("#121A38");
    public static readonly Color Card = Hex("#1A2347");
    public static readonly Color Card2 = Hex("#243060");
    public static readonly Color Stroke = Hex("#3A4880");
    public static readonly Color Yellow = Hex("#FFC61A");
    public static readonly Color YellowD = Hex("#E08E00");
    public static readonly Color Orange = Hex("#FF7A1A");
    public static readonly Color Teal = Hex("#19D3C5");
    public static readonly Color Green = Hex("#3DDC84");
    public static readonly Color Red = Hex("#FF5252");
    public static readonly Color Blue = Hex("#4C8DFF");
    public static readonly Color Dim = Hex("#A9B4D6");
    public static readonly Color Ink = Hex("#101531");
}

/// <summary>İşaretli mesafe fonksiyonları (SDF). Negatif = şeklin içi.</summary>
public static class Sd
{
    public static float Circle(float x, float y, float cx, float cy, float r)
    {
        float dx = x - cx, dy = y - cy;
        return Mathf.Sqrt(dx * dx + dy * dy) - r;
    }

    public static float Box(float x, float y, float cx, float cy, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(x - cx) - (hw - r);
        float qy = Mathf.Abs(y - cy) - (hh - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    public static float Seg(float x, float y, float ax, float ay, float bx, float by, float th)
    {
        float pax = x - ax, pay = y - ay, bax = bx - ax, bay = by - ay;
        float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
        float dx = pax - bax * h, dy = pay - bay * h;
        return Mathf.Sqrt(dx * dx + dy * dy) - th * 0.5f;
    }

    public static float Ring(float x, float y, float cx, float cy, float r, float th)
    {
        return Mathf.Abs(Circle(x, y, cx, cy, r)) - th * 0.5f;
    }

    /// <summary>Çokgen (düz xy dizisi). Köşeleri yuvarlamak için sonucu -r ile genişlet.</summary>
    public static float Poly(float x, float y, float[] p)
    {
        int n = p.Length / 2;
        float d = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float ax = p[j * 2], ay = p[j * 2 + 1], bx = p[i * 2], by = p[i * 2 + 1];
            float ex = bx - ax, ey = by - ay, wx = x - ax, wy = y - ay;
            float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
            float dx = wx - ex * t, dy = wy - ey * t;
            d = Mathf.Min(d, dx * dx + dy * dy);
            if (((ay > y) != (by > y)) && (x < (bx - ax) * (y - ay) / (by - ay) + ax)) inside = !inside;
        }
        float s = Mathf.Sqrt(d);
        return inside ? -s : s;
    }
}

/// <summary>Kodla piksel çizen küçük bir boyacı: kenarları yumuşatılmış (anti-alias) keskin görseller üretir.</summary>
public sealed class Painter
{
    public delegate float Sdf(float x, float y);
    public delegate Color Paint(float x, float y);

    public readonly int W, H;
    readonly Color[] px;

    public Painter(int w, int h, Color? clear = null)
    {
        W = w; H = h;
        px = new Color[w * h];
        Color c = clear ?? new Color(1f, 1f, 1f, 0f);
        for (int i = 0; i < px.Length; i++) px[i] = c;
    }

    void Blend(int i, Color s)
    {
        Color d = px[i];
        float oa = s.a + d.a * (1f - s.a);
        if (oa <= 0.0001f) return;
        float k = d.a * (1f - s.a);
        px[i] = new Color((s.r * s.a + d.r * k) / oa, (s.g * s.a + d.g * k) / oa, (s.b * s.a + d.b * k) / oa, oa);
    }

    public void Fill(Sdf f, Paint p, float x0, float y0, float x1, float y1)
    {
        int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0)), iy0 = Mathf.Max(0, Mathf.FloorToInt(y0));
        int ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1)), iy1 = Mathf.Min(H - 1, Mathf.CeilToInt(y1));
        for (int y = iy0; y <= iy1; y++)
            for (int x = ix0; x <= ix1; x++)
            {
                float d = f(x + 0.5f, y + 0.5f);
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0f) continue;
                Color c = p(x + 0.5f, y + 0.5f);
                c.a *= a;
                Blend(y * W + x, c);
            }
    }

    public void Fill(Sdf f, Paint p) { Fill(f, p, 0, 0, W, H); }
    public void Fill(Sdf f, Color c) { Fill(f, (x, y) => c, 0, 0, W, H); }
    public void Fill(Sdf f, Color c, float x0, float y0, float x1, float y1) { Fill(f, (x, y) => c, x0, y0, x1, y1); }

    /// <summary>Hızlı düz dikdörtgen (kenar yumuşatma yok).</summary>
    public void Rect(int x0, int y0, int x1, int y1, Color c)
    {
        x0 = Mathf.Max(0, x0); y0 = Mathf.Max(0, y0); x1 = Mathf.Min(W, x1); y1 = Mathf.Min(H, y1);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++) Blend(y * W + x, c);
    }

    public Texture2D ToTexture(bool mips = true, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        var t = new Texture2D(W, H, TextureFormat.RGBA32, mips);
        t.SetPixels(px);
        t.wrapMode = wrap;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(mips, false);
        return t;
    }
}

/// <summary>Kodla üretilen tüm sprite ve dokular (önbellekli).</summary>
public static class Sprites
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); texCache.Clear(); }

    static Sprite Make(Texture2D t, float ppu, Vector4 border)
    {
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
    }

    static bool Get(string k, out Sprite s) { return cache.TryGetValue(k, out s) && s != null; }

    // ------------------------------------------------------------ temel şekiller
    public static Sprite White()
    {
        Sprite s;
        if (Get("white", out s)) return s;
        var p = new Painter(4, 4);
        p.Fill((x, y) => -1f, Color.white);
        s = Make(p.ToTexture(false), 100f, Vector4.zero);
        cache["white"] = s;
        return s;
    }

    /// <summary>Yuvarlak köşeli 9-dilimli sprite. r = köşe yarıçapı (canvas birimi). 2 kat çözünürlüklü, bulanık değil.</summary>
    public static Sprite Round(int r)
    {
        string k = "r" + r;
        Sprite s;
        if (Get(k, out s)) return s;
        const int O = 2;
        int R = r * O, S = 2 * R + 4;
        float h = S * 0.5f;
        var p = new Painter(S, S);
        p.Fill((x, y) => Sd.Box(x, y, h, h, h - 1f, h - 1f, R), Color.white);
        s = Make(p.ToTexture(false), 100f * O, new Vector4(R, R, R, R));
        cache[k] = s;
        return s;
    }

    public static Sprite Outline(int r, int th)
    {
        string k = "o" + r + "_" + th;
        Sprite s;
        if (Get(k, out s)) return s;
        const int O = 2;
        int R = r * O, T = th * O, S = 2 * R + 4;
        float h = S * 0.5f;
        var p = new Painter(S, S);
        p.Fill((x, y) => Mathf.Abs(Sd.Box(x, y, h, h, h - 1f, h - 1f, R) + T * 0.5f) - T * 0.5f, Color.white);
        s = Make(p.ToTexture(false), 100f * O, new Vector4(R, R, R, R));
        cache[k] = s;
        return s;
    }

    /// <summary>Yumuşak gölge. Görsel, kartın her kenarından 'blur' birim dışarı taşmalı.</summary>
    public static Sprite Soft(int r, int blur)
    {
        string k = "s" + r + "_" + blur;
        Sprite s;
        if (Get(k, out s)) return s;
        const int O = 2;
        int R = r * O, B = blur * O, S = 2 * (R + B) + 4;
        float h = S * 0.5f;
        float hw = h - B;
        float sg = B * 0.42f;
        var p = new Painter(S, S, new Color(0, 0, 0, 0));
        p.Fill((x, y) => -1f, (x, y) =>
        {
            float d = Sd.Box(x, y, h, h, hw, hw, R);
            float a = d <= 0f ? 1f : Mathf.Exp(-(d * d) / (2f * sg * sg));
            return new Color(0f, 0f, 0f, a);
        });
        s = Make(p.ToTexture(false), 100f * O, new Vector4(R + B, R + B, R + B, R + B));
        cache[k] = s;
        return s;
    }

    public static Sprite Circle()
    {
        Sprite s;
        if (Get("circle", out s)) return s;
        var p = new Painter(256, 256);
        p.Fill((x, y) => Sd.Circle(x, y, 128, 128, 126), Color.white);
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["circle"] = s;
        return s;
    }

    /// <summary>Halka. Image.Type.Filled / Radial360 ile gösterge yapmak için.</summary>
    public static Sprite Ring(int th)
    {
        string k = "ring" + th;
        Sprite s;
        if (Get(k, out s)) return s;
        var p = new Painter(512, 512);
        p.Fill((x, y) => Sd.Ring(x, y, 256, 256, 254 - th * 0.5f, th), Color.white);
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache[k] = s;
        return s;
    }

    public static Sprite Glow()
    {
        Sprite s;
        if (Get("glow", out s)) return s;
        var p = new Painter(128, 128);
        p.Fill((x, y) => -1f, (x, y) =>
        {
            float dx = (x - 64f) / 64f, dy = (y - 64f) / 64f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
            return new Color(1f, 1f, 1f, a * a);
        });
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["glow"] = s;
        return s;
    }

    public static Sprite Vignette()
    {
        Sprite s;
        if (Get("vignette", out s)) return s;
        var p = new Painter(256, 256, new Color(1, 1, 1, 0));
        p.Fill((x, y) => -1f, (x, y) =>
        {
            float dx = (x - 128f) / 128f, dy = (y - 128f) / 128f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.SmoothStep(0.55f, 1.25f, r);
            return new Color(1f, 1f, 1f, a * a);
        });
        s = Make(p.ToTexture(false), 100f, Vector4.zero);
        cache["vignette"] = s;
        return s;
    }

    public static Sprite Cloud()
    {
        Sprite s;
        if (Get("cloud", out s)) return s;
        var p = new Painter(256, 128);
        p.Fill((x, y) => -1f, (x, y) =>
        {
            float d = Mathf.Min(Mathf.Min(Sd.Circle(x, y, 78, 54, 30), Sd.Circle(x, y, 120, 66, 40)),
                       Mathf.Min(Sd.Circle(x, y, 168, 56, 34), Mathf.Min(Sd.Circle(x, y, 205, 48, 24), Sd.Box(x, y, 140, 42, 84, 18, 18))));
            float a = d <= 0f ? 1f : Mathf.Exp(-(d * d) / (2f * 7f * 7f));
            return new Color(1f, 1f, 1f, a);
        });
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["cloud"] = s;
        return s;
    }

    // ------------------------------------------------------------ dokular (RawImage için)
    public static Texture2D SkyTex()
    {
        Texture2D t;
        if (texCache.TryGetValue("sky", out t) && t != null) return t;
        int W = 8, H = 512;
        float[] stops = { 0f, 0.16f, 0.34f, 0.58f, 0.8f, 1f };
        Color[] cols =
        {
            Theme.Hex("#FFB05A"), Theme.Hex("#FF765E"), Theme.Hex("#C8467F"),
            Theme.Hex("#5B3A94"), Theme.Hex("#212A6E"), Theme.Hex("#090E2A")
        };
        var px = new Color[W * H];
        var r = new System.Random(3);
        for (int y = 0; y < H; y++)
        {
            float tt = y / (float)(H - 1);
            int i = 0;
            while (i < stops.Length - 2 && tt > stops[i + 1]) i++;
            float k = Mathf.InverseLerp(stops[i], stops[i + 1], tt);
            Color c = Color.Lerp(cols[i], cols[i + 1], k);
            for (int x = 0; x < W; x++)
            {
                float n = ((float)r.NextDouble() - 0.5f) * (1.5f / 255f);
                px[y * W + x] = new Color(c.r + n, c.g + n, c.b + n, 1f);
            }
        }
        t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(false, false);
        texCache["sky"] = t;
        return t;
    }

    public static Texture2D StarsTex()
    {
        Texture2D t;
        if (texCache.TryGetValue("stars", out t) && t != null) return t;
        var p = new Painter(1024, 512);
        var r = new System.Random(21);
        for (int i = 0; i < 150; i++)
        {
            float cx = (float)r.NextDouble() * 1024f, cy = 40f + (float)r.NextDouble() * 460f;
            float rad = 0.9f + (float)r.NextDouble() * 1.5f;
            float al = 0.35f + (float)r.NextDouble() * 0.65f;
            p.Fill((x, y) => Sd.Circle(x, y, cx, cy, rad), new Color(1f, 1f, 1f, al), cx - 5, cy - 5, cx + 5, cy + 5);
        }
        t = p.ToTexture(true);
        texCache["stars"] = t;
        return t;
    }

    public static Texture2D DashTex()
    {
        Texture2D t;
        if (texCache.TryGetValue("dash", out t) && t != null) return t;
        var p = new Painter(256, 8);
        p.Rect(24, 0, 176, 8, Color.white);
        t = p.ToTexture(false, TextureWrapMode.Repeat);
        texCache["dash"] = t;
        return t;
    }

    /// <summary>Kaydırılabilir şehir silueti. layer: 0 uzak, 1 orta, 2 yakın.</summary>
    public static Texture2D SkylineTex(int layer)
    {
        string k = "sky" + layer;
        Texture2D t;
        if (texCache.TryGetValue(k, out t) && t != null) return t;
        const int W = 2048, H = 512;
        var p = new Painter(W, H, new Color(0f, 0f, 0f, 0f));
        var r = new System.Random(100 + layer);
        Color[] cols = { new Color(0.20f, 0.17f, 0.45f, 0.78f), new Color(0.10f, 0.11f, 0.30f, 0.96f), new Color(0.05f, 0.06f, 0.17f, 1f) };
        int[] hmin = { 140, 160, 110 }, hmax = { 330, 350, 270 };
        float[] lit = { 0f, 0.22f, 0.32f };
        Color col = cols[layer];
        Color warm = new Color(1f, 0.82f, 0.45f, 0.95f);
        Color dimWin = new Color(1f, 1f, 1f, 0.05f);

        int x = 0;
        while (x < W)
        {
            int w = r.Next(70, 150);
            if (W - x < w + 60) w = W - x;
            int h = r.Next(hmin[layer], hmax[layer]);
            p.Rect(x + 2, 0, x + w - 2, h, col);
            if (r.NextDouble() < 0.4 && w > 70)
            {
                int aw = r.Next(3, 7);
                p.Rect(x + w / 2 - aw / 2, h, x + w / 2 + aw / 2, h + r.Next(18, 50), col);
            }
            if (layer > 0)
            {
                int cols2 = (w - 20) / 22, rows = (h - 30) / 30;
                for (int cx = 0; cx < cols2; cx++)
                    for (int cy = 0; cy < rows; cy++)
                    {
                        bool on = r.NextDouble() < lit[layer];
                        p.Rect(x + 12 + cx * 22, 18 + cy * 30, x + 12 + cx * 22 + 11, 18 + cy * 30 + 16, on ? warm : dimWin);
                    }
            }
            x += w;
        }
        t = p.ToTexture(true, TextureWrapMode.Repeat);
        texCache[k] = t;
        return t;
    }

    /// <summary>Dokunmatik direksiyon simidi (512 px, keskin).</summary>
    public static Sprite SteeringWheel()
    {
        const string k = "steering_wheel";
        Sprite s;
        if (Get(k, out s)) return s;
        var p = new Painter(512, 512);
        const float C = 256f;
        // dış gölge halkası
        p.Fill((x, y) => Sd.Ring(x, y, C, C, 226f, 70f), new Color(0f, 0f, 0f, 0.35f));
        // ana halka (koyu, yukarıdan aşağı hafif gradyan)
        p.Fill((x, y) => Sd.Ring(x, y, C, C, 222f, 58f), (x, y) => Color.Lerp(new Color(0.30f, 0.33f, 0.46f), new Color(0.11f, 0.12f, 0.2f), Mathf.Clamp01((C + 230f - y) / 460f)));
        // parlak kenar çizgileri
        p.Fill((x, y) => Sd.Ring(x, y, C, C, 251f, 5f), new Color(1f, 1f, 1f, 0.38f));
        p.Fill((x, y) => Sd.Ring(x, y, C, C, 193f, 4f), new Color(1f, 1f, 1f, 0.16f));
        // kollar: sol, sağ, alt
        Painter.Sdf spokes = (x, y) => Mathf.Min(Sd.Seg(x, y, C, C, 40f, C - 8f, 46f), Mathf.Min(Sd.Seg(x, y, C, C, 472f, C - 8f, 46f), Sd.Seg(x, y, C, C, C, 46f, 50f)));
        p.Fill(spokes, (x, y) => Color.Lerp(new Color(0.26f, 0.29f, 0.42f), new Color(0.12f, 0.13f, 0.22f), Mathf.Clamp01((C + 60f - y) / 220f)));
        // göbek
        p.Fill((x, y) => Sd.Circle(x, y, C, C, 88f), new Color(0.09f, 0.1f, 0.17f));
        p.Fill((x, y) => Sd.Circle(x, y, C, C, 78f), (x, y) => Color.Lerp(new Color(0.36f, 0.4f, 0.58f), new Color(0.16f, 0.18f, 0.3f), Mathf.Clamp01((C + 78f - y) / 156f)));
        p.Fill((x, y) => Sd.Circle(x, y, C, C, 38f), new Color(1f, 0.78f, 0.1f));
        p.Fill((x, y) => Sd.Ring(x, y, C, C, 38f, 4f), new Color(1f, 1f, 1f, 0.45f));
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache[k] = s;
        return s;
    }

    // ------------------------------------------------------------ ikonlar
    public static Sprite Icon(string name)
    {
        string k = "i_" + name;
        Sprite s;
        if (Get(k, out s)) return s;
        Color clear = new Color(1f, 1f, 1f, 0f);
        if (name == "coin" || name == "star") clear = new Color(1f, 0.75f, 0.1f, 0f);
        if (name == "star_off") clear = new Color(0.3f, 0.35f, 0.5f, 0f);
        var p = new Painter(128, 128, clear);
        DrawIcon(p, name);
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache[k] = s;
        return s;
    }

    static float[] StarPoly(float cx, float cy, float R, float r)
    {
        var a = new float[20];
        for (int i = 0; i < 10; i++)
        {
            float ang = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float rr = (i % 2 == 0) ? R : r;
            a[i * 2] = cx + Mathf.Cos(ang) * rr;
            a[i * 2 + 1] = cy + Mathf.Sin(ang) * rr;
        }
        return a;
    }

    static float UserD(float x, float y, float cx, float cy, float s)
    {
        float px = (x - cx) / s + 64f, py = (y - cy) / s + 64f;
        float head = Sd.Circle(px, py, 64f, 86f, 22f);
        float body = Mathf.Max(Sd.Box(px, py, 64f, 34f, 40f, 30f, 26f), py - 62f);
        return Mathf.Min(head, body) * s;
    }

    static void DrawIcon(Painter p, string n)
    {
        Color W = Color.white;
        switch (n)
        {
            case "play": { var t = new float[] { 50, 38, 50, 90, 92, 64 }; p.Fill((x, y) => Sd.Poly(x, y, t) - 8f, W); break; }
            case "pause": p.Fill((x, y) => Mathf.Min(Sd.Box(x, y, 46, 64, 12, 34, 6), Sd.Box(x, y, 82, 64, 12, 34, 6)), W); break;
            case "gear":
                p.Fill((x, y) =>
                {
                    float d = Sd.Circle(x, y, 64, 64, 34);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        float rx = (x - 64f) * ca + (y - 64f) * sa + 64f;
                        float ry = -(x - 64f) * sa + (y - 64f) * ca + 64f;
                        d = Mathf.Min(d, Sd.Box(rx, ry, 64, 104, 10, 13, 4));
                    }
                    return Mathf.Max(d, -Sd.Circle(x, y, 64, 64, 15));
                }, W);
                break;
            case "coin":
                p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 58), (x, y) => Color.Lerp(new Color(1f, 0.58f, 0.05f), new Color(1f, 0.9f, 0.3f), Mathf.Clamp01((y - 6f) / 116f)));
                p.Fill((x, y) => Sd.Ring(x, y, 64, 64, 44, 7), new Color(0.82f, 0.45f, 0f));
                p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 36), new Color(1f, 0.74f, 0.12f));
                p.Fill((x, y) => Mathf.Max(Sd.Ring(x, y, 64, 64, 50, 6), 16f - ((64f - x) + (y - 64f)) * 0.7071f), new Color(1f, 1f, 1f, 0.55f));
                p.Fill((x, y) => Sd.Box(x, y, 64, 64, 6, 22, 3), new Color(0.82f, 0.45f, 0f));
                break;
            case "star":
            case "star_off":
            case "star_w":
                {
                    var sp = StarPoly(64, 60, 50, 23);
                    if (n == "star")
                    {
                        p.Fill((x, y) => Sd.Poly(x, y, sp) - 8f, new Color(0.85f, 0.45f, 0f));
                        p.Fill((x, y) => Sd.Poly(x, y, sp) - 5f, (x, y) => Color.Lerp(new Color(1f, 0.6f, 0.05f), new Color(1f, 0.93f, 0.4f), Mathf.Clamp01((y - 8f) / 104f)));
                    }
                    else if (n == "star_off") p.Fill((x, y) => Sd.Poly(x, y, sp) - 5f, new Color(0.26f, 0.3f, 0.45f));
                    else p.Fill((x, y) => Sd.Poly(x, y, sp) - 5f, W);
                    break;
                }
            case "lock":
                p.Fill((x, y) =>
                {
                    float body = Sd.Box(x, y, 64, 44, 34, 28, 8);
                    float sh = Mathf.Max(Sd.Ring(x, y, 64, 76, 24, 12), 74f - y);
                    float legs = Mathf.Min(Sd.Box(x, y, 40, 66, 6, 10, 0), Sd.Box(x, y, 88, 66, 6, 10, 0));
                    float d = Mathf.Min(Mathf.Min(body, sh), legs);
                    return Mathf.Max(d, -Mathf.Min(Sd.Circle(x, y, 64, 48, 7), Sd.Box(x, y, 64, 38, 3.5f, 9, 1)));
                }, W);
                break;
            case "check": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 30, 62, 52, 40, 16), Sd.Seg(x, y, 52, 40, 98, 90, 16)), W); break;
            case "close": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 36, 36, 92, 92, 14), Sd.Seg(x, y, 36, 92, 92, 36, 14)), W); break;
            case "back": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 80, 28, 44, 64, 14), Sd.Seg(x, y, 44, 64, 80, 100, 14)), W); break;
            case "next": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 48, 28, 84, 64, 14), Sd.Seg(x, y, 84, 64, 48, 100, 14)), W); break;
            case "up": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 28, 48, 64, 84, 14), Sd.Seg(x, y, 64, 84, 100, 48, 14)), W); break;
            case "down": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 28, 80, 64, 44, 14), Sd.Seg(x, y, 64, 44, 100, 80, 14)), W); break;
            case "plus": p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 32, 64, 96, 64, 14), Sd.Seg(x, y, 64, 32, 64, 96, 14)), W); break;
            case "home":
                {
                    var h = new float[] { 64, 106, 16, 62, 30, 62, 30, 24, 98, 24, 98, 62, 112, 62 };
                    p.Fill((x, y) => Mathf.Max(Sd.Poly(x, y, h), -Sd.Box(x, y, 64, 40, 12, 18, 3)), W);
                    break;
                }
            case "fuel":
                p.Fill((x, y) =>
                {
                    float d = Mathf.Max(Sd.Box(x, y, 50, 62, 28, 44, 8), -Sd.Box(x, y, 50, 80, 17, 12, 4));
                    d = Mathf.Min(d, Sd.Seg(x, y, 82, 78, 102, 70, 8));
                    d = Mathf.Min(d, Sd.Seg(x, y, 102, 70, 102, 36, 8));
                    return Mathf.Min(d, Sd.Box(x, y, 102, 30, 7, 8, 3));
                }, W);
                break;
            case "clock": p.Fill((x, y) => Mathf.Min(Sd.Ring(x, y, 64, 64, 46, 10), Mathf.Min(Sd.Seg(x, y, 64, 64, 64, 94, 8), Sd.Seg(x, y, 64, 64, 86, 52, 8))), W); break;
            case "user": p.Fill((x, y) => UserD(x, y, 64, 64, 1f), W); break;
            case "people": p.Fill((x, y) => Mathf.Min(UserD(x, y, 42, 58, 0.64f), UserD(x, y, 88, 58, 0.64f)), W); break;
            case "trophy":
                p.Fill((x, y) =>
                {
                    float d = Sd.Box(x, y, 64, 82, 30, 26, 12);
                    d = Mathf.Min(d, Sd.Ring(x, y, 30, 86, 16, 7));
                    d = Mathf.Min(d, Sd.Ring(x, y, 98, 86, 16, 7));
                    d = Mathf.Min(d, Sd.Box(x, y, 64, 46, 8, 10, 2));
                    return Mathf.Min(d, Sd.Box(x, y, 64, 30, 26, 8, 4));
                }, W);
                break;
            case "chart": p.Fill((x, y) => Mathf.Min(Sd.Box(x, y, 32, 46, 11, 24, 4), Mathf.Min(Sd.Box(x, y, 64, 58, 11, 36, 4), Sd.Box(x, y, 96, 70, 11, 48, 4))), W); break;
            case "bus":
                p.Fill((x, y) =>
                {
                    float body = Sd.Box(x, y, 64, 66, 54, 30, 12);
                    float win = Mathf.Min(Mathf.Min(Sd.Box(x, y, 36, 74, 14, 11, 3), Sd.Box(x, y, 64, 74, 14, 11, 3)), Sd.Box(x, y, 92, 74, 14, 11, 3));
                    float d = Mathf.Max(body, -win);
                    return Mathf.Min(d, Mathf.Min(Sd.Circle(x, y, 38, 32, 13), Sd.Circle(x, y, 90, 32, 13)));
                }, W);
                break;
            case "info": p.Fill((x, y) => Mathf.Min(Sd.Ring(x, y, 64, 64, 50, 10), Mathf.Min(Sd.Circle(x, y, 64, 92, 7), Sd.Box(x, y, 64, 54, 6, 20, 3))), W); break;
            case "gift":
                p.Fill((x, y) =>
                {
                    float box = Mathf.Max(Sd.Box(x, y, 64, 44, 42, 30, 5), -Sd.Box(x, y, 64, 44, 3.5f, 31, 0));
                    float lid = Mathf.Max(Sd.Box(x, y, 64, 82, 48, 12, 4), -Sd.Box(x, y, 64, 82, 3.5f, 13, 0));
                    float bow = Mathf.Min(Sd.Ring(x, y, 48, 106, 13, 7), Sd.Ring(x, y, 80, 106, 13, 7));
                    return Mathf.Min(Mathf.Min(box, lid), bow);
                }, W);
                break;
            case "flag":
                {
                    var f = new float[] { 36, 108, 104, 96, 84, 82, 104, 68, 36, 56 };
                    p.Fill((x, y) => Mathf.Min(Sd.Seg(x, y, 34, 18, 34, 112, 9), Sd.Poly(x, y, f)), W);
                    break;
                }
            case "sound":
            case "sound_off":
                {
                    var sp = new float[] { 22, 52, 44, 52, 70, 30, 70, 98, 44, 76, 22, 76 };
                    bool off = n == "sound_off";
                    p.Fill((x, y) =>
                    {
                        float d = Sd.Poly(x, y, sp) - 2f;
                        if (!off)
                        {
                            d = Mathf.Min(d, Mathf.Max(Sd.Ring(x, y, 70, 64, 26, 8), 84f - x));
                            d = Mathf.Min(d, Mathf.Max(Sd.Ring(x, y, 70, 64, 42, 8), 84f - x));
                        }
                        else d = Mathf.Min(d, Mathf.Min(Sd.Seg(x, y, 86, 48, 110, 80, 8), Sd.Seg(x, y, 86, 80, 110, 48, 8)));
                        return d;
                    }, W);
                    break;
                }
            case "music":
                {
                    var fl = new float[] { 60, 104, 100, 90, 100, 72, 60, 86 };
                    p.Fill((x, y) => Mathf.Min(Mathf.Min(Sd.Circle(x, y, 44, 32, 17), Sd.Seg(x, y, 60, 34, 60, 104, 9)), Sd.Poly(x, y, fl)), W);
                    break;
                }
            case "bolt":
                {
                    var b = new float[] { 74, 114, 30, 58, 58, 58, 50, 14, 98, 74, 70, 74 };
                    p.Fill((x, y) => Sd.Poly(x, y, b) - 1f, W);
                    break;
                }
            case "heart":
                {
                    var tri = new float[] { 25, 70, 103, 70, 64, 16 };
                    p.Fill((x, y) => Mathf.Min(Mathf.Min(Sd.Circle(x, y, 46, 78, 24), Sd.Circle(x, y, 82, 78, 24)), Sd.Poly(x, y, tri) - 2f), W);
                    break;
                }
            case "shield":
                {
                    var sh = new float[] { 64, 116, 20, 98, 20, 60, 64, 12, 108, 60, 108, 98 };
                    p.Fill((x, y) => Mathf.Max(Sd.Poly(x, y, sh) - 2f, -Mathf.Min(Sd.Seg(x, y, 44, 62, 58, 48, 10), Sd.Seg(x, y, 58, 48, 86, 82, 10))), W);
                    break;
                }
            case "restart":
                {
                    var ar = new float[] { 82, 114, 82, 74, 118, 94 };
                    p.Fill((x, y) => Mathf.Min(Mathf.Max(Sd.Ring(x, y, 64, 60, 38, 12), -Sd.Box(x, y, 100, 92, 18, 18, 0)), Sd.Poly(x, y, ar) - 1f), W);
                    break;
                }
            case "power":
                p.Fill((x, y) => Mathf.Min(Mathf.Max(Sd.Ring(x, y, 64, 58, 36, 12), -Sd.Box(x, y, 64, 100, 14, 34, 0)), Sd.Seg(x, y, 64, 56, 64, 112, 12)), W);
                break;
            case "pin":
                {
                    var tri = new float[] { 38, 62, 90, 62, 64, 14 };
                    p.Fill((x, y) => Mathf.Max(Mathf.Min(Sd.Circle(x, y, 64, 82, 32), Sd.Poly(x, y, tri)), -Sd.Circle(x, y, 64, 82, 12)), W);
                    break;
                }
            case "calendar":
                p.Fill((x, y) =>
                {
                    float d = Mathf.Max(Sd.Box(x, y, 64, 56, 44, 40, 8), -Sd.Box(x, y, 64, 48, 36, 24, 3));
                    d = Mathf.Min(d, Sd.Box(x, y, 64, 86, 44, 10, 4));
                    d = Mathf.Min(d, Mathf.Min(Sd.Seg(x, y, 40, 98, 40, 114, 8), Sd.Seg(x, y, 88, 98, 88, 114, 8)));
                    return Mathf.Min(d, Mathf.Min(Sd.Box(x, y, 46, 50, 7, 7, 2), Mathf.Min(Sd.Box(x, y, 64, 50, 7, 7, 2), Sd.Box(x, y, 82, 50, 7, 7, 2))));
                }, W);
                break;
            case "medal":
                {
                    var star = StarPoly(64, 44, 20, 9);
                    var r1 = new float[] { 34, 118, 56, 118, 68, 76, 46, 70 };
                    var r2 = new float[] { 94, 118, 72, 118, 60, 76, 82, 70 };
                    p.Fill((x, y) => Mathf.Min(Mathf.Max(Sd.Circle(x, y, 64, 44, 34), -(Sd.Poly(x, y, star) - 2f)), Mathf.Min(Sd.Poly(x, y, r1), Sd.Poly(x, y, r2))), W);
                    break;
                }
            case "speed": p.Fill((x, y) => Mathf.Min(Mathf.Min(Mathf.Max(Sd.Ring(x, y, 64, 56, 44, 10), 40f - y), Sd.Seg(x, y, 64, 56, 90, 86, 8)), Sd.Circle(x, y, 64, 56, 9)), W); break;
            case "arrow":
                {
                    var a = new float[] { 64, 112, 24, 24, 64, 46, 104, 24 };
                    p.Fill((x, y) => Sd.Poly(x, y, a) - 2f, W);
                    break;
                }
            case "sig_l":
                {
                    var a = new float[] { 14, 64, 62, 108, 62, 80, 112, 80, 112, 48, 62, 48, 62, 20 };
                    p.Fill((x, y) => Sd.Poly(x, y, a), W);
                    break;
                }
            case "sig_r":
                {
                    var a = new float[] { 114, 64, 66, 108, 66, 80, 16, 80, 16, 48, 66, 48, 66, 20 };
                    p.Fill((x, y) => Sd.Poly(x, y, a), W);
                    break;
                }
            case "lights":
                p.Fill((x, y) => Mathf.Max(Sd.Circle(x, y, 46, 64, 30), x - 46f), W);
                p.Fill((x, y) => Sd.Seg(x, y, 84, 40, 116, 34, 5), W);
                p.Fill((x, y) => Sd.Seg(x, y, 84, 64, 118, 64, 5), W);
                p.Fill((x, y) => Sd.Seg(x, y, 84, 88, 116, 94, 5), W);
                break;
            case "warning":
                {
                    var tri = new float[] { 64, 112, 14, 22, 114, 22 };
                    p.Fill((x, y) => Mathf.Max(Sd.Poly(x, y, tri) - 3f, -Mathf.Min(Sd.Box(x, y, 64, 62, 5.5f, 20, 3), Sd.Circle(x, y, 64, 36, 6.5f))), W);
                    break;
                }
            case "camera":
                p.Fill((x, y) => Mathf.Max(Mathf.Min(Sd.Box(x, y, 64, 58, 52, 34, 10), Sd.Box(x, y, 42, 96, 20, 10, 4)), -Sd.Circle(x, y, 64, 58, 20)), W);
                p.Fill((x, y) => Sd.Circle(x, y, 64, 58, 11), W);
                break;
            case "wheel":
                p.Fill((x, y) => Mathf.Min(Mathf.Min(Sd.Ring(x, y, 64, 64, 46, 11), Sd.Circle(x, y, 64, 64, 14)),
                    Mathf.Min(Sd.Seg(x, y, 64, 64, 18, 64, 9), Mathf.Min(Sd.Seg(x, y, 64, 64, 110, 64, 9), Sd.Seg(x, y, 64, 64, 64, 22, 9)))), W);
                break;
            case "phone":
                p.Fill((x, y) => Mathf.Min(Mathf.Max(Sd.Box(x, y, 64, 64, 34, 56, 10), -Sd.Box(x, y, 64, 70, 26, 38, 3)), Sd.Circle(x, y, 64, 22, 5)), W);
                break;
            case "keyboard":
                p.Fill((x, y) =>
                {
                    float d = Sd.Box(x, y, 64, 64, 58, 40, 10);
                    float h = 1e9f;
                    for (int r = 0; r < 2; r++)
                        for (int c = 0; c < 5; c++)
                            h = Mathf.Min(h, Sd.Box(x, y, 24f + c * 20f, 82f - r * 20f, 6f, 6f, 2f));
                    h = Mathf.Min(h, Sd.Box(x, y, 64, 44, 30, 6, 2));
                    return Mathf.Max(d, -h);
                }, W);
                break;
            case "arrows":
                {
                    var l = new float[] { 8, 64, 52, 100, 52, 28 };
                    var r = new float[] { 120, 64, 76, 100, 76, 28 };
                    p.Fill((x, y) => Mathf.Min(Sd.Poly(x, y, l) - 3f, Sd.Poly(x, y, r) - 3f), W);
                    break;
                }
            default: p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 50), W); break;
        }
    }

    // ------------------------------------------------------------ servis aracı (yandan görünüm, sağa bakıyor)
    static float BusSdf(float x, float y)
    {
        float d = Mathf.Min(Sd.Box(x, y, 395, 205, 345, 118, 40), Sd.Box(x, y, 700, 150, 80, 62, 34));
        float cut = (145f * (y - 330f) + 125f * (x - 600f)) / 191.4f;
        return Mathf.Max(d, cut);
    }

    static Painter.Sdf ClipTo(Painter.Sdf s)
    {
        return (x, y) => Mathf.Max(s(x, y), BusSdf(x, y) + 1.5f);
    }

    /// <summary>Boyanabilir gövde (beyaz-gri gölgeli). Image.color ile istenen renge boyanır.</summary>
    public static Sprite BusBody()
    {
        Sprite s;
        if (Get("busbody", out s)) return s;
        var p = new Painter(800, 400);
        p.Fill(BusSdf, (x, y) =>
        {
            float t = Mathf.Clamp01((y - 87f) / 236f);
            float v = 0.76f + 0.24f * t;
            if (y > 292f && y < 308f) v += 0.05f;
            return new Color(v, v, v, 1f);
        }, 40, 80, 790, 335);
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["busbody"] = s;
        return s;
    }

    /// <summary>Boyanmayan detaylar: camlar, farlar, tamponlar, tabela.</summary>
    public static Sprite BusDetail()
    {
        Sprite s;
        if (Get("busdetail", out s)) return s;
        var p = new Painter(800, 400, new Color(0f, 0f, 0f, 0f));

        // tekerlek yuvaları ve etek
        float[] wx = { 215f, 610f };
        for (int i = 0; i < 2; i++)
        {
            float cx = wx[i];
            p.Fill(ClipTo((x, y) => Sd.Circle(x, y, cx, 92, 63)), new Color(0.04f, 0.04f, 0.06f), cx - 70, 20, cx + 70, 160);
        }
        p.Fill(ClipTo((x, y) => y - 112f), new Color(0f, 0f, 0f, 0.38f), 40, 80, 790, 120);
        // şerit
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 400, 150, 370, 13, 0)), new Color(0f, 0f, 0f, 0.20f), 40, 130, 790, 170);
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 400, 172, 370, 2.5f, 0)), new Color(1f, 1f, 1f, 0.5f), 40, 165, 790, 180);
        // üst parlama
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 395, 298, 320, 6, 3)), new Color(1f, 1f, 1f, 0.16f), 60, 285, 740, 312);

        // yan camlar
        Painter.Paint glass = (x, y) =>
        {
            float t = Mathf.Clamp01((y - 214f) / 76f);
            Color c = Color.Lerp(new Color(0.16f, 0.28f, 0.48f), new Color(0.55f, 0.78f, 0.95f), t);
            if (Mathf.Repeat(x + y * 0.7f, 110f) < 18f) c = Color.Lerp(c, Color.white, 0.22f);
            return c;
        };
        for (int i = 0; i < 4; i++)
        {
            float cx = 150f + i * 120f;
            p.Fill(ClipTo((x, y) => Sd.Box(x, y, cx, 252, 56, 42, 16)), new Color(0.06f, 0.07f, 0.1f), cx - 60, 205, cx + 60, 300);
            p.Fill(ClipTo((x, y) => Sd.Box(x, y, cx, 252, 51, 37, 13)), glass, cx - 60, 205, cx + 60, 300);
        }
        // ön cam
        var ws = new float[] { 568, 302, 630, 302, 722, 222, 568, 222 };
        p.Fill(ClipTo((x, y) => Sd.Poly(x, y, ws)), new Color(0.06f, 0.07f, 0.1f), 560, 215, 735, 310);
        p.Fill(ClipTo((x, y) => Sd.Poly(x, y, ws) + 5f), glass, 560, 215, 735, 310);

        // kapı kolu, ayna
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 560, 190, 16, 4, 2)), new Color(0.75f, 0.78f, 0.85f), 540, 180, 580, 200);
        // ışıklar
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 54, 176, 9, 24, 5)), new Color(0.95f, 0.12f, 0.12f), 40, 140, 70, 215);
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 772, 168, 10, 20, 8)), new Color(1f, 0.96f, 0.75f), 750, 140, 790, 200);
        p.Fill(ClipTo((x, y) => Sd.Box(x, y, 773, 130, 7, 9, 3)), new Color(1f, 0.55f, 0.05f), 755, 115, 790, 145);
        // tamponlar
        p.Fill((x, y) => Sd.Box(x, y, 766, 106, 20, 12, 6), new Color(0.1f, 0.11f, 0.14f), 735, 85, 795, 130);
        p.Fill((x, y) => Sd.Box(x, y, 56, 106, 14, 12, 6), new Color(0.1f, 0.11f, 0.14f), 35, 85, 80, 130);
        // çatı tabelası
        p.Fill((x, y) => Sd.Box(x, y, 330, 338, 62, 17, 9), new Color(0.08f, 0.09f, 0.12f), 260, 315, 400, 360);
        p.Fill((x, y) => Sd.Box(x, y, 330, 338, 57, 12, 6), (x, y) => Color.Lerp(new Color(1f, 0.6f, 0.05f), new Color(1f, 0.85f, 0.3f), Mathf.Clamp01((y - 326f) / 24f)), 260, 315, 400, 360);

        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["busdetail"] = s;
        return s;
    }

    public static Sprite Wheel()
    {
        Sprite s;
        if (Get("wheel", out s)) return s;
        var p = new Painter(128, 128, new Color(0.08f, 0.08f, 0.1f, 0f));
        p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 62), new Color(0.07f, 0.07f, 0.09f));
        p.Fill((x, y) => Sd.Ring(x, y, 64, 64, 52, 3), new Color(0.2f, 0.2f, 0.25f));
        p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 40), (x, y) => Color.Lerp(new Color(0.6f, 0.62f, 0.68f), new Color(0.9f, 0.92f, 0.95f), Mathf.Clamp01((y - 24f) / 80f)));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            float ex = 64f + Mathf.Cos(a) * 32f, ey = 64f + Mathf.Sin(a) * 32f;
            p.Fill((x, y) => Sd.Seg(x, y, 64, 64, ex, ey, 9), new Color(0.32f, 0.34f, 0.4f));
            float a2 = a + 36f * Mathf.Deg2Rad;
            float lx = 64f + Mathf.Cos(a2) * 24f, ly = 64f + Mathf.Sin(a2) * 24f;
            p.Fill((x, y) => Sd.Circle(x, y, lx, ly, 3.5f), new Color(0.2f, 0.2f, 0.25f));
        }
        p.Fill((x, y) => Sd.Circle(x, y, 64, 64, 13), new Color(0.18f, 0.19f, 0.23f));
        s = Make(p.ToTexture(true), 100f, Vector4.zero);
        cache["wheel"] = s;
        return s;
    }
}

/// <summary>Türkçe karakterleri destekleyen, bulanık olmayan (SDF) fontlar.</summary>
public static class Fonts
{
    public static TMP_FontAsset Body, Heavy;
    public static bool FakeBold;
    static bool done;

    static readonly string[][] HeavyC =
    {
        new[] { "Segoe UI Black", "Regular" }, new[] { "Bahnschrift", "Bold" }, new[] { "Segoe UI", "Bold" },
        new[] { "Arial Black", "Regular" }, new[] { "Arial", "Bold" }, new[] { "Helvetica Neue", "Bold" }, new[] { "DejaVu Sans", "Bold" }
    };

    static readonly string[][] BodyC =
    {
        new[] { "Segoe UI", "Semibold" }, new[] { "Segoe UI", "Bold" }, new[] { "Bahnschrift", "SemiBold" },
        new[] { "Arial", "Bold" }, new[] { "Helvetica Neue", "Bold" }, new[] { "DejaVu Sans", "Bold" }
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { done = false; Body = null; Heavy = null; }

    public static void Init()
    {
        if (done && Body != null) return;
        done = true;
        Heavy = Pick(HeavyC);
        Body = Pick(BodyC);
        if (Body == null || Heavy == null)
        {
            TMP_FontAsset fb = null;
            try
            {
                var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (f != null) fb = TMP_FontAsset.CreateFontAsset(f);
            }
            catch (System.Exception) { }
            if (fb == null) fb = TMP_Settings.defaultFontAsset;
            if (Body == null) Body = fb;
            if (Heavy == null) Heavy = fb;
            FakeBold = true;
        }
    }

    static TMP_FontAsset Pick(string[][] list)
    {
        for (int i = 0; i < list.Length; i++)
        {
            var a = Create(list[i][0], list[i][1]);
            if (a != null && Valid(a)) return a;
        }
        return null;
    }

    static TMP_FontAsset Create(string family, string style)
    {
        try
        {
            var m = typeof(TMP_FontAsset).GetMethod("CreateFontAsset", new[] { typeof(string), typeof(string), typeof(int) });
            if (m == null) return null;
            return m.Invoke(null, new object[] { family, style, 90 }) as TMP_FontAsset;
        }
        catch (System.Exception) { return null; }
    }

    static bool Valid(TMP_FontAsset a)
    {
        try
        {
            foreach (char ch in "şğıİÖÜÇŞĞ") if (!a.HasCharacter(ch, false, true)) return false;
            return true;
        }
        catch (System.Exception) { return false; }
    }
}
