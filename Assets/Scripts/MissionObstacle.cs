using System.Collections.Generic;
using ServisMap.Levels;
using UnityEngine;

/// <summary>
/// Görev level'indeki yol engelleri (LevelData.obstacles). Görseller kodla çizilir (paket prefab'ı gerekmez);
/// etkiler: çukur ve tümsek sarsar + hasar verir, kasis titretir, kaygan zemin tutuşu düşürür,
/// barikat ve yol çalışması katı engeldir (çarpma hasarı VehicleCollisionReporter'dan gelir).
/// </summary>
public class MissionObstacle : MonoBehaviour
{
    public ObstacleType type;
    public Vector2 size = new Vector2(3f, 2f);

    Rigidbody carRb;
    bool inside;
    float cooldown, shakeT;
    readonly List<WheelCollider> wheels = new List<WheelCollider>();
    readonly List<float> fwdStiff = new List<float>(), sideStiff = new List<float>();
    bool slipOn;

    public static void BuildAll(Transform parent, LevelData d)
    {
        if (d == null || d.obstacles == null) return;
        var root = new GameObject("Obstacles").transform;
        root.SetParent(parent, false);
        int n = Mathf.Min(d.obstacles.Count, 120);
        for (int i = 0; i < n; i++) Build(root, d.obstacles[i]);
    }

    static void Build(Transform parent, ObstacleInfo info)
    {
        var go = new GameObject("Obstacle_" + info.type);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(info.position, Quaternion.Euler(0f, info.yaw, 0f));
        var m = go.AddComponent<MissionObstacle>();
        m.type = info.type;
        m.size = new Vector2(Mathf.Max(0.5f, info.size.x), Mathf.Max(0.5f, info.size.y));
        m.Setup();
    }

    bool Solid { get { return type == ObstacleType.Barricade || type == ObstacleType.RoadWork; } }

    void Setup()
    {
        var trig = gameObject.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.size = new Vector3(size.x, 2f, size.y);
        trig.center = new Vector3(0f, 1f, 0f);
        if (Solid)
        {
            var solid = new GameObject("Solid").AddComponent<BoxCollider>();
            solid.transform.SetParent(transform, false);
            solid.size = new Vector3(size.x, 1.2f, Mathf.Max(0.6f, size.y));
            solid.center = new Vector3(0f, 0.6f, 0f);
        }
        BuildVisual();
    }

    // ------------------------------------------------------------------ görsel
    void BuildVisual()
    {
        float w = size.x, l = size.y;
        Color red = new Color(0.85f, 0.1f, 0.08f), white = new Color(0.95f, 0.95f, 0.95f), yellow = new Color(1f, 0.8f, 0.05f), black = new Color(0.05f, 0.05f, 0.06f);
        switch (type)
        {
            case ObstacleType.Pothole:
            {
                float d = Mathf.Min(w, l);
                var c = Prim.Make(PrimitiveType.Cylinder, "Hole", transform, new Vector3(0f, 0.015f, 0f), new Vector3(d, 0.012f, d), new Color(0.07f, 0.06f, 0.05f), false, 0.05f);
                c.transform.localScale = new Vector3(w, 0.012f, l);
                Prim.Make(PrimitiveType.Cylinder, "Rim", transform, new Vector3(0f, 0.008f, 0f), new Vector3(w * 1.18f, 0.006f, l * 1.18f), new Color(0.2f, 0.18f, 0.16f), false, 0.05f);
                break;
            }
            case ObstacleType.SpeedBump:
            {
                int n = Mathf.Max(3, Mathf.CeilToInt(w / 0.6f));
                float cw = w / n;
                for (int i = 0; i < n; i++)
                    Prim.Make(PrimitiveType.Cube, "Bump" + i, transform, new Vector3(-w / 2f + cw * (i + 0.5f), 0.045f, 0f), new Vector3(cw, 0.09f, Mathf.Min(l, 1.2f)), i % 2 == 0 ? yellow : black, false, 0.25f);
                break;
            }
            case ObstacleType.RumbleStrip:
            {
                int n = Mathf.Max(3, Mathf.CeilToInt(l / 0.45f));
                for (int i = 0; i < n; i++)
                    Prim.Make(PrimitiveType.Cube, "Strip" + i, transform, new Vector3(0f, 0.02f, -l / 2f + (i + 0.5f) * (l / n)), new Vector3(w, 0.04f, l / n * 0.55f), i % 2 == 0 ? new Color(1f, 0.55f, 0.1f) : new Color(0.9f, 0.9f, 0.9f), false, 0.2f);
                break;
            }
            case ObstacleType.SlipperyRoad:
            {
                var mr = Prim.MakeGlow(PrimitiveType.Cube, "Oil", transform, new Vector3(0f, 0.025f, 0f), new Vector3(w, 0.02f, l), new Color(0.25f, 0.6f, 1f, 0.38f));
                mr.GetComponent<Renderer>().sharedMaterial = Prim.Mat(new Color(0.25f, 0.6f, 1f, 0.38f), 0.95f, 0f, true, false);
                break;
            }
            case ObstacleType.Barricade:
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(w / 1.0f));
                float cw = w / n;
                for (int i = 0; i < n; i++)
                {
                    var b = Prim.Make(PrimitiveType.Cube, "Barrier" + i, transform, new Vector3(-w / 2f + cw * (i + 0.5f), 0.7f, 0f), new Vector3(cw * 0.94f, 0.28f, 0.3f), i % 2 == 0 ? red : white, false, 0.3f);
                    Prim.Make(PrimitiveType.Cube, "Leg" + i, b.transform.parent, new Vector3(-w / 2f + cw * (i + 0.5f), 0.35f, 0f), new Vector3(0.1f, 0.7f, 0.1f), new Color(0.3f, 0.3f, 0.32f), false, 0.3f);
                }
                Prim.Make(PrimitiveType.Cube, "Sign", transform, new Vector3(0f, 1.4f, -1.6f), new Vector3(0.9f, 0.9f, 0.05f), yellow, false, 0.3f);
                break;
            }
            case ObstacleType.RoadWork:
            {
                for (float z = -l / 2f; z <= l / 2f; z += 2f)
                {
                    float k = Mathf.Clamp01((z + l / 2f) / 4f);
                    Vector3 p = new Vector3(Mathf.Lerp(w / 2f, -w / 2f, k), 0.28f, z);
                    Prim.Make(PrimitiveType.Cylinder, "Cone", transform, p, new Vector3(0.3f, 0.28f, 0.3f), new Color(1f, 0.45f, 0.05f), false, 0.3f);
                    Prim.Make(PrimitiveType.Cylinder, "ConeTop", transform, p + Vector3.up * 0.08f, new Vector3(0.22f, 0.06f, 0.22f), white, false, 0.3f);
                }
                Prim.Make(PrimitiveType.Cylinder, "Barrel1", transform, new Vector3(w / 4f, 0.45f, 0f), new Vector3(0.55f, 0.45f, 0.55f), new Color(0.1f, 0.35f, 0.8f), false, 0.3f);
                Prim.Make(PrimitiveType.Cube, "Warn", transform, new Vector3(0f, 0.6f, -l / 2f - 1.5f), new Vector3(Mathf.Min(w, 2.4f), 0.5f, 0.08f), yellow, false, 0.3f);
                break;
            }
        }
    }

    // ------------------------------------------------------------------ etki
    bool IsPlayer(Collider other)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.player == null || other == null) return false;
        var rb = other.attachedRigidbody;
        return rb != null && rb.transform == gm.player;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other) || inside) return;
        var gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying) return;
        inside = true;
        carRb = other.attachedRigidbody;
        float kmh = gm.SpeedKmh;
        switch (type)
        {
            case ObstacleType.Pothole:
                if (kmh > 12f && cooldown <= 0f)
                {
                    Jolt(Mathf.Clamp(kmh / 40f, 0.4f, 1.4f) * 1.1f);
                    gm.TakeDamage(Mathf.Clamp(0.01f + kmh * 0.0003f, 0.01f, 0.04f));
                    UIAudio.Error();
                    cooldown = 1f;
                }
                break;
            case ObstacleType.SpeedBump:
                if (kmh > 22f && cooldown <= 0f)
                {
                    Jolt(Mathf.Clamp(kmh / 45f, 0.4f, 1.6f) * 1.2f);
                    if (kmh > 40f) gm.TakeDamage(Mathf.Clamp((kmh - 40f) * 0.0006f, 0.005f, 0.03f));
                    cooldown = 1f;
                }
                break;
            case ObstacleType.SlipperyRoad:
                SetSlip(true);
                if (UIManager.Instance != null) UIManager.Instance.ShowMessage("Kaygan zemin! Yavaşla", true);
                break;
        }
    }

    void OnTriggerStay(Collider other)
    {
        if (!inside || type != ObstacleType.RumbleStrip || !IsPlayer(other)) return;
        var gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying || carRb == null) return;
        shakeT -= Time.deltaTime;
        if (shakeT <= 0f && gm.SpeedKmh > 10f)
        {
            shakeT = 0.11f;
            carRb.AddForce(Vector3.up * carRb.mass * 0.28f, ForceMode.Impulse);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!inside || !IsPlayer(other)) return;
        inside = false;
        if (type == ObstacleType.SlipperyRoad) SetSlip(false);
    }

    void Update() { if (cooldown > 0f) cooldown -= Time.deltaTime; }

    void OnDisable() { if (slipOn) SetSlip(false); }

    void Jolt(float power)
    {
        if (carRb == null) return;
        carRb.AddForce(Vector3.up * carRb.mass * 1.5f * power, ForceMode.Impulse);
        carRb.AddTorque(transform.right * carRb.mass * 0.35f * power, ForceMode.Impulse);
    }

    void SetSlip(bool on)
    {
        if (on == slipOn) return;
        if (on)
        {
            if (carRb == null) return;
            wheels.Clear(); fwdStiff.Clear(); sideStiff.Clear();
            var wcs = carRb.GetComponentsInChildren<WheelCollider>();
            for (int i = 0; i < wcs.Length; i++)
            {
                var wc = wcs[i];
                wheels.Add(wc);
                var f = wc.forwardFriction; var s = wc.sidewaysFriction;
                fwdStiff.Add(f.stiffness); sideStiff.Add(s.stiffness);
                f.stiffness *= 0.55f; s.stiffness *= 0.4f;
                wc.forwardFriction = f; wc.sidewaysFriction = s;
            }
            slipOn = true;
        }
        else
        {
            for (int i = 0; i < wheels.Count; i++)
            {
                var wc = wheels[i];
                if (wc == null) continue;
                var f = wc.forwardFriction; var s = wc.sidewaysFriction;
                f.stiffness = fwdStiff[i]; s.stiffness = sideStiff[i];
                wc.forwardFriction = f; wc.sidewaysFriction = s;
            }
            wheels.Clear(); fwdStiff.Clear(); sideStiff.Clear();
            slipOn = false;
        }
    }
}
