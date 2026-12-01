using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC trafiğinin yol ağı (yönlü olmayan kenarlardan oluşan graf; her kenar iki yönde sürülür, sağdan trafik).
/// Kaynaklar:
///  * tüm level rotaları (LevelData.routePath) — yol merkez çizgisi üzerindeki noktalar,
///  * sahnedeki <see cref="TrafficRoute"/> bileşenleri (elle çizilen ek rotalar).
/// Kesişen / T birleşen kenarlar otomatik bölünür, böylece kavşaklar oluşur. Kısa çıkmaz sokaklar ve ana ağa
/// bağlı olmayan parçalar silinir.
/// </summary>
public class TrafficGraph
{
    public class Node
    {
        public Vector3 pos;
        public readonly List<int> nbr = new List<int>();
        public bool signal;          // 3+ yollu kavşak: dönüşümlü yeşil ışık uygulanır
    }

    public readonly List<Node> nodes = new List<Node>();
    public float totalLength;
    public bool Valid { get { return nodes.Count >= 4 && totalLength > 100f; } }

    struct Seg { public Vector3 a, b; }

    readonly List<Seg> segs = new List<Seg>();
    readonly Dictionary<long, int> lookup = new Dictionary<long, int>();
    float snap = 0.5f;

    // ------------------------------------------------------------------ giriş
    public void AddPolyline(IList<Vector3> pts)
    {
        if (pts == null) return;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector3 a = Flat(pts[i - 1]), b = Flat(pts[i]);
            if ((b - a).sqrMagnitude < 0.04f) continue;
            segs.Add(new Seg { a = a, b = b });
        }
    }

    static Vector3 Flat(Vector3 v) { return v; }

    /// <summary>Elle çizilen rota: uç noktaları joinRadius içindeki mevcut yola otomatik bağlanır.</summary>
    public void AddPolylineSnapped(IList<Vector3> pts, float joinRadius)
    {
        if (pts == null || pts.Count < 2) return;
        var list = new List<Vector3>(pts);
        Vector3 s;
        if (NearestOnSegments(list[0], joinRadius, out s)) list.Insert(0, s);
        if (NearestOnSegments(list[list.Count - 1], joinRadius, out s)) list.Add(s);
        AddPolyline(list);
    }

    bool NearestOnSegments(Vector3 p, float radius, out Vector3 best)
    {
        best = p;
        float bd = radius;
        bool found = false;
        for (int i = 0; i < segs.Count; i++)
        {
            Vector3 a = segs[i].a, ab = segs[i].b - a;
            ab.y = 0f;
            float l2 = ab.sqrMagnitude;
            if (l2 < 0.01f) continue;
            Vector3 ap = p - a; ap.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / l2);
            Vector3 q = a + (segs[i].b - a) * t;
            float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
            if (d < bd) { bd = d; best = q; found = true; }
        }
        return found && bd > 0.3f;
    }

    // ------------------------------------------------------------------ kurulum
    public static TrafficGraph Build(IEnumerable<IList<Vector3>> paths, TrafficSettings st)
    {
        var g = new TrafficGraph();
        foreach (var p in paths) g.AddPolyline(p);
        var routes = Object.FindObjectsByType<TrafficRoute>(FindObjectsSortMode.None);
        for (int i = 0; i < routes.Length; i++)
            if (routes[i] != null && routes[i].isActiveAndEnabled) routes[i].Collect(g);
        g.Finish(st != null ? st.minSpurLength : 150f);
        return g;
    }

    void Finish(float minSpur)
    {
        SplitAtIntersections();
        BuildNodes();
        Prune(minSpur);
        KeepLargestComponent();
        for (int i = 0; i < nodes.Count; i++) nodes[i].signal = nodes[i].nbr.Count >= 3;
        totalLength = 0f;
        for (int i = 0; i < nodes.Count; i++)
            for (int k = 0; k < nodes[i].nbr.Count; k++)
                if (nodes[i].nbr[k] > i) totalLength += (nodes[nodes[i].nbr[k]].pos - nodes[i].pos).magnitude;
    }

    long Key(Vector3 p)
    {
        long x = Mathf.RoundToInt(p.x / snap), z = Mathf.RoundToInt(p.z / snap);
        return (x << 32) ^ (z & 0xffffffffL);
    }

    int NodeAt(Vector3 p)
    {
        // komşu hücreleri de tara: yuvarlama sınırında ayrı düğüm oluşmasın
        int cx = Mathf.RoundToInt(p.x / snap), cz = Mathf.RoundToInt(p.z / snap);
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
            {
                long k = ((long)(cx + dx) << 32) ^ ((long)(cz + dz) & 0xffffffffL);
                int id;
                if (lookup.TryGetValue(k, out id) && (nodes[id].pos - p).sqrMagnitude < snap * snap * 1.5f) return id;
            }
        var n = new Node { pos = p };
        nodes.Add(n);
        lookup[Key(p)] = nodes.Count - 1;
        return nodes.Count - 1;
    }

    void Link(int a, int b)
    {
        if (a == b) return;
        if (!nodes[a].nbr.Contains(b)) nodes[a].nbr.Add(b);
        if (!nodes[b].nbr.Contains(a)) nodes[b].nbr.Add(a);
    }

    // Segmentleri (eksen hizalı olmak zorunda değil) kesişimlerde böler
    void SplitAtIntersections()
    {
        // 1) tekrar eden / ters yönlü aynı segmentleri at
        var seen = new HashSet<string>();
        var uniq = new List<Seg>();
        for (int i = 0; i < segs.Count; i++)
        {
            string k1 = Key(segs[i].a) + ":" + Key(segs[i].b), k2 = Key(segs[i].b) + ":" + Key(segs[i].a);
            if (seen.Contains(k1) || seen.Contains(k2)) continue;
            seen.Add(k1);
            uniq.Add(segs[i]);
        }

        int n = uniq.Count;
        var cuts = new List<float>[n];
        for (int i = 0; i < n; i++) cuts[i] = new List<float>();

        for (int i = 0; i < n; i++)
        {
            Vector2 a = new Vector2(uniq[i].a.x, uniq[i].a.z), b = new Vector2(uniq[i].b.x, uniq[i].b.z);
            Vector2 ab = b - a;
            float lab = ab.magnitude;
            for (int j = i + 1; j < n; j++)
            {
                Vector2 c = new Vector2(uniq[j].a.x, uniq[j].a.z), d = new Vector2(uniq[j].b.x, uniq[j].b.z);
                Vector2 cd = d - c;
                float lcd = cd.magnitude;
                // hızlı AABB elemesi
                if (Mathf.Max(a.x, b.x) + 1f < Mathf.Min(c.x, d.x) || Mathf.Max(c.x, d.x) + 1f < Mathf.Min(a.x, b.x)) continue;
                if (Mathf.Max(a.y, b.y) + 1f < Mathf.Min(c.y, d.y) || Mathf.Max(c.y, d.y) + 1f < Mathf.Min(a.y, b.y)) continue;
                float den = ab.x * cd.y - ab.y * cd.x;
                if (Mathf.Abs(den) > 2e-3f * lab * lcd)     // paralel değil (sin açı > 0.002)
                {
                    float t = ((c.x - a.x) * cd.y - (c.y - a.y) * cd.x) / den;
                    float u = ((c.x - a.x) * ab.y - (c.y - a.y) * ab.x) / den;
                    float et = 0.6f / lab, eu = 0.6f / lcd;       // 0.6 m: uç noktaya yakın kesişim zaten düğümdür
                    if (t > -et && t < 1f + et && u > -eu && u < 1f + eu)
                    {
                        if (t > et && t < 1f - et) cuts[i].Add(Mathf.Clamp01(t));
                        if (u > eu && u < 1f - eu) cuts[j].Add(Mathf.Clamp01(u));
                    }
                }
                else
                {
                    // paralel: başka segmentin uç noktası bu segmentin ortasına düşüyorsa bölme noktası
                    AddEndpointCut(cuts[i], a, ab, lab, c);
                    AddEndpointCut(cuts[i], a, ab, lab, d);
                    AddEndpointCut(cuts[j], c, cd, lcd, a);
                    AddEndpointCut(cuts[j], c, cd, lcd, b);
                }
            }
        }

        // 2) T birleşimi: bir segmentin uç noktası diğerinin içinde (kesişim hesabında et ile yakalandı); yine de emniyet için
        segs.Clear();
        for (int i = 0; i < n; i++)
        {
            var c = cuts[i];
            c.Sort();
            Vector3 prev = uniq[i].a;
            Vector3 ab = uniq[i].b - uniq[i].a;
            float last = 0f;
            for (int k = 0; k < c.Count; k++)
            {
                if (c[k] - last < 1e-4f) continue;
                Vector3 p = uniq[i].a + ab * c[k];
                segs.Add(new Seg { a = prev, b = p });
                prev = p;
                last = c[k];
            }
            segs.Add(new Seg { a = prev, b = uniq[i].b });
        }
    }

    static void AddEndpointCut(List<float> cuts, Vector2 a, Vector2 ab, float lab, Vector2 p)
    {
        Vector2 ap = p - a;
        float t = Vector2.Dot(ap, ab) / (lab * lab);
        if (t <= 0.6f / lab || t >= 1f - 0.6f / lab) return;
        Vector2 proj = a + ab * t;
        if ((proj - p).sqrMagnitude < 0.36f) cuts.Add(t);
    }

    void BuildNodes()
    {
        nodes.Clear();
        lookup.Clear();
        for (int i = 0; i < segs.Count; i++)
        {
            int a = NodeAt(segs[i].a), b = NodeAt(segs[i].b);
            Link(a, b);
        }
    }

    // Kısa çıkmaz uçları (yaprak zincirleri) siler
    void Prune(float minSpur)
    {
        bool changed = true;
        int guard = 0;
        while (changed && guard++ < 8)
        {
            changed = false;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].nbr.Count != 1) continue;
                // yaprak -> kavşağa / uzun yola kadar zinciri izle
                var chain = new List<int> { i };
                int prev = i, cur = nodes[i].nbr[0];
                float len = (nodes[cur].pos - nodes[i].pos).magnitude;
                while (nodes[cur].nbr.Count == 2 && len < minSpur)
                {
                    chain.Add(cur);
                    int nx = nodes[cur].nbr[0] == prev ? nodes[cur].nbr[1] : nodes[cur].nbr[0];
                    len += (nodes[nx].pos - nodes[cur].pos).magnitude;
                    prev = cur; cur = nx;
                }
                if (len >= minSpur || nodes[cur].nbr.Count < 3) continue;   // uzun yol ya da ağın kendisi: dokunma
                for (int k = 0; k < chain.Count; k++)
                {
                    var nb = new List<int>(nodes[chain[k]].nbr);
                    for (int m = 0; m < nb.Count; m++) nodes[nb[m]].nbr.Remove(chain[k]);
                    nodes[chain[k]].nbr.Clear();
                }
                changed = true;
            }
        }
    }

    void KeepLargestComponent()
    {
        int n = nodes.Count;
        var comp = new int[n];
        for (int i = 0; i < n; i++) comp[i] = -1;
        int best = -1, bestSize = 0, id = 0;
        var stack = new Stack<int>();
        for (int i = 0; i < n; i++)
        {
            if (comp[i] >= 0 || nodes[i].nbr.Count == 0) continue;
            int size = 0;
            stack.Push(i); comp[i] = id;
            while (stack.Count > 0)
            {
                int u = stack.Pop(); size++;
                for (int k = 0; k < nodes[u].nbr.Count; k++)
                {
                    int v = nodes[u].nbr[k];
                    if (comp[v] < 0) { comp[v] = id; stack.Push(v); }
                }
            }
            if (size > bestSize) { bestSize = size; best = id; }
            id++;
        }
        // yeniden indeksle
        var map = new int[n];
        var keep = new List<Node>();
        for (int i = 0; i < n; i++)
        {
            if (comp[i] == best && best >= 0) { map[i] = keep.Count; keep.Add(nodes[i]); }
            else map[i] = -1;
        }
        for (int i = 0; i < keep.Count; i++)
            for (int k = 0; k < keep[i].nbr.Count; k++) keep[i].nbr[k] = map[keep[i].nbr[k]];
        nodes.Clear();
        nodes.AddRange(keep);
    }

    // ------------------------------------------------------------------ sorgular
    /// <summary>Rastgele (uzunlukla orantılı) bir kenar noktası. a→b yönü ve [0..1] konum döner.</summary>
    public bool RandomEdge(System.Random rng, out int a, out int b, out float t)
    {
        a = b = -1; t = 0f;
        if (nodes.Count == 0) return false;
        float pick = (float)rng.NextDouble() * totalLength * 2f;     // iki yön
        for (int i = 0; i < nodes.Count; i++)
        {
            for (int k = 0; k < nodes[i].nbr.Count; k++)
            {
                int j = nodes[i].nbr[k];
                float l = (nodes[j].pos - nodes[i].pos).magnitude;
                pick -= l;
                if (pick <= 0f) { a = i; b = j; t = (float)rng.NextDouble(); return true; }
            }
        }
        a = 0; b = nodes[0].nbr.Count > 0 ? nodes[0].nbr[0] : 0; t = 0.5f;
        return nodes[0].nbr.Count > 0;
    }

    /// <summary>Konuma en yakın kenarı bulur (a→b, [0..1]). Yön hint'e göre seçilir.</summary>
    public bool NearestEdge(Vector3 p, Vector3 headingHint, out int a, out int b, out float t, out float dist)
    {
        a = b = -1; t = 0f; dist = float.MaxValue;
        float bestScore = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
        {
            for (int k = 0; k < nodes[i].nbr.Count; k++)
            {
                int j = nodes[i].nbr[k];
                Vector3 A = nodes[i].pos, B = nodes[j].pos;
                Vector3 ab = B - A; ab.y = 0f;
                float l2 = ab.sqrMagnitude;
                if (l2 < 0.01f) continue;
                Vector3 ap = p - A; ap.y = 0f;
                float tt = Mathf.Clamp01(Vector3.Dot(ap, ab) / l2);
                Vector3 q = A + ab * tt;
                float d = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                float align = headingHint.sqrMagnitude > 0.01f ? Vector3.Dot(ab.normalized, headingHint.normalized) : 1f;
                float score = d + (align < 0f ? 1000f : 0f);
                if (score < bestScore) { bestScore = score; a = i; b = j; t = tt; dist = d; }
            }
        }
        return a >= 0;
    }
}
