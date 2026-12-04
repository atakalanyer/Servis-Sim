using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sensörlü, uyarlanabilir (actuated) kavşak ışığı: her kavşağın kendi denetleyicisi vardır, ortak zamanlayıcı yoktur.
///
/// Gruplar: 0 = "dikey" eksen, 1 = "yatay" eksen (TrafficSystem.BuildLights ile aynı sınıflandırma). Faz dizisi: Yeşil(g) → Sarı(g) → Hepsi kırmızı → Yeşil(diğer / talep olan).
///
/// Sensörler (kol başına, şerit slotu başına ÜÇ ayrı bölge): Approach, Entry, Exit.
///  * APPROACH: yaklaşan/bekleyen, henüz kayıtlı olmayan NPC'ler = o grubun TALEBİ. Doluluk KAYDETMEZ.
///  * ENTRY: NPC merkezi giriş eşiğini (TrafficSystem.EntryCenter) geçince kayıtlanır. Oyuncu da bu sensörle (ya da gövdesi kutuya girince, yedek) kayıtlanır.
///  * EXIT: kayıtlı NPC, çıkış sensöründe ve ARKA ucu da kavşak kutusunun (intersectionExtent) ötesine geçince kayıttan düşer; oyuncu, tüm gövde sınırları kutunun dışına çıkınca.
///    Süre / mesafe / durma çizgisi geçişi çıkış sayılmaz.
///
/// Yeşil kararı (yalnızca çakışan kolda talep varsa; talep yoksa yeşil değişmez):
///  * en az minGreen dolmadan bitmez,
///  * son GİRİŞTEN beri gapOut sn (varsayılan 4) araç girmediyse ve minGreen dolduysa biter ("gap-out"; sayaç her giriş olayında sıfırlanır,
///    aracın kavşağı geçmesi için gereken süre DEĞİLDİR — o iş çıkış sensörlerinindir),
///  * maxGreen dolunca (sayaç giriş olaylarıyla sıfırlanmaz) bitmeye zorlanır: sürekli gelen trafik açlığa yol açamaz.
/// Geçiş: Sarı (yellowTime) → Hepsi kırmızı. Çakışan yeşil, YALNIZCA kayıtlı hiç araç kalmayınca VE kavşağa girmeyi seçmiş (committed) hareketli araç
/// kalmayınca (en az allRedMin sonra) başlar. Zamanlayıcı dolması kavşağın boş olduğu anlamına gelmez.
/// Kayıt YALNIZCA doğrulanmış olaylarla silinir: onaylı çıkış (sensör + arka uç / oyuncu tüm gövde dışında), araç yok edilmesi, devre dışı bırakılması, PlaceCount ile doğrulanmış yeniden doğma.
/// Çıkış olayı kaçırılırsa kayıt KORUNUR (mesafeyle "çıkmış" sayılmaz), durum loglanır; kavşak boş varsayılmaz. Oyuncu da doluluk sayılır; çakışan yeşil oyuncu içerideyken başlamaz.
/// </summary>
public class IntersectionController
{
    public enum Ph { Green = 0, Yellow = 1, AllRed = 2 }

    class Arm
    {
        public Vector3 u;     // düğümden kola doğru birim vektör
        public int group;
        public readonly List<IntersectionSensor> approach = new List<IntersectionSensor>();
        public readonly List<IntersectionSensor> entry = new List<IntersectionSensor>();
        public readonly List<IntersectionSensor> exit = new List<IntersectionSensor>();
    }

    class Occ { public Rigidbody rb; public bool player; public TrafficVehicle v; public string name; public int placeCount; public float since, lastWarn; public string via; }

    public static int DiagTransitions, DiagGapOuts, DiagMaxGreens, DiagRecoveries;
    static float nextGlobalLog;

    readonly TrafficSystem sys;
    readonly TrafficSettings st;
    public readonly int Node;
    public readonly Vector3 Axis;
    readonly Vector3 pos;
    readonly List<Arm> arms = new List<Arm>();
    readonly Dictionary<int, Occ> occ = new Dictionary<int, Occ>();     // anahtar: araç uid
    readonly HashSet<int> seen = new HashSet<int>();
    readonly List<int> tmpKeys = new List<int>();
    readonly List<IntersectionSensor> allSensors = new List<IntersectionSensor>();

    Ph ph = Ph.Green;
    int group;
    float phT, greenT, sinceEntry, clearWait, pendingT, pruneT, nextWaitLog;
    bool pendingIgnored;
    string lastEntry = "-", lastExit = "-", lastReason = "başlangıç";

    public static void ResetStatics() { DiagTransitions = DiagGapOuts = DiagMaxGreens = DiagRecoveries = 0; nextGlobalLog = 0f; }

    public IntersectionController(TrafficSystem system, TrafficSettings settings, int node, Vector3 position, Vector3 axis, List<Vector3> armDirs, Transform root)
    {
        sys = system; st = settings; Node = node; pos = position; Axis = axis;
        for (int k = 0; k < armDirs.Count; k++)
        {
            var a = new Arm { u = armDirs[k], group = TrafficSystem.OnAxis(axis, armDirs[k]) ? 0 : 1 };
            int lanes = Mathf.Max(1, st.sensorLanesPerApproach);
            for (int l = 0; l < lanes; l++)
            {
                a.approach.Add(MakeSensor(root, a, k, l, SensorKind.Approach));
                a.entry.Add(MakeSensor(root, a, k, l, SensorKind.Entry));
                a.exit.Add(MakeSensor(root, a, k, l, SensorKind.Exit));
            }
            arms.Add(a);
        }
        group = node & 1;                                  // kavşaklar aynı fazda başlamasın
    }

    public bool IsGreenFor(int g) { return ph == Ph.Green && group == g; }
    /// <summary>0 = yeşil, 1 = sarı, 2 = kırmızı (grup için).</summary>
    public int LightState(int g) { return group == g ? (ph == Ph.Green ? 0 : (ph == Ph.Yellow ? 1 : 2)) : 2; }
    public int SensorCount { get { return allSensors.Count; } }
    public int Inside { get { return occ.Count; } }

    // ------------------------------------------------------------------ sensör kurulumu
    // Kol başına her şerit slotu için ÜÇ ayrı bölge: Approach (yaklaşma/bekleme: yalnızca talep), Entry (fiili giriş: doluluk kaydı), Exit (çıkış doğrulaması).
    // 4 kollu kavşak: 4 kol x 2 şerit slotu = 8 gelen slot; her slot Approach + Entry + Exit = 24 trigger kutusu.
    IntersectionSensor MakeSensor(Transform root, Arm a, int armIdx, int lane, SensorKind kind)
    {
        Vector3 travel = kind == SensorKind.Exit ? a.u : -a.u;            // yaklaşma/giriş: düğüme doğru, çıkış: düğümden uzağa
        Vector3 right = Vector3.Cross(Vector3.up, travel);                // sağdan trafik: şerit seyir yönünün sağında
        const float EntryNear = 3f;
        float entryLen = Mathf.Max(3f, st.sensorEntryLength);
        float near, len;
        if (kind == SensorKind.Entry) { near = EntryNear; len = entryLen; }
        else if (kind == SensorKind.Approach) { near = EntryNear + entryLen; len = Mathf.Max(6f, st.sensorApproachLength); }   // Entry bölgesinin bittiği yerden başlar
        else { near = 6f; len = Mathf.Max(6f, st.sensorExitLength); }
        float lat = st.laneOffset + lane * st.sensorLaneWidth;
        Vector3 c = pos + a.u * (near + len * 0.5f) + right * lat;
        c.y = pos.y + 1.2f;
        string kn = kind == SensorKind.Approach ? "approach" : (kind == SensorKind.Entry ? "entry" : "exit");
        var go = new GameObject("Sensor_n" + Node + "_a" + armIdx + "_l" + lane + "_" + kn);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(c, Quaternion.LookRotation(travel, Vector3.up));
        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.size = new Vector3(st.sensorLaneWidth, 4f, len);
        var s = go.AddComponent<IntersectionSensor>();
        s.owner = this; s.kind = kind; s.arm = armIdx; s.lane = lane; s.travel = travel;
        s.label = "n" + Node + "/arm" + armIdx + "/lane" + lane + "/" + kn;
        s.Setup(col);
        allSensors.Add(s);
        return s;
    }

    // ------------------------------------------------------------------ yardımcılar
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    static Vector3 PosOf(Rigidbody rb, TrafficVehicle v) { return v != null ? v.Position : rb.position; }

    /// <summary>NPC: seyir yönü sensörün yönüyle uyumlu mu. Oyuncu her yönde (geri geri dahil) sayılır.</summary>
    static bool Heading(Rigidbody rb, TrafficVehicle v, IntersectionSensor s)
    {
        if (v == null) return true;
        Vector3 f = Flat(v.Forward);
        return f.sqrMagnitude > 1e-4f && Vector3.Dot(f.normalized, s.travel) > 0.5f;
    }

    float Axial(Rigidbody rb, TrafficVehicle v, Arm a) { return Vector3.Dot(Flat(PosOf(rb, v) - pos), a.u); }

    /// <summary>Oyuncunun tüm gövde sınırları kavşak kutusunun (düğüm ± intersectionExtent, XZ) tamamen DIŞINDA mı.</summary>
    bool PlayerFullyOutside(Rigidbody rb)
    {
        Bounds b = SensorActors.PlayerBounds(rb);
        float x = st.intersectionExtent;
        return b.max.x < pos.x - x || b.min.x > pos.x + x || b.max.z < pos.z - x || b.min.z > pos.z + x;
    }

    static string NameOf(Rigidbody rb, TrafficVehicle v) { return v != null ? v.name : "OYUNCU"; }

    string PhaseName() { return ph + "(" + (group == 0 ? "dikey" : "yatay") + ")"; }

    void Log(string msg, bool warn)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!warn)
        {
            if (!st.sensorVerboseLog && Flat(sys.PlayerPosition() - pos).sqrMagnitude > st.sensorLogRadius * st.sensorLogRadius) return;
            if (Time.unscaledTime < nextGlobalLog) return;                  // genel hız sınırı: Console okunur kalsın
            nextGlobalLog = Time.unscaledTime + 0.15f;
        }
        if (warn) Debug.LogWarning(msg); else Debug.Log(msg);
#endif
    }

    // ------------------------------------------------------------------ sensör olayları (yalnızca ayrıntılı log; mantık Poll içinde, olay kaçırmaya dayanıklı)
    public void SensorEntered(IntersectionSensor s, Rigidbody rb, TrafficVehicle v)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (st.sensorVerboseLog) Log("[IntersectionSensor] " + s.label + " temas: " + NameOf(rb, v), false);
#endif
    }

    public void SensorLeft(IntersectionSensor s, Rigidbody rb, TrafficVehicle v)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (st.sensorVerboseLog) Log("[IntersectionSensor] " + s.label + " temas bitti: " + NameOf(rb, v), false);
#endif
    }

    // ------------------------------------------------------------------ doluluk kaydı
    static int KeyOf(TrafficVehicle v) { return v != null ? v.Uid : PlayerKey; }
    const int PlayerKey = -1;

    void Register(Rigidbody rb, TrafficVehicle v, string via, bool warn)
    {
        if (rb == null) return;
        int key = KeyOf(v);
        if (occ.ContainsKey(key)) return;                                   // aynı araç / çok collider / tekrarlı olay: iki kez sayılmaz
        occ[key] = new Occ { rb = rb, player = v == null, v = v, name = NameOf(rb, v), placeCount = v != null ? v.PlaceCount : 0, since = Time.time, via = via };
        lastEntry = via;
        Log("[IntersectionSensor] node " + Node + " GİRİŞ " + NameOf(rb, v) + " via " + via + " (içeride: " + occ.Count + ")", warn);
    }

    void Release(int key, string via)
    {
        Occ o;
        if (occ.TryGetValue(key, out o))
        {
            occ.Remove(key);
            lastExit = via;
            Log("[IntersectionSensor] node " + Node + " ÇIKIŞ (geçiş tamam, " + (Time.time - o.since).ToString("F1") + " sn) " + o.name + " via " + via + " (içeride: " + occ.Count + ")", false);
        }
    }

    /// <summary>NPC (yeniden) doğarken aracın merkezi FİZİKSEL OLARAK kavşak kutusunun içindeyse (giriş eşiği EntryCenter içinde) kaydedilir:
    /// giriş sensörü olay üretmeyeceği için bu yapılmazsa kutudaki araç görünmez kalır. Giriş eşiğinin DIŞINDA doğan (yaklaşan / durma çizgisinde
    /// bekleyen / çıkış tarafında uzaklaşan) araç ASLA kaydedilmez: önceki sürüm kutu yarıçapı + yarım boy içindeki her aracı kaydediyordu,
    /// durma çizgisinde bekleyen böyle bir araç kırmızıda kalıp çakışan yeşili kendisi engelliyordu (kilitlenme). Bu bir "giriş olayı" sayılmaz (gap-out sıfırlamaz).</summary>
    public void RegisterIfInside(TrafficVehicle v)
    {
        if (v == null) return;
        if (Flat(v.Position - pos).magnitude <= TrafficSystem.EntryCenter) Register(v.Body, v, "doğma-kutu-içi (fiziksel olarak kutuda)", false);
    }

    void Poll()
    {
        for (int i = 0; i < arms.Count; i++)
        {
            var a = arms[i];
            // GİRİŞ: yalnızca Entry sensörü doluluk kaydeder (Approach asla kaydetmez)
            for (int e = 0; e < a.entry.Count; e++)
            {
                var s = a.entry[e];
                if (s.Contacts.Count == 0) continue;
                foreach (var kv in s.Contacts)
                {
                    var rb = kv.Key;
                    if (rb == null) continue;
                    var v = s.NpcOf(rb);
                    if (occ.ContainsKey(KeyOf(v)) || !Heading(rb, v, s)) continue;
                    if (Axial(rb, v, a) <= TrafficSystem.EntryCenter)
                    {
                        bool activeGreen = ph == Ph.Green && a.group == group;
                        Register(rb, v, s.label, false);
                        if (activeGreen && v != null) sinceEntry = 0f;      // gap-out sayacı: yalnızca aktif yeşil koldan yeni NPC girişinde sıfırlanır
                    }
                }
            }
            // ÇIKIŞ (NPC): Exit sensöründe + aracın ARKASI da kutunun dışında
            for (int e = 0; e < a.exit.Count; e++)
            {
                var s = a.exit[e];
                if (s.Contacts.Count == 0) continue;
                foreach (var kv in s.Contacts)
                {
                    var rb = kv.Key;
                    if (rb == null) continue;
                    var v = s.NpcOf(rb);
                    if (v == null) continue;                                // oyuncunun çıkışı PollPlayer'da doğrulanır
                    Occ o;
                    if (!occ.TryGetValue(v.Uid, out o) || o.v != v || !Heading(rb, v, s)) continue;
                    if (Axial(rb, v, a) >= st.intersectionExtent + v.HalfLength) Release(v.Uid, s.label);
                }
            }
        }
        PollPlayer();
    }

    /// <summary>Oyuncu: giriş sensörü (Poll) ya da -sensör şeridi dışından girerse- gövde sınırlarının kutuyla kesişmesi (yedek, uyarı loglanır) ile kaydedilir.
    /// Çıkış: tüm gövde sınırları (ön + arka dahil) kutunun dışına çıkınca. Süre varsayımı yoktur.</summary>
    void PollPlayer()
    {
        var m = MapRuntime.I;
        Rigidbody prb = m != null ? m.Rb : null;
        Occ o;
        bool registered = occ.TryGetValue(PlayerKey, out o);
        if (prb == null)
        {
            if (registered) { occ.Remove(PlayerKey); DiagRecoveries++; lastExit = "kurtarma: oyuncu aracı yok"; Log("[IntersectionSensor] node " + Node + " OYUNCU kaydı silindi: oyuncu aracı yok (yok edildi / sahne değişti)", true); }
            return;
        }
        if (registered)
        {
            if (o.rb != prb) { occ.Remove(PlayerKey); DiagRecoveries++; lastExit = "kurtarma: oyuncu aracı değişti"; Log("[IntersectionSensor] node " + Node + " OYUNCU kaydı silindi: oyuncu aracı değişti", true); return; }
            if (PlayerFullyOutside(prb)) Release(PlayerKey, "oyuncu gövde sınırları kutu dışında");
            return;
        }
        if (Flat(prb.position - pos).sqrMagnitude > 40f * 40f) return;
        if (!PlayerFullyOutside(prb)) Register(prb, null, "oyuncu-gövde-kutuya-girdi(yedek: sensör görmedi)", true);
    }

    void Validate(float now)
    {
        if (occ.Count == 0) return;
        tmpKeys.Clear();
        foreach (var k in occ.Keys) tmpKeys.Add(k);
        for (int i = 0; i < tmpKeys.Count; i++)
        {
            Occ o = occ[tmpKeys[i]];
            if (o.player) continue;
            string why = null;
            if (o.v == null) why = "araç yok edildi";
            else if (!o.v.gameObject.activeInHierarchy) why = "araç devre dışı bırakıldı (havuz)";
            else if (o.v.PlaceCount != o.placeCount) why = "araç yeniden doğdu / taşındı (PlaceCount değişti)";
            if (why != null)
            {
                occ.Remove(tmpKeys[i]);
                DiagRecoveries++;
                lastExit = "yaşam döngüsü: " + why;
                Log("[IntersectionSensor] node " + Node + " KAYIT TEMİZLENDİ " + o.name + ": " + why + " (içeride: " + occ.Count + ")", true);
                continue;
            }
            // Kayıt KORUNUR (kavşak boş sayılmaz); yalnızca teşhis: çıkış olayı kaçırılmış olabilir
            Vector3 d = Flat(o.v.Position - pos);
            if (now - o.lastWarn > 5f && (now - o.since > st.occupancyTimeout || d.sqrMagnitude > 30f * 30f))
            {
                o.lastWarn = now;
                bool far = d.sqrMagnitude > 30f * 30f;
                Log("[IntersectionSensor] node " + Node + (far ? " ÇIKIŞ KAÇIRILDI? " : " KAVŞAKTA TAKILI? ") + o.name + " " + (now - o.since).ToString("F0") + " sn kayıtlı (giriş: " + o.via + ", son sensör: " + lastExit + ")" +
                    " dist=" + d.magnitude.ToString("F1") + " speed=" + o.v.Speed.ToString("F1") + " still=" + o.v.StillTime.ToString("F1") + " wantsRespawn=" + o.v.WantsRespawn +
                    " — kayıt KORUNUYOR, çakışan yeşil bekliyor", true);
            }
        }
    }

    // ------------------------------------------------------------------ talep
    /// <summary>Grup talebi: Approach ya da Entry bölgesindeki, henüz KAYITLI olmayan ve giriş eşiğinin dışındaki (bekleyen/yaklaşan) NPC'ler. Oyuncu talep üretmez.</summary>
    int Demand(int g)
    {
        seen.Clear();
        int n = 0;
        for (int i = 0; i < arms.Count; i++)
        {
            var a = arms[i];
            if (a.group != g) continue;
            n += CountDemand(a, a.approach);
            n += CountDemand(a, a.entry);
        }
        return n;
    }

    int CountDemand(Arm a, List<IntersectionSensor> list)
    {
        int n = 0;
        for (int e = 0; e < list.Count; e++)
        {
            var s = list[e];
            foreach (var kv in s.Contacts)
            {
                var rb = kv.Key;
                if (rb == null) continue;
                var v = s.NpcOf(rb);
                if (v == null || occ.ContainsKey(v.Uid) || !Heading(rb, v, s)) continue;
                if (Axial(rb, v, a) <= TrafficSystem.EntryCenter) continue;   // eşiği geçmiş ama henüz kaydedilmemiş araç (bir sonraki Poll kaydeder)
                if (seen.Add(v.Uid)) n++;
            }
        }
        return n;
    }

    /// <summary>Kavşağa girmeyi seçmiş (durmaya yetmeyen) ama giriş eşiğini henüz geçmemiş hareketli araçlar. Bunlar kutuya girecek: çakışan yeşil beklemeli.</summary>
    int PendingCommitted(float dt)
    {
        int n = 0;
        var list = sys.Vehicles;
        for (int i = 0; i < list.Count; i++)
        {
            var v = list[i];
            // kutuya girecek sayılması için: bu kavşağa taahhütlü, henüz kayıtlı değil ve fiziksel olarak takılmamış (gerçek hız temelli; takılan araç taahhüdü kendisi bırakır)
            if (v == null || v.CommittedNode != Node || occ.ContainsKey(v.Uid) || v.Speed < 0.5f || v.PhysStalledTime > 1f) continue;
            if (Flat(v.Position - pos).sqrMagnitude < 40f * 40f) n++;
        }
        if (n > 0) pendingT += dt; else { pendingT = 0f; pendingIgnored = false; }
        if (n > 0 && pendingT > st.pendingCommitTimeout)
        {
            if (!pendingIgnored) { pendingIgnored = true; Log("[IntersectionSensor] node " + Node + " bekleyen committed araç " + pendingT.ToString("F1") + " sn'dir kutuya girmedi: dışarıda sayılıyor (kutuda değil)", true); }
            return 0;
        }
        return n;
    }

    // ------------------------------------------------------------------ faz makinesi
    public void Tick(float dt)
    {
        float now = Time.time;
        pruneT -= dt;
        if (pruneT <= 0f)
        {
            pruneT = 0.25f;
            for (int i = 0; i < allSensors.Count; i++) allSensors[i].Prune();
        }
        Poll();
        Validate(now);

        phT += dt;
        switch (ph)
        {
            case Ph.Green:
                greenT += dt; sinceEntry += dt;
                if (greenT >= st.minGreen)
                {
                    int other = 1 - group;
                    if (Demand(other) > 0)                                  // çakışan kolda bekleyen yok → yeşil değişmez
                    {
                        if (greenT >= st.maxGreen) EndGreen("max-green (" + st.maxGreen.ToString("F0") + " sn doldu, çakışan trafik bekliyor)");
                        else if (sinceEntry >= st.gapOut) EndGreen("gap-out (" + st.gapOut.ToString("F1") + " sn giriş yok, çakışan trafik bekliyor)");
                    }
                }
                break;

            case Ph.Yellow:
                if (phT >= st.yellowTime)
                {
                    ph = Ph.AllRed; phT = 0f; clearWait = 0f; pendingT = 0f; pendingIgnored = false; nextWaitLog = now + 3f;
                    lastReason = "sarı bitti, hepsi kırmızı: kavşağın boşalması bekleniyor";
                }
                break;

            case Ph.AllRed:
                clearWait += dt;
                if (phT >= st.allRedMin)
                {
                    int pending = occ.Count == 0 ? PendingCommitted(dt) : 0;
                    if (occ.Count == 0 && pending == 0) StartNextGreen();
                    else if (clearWait > 3f && now >= nextWaitLog)
                    {
                        nextWaitLog = now + 5f;
                        Log("[IntersectionSensor] " + Describe() + " | BEKLİYOR: kavşak boşalmadı (içeride " + occ.Count + ", bekleyen committed " + pending + ")", false);
                    }
                }
                break;
        }
    }

    void EndGreen(string reason)
    {
        if (reason.StartsWith("gap-out")) DiagGapOuts++; else DiagMaxGreens++;
        DiagTransitions++;
        lastReason = reason;
        Log("[IntersectionSensor] " + Describe() + " → SARI: " + reason, false);
        ph = Ph.Yellow; phT = 0f;
    }

    void StartNextGreen()
    {
        int other = 1 - group;
        int next = other;
        if (Demand(other) == 0 && Demand(group) > 0) next = group;        // çakışan talep kalmadıysa ve eski kolda talep varsa ona dön (boş kolu dolaşma)
        DiagTransitions++;
        lastReason = "kavşak boş (kayıtlı araç yok), allRed " + phT.ToString("F1") + " sn";
        group = next; ph = Ph.Green; phT = 0f; greenT = 0f; sinceEntry = 0f;
        Log("[IntersectionSensor] " + Describe() + " → YEŞİL " + (group == 0 ? "dikey" : "yatay") + ": " + lastReason, false);
    }

    /// <summary>Tek satırlık durum özeti (teşhis).</summary>
    public string Describe()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in occ) { if (sb.Length > 0) sb.Append(','); sb.Append(kv.Value.name); }
        return "node " + Node + " " + PhaseName() + " phaseT=" + phT.ToString("F1") + "s greenT=" + greenT.ToString("F1") + "s (min " + st.minGreen.ToString("F0") + " / max " + st.maxGreen.ToString("F0") + ")" +
               " sinceEntry=" + sinceEntry.ToString("F1") + "s (gapOut " + st.gapOut.ToString("F1") + ") talep[dikey=" + Demand(0) + ",yatay=" + Demand(1) + "]" +
               " içeride=" + occ.Count + " [" + sb + "] sonGiriş=" + lastEntry + " sonÇıkış=" + lastExit + " sarı=" + st.yellowTime.ToString("F1") + "s allRedMin=" + st.allRedMin.ToString("F1") +
               "s clearWait=" + clearWait.ToString("F1") + "s sebep=" + lastReason;
    }
}
