using UnityEngine;

/// <summary>Yakıt istasyonu. Boş GameObject'e ekle; servis yavaşça girerse depo dolar.</summary>
public class FuelStation : MonoBehaviour
{
    public float radius = 9f;
    public float maxSpeedKmh = 15f;
    [Tooltip("Saniyede dolan yakıt oranı (0..1).")]
    public float fillRate = 0.35f;
    public bool autoVisual = true;

    bool wasInside;
    float msgCooldown;

    void Start()
    {
        if (autoVisual && transform.childCount == 0) BuildVisual();
    }

    void BuildVisual()
    {
        Color red = new Color(0.9f, 0.2f, 0.2f);
        Prim.MakeGlow(PrimitiveType.Cylinder, "Disc", transform, new Vector3(0f, 0.04f, 0f), new Vector3(radius * 1.6f, 0.04f, radius * 1.6f), new Color(1f, 0.4f, 0.1f, 0.4f));
        Prim.Make(PrimitiveType.Cube, "Pump", transform, new Vector3(radius * 0.85f, 1.1f, 0f), new Vector3(0.9f, 2.2f, 1.2f), red, true, 0.5f);
        Prim.Make(PrimitiveType.Cube, "PumpScreen", transform, new Vector3(radius * 0.85f - 0.47f, 1.5f, 0f), new Vector3(0.05f, 0.6f, 0.8f), new Color(0.1f, 0.9f, 0.6f), false, 0.7f);
        Prim.Make(PrimitiveType.Cube, "Canopy", transform, new Vector3(radius * 0.85f, 4.4f, 0f), new Vector3(5f, 0.3f, 7f), new Color(0.95f, 0.95f, 0.98f), false, 0.4f);
        Prim.Make(PrimitiveType.Cylinder, "Pillar", transform, new Vector3(radius * 0.85f + 2.2f, 2.1f, 3.0f), new Vector3(0.25f, 2.1f, 0.25f), new Color(0.7f, 0.72f, 0.8f), false, 0.5f);
        Prim.Make(PrimitiveType.Cylinder, "Pillar2", transform, new Vector3(radius * 0.85f + 2.2f, 2.1f, -3.0f), new Vector3(0.25f, 2.1f, 0.25f), new Color(0.7f, 0.72f, 0.8f), false, 0.5f);
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (msgCooldown > 0f) msgCooldown -= Time.deltaTime;
        if (gm == null || !gm.IsPlaying || gm.player == null) return;
        Vector3 d = gm.player.position - transform.position;
        d.y = 0f;
        bool inside = d.magnitude <= radius;
        if (inside)
        {
            if (gm.SpeedKmh <= maxSpeedKmh)
            {
                if (gm.fuel < 0.999f)
                {
                    gm.SetFuel(gm.fuel + fillRate * Time.deltaTime);
                    if (UIManager.Instance != null) UIManager.Instance.SetStopProgress(gm.fuel, "Yakıt dolduruluyor...");
                    if (gm.fuel >= 0.999f && msgCooldown <= 0f)
                    {
                        msgCooldown = 5f;
                        UIAudio.Coin();
                        if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Depo dolu!", false);
                    }
                }
                else if (UIManager.Instance != null) UIManager.Instance.SetStopProgress(0f, "");
            }
            else if (UIManager.Instance != null) UIManager.Instance.SetStopProgress(0f, "Yakıt için yavaşla!");
            wasInside = true;
        }
        else if (wasInside)
        {
            wasInside = false;
            if (UIManager.Instance != null) UIManager.Instance.SetStopProgress(0f, "");
        }
    }
}
