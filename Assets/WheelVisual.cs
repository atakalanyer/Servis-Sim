
using UnityEngine;

public class WheelVisual : MonoBehaviour
{
    [System.Serializable]
    public class Wheel
    {
        public WheelCollider collider;
        public Transform mesh;
    }

    public Wheel frontLeft;
    public Wheel frontRight;
    public Wheel rearLeft;
    public Wheel rearRight;

    void Update()
    {
        UpdateWheel(frontLeft);
        UpdateWheel(frontRight);
        UpdateWheel(rearLeft);
        UpdateWheel(rearRight);
    }

    void UpdateWheel(Wheel wheel)
    {
        wheel.collider.GetWorldPose(
            out Vector3 position,
            out Quaternion rotation
        );

        wheel.mesh.position = position;
        wheel.mesh.rotation = rotation;
    }
}
