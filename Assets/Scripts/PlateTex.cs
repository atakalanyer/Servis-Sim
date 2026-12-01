using System.Collections.Generic;
using UnityEngine;

/// <summary>Türk plakası dokusu (kodla çizilir, yazı tipi gerekmez): beyaz zemin, siyah çerçeve, solda mavi "TR" şeridi.</summary>
public static class PlateTex
{
    const int W = 512, H = 112;
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<char, string[]> font = new Dictionary<char, string[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); }

    static void G(char c, params string[] rows) { font[c] = rows; }

    static PlateTex()
    {
        G('0', "01110", "10001", "10011", "10101", "11001", "10001", "01110");
        G('1', "00100", "01100", "00100", "00100", "00100", "00100", "01110");
        G('2', "01110", "10001", "00001", "00010", "00100", "01000", "11111");
        G('3', "11110", "00001", "00001", "01110", "00001", "00001", "11110");
        G('4', "00010", "00110", "01010", "10010", "11111", "00010", "00010");
        G('5', "11111", "10000", "11110", "00001", "00001", "10001", "01110");
        G('6', "00110", "01000", "10000", "11110", "10001", "10001", "01110");
        G('7', "11111", "00001", "00010", "00100", "01000", "01000", "01000");
        G('8', "01110", "10001", "10001", "01110", "10001", "10001", "01110");
        G('9', "01110", "10001", "10001", "01111", "00001", "00010", "01100");
        G('A', "01110", "10001", "10001", "11111", "10001", "10001", "10001");
        G('B', "11110", "10001", "10001", "11110", "10001", "10001", "11110");
        G('C', "01110", "10001", "10000", "10000", "10000", "10001", "01110");
        G('D', "11110", "10001", "10001", "10001", "10001", "10001", "11110");
        G('E', "11111", "10000", "10000", "11110", "10000", "10000", "11111");
        G('F', "11111", "10000", "10000", "11110", "10000", "10000", "10000");
        G('G', "01110", "10001", "10000", "10111", "10001", "10001", "01111");
        G('H', "10001", "10001", "10001", "11111", "10001", "10001", "10001");
        G('I', "01110", "00100", "00100", "00100", "00100", "00100", "01110");
        G('J', "00111", "00010", "00010", "00010", "00010", "10010", "01100");
        G('K', "10001", "10010", "10100", "11000", "10100", "10010", "10001");
        G('L', "10000", "10000", "10000", "10000", "10000", "10000", "11111");
        G('M', "10001", "11011", "10101", "10101", "10001", "10001", "10001");
        G('N', "10001", "11001", "10101", "10011", "10001", "10001", "10001");
        G('O', "01110", "10001", "10001", "10001", "10001", "10001", "01110");
        G('P', "11110", "10001", "10001", "11110", "10000", "10000", "10000");
        G('Q', "01110", "10001", "10001", "10001", "10101", "10010", "01101");
        G('R', "11110", "10001", "10001", "11110", "10100", "10010", "10001");
        G('S', "01111", "10000", "10000", "01110", "00001", "00001", "11110");
        G('T', "11111", "00100", "00100", "00100", "00100", "00100", "00100");
        G('U', "10001", "10001", "10001", "10001", "10001", "10001", "01110");
        G('V', "10001", "10001", "10001", "10001", "10001", "01010", "00100");
        G('W', "10001", "10001", "10001", "10101", "10101", "11011", "10001");
        G('X', "10001", "10001", "01010", "00100", "01010", "10001", "10001");
        G('Y', "10001", "10001", "01010", "00100", "00100", "00100", "00100");
        G('Z', "11111", "00001", "00010", "00100", "01000", "10000", "11111");
        G('-', "00000", "00000", "00000", "11111", "00000", "00000", "00000");
    }

    static char Norm(char c)
    {
        switch (c)
        {
            case 'İ': case 'ı': return 'I';
            case 'Ş': case 'ş': return 'S';
            case 'Ğ': case 'ğ': return 'G';
            case 'Ü': case 'ü': return 'U';
            case 'Ö': case 'ö': return 'O';
            case 'Ç': case 'ç': return 'C';
        }
        return char.ToUpperInvariant(c);
    }

    static void Block(Color32[] px, int x, int y, int w, int h, Color32 c)
    {
        for (int j = y; j < y + h; j++)
        {
            if (j < 0 || j >= H) continue;
            for (int i = x; i < x + w; i++) { if (i < 0 || i >= W) continue; px[j * W + i] = c; }
        }
    }

    static void Glyph(Color32[] px, char ch, int x, int top, int s, Color32 c)
    {
        string[] g;
        if (!font.TryGetValue(ch, out g)) return;
        for (int r = 0; r < 7; r++)
            for (int k = 0; k < 5; k++)
                if (g[r][k] == '1') Block(px, x + k * s, H - 1 - (top + r * s) - s + 1, s, s, c);   // Texture2D satırı alttan başlar
    }

    public static Texture2D Get(string text)
    {
        if (string.IsNullOrEmpty(text)) text = "-";
        Texture2D t;
        if (cache.TryGetValue(text, out t) && t != null) return t;
        if (cache.Count > 24) { foreach (var kv in cache) if (kv.Value != null) Object.Destroy(kv.Value); cache.Clear(); }
        t = Build(text);
        cache[text] = t;
        return t;
    }

    static Texture2D Build(string text)
    {
        var px = new Color32[W * H];
        var white = new Color32(246, 246, 240, 255);
        var black = new Color32(18, 18, 20, 255);
        var blue = new Color32(18, 52, 160, 255);
        for (int i = 0; i < px.Length; i++) px[i] = white;
        // çerçeve
        Block(px, 0, 0, W, 5, black); Block(px, 0, H - 5, W, 5, black);
        Block(px, 0, 0, 5, H, black); Block(px, W - 5, 0, 5, H, black);
        // köşeleri yuvarla (4 köşe, küçük kesik)
        for (int k = 0; k < 8; k++)
        {
            Block(px, 0, k, 8 - k, 1, new Color32(0, 0, 0, 0)); Block(px, W - (8 - k), k, 8 - k, 1, new Color32(0, 0, 0, 0));
            Block(px, 0, H - 1 - k, 8 - k, 1, new Color32(0, 0, 0, 0)); Block(px, W - (8 - k), H - 1 - k, 8 - k, 1, new Color32(0, 0, 0, 0));
        }
        // mavi TR şeridi
        Block(px, 5, 5, 66, H - 10, blue);
        var wc = new Color32(255, 255, 255, 255);
        // "TR": iki harf yan yana (s=4), şeridin alt kısmında
        Glyph(px, 'T', 11, 66, 4, wc);
        Glyph(px, 'R', 11 + 26, 66, 4, wc);
        // yıldız halkası (12 nokta) şeridin üstünde
        for (int i = 0; i < 12; i++)
        {
            float a = i / 12f * 6.2831853f;
            int cx = 38 + Mathf.RoundToInt(Mathf.Cos(a) * 15f), cy = H - 1 - 28 + Mathf.RoundToInt(Mathf.Sin(a) * 15f);
            Block(px, cx - 1, cy - 1, 3, 3, new Color32(255, 214, 0, 255));
        }
        // yazı
        string s2 = "";
        for (int i = 0; i < text.Length; i++) s2 += Norm(text[i]);
        int cols = 0;
        for (int i = 0; i < s2.Length; i++) cols += (s2[i] == ' ' ? 3 : 6);
        cols = Mathf.Max(1, cols - 1);
        int avail = W - 90 - 18;
        int sc = Mathf.Clamp(avail / cols, 3, 9);
        int tw = cols * sc;
        int x0 = 78 + (avail - tw) / 2;
        int top = (H - 7 * sc) / 2;
        int cx2 = x0;
        for (int i = 0; i < s2.Length; i++)
        {
            char ch = s2[i];
            if (ch == ' ') { cx2 += 3 * sc; continue; }
            Glyph(px, ch, cx2, top, sc, black);
            Glyph(px, ch, cx2 + 1, top, sc, black);   // hafif kalınlaştır
            cx2 += 6 * sc;
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
        tex.SetPixels32(px);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        tex.Apply(true);
        return tex;
    }
}
