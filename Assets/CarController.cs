using UnityEngine;
using UnityEngine.InputSystem; // Unity 6 varsayılan Input System paketi

/// <summary>
/// ~7 metrelik araç için WheelCollider tabanlı sürüş kontrolcüsü.
/// Kontroller: W/S (gaz/fren-geri), A/D (direksiyon), Space (el freni), H (korna)
/// Gamepad: Sağ tetik (gaz), Sol tetik (fren/geri), Sol stick (direksiyon), A/South tuşu (el freni), Y/North tuşu (korna)
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Wheel Colliders")]
    public WheelCollider frontLeftCollider;
    public WheelCollider frontRightCollider;
    public WheelCollider rearLeftCollider;
    public WheelCollider rearRightCollider;

    [Header("Wheel Meshes (görsel tekerlekler)")]
    public Transform frontLeftMesh;
    public Transform frontRightMesh;
    public Transform rearLeftMesh;
    public Transform rearRightMesh;

    [Header("Motor")]
    [Tooltip("Arka tekerlek başına maksimum tork (Nm)")]
    public float motorTorque = 2500f;
    public float brakeTorque = 6000f;
    public float handbrakeTorque = 9000f;
    [Tooltip("km/h")]
    public float maxSpeedKmh = 120f;
    [Tooltip("Gaz bırakılınca uygulanan hafif motor freni")]
    public float engineBrake = 400f;

    [Header("Direksiyon")]
    [Tooltip("Tekerleklerin dönebileceği maksimum açı (derece). 7m araç için 30-38 arası iyi")]
    public float maxSteerAngle = 35f;
    [Tooltip("X: hız oranı (0 = duruyor, 1 = maksimum hız), Y: direksiyon açısı çarpanı")]
    public AnimationCurve steerLimitBySpeed = new AnimationCurve(
        new Keyframe(0f, 1f),
        new Keyframe(0.3f, 0.45f),
        new Keyframe(1f, 0.12f));
    [Tooltip("Direksiyonu çevirme hızı (1 = tam kilit için 1 saniye). Ağır/uzun araç için düşük tut")]
    public float steerSpeed = 1.6f;
    [Tooltip("Tuş bırakılınca direksiyonun merkeze dönme hızı")]
    public float steerReturnSpeed = 2.5f;
    [Tooltip("Ters yöne çevirirken hız çarpanı (hızlı karşı direksiyon için)")]
    public float counterSteerMultiplier = 1.5f;
    [Tooltip("Ackermann: iç tekerlek dış tekerlekten daha fazla döner. Uzun araçlarda lastik sürtünmesini azaltır")]
    public bool useAckermann = true;

    [Header("Denge")]
    public Vector3 centerOfMassOffset = new Vector3(0f, -0.6f, 0f);
    public float antiRollForce = 8000f;
    public float downforce = 50f;

    private Rigidbody rb;
    private float throttleInput;
    private float steerInput;
    private float steerSmoothed;   // -1..1 arası yumuşatılmış direksiyon girdisi
    private float wheelBase;       // ön-arka aks mesafesi (m)
    private float trackWidth;      // sol-sağ teker mesafesi (m)
    private bool handbrake;
    private bool hornPressed;

    // CarAudio scripti bu değerleri okur
    public float SpeedKmh => rb.linearVelocity.magnitude * 3.6f;
    public float MaxSpeedKmh => maxSpeedKmh;
    public float ThrottleInput => throttleInput;
    public bool HornPressed => hornPressed;
    public bool HandbrakeOn => handbrake;               // UI-PATCH
    public float SteerSmoothed => steerSmoothed;        // UI-PATCH (direksiyon animasyonu)
    public float ForwardSpeed => Vector3.Dot(rb.linearVelocity, transform.forward);
    /// <summary>Araç gerçekten geri doğru hareket ediyorsa true (sadece S'ye basmak yetmez).</summary>
    public bool IsReversing => ForwardSpeed < -0.5f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Ağırlık merkezini aşağı çek: devrilmeyi ciddi şekilde azaltır
        rb.centerOfMass = centerOfMassOffset;

        // UI-PATCH: tekerlek görseli ile WheelCollider aynı nesnedeyse ayır (yoksa her karede tekerlek yere gömülür)
        SeparateWheel(ref frontLeftCollider, frontLeftMesh);
        SeparateWheel(ref frontRightCollider, frontRightMesh);
        SeparateWheel(ref rearLeftCollider, rearLeftMesh);
        SeparateWheel(ref rearRightCollider, rearRightMesh);

        // Ackermann için dingil mesafesi ve iz genişliğini WheelCollider konumlarından hesapla
        Vector3 fl = transform.InverseTransformPoint(frontLeftCollider.transform.position);
        Vector3 fr = transform.InverseTransformPoint(frontRightCollider.transform.position);
        Vector3 rl = transform.InverseTransformPoint(rearLeftCollider.transform.position);
        Vector3 rr = transform.InverseTransformPoint(rearRightCollider.transform.position);
        wheelBase = Mathf.Abs((fl.z + fr.z) * 0.5f - (rl.z + rr.z) * 0.5f);
        trackWidth = Mathf.Abs(fl.x - fr.x);
        ApplyUpgrades();
    }

    // ---- garaj performans seviyeleri (orijinal değerlerin üzerine çarpan olarak uygulanır)
    float baseMotor, baseMaxSpeed, baseBrake;
    float brakePedal;
    float[] baseFwd = new float[4], baseSide = new float[4];
    bool baseSet;

    /// <summary>Garajdaki seviyeleri uygular: motor (güç + hız), fren (fren torku + tutuş), lastik (yol tutuş). Seviye 0 = orijinal.</summary>
    public void ApplyUpgrades()
    {
        if (!baseSet)
        {
            if (frontLeftCollider == null || rearRightCollider == null) return;
            baseMotor = motorTorque; baseMaxSpeed = maxSpeedKmh; baseBrake = brakeTorque;
            var w0 = new[] { frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider };
            for (int i = 0; i < 4; i++) { baseFwd[i] = w0[i].forwardFriction.stiffness; baseSide[i] = w0[i].sidewaysFriction.stiffness; }
            baseSet = true;
        }
        int m = GameData.D.tuneMotor, b = GameData.D.tuneBrake, t = GameData.D.tuneTire;
        motorTorque = baseMotor * (1f + 0.12f * m);
        maxSpeedKmh = baseMaxSpeed * (1f + 0.05f * m);
        brakeTorque = baseBrake * (1f + 0.2f * b);
        var wcs = new[] { frontLeftCollider, frontRightCollider, rearLeftCollider, rearRightCollider };
        for (int i = 0; i < 4; i++)
        {
            var wc = wcs[i];
            if (wc == null) continue;
            var f = wc.forwardFriction; f.stiffness = baseFwd[i] * (1f + 0.08f * b + 0.06f * t); wc.forwardFriction = f;
            var sd = wc.sidewaysFriction; sd.stiffness = baseSide[i] * (1f + 0.1f * t); wc.sidewaysFriction = sd;
        }
    }

    readonly System.Collections.Generic.Dictionary<Transform, Quaternion> restRot = new System.Collections.Generic.Dictionary<Transform, Quaternion>();

    void SeparateWheel(ref WheelCollider col, Transform mesh)
    {
        if (col == null || mesh == null) return;
        if (col.transform != mesh && !mesh.IsChildOf(col.transform) ) { restRot[mesh] = Quaternion.Inverse(col.transform.rotation) * mesh.rotation; return; }
        if (col.transform != mesh) { restRot[mesh] = Quaternion.Inverse(col.transform.rotation) * mesh.rotation; return; }
        var go = new GameObject("WC_" + mesh.name);
        go.layer = mesh.gameObject.layer;
        go.transform.SetParent(mesh.parent, false);
        go.transform.position = mesh.position;
        go.transform.rotation = transform.rotation;
        var nc = go.AddComponent<WheelCollider>();
        nc.center = col.center;
        nc.radius = col.radius;
        var wmf = mesh.GetComponent<MeshFilter>();
        if (wmf != null && wmf.sharedMesh != null)
        {
            Vector3 ex = wmf.sharedMesh.bounds.extents;
            Vector3 ls = mesh.lossyScale;
            float rr = Mathf.Max(ex.y * Mathf.Abs(ls.y), ex.z * Mathf.Abs(ls.z));
            if (rr > 0.2f && rr < 0.8f) nc.radius = rr;   // görsel tekerlek kadar: araç havada kalmaz
        }
        nc.mass = col.mass;
        nc.suspensionDistance = col.suspensionDistance;
        nc.suspensionSpring = col.suspensionSpring;
        nc.forceAppPointDistance = col.forceAppPointDistance;
        nc.wheelDampingRate = col.wheelDampingRate;
        nc.forwardFriction = col.forwardFriction;
        nc.sidewaysFriction = col.sidewaysFriction;
        restRot[mesh] = Quaternion.Inverse(go.transform.rotation) * mesh.rotation;
        Destroy(col);
        col = nc;
    }

    void Update()
    {
        ReadInput();
    }

    static bool Finite(Vector3 v)
    {
        return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
    }

    void FixedUpdate()
    {
        // UI-PATCH: sonsuz / NaN hız oluşursa fizik çökmesin
        if (!rb.isKinematic && (!Finite(rb.linearVelocity) || !Finite(rb.angularVelocity) || !Finite(transform.position)))
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        if (rb.isKinematic) { UpdateWheelVisual(frontLeftCollider, frontLeftMesh); UpdateWheelVisual(frontRightCollider, frontRightMesh); UpdateWheelVisual(rearLeftCollider, rearLeftMesh); UpdateWheelVisual(rearRightCollider, rearRightMesh); return; }
        ApplyMotor();
        ApplySteering();
        ApplyAntiRoll(frontLeftCollider, frontRightCollider);
        ApplyAntiRoll(rearLeftCollider, rearRightCollider);

        // El freni yardımı: kilitli tekerlek tek başına yetmez; yatay hıza ters sabit yavaşlama eklenir (sert, ama savrulmadan durur)
        if (handbrake)
        {
            Vector3 hv = rb.linearVelocity; hv.y = 0f;
            float sp = hv.magnitude;
            if (sp > 0.4f)
            {
                float decel = Mathf.Lerp(3f, 9f, Mathf.Clamp01(sp / 12f));   // m/s²
                rb.AddForce(-hv / sp * rb.mass * Mathf.Min(decel, sp / Time.fixedDeltaTime), ForceMode.Force);
            }
        }

        // Servis freni yardımı (S): tekerlek freni tek başına yetmeyebilir; pedal oranında yatay hıza ters yavaşlama eklenir.
        // Pedal 0.3 sn'de dolar -> ani değil, ama güçlü (tam basışta ~7-8 m/s²). Gaza dokunmaz.
        if (!handbrake && brakePedal > 0.02f)
        {
            Vector3 sv = rb.linearVelocity; sv.y = 0f;
            float ssp = sv.magnitude;
            if (ssp > 0.3f)
            {
                float tn = baseBrake > 1f ? Mathf.Clamp(brakeTorque / baseBrake, 0.8f, 1.6f) : 1f;
                float dec = Mathf.Lerp(3.5f, 7.5f, Mathf.Clamp01(ssp / 15f)) * tn * brakePedal;
                rb.AddForce(-sv / ssp * rb.mass * Mathf.Min(dec, ssp / Time.fixedDeltaTime), ForceMode.Force);
            }
        }

        // Hızla orantılı yere bastırma kuvveti (yüksek hızda stabilite)
        float df = downforce * Mathf.Min(rb.linearVelocity.magnitude, 80f);
        if (!float.IsNaN(df) && !float.IsInfinity(df)) rb.AddForce(-transform.up * df);

        UpdateWheelVisual(frontLeftCollider, frontLeftMesh);
        UpdateWheelVisual(frontRightCollider, frontRightMesh);
        UpdateWheelVisual(rearLeftCollider, rearLeftMesh);
        UpdateWheelVisual(rearRightCollider, rearRightMesh);
    }

    void ReadInput()
    {
        float throttle = 0f;
        float steer = 0f;
        handbrake = false;
        hornPressed = false;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
            if (kb.spaceKey.isPressed) handbrake = true;
            if (kb.hKey.isPressed) hornPressed = true;
        }

        var gp = Gamepad.current;
        if (gp != null)
        {
            float gpThrottle = gp.rightTrigger.ReadValue() - gp.leftTrigger.ReadValue();
            if (Mathf.Abs(gpThrottle) > Mathf.Abs(throttle)) throttle = gpThrottle;

            float gpSteer = gp.leftStick.x.ReadValue();
            if (Mathf.Abs(gpSteer) > Mathf.Abs(steer)) steer = gpSteer;

            if (gp.buttonSouth.isPressed) handbrake = true;
            if (gp.buttonNorth.isPressed) hornPressed = true;
        }

        // ---- UI-PATCH: ekran kontrolleri (direksiyon / oklar / gaz / fren) + kilit ----
        if (UIDrive.Locked)
        {
            throttle = 0f;
            steer = 0f;
            handbrake = false;
            hornPressed = false;
        }
        else
        {
            if (Mathf.Abs(UIDrive.Throttle) > Mathf.Abs(throttle)) throttle = UIDrive.Throttle;
            if (Mathf.Abs(UIDrive.Steer) > Mathf.Abs(steer)) steer = UIDrive.Steer;
            if (UIDrive.Handbrake) handbrake = true;
            if (UIDrive.Horn) hornPressed = true;
        }
        // ---- /UI-PATCH ----

        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
    }

    void ApplyMotor()
    {
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward); // m/s
        float motor = 0f;
        float brake = 0f;
        float pedalTarget = 0f;

        if (Mathf.Abs(throttleInput) < 0.01f)
        {
            // Gaz yok: hafif motor freni
            brake = engineBrake;
        }
        else if (throttleInput > 0f && forwardSpeed < -0.5f)
        {
            // Geri giderken ileri bas -> fren (S/W ayakla basılan fren: aşağıda kademeli uygulanır)
            pedalTarget = Mathf.Abs(throttleInput);
        }
        else if (throttleInput < 0f && forwardSpeed > 0.5f)
        {
            // İleri giderken geri bas -> fren
            pedalTarget = Mathf.Abs(throttleInput);
        }
        else
        {
            // Normal sürüş (ileri veya geri)
            bool overSpeed = SpeedKmh > maxSpeedKmh;
            // Geri vites için hız sınırı daha düşük
            if (throttleInput < 0f && SpeedKmh > maxSpeedKmh * 0.3f) overSpeed = true;
            motor = overSpeed ? 0f : motorTorque * throttleInput * UIDrive.PowerScale; // UI-PATCH: hasar gücü düşürür
        }

        // Servis freni (S): pedal 0.3 sn'de tam basılır, bırakılınca hızlı açılır. Tam basışta ~0.85 g (≈8,5 m/s²) yavaşlama:
        // sert ve güvenli, ani kilitlenme / burun dalması yok. Güç aktarma ve gaz davranışına dokunmaz. Tuning "Fren" seviyesi gücü artırır.
        float dtp = Time.fixedDeltaTime;
        brakePedal = Mathf.MoveTowards(brakePedal, pedalTarget, dtp * (pedalTarget > brakePedal ? 3.2f : 10f));
        float frontMul = 1f, rearMul = 1f;
        if (brakePedal > 0.001f)
        {
            float tune = baseBrake > 1f ? brakeTorque / baseBrake : 1f;
            float rad = Mathf.Max(0.25f, frontLeftCollider.radius * Mathf.Abs(frontLeftCollider.transform.lossyScale.y));
            float perWheel = rb.mass * 8.5f * tune * rad / 4f;
            brake = perWheel * brakePedal;
            frontMul = 1.2f; rearMul = 0.8f;   // ağırlık öne kayar: ön fren biraz daha güçlü
        }

        // Arkadan çekiş
        rearLeftCollider.motorTorque = motor;
        rearRightCollider.motorTorque = motor;
        frontLeftCollider.motorTorque = 0f;
        frontRightCollider.motorTorque = 0f;

        // El freni (Space): dört tekerlek sert fren yapar, motor kesilir
        float fb = handbrake ? Mathf.Max(brake, brakeTorque) : brake * frontMul;
        frontLeftCollider.brakeTorque = fb;
        frontRightCollider.brakeTorque = fb;
        float rearBrake = handbrake ? Mathf.Max(handbrakeTorque, brakeTorque * 1.5f) : brake * rearMul;
        rearLeftCollider.brakeTorque = rearBrake;
        rearRightCollider.brakeTorque = rearBrake;
        if (handbrake) { rearLeftCollider.motorTorque = 0f; rearRightCollider.motorTorque = 0f; }
    }

    void ApplySteering()
    {
        // 1) Girdiyi yumuşat: çevirme, merkeze dönüş ve karşı direksiyon farklı hızlarda
        bool returning = Mathf.Abs(steerInput) < 0.01f;
        bool counter = !returning && steerSmoothed != 0f && Mathf.Sign(steerInput) != Mathf.Sign(steerSmoothed);

        float rate = returning ? steerReturnSpeed
                   : counter ? steerSpeed * counterSteerMultiplier
                   : steerSpeed;

        steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerInput, rate * UIDrive.SteerScale * Time.fixedDeltaTime);

        // 2) Hıza göre maksimum açıyı sınırla (eğriden)
        float speedRatio = Mathf.Clamp01(SpeedKmh / maxSpeedKmh);
        float maxAngleNow = maxSteerAngle * steerLimitBySpeed.Evaluate(speedRatio);
        float steerAngle = steerSmoothed * maxAngleNow; // derece, + = sağ

        // 3) Ackermann geometrisi: iç tekerlek daha fazla döner
        float leftAngle = steerAngle;
        float rightAngle = steerAngle;

        if (useAckermann && wheelBase > 0.01f && Mathf.Abs(steerAngle) > 0.01f)
        {
            float radius = wheelBase / Mathf.Tan(Mathf.Abs(steerAngle) * Mathf.Deg2Rad); // dönüş yarıçapı
            float half = trackWidth * 0.5f;

            float inner = Mathf.Atan(wheelBase / Mathf.Max(radius - half, 0.01f)) * Mathf.Rad2Deg;
            float outer = Mathf.Atan(wheelBase / (radius + half)) * Mathf.Rad2Deg;

            if (steerAngle > 0f) // sağa dönüş: sağ teker iç
            {
                rightAngle = inner;
                leftAngle = outer;
            }
            else                 // sola dönüş: sol teker iç
            {
                leftAngle = -inner;
                rightAngle = -outer;
            }
        }

        frontLeftCollider.steerAngle = leftAngle;
        frontRightCollider.steerAngle = rightAngle;
    }

    /// <summary>Anti-roll bar: viraj sırasında yalpalamayı ve devrilmeyi azaltır.</summary>
    void ApplyAntiRoll(WheelCollider left, WheelCollider right)
    {
        float travelL = 1f;
        float travelR = 1f;
        float sdL = Mathf.Max(0.05f, left.suspensionDistance);   // UI-PATCH: 0'a bölme -> Infinity engellendi
        float sdR = Mathf.Max(0.05f, right.suspensionDistance);

        bool groundedL = left.GetGroundHit(out WheelHit hitL);
        if (groundedL)
            travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / sdL;

        bool groundedR = right.GetGroundHit(out WheelHit hitR);
        if (groundedR)
            travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / sdR;

        float force = (travelL - travelR) * antiRollForce;
        if (float.IsNaN(force) || float.IsInfinity(force)) return;
        force = Mathf.Clamp(force, -antiRollForce * 3f, antiRollForce * 3f);

        if (groundedL)
            rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
        if (groundedR)
            rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
    }

    void UpdateWheelVisual(WheelCollider col, Transform mesh)
    {
        if (mesh == null) return;
        col.GetWorldPose(out Vector3 pos, out Quaternion rot);
        Quaternion rest;
        if (restRot.TryGetValue(mesh, out rest)) rot = rot * rest;
        mesh.SetPositionAndRotation(pos, rot);
    }
}
