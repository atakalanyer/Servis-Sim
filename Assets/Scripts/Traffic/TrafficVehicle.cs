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
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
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
        next = ChooseNext(a, b);
        stunTimer = 0f; blockedTime = 0f; ignoreTimer = 0f; offRoadTime = 0f; flippedTime = 0f; steerCur = 0f;
        movedTimer = 0f; lastCheckPos = p; lastCheckTime = Time.time;
        WantsRespawn = false; wantTime = 0f; edgeTime = 0f; triedUnstick = false;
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
        if (far)
        {
            Far = true;
            rb.isKinematic = true;
            return;
        }
        // fiziğe dön: başka araçla çakışıyorsa yeniden doğ
        rb.isKinematic = false;
        Far = false;
        rb.linearVelocity = rb.rotation * Vector3.forward * speed;
        rb.angularVelocity = Vector3.zero;
        if (!AreaFree()) WantsRespawn = true;
    }

    public float HalfLength { get { return halfL; } }

    /// <summary>
    /// Kavşakta yön değiştirme yok: geldiği yöne en yakın (en düz) kenar seçilir; yol tek devam ediyorsa (viraj) o izlenir.
    /// Rastgele dallanma / dönüş kararı yoktur. Çıkmaz uçta geri döner.
    /// </summary>
    int ChooseNext(int prev, int cur)
    {
        var nb = g.nodes[cur].nbr;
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
        return pick >= 0 ? pick : prev;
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
        if (s >= len - 0.5f || toB.sqrMagnitude < 25f)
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
        Vector3 nPos = g.nodes[next].pos;
        Vector3 dirN = nPos - B; dirN.y = 0f;
        float lenN = dirN.magnitude;
        dirN = lenN > 0.01f ? dirN / lenN : dirE;
        Vector3 rightN = Vector3.Cross(Vector3.up, dirN);

        // hedef nokta
        float look = Mathf.Lerp(st.lookahead.x, st.lookahead.y, Mathf.Clamp01(speed / 14f));
        float ahead = s + look;
        Vector3 target;
        if (ahead <= len) target = A + right * st.laneOffset + dirE * ahead;
        else target = B + rightN * st.laneOffset + dirN * Mathf.Min(ahead - len, lenN);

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

        // kavşak sinyali: kırmızıda dur çizgisinde (kavşağa 7 m kala) bekle; kavşağa girmiş araç geçer
        // (dur çizgisi 7 m: kavşağa geçiş yarıçapı olan 5 m'nin dışında kalır)
        // (yalnızca gerçekten kesişen trafik varsa bekler: boş kavşakta gereksiz durma yok)
        if (distToNode > 6f && distToNode < 45f && owner.SignalRed(to, dirE))
            vTarget = Mathf.Min(vTarget, Mathf.Sqrt(2f * brake * 0.6f * Mathf.Max(0f, distToNode - 7f)));

        bool emergency = false;
        if (!Far)
        {
            float allowed = AvoidanceSpeed(rb.rotation * Vector3.forward, out emergency);
            if (allowed < vTarget) vTarget = allowed;
        }

        float rate = vTarget > speed ? st.acceleration : (emergency ? brake * 1.6f : brake);
        speed = Mathf.MoveTowards(speed, vTarget, rate * dt);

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
        Vector3 v = fwd * speed;
        v.y = rb.linearVelocity.y;
        rb.linearVelocity = v;
        rb.angularVelocity = new Vector3(0f, yawRate, 0f);

        // yoldan çıkma / sıkışma denetimi
        offRoadTime = Mathf.Abs(lateral) > 7f ? offRoadTime + dt : 0f;
        if (offRoadTime > 4f) WantsRespawn = true;
        if (Time.time - lastCheckTime >= 1f)
        {
            float moved = (pos - lastCheckPos).magnitude;
            bool tryingToMove = vTarget > 1.5f;
            movedTimer = (moved < 0.4f && tryingToMove) ? movedTimer + 1f : 0f;
            if (moved > 2f) triedUnstick = false;
            if (movedTimer >= 3f && !triedUnstick) { triedUnstick = true; movedTimer = 0f; Unstick(); }   // önce kurtarma
            else if (movedTimer >= 5f) WantsRespawn = true;                                                  // olmadıysa yeniden doğ
            lastCheckPos = pos; lastCheckTime = Time.time;
        }
    }

    /// <summary>Takılı araç: en yakın yol kenarına yeniden bağlanır, engelleyen aracı kısa süre yok sayar ve yeniden hızlanır.</summary>
    void Unstick()
    {
        Vector3 fwd = rb.rotation * Vector3.forward;
        int a, b; float t, dist;
        if (!g.NearestEdge(rb.position, fwd, out a, out b, out t, out dist) || dist > 9f) { WantsRespawn = true; return; }
        from = a; to = b;
        next = ChooseNext(a, b);
        edgeTime = 0f; blockedTime = 0f; offRoadTime = 0f; movedTimer = 0f;
        if (blocker != null) { ignoreBody = blocker; ignoreTimer = 2.5f; }
        speed = Mathf.Max(speed, 2f);
        lastCheckPos = rb.position; lastCheckTime = Time.time;
    }

    void Advance()
    {
        edgeTime = 0f;
        int prev = from;
        from = to;
        to = next;
        if (to == from) to = prev;
        next = ChooseNext(from, to);
    }

    float AvoidanceSpeed(Vector3 fwd, out bool emergency)
    {
        emergency = false;
        if (ignoreTimer > 0f) ignoreTimer -= Time.fixedDeltaTime;
        float look = Mathf.Clamp(speed * 2f + st.safeGap + 6f, 12f, 45f);
        Vector3 centerW = rb.position + rb.rotation * boxCenterLocal;
        Quaternion rot = Quaternion.LookRotation(new Vector3(fwd.x, 0f, fwd.z), Vector3.up);
        Vector3 origin = centerW + rot * Vector3.forward * (halfL + 0.15f);
        Vector3 half = new Vector3(halfW * 0.9f, sizeY * 0.35f, 0.1f);
        int n = Physics.BoxCastNonAlloc(origin, half, rot * Vector3.forward, castHits, rot, look, ~0, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        Rigidbody bestBody = null;
        for (int i = 0; i < n; i++)
        {
            var h = castHits[i];
            var col = h.collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;
            var orb = col.attachedRigidbody;
            if (orb == rb) continue;
            if (orb != null)
            {
                if (orb.isKinematic && orb.GetComponent<TrafficVehicle>() == null) continue;
                if (ignoreTimer > 0f && orb == ignoreBody) continue;
                // virajda yan şeritteki karşıdan gelen araç öndeki engel sayılmaz
                if (h.distance > 5f && orb.GetComponent<TrafficVehicle>() != null)
                {
                    Vector3 of = orb.transform.forward; of.y = 0f;
                    if (Vector3.Dot(of, fwd) < -0.6f)
                    {
                        Vector3 rl = orb.position - rb.position; rl.y = 0f;
                        if (Mathf.Abs(Vector3.Dot(rl, Vector3.Cross(Vector3.up, fwd))) > 1.1f) continue;
                    }
                }
            }
            else if (col.GetComponentInParent<MissionObstacle>() == null) continue;   // sabit sahne nesnelerini (bordür, ağaç) yok say
            if (h.distance < best) { best = h.distance; bestBody = orb; }
        }

        blocker = bestBody;
        if (best == float.MaxValue)
        {
            blockedTime = 0f;
            return float.MaxValue;
        }

        // takip mesafesi: duran araçla en az safeGap (m), hareketli araçla safeGap + hız x followHeadway
        float leader = 0f;
        if (bestBody != null)
        {
            var ltv = bestBody.GetComponent<TrafficVehicle>();
            leader = ltv != null ? ltv.speed : Mathf.Max(0f, Vector3.Dot(bestBody.linearVelocity, fwd));
        }
        float stopGap = st.safeGap;
        float desired = stopGap + leader * st.followHeadway;
        float gap = Mathf.Max(0f, best - desired);
        float allowed = leader + Mathf.Sqrt(2f * st.brakeDeceleration * 0.6f * gap);
        if (best < desired) allowed = Mathf.Min(allowed, leader * Mathf.Clamp01((best - stopGap * 0.5f) / Mathf.Max(0.5f, desired - stopGap * 0.5f)));
        emergency = best < stopGap && speed > leader + 1f;

        if (allowed < 0.8f && speed < 1.2f) blockedTime += Time.fixedDeltaTime; else blockedTime = Mathf.Max(0f, blockedTime - Time.fixedDeltaTime * 2f);
        ResolveBlock(bestBody);
        return allowed;
    }

    // Kilitlenme: karşılıklı bekleyen iki araçtan biri (küçük id) bir süre diğerini yok sayıp ilerler
    void ResolveBlock(Rigidbody other)
    {
        // kavşak içinde / girişinde karşılıklı bekleme çabuk çözülür (yol verme beklemesi kısa)
        bool atJunction = (rb.position - g.nodes[to].pos).sqrMagnitude < 14f * 14f || (rb.position - g.nodes[from].pos).sqrMagnitude < 14f * 14f;
        float waitT = atJunction ? Mathf.Min(st.stuckTimes.x, 2f) : st.stuckTimes.x;
        if (blockedTime < waitT) return;
        TrafficVehicle tv = other != null ? other.GetComponent<TrafficVehicle>() : null;
        if (tv != null)
        {
            if ((tv.blockedTime > 1.5f && uid < tv.uid) || blockedTime > waitT + 3f)
            {
                ignoreBody = other; ignoreTimer = 3f; blockedTime = 0f;
            }
        }
        if (blockedTime > st.stuckTimes.y) WantsRespawn = true;
    }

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
        stunTimer = st.stunSeconds;
        rb.linearDamping = 0.7f;
        speed = 0f;
        steerCur = 0f;
    }

    void Recover()
    {
        rb.linearDamping = 0f;
        Vector3 fwd = rb.rotation * Vector3.forward;
        int a, b; float t, dist;
        if (!g.NearestEdge(rb.position, fwd, out a, out b, out t, out dist)) { WantsRespawn = true; return; }
        from = a; to = b;
        next = ChooseNext(a, b);
        Vector3 f = rb.rotation * Vector3.forward;
        speed = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, f));
        blockedTime = 0f; offRoadTime = 0f; movedTimer = 0f;
        lastCheckPos = rb.position; lastCheckTime = Time.time;
        // yoldan çok uzakta (kaldırım üstü, bina dibi) veya ters dönmüşse yeniden doğma
        if (dist > 9f || transform.up.y < 0.6f) WantsRespawn = true;
    }

    // ------------------------------------------------------------------ görsel
    float[] spins;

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
