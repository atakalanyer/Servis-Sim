using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SimpleBusController : MonoBehaviour
{
    public float moveSpeed = 12f;
    public float turnSpeed = 70f;
    public float brakeDrag = 5f;
    public float normalDrag = 0.2f;

    private Rigidbody rb;
    private bool engineOn = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        // Aracın kendi kendine yan yatıp takla atmasını bir nebze dizginlemek istersen:
        // rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.I))
        {
            engineOn = !engineOn;
        }
    }

    void FixedUpdate()
    {
        if (!engineOn)
        {
            rb.linearDamping = brakeDrag;
            return;
        }

        float throttle = Input.GetKey(KeyCode.W) ? 1f : (Input.GetKey(KeyCode.S) ? -0.6f : 0f);
        float steer = 0f;
        if (Input.GetKey(KeyCode.A)) steer = -1f;
        if (Input.GetKey(KeyCode.D)) steer = 1f;

        bool braking = Input.GetKey(KeyCode.Space);
        rb.linearDamping = braking ? brakeDrag : normalDrag;

        // İleri / geri hareket (mevcut dikey düşme hızını koruyarak)
        Vector3 forwardMove = transform.forward * (throttle * moveSpeed);
        Vector3 targetVelocity = new Vector3(forwardMove.x, rb.linearVelocity.y, forwardMove.z);
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, targetVelocity, Time.fixedDeltaTime * 6f);

        // Sadece hareket halindeyken veya hafifçe dönüş
        if (Mathf.Abs(throttle) > 0.01f || rb.linearVelocity.magnitude > 0.5f)
        {
            float directionSign = throttle < -0.01f ? -1f : 1f;
            float turnAmount = steer * directionSign * turnSpeed * Time.fixedDeltaTime;
            Quaternion turnRotation = Quaternion.Euler(0f, turnAmount, 0f);
            rb.MoveRotation(rb.rotation * turnRotation);
        }
    }
}