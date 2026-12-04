using UnityEngine;

/// <summary>
/// Tek bir NPC aracın sürücüsü. Araç gerçek bir Rigidbody + Collider'dır (oyuncuyla fizik çarpışması yapar);
/// sürüş, hız ve dönüş hızı doğrudan Rigidbody'ye yazılarak kontrol edilir (WheelCollider gerekmez).
///
///  * Yol takibi: TrafficGraph kenarı üzerinde, yol ekseninin sağındaki şeritte hedef noktaya (pure pursuit) sürer.
///  * Kavşak: kenar sonuna gelince komşu kenarlardan birini seçer (düz gitmeyi tercih eder), dönüşte yavaşlar.
///  * Kaçınma: öne BoxCast atar; öndeki araç / oyuncu / barikat varsa hızını ona göre keser, durur.
///  * Kilitlenme: karşılıklı bekleyen araçlardan biri yol verir; uzun süre sıkışırsa yeniden doğar.
///  * Çarpışma: sert çarpışmada sürücü kontrolü bırakır (fizik serbest), sonra en yakın yola döner.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class TrafficVehicle : MonoBehaviour
{
    public bool WantsRespawn { get; private set; }
    /// <summary>Uzak mod: kinematik, ışınsız, ucuz. Oyuncuya yaklaşınca fiziğe döner.</summary>
    public bool Far { get; private set; }
    public float Speed { get { return speed; } }
    /// <summary>Kaç saniyedir (neredeyse) duruyor; hareket edince sıfırlanır. Kavşak doluluğu bunu kullanır.</summary>
    public float StillTime { get { return stillTime; } }
    float stillTime;
    /// <summary>Her başarılı Place (doğma / yeniden doğma / taşınma) ile artar: kavşak kayıtları, araç ışınlanınca bayat kaydı bununla anlar. Başarısız denemede geri alınır.</summary>
    public int PlaceCount { get; private set; }
    /// <summary>Aracın ileri yönü (fizik gövdesinden).</summary>
    public Vector3 Forward { get { return rb != null ? rb.rotation * Vector3.forward : transform.forward; } }
    public float BlockedTime { get { return blockedTime; } }
    /// <summary>Yeniden doğma istendiğinden beri geçen süre (sn).</summary>
    public float WantTime { get { return wantTime; } }
    public Vector3 Position { get { return rb != null ? rb.position : transform.position; } }
    public Rigidbody Body { get { return rb; } }

    static int uidCounter;
    int uid;

    TrafficSystem owner;
    TrafficGraph g;
    TrafficSettings st;
    Rigidbody rb;
    BoxCollider box;

    // boyutlar
    float halfW = 1f, halfL = 2.3f, sizeY = 1.3f, wheelBase = 2.7f;
    Vector3 boxCenterLocal;
    float bottomLocalY;
    // Fizik adımından hemen önceki hız örneği (FixedUpdate sonunda yazılır). Teşhis VE "fiziksel tepkisiz statik temas" korumasında kullanılır.
    Vector3 dbgPreStepVel; float dbgPreStepTime = -1f;

    // yol durumu
    int from, to, next;
    float cruise;          // m/s
    float speed;           // m/s (sürücünün hedeflediği ileri hız)
    float steerCur;        // derece

    // durum
    float stunTimer;
    float blockedTime;
    float ignoreTimer;
    Rigidbody ignoreBody;
    float movedTimer, lastCheckTime;
    Vector3 lastCheckPos;
    float offRoadTime;
    float flippedTime;
    Rigidbody blocker;
    float wantTime, edgeTime;
    bool triedUnstick;

    // ---- v5: kümülatif sıkışma sayacı, kavşak önceliği, düz gitme
    float stuckTime;          // hareketsiz kalınan kümülatif süre: ignore / bekleme fazları sıfırlamaz, yalnızca gerçek hareketle azalır
    bool stuckFlag;           // WantsRespawn'ı sıkışma yüzünden mi istedik
    float crossWait;          // kesişen trafiğe yol verirken beklenen süre
    int committedNode = -1;   // kırmızıda durmaya mesafesi kalmadığı için geçmeyi seçtiği kavşak (geçene kadar durmaz)
    // ---- v6: düz gidişin sonundaki çıkmaz (terminal) öngörüsü, kavşak kutusunu tıkamama, lider durumu
    const float TermHorizon = 250f;       // terminale bu kadar yol kalınca araç "yeniden doğma istiyor" olur (kamera dışına çıkınca alınır)
    const float TermSpawnMin = 350f;      // doğarken düz gidişte terminale bundan yakınsa o yönde doğma
    float termRun = float.MaxValue;       // to düğümünden terminal düğüme düz gidiş mesafesi (yoksa MaxValue)
    bool termBound;                       // terminale yaklaşıyor: WantsRespawn stuck-temizleme tarafından silinmez
    bool leadAny; float leadGap, leadSpd; TrafficVehicle leadVeh;   // AvoidanceSpeed'in son sonucu (önümdeki en yakın engel: NPC / oyuncu / engel nesnesi)
    public int FromNode { get { return from; } }
    public int ToNode { get { return to; } }
    public int CommittedNode { get { return committedNode; } }
    /// <summary>Gidilecek düz yol yok (T kavşağın sap ucu / çıkmaz): araç durur, kamera dışında yeniden doğurulur.</summary>
    public bool AtTerminal { get { return next < 0; } }
    public int Uid { get { return uid; } }
    public Bounds WorldBounds { get { return box != null ? box.bounds : new Bounds(rb != null ? rb.position : transform.position, new Vector3(3f, 2f, 6f)); } }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // ---- TEŞHİS (geçici, yalnızca Editor / Development build): kavşakta kalıcı duruşun nedenini bulmak için
    float diagStallT, diagLastLogT;
    bool diagLogged;
    int diagCastCount;
    float diagBestDist = -1f, diagBestDot;
    string diagBestName = "-";
    bool diagBestIsNpc, diagBestKinematic;
    float diagVTarget;
    public static int DiagStalledNow, DiagGhostPass;
    bool diagCounted;
#endif

    struct Wheel { public Transform t; public Quaternion baseRot; public bool front; public float radius; }
    Wheel[] wheels = new Wheel[0];

    static readonly RaycastHit[] castHits = new RaycastHit[16];
    static readonly RaycastHit[] groundHits = new RaycastHit[8];
    static PhysicsMaterial npcMat;

    // ------------------------------------------------------------------ kurulum
    public void Init(TrafficSystem sys, TrafficGraph graph, TrafficSettings settings, System.Random rng)
    {
        uid = ++uidCounter;
        owner = sys; g = graph; st = settings;
        rb = GetComponent<Rigidbody>();
        MeasureAndSetup(rng);
        FindWheels();
        cruise = Mathf.Lerp(st.cruiseSpeedKmh.x, st.cruiseSpeedKmh.y, (float)rng.NextDouble()) / 3.6f;
    }

    void MeasureAndSetup(System.Random rng)
    {
        box = GetComponentInChildren<BoxCollider>();
        if (box == null)
        {
            // collider yoksa renderer sınırlarından üret
            var rs = GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(transform.position, Vector3.zero);
            for (int i = 0; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            box = gameObject.AddComponent<BoxCollider>();
            box.center = transform.InverseTransformPoint(b.center);
            box.size = new Vector3(Mathf.Max(1.6f, b.size.x), Mathf.Max(1f, b.size.y), Mathf.Max(3f, b.size.z));
        }
        box.isTrigger = false;
        if (npcMat == null)
        {
            npcMat = new PhysicsMaterial("TrafficCar");
            npcMat.dynamicFriction = 0.25f; npcMat.staticFriction = 0.25f; npcMat.bounciness = 0f;
            npcMat.frictionCombine = PhysicsMaterialCombine.Minimum;
        }
        box.sharedMaterial = npcMat;

        Vector3 ls = box.transform.lossyScale;
        Vector3 size = new Vector3(box.size.x * Mathf.Abs(ls.x), box.size.y * Mathf.Abs(ls.y), box.size.z * Mathf.Abs(ls.z));
        halfW = size.x * 0.5f; halfL = size.z * 0.5f; sizeY = size.y;
        boxCenterLocal = transform.InverseTransformPoint(box.transform.TransformPoint(box.center));
        bottomLocalY = boxCenterLocal.y - sizeY * 0.5f;
        wheelBase = Mathf.Clamp(size.z * 0.58f, 2.2f, 3.8f);

        float vol = Mathf.Clamp01((size.x * size.y * size.z - 8f) / 20f);
        rb.mass = Mathf.Lerp(st.massRange.x, st.massRange.y, Mathf.Clamp01(vol + (float)rng.NextDouble() * 0.2f));
        rb.linearDamping = 0f;
        rb.angularDamping = 0.6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.centerOfMass = boxCenterLocal - Vector3.up * (sizeY * 0.25f);
        rb.useGravity = true;
        rb.isKinematic = false;
    }

    void FindWheels()
    {
        var list = new System.Collections.Generic.List<Wheel>();
        var trs = GetComponentsInChildren<Transform>(true);
        float zSum = 0f; int n = 0;
        for (int i = 0; i < trs.Length; i++)
        {
            string nm = trs[i].name.ToLowerInvariant();
            if (trs[i] == transform) continue;
            if (!(nm.Contains("tire") || nm.Contains("wheel"))) continue;
            if (trs[i].GetComponent<MeshFilter>() == null) continue;
            var mf = trs[i].GetComponent<MeshFilter>();
            Vector3 ex = mf.sharedMesh != null ? mf.sharedMesh.bounds.extents : new Vector3(0.1f, 0.35f, 0.35f);
            float[] e = { ex.x, ex.y, ex.z };
            System.Array.Sort(e);
            float r = Mathf.Clamp(e[1] * Mathf.Abs(trs[i].lossyScale.y), 0.2f, 0.9f);
            float z = transform.InverseTransformPoint(trs[i].position).z;
            zSum += z; n++;
            list.Add(new Wheel { t = trs[i], baseRot = trs[i].localRotation, front = false, radius = r });
        }
        float zMid = n > 0 ? zSum / n : 0f;
        for (int i = 0; i < list.Count; i++)
        {
            var w = list[i];
            w.front = transform.InverseTransformPoint(w.t.position).z > zMid;
            list[i] = w;
        }
        wheels = list.ToArray();
    }

    // ------------------------------------------------------------------ yerleştirme
    /// <summary>Aracı a→b kenarının t konumundaki şeride koyar (zemine oturtur, kenar yönüne bakar).</summary>
    public bool Place(int a, int b, float t)
    {
        from = a; to = b;
        Vector3 A = g.nodes[a].pos, B = g.nodes[b].pos;
        Vector3 dir = B - A; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return false;
        dir.Normalize();
        // düz gidişin sonunda çıkmaz (T ucu / çıkmaz) çok yakınsa o yönde doğma: araç orada kalıcı engel olur (kuyruk kavşaklara taşar)
        int nx = ChooseNext(a, b);
        float run = StraightRunToTerminal(a, b);
        if (run < float.MaxValue && (1f - t) * Mathf.Sqrt((B - A).sqrMagnitude) + run - 6f < TermSpawnMin) return false;
        termRun = run;
        Vector3 right = Vector3.Cross(Vector3.up, dir);
        Vector3 p = Vector3.Lerp(A, B, t) + right * st.laneOffset;
        float gy;
        if (!Ground(p, out gy)) gy = p.y;
        p.y = gy - bottomLocalY + 0.04f;
        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
        transform.SetPositionAndRotation(p, rot);
        rb.position = p; rb.rotation = rot;
        Far = false;
        rb.isKinematic = false;
        speed = cruise * 0.6f;
        rb.linearVelocity = dir * speed;
        rb.angularVelocity = Vector3.zero;
        rb.linearDamping = 0f;
        next = nx;
        stunTimer = 0f; blockedTime = 0f; ignoreTimer = 0f; offRoadTime = 0f; flippedTime = 0f; steerCur = 0f;
        ignoreBody = null; stuckTime = 0f; stuckFlag = false; crossWait = 0f; committedNode = -1; stillTime = 0f;
        movedTimer = 0f; lastCheckPos = p; lastCheckTime = Time.time;
        WantsRespawn = false; wantTime = 0f; edgeTime = 0f; triedUnstick = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagMark("place/respawn");
#endif
        PlaceCount++;
        physStalledT = 0f; stepBlockT = 0f; stepLifts = 0; commitLock = 0f; lowLedgeContact = false;
        SeamClearAll("Place");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        diagStallT = 0f; diagLogged = false;
        if (diagCounted) { diagCounted = false; DiagStalledNow = Mathf.Max(0, DiagStalledNow - 1); }
#endif
        return true;
    }

    public bool Ground(Vector3 p, out float y)
    {
        Vector3 o = new Vector3(p.x, p.y + 3f, p.z);
        int n = Physics.RaycastNonAlloc(o, Vector3.down, groundHits, 30f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            var c = groundHits[i].collider;
            if (c == null) continue;
            var arb = c.attachedRigidbody;
            if (arb != null) continue;                      // araçlar / dinamik nesneler zemin sayılmaz
            if (groundHits[i].point.y > best) best = groundHits[i].point.y;
        }
        y = best;
        return !float.IsNegativeInfinity(best);
    }

    /// <summary>Aracın bulunduğu yerde başka araç / oyuncu / barikat var mı? (doğma kontrolü; sahne statikleri ve zemin sayılmaz)</summary>
    public bool AreaFree()
    {
        Vector3 half = new Vector3(halfW * 0.95f, Mathf.Max(0.2f, sizeY * 0.5f - 0.2f), halfL * 0.95f);
        Vector3 c = transform.TransformPoint(boxCenterLocal) + Vector3.up * 0.15f;
        var cols = Physics.OverlapBox(c, half, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cols.Length; i++)
        {
            var col = cols[i];
            if (col.transform.IsChildOf(transform)) continue;
            if (col.attachedRigidbody != null) return false;                       // araç / oyuncu / dinamik nesne
            if (col.GetComponentInParent<MissionObstacle>() != null) return false;  // barikat vb.
        }
        return true;
    }

    public void SetFar(bool far)
    {
        if (far == Far || rb == null) return;
        SeamClearAll("SetFar");
        if (far)
        {
            Far = true;
            rb.isKinematic = true;
            return;
        }
        // fiziğe dön: başka araçla çakışıyorsa yeniden doğ
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagMark("far->near");
#endif
        rb.isKinematic = false;
        Far = false;
        rb.linearVelocity = rb.rotation * Vector3.forward * speed;
        rb.angularVelocity = Vector3.zero;
        if (!AreaFree()) WantsRespawn = true;
    }

    // Yeniden doğma denemesi başarısız olursa araç denenen son (belki görünür) adayda kalmasın: önceki duruma dön.
    struct Saved { public Vector3 pos, vel; public Quaternion rot; public int from, to, next; public float speed, steer, stuck, termRun; public int placeCount; public bool far, wants, stuckFlag; }
    Saved saved;

    public void SaveState()
    {
        saved = new Saved
        {
            pos = rb.position, rot = rb.rotation, vel = rb.linearVelocity, from = from, to = to, next = next, speed = speed, steer = steerCur,
            stuck = stuckTime, far = Far, wants = WantsRespawn, stuckFlag = stuckFlag, termRun = termRun, placeCount = PlaceCount
        };
    }

    public void RestoreState()
    {
        SeamClearAll("RestoreState");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagMark("restore-state");
#endif
        from = saved.from; to = saved.to; next = saved.next; speed = saved.speed; steerCur = saved.steer;
        stuckTime = saved.stuck; stuckFlag = saved.stuckFlag; termRun = saved.termRun; PlaceCount = saved.placeCount;
        Far = saved.far;
        rb.isKinematic = saved.far;
        transform.SetPositionAndRotation(saved.pos, saved.rot);
        rb.position = saved.pos; rb.rotation = saved.rot;
        if (!saved.far) { rb.linearVelocity = saved.vel; rb.angularVelocity = Vector3.zero; }
        WantsRespawn = saved.wants;
        movedTimer = 0f; lastCheckPos = saved.pos; lastCheckTime = Time.time;
    }

    public float HalfLength { get { return halfL; } }

    /// <summary>
    /// Kavşakta yön değiştirme yok: geldiği yöne en yakın (en düz) kenar seçilir; yol tek devam ediyorsa (viraj) o izlenir.
    /// Rastgele dallanma / dönüş kararı yoktur. Çıkmaz uçta geri döner.
    /// </summary>
    int ChooseNext(int prev, int cur)
    {
        var nb = g.nodes[cur].nbr;
        // derece 2: yol tek devam eder (90° köşe dahil), doğal viraj sayılır
        if (nb.Count == 2)
        {
            for (int i = 0; i < nb.Count; i++) if (nb[i] != prev) return nb[i];
            return -1;
        }
        Vector3 din = g.nodes[cur].pos - g.nodes[prev].pos; din.y = 0f;
        din.Normalize();
        int pick = -1;
        float bestAng = float.MaxValue;
        for (int i = 0; i < nb.Count; i++)
        {
            if (nb[i] == prev) continue;
            Vector3 d = g.nodes[nb[i]].pos - g.nodes[cur].pos; d.y = 0f;
            float ang = Vector3.Angle(din, d);
            if (ang < bestAng) { bestAng = ang; pick = nb[i]; }
        }
        // derece 1 (çıkmaz) veya derece >= 3'te düz (<= 30°) yol yoksa -1: dönüş / U dönüşü yok, araç durup kamera dışında yeniden doğurulur
        return (pick >= 0 && bestAng <= 30f) ? pick : -1;
    }

    bool AlignedWith(int a, int b, Vector3 fwd, float minDot)
    {
        Vector3 e = g.nodes[b].pos - g.nodes[a].pos; e.y = 0f;
        fwd.y = 0f;
        if (e.sqrMagnitude < 0.01f || fwd.sqrMagnitude < 0.01f) return false;
        return Vector3.Dot(e.normalized, fwd.normalized) >= minDot;
    }

    // ------------------------------------------------------------------ sürüş
    void FixedUpdate()
    {
        if (g == null || rb == null) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;

        if (WantsRespawn) wantTime += dt; else wantTime = 0f;

        // devrildiyse / yoldan çok uzaktaysa yeniden doğma isteği
        if (transform.up.y < 0.35f) flippedTime += dt; else flippedTime = 0f;
        if (flippedTime > 3f) { WantsRespawn = true; }

        if (stunTimer > 0f)
        {
            stunTimer -= dt;
            if (stunTimer <= 0f) Recover();
            return;
        }

        Vector3 pos = rb.position;
        Vector3 A = g.nodes[from].pos, B = g.nodes[to].pos;
        Vector3 e = B - A; e.y = 0f;
        float len = e.magnitude;
        if (len < 0.1f) { Advance(); return; }
        Vector3 dirE = e / len;
        Vector3 right = Vector3.Cross(Vector3.up, dirE);
        Vector3 rel = pos - A; rel.y = 0f;
        float s = Vector3.Dot(rel, dirE);
        float lateral = Vector3.Dot(rel, right) - st.laneOffset;

        Vector3 toB = B - pos; toB.y = 0f;
        // kavşak noktasına yaklaşınca (dönüşlerde köşeyi kesen araç noktaya hiç ulaşamayabilir) sonraki kenara geç
        if (next >= 0 && (s >= len - 0.5f || toB.sqrMagnitude < 25f))
        {
            Advance();
            A = g.nodes[from].pos; B = g.nodes[to].pos;
            e = B - A; e.y = 0f; len = e.magnitude;
            if (len < 0.1f) return;
            dirE = e / len; right = Vector3.Cross(Vector3.up, dirE);
            rel = pos - A; rel.y = 0f;
            s = Vector3.Dot(rel, dirE);
            lateral = Vector3.Dot(rel, right) - st.laneOffset;
        }

        // sonraki kenar
        Vector3 dirN; float lenN;
        if (next >= 0)
        {
            Vector3 nPos = g.nodes[next].pos;
            dirN = nPos - B; dirN.y = 0f;
            lenN = dirN.magnitude;
            dirN = lenN > 0.01f ? dirN / lenN : dirE;
        }
        else { dirN = dirE; lenN = 10f; }   // düz devam eden yol yok: kenar sonunda duracak
        Vector3 rightN = Vector3.Cross(Vector3.up, dirN);

        // hedef nokta
        float look = Mathf.Lerp(st.lookahead.x, st.lookahead.y, Mathf.Clamp01(speed / 14f));
        float ahead = s + look;
        Vector3 target;
        if (ahead <= len) target = A + right * st.laneOffset + dirE * ahead;
        else target = B + rightN * st.laneOffset + dirN * Mathf.Min(ahead - len, lenN);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        dbgSteerTarget = target; dbgLookAhead = look;      // yalnızca teşhis: STUN CONTACT GEOMETRY kaydı okur
#endif

        // direksiyon
        Vector3 toT = target - pos; toT.y = 0f;
        float desiredYaw = Mathf.Atan2(toT.x, toT.z) * Mathf.Rad2Deg;
        float curYaw = rb.rotation.eulerAngles.y;
        float err = Mathf.DeltaAngle(curYaw, desiredYaw);
        float steerTarget = Mathf.Clamp(err * 0.8f, -34f, 34f);
        steerCur = Mathf.MoveTowards(steerCur, steerTarget, 140f * dt);
        float yawRate = speed * Mathf.Tan(steerCur * Mathf.Deg2Rad) / wheelBase;      // rad/s

        // hız hedefi
        float vTarget = cruise;
        float turnAng = Vector3.Angle(dirE, dirN);
        float turnV = Mathf.Lerp(cruise, st.turnSpeedKmh / 3.6f, Mathf.Clamp01((turnAng - 15f) / 60f));   // hafif kırıklarda yavaşlama yok
        float distToNode = Mathf.Max(0f, len - s);
        float brake = st.brakeDeceleration;
        vTarget = Mathf.Min(vTarget, Mathf.Sqrt(turnV * turnV + 2f * brake * 0.7f * Mathf.Max(0f, distToNode - 3f)));
        vTarget *= 1f - Mathf.Clamp01(Mathf.Abs(steerCur) / 70f);
        vTarget = Mathf.Max(vTarget, Mathf.Min(turnV, 3f));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        float dbgV0 = vTarget, dbgV1 = vTarget, dbgV2 = vTarget, dbgV3 = vTarget, dbgV4 = vTarget;   // her hız sınırlayıcıdan sonraki vTarget (teşhis)
#endif

        // trafik ışığı (TrafficSystem'in kavşak başına bağımsız 6-1-6-1 döngüsü):
        //  * yeşilde hiç yavaşlama yok,
        //  * kırmızıda durma çizgisinde (kavşak düğümünden StopLine m) dur; araç burnu kavşak kutusunun dışında kalır,
        //  * kutunun içine girmiş araç faz değişse de durmaz, çıkar,
        //  * durmaya fiziksel olarak yetmeyen araç (tam frenle bile) geçmeyi seçer ve kutu boşalana kadar ışığı o bekler.
        if (committedNode >= 0 && committedNode != to) committedNode = -1;
        if (next >= 0 && distToNode < 80f && owner.IsControlled(to))
        {
            float inside = TrafficSystem.StopLine - 3f;                       // kutuya (neredeyse) girmiş
            if (distToNode > inside && committedNode != to && owner.LightRed(to, dirE))
            {
                float gapStop = Mathf.Max(0f, distToNode - TrafficSystem.StopLine);   // çizgiyi biraz aşıp duran araç beklemeye devam eder
                if (commitLock <= 0f && speed * speed / (2f * brake) > gapStop + 1f) committedNode = to;   // duramaz: geç (fiziksel takılma sonrası kısa süre taahhüt yok)
                else vTarget = Mathf.Min(vTarget, Mathf.Sqrt(2f * brake * 0.6f * gapStop));
            }
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        dbgV1 = vTarget;
#endif

        // düz devam eden yol yok (T kavşağın sap ucu / çıkmaz): dur çizgisinde bekle, dönme.
        // WantsRespawn: TrafficSystem aracı yalnızca kamera görüşü dışındayken yeniden doğurur.
        if (next < 0)
            vTarget = Mathf.Min(vTarget, Mathf.Sqrt(2f * brake * 0.6f * Mathf.Max(0f, distToNode - 6f)));
        // Terminale (düz gidişin sonundaki çıkmaza) TermHorizon m kala araç yeniden doğma ister: sürüşünü etkilemez, TrafficSystem
        // aracı yalnızca kameradan çıktığı (görünmez olduğu) ilk anda alır. Böylece araç terminalde kalıcı engel / kuyruk başı olmadan elenir.
        termBound = termRun < float.MaxValue && distToNode + termRun - 6f < TermHorizon;
        if (termBound) WantsRespawn = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        dbgV2 = vTarget;
#endif

        bool emergency = false;
        if (!Far)
        {
            float allowed = AvoidanceSpeed(rb.rotation * Vector3.forward, out emergency);
            if (allowed < vTarget) vTarget = allowed;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dbgV3 = vTarget; dbgV4 = vTarget;
#endif

            // Kavşak kutusunu tıkama: önümde yavaş/duran HERHANGİ bir engel (NPC, oyuncu, engel nesnesi) kavşağın çıkış tarafında ya da kutunun
            // içinde duruyorsa, girersem kutuda sıkışırım ve çapraz trafiği kilitlerim: durma çizgisinde bekle. (Lider asla yok sayılmaz.)
            // Durma çizgisinde frenle durabiliyorsam uygularım; duramıyorsam sert frenle kutu kenarında kalmak yerine normal takip mesafesi belirler.
            if (leadAny && leadSpd < 1.5f && next >= 0 && committedNode != to && distToNode > TrafficSystem.StopLine - 3f && g.nodes[to].nbr.Count >= 3)
            {
                float leaderRearBeyondNode = (halfL + 0.15f + leadGap) - distToNode;       // engelin arkası düğümün ötesinde ne kadar
                if (leaderRearBeyondNode < TrafficSystem.BoxRadius + 2f * halfL + 1f)
                {
                    float gapLine = Mathf.Max(0f, distToNode - TrafficSystem.StopLine);
                    if (speed * speed / (2f * brake) <= gapLine + 1f)
                        vTarget = Mathf.Min(vTarget, Mathf.Sqrt(2f * brake * 0.6f * gapLine));
                }
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dbgV4 = vTarget;
#endif
        }

        float rate = vTarget > speed ? st.acceleration : (emergency ? brake * 1.6f : brake);
        speed = Mathf.MoveTowards(speed, vTarget, rate * dt);
        stillTime = speed < 0.5f ? stillTime + dt : 0f;

        Vector3 fwd = rb.rotation * Vector3.forward;
        if (Far)
        {
            // ucuz mod: fizik yok, yolu doğrudan izle (zemin yüksekliği korunur)
            Quaternion q = Quaternion.Euler(0f, curYaw + yawRate * Mathf.Rad2Deg * dt, 0f);
            rb.MovePosition(pos + fwd * speed * dt);
            rb.MoveRotation(q);
            return;
        }
        edgeTime += dt;
        if (edgeTime > 20f + len / 3f) { Unstick(); return; }      // hedef noktaya çok uzun süredir ulaşamıyor
        // gerçek (fiziksel) ileri hız: atamadan ÖNCE okunmalı. Komut hızı yüksekken gerçek hız ~0 ise araç fiziksel olarak engellenmiştir.
        float actualFwd = Vector3.Dot(rb.linearVelocity, fwd);
        ActualFwd = actualFwd;
        PhysicsAssist(dt, actualFwd, distToNode);
        Vector3 v = fwd * speed;
        v.y = rb.linearVelocity.y;
        rb.linearVelocity = v;
        rb.angularVelocity = new Vector3(0f, yawRate, 0f);
        // fizik adımından HEMEN ÖNCE (bu FixedUpdate'in son hız ataması sonrası) hız; çarpışma geri çağrısında "adım öncesi hız" olarak okunur.
        dbgPreStepVel = rb.linearVelocity; dbgPreStepTime = Time.fixedTime;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagTick(dt, vTarget, distToNode);
        DiagJunction(dt, dbgV0, dbgV1, dbgV2, dbgV3, dbgV4, vTarget, actualFwd, dirE);
        DiagStop(dt, dbgV0, dbgV1, dbgV2, dbgV3, dbgV4, vTarget, actualFwd, dirE, distToNode);
#endif

        // yoldan çıkma / sıkışma denetimi
        offRoadTime = Mathf.Abs(lateral) > 7f ? offRoadTime + dt : 0f;
        if (offRoadTime > 4f) WantsRespawn = true;
        if (Time.time - lastCheckTime >= 1f)
        {
            float win = Time.time - lastCheckTime;
            float moved = (pos - lastCheckPos).magnitude;
            bool tryingToMove = vTarget > 1.5f;
            movedTimer = (moved < 0.4f && tryingToMove) ? movedTimer + 1f : 0f;   // yalnızca teşhis için
            // Kümülatif sıkışma: gerçek hareket yoksa birikir; ignore / bekleme / vTarget durumundan etkilenmez, hareket edince yavaşça azalır.
            if (moved < 1f) stuckTime += win; else stuckTime = Mathf.Max(0f, stuckTime - 2f * win);
            if (moved > 2f) triedUnstick = false;
            if (stuckTime >= st.stuckTimes.x && !triedUnstick) { triedUnstick = true; Unstick(); }       // önce kurtarma
            if (stuckTime >= st.stuckTimes.x * 2f) { WantsRespawn = true; stuckFlag = true; }              // olmadıysa yeniden doğ (yalnızca kamera dışında)
            else if (stuckFlag && stuckTime < 1f)
            {
                stuckFlag = false;
                if (next >= 0 && !termBound && offRoadTime <= 4f && flippedTime <= 3f) WantsRespawn = false;   // sorun çözüldü
            }
            lastCheckPos = pos; lastCheckTime = Time.time;
        }
    }

    /// <summary>Takılı araç: en yakın yol kenarına yeniden bağlanır, engelleyen aracı kısa süre yok sayar ve yeniden hızlanır.</summary>
    void Unstick()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagMark("unstick");
#endif
        Vector3 fwd = rb.rotation * Vector3.forward;
        int a, b; float t, dist;
        if (!g.NearestEdge(rb.position, fwd, out a, out b, out t, out dist) || dist > 9f) { WantsRespawn = true; return; }
        // kavşakta en yakın kenar çapraz sokak olabilir: yalnızca araç yönüne hizalıysa yeniden bağlan (dönüş yok)
        if (AlignedWith(a, b, fwd, 0.85f)) { from = a; to = b; next = ChooseNext(a, b); termRun = StraightRunToTerminal(a, b); }
        edgeTime = 0f; blockedTime = 0f; offRoadTime = 0f; movedTimer = 0f;
        // not: öndeki aynı yönlü lideri yok sayma yok (içinden geçmez); yalnızca hızı toparla
        speed = Mathf.Max(speed, blocker != null ? 0f : 2f);
        lastCheckPos = rb.position; lastCheckTime = Time.time;
    }

    void Advance()
    {
        if (next < 0) { WantsRespawn = true; return; }   // düz devam eden yol yok: kenar değiştirme
        edgeTime = 0f;
        int prev = from;
        from = to;
        to = next;
        if (to == from) to = prev;
        next = ChooseNext(from, to);
        termRun = StraightRunToTerminal(from, to);
    }

    /// <summary>a→b kenarında b düğümünden başlayarak düz gidişle (ChooseNext zinciri) terminal düğüme olan mesafe (m).
    /// b'de düz yol yoksa 0. 400 m içinde terminal yoksa (veya döngüyse) float.MaxValue. Her kenar değişiminde bir kez hesaplanır.</summary>
    float StraightRunToTerminal(int a, int b)
    {
        float run = 0f;
        for (int steps = 0; steps < 32; steps++)
        {
            int nx = ChooseNext(a, b);
            if (nx < 0) return run;
            Vector3 d = g.nodes[nx].pos - g.nodes[b].pos; d.y = 0f;
            run += d.magnitude;
            if (run > 400f) return float.MaxValue;
            a = b; b = nx;
        }
        return float.MaxValue;
    }

    float AvoidanceSpeed(Vector3 fwd, out bool emergency)
    {
        emergency = false;
        if (ignoreTimer > 0f) ignoreTimer -= Time.fixedDeltaTime;
        float look = Mathf.Clamp(speed * 2f + st.safeGap + 6f, 12f, 45f);
        // kavşağa yaklaşırken (özellikle durma çizgisinde, hız ~0 iken) çıkış tarafındaki engeli görebilmek için menzil kutunun ötesine uzanır
        if (g.nodes[to].nbr.Count >= 3)
        {
            Vector3 toJ = g.nodes[to].pos - rb.position; toJ.y = 0f;
            float dJn = toJ.magnitude;
            if (dJn < 45f) look = Mathf.Max(look, Mathf.Min(45f, dJn + TrafficSystem.BoxRadius + 2f * halfL + 4f));
        }
        Vector3 centerW = rb.position + rb.rotation * boxCenterLocal;
        Quaternion rot = Quaternion.LookRotation(new Vector3(fwd.x, 0f, fwd.z), Vector3.up);
        Vector3 origin = centerW + rot * Vector3.forward * (halfL + 0.15f);
        Vector3 half = new Vector3(halfW * 0.9f, sizeY * 0.35f, 0.1f);
        int n = Physics.BoxCastNonAlloc(origin, half, rot * Vector3.forward, castHits, rot, look, ~0, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        Rigidbody bestBody = null;
        TrafficVehicle bestNpc = null;
        float bestDot = 1f;
        bool bestYield = false;
        Vector3 fl = fwd; fl.y = 0f;
        fl = fl.sqrMagnitude > 0.0001f ? fl.normalized : Vector3.forward;   // kendi ileri eksenim (lider hızı bu eksene izdüşürülür)
        Vector3 nodeTo = g.nodes[to].pos, nodeFrom = g.nodes[from].pos;
        float dToSq = FlatSq(rb.position - nodeTo), dFromSq = FlatSq(rb.position - nodeFrom);
        Vector3 jn = dToSq <= dFromSq ? nodeTo : nodeFrom;                    // en yakın düğüm (olası kavşak)
        bool nearJunction = (g.nodes[to].nbr.Count >= 3 && dToSq < 45f * 45f) || (g.nodes[from].nbr.Count >= 3 && dFromSq < 20f * 20f);
        bool meInside = FlatSq(rb.position - jn) < 9f * 9f;
        for (int i = 0; i < n; i++)
        {
            var h = castHits[i];
            var col = h.collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;
            var orb = col.attachedRigidbody;
            if (orb == rb) continue;
            TrafficVehicle otv = null;
            float odot = 1f;
            bool yieldCross = false;
            if (orb != null)
            {
                otv = orb.GetComponent<TrafficVehicle>();
                if (orb.isKinematic && otv == null) continue;
                if (ignoreTimer > 0f && orb == ignoreBody) continue;
                if (otv != null)
                {
                    // NPC-NPC etkileşimi yöne göre sınıflanır (oyuncu ve diğer cisimler eskisi gibi engel sayılır)
                    Vector3 of = orb.transform.forward; of.y = 0f;
                    odot = of.sqrMagnitude > 0.0001f ? Vector3.Dot(of.normalized, fl) : 1f;
                    if (odot < -0.5f) continue;                          // karşıdan gelen: ayrı şerit, birbirini engellemez
                    if (odot <= 0.5f)                                    // kesişen trafik
                    {
                        float dJ = Mathf.Sqrt(FlatSq(orb.position - jn));
                        if (nearJunction && dJ < 30f && owner.IsControlled(dToSq <= dFromSq ? to : from))
                        {
                            // ışıklı kavşak: eksenleri ışık ayırır, eski öncelik / uid / yol verme zaman aşımı devre dışı.
                            // Yalnızca kutunun içinde duran (kaza / takılı) araç normal engel sayılır; içinden geçilmez.
                            if (!(dJ < TrafficSystem.BoxRadius && otv.speed < 0.5f)) continue;
                        }
                        else if (nearJunction && dJ < 30f)
                        {
                            // kavşakta öncelik: içeride olan geçer; ikisi de içeride / dışarıdaysa küçük uid geçer (döngü oluşamaz)
                            bool oIn = dJ < 9f;
                            bool iHavePriority = (meInside && !oIn) || (meInside == oIn && uid < otv.uid);
                            if (iHavePriority) continue;
                            yieldCross = true;
                        }
                        // kavşak dışında yan duran araç (kaza / sapmış): normal engel
                    }
                    // odot > 0.5: aynı yönlü lider -> asla yok sayılmaz, takip mesafesi korunur
                }
            }
            else if (col.GetComponentInParent<MissionObstacle>() == null) continue;   // sabit sahne nesnelerini (bordür, ağaç) yok say
            if (h.distance < best) { best = h.distance; bestBody = orb; bestNpc = otv; bestDot = odot; bestYield = yieldCross; }
        }

        blocker = bestBody;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        diagCastCount = n;
        diagBestDist = best == float.MaxValue ? -1f : best;
        diagBestName = "-"; diagBestDot = 0f; diagBestIsNpc = false; diagBestKinematic = false;
        if (best != float.MaxValue)
        {
            if (bestBody != null)
            {
                diagBestName = bestBody.name;
                diagBestIsNpc = bestBody.GetComponent<TrafficVehicle>() != null;
                diagBestKinematic = bestBody.isKinematic;
                Vector3 bf = bestBody.transform.forward; bf.y = 0f;
                Vector3 mf = fwd; mf.y = 0f;
                diagBestDot = Vector3.Dot(bf.normalized, mf.normalized);
            }
            else diagBestName = "STATIC/OBSTACLE";
        }
#endif
        leadAny = false; leadVeh = bestNpc;
        if (best == float.MaxValue)
        {
            blockedTime = 0f;
            crossWait = 0f;
            leadVeh = null;
            return float.MaxValue;
        }

        // takip mesafesi: duran araçla en az safeGap (m), hareketli araçla safeGap + hız x followHeadway
        float leader = 0f;
        if (bestBody != null)
        {
            // lider hızı: kendi ileri eksenime izdüşüm (kesişen araç ~0, aynı yönlü araç gerçek hızı)
            if (bestNpc != null && bestNpc.Far) leader = Mathf.Max(0f, bestNpc.speed * Mathf.Max(0f, bestDot));   // uzak mod araçta fizik hızı yok
            else leader = Mathf.Max(0f, Vector3.Dot(bestBody.linearVelocity, fl));
        }
        leadAny = true; leadGap = best; leadSpd = leader;
        float stopGap = st.safeGap;
        float desired = stopGap + leader * st.followHeadway;
        float gap = Mathf.Max(0f, best - desired);
        float allowed = leader + Mathf.Sqrt(2f * st.brakeDeceleration * 0.6f * gap);
        if (best < desired) allowed = Mathf.Min(allowed, leader * Mathf.Clamp01((best - stopGap * 0.5f) / Mathf.Max(0.5f, desired - stopGap * 0.5f)));
        emergency = best < stopGap && speed > leader + 1f;

        if (allowed < 0.8f && speed < 1.2f) blockedTime += Time.fixedDeltaTime; else blockedTime = Mathf.Max(0f, blockedTime - Time.fixedDeltaTime * 2f);
        // Kesişen trafiğe yol verme süresi en fazla 2.5 sn. Süre dolunca yalnızca kendisi de duran (kilitlenmiş) araç yok sayılır;
        // hareket eden araç zaten kısa sürede kavşağı boşaltır. Aynı yönlü lider ve oyuncu asla yok sayılmaz.
        if (bestYield && bestNpc != null)
        {
            if (speed < 1.2f) crossWait += Time.fixedDeltaTime;
            if (crossWait >= 2.5f && bestNpc.speed < 0.5f)
            {
                ignoreBody = bestBody; ignoreTimer = 3f; crossWait = 0f;
                allowed = Mathf.Max(allowed, 3f);
                emergency = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                DiagGhostPass++;
                Debug.LogWarning("[TrafficDiag] CROSS-YIELD TIMEOUT " + name + " ignores stalled " + bestBody.name + " for 3s (visible overlap possible) at " + rb.position.ToString("F0") + " total=" + DiagGhostPass);
#endif
            }
        }
        else crossWait = 0f;
        return allowed;
    }

    static float FlatSq(Vector3 v) { return v.x * v.x + v.z * v.z; }

    // (v5) ResolveBlock kaldırıldı: aynı yönlü lideri yok sayıp içinden geçme yok. Kilitlenme çözümü: yön sınıflandırması + kavşak önceliği
    // (AvoidanceSpeed) ve kümülatif sıkışma sayacı (stuckTime).

    // ------------------------------------------------------------------ çarpışma / toparlanma
    void OnCollisionEnter(Collision c)
    {
        if (stunTimer > 0f || g == null) return;
        float v = c.relativeVelocity.magnitude;
        bool dynamicOther = c.rigidbody != null;
        // statik sahne (bordür, direk, duvar) sürtmesi sürücüyü durdurmaz; yalnızca gerçek araç / sert çarpma
        if (v < (dynamicOther ? 2.2f : 7f)) return;
        bool ground = true;
        for (int i = 0; i < c.contactCount; i++)
            if (c.GetContact(i).normal.y < 0.7f) { ground = false; break; }
        if (ground) return;
        // Fiziksel tepkisiz STATİK temas (spekülatif / teğet): itki ve hız değişimi ikisi de ~0 ise stun verilmez. Yalnızca statik; dinamik dal değişmedi.
        // Örnek yok ya da bayatsa koruma UYGULANMAZ (eski davranış).
        if (!dynamicOther && dbgPreStepTime >= 0f && Time.fixedTime - dbgPreStepTime <= 2f * Time.fixedDeltaTime + 0.001f)
        {
            float impMass = c.impulse.magnitude / Mathf.Max(0.0001f, rb.mass);
            float dV = (dbgPreStepVel - rb.linearVelocity).magnitude;
            if (impMass < 0.5f && dV < 0.5f)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogWarning("[TrafficDiag] STUN REDDEDİLDİ (statik temas, fiziksel tepki yok) " + name + " t=" + Time.time.ToString("F0") + "s collider=" + (c.collider != null ? c.collider.name : "?") +
                                 " |relV|=" + v.ToString("F2") + " impulse/mass=" + impMass.ToString("F3") + " hızFarkı(|[A]-[B]|)=" + dV.ToString("F3") + " m/s");
#endif
                return;
            }
        }
        // Açık, aynı seviyedeki yol parçası sınırına spekülatif temas (gerçek engel değil): geometri doğrulanırsa stun verilmez ve collider izlemeye alınır.
        if (!dynamicOther && SeamTrySuppress(c)) return;
        ApplyStun(c, v, dynamicOther);
    }

    /// <summary>Mevcut stun uygulaması (davranışı DEĞİŞMEDİ): OnCollisionEnter ve izlenen colliderlar için OnCollisionStay ortak kullanır.</summary>
    void ApplyStun(Collision c, float v, bool dynamicOther)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagStuns++;
        DiagMark("stun-begin");
        DiagLogStun(c, v, dynamicOther ? 2.2f : 7f);      // eşik: yukarıdaki karar koşulunun AYNI kopyası (yalnızca teşhis; karar buradan etkilenmez)
        if (!dynamicOther && c.collider is MeshCollider) DiagStunGeometry(c, v);
#endif
        stunTimer = st.stunSeconds;
        rb.linearDamping = 0.7f;
        speed = 0f;
        steerCur = 0f;
    }

    void Recover()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagMark("stun-recover");
#endif
        rb.linearDamping = 0f;
        Vector3 fwd = rb.rotation * Vector3.forward;
        int a, b; float t, dist;
        if (!g.NearestEdge(rb.position, fwd, out a, out b, out t, out dist)) { WantsRespawn = true; return; }
        // çarpışma sonrası yeniden bağlanırken çapraz sokağa geçme: hizalı değilse eski kenarı koru
        if (AlignedWith(a, b, fwd, 0.7f)) { from = a; to = b; next = ChooseNext(a, b); termRun = StraightRunToTerminal(a, b); }
        Vector3 f = rb.rotation * Vector3.forward;
        speed = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, f));
        blockedTime = 0f; offRoadTime = 0f; movedTimer = 0f;
        lastCheckPos = rb.position; lastCheckTime = Time.time;
        // yoldan çok uzakta (kaldırım üstü, bina dibi) veya ters dönmüşse yeniden doğma
        if (dist > 9f || transform.up.y < 0.6f) WantsRespawn = true;
    }

    // ------------------------------------------------------------------ açık, aynı seviyedeki yol parçası sınırı (flush seam): stun bastırma + izleme
    // KÖK NEDEN (loglarla): araç kutusunun alt yüzü yol düzlemine oturur. Yol parçalarının açık uç kenarı da aynı düzlemdedir (mesh dışa açık, komşu parça
    // tam bitişik). ContinuousSpeculative, kutunun alt ön kenarı ile bu kenar arasında YATAY normalli spekülatif temas üretir; çözücü yaklaşma hızını
    // separation/dt ile sınırlar (gerçek engel yok) ve eski kod bunu sert çarpma sayıp 2 sn stun verirdi.
    // Burada yalnızca geometrisi DOĞRULANAN temas bastırılır; herhangi bir belirsizlikte eski stun davranışı korunur.
    // Üçgen indeksi kullanılmaz; yalnızca ışın isabet noktası / normali / yüksekliği kullanılır.
    struct SeamEntry
    {
        public Collider col;
        public Vector3 d, l;                                   // doğrulama anındaki seyir yönü ve yanal yön (yatay, ortonormal)
        public float s0, sMin, sMax, lMin, lMax, y0, yLo, yHi; // sertifikalı koridor: s (d boyunca), l (yanal), yükseklik aralığı
        public Vector3 tPos, tScale, bCenter; public Quaternion tRot;   // collider dönüşüm anlık görüntüsü (değişirse koridor geçersiz)
        public float seen;
    }
    struct SeamCtx { public Vector3 d, l; public float bottomY, lc, frontS, b; public int mask; public Vector3 c, fwd, right; }   // c: kutu merkezi (dünya), fwd/right: yatay yön ve sağ vektörü (ön yüz geometrisi için)

    const int SeamCap = 4;
    const int SeamLines = 7;
    readonly SeamEntry[] seams = new SeamEntry[SeamCap];
    int seamCount;
    static readonly RaycastHit[] seamHits = new RaycastHit[16];
    static readonly float[] seamSamples = { -0.6f, -0.4f, -0.2f, 0f, 0.2f, 0.4f, 0.6f };
    static readonly float[] seamHeights = { 0.03f, 0.09f, 0.15f };
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    float seamLogNext;
    // yalnızca teşhis (SEAM CLASSIFY REJECT): SeamClassifyContact çağrısı boyunca doldurulur, karar mantığını etkilemez
    float seamFailNext;
    bool dbgHaveSeam; float dbgSeamS, dbgGap; int dbgHitSide, dbgRayN, dbgLineK;
    float dbgLat, dbgSHit, dbgSMiss, dbgFrontC;
    static readonly bool[] dbgRayHit = new bool[7];
    static readonly float[] dbgRayY = new float[7];
    static readonly Collider[] dbgOverlap = new Collider[4];
#endif

    int SeamFind(Collider c)
    {
        if (c == null) return -1;
        for (int i = 0; i < seamCount; i++) if (seams[i].col == c) return i;
        return -1;
    }

    void SeamRemoveAt(int i, string why)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.LogWarning("[TrafficDiag] SEAM MONITOR kaldırıldı/geçersiz " + name + " collider=" + (seams[i].col != null ? seams[i].col.name : "(yok edilmiş)") + " neden=" + why + " kalan=" + (seamCount - 1));
#endif
        seams[i] = seams[seamCount - 1];
        seams[seamCount - 1] = default(SeamEntry);
        seamCount--;
    }

    void SeamClearAll(string why)
    {
        if (seamCount == 0) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.LogWarning("[TrafficDiag] SEAM MONITOR tümü temizlendi " + name + " neden=" + why + " adet=" + seamCount);
#endif
        for (int i = 0; i < seamCount; i++) seams[i] = default(SeamEntry);
        seamCount = 0;
    }

    /// <summary>Yok edilmiş collider ya da 0.5 sn'dir hiç Stay görmeyen (kaçırılmış Exit) kayıtları siler.</summary>
    void SeamPurge()
    {
        float now = Time.time;
        for (int i = seamCount - 1; i >= 0; i--)
            if (seams[i].col == null) SeamRemoveAt(i, "collider yok edildi");
            else if (now - seams[i].seen > 0.5f) SeamRemoveAt(i, "0.5 sn temas güncellemesi yok (Exit kaçırılmış olabilir)");
    }

    bool SeamValid(int i)
    {
        var col = seams[i].col;
        if (col == null) return false;
        var t = col.transform;
        if ((t.position - seams[i].tPos).sqrMagnitude > 1e-4f) return false;                 // 1 cm
        if (Quaternion.Angle(t.rotation, seams[i].tRot) > 0.1f) return false;
        if ((t.lossyScale - seams[i].tScale).sqrMagnitude > 1e-6f) return false;
        if ((col.bounds.center - seams[i].bCenter).sqrMagnitude > 1e-4f) return false;
        return true;
    }

    static bool SeamInCorridor(ref SeamEntry e, Vector3 p)
    {
        float s = Vector3.Dot(p, e.d), l = Vector3.Dot(p, e.l);
        return s >= e.sMin && s <= e.sMax && l >= e.lMin && l <= e.lMax && p.y >= e.yLo && p.y <= e.yHi;
    }

    bool SeamSampleValid()
    {
        return dbgPreStepTime >= 0f && Time.fixedTime - dbgPreStepTime <= 2f * Time.fixedDeltaTime + 0.001f;
    }

    /// <summary>Ortak bağlam: seyir yönü (geçerli ön-adım hız örneğinden), yanal yön, kutu alt düzlemi, ön yüz konumu. Herhangi bir belirsizlikte false.</summary>
    bool SeamPrepare(out SeamCtx x)
    {
        x = default(SeamCtx);
        if (box == null || !SeamSampleValid()) return false;
        if (box.gameObject.layer != TrafficSystem.NpcLayer) return false;               // maske güvenli olsun (NPC katmanı dışlanır)
        Vector3 vh = new Vector3(dbgPreStepVel.x, 0f, dbgPreStepVel.z);
        if (vh.magnitude < 2f) return false;
        x.d = vh.normalized;
        Vector3 fwd = rb.rotation * Vector3.forward, fwdF = new Vector3(fwd.x, 0f, fwd.z);
        if (fwdF.sqrMagnitude < 1e-6f) return false;
        fwdF.Normalize();
        if (Vector3.Dot(fwdF, x.d) < 0.906f) return false;                               // ~25 derece
        x.l = Vector3.Cross(Vector3.up, x.d);
        x.bottomY = rb.position.y + bottomLocalY;
        Bounds bb = box.bounds;
        if (Mathf.Abs(bb.min.y - x.bottomY) > 0.03f) return false;                       // alt düzlem iki yoldan tutarlı olmalı
        x.lc = Vector3.Dot(bb.center, x.l);
        Vector3 rightF = Vector3.Cross(Vector3.up, fwdF);
        x.c = bb.center; x.fwd = fwdF; x.right = rightF;
        float ext = halfL * Mathf.Abs(Vector3.Dot(fwdF, x.d)) + halfW * Mathf.Abs(Vector3.Dot(rightF, x.d));
        x.frontS = Vector3.Dot(bb.center, x.d) + ext;
        x.b = halfW + 0.10f;
        x.mask = ~(1 << box.gameObject.layer);
        return true;
    }

    /// <summary>Verilen noktadan aşağı: NPC katmanı, tetikleyiciler, kendi collider'ları ve 'exclude' atlanır; en yakın (en üstteki) statik yüzey.
    /// RaycastNonAlloc sırasız döner: en küçük mesafe seçilir; tampon dolarsa ya da dinamik cisim isabet ederse BELİRSİZ (-1). 0 = yüzey yok, 1 = bulundu.</summary>
    int SeamTopStatic(Vector3 origin, Collider exclude, int mask, out float y, out float ny)
    {
        y = 0f; ny = 0f;
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, seamHits, 1f, mask, QueryTriggerInteraction.Ignore);
        if (n >= seamHits.Length) return -1;
        float bestD = float.MaxValue; int best = -1;
        for (int i = 0; i < n; i++)
        {
            var col = seamHits[i].collider;
            if (col == null) return -1;
            if (col == exclude || col.transform.IsChildOf(transform)) continue;
            if (col.attachedRigidbody != null) return -1;                                 // beklenmedik Rigidbody: belirsiz
            if (seamHits[i].distance < bestD) { bestD = seamHits[i].distance; best = i; }
        }
        if (best < 0) return 0;
        y = seamHits[best].point.y; ny = seamHits[best].normal.y;
        return 1;
    }

    /// <summary>YALNIZCA TEŞHİS: SeamClassifyContact reddini kodlu olarak loglar (en fazla 0.1 sn'de bir / araç) ve her zaman false döndürür. a/b/c: reddin sayısal değerleri (cond metnindeki sıra).</summary>
    bool SeamFail(string code, string cond, ref SeamCtx x, ContactPoint cp, MeshCollider mc, float a, float b, float c)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Time.time >= seamFailNext)
        {
            seamFailNext = Time.time + 0.1f;
            var sb = new System.Text.StringBuilder(640);
            sb.Append("[TrafficDiag] SEAM CLASSIFY REJECT ").Append(code).Append(" | koşul: ").Append(cond).Append(" | değerler a=").Append(a.ToString("F4")).Append(" b=").Append(b.ToString("F4")).Append(" c=").Append(c.ToString("F4"));
            sb.Append("\n  araç=").Append(name).Append(" t=").Append(Time.time.ToString("F2")).Append("s collider=").Append(mc != null ? mc.name : "?");
            sb.Append("\n  temas nokta=").Append(cp.point.ToString("F3")).Append(" normal=").Append(cp.normal.ToString("F3")).Append(" separation=").Append(cp.separation.ToString("F4"));
            sb.Append("\n  d=").Append(x.d.ToString("F3")).Append(" ps=").Append(Vector3.Dot(cp.point, x.d).ToString("F3")).Append(" pl=").Append(Vector3.Dot(cp.point, x.l).ToString("F3")).Append(" bottomY=").Append(x.bottomY.ToString("F3"))
              .Append(" hRel=").Append((cp.point.y - x.bottomY).ToString("F3")).Append(" lc=").Append(x.lc.ToString("F3")).Append(" b=").Append(x.b.ToString("F3")).Append(" frontS=").Append(x.frontS.ToString("F3"));
            if (dbgHaveSeam) sb.Append("\n  seamS=").Append(dbgSeamS.ToString("F3")).Append(" frontAtContact=").Append(dbgFrontC.ToString("F3")).Append(" (global frontS=").Append(x.frontS.ToString("F3")).Append(") gap=").Append(dbgGap.ToString("F3")).Append(" separation=").Append(cp.separation.ToString("F4")).Append(" hitSide=").Append(dbgHitSide);
            if (dbgRayN > 0)
            {
                sb.Append("\n  7 örnek ışın (seyir ekseni, ps'ye göre ofset: H=isabet y / M=ıska):");
                for (int i = 0; i < dbgRayN; i++)
                    sb.Append(" [").Append(seamSamples[i].ToString("F1")).Append(dbgRayHit[i] ? " H y=" + dbgRayY[i].ToString("F3") : " M").Append("]");
            }
            if (dbgLineK >= 0) sb.Append("\n  yanal çizgi k=").Append(dbgLineK).Append(" lat=").Append(dbgLat.ToString("F3")).Append(" sHit=").Append(dbgSHit.ToString("F3")).Append(" sMiss=").Append(dbgSMiss.ToString("F3"));
            Debug.LogWarning(sb.ToString());
        }
#endif
        return false;
    }

    /// <summary>
    /// Tek bir (zemin dışı) temasın, temas edilen MeshCollider'ın YUKARI BAKAN yüzeyinin açık sınır kenarında olduğunu ve yüzeyin komşu bir statik parçayla
    /// aynı yükseklikte devam ettiğini doğrular; ayrıca kutu genişliği boyunca dikey engel olmadığını tarar. Başarılıysa sertifikalı koridoru döndürür.
    /// Seyir yönü d = geçerli ön-adım hız yönü (kutunun gittiği yön). Normalin işareti kullanılmaz (yalnızca |dot|).
    /// </summary>
    bool SeamClassifyContact(ref SeamCtx x, ContactPoint cp, MeshCollider mc, out SeamEntry e)
    {
        e = default(SeamEntry);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        dbgHaveSeam = false; dbgRayN = 0; dbgLineK = -1;
#endif
        if (Mathf.Abs(cp.normal.y) > 0.3f) return SeamFail("R01", "|normal.y|>0.3 (a=normal.y)", ref x, cp, mc, cp.normal.y, 0f, 0f);
        Vector3 nH = new Vector3(cp.normal.x, 0f, cp.normal.z);
        if (nH.sqrMagnitude < 1e-6f) return SeamFail("R02", "yatay normal ~0 (a=sqrMag)", ref x, cp, mc, nH.sqrMagnitude, 0f, 0f);
        nH.Normalize();
        if (Mathf.Abs(Vector3.Dot(nH, x.d)) < 0.9f) return SeamFail("R03", "|dot(nH,d)|<0.9 (a=|dot|)", ref x, cp, mc, Mathf.Abs(Vector3.Dot(nH, x.d)), 0f, 0f);   // normal seyir eksenine paralel olmalı
        float hRel = cp.point.y - x.bottomY;
        if (hRel < -0.05f || hRel > 0.06f) return SeamFail("R04", "hRel dışında [-0.05,0.06] (a=hRel)", ref x, cp, mc, hRel, 0f, 0f);   // temas kutu alt düzleminde
        float ps = Vector3.Dot(cp.point, x.d), pl = Vector3.Dot(cp.point, x.l);

        // 1) sınırı yalnızca temas edilen collider üzerinde bul (7 ışın, seyir ekseni boyunca)
        int hits = 0, transitions = 0, firstChange = -1; bool prev = false, firstHit = false; float ySum = 0f, yFirst = 0f;
        for (int k = 0; k < seamSamples.Length; k++)
        {
            Vector3 o = x.d * (ps + seamSamples[k]) + x.l * pl; o.y = x.bottomY + 0.5f;
            RaycastHit h; bool hit = mc.Raycast(new Ray(o, Vector3.down), out h, 1f);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dbgRayN = k + 1; dbgRayHit[k] = hit; dbgRayY[k] = hit ? h.point.y : float.NaN;
#endif
            if (k == 0) firstHit = hit; else if (hit != prev) { transitions++; if (firstChange < 0) firstChange = k; }
            prev = hit;
            if (!hit) continue;
            if (h.normal.y < 0.95f) return SeamFail("R05", "örnek ışın normal.y<0.95 (a=normal.y b=k)", ref x, cp, mc, h.normal.y, k, 0f);   // yukarı bakan düz yüzey değil
            if (hits == 0) yFirst = h.point.y; else if (Mathf.Abs(h.point.y - yFirst) > 0.02f) return SeamFail("R06", "örnek ışın y farkı>0.02 (a=y b=yFirst c=k)", ref x, cp, mc, h.point.y, yFirst, k);
            ySum += h.point.y; hits++;
        }
        if (transitions != 1 || hits < 2 || seamSamples.Length - hits < 2) return SeamFail("R07", "geçiş!=1 ya da isabet<2 ya da ıska<2 (a=transitions b=hits c=misses)", ref x, cp, mc, transitions, hits, seamSamples.Length - hits); // tek geçiş, iki yanda en az 2 örnek
        float y0 = ySum / hits;
        if (Mathf.Abs(y0 - x.bottomY) > 0.05f) return SeamFail("R08", "|y0-bottomY|>0.05 (a=y0 b=bottomY)", ref x, cp, mc, y0, x.bottomY, 0f);
        int hitSide = firstHit ? -1 : 1;                                                   // -1: collider yüzeyi sınırın gerisinde (küçük s), +1: ilerisinde
        // sınır konumu: yalnızca kurulmuş [örnek(firstChange-1), örnek(firstChange)] aralığında ikiye bölme (aynı ışın kuralı, aynı collider).
        // transitions==1 olduğundan firstChange'den önceki tüm örneklerin durumu firstHit'e eşit, sonrakilerin tersidir.
        float bsA = seamSamples[firstChange - 1], bsB = seamSamples[firstChange];
        for (int bsIt = 0; bsIt < 8; bsIt++)                                               // 0.2 m / 2^8 ≈ 0.8 mm
        {
            float bsM = 0.5f * (bsA + bsB);
            Vector3 bsO = x.d * (ps + bsM) + x.l * pl; bsO.y = x.bottomY + 0.5f;
            RaycastHit bsH;
            bool bsHit = mc.Raycast(new Ray(bsO, Vector3.down), out bsH, 1f);
            if (bsHit == firstHit) bsA = bsM; else bsB = bsM;
        }
        float sT = 0.5f * (bsA + bsB);
        float seamS = ps + sT;

        // 2) sınır aracın ön yüzünün hemen önünde ve separation ile tutarlı olmalı
        // ön yüz, temasın yanal konumunda ölçülür: ön yüz noktaları C + halfL*fwd + t*right (|t|<=halfW); t temas noktasının right eksenindeki konumu.
        // d üzerindeki izdüşümü: C·d + halfL*(fwd·d) + t*(right·d). (fwd·d >= 0.906 SeamPrepare'de garanti: seyir yönüne bakan yüz = +fwd yüzü.)
        float frontT = Mathf.Clamp(Vector3.Dot(cp.point - x.c, x.right), -halfW, halfW);
        float frontC = Vector3.Dot(x.c, x.d) + halfL * Vector3.Dot(x.fwd, x.d) + frontT * Vector3.Dot(x.right, x.d);
        float gap = seamS - frontC;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        dbgHaveSeam = true; dbgSeamS = seamS; dbgGap = gap; dbgHitSide = hitSide; dbgFrontC = frontC;
#endif
        if (gap < -0.05f || gap > 0.30f) return SeamFail("R09", "gap dışında [-0.05,0.30] (a=gap b=seamS c=frontAtContact)", ref x, cp, mc, gap, seamS, frontC);
        if (Mathf.Abs(gap - Mathf.Max(0f, cp.separation)) > 0.15f) return SeamFail("R10", "|gap-max(0,separation)|>0.15 (a=gap b=separation c=|fark|)", ref x, cp, mc, gap, cp.separation, Mathf.Abs(gap - Mathf.Max(0f, cp.separation)));

        // 3-5) kutu genişliği + 0.10 m boyunca 7 yanal çizgi: (3) collider'da sınır dik mi, (4) komşu statik yüzey aynı yükseklikte mi, (5) dikey engel yok mu
        float step = 2f * x.b / (SeamLines - 1);
        float sHit = seamS + hitSide * 0.2f, sMiss = seamS - hitSide * 0.2f;
        for (int k = 0; k < SeamLines; k++)
        {
            float lat = x.lc - x.b + k * step;
            RaycastHit h;
            Vector3 oh = x.d * sHit + x.l * lat; oh.y = x.bottomY + 0.5f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            dbgLineK = k; dbgLat = lat; dbgSHit = sHit; dbgSMiss = sMiss;
#endif
            bool hitOk = mc.Raycast(new Ray(oh, Vector3.down), out h, 1f);
            if (!hitOk) return SeamFail("R11a", "(3) sınır-tarafı ışını collider'ı ıskaladı (a=k b=lat c=sHit)", ref x, cp, mc, k, lat, sHit);
            if (h.normal.y < 0.95f) return SeamFail("R11b", "(3) sınır-tarafı ışın normal.y<0.95 — bordür/eğim olabilir (a=normal.y b=y c=lat)", ref x, cp, mc, h.normal.y, h.point.y, lat);
            if (Mathf.Abs(h.point.y - y0) > 0.02f) return SeamFail("R11c", "(3) sınır-tarafı ışın |y-y0|>0.02 (a=y b=y0 c=lat)", ref x, cp, mc, h.point.y, y0, lat);
            Vector3 om = x.d * sMiss + x.l * lat; om.y = x.bottomY + 0.5f;
            if (mc.Raycast(new Ray(om, Vector3.down), out h, 1f)) return SeamFail("R12", "(3) ıska-tarafı ışını collider'a İSABET etti — sınır bu yanal çizgide dik değil (a=k b=lat c=sMiss)", ref x, cp, mc, k, lat, sMiss);
            for (int m = 1; m <= 2; m++)
            {
                Vector3 on = x.d * (seamS - hitSide * 0.5f * m) + x.l * lat; on.y = x.bottomY + 0.5f;
                float yy, ny;
                int tsr = SeamTopStatic(on, mc, x.mask, out yy, out ny);
                if (tsr != 1) return SeamFail("R13a", "(4) komşu statik yüzey bulunamadı/belirsiz; durum -1=belirsiz 0=yüzey yok (a=durum b=m c=lat)", ref x, cp, mc, tsr, m, lat);
                if (ny < 0.95f) return SeamFail("R13b", "(4) komşu statik yüzey normal.y<0.95 (a=ny b=m c=lat)", ref x, cp, mc, ny, m, lat);
                if (Mathf.Abs(yy - y0) > 0.02f) return SeamFail("R13c", "(4) komşu statik yüzey |y-y0|>0.02 (a=yy b=y0 c=m)", ref x, cp, mc, yy, y0, m);
            }
            for (int q = 0; q < seamHeights.Length; q++)
            {
                Vector3 oo = x.d * (seamS - 0.3f) + x.l * lat; oo.y = y0 + seamHeights[q];
                if (Physics.CheckSphere(oo, 0.02f, x.mask, QueryTriggerInteraction.Ignore))   // ışın geometrinin içinden başlar: belirsiz
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (Time.time >= seamFailNext)
                    {
                        int on2 = Physics.OverlapSphereNonAlloc(oo, 0.02f, dbgOverlap, x.mask, QueryTriggerInteraction.Ignore);
                        if (on2 > 0 && dbgOverlap[0] != null) Debug.LogWarning("[TrafficDiag] SEAM CLASSIFY REJECT R14 çakışan collider=" + dbgOverlap[0].name + " (" + on2 + " adet) nokta=" + oo.ToString("F3"));
                    }
#endif
                    return SeamFail("R14", "(5) CheckSphere geometri içinde (a=yükseklik-ofseti b=lat c=y)", ref x, cp, mc, seamHeights[q], lat, oo.y);
                }
                RaycastHit vh;
                if (Physics.Raycast(oo, x.d, out vh, 0.9f, x.mask, QueryTriggerInteraction.Ignore))    // herhangi bir dikey engel
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    if (Time.time >= seamFailNext) Debug.LogWarning("[TrafficDiag] SEAM CLASSIFY REJECT R15 dikey engel collider=" + (vh.collider != null ? vh.collider.name : "?") + " mesafe=" + vh.distance.ToString("F3") + " nokta=" + vh.point.ToString("F3") + " normal=" + vh.normal.ToString("F3"));
#endif
                    return SeamFail("R15", "(5) yatay ışın dikey engele çarptı (a=yükseklik-ofseti b=mesafe c=lat)", ref x, cp, mc, seamHeights[q], vh.distance, lat);
                }
            }
        }

        var tr = mc.transform;
        e.col = mc; e.d = x.d; e.l = x.l;
        e.s0 = seamS; e.sMin = seamS - 0.30f; e.sMax = seamS + 0.60f;                     // yatay ışınların taradığı aralık
        e.lMin = x.lc - x.b; e.lMax = x.lc + x.b;
        e.y0 = y0; e.yLo = y0 - 0.06f; e.yHi = y0 + 0.15f;
        e.tPos = tr.position; e.tRot = tr.rotation; e.tScale = tr.lossyScale; e.bCenter = mc.bounds.center;
        e.seen = Time.time;
        return true;
    }

    /// <summary>OnCollisionEnter'da, mevcut kontrollerden SONRA: tüm zemin dışı temaslar doğrulanırsa kayıt eklenir ve stun verilmez (true).
    /// Her belirsizlik / kapasite doluluğu / örnek yok => false (eski stun davranışı).</summary>
    bool SeamTrySuppress(Collision c)
    {
        var mc = c.collider as MeshCollider;
        if (mc == null || mc.convex || mc.isTrigger) return false;
        SeamPurge();
        int old = SeamFind(mc);
        if (old >= 0) SeamRemoveAt(old, "aynı collider için yinelenen Enter: eski kayıt açıkça kaldırıldı");
        if (seamCount >= SeamCap)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning("[TrafficDiag] SEAM MONITOR kapasitesi dolu (" + SeamCap + ") " + name + " collider=" + mc.name + " -> bastırma yok, eski stun davranışı");
#endif
            return false;
        }
        SeamCtx x;
        if (!SeamPrepare(out x)) return false;
        SeamEntry first = default(SeamEntry); bool haveFirst = false; int nonGround = 0;
        for (int i = 0; i < c.contactCount; i++)
        {
            var cp = c.GetContact(i);
            if (cp.normal.y >= 0.7f) continue;                                             // zemin teması
            if (++nonGround > 6) return false;                                             // çok temas: belirsiz
            if (haveFirst && SeamInCorridor(ref first, cp.point)) continue;                // aynı sertifikalı koridor içinde
            SeamEntry e;
            if (!SeamClassifyContact(ref x, cp, mc, out e)) return false;                  // herhangi bir temas doğrulanamazsa HİÇBİRİ bastırılmaz
            if (!haveFirst) { first = e; haveFirst = true; }
        }
        if (!haveFirst) return false;
        seams[seamCount++] = first;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.LogWarning("[TrafficDiag] STUN SUPPRESSED (open flush boundary) " + name + " t=" + Time.time.ToString("F1") + "s collider=" + mc.name + " |relV|=" + c.relativeVelocity.magnitude.ToString("F2") +
                         " impulse/mass=" + (c.impulse.magnitude / Mathf.Max(0.0001f, rb.mass)).ToString("F2") + " |[A]-[B]|=" + (dbgPreStepVel - rb.linearVelocity).magnitude.ToString("F2") +
                         " | yüzey y0=" + first.y0.ToString("F3") + " sınır s0=" + first.s0.ToString("F2") + " koridor s[" + first.sMin.ToString("F2") + "," + first.sMax.ToString("F2") + "] l[" + first.lMin.ToString("F2") + "," + first.lMax.ToString("F2") + "] y[" +
                         first.yLo.ToString("F3") + "," + first.yHi.ToString("F3") + "] | izlenen=" + seamCount);
#endif
        return true;
    }

    /// <summary>İzlenen collider ile temas sürerken (OnCollisionStay): sertifikalı koridor İÇİNDEKİ temaslar yok sayılır; dışındakiler Enter ile AYNI karara
    /// (statik eşik 7 m/s toplam hız, zemin dışı temas, tepkisizlik koruması, doğrulanamayan temas) tabi tutulur ve gerçek çarpmada mevcut stun uygulanır.
    /// Toplam hız: geçerli ön-adım hız örneğinin büyüklüğü (statik cisim için göreli hız); örnek yoksa/bayatsa Enter'daki gibi Collision.relativeVelocity.</summary>
    void SeamMonitorStay(Collision c)
    {
        if (seamCount == 0 || stunTimer > 0f || g == null) return;
        int idx = SeamFind(c.collider);
        if (idx < 0) return;
        if (!SeamValid(idx)) { SeamRemoveAt(idx, "collider dönüşümü / referansı değişti: koridor geçersiz"); return; }
        seams[idx].seen = Time.time;
        SeamPurge();
        idx = SeamFind(c.collider);
        if (idx < 0) return;

        bool sample = SeamSampleValid();
        float spd = sample ? dbgPreStepVel.magnitude : c.relativeVelocity.magnitude;
        if (spd < 7f) return;                                                              // mevcut statik eşik (değişmedi)
        if (sample)
        {
            float impMass = c.impulse.magnitude / Mathf.Max(0.0001f, rb.mass);
            float dV = (dbgPreStepVel - rb.linearVelocity).magnitude;
            if (impMass < 0.5f && dV < 0.5f) return;                                       // fiziksel tepkisiz temas (Enter ile aynı koruma)
        }
        SeamCtx x = default(SeamCtx); bool ctxTried = false, ctxOk = false;
        for (int i = 0; i < c.contactCount; i++)
        {
            var cp = c.GetContact(i);
            if (cp.normal.y >= 0.7f) continue;
            if (SeamInCorridor(ref seams[idx], cp.point))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (Time.time >= seamLogNext) { seamLogNext = Time.time + 0.5f; Debug.LogWarning("[TrafficDiag] SEAM izlenen temas yok sayıldı " + name + " collider=" + c.collider.name + " nokta=" + cp.point.ToString("F2") + " |A|=" + spd.ToString("F1")); }
#endif
                continue;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Time.time >= seamLogNext)
            {
                seamLogNext = Time.time + 0.5f;
                Debug.LogWarning("[TrafficDiag] SEAM koridor doğrulaması BAŞARISIZ (temas koridor dışında) " + name + " collider=" + c.collider.name + " nokta=" + cp.point.ToString("F3") + " normal=" + cp.normal.ToString("F2") +
                                 " s=" + Vector3.Dot(cp.point, seams[idx].d).ToString("F2") + " l=" + Vector3.Dot(cp.point, seams[idx].l).ToString("F2") + " | koridor s[" + seams[idx].sMin.ToString("F2") + "," + seams[idx].sMax.ToString("F2") + "] l[" +
                                 seams[idx].lMin.ToString("F2") + "," + seams[idx].lMax.ToString("F2") + "] y[" + seams[idx].yLo.ToString("F3") + "," + seams[idx].yHi.ToString("F3") + "] |A|=" + spd.ToString("F1") + " relV=" + c.relativeVelocity.magnitude.ToString("F1"));
            }
#endif
            var mc = c.collider as MeshCollider;
            if (sample && mc != null && !mc.convex)
            {
                if (!ctxTried) { ctxTried = true; ctxOk = SeamPrepare(out x); }
                SeamEntry tmp;
                if (ctxOk && SeamClassifyContact(ref x, cp, mc, out tmp)) continue;       // başka bir açık-düz-sınır kenarı: engel değil
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.LogWarning("[TrafficDiag] SEAM izlenen collider: gerçek çarpma -> stun " + name + " collider=" + c.collider.name + " |A|=" + spd.ToString("F1") + " örnek=" + sample);
#endif
            ApplyStun(c, spd, false);
            return;
        }
    }

    void OnCollisionExit(Collision c)
    {
        if (seamCount == 0) return;
        int i = SeamFind(c.collider);
        if (i >= 0) SeamRemoveAt(i, "OnCollisionExit");
    }

    void OnDisable()
    {
        SeamClearAll("OnDisable");
    }
    // ------------------------------------------------------------------ fiziksel engel: alçak yol parçası basamağı (yaya geçidi vb.)
    // KÖK NEDEN: araç tek bir BoxCollider ile (alt yüzü yola oturur) sürülür. Yaya geçidi (RoadMarkings/Street 8 Prefab/street, katman 8) yol yüzeyinden
    // yalnızca 1.2 cm yüksekte duran, sıfır kalınlıklı bir MeshCollider düzlemidir (CityBuilder: roadY + 0.012). Kutunun alt ön kenarı bu düzlemin kenarına
    // çarpınca temas normali YATAY çıkar (kenar teması); hızı doğrudan atandığı için araç bu "duvarı" aşacak dikey itki bulamaz, komut hızı 9-13 m/s
    // iken gerçek hız 0'da kalır (kavşağın ~13-15 m önünde). Çarpışma ASLA kapatılmaz: yalnızca, düşük (StepMax altı) statik bir kenara dayanan araç
    // çok küçük adımlarla (StepLift) yukarı kaldırılır; yüksek engel (bordür, duvar) aynen engel olarak kalır.
    public const float StepMax = 0.14f, StepLift = 0.035f;
    public float ActualFwd { get; private set; }                  // son fizik adımındaki gerçek ileri hız
    public float PhysStalledTime { get { return physStalledT; } } // komut hızı > 2 iken gerçek hızın < 0.3 kaldığı süre
    public static int DiagStepAssists;
    float physStalledT, stepBlockT, stepCooldown, commitLock; int stepLifts;
    bool lowLedgeContact; string ledgeName;

    void OnCollisionStay(Collision c)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DiagContact(c);
#endif
        if (c.rigidbody != null || rb == null || Far) return;      // yalnızca statik yol / sahne parçaları (araç, oyuncu, dinamik cisim değil)
        SeamMonitorStay(c);
        Vector3 f = rb.rotation * Vector3.forward;
        float bottomY = rb.position.y + bottomLocalY;
        for (int i = 0; i < c.contactCount; i++)
        {
            var cp = c.GetContact(i);
            if (Mathf.Abs(cp.normal.y) > 0.4f) continue;                                   // zemin teması (yukarı bakan normal)
            if (Mathf.Abs(Vector3.Dot(cp.normal, f)) < 0.3f) continue;                     // gidiş yönüne dik değil: yan sürtme
            float h = cp.point.y - bottomY;
            if (h > StepMax || h < -0.06f) continue;                                       // alçak değil: gerçek engel
            lowLedgeContact = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var t = c.collider.transform; string path = t.name;
            for (int k = 0; k < 3 && t.parent != null; k++) { t = t.parent; path = t.name + "/" + path; }
            ledgeName = path + " layer=" + c.collider.gameObject.layer + " normal=" + cp.normal.ToString("F2") + " h=" + h.ToString("F3");
            ledgeCol = c.collider; dbgLowLedgeT = Time.time;
#endif
            return;
        }
    }

    /// <summary>Her fizik adımında: basamak yardımı + gerçek hız temelli takılma sayacı + (takılıysa) kavşak taahhüdünü bırakma.</summary>
    void PhysicsAssist(float dt, float actual, float distToNode)
    {
        if (commitLock > 0f) commitLock -= dt;
        if (stepCooldown > 0f) stepCooldown -= dt;
        bool blocked = speed > 2f && actual < 0.3f;
        physStalledT = blocked ? physStalledT + dt : 0f;
        if (!blocked) { stepBlockT = 0f; stepLifts = 0; }

        if (blocked && lowLedgeContact && stepCooldown <= 0f && stepLifts < 4)
        {
            stepBlockT += dt;
            if (stepBlockT >= 0.03f)                                   // ~2 fizik adımı: yaya geçidi kenarında takılıp duraksama (hitch) süresini kısaltır
            {
                rb.position = rb.position + Vector3.up * StepLift;     // kenarın üstüne çık; hız zaten her adım yeniden atanır
                stepLifts++; stepCooldown = 0.06f; DiagStepAssists++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (ledgeCol != null)
                {
                    EntityId id = ledgeCol.GetEntityId(); int n;
                    DiagLedgeHits.TryGetValue(id, out n); DiagLedgeHits[id] = n + 1;
                    if (!DiagLedgeNames.ContainsKey(id)) DiagLedgeNames[id] = ledgeName + " boundsSize=" + ledgeCol.bounds.size.ToString("F2") + " (size.y=" + ledgeCol.bounds.size.y.ToString("F3") + " ince düzlem mi?)";
                }
                if (Time.time > diagStepNext)
                {
                    diagStepNext = Time.time + 1f;
                    Debug.LogWarning("[TrafficDiag] PHYSICAL BLOCK (alçak kenar) " + name + ": komut " + speed.ToString("F1") + " gerçek " + actual.ToString("F1") + " collider=" + ledgeName +
                                     " -> basamak yardımı +" + StepLift.ToString("F3") + " m (" + stepLifts + "/4) toplam=" + DiagStepAssists);
                }
#endif
            }
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 4 kaldırma bittiği halde hâlâ takılı mı (yardım temas sorununu çözmedi): bölüm başına bir kez sayılır
        if (!blocked) diagExhaustedFlag = false;
        else if (stepLifts >= 4 && physStalledT > 0.5f && !diagExhaustedFlag) { diagExhaustedFlag = true; DiagAssistExhausted++; }
#endif
        lowLedgeContact = false;                                          // OnCollisionStay her adım yeniden işaretler

        // Fiziksel olarak ilerleyemeyen araç "kavşaktan geçmeyi taahhüt etmiş" sayılmaz: kutuya girmeyecek, çakışan yeşil bekletilmez.
        // Taahhüt bırakılınca araç normal kırmızı kuralıyla durur; 3 sn içinde yeniden taahhüt etmez (gidip gelme olmasın).
        if (committedNode >= 0 && physStalledT > 1f && distToNode > TrafficSystem.StopLine - 3f)
        {
            committedNode = -1; commitLock = 3f;
        }
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    float diagStepNext;
    // ------------------------------------------------------------------ TEŞHİS
    /// <summary>Araç 6 sn'den uzun süredir (&lt;0.5 m/s) duruyorsa bir kez, sonra her 20 sn'de bir durum yazar.</summary>
    void DiagTick(float dt, float vTarget, float distToNode)
    {
        diagVTarget = vTarget;
        float vel = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude;
        if (vel < 0.5f && stunTimer <= 0f) diagStallT += dt;
        else if (vel > 1.5f) { diagStallT = 0f; diagLogged = false; }

        bool stalled = diagStallT > 6f;
        if (stalled && !diagCounted) { diagCounted = true; DiagStalledNow++; }
        else if (!stalled && diagCounted) { diagCounted = false; DiagStalledNow = Mathf.Max(0, DiagStalledNow - 1); }
        if (!stalled) return;

        if (!diagLogged || Time.time - diagLastLogT > 20f)
        {
            string tag = diagLogged ? "STILL STALLED" : "STALLED";
            diagLogged = true; diagLastLogT = Time.time;
            DiagLog(tag, vel, vTarget, distToNode);
        }
    }

    // ---- v12: dur-kalk teşhisi. "Hareketten durmaya" geçen HER araç (gerçek hız > 3 m/s iken son 2.5 sn içinde < 0.5 m/s'ye düşen) için ilk sınırlayan
    // aşama sınıflandırılır ve sayılır; özet [Traffic] günlüğüne (15 sn) eklenir. "LEADER-MOVING" (öndeki hareketliyken durmak), "KEEP-CLEAR",
    // "PHYSICAL" ve "BASE" olayları ayrıca tek tek yazılır: bunlar gereksiz duruş adaylarıdır. RED ve LEADER-STOPPED meşru bekleyişlerdir.
    public static readonly int[] DiagStopCounts = new int[9];
    static readonly string[] DiagStopNames = { "RED/YELLOW", "LEADER-STOPPED", "LEADER-MOVING", "KEEP-CLEAR", "TERMINAL", "BASE", "PHYSICAL", "OTHER", "POST-TRANSITION" };
    static float diagStopGlobalNext;
    float diagMovedT = 99f; bool diagStopDone;

    public static string DiagStopSummaryAndReset()
    {
        var sb = new System.Text.StringBuilder("dur-kalk (hareketten duruşa): ");
        for (int i = 0; i < DiagStopCounts.Length; i++) { sb.Append(DiagStopNames[i]).Append('=').Append(DiagStopCounts[i]); if (i < DiagStopCounts.Length - 1) sb.Append(' '); DiagStopCounts[i] = 0; }
        sb.Append(" | sert çarpma sersemletmesi (stun) toplam=").Append(DiagStuns).Append(" | basamak yardımı toplam=").Append(DiagStepAssists).Append(", 4/4 bitip hâlâ takılı=").Append(DiagAssistExhausted);
        // en sık kaldırılan collider'lar (aynı collider mı sürekli engelliyor?)
        int printed = 0;
        var used = new System.Collections.Generic.HashSet<EntityId>();
        while (printed < 3)
        {
            EntityId bestId = default(EntityId); int best = 0;
            foreach (var kv in DiagLedgeHits) if (!used.Contains(kv.Key) && kv.Value > best) { best = kv.Value; bestId = kv.Key; }
            if (best == 0) break;
            used.Add(bestId); printed++;
            sb.Append("\n    en çok kaldırılan #").Append(printed).Append(": ").Append(best).Append(" kez, ").Append(DiagLedgeNames.ContainsKey(bestId) ? DiagLedgeNames[bestId] : "?");
        }
        if (printed == 0) sb.Append(" (henüz alçak-kenar kaldırma yok)");
        return sb.ToString();
    }

    // Sınıflandırma: aşama sınırlarından biri (<1 m/s) etkinse o aşama. "Sınırlayıcı belleği": araç yavaşlarken sınırlayıcı kalkıp komut hızı yeniden yükselse de
    // (gerçek hız henüz 0) duruşun SEBEBİ son 0.5 sn içindeki sınırlayıcıdır; yalnızca hiçbir sınırlayıcı yokken komut hedefi > 2 m/s ve gerçek hız < 0.5 ise PHYSICAL.
    int DiagClassify(float v0, float v1, float v2, float v3, float v4)
    {
        if (v0 < 1f) return 5;
        if (v1 < 1f) return 0;
        if (v2 < 1f) return 4;
        if (v3 < 1f) return (leadAny && leadSpd >= 0.5f) ? 2 : 1;
        if (v4 < 1f) return 3;
        return -1;
    }
    int diagLimCls = -1; float diagLimT = -99f, diagLimLeadSpd, diagLimLeadGap; string diagLimLeader = "-";

    // ---- v15: durum geçişi işaretleri + hız yazıcıları. Hız/konum yazan TÜM yerler TrafficVehicle içindedir (Place, SetFar, RestoreState, FixedUpdate atama,
    // stun/Recover); bu işaretler "son geçiş" zamanını tutar. Duruş olayı bir geçişten hemen sonra ise (stun bitişi, Far->near, yeniden doğma, Unstick)
    // ayrı bir sınıfa (POST-TRANSITION) yazılır: FixedUpdate bu durumlarda erken döndüğü için DiagStop çağrılmaz ve "hareketli" sayacı bayat kalır.
    public static int DiagStuns;
    float diagTransT = -99f; string diagTransWhat = "-";
    float diagPrevAssignedSpd = -1f, diagPrevT; Vector3 diagPrevPos; bool diagHavePrev;
    void DiagMark(string what) { diagTransT = Time.time; diagTransWhat = what; diagHavePrev = false; }

    string RbState()
    {
        return "isKinematic=" + rb.isKinematic + " sleeping=" + rb.IsSleeping() + " mass=" + rb.mass.ToString("F0") + " linearDamping=" + rb.linearDamping.ToString("F2") + " angularDamping=" + rb.angularDamping.ToString("F2") +
               " constraints=" + rb.constraints + " interp=" + rb.interpolation + " cdm=" + rb.collisionDetectionMode + " useGravity=" + rb.useGravity + " Far=" + Far + " stun=" + stunTimer.ToString("F1") +
               " velocity=" + rb.linearVelocity.ToString("F2") + " angVel=" + rb.angularVelocity.ToString("F2") + " pos=" + rb.position.ToString("F2");
    }

    /// <summary>
    /// Sert çarpma (OnCollisionEnter -> stun) olayı başına TEK yapılandırılmış blok. Yalnızca teşhis: stun kararını etkilemez.
    /// İŞARET KURALI: ContactPoint.normal, diğer collider'ın yüzeyinden BU araca doğru (yüzeyin dışına) bakar. Collision.relativeVelocity'nin yönü Unity
    /// belgesinde "iki cismin göreli doğrusal hızı" diye geçer ve işareti (hangi cisme göre) belgelenmemiştir; bu yüzden hem ham Dot(relV, normal) hem de
    /// istenen closing = -Dot(relV, normal) hem de |Dot| yazılır. Sonraki logda duvara dik çarpma durumunda hangi işaretin pozitif çıktığı görülüp doğrulanır.
    /// Karar koşulu (kodda değişmedi): toplam |relV| >= eşik VE en az bir temasın normal.y < 0.7.
    /// Üçgen indeksi: Collision API'si üçgen vermez. Yalnızca dışbükey OLMAYAN MeshCollider için, temas noktasından normal boyunca collider'a kısa bir
    /// Collider.Raycast ile TAHMİNİ üçgen yoklaması yapılır (fizik durumunu değiştirmez); kenar / pozitif ayrımda ışın ıskalayabilir, bu da yazılır.
    /// Mesh okunabilir (isReadable) olmadığı için üçgen köşeleri çalışma zamanında okunamaz: indeks yalnızca çevrimdışı eşleştirme içindir.
    /// Yol genişliği / şerit merkezi: TrafficGraph yol genişliği tutmaz -> "kullanılamıyor". Şerit bilgisi, aracın mevcut kenarından (from->to) FixedUpdate'teki
    /// aynı formülle türetilir (yeni rota hesabı yok).
    /// </summary>
    Vector3 dbgSteerTarget; float dbgLookAhead;

    /// <summary>
    /// STUN CONTACT GEOMETRY: statik MeshCollider'a sert çarpma kararı verildiğinde olay başına TEK kayıt. Yalnızca teşhis; hiçbir değeri karar okumaz.
    /// Özellik yüksekliği: temas noktasının yatay normal ekseni boyunca t = -0.40, -0.05, +0.05, +0.40 m kaydırılmış noktalardan 6 m yukarıdan AŞAĞI ışın atılır
    /// (MeshCollider.Raycast: yalnızca bu collider). Normalin işareti darbe yönünü kanıtlamaz, bu yüzden iki yana da bakılır. Işın kaçırırsa "MISS" yazılır; MISS
    /// "alçak" kanıtı DEĞİLDİR. Tahmini basamak = yakın (±0.05) noktaların en yükseği - uzak (±0.40) noktaların en alçağı; yalnızca her iki grupta da isabet varsa hesaplanır.
    /// </summary>
    void DiagStunGeometry(Collision c, float relV)
    {
        var col = c.collider; var mc = col as MeshCollider;
        var sb = new System.Text.StringBuilder();
        Vector3 fwd = rb.rotation * Vector3.forward, fwdF = new Vector3(fwd.x, 0f, fwd.z).normalized;
        int shown = 0; bool first = true;
        for (int i = 0; i < c.contactCount && shown < 4; i++)
        {
            var cp = c.GetContact(i);
            if (cp.normal.y >= 0.7f) continue;                                  // zemin teması: stun koşulunda sayılmaz
            shown++;
            Vector3 nF = new Vector3(cp.normal.x, 0f, cp.normal.z);
            bool hasN = nF.sqrMagnitude > 1e-6f; if (hasN) nF.Normalize();
            float ang = hasN ? Vector3.Angle(fwdF, nF) : -1f;
            sb.Append("\n  temas ").Append(shown - 1).Append(": dünya=").Append(cp.point.ToString("F3")).Append(" yerel(collider)=").Append(col.transform.InverseTransformPoint(cp.point).ToString("F3"))
              .Append(" normal(dünya)=").Append(cp.normal.ToString("F3")).Append(" normal(yerel)=").Append(col.transform.InverseTransformDirection(cp.normal).ToString("F3")).Append(" separation=").Append(cp.separation.ToString("F3"))
              .Append("\n    ileri(yatay)=").Append(fwdF.ToString("F3")).Append(" yatayNormal=").Append(hasN ? nF.ToString("F3") : "yok").Append(" açı(ileri,n)=").Append(ang.ToString("F1")).Append(" açı(ileri,-n)=").Append(hasN ? (180f - ang).ToString("F1") : "-")
              .Append(" (işaret kuralı kanıtlanmadı: ikisi de yazıldı)");
            if (!first || mc == null) continue;
            first = false;
            if (!hasN) { sb.Append("\n    özellik yüksekliği: yatay normal yok -> ölçülemedi"); continue; }
            float[] ts = { -0.40f, -0.05f, 0.05f, 0.40f }; float[] ys = new float[4]; bool[] ok = new bool[4];
            sb.Append("\n    yükseklik ışınları (aşağı, 6 m yukarıdan, yatay normal ekseni boyunca):");
            for (int k = 0; k < 4; k++)
            {
                Vector3 o = cp.point + nF * ts[k]; o.y = cp.point.y + 6f;
                RaycastHit h; var ray = new Ray(o, Vector3.down);
                ok[k] = mc.Raycast(ray, out h, 12f);
                if (ok[k]) { ys[k] = h.point.y; sb.Append("\n      t=").Append(ts[k].ToString("+0.00;-0.00")).Append(" origin=").Append(o.ToString("F3")).Append(" hit=").Append(h.point.ToString("F3")).Append(" mesafe=").Append(h.distance.ToString("F3")).Append(" tri#").Append(h.triangleIndex); }
                else sb.Append("\n      t=").Append(ts[k].ToString("+0.00;-0.00")).Append(" origin=").Append(o.ToString("F3")).Append(" MISS (ışın kaçırdı: yükseklik bilinmiyor)");
            }
            bool nearOk = ok[1] || ok[2], farOk = ok[0] || ok[3];
            if (nearOk && farOk)
            {
                float nearMax = float.MinValue, farMin = float.MaxValue;
                if (ok[1]) nearMax = Mathf.Max(nearMax, ys[1]); if (ok[2]) nearMax = Mathf.Max(nearMax, ys[2]);
                if (ok[0]) farMin = Mathf.Min(farMin, ys[0]); if (ok[3]) farMin = Mathf.Min(farMin, ys[3]);
                sb.Append("\n      TAHMİNİ basamak (dünya m) = yakınEnYüksek(").Append(nearMax.ToString("F3")).Append(") - uzakEnAlçak(").Append(farMin.ToString("F3")).Append(") = ").Append((nearMax - farMin).ToString("F3"))
                  .Append(" | araç altına göre temas yüksekliği=").Append((cp.point.y - (rb.position.y + bottomLocalY)).ToString("F3")).Append(" | StepMax=").Append(StepMax.ToString("F3"));
            }
            else sb.Append("\n      TAHMİNİ basamak: hesaplanamadı (yakın/uzak gruplardan birinde isabet yok) — MISS alçak kanıtı değildir");
        }
        string edge = "kenar " + from + "->" + to + " (düğüm konumları " + (g != null && from >= 0 ? g.nodes[from].pos.ToString("F1") : "?") + " -> " + (g != null && to >= 0 ? g.nodes[to].pos.ToString("F1") : "?") + ")";
        string nxt = (g != null && next >= 0 && to >= 0) ? "sonraki kenar " + to + "->" + next + " (-> " + g.nodes[next].pos.ToString("F1") + ")" : "sonraki kenar yok";
        Debug.LogWarning("[TrafficDiag] STUN CONTACT GEOMETRY " + name + " t=" + Time.time.ToString("F1") + "s collider=" + (col != null ? col.name + " (" + col.GetType().Name + ")" : "?") +
                         "\n  konum=" + rb.position.ToString("F2") + " ileri=" + fwd.ToString("F3") + " yaw=" + rb.rotation.eulerAngles.y.ToString("F0") + " speed=" + speed.ToString("F1") + " steerCur=" + steerCur.ToString("F1") + " direksiyonHedefi=" + dbgSteerTarget.ToString("F1") + " (lookahead=" + dbgLookAhead.ToString("F1") + ")" +
                         "\n  " + edge + " | " + nxt +
                         "\n  rb.linearVelocity[B]=" + rb.linearVelocity.ToString("F2") + " ön-adım[A]=" + dbgPreStepVel.ToString("F2") + " relativeVelocity=" + c.relativeVelocity.ToString("F2") + " |relV|=" + relV.ToString("F2") +
                         " impulse/mass=" + (c.impulse.magnitude / Mathf.Max(0.0001f, rb.mass)).ToString("F2") + " |[A]-[B]|=" + (dbgPreStepVel - rb.linearVelocity).magnitude.ToString("F2") + sb);
    }

    /// <summary>Yol collider'ının TAM dünya sınırları + dönüşüm ölçeği + mesh yerel sınırları (ölçekli City için genişlik doğrulaması: mesh yerel boyutu x lossyScale).</summary>
    static string DiagBoundsInfo(Collider col)
    {
        if (col == null) return "";
        string s = "\n  collider dünya bounds (AABB) boyut=" + col.bounds.size.ToString("F3") + " merkez=" + col.bounds.center.ToString("F2") + " min=" + col.bounds.min.ToString("F2") + " max=" + col.bounds.max.ToString("F2") +
                   " | lossyScale=" + col.transform.lossyScale.ToString("F3") + " yaw=" + col.transform.eulerAngles.y.ToString("F0");
        var mc = col as MeshCollider;
        if (mc != null && mc.sharedMesh != null)
        {
            Vector3 ms = mc.sharedMesh.bounds.size, ls = col.transform.lossyScale;
            s += " | mesh yerel boyut=" + ms.ToString("F3") + " -> ölçekli (yerel eksenlerde)=" + new Vector3(ms.x * Mathf.Abs(ls.x), ms.y * Mathf.Abs(ls.y), ms.z * Mathf.Abs(ls.z)).ToString("F3") + "  (Road Straight 2 için yerel x ~ 7.5 x 1.5 = 11.25 beklenir)";
        }
        return s;
    }

    void DiagLogStun(Collision c, float relV, float threshold)
    {
        var col = c.collider;
        var tr = col != null ? col.transform : null; string path = tr != null ? tr.name : "?";
        for (int i = 0; i < 3 && tr != null && tr.parent != null; i++) { tr = tr.parent; path = tr.name + "/" + path; }
        Vector3 rel = c.relativeVelocity;
        float bottomY = rb.position.y + bottomLocalY;
        var sb = new System.Text.StringBuilder();
        int ground = 0, shown = 0;
        for (int i = 0; i < c.contactCount; i++)
        {
            var cp = c.GetContact(i);
            if (cp.normal.y >= 0.7f) { ground++; continue; }                  // zemin teması: stun koşulunda sayılmaz
            if (shown >= 8) continue;
            shown++;
            float dot = Vector3.Dot(rel, cp.normal), closing = -dot;
            string tri = "-";
            var mc = col as MeshCollider;
            if (mc != null)
            {
                if (mc.convex) tri = "dışbükey MeshCollider: üçgen yoklaması yok";
                else
                {
                    var ray = new Ray(cp.point + cp.normal * 0.05f, -cp.normal);
                    RaycastHit h;
                    if (mc.Raycast(ray, out h, 0.15f + Mathf.Max(0f, cp.separation))) tri = "tri#" + h.triangleIndex + " (tahmini) vurma=" + h.point.ToString("F3") + " yüzeyNormali=" + h.normal.ToString("F2") + " mesafe=" + h.distance.ToString("F3");
                    else tri = "ışın isabet etmedi (kenar / pozitif ayrım): üçgen bilinmiyor";
                }
            }
            sb.Append("\n    temas ").Append(shown - 1).Append(": nokta=").Append(cp.point.ToString("F3")).Append(" normal=").Append(cp.normal.ToString("F2"))
              .Append(" separation=").Append(cp.separation.ToString("F3")).Append(cp.separation > 0.0005f ? " (POZİTİF: henüz değmiyor / spekülatif)" : " (<=0: değiyor/nüfuz)")
              .Append(" yükseklik(araç altına göre)=").Append((cp.point.y - bottomY).ToString("F3"))
              .Append("\n       thisCollider=").Append(cp.thisCollider != null ? cp.thisCollider.name + "(" + cp.thisCollider.GetType().Name + ")" : "?")
              .Append(" otherCollider=").Append(cp.otherCollider != null ? cp.otherCollider.name + "(" + cp.otherCollider.GetType().Name + ", layer " + cp.otherCollider.gameObject.layer + ")" : "?")
              .Append("\n       Dot(relV,normal)=").Append(dot.ToString("F2")).Append(" closing=-Dot=").Append(closing.ToString("F2")).Append(" |Dot|=").Append(Mathf.Abs(dot).ToString("F2"))
              .Append(" | eşik=").Append(threshold.ToString("F1")).Append(" | toplam hızla geçer=").Append(rel.magnitude >= threshold).Append(" | closing ile geçer=").Append(closing >= threshold)
              .Append(" | |Dot| ile geçer=").Append(Mathf.Abs(dot) >= threshold)
              .Append("\n       üçgen: ").Append(tri);
        }
        string colInfo = col == null ? "collider=?" :
            "collider=" + path + " tip=" + col.GetType().Name + " layer=" + col.gameObject.layer + " trigger=" + col.isTrigger + " rigidbody=" + (c.rigidbody != null) + " boundsMerkez=" + col.bounds.center.ToString("F2") + " boundsBoyut=" + col.bounds.size.ToString("F2") +
            (col is MeshCollider ? " mesh=" + (((MeshCollider)col).sharedMesh != null ? ((MeshCollider)col).sharedMesh.name : "null") + " convex=" + ((MeshCollider)col).convex : "");

        // araç / şerit bilgisi (mevcut kenardan, FixedUpdate ile aynı formül)
        string lane;
        if (g != null && from >= 0 && to >= 0)
        {
            Vector3 A = g.nodes[from].pos, B = g.nodes[to].pos, e = B - A; e.y = 0f;
            if (e.sqrMagnitude > 0.01f)
            {
                Vector3 dirE = e.normalized, right = Vector3.Cross(Vector3.up, dirE), rl = rb.position - A; rl.y = 0f;
                float centre = Vector3.Dot(rl, right), laneErr = centre - st.laneOffset;
                lane = "kenar " + from + "->" + to + " | yol ekseninden sağa uzaklık=" + centre.ToString("F2") + " m (şerit merkezi=" + st.laneOffset.ToString("F2") + ", sapma=" + laneErr.ToString("F2") + ") | aracın sağ dış kenarı eksenden=" + (centre + halfW).ToString("F2") + " m, sol=" + (centre - halfW).ToString("F2") + " m";
            }
            else lane = "kenar geometrisi sıfır uzunlukta";
        }
        else lane = "kenar bilgisi yok";
        Bounds vb = box != null ? box.bounds : new Bounds(rb.position, Vector3.zero);
        Debug.LogWarning("[TrafficDiag] STUN (sert çarpma -> 2 sn kontrolsüz, hız 0) " + name + " t=" + Time.time.ToString("F0") + "s" +
                         "\n  relativeVelocity=" + rel.ToString("F2") + " |relV|=" + relV.ToString("F2") + " eşik=" + threshold.ToString("F1") + " (diğer cisim rigidbody=" + (c.rigidbody != null) + ") | toplam temas=" + c.contactCount + " (zemin=" + ground + ", zemin dışı=" + shown + ")" +
                         "\n  " + colInfo + DiagBoundsInfo(col) +
                         "\n  Collision.impulse=" + c.impulse.ToString("F1") + " |impulse|=" + c.impulse.magnitude.ToString("F1") + " N·s | |impulse|/rb.mass(" + rb.mass.ToString("F0") + ")=" + (c.impulse.magnitude / Mathf.Max(0.0001f, rb.mass)).ToString("F2") + " m/s  (YALNIZCA ham değer: doğrulanmış çarpma hızı DEĞİL)" +
                         "\n  [A] ADIM-ÖNCESİ hız (önceki FixedUpdate sonunda yazılan, fizik adımına giren)=" + dbgPreStepVel.ToString("F2") + " |v|=" + dbgPreStepVel.magnitude.ToString("F2") + " (yaş=" + (Time.fixedTime - dbgPreStepTime).ToString("F3") + " sn)" +
                         "\n  [B] GERİ ÇAĞRIDAKİ ŞİMDİKİ rb.linearVelocity (fizik adımı SONRASI)=" + rb.linearVelocity.ToString("F2") + " |v|=" + rb.linearVelocity.magnitude.ToString("F2") + "  | [A]-[B]=" + (dbgPreStepVel - rb.linearVelocity).ToString("F2") +
                         "\n  araç: konum=" + rb.position.ToString("F2") + " ileri=" + (rb.rotation * Vector3.forward).ToString("F2") + " speed(önce)=" + speed.ToString("F1") + " actual=" + ActualFwd.ToString("F1") +
                         "\n  araç collider genişliği=" + (halfW * 2f).ToString("F2") + " uzunluk=" + (halfL * 2f).ToString("F2") + " boundsMerkez=" + vb.center.ToString("F2") + " boundsBoyut=" + vb.size.ToString("F2") +
                         "\n  şerit: laneOffset=" + st.laneOffset.ToString("F2") + " | " + lane + " | yol genişliği: KULLANILAMIYOR (TrafficGraph yol genişliği tutmaz)" + sb);
    }
    void DiagStop(float dt, float v0, float v1, float v2, float v3, float v4, float vFinal, float actual, Vector3 dirE, float distToNode)
    {
        int cur = DiagClassify(v0, v1, v2, v3, v4);
        if (cur >= 0)
        {
            diagLimCls = cur; diagLimT = Time.time; diagLimLeadSpd = leadAny ? leadSpd : -1f; diagLimLeadGap = leadAny ? leadGap : -1f;
            diagLimLeader = leadVeh != null ? leadVeh.name : (leadAny ? "other" : "-");
        }
        // bir önceki adımda atanan yatay hız ile bu adımda geri okunan gerçek hız + konum farkı (fizik atanan hızı yedi mi?)
        float prevAssigned = diagHavePrev ? diagPrevAssignedSpd : -1f;
        float posSpd = diagHavePrev && Time.time - diagPrevT > 0.0001f ? new Vector2(rb.position.x - diagPrevPos.x, rb.position.z - diagPrevPos.z).magnitude / (Time.time - diagPrevT) : -1f;
        diagPrevAssignedSpd = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude;      // az önce atanan değer (FixedUpdate sonunda)
        diagPrevPos = rb.position; diagPrevT = Time.time; diagHavePrev = true;

        if (actual > 3f) { diagMovedT = 0f; return; }
        diagMovedT += dt;
        if (actual > 1.5f) diagStopDone = false;
        if (actual >= 0.5f || diagMovedT > 2.5f || diagStopDone || stunTimer > 0f) return;
        diagStopDone = true;

        bool limiterRecent = cur >= 0 || Time.time - diagLimT < 0.5f;
        float sinceTrans = Time.time - diagTransT;
        int cls; string how;
        if (cur >= 0) { cls = cur; how = "şu an etkin aşama"; }
        else if (limiterRecent) { cls = diagLimCls; how = "son 0.5 sn'deki aşama (sonra kalktı, gerçek hız henüz 0)"; }
        else if (sinceTrans < 2.5f) { cls = 8; how = "durum geçişi '" + diagTransWhat + "' " + sinceTrans.ToString("F2") + " sn önce (FixedUpdate o sırada erken döner: sayaç bayat, hız yeniden atanıyor)"; }
        else if (vFinal > 2f) { cls = 6; how = "hiçbir aşama sınırlamıyor, komut hedefi " + vFinal.ToString("F1") + " > 2, son geçiş yok"; }
        else { cls = 7; how = "sınıflandırılamadı (vFinal=" + vFinal.ToString("F1") + ")"; }
        DiagStopCounts[cls]++;
        if (cls == 0 || cls == 1 || Time.time < diagStopGlobalNext) return;
        diagStopGlobalNext = Time.time + 0.4f;
        bool red = to >= 0 && owner.IsControlled(to) && owner.LightRed(to, dirE);
        string contact;
        if (cls == 6 || cls == 7 || cls == 8)
        {
            bool fresh = dbgContact != null && Time.time - dbgContactT < 1f;
            contact = "\n  son temas: " + (fresh
                ? dbgContact + dbgContactExtra + " | collider rigidbody=" + dbgContactRb + " | temas yüksekliği (araç altına göre)=" + dbgContactH.ToString("F3") + " m | alçak-kenar (basamak yardımı) teması=" + (Time.time - dbgLowLedgeT < 1f)
                : "BİLGİ YOK (son 1 sn'de OnCollisionStay temas bildirmedi)") +
                "\n  basamak yardımı: bu araçta " + stepLifts + "/4, toplam=" + DiagStepAssists + ", fiziksel durma süresi=" + physStalledT.ToString("F2") + " s" +
                "\n  rigidbody: " + RbState() +
                "\n  hareket: geri okunan gerçek ileri hız=" + actual.ToString("F2") + " | önceki adımda atanan yatay hız=" + (prevAssigned >= 0f ? prevAssigned.ToString("F2") : "?") +
                " | konum farkından hız=" + (posSpd >= 0f ? posSpd.ToString("F2") : "?") + " | komut hızı (speed)=" + speed.ToString("F2") +
                " | son geçiş: " + diagTransWhat + " " + sinceTrans.ToString("F2") + " sn önce | edgeTime=" + edgeTime.ToString("F1") + " stuckTime=" + stuckTime.ToString("F1");
        }
        else contact = "";
        Debug.LogWarning("[TrafficDiag] STOP-AND-GO " + DiagStopNames[cls] + " (" + how + ") " + name + " t=" + Time.time.ToString("F0") + "s speed=" + speed.ToString("F1") + " actual=" + actual.ToString("F1") + " vFinal=" + vFinal.ToString("F1") +
                         "\n  stages base=" + v0.ToString("F1") + " light=" + v1.ToString("F1") + " term=" + v2.ToString("F1") + " avoid=" + v3.ToString("F1") + " keepClear=" + v4.ToString("F1") +
                         " | node " + to + " dist=" + distToNode.ToString("F1") + " ctrl=" + owner.IsControlled(to) + " lightRed=" + red + " committed=" + (committedNode >= 0) +
                         "\n  leader=" + (leadVeh != null ? leadVeh.name : (leadAny ? "other" : "-")) + " leadGap=" + (leadAny ? leadGap.ToString("F1") : "-") + " leadSpd=" + (leadAny ? leadSpd.ToString("F1") : "-") +
                         " | son sınırlayıcı: " + (diagLimCls >= 0 ? DiagStopNames[diagLimCls] + " " + (Time.time - diagLimT).ToString("F1") + " sn önce, leader=" + diagLimLeader + " gap=" + diagLimLeadGap.ToString("F1") + " spd=" + diagLimLeadSpd.ToString("F1") : "-") + contact);
    }
    // ---- v8: kavşak yakınında duran araçların NEDEN durduğunu açıkça yazan teşhis (yalnızca geliştirme)
    float dbgNearT, dbgNextLog;
    static float diagGlobalNext;
    string dbgContact; float dbgContactT;
    float dbgContactH = float.NaN, dbgLowLedgeT = -99f; bool dbgContactRb; Collider ledgeCol;
    bool diagExhaustedFlag; public static int DiagAssistExhausted; string dbgContactExtra = "";
    static readonly System.Collections.Generic.Dictionary<EntityId, int> DiagLedgeHits = new System.Collections.Generic.Dictionary<EntityId, int>();
    static readonly System.Collections.Generic.Dictionary<EntityId, string> DiagLedgeNames = new System.Collections.Generic.Dictionary<EntityId, string>();

    /// <summary>Son temas (fiziksel engel teşhisi): araç komut hızıyla gidiyor ama gerçekte duruyorsa hangi collider'a dayandığını gösterir.</summary>
    void DiagContact(Collision c)
    {
        if (c.collider == null) return;
        dbgContactT = Time.time;
        var cp = c.contactCount > 0 ? c.GetContact(0) : default(ContactPoint);
        Vector3 loc = c.contactCount > 0 ? transform.InverseTransformPoint(cp.point) : Vector3.zero;
        Vector3 nrm = c.contactCount > 0 ? cp.normal : Vector3.zero;
        dbgContactH = c.contactCount > 0 ? cp.point.y - (rb.position.y + bottomLocalY) : float.NaN; dbgContactRb = c.rigidbody != null;
        dbgContactExtra = " tip=" + c.collider.GetType().Name + " relVel=" + c.relativeVelocity.ToString("F2") + " temasSayısı=" + c.contactCount;
        for (int k = 1; k < c.contactCount && k < 4; k++) { var cq = c.GetContact(k); dbgContactExtra += " | #" + k + " n=" + cq.normal.ToString("F2") + " h=" + (cq.point.y - (rb.position.y + bottomLocalY)).ToString("F3"); }
        var t = c.collider.transform; string path = t.name;
        for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; path = t.name + "/" + path; }
        dbgContact = path + " layer=" + c.collider.gameObject.layer + " rb=" + (c.rigidbody != null) + " static=" + c.collider.gameObject.isStatic +
                     " boundsSize=" + c.collider.bounds.size.ToString("F2") + " contactLocal=" + loc.ToString("F2") + " normal=" + nrm.ToString("F2");
    }

    /// <summary>
    /// Bir kavşak düğümüne 40 m içinde, vTarget &lt; 1 (bir kural frenliyor) ya da komut hızı &gt; 2 iken gerçek hız &lt; 0.5 (fiziksel engel)
    /// durumu 2 sn sürerse, araç başına en çok 12 sn'de bir (ve genel olarak 0.4 sn'de bir) nedenini yazar.
    /// Sınırlayıcılar sırayla: BASE (yaklaşma / viraj profili) → LIGHT (kırmızı ışık) → TERMINAL → AVOIDANCE → KEEP-CLEAR.
    /// </summary>
    void DiagJunction(float dt, float v0, float v1, float v2, float v3, float v4, float vFinal, float actual, Vector3 dirE)
    {
        var nodes = g.nodes;
        float dTo = Mathf.Sqrt(FlatSq(rb.position - nodes[to].pos)), dFrom = Mathf.Sqrt(FlatSq(rb.position - nodes[from].pos));
        int jn = -1; float dj = float.MaxValue;
        if (nodes[to].nbr.Count >= 3) { jn = to; dj = dTo; }
        if (nodes[from].nbr.Count >= 3 && dFrom < dj) { jn = from; dj = dFrom; }
        bool limited = vFinal < 1f, physical = speed > 2f && actual < 0.5f;
        if (jn < 0 || dj > 40f || !(limited || physical)) { dbgNearT = 0f; return; }
        dbgNearT += dt;
        if (dbgNearT < 2f || Time.time < dbgNextLog || Time.time < diagGlobalNext) return;
        dbgNextLog = Time.time + 12f; diagGlobalNext = Time.time + 0.4f;

        string reason;
        if (physical && !limited) reason = "PHYSICAL BLOCK: komut hızı " + speed.ToString("F1") + " ama gerçek hız " + actual.ToString("F1") + " (hiçbir kural frenlemiyor)";
        else if (v0 < 1f) reason = "BASE yaklaşma/viraj profili (sınır " + v0.ToString("F1") + ")";
        else if (v1 < 1f) reason = (jn == to && owner.LightRed(to, dirE) ? "RED LIGHT (kırmızıda durma çizgisi)" : "LIGHT bloğu") + " (sınır " + v1.ToString("F1") + ")";
        else if (v2 < 1f) reason = "TERMINAL (düz yol yok) (sınır " + v2.ToString("F1") + ")";
        else if (v3 < 1f) reason = "WAITING FOR VEHICLE AHEAD / AVOIDANCE (sınır " + v3.ToString("F1") + ")";
        else reason = "KEEP-CLEAR (sınır " + v4.ToString("F1") + ")";

        bool ctrl = owner.IsControlled(jn);
        string perm = !ctrl ? "ışıksız kavşak" : (jn == to ? (owner.LightRed(to, dirE) ? "HAYIR (kırmızı)" : "EVET (yeşil)") : "düğümü geçmiş");
        bool recentContact = Time.time - dbgContactT < 0.5f && dbgContact != null;
        Debug.LogWarning("[TrafficDiag] JUNCTION-STOP " + name + " t=" + Time.time.ToString("F0") + "s" +
            "\n  reason: " + reason +
            "\n  speed=" + speed.ToString("F1") + " actualFwd=" + actual.ToString("F1") + " vTarget stages: base=" + v0.ToString("F1") + " light=" + v1.ToString("F1") +
            " terminal=" + v2.ToString("F1") + " avoidance=" + v3.ToString("F1") + " keepClear=" + v4.ToString("F1") +
            "\n  junction node " + jn + " dist=" + dj.ToString("F1") + "m (toNode " + to + " d=" + dTo.ToString("F1") + ", fromNode " + from + " d=" + dFrom.ToString("F1") + ") deg=" + nodes[jn].nbr.Count +
            "\n  light: " + owner.DiagNode(jn) + " permission=" + perm + " committed=" + (committedNode >= 0) + " (node " + committedNode + ")" +
            "\n  avoidance blocker=" + diagBestName + " best=" + (diagBestDist < 0f ? "none" : diagBestDist.ToString("F1") + "m") + " dot=" + diagBestDot.ToString("F2") + " npc=" + diagBestIsNpc +
            " leadAny=" + leadAny + " leadSpd=" + leadSpd.ToString("F1") + " leadGap=" + leadGap.ToString("F1") + " castHits=" + diagCastCount +
            "\n  contact: " + (recentContact ? dbgContact : "none (son 0.5 sn)") +
            "\n  edge " + from + "->" + to + " next=" + next + " stuckTime=" + stuckTime.ToString("F1") + " still=" + stillTime.ToString("F1") + " wants=" + WantsRespawn);
    }

    void DiagLog(string tag, float vel, float vTarget, float distToNode)
    {
        Vector3 A = g.nodes[from].pos, B = g.nodes[to].pos, N = next >= 0 ? g.nodes[next].pos : g.nodes[to].pos + (g.nodes[to].pos - g.nodes[from].pos);
        Vector3 e1 = B - A; e1.y = 0f; Vector3 e2 = N - B; e2.y = 0f;
        float turn = Vector3.Angle(e1, e2);
        var p = rb.position;
        Vector3 pl = MapRuntime.I != null && MapRuntime.I.Car != null ? MapRuntime.I.Car.position : p;
        float dPlayer = new Vector2(p.x - pl.x, p.z - pl.z).magnitude;
        int deg = g.nodes[to].nbr.Count, degFrom = g.nodes[from].nbr.Count;
        float toNode = (rb.position - B).magnitude;
        string ignoreName = ignoreBody != null ? ignoreBody.name : "-";
        Debug.LogWarning(
            "[TrafficDiag] " + tag + " " + name + " t=" + Time.time.ToString("F0") + "s stalled=" + diagStallT.ToString("F0") + "s" +
            "\n  pos=" + p.ToString("F0") + " distToPlayer=" + dPlayer.ToString("F0") + "m far=" + Far + " seen=" + (owner != null && owner.IsSeen(this)) + " terminal=" + AtTerminal +
            "\n  edge " + from + "->" + to + " (next " + next + ")  nodeDegree(to)=" + deg + " nodeDegree(from)=" + degFrom + "  distToNode(to)=" + toNode.ToString("F1") + "m  turnAngleAtNode=" + turn.ToString("F0") + "deg" +
            "\n  speed=" + speed.ToString("F1") + " vel=" + vel.ToString("F1") + " vTarget=" + vTarget.ToString("F1") + " cruise=" + cruise.ToString("F1") +
            "\n  avoidance: best=" + (diagBestDist < 0f ? "none" : diagBestDist.ToString("F1") + "m") + " blocker=" + diagBestName + " npc=" + diagBestIsNpc + " kinematic=" + diagBestKinematic +
            " headingDot=" + diagBestDot.ToString("F2") + " castHits=" + diagCastCount + (diagCastCount >= 16 ? " (BUFFER FULL)" : "") +
            "\n  counters: blockedTime=" + blockedTime.ToString("F1") + " movedTimer=" + movedTimer.ToString("F0") + " ignoreTimer=" + ignoreTimer.ToString("F1") + " ignoreBody=" + ignoreName +
            " triedUnstick=" + triedUnstick + " edgeTime=" + edgeTime.ToString("F0") + " stun=" + stunTimer.ToString("F1") +
            " stuckTime=" + stuckTime.ToString("F1") + " crossWait=" + crossWait.ToString("F1") +
            "\n  queueHead: " + (leadVeh == null ? "-" : leadVeh.name + " speed=" + leadVeh.speed.ToString("F1") + " terminal=" + leadVeh.AtTerminal + " termBound=" + leadVeh.termBound +
                " stuckTime=" + leadVeh.stuckTime.ToString("F0") + " wants=" + leadVeh.WantsRespawn + " seen=" + (owner != null && owner.IsSeen(leadVeh)) + " leadGap=" + leadGap.ToString("F1")) +
            "\n  respawn: wants=" + WantsRespawn + " termBound=" + termBound + " termRun=" + (termRun < float.MaxValue ? termRun.ToString("F0") + "m" : "none") + " wantTime=" + wantTime.ToString("F0") + " offRoad=" + offRoadTime.ToString("F1") +
            "\n  stalledNow(total)=" + DiagStalledNow);
    }
#endif

    // ------------------------------------------------------------------ görsel
    float[] spins;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void OnDestroy()
    {
        if (diagCounted) { diagCounted = false; DiagStalledNow = Mathf.Max(0, DiagStalledNow - 1); }
    }
#endif

    void Update()
    {
        if (wheels.Length == 0) return;
        if (spins == null || spins.Length != wheels.Length) spins = new float[wheels.Length];
        float dt = Time.deltaTime;
        float v = rb != null ? Vector3.Dot(rb.linearVelocity, transform.forward) : speed;
        for (int i = 0; i < wheels.Length; i++)
        {
            var w = wheels[i];
            if (w.t == null) continue;
            spins[i] = Mathf.Repeat(spins[i] + v / Mathf.Max(0.2f, w.radius) * Mathf.Rad2Deg * dt, 360f);
            // araç (ebeveyn) uzayında: dönüş sağ eksen etrafında, direksiyon dikey eksen etrafında
            w.t.localRotation = Quaternion.AngleAxis(w.front ? steerCur : 0f, Vector3.up) * Quaternion.AngleAxis(spins[i], Vector3.right) * w.baseRot;
        }
    }
}
