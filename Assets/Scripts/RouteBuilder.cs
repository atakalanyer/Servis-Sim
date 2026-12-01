using System.Collections.Generic;
using UnityEngine;

public class StopPlan
{
    public ServiceStop.Kind kind;
    public Vector3 pos;
    public string name;
    public int count;
    public int node = -1;
    // Görev Modu (LevelData) alanları
    public float yaw;            // aracın bakacağı yön (derece)
    public float radius;         // durak yarıçapı (m)
    public float dwell;          // biniş/iniş bekleme süresi (sn)
    public bool isFinal;         // varış noktası: tamamlanınca görev biter
}

public class RoutePlan
{
    public readonly List<StopPlan> stops = new List<StopPlan>();
    public float length;          // yol üzerinde tahmini toplam mesafe (m)
    public float timeLimit;       // saniye
    public int passengers;
    public bool approximate;      // yol ağı okunamadıysa true
    public bool sequential;       // true: duraklar sırayla açılır
    public bool mission;          // Görev Modu planı (LevelData'dan)
    public int startOnboard;      // başlangıçta araçta olan yolcu (dönüş seferlerinde)
    public ServisMap.Levels.LevelData level;
}

/// <summary>
/// Bölüm rotalarını haritanın gerçek yol ağından üretir. Aynı (mod, bölüm) her zaman aynı rotayı verir.
/// Okul servisi : evlerden çocukları (serbest sırada) al → okula bırak.
/// Personel     : sırayla "al → bırak" seferleri yap (her sefer farklı bir hat).
/// </summary>
public static class RouteBuilder
{
    static readonly string[] SchoolPick =
    {
        "Gül Sokak", "Çınar Mahallesi", "Lale Durağı", "Papatya Sokak", "Kardelen Evleri",
        "Menekşe Durağı", "Zambak Sitesi", "Sümbül Sokak", "Nergis Durağı", "Orkide Mahallesi"
    };
    static readonly string[] SchoolDrop =
    {
        "Atatürk İlkokulu", "Cumhuriyet İlkokulu", "Fatih Ortaokulu", "Şehit Öğretmen Okulu", "Anadolu Lisesi", "Bilim ve Sanat Merkezi"
    };
    static readonly string[] StaffPick =
    {
        "Merkez Garaj", "Sanayi Girişi", "Belediye Önü", "Hastane Durağı", "Çarşı Meydanı",
        "Terminal Kavşağı", "Tren İstasyonu", "Park Önü", "Stadyum Durağı", "Pazar Yeri"
    };
    static readonly string[] StaffDrop =
    {
        "Plaza Girişi", "Fabrika Kapısı", "Organize Sanayi", "Lojistik Merkezi", "Teknoloji Vadisi", "Liman Terminali"
    };

    // ------------------------------------------------------------------ Görev Modu rotası
    /// <summary>
    /// Salih'in LevelData'sından plan: gidişte duraklarda yolcu biner, varış noktasında iner;
    /// dönüşte yolcular başlangıçta araçtadır, duraklarda iner ve son nokta sadece varıştır.
    /// </summary>
    public static RoutePlan BuildMission(int level, MapRuntime map)
    {
        var plan = new RoutePlan();
        var d = Missions.Get(level);
        plan.mission = true;
        plan.sequential = true;
        plan.level = d;
        if (d == null) { plan.approximate = true; plan.timeLimit = 150f; return plan; }
        bool outbound = d.direction == ServisMap.Levels.TripDirection.Outbound;
        plan.passengers = d.TotalPassengers;
        plan.timeLimit = Mathf.Max(60f, d.timeLimitSeconds);
        plan.length = d.routeLengthMeters;
        plan.startOnboard = outbound ? 0 : d.TotalPassengers;
        plan.approximate = map == null || map.Graph == null || !map.Graph.Valid;
        for (int i = 0; i < d.stops.Count; i++)
        {
            var si = d.stops[i];
            var sp = new StopPlan();
            sp.kind = outbound ? ServiceStop.Kind.Pickup : ServiceStop.Kind.Dropoff;
            sp.pos = si.position;
            sp.name = string.IsNullOrEmpty(si.label) ? "Durak " + (i + 1) : si.label;
            sp.count = Mathf.Max(1, si.passengers);
            sp.yaw = si.yaw;
            sp.radius = si.radius;
            sp.dwell = si.dwellSeconds;
            plan.stops.Add(sp);
        }
        var fin = new StopPlan();
        fin.kind = outbound ? ServiceStop.Kind.Dropoff : ServiceStop.Kind.Arrive;
        fin.pos = d.destination.position;
        fin.name = string.IsNullOrEmpty(d.destination.label) ? "Varış" : d.destination.label;
        fin.count = 0;
        fin.yaw = d.destination.yaw;
        fin.radius = 8f;
        fin.dwell = 3f;
        fin.isFinal = true;
        plan.stops.Add(fin);
        return plan;
    }

    // ------------------------------------------------------------------ bölüm rotası
    public static RoutePlan Build(int mode, int level, MapRuntime map)
    {
        var plan = new RoutePlan();
        var def = GameData.GetLevel(mode, level);
        plan.passengers = def.passengers;
        var rnd = new System.Random(mode * 1000 + level * 37 + 11);
        var g = map.Graph;
        bool graphOk = g != null && g.Valid && map.SpawnNode >= 0;
        plan.approximate = !graphOk;
        plan.sequential = mode == 1;

        if (mode == 0) BuildSchool(plan, level, def.passengers, rnd, map, graphOk);
        else BuildStaff(plan, level, def.passengers, rnd, map, graphOk);

        // süre: gerçek yol uzunluğuna göre
        float v = 7.2f + 0.25f * level;
        float slack = (mode == 1 ? 1.32f : 1.45f) - 0.05f * level;
        float t = plan.length / v * slack + 12f * plan.stops.Count + 20f;
        plan.timeLimit = Mathf.Clamp(Mathf.Ceil(t / 5f) * 5f, 75f, 420f);
        return plan;
    }

    // ------------------------------------------------------------------ okul servisi
    static void BuildSchool(RoutePlan plan, int level, int passengers, System.Random rnd, MapRuntime map, bool graphOk)
    {
        int nPick = Mathf.Min(2 + (level + 1) / 2, 5);
        var names = new List<string>(SchoolPick);
        Shuffle(names, rnd);
        int[] counts = Split(passengers, nPick);

        var picks = new List<StopPlan>();
        var avoid = new List<Vector3>();
        float[] d0 = graphOk ? map.Graph.Distances(map.SpawnNode) : null;

        for (int k = 0; k < nPick; k++)
        {
            float lo = 60f + 25f * level + k * 15f;
            float hi = 150f + 55f * level + k * 35f;
            StopPlan s = MakeStop(map, d0, lo, hi, avoid, 75f, rnd, graphOk, map.SpawnPos);
            s.kind = ServiceStop.Kind.Pickup;
            s.name = names[k % names.Count];
            s.count = counts[k];
            picks.Add(s);
            avoid.Add(s.pos);
        }

        var school = MakeStop(map, d0, 120f + 50f * level, 260f + 80f * level, avoid, 95f, rnd, graphOk, map.SpawnPos);
        school.kind = ServiceStop.Kind.Dropoff;
        school.name = SchoolDrop[Mathf.Clamp(level - 1, 0, SchoolDrop.Length - 1)];
        school.count = 0;

        // önerilen sıra: en yakın komşu
        var order = new List<StopPlan>();
        var left = new List<StopPlan>(picks);
        Vector3 curPos = map.SpawnPos;
        int curNode = map.SpawnNode;
        float total = 0f;
        float[] curField = d0;
        while (left.Count > 0)
        {
            int bi = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < left.Count; i++)
            {
                float d = Measure(graphOk, curField, left[i], curPos);
                if (d < bd) { bd = d; bi = i; }
            }
            var s = left[bi];
            left.RemoveAt(bi);
            total += bd;
            order.Add(s);
            curPos = s.pos;
            curNode = s.node;
            curField = graphOk && curNode >= 0 ? map.Graph.Distances(curNode) : null;
        }
        total += Measure(graphOk, curField, school, curPos);

        plan.stops.AddRange(order);
        plan.stops.Add(school);
        plan.length = total;
    }

    // ------------------------------------------------------------------ personel servisi
    static void BuildStaff(RoutePlan plan, int level, int passengers, System.Random rnd, MapRuntime map, bool graphOk)
    {
        int legs = 2 + (level >= 3 ? 1 : 0) + (level >= 5 ? 1 : 0);
        var pn = new List<string>(StaffPick);
        var dn = new List<string>(StaffDrop);
        Shuffle(pn, rnd);
        Shuffle(dn, rnd);
        int[] counts = Split(passengers, legs);

        var avoid = new List<Vector3>();
        Vector3 curPos = map.SpawnPos;
        int curNode = map.SpawnNode;
        float[] curField = graphOk ? map.Graph.Distances(curNode) : null;
        float total = 0f;

        for (int l = 0; l < legs; l++)
        {
            var a = MakeStop(map, curField, 50f + 20f * level, 130f + 45f * level, avoid, 70f, rnd, graphOk, curPos);
            a.kind = ServiceStop.Kind.Pickup;
            a.name = pn[l % pn.Count];
            a.count = counts[l];
            avoid.Add(a.pos);
            total += Measure(graphOk, curField, a, curPos);

            float[] aField = graphOk && a.node >= 0 ? map.Graph.Distances(a.node) : null;
            var b = MakeStop(map, aField, 110f + 35f * level, 220f + 60f * level, avoid, 90f, rnd, graphOk, a.pos);
            b.kind = ServiceStop.Kind.Dropoff;
            b.name = dn[l % dn.Count];
            b.count = 0;
            avoid.Add(b.pos);
            total += Measure(graphOk, aField, b, a.pos);

            plan.stops.Add(a);
            plan.stops.Add(b);
            curPos = b.pos;
            curNode = b.node;
            curField = graphOk && curNode >= 0 ? map.Graph.Distances(curNode) : null;
        }
        plan.length = total;
    }

    // ------------------------------------------------------------------ serbest mod
    /// <summary>Serbest modda oyuncunun etrafında yeni bir "al → bırak" çifti üretir.</summary>
    public static RoutePlan BuildFreePair(MapRuntime map, Vector3 from, System.Random rnd)
    {
        var plan = new RoutePlan();
        var g = map.Graph;
        bool graphOk = g != null && g.Valid;
        int node = graphOk ? g.Nearest(from) : -1;
        graphOk = graphOk && node >= 0;
        plan.approximate = !graphOk;
        plan.sequential = true;
        float[] f = graphOk ? g.Distances(node) : null;
        var avoid = new List<Vector3>();
        var a = MakeStop(map, f, 70f, 230f, avoid, 60f, rnd, graphOk, from);
        a.kind = ServiceStop.Kind.Pickup;
        a.name = StaffPick[rnd.Next(StaffPick.Length)];
        a.count = 1 + rnd.Next(3);
        avoid.Add(a.pos);
        float[] af = graphOk && a.node >= 0 ? g.Distances(a.node) : null;
        var b = MakeStop(map, af, 140f, 380f, avoid, 90f, rnd, graphOk, a.pos);
        b.kind = ServiceStop.Kind.Dropoff;
        b.name = rnd.Next(2) == 0 ? SchoolDrop[rnd.Next(SchoolDrop.Length)] : StaffDrop[rnd.Next(StaffDrop.Length)];
        b.count = 0;
        plan.stops.Add(a);
        plan.stops.Add(b);
        plan.passengers = a.count;
        return plan;
    }

    // ------------------------------------------------------------------ yardımcılar
    static float Measure(bool graphOk, float[] field, StopPlan s, Vector3 fromPos)
    {
        if (graphOk && field != null && s.node >= 0 && s.node < field.Length && !float.IsPositiveInfinity(field[s.node])) return field[s.node];
        Vector3 d = s.pos - fromPos;
        d.y = 0f;
        return d.magnitude * 1.3f;
    }

    static int[] Split(int total, int n)
    {
        var r = new int[n];
        for (int i = 0; i < n; i++) r[i] = total / n;
        for (int i = 0; i < total % n; i++) r[i]++;
        for (int i = 0; i < n; i++) if (r[i] < 1) r[i] = 1;
        return r;
    }

    static void Shuffle<T>(List<T> list, System.Random rnd)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            T t = list[i];
            list[i] = list[j];
            list[j] = t;
        }
    }

    /// <summary>Mesafe aralığında, diğer duraklardan uzak, yol ortasına yakın bir nokta seçer.</summary>
    static StopPlan MakeStop(MapRuntime map, float[] field, float lo, float hi, List<Vector3> avoid, float avoidDist, System.Random rnd, bool graphOk, Vector3 origin)
    {
        var s = new StopPlan();
        if (graphOk && field != null)
        {
            var g = map.Graph;
            int pick = -1;
            for (int attempt = 0; attempt < 4 && pick < 0; attempt++)
            {
                float a = attempt == 0 ? lo : (attempt == 1 ? lo * 0.6f : 25f);
                float b = attempt == 0 ? hi : (attempt == 1 ? hi * 1.5f : 1e6f);
                float ad = attempt < 2 ? avoidDist : (attempt == 2 ? avoidDist * 0.5f : 0f);
                var cands = new List<int>();
                for (int i = 0; i < g.Count; i++)
                {
                    if (g.Comp[i] != g.MainComp) continue;
                    float d = field[i];
                    if (float.IsPositiveInfinity(d) || d < a || d > b) continue;
                    bool ok = true;
                    for (int k = 0; k < avoid.Count; k++)
                    {
                        float dx = g.P[i].x - avoid[k].x, dz = g.P[i].z - avoid[k].z;
                        if (dx * dx + dz * dz < ad * ad) { ok = false; break; }
                    }
                    if (ok) cands.Add(i);
                }
                if (cands.Count == 0) continue;
                cands.Sort((x, y) => g.Margin[y].CompareTo(g.Margin[x]));
                int top = Mathf.Max(1, cands.Count * 35 / 100);
                pick = cands[rnd.Next(top)];
            }
            if (pick >= 0)
            {
                s.node = pick;
                s.pos = g.P[pick];
                return s;
            }
        }
        // yedek: ızgara okunamadı, çevrede zemin bul
        s.pos = RingPoint(origin, lo, hi, rnd);
        s.node = -1;
        return s;
    }

    static Vector3 RingPoint(Vector3 origin, float lo, float hi, System.Random rnd)
    {
        Vector3 best = origin + Vector3.forward * ((lo + hi) * 0.5f);
        for (int i = 0; i < 40; i++)
        {
            float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = lo + (float)rnd.NextDouble() * Mathf.Max(10f, hi - lo);
            Vector3 p = origin + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            RaycastHit h;
            if (Physics.Raycast(new Vector3(p.x, origin.y + 60f, p.z), Vector3.down, out h, 200f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.normal.y > 0.9f && Mathf.Abs(h.point.y - origin.y) < 4f) return h.point;
            }
        }
        return best;
    }
}
