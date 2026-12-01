using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Haritadaki yolları çalışma anında tarar ve bir yol ağı (graf) çıkarır.
/// Mantık: 5 metrelik bir ızgara üzerinde yukarıdan aşağı ışın atılır; ışın "Street / Yol" isimli bir
/// zemine çarpıyor ve üstünde engel yoksa o nokta sürülebilir yoldur. Komşu noktalar birbirine bağlanır.
/// Böylece duraklar HER ZAMAN servisin gerçekten ulaşabileceği yollara konur.
/// </summary>
public class RoadGraph
{
    public bool Valid;
    public float Step = 5f;
    public float MinX, MinZ, Span;          // minimap için kare alan
    public int W, H;
    public int Count;
    public Vector3[] P;
    public int[] GX, GY;
    public byte[] Link;
    public int[] Comp;
    public float[] Margin;
    public int MainComp = -1, MainCount;
    public int[] Cell;

    static readonly int[] Dx = { 1, 1, 0, -1, -1, -1, 0, 1 };
    static readonly int[] Dy = { 0, 1, 1, 1, 0, -1, -1, -1 };

    Transform player;
    readonly Dictionary<Collider, bool> roadCache = new Dictionary<Collider, bool>();
    readonly Dictionary<Collider, bool> sideCache = new Dictionary<Collider, bool>();
    readonly RaycastHit[] hits = new RaycastHit[24];
    readonly Collider[] overlaps = new Collider[24];

    // ------------------------------------------------------------------ isim kontrolleri
    static bool NameHas(string n, string k) { return n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0; }

    static bool IsSideName(string n)
    {
        return NameHas(n, "sidewalk") || NameHas(n, "sideway") || NameHas(n, "walkway") || NameHas(n, "pavement") || NameHas(n, "kaldirim") || NameHas(n, "kaldırım");
    }

    static bool IsRoadName(string n)
    {
        if (IsSideName(n)) return false;
        return NameHas(n, "street") || NameHas(n, "yol") || NameHas(n, "road") || NameHas(n, "asphalt") || NameHas(n, "asfalt");
    }

    static bool ChainMatches(Transform t, bool road)
    {
        int depth = 0;
        while (t != null && depth < 3)
        {
            if (road ? IsRoadName(t.name) : IsSideName(t.name)) return true;
            if (!road && IsRoadName(t.name)) return false;
            t = t.parent;
            depth++;
        }
        return false;
    }

    bool IsRoad(Collider c)
    {
        if (c == null) return false;
        Collider id = c;
        bool v;
        if (roadCache.TryGetValue(id, out v)) return v;
        v = ChainMatches(c.transform, true);
        roadCache[id] = v;
        return v;
    }

    bool IsSide(Collider c)
    {
        if (c == null) return false;
        Collider id = c;
        bool v;
        if (sideCache.TryGetValue(id, out v)) return v;
        v = ChainMatches(c.transform, false);
        sideCache[id] = v;
        return v;
    }

    bool IsPlayer(Collider c)
    {
        if (player == null || c == null) return false;
        return c.transform == player || c.transform.IsChildOf(player);
    }

    // ------------------------------------------------------------------ kurulum
    public bool Build(Transform playerTr)
    {
        player = playerTr;
        Valid = false;
        roadCache.Clear();
        sideCache.Clear();

        var rs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        bool hasRoad = false, hasAll = false;
        Bounds road = new Bounds(), all = new Bounds();
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (player != null && r.transform.IsChildOf(player)) continue;
            if (!hasAll) { all = r.bounds; hasAll = true; } else all.Encapsulate(r.bounds);
            if (ChainMatches(r.transform, true))
            {
                if (!hasRoad) { road = r.bounds; hasRoad = true; } else road.Encapsulate(r.bounds);
            }
        }
        if (!hasRoad || !hasAll)
        {
            Debug.LogWarning("RoadGraph: 'Street' / 'Yol' isimli yol nesnesi bulunamadı. Duraklar tahmini konulacak.");
            return false;
        }

        float margin = 10f;
        float minX = road.min.x - margin, minZ = road.min.z - margin;
        float sx = road.size.x + margin * 2f, sz = road.size.z + margin * 2f;
        Step = Mathf.Max(5f, Mathf.Max(sx, sz) / 320f);   // en fazla ~320x320 hücre
        W = Mathf.CeilToInt(sx / Step) + 1;
        H = Mathf.CeilToInt(sz / Step) + 1;
        MinX = minX;
        MinZ = minZ;
        Span = Mathf.Max(W, H) * Step;

        Cell = new int[W * H];
        for (int i = 0; i < Cell.Length; i++) Cell[i] = -1;
        var pts = new List<Vector3>(4096);
        var gxs = new List<int>(4096);
        var gys = new List<int>(4096);

        float top = all.max.y + 20f;
        float depth = (top - all.min.y) + 60f;

        for (int gy = 0; gy < H; gy++)
        {
            for (int gx = 0; gx < W; gx++)
            {
                float x = minX + gx * Step, z = minZ + gy * Step;
                Vector3 p;
                if (!Sample(x, z, top, depth, out p)) continue;
                if (Blocked(p)) continue;
                Cell[gy * W + gx] = pts.Count;
                pts.Add(p);
                gxs.Add(gx);
                gys.Add(gy);
            }
        }

        Count = pts.Count;
        if (Count < 30)
        {
            Debug.LogWarning("RoadGraph: çok az yol noktası bulundu (" + Count + ").");
            return false;
        }
        P = pts.ToArray();
        GX = gxs.ToArray();
        GY = gys.ToArray();
        Link = new byte[Count];
        Margin = new float[Count];

        // bağlantılar
        for (int i = 0; i < Count; i++)
        {
            for (int d = 0; d < 4; d++)
            {
                int nx = GX[i] + Dx[d], ny = GY[i] + Dy[d];
                int j = CellAt(nx, ny);
                if (j < 0) continue;
                if (Mathf.Abs(P[i].y - P[j].y) > 0.9f) continue;
                if ((d & 1) == 1)
                {
                    // çapraz: iki yan hücre de yol olmalı (köşe kesme yok)
                    if (CellAt(GX[i] + Dx[d], GY[i]) < 0 || CellAt(GX[i], GY[i] + Dy[d]) < 0) continue;
                }
                if (!Clear(P[i], P[j])) continue;
                Link[i] |= (byte)(1 << d);
                Link[j] |= (byte)(1 << ((d + 4) & 7));
            }
        }

        // yol genişliği / merkezlilik ölçüsü
        const int R = 3;
        for (int i = 0; i < Count; i++)
        {
            int c = 0;
            for (int oy = -R; oy <= R; oy++)
                for (int ox = -R; ox <= R; ox++)
                    if (CellAt(GX[i] + ox, GY[i] + oy) >= 0) c++;
            Margin[i] = c / (float)((2 * R + 1) * (2 * R + 1));
        }

        // bağlı bileşenler
        Comp = new int[Count];
        for (int i = 0; i < Count; i++) Comp[i] = -1;
        int comps = 0;
        var stack = new Stack<int>();
        var sizes = new List<int>();
        for (int i = 0; i < Count; i++)
        {
            if (Comp[i] >= 0) continue;
            int size = 0;
            Comp[i] = comps;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int a = stack.Pop();
                size++;
                for (int d = 0; d < 8; d++)
                {
                    if ((Link[a] & (1 << d)) == 0) continue;
                    int b = CellAt(GX[a] + Dx[d], GY[a] + Dy[d]);
                    if (b >= 0 && Comp[b] < 0) { Comp[b] = comps; stack.Push(b); }
                }
            }
            sizes.Add(size);
            comps++;
        }
        MainComp = 0;
        MainCount = sizes[0];
        for (int i = 1; i < sizes.Count; i++) if (sizes[i] > MainCount) { MainCount = sizes[i]; MainComp = i; }

        Valid = MainCount >= 30;
        Debug.Log("RoadGraph: " + Count + " yol noktası, " + comps + " parça, ana ağ " + MainCount + " nokta, adım " + Step.ToString("0.0") + " m.");
        return Valid;
    }

    /// <summary>
    /// Yol collider'ı olmayan haritalar için (Görev şehri): yol ağını level rotalarının (yol merkez çizgisi) noktalarından kurar.
    /// Çizgiler 5 m ızgaraya işlenir; komşu hücreler birbirine bağlanır. Duraklar ve yön oku böylece çalışır.
    /// </summary>
    public bool BuildFromPaths(List<List<Vector3>> paths)
    {
        Valid = false;
        if (paths == null || paths.Count == 0) return false;
        bool has = false;
        float minX = 0f, maxX = 0f, minZ = 0f, maxZ = 0f;
        for (int a = 0; a < paths.Count; a++)
        {
            var p = paths[a];
            if (p == null) continue;
            for (int i = 0; i < p.Count; i++)
            {
                if (float.IsNaN(p[i].x) || float.IsNaN(p[i].z)) continue;
                if (!has) { minX = maxX = p[i].x; minZ = maxZ = p[i].z; has = true; }
                else { minX = Mathf.Min(minX, p[i].x); maxX = Mathf.Max(maxX, p[i].x); minZ = Mathf.Min(minZ, p[i].z); maxZ = Mathf.Max(maxZ, p[i].z); }
            }
        }
        if (!has) return false;
        float margin = 20f;
        MinX = minX - margin; MinZ = minZ - margin;
        float sx = maxX - minX + margin * 2f, sz = maxZ - minZ + margin * 2f;
        Step = Mathf.Max(5f, Mathf.Max(sx, sz) / 400f);
        W = Mathf.CeilToInt(sx / Step) + 1;
        H = Mathf.CeilToInt(sz / Step) + 1;
        Span = Mathf.Max(W, H) * Step;
        Cell = new int[W * H];
        for (int i = 0; i < Cell.Length; i++) Cell[i] = -1;
        var pts = new List<Vector3>(4096);
        var gxs = new List<int>(4096);
        var gys = new List<int>(4096);
        for (int a = 0; a < paths.Count; a++)
        {
            var p = paths[a];
            if (p == null || p.Count == 0) continue;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 v0 = p[i];
                Vector3 v1 = i + 1 < p.Count ? p[i + 1] : p[i];
                float len = new Vector2(v1.x - v0.x, v1.z - v0.z).magnitude;
                int n = Mathf.Max(1, Mathf.CeilToInt(len / (Step * 0.5f)));
                if (i + 1 >= p.Count) n = 1;
                for (int k = 0; k < n; k++)
                {
                    Vector3 q = Vector3.Lerp(v0, v1, k / (float)n);
                    int gx = Mathf.RoundToInt((q.x - MinX) / Step), gy = Mathf.RoundToInt((q.z - MinZ) / Step);
                    if (gx < 0 || gy < 0 || gx >= W || gy >= H) continue;
                    if (Cell[gy * W + gx] >= 0) continue;
                    Cell[gy * W + gx] = pts.Count;
                    pts.Add(q);
                    gxs.Add(gx);
                    gys.Add(gy);
                }
            }
        }
        Count = pts.Count;
        if (Count < 30) return false;
        P = pts.ToArray();
        GX = gxs.ToArray();
        GY = gys.ToArray();
        Link = new byte[Count];
        Margin = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            Margin[i] = 1f;
            for (int d = 0; d < 4; d++)
            {
                int j = CellAt(GX[i] + Dx[d], GY[i] + Dy[d]);
                if (j < 0) continue;
                if (Mathf.Abs(P[i].y - P[j].y) > 1.5f) continue;
                Link[i] |= (byte)(1 << d);
                Link[j] |= (byte)(1 << ((d + 4) & 7));
            }
        }
        ComputeComponents();
        Valid = MainCount >= 30;
        Debug.Log("RoadGraph (rotalardan): " + Count + " yol noktası, ana ağ " + MainCount + " nokta, adım " + Step.ToString("0.0") + " m.");
        return Valid;
    }

    void ComputeComponents()
    {
        Comp = new int[Count];
        for (int i = 0; i < Count; i++) Comp[i] = -1;
        int comps = 0;
        var stack = new Stack<int>();
        var sizes = new List<int>();
        for (int i = 0; i < Count; i++)
        {
            if (Comp[i] >= 0) continue;
            int size = 0;
            Comp[i] = comps;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int a = stack.Pop();
                size++;
                for (int d = 0; d < 8; d++)
                {
                    if ((Link[a] & (1 << d)) == 0) continue;
                    int b = CellAt(GX[a] + Dx[d], GY[a] + Dy[d]);
                    if (b >= 0 && Comp[b] < 0) { Comp[b] = comps; stack.Push(b); }
                }
            }
            sizes.Add(size);
            comps++;
        }
        MainComp = 0;
        MainCount = sizes[0];
        for (int i = 1; i < sizes.Count; i++) if (sizes[i] > MainCount) { MainCount = sizes[i]; MainComp = i; }
    }

    bool Sample(float x, float z, float top, float depth, out Vector3 point)
    {
        point = Vector3.zero;
        int n = Physics.RaycastNonAlloc(new Vector3(x, top, z), Vector3.down, hits, depth, ~0, QueryTriggerInteraction.Ignore);
        float bestTop = float.MaxValue, bestRoad = float.MaxValue;
        int ti = -1, ri = -1;
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            if (IsPlayer(h.collider)) continue;
            if (h.distance < bestTop) { bestTop = h.distance; ti = i; }
            if (IsRoad(h.collider) && h.normal.y > 0.8f && h.distance < bestRoad) { bestRoad = h.distance; ri = i; }
        }
        if (ti < 0 || ri < 0) return false;
        // en üstteki şey yol değilse: yolun hemen üstünde ince bir zemin / çim olabilir
        if (ti != ri)
        {
            float diff = hits[ri].distance - hits[ti].distance;
            if (diff > 0.6f) return false;
        }
        point = hits[ri].point;
        return true;
    }

    bool Blocked(Vector3 p)
    {
        int n = Physics.OverlapBoxNonAlloc(p + Vector3.up * 1.7f, new Vector3(1.4f, 0.9f, 1.4f), overlaps, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = overlaps[i];
            if (IsPlayer(c) || IsRoad(c) || IsSide(c)) continue;
            return true;
        }
        return false;
    }

    bool Clear(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) return true;
        int n = Physics.RaycastNonAlloc(a + Vector3.up * 1.2f, d / len, hits, len, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (IsPlayer(c) || IsRoad(c) || IsSide(c)) continue;
            return false;
        }
        return true;
    }

    // ------------------------------------------------------------------ sorgular
    public int CellAt(int gx, int gy)
    {
        if (gx < 0 || gy < 0 || gx >= W || gy >= H) return -1;
        return Cell[gy * W + gx];
    }

    public bool InMain(int i) { return i >= 0 && i < Count && Comp[i] == MainComp; }

    /// <summary>Verilen konuma en yakın (ana ağdaki) yol noktası. Bulamazsa -1.</summary>
    public int Nearest(Vector3 p, bool mainOnly = true)
    {
        if (!Valid) return -1;
        int gx = Mathf.RoundToInt((p.x - MinX) / Step), gy = Mathf.RoundToInt((p.z - MinZ) / Step);
        int best = -1;
        float bd = float.MaxValue;
        int maxR = Mathf.Max(W, H);
        for (int r = 0; r <= maxR; r++)
        {
            for (int oy = -r; oy <= r; oy++)
            {
                for (int ox = -r; ox <= r; ox++)
                {
                    if (Mathf.Max(Mathf.Abs(ox), Mathf.Abs(oy)) != r) continue;
                    int j = CellAt(gx + ox, gy + oy);
                    if (j < 0) continue;
                    if (mainOnly && Comp[j] != MainComp) continue;
                    float dx = P[j].x - p.x, dz = P[j].z - p.z;
                    float d = dx * dx + dz * dz;
                    if (d < bd) { bd = d; best = j; }
                }
            }
            // halka içinde bulunduysa bir halka daha bakıp bitir
            if (best >= 0 && r >= Mathf.CeilToInt(Mathf.Sqrt(bd) / Step) + 1) break;
        }
        return best;
    }

    public int Neighbor(int i, int dir)
    {
        if ((Link[i] & (1 << dir)) == 0) return -1;
        return CellAt(GX[i] + Dx[dir], GY[i] + Dy[dir]);
    }

    /// <summary>Kaynaktan tüm noktalara yol üzerinden mesafe (metre). Ulaşılamayan = +sonsuz.</summary>
    public float[] Distances(int src)
    {
        var dist = new float[Count];
        for (int i = 0; i < Count; i++) dist[i] = float.PositiveInfinity;
        if (src < 0 || src >= Count) return dist;
        dist[src] = 0f;

        // ikili yığınlı Dijkstra (SortedSet'ten çok daha hızlı, çöp üretmez)
        var hk = new float[Count + 16];
        var hv = new int[Count + 16];
        int hn = 0;
        hk[0] = 0f; hv[0] = src; hn = 1;
        while (hn > 0)
        {
            float da = hk[0];
            int a = hv[0];
            hn--;
            if (hn > 0)
            {
                float lk = hk[hn]; int lv = hv[hn];
                int i = 0;
                while (true)
                {
                    int c = i * 2 + 1;
                    if (c >= hn) break;
                    if (c + 1 < hn && hk[c + 1] < hk[c]) c++;
                    if (hk[c] >= lk) break;
                    hk[i] = hk[c]; hv[i] = hv[c];
                    i = c;
                }
                hk[i] = lk; hv[i] = lv;
            }
            if (da > dist[a]) continue;
            for (int d = 0; d < 8; d++)
            {
                if ((Link[a] & (1 << d)) == 0) continue;
                int b = CellAt(GX[a] + Dx[d], GY[a] + Dy[d]);
                if (b < 0) continue;
                float w = (d & 1) == 1 ? Step * 1.4142f : Step;
                float nd = da + w;
                if (nd < dist[b])
                {
                    dist[b] = nd;
                    if (hn >= hk.Length) { System.Array.Resize(ref hk, hk.Length * 2); System.Array.Resize(ref hv, hv.Length * 2); }
                    int i = hn++;
                    while (i > 0)
                    {
                        int par = (i - 1) / 2;
                        if (hk[par] <= nd) break;
                        hk[i] = hk[par]; hv[i] = hv[par];
                        i = par;
                    }
                    hk[i] = nd; hv[i] = b;
                }
            }
        }
        return dist;
    }

    /// <summary>Hedefe giden mesafe alanında, 'look' adım ilerideki yol noktası (yön oku için).</summary>
    public int Ahead(int cur, float[] field, int look)
    {
        if (cur < 0 || field == null) return cur;
        int c = cur;
        for (int s = 0; s < look; s++)
        {
            int best = -1;
            float bd = field[c];
            for (int d = 0; d < 8; d++)
            {
                int j = Neighbor(c, d);
                if (j < 0) continue;
                if (field[j] < bd) { bd = field[j]; best = j; }
            }
            if (best < 0) break;
            c = best;
        }
        return c;
    }

    /// <summary>Hedefe giden yolun noktaları (minimap çizgisi için).</summary>
    public List<Vector3> PathPoints(int cur, float[] field, int maxPoints)
    {
        var list = new List<Vector3>();
        if (cur < 0 || field == null) return list;
        int c = cur;
        for (int s = 0; s < maxPoints; s++)
        {
            list.Add(P[c]);
            int best = -1;
            float bd = field[c];
            for (int d = 0; d < 8; d++)
            {
                int j = Neighbor(c, d);
                if (j < 0) continue;
                if (field[j] < bd) { bd = field[j]; best = j; }
            }
            if (best < 0) break;
            c = best;
        }
        return list;
    }

    // ------------------------------------------------------------------ minimap dokusu
    public Texture2D BuildMinimap(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        var clear = new Color32(255, 255, 255, 0);
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        var mainCol = new Color32(214, 224, 252, 255);
        var otherCol = new Color32(110, 124, 168, 255);
        float k = size / Span;
        int half = Mathf.Max(1, Mathf.CeilToInt(Step * k * 0.75f));
        for (int i = 0; i < Count; i++)
        {
            int cx = Mathf.RoundToInt((P[i].x - MinX) * k);
            int cy = Mathf.RoundToInt((P[i].z - MinZ) * k);
            var col = Comp[i] == MainComp ? mainCol : otherCol;
            for (int oy = -half; oy <= half; oy++)
            {
                int y = cy + oy;
                if (y < 0 || y >= size) continue;
                for (int ox = -half; ox <= half; ox++)
                {
                    int x = cx + ox;
                    if (x < 0 || x >= size) continue;
                    int idx = y * size + x;
                    // ana ağ diğerinin üstüne yazılır
                    if (px[idx].a == 0 || Comp[i] == MainComp) px[idx] = col;
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply(true);
        return tex;
    }

    public Vector2 ToUV(Vector3 world)
    {
        return new Vector2((world.x - MinX) / Span, (world.z - MinZ) / Span);
    }
}
