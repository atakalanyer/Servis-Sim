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
    public float ForwardSpeed => Vector3.Dot(rb.linearVelocity, transform.forward);
    /// <summary>Araç gerçekten geri doğru hareket ediyorsa true (sadece S'ye basmak yetmez).</summary>
    public bool IsReversing => ForwardSpeed < -0.5f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // Ağırlık merkezini aşağı çek: devrilmeyi ciddi şekilde azaltır
        rb.centerOfMass = centerOfMassOffset;

        // Ackermann için dingil mesafesi ve iz genişliğini WheelCollider konumlarından hesapla
        Vector3 fl = transform.InverseTransformPoint(frontLeftCollider.transform.position);
        Vector3 fr = transform.InverseTransformPoint(frontRightCollider.transform.position);
        Vector3 rl = transform.InverseTransformPoint(rearLeftCollider.transform.position);
        Vector3 rr = transform.InverseTransformPoint(rearRightCollider.transform.position);
        wheelBase = Mathf.Abs((fl.z + fr.z) * 0.5f - (rl.z + rr.z) * 0.5f);
        trackWidth = Mathf.Abs(fl.x - fr.x);
    }

    void Update()
    {
        ReadInput();
    }

    void FixedUpdate()
    {
        ApplyMotor();
        ApplySteering();
        ApplyAntiRoll(frontLeftCollider, frontRightCollider);
        ApplyAntiRoll(rearLeftCollider, rearRightCollider);

        // Hızla orantılı yere bastırma kuvveti (yüksek hızda stabilite)
        rb.AddForce(-transform.up * downforce * rb.linearVelocity.magnitude);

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

        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
    }

    void ApplyMotor()
    {
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward); // m/s
        float motor = 0f;
        float brake = 0f;

        if (Mathf.Abs(throttleInput) < 0.01f)
        {
            // Gaz yok: hafif motor freni
            brake = engineBrake;
        }
        else if (throttleInput > 0f && forwardSpeed < -0.5f)
        {
            // Geri giderken ileri bas -> fren
            brake = brakeTorque * throttleInput;
        }
        else if (throttleInput < 0f && forwardSpeed > 0.5f)
        {
            // İleri giderken geri bas -> fren
            brake = brakeTorque * -throttleInput;
        }
        else
        {
            // Normal sürüş (ileri veya geri)
            bool overSpeed = SpeedKmh > maxSpeedKmh;
            // Geri vites için hız sınırı daha düşük
            if (throttleInput < 0f && SpeedKmh > maxSpeedKmh * 0.3f) overSpeed = true;
            motor = overSpeed ? 0f : motorTorque * throttleInput;
        }

        // Arkadan çekiş
        rearLeftCollider.motorTorque = motor;
        rearRightCollider.motorTorque = motor;
        frontLeftCollider.motorTorque = 0f;
        frontRightCollider.motorTorque = 0f;

        // Fren (tüm tekerlekler)
        frontLeftCollider.brakeTorque = brake;
        frontRightCollider.brakeTorque = brake;

        float rearBrake = handbrake ? handbrakeTorque : brake;
        rearLeftCollider.brakeTorque = rearBrake;
        rearRightCollider.brakeTorque = rearBrake;
    }

    void ApplySteering()
    {
        // 1) Girdiyi yumuşat: çevirme, merkeze dönüş ve karşı direksiyon farklı hızlarda
        bool returning = Mathf.Abs(steerInput) < 0.01f;
        bool counter = !returning && steerSmoothed != 0f && Mathf.Sign(steerInput) != Mathf.Sign(steerSmoothed);

        float rate = returning ? steerReturnSpeed
                   : counter ? steerSpeed * counterSteerMultiplier
                   : steerSpeed;

        steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerInput, rate * Time.fixedDeltaTime);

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

        bool groundedL = left.GetGroundHit(out WheelHit hitL);
        if (groundedL)
            travelL = (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance;

        bool groundedR = right.GetGroundHit(out WheelHit hitR);
        if (groundedR)
            travelR = (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance;

        float force = (travelL - travelR) * antiRollForce;

        if (groundedL)
            rb.AddForceAtPosition(left.transform.up * -force, left.transform.position);
        if (groundedR)
            rb.AddForceAtPosition(right.transform.up * force, right.transform.position);
    }

    void UpdateWheelVisual(WheelCollider col, Transform mesh)
    {
        if (mesh == null) return;
        col.GetWorldPose(out Vector3 pos, out Quaternion rot);
        mesh.SetPositionAndRotation(pos, rot);
    }
}
