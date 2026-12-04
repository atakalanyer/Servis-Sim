using System.Collections.Generic;
using UnityEngine;

/// <summary>Garaj katalogu: jant, cam filmi, far rengi, neon, stiker tasarımları ve performans fiyatları. Stiker dokuları koddan üretilir.</summary>
public static class Garage
{
    // ---- jant rengi (0 = aracın kendi jantı)
    public static readonly string[] RimNames = { "Orijinal", "Siyah", "Gümüş", "Krom", "Altın", "Kırmızı", "Mavi", "Bakır", "Beyaz", "Neon Yeşil" };
    public static readonly Color[] Rims =
    {
        Color.clear, new Color(0.05f, 0.05f, 0.06f), new Color(0.72f, 0.74f, 0.78f), new Color(0.92f, 0.94f, 0.98f), new Color(0.95f, 0.72f, 0.18f),
        new Color(0.8f, 0.08f, 0.08f), new Color(0.12f, 0.35f, 0.9f), new Color(0.72f, 0.4f, 0.22f), new Color(0.97f, 0.97f, 0.97f), new Color(0.2f, 1f, 0.35f)
    };
    public static readonly int[] RimPrices = { 0, 60, 80, 140, 200, 120, 120, 160, 60, 260 };

    // ---- cam filmi
    public static readonly string[] Tints = { "Orijinal", "Hafif Film", "Koyu Film", "Siyah Film" };
    public static readonly int[] TintPrices = { 0, 70, 140, 220 };
    public static readonly float[] TintDark = { 0f, 0.35f, 0.65f, 0.92f };

    // ---- far rengi
    public static readonly string[] Heads = { "Beyaz", "Buz Mavisi", "Sarı", "Yeşil", "Mor", "Kırmızı" };
    public static readonly Color[] HeadColors =
    {
        new Color(1f, 0.96f, 0.86f), new Color(0.65f, 0.85f, 1f), new Color(1f, 0.85f, 0.3f), new Color(0.5f, 1f, 0.55f), new Color(0.75f, 0.5f, 1f), new Color(1f, 0.3f, 0.3f)
    };
    public static readonly int[] HeadPrices = { 0, 90, 90, 140, 160, 180 };

    // ---- neon (araç altı aydınlatma)
    public static readonly string[] Neons = { "Kapalı", "Mavi", "Mor", "Kırmızı", "Yeşil", "Turkuaz", "Pembe", "Gökkuşağı" };
    public static readonly Color[] NeonColors =
    {
        Color.clear, new Color(0.2f, 0.45f, 1f), new Color(0.65f, 0.25f, 1f), new Color(1f, 0.15f, 0.15f), new Color(0.2f, 1f, 0.35f),
        new Color(0.1f, 0.95f, 0.95f), new Color(1f, 0.3f, 0.7f), Color.white
    };
    public static readonly int[] NeonPrices = { 0, 150, 150, 150, 150, 170, 170, 450 };

    // ---- stiker
    public static readonly string[] DecalNames = { "Yarış Şeridi", "Alev", "Yarış No 7", "Hız Çizgisi", "Damalı Bayrak", "Yıldırım", "Pençe İzi", "Köpekbalığı" };
    public static readonly int[] DecalPrices = { 90, 160, 120, 100, 120, 110, 130, 150 };
    public static readonly string[] DecalColorNames = { "Beyaz", "Siyah", "Sarı", "Kırmızı", "Mavi", "Yeşil", "Turuncu", "Pembe" };
    public static readonly Color[] DecalColors =
    {
        Color.white, new Color(0.06f, 0.06f, 0.08f), new Color(1f, 0.8f, 0.1f), new Color(0.9f, 0.1f, 0.1f),
        new Color(0.15f, 0.4f, 0.95f), new Color(0.15f, 0.75f, 0.3f), new Color(1f, 0.5f, 0.1f), new Color(1f, 0.45f, 0.75f)
    };

    public const int MaxDecals = 6;
    public static readonly string[] ZoneNames = { "Kaput", "Sol yan", "Sağ yan", "Arka" };

    // ---- korna: 0 = servisin kendi (ücretsiz) sesi, diğerleri Resources/Horns/<dosya> (.ogg). Yeni ses eklemek için dizilere bir satır ekle.
    public static readonly string[] HornNames = { "Klasik", "Arap Havalı", "Arap Kompakt", "Salyangoz Havalı", "Üçlü Havalı", "Baba Korna", "Okan Buruk", "Bosch Horn" };
    public static readonly string[] HornFiles = { null, "Horn_ArapHavali", "Horn_ArapKompakt", "Horn_Salyangoz", "Horn_UcluHavali", "Horn_BabaKorna", "Horn_OkanBuruk", "Horn_Bosch" };
    public static readonly string[] HornInfo =
    {
        "Servisin kendi sesi (ücretsiz)", "Güçlü, keskin havalı korna", "Kompakt tip arap kornası", "Tır tipi salyangoz korna", "Üç borulu ağır havalı korna", "Melodili baba kornası", "Okan Buruk korna müziği", "Bosch marka korna sesi"
    };
    public static readonly int[] HornPrices = { 0, 200, 250, 300, 400, 350, 450, 250 };
    /// <summary>Envanter anahtarı (GameData.items içinde saklanır).</summary>
    public static string HornKey(int i) { return i <= 0 || i >= HornFiles.Length ? "horn0" : "hn_" + HornFiles[i]; }

    /// <summary>Stikerin yapışacağı yüzeyin çerçevesi (araç yerel uzayı): konum, dışa bakan normal, yukarı ve sağ eksen.</summary>
    public static bool Frame(VehicleSpec sp, CarDims dm, bool factory, int zone, out Vector3 pos, out Vector3 n, out Vector3 up, out Vector3 right, out Vector2 limit)
    {
        pos = Vector3.zero; n = Vector3.up; up = Vector3.forward; right = Vector3.right; limit = new Vector2(0.4f, 0.4f);
        bool spec = factory && sp != null && sp.sidePos.sqrMagnitude > 0.01f;
        switch (zone)
        {
            case 0:
            {
                if (!(spec && sp.hoodPos.sqrMagnitude > 0.01f)) return false;
                float p = sp.hoodPitch * Mathf.Deg2Rad;
                pos = sp.hoodPos;
                n = new Vector3(0f, Mathf.Cos(p), Mathf.Sin(p));
                up = new Vector3(0f, -Mathf.Sin(p), Mathf.Cos(p));
                limit = new Vector2(0.4f, 0.4f);
                break;
            }
            case 3:
            {
                if (spec && sp.rearPos.sqrMagnitude > 0.01f) pos = sp.rearPos;
                else pos = new Vector3(0f, dm.lowY + dm.Height * 0.45f, dm.rear - 0.01f);
                n = Vector3.back; up = Vector3.up;
                limit = new Vector2(0.7f, 0.5f);
                break;
            }
            default:
            {
                float x, y, z;
                if (spec) { x = sp.sidePos.x; y = sp.sidePos.y; z = sp.sidePos.z; }
                else { x = dm.halfW * 0.82f; y = dm.lowY + dm.Height * 0.34f; z = dm.rear + (dm.front - dm.rear) * 0.28f; }
                bool left = zone == 1;
                pos = new Vector3(left ? -x : x, y, z);
                n = left ? Vector3.left : Vector3.right; up = Vector3.up;
                limit = new Vector2(1.3f, 0.5f);
                break;
            }
        }
        right = Vector3.Cross(up, -n).normalized;
        return true;
    }

    // ---- kaporta parçaları (bit maskesi) + LED rengi
    public static readonly string[] KitNames = { "Arka Spoiler", "Ön Lip", "Yan Etekler", "Kaput Girişi", "Çatı Bagajlığı", "Çatı LED Bar", "Ön LED Şerit" };
    public static readonly string[] KitIcons = { "speed", "arrow", "bus", "wheel", "pin", "bolt", "lights" };
    public static readonly int[] KitPrices = { 260, 180, 200, 220, 240, 320, 280 };
    public static readonly string[] LedNames = { "Beyaz", "Mavi", "Kırmızı", "Yeşil", "Turuncu", "Mor", "Turkuaz", "Gökkuşağı" };
    public static readonly Color[] LedColors =
    {
        new Color(1f, 1f, 1f), new Color(0.2f, 0.45f, 1f), new Color(1f, 0.1f, 0.1f), new Color(0.2f, 1f, 0.35f),
        new Color(1f, 0.55f, 0.1f), new Color(0.7f, 0.3f, 1f), new Color(0.1f, 0.95f, 0.95f), Color.white
    };
    public static string KitKey(int i) { return "kit" + i; }

    // ---- performans
    public static readonly string[] TuneNames = { "MOTOR", "FREN", "LASTİK" };
    public static readonly string[] TuneInfo = { "Daha güçlü ve hızlı", "Daha kısa fren mesafesi", "Daha iyi yol tutuş" };
    public static readonly int[] TunePrices = { 250, 600, 1200 };

    public static string RimKey(int i) { return "rim" + i; }
    public static string TintKey(int i) { return "tint" + i; }
    public static string HeadKey(int i) { return "head" + i; }
    public static string NeonKey(int i) { return "neon" + i; }
    public static string DecalKey(int i) { return "decal" + i; }

    // ------------------------------------------------------------------ stiker dokuları
    static readonly Texture2D[] texCache = new Texture2D[8];
    static readonly Sprite[] sprCache = new Sprite[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        for (int i = 0; i < texCache.Length; i++) { texCache[i] = null; sprCache[i] = null; }
    }

    static bool InPoly(float x, float y, float[] p)
    {
        bool inside = false;
        int n = p.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
            if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (yj - yi + 1e-6f) + xi)) inside = !inside;
        }
        return inside;
    }

    static float[] Star(float cx, float cy, float ro, float ri)
    {
        var p = new float[20];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = (i % 2 == 0) ? ro : ri;
            p[i * 2] = cx + Mathf.Cos(a) * r;
            p[i * 2 + 1] = cy + Mathf.Sin(a) * r;
        }
        return p;
    }

    static readonly float[] BoltP = { 0.15f, 0.95f, -0.55f, 0.05f, -0.1f, 0.05f, -0.3f, -0.95f, 0.55f, 0.1f, 0.1f, 0.1f };
    static readonly float[] SevenP = { -0.42f, 0.62f, 0.44f, 0.62f, 0.44f, 0.4f, 0.02f, -0.62f, -0.24f, -0.62f, 0.2f, 0.34f, -0.42f, 0.34f };

    static bool Flame(float x, float y)
    {
        // üç dil: sol küçük, orta büyük, sağ orta; her biri tabandan uca incelir ve hafif kıvrılır
        float[] cx = { -0.55f, 0f, 0.55f };
        float[] top = { 0.55f, 0.95f, 0.7f };
        for (int i = 0; i < 3; i++)
        {
            float t = (y + 0.95f) / (top[i] + 0.95f);
            if (t < 0f || t > 1f) continue;
            float w = 0.3f * Mathf.Pow(1f - t, 0.85f) + 0.012f;
            float off = (i == 1 ? 0.12f : (i == 0 ? -0.1f : 0.1f)) * Mathf.Sin(t * 3.4f) * t;
            if (Mathf.Abs(x - cx[i] - off) < w) return true;
        }
        return false;
    }

    static bool Shape(int id, float x, float y)
    {
        switch (id)
        {
            case 0:   // yarış şeridi: geniş orta + iki ince
            {
                float ax = Mathf.Abs(x);
                return Mathf.Abs(y) < 0.97f && (ax < 0.2f || (ax > 0.33f && ax < 0.43f));
            }
            case 1: return Flame(x, y);
            case 2:   // yarış numarası yuvarlağı: dolu daire, içinde "7" oyuk
                return x * x + y * y < 0.9f * 0.9f && !InPoly(x, y, SevenP);
            case 3:   // hız çizgileri
            {
                float[] yy = { -0.5f, 0f, 0.5f };
                float[] x0 = { -0.55f, -0.95f, -0.35f };
                for (int i = 0; i < 3; i++)
                {
                    if (x < x0[i] || x > 0.95f) continue;
                    float k = (x - x0[i]) / (0.95f - x0[i]);
                    if (Mathf.Abs(y - yy[i]) < 0.015f + 0.085f * k) return true;
                }
                return false;
            }
            case 4:   // damalı bayrak
            {
                if (Mathf.Abs(x) > 0.9f || Mathf.Abs(y) > 0.7f) return false;
                int i = Mathf.FloorToInt((x + 0.9f) / 0.3f), j = Mathf.FloorToInt((y + 0.7f) / 0.2333f);
                return ((i + j) & 1) == 0;
            }
            case 5: return InPoly(x, y, BoltP);
            case 6:   // pençe izi: üç eğik yırtık
            {
                for (int j = 0; j < 3; j++)
                {
                    float x0 = -0.5f + 0.5f * j;
                    float[] tri = { x0 + 0.08f, 0.95f, x0 + 0.34f, 0.95f, x0 - 0.18f, -0.95f };
                    if (InPoly(x, y, tri)) return true;
                }
                return false;
            }
            default:  // köpekbalığı dişleri
            {
                if (y > 0.42f && y < 0.6f && Mathf.Abs(x) < 0.97f) return true;
                for (int i = 0; i < 5; i++)
                {
                    float cx = -0.8f + 0.4f * i;
                    if (y <= 0.42f && y > -0.55f && Mathf.Abs(x - cx) < 0.19f * (y + 0.55f) / 0.97f) return true;
                }
                return false;
            }
        }
    }

    static float Sq(float x, float y) { return x * x + y * y; }

    public static Texture2D DecalTexture(int id)
    {
        id = Mathf.Clamp(id, 0, texCache.Length - 1);
        if (texCache[id] != null) return texCache[id];
        const int N = 128;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        t.name = "Decal" + id;
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        var px = new Color32[N * N];
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                // 2x2 aşırı örnekleme: kenarlar pürüzsüz
                int hit = 0;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        float x = ((i + 0.25f + sx * 0.5f) / N) * 2f - 1f;
                        float y = ((j + 0.25f + sy * 0.5f) / N) * 2f - 1f;
                        if (Shape(id, x, y)) hit++;
                    }
                px[j * N + i] = new Color32(255, 255, 255, (byte)(hit * 63));
            }
        t.SetPixels32(px);
        t.Apply(false, false);
        texCache[id] = t;
        return t;
    }

    /// <summary>Menü kartları için küçük resim (beyaz şekil).</summary>
    public static Sprite DecalSprite(int id)
    {
        id = Mathf.Clamp(id, 0, sprCache.Length - 1);
        if (sprCache[id] != null) return sprCache[id];
        var t = DecalTexture(id);
        sprCache[id] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        return sprCache[id];
    }
}
