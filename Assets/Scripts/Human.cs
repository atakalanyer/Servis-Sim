using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kodla üretilen gerçekçi insan figürü: gövde, bacaklar, kollar, boyun, kafa, saç, göz, kıyafet, çanta.
/// Hareket hızından yürüme animasyonu (bacak/kol salınımı, sekme), dururken nefes alma, etrafa bakma,
/// otobüse el sallama ve bir hedefe dönme davranışları vardır.
/// </summary>
public class Human : MonoBehaviour
{
    public Transform body, legL, legR, armL, armR, head, torso;
    public bool kid;
    public bool wave;
    public Transform lookAt;
    public float lookRange = 40f;

    float phase, speedSm, idleT, seed;
    Vector3 lastPos;
    Quaternion restHead = Quaternion.identity;
    float baseScale = 1f;

    static readonly Color[] Skins =
    {
        new Color(0.96f, 0.80f, 0.68f), new Color(0.90f, 0.72f, 0.56f), new Color(0.80f, 0.60f, 0.45f),
        new Color(0.65f, 0.46f, 0.33f), new Color(0.48f, 0.33f, 0.24f), new Color(0.93f, 0.76f, 0.62f)
    };
    static readonly Color[] Hairs =
    {
        new Color(0.05f, 0.04f, 0.04f), new Color(0.16f, 0.1f, 0.06f), new Color(0.32f, 0.2f, 0.1f),
        new Color(0.55f, 0.38f, 0.16f), new Color(0.12f, 0.09f, 0.08f), new Color(0.45f, 0.45f, 0.46f)
    };
    static readonly Color[] Shirts =
    {
        new Color(0.85f, 0.25f, 0.25f), new Color(0.2f, 0.45f, 0.85f), new Color(0.95f, 0.75f, 0.2f), new Color(0.25f, 0.65f, 0.45f),
        new Color(0.9f, 0.9f, 0.92f), new Color(0.55f, 0.3f, 0.65f), new Color(0.95f, 0.5f, 0.2f), new Color(0.2f, 0.25f, 0.35f),
        new Color(0.9f, 0.45f, 0.6f), new Color(0.35f, 0.7f, 0.85f)
    };
    static readonly Color[] Pants =
    {
        new Color(0.12f, 0.14f, 0.22f), new Color(0.2f, 0.2f, 0.22f), new Color(0.32f, 0.26f, 0.2f), new Color(0.18f, 0.28f, 0.5f), new Color(0.1f, 0.1f, 0.1f)
    };
    static readonly Color[] Packs =
    {
        new Color(0.9f, 0.2f, 0.2f), new Color(0.15f, 0.5f, 0.9f), new Color(0.98f, 0.7f, 0.1f), new Color(0.2f, 0.75f, 0.4f), new Color(0.7f, 0.25f, 0.75f)
    };

    static readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { mats.Clear(); }

    static Material MatFor(Color c, float smooth)
    {
        Color32 k = c;
        int key = (k.r << 24) | (k.g << 16) | (k.b << 8) | (int)(smooth * 100f);
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        m = Prim.Mat(c, smooth);
        mats[key] = m;
        return m;
    }

    static Transform Part(PrimitiveType t, string n, Transform parent, Vector3 lp, Vector3 sc, Color c, float smooth = 0.25f)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = n;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = sc;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = MatFor(c, smooth);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go.transform;
    }

    static float R(int seed, int salt) { uint s = (uint)(seed * 73856093 ^ salt * 19349663); s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFF) / 65535f; }

    /// <summary>Yeni insan oluşturur. Kökü ayak tabanıdır, +Z ileridir.</summary>
    public static Human Create(Transform parent, Vector3 worldPos, int seed, bool kid)
    {
        var root = new GameObject("Person").transform;
        root.SetParent(parent, true);
        root.position = worldPos;
        var h = root.gameObject.AddComponent<Human>();
        h.kid = kid;
        h.seed = R(seed, 1) * 10f;

        bool female = R(seed, 2) > 0.5f;
        Color skin = Skins[(int)(R(seed, 3) * Skins.Length) % Skins.Length];
        Color hair = Hairs[(int)(R(seed, 4) * Hairs.Length) % Hairs.Length];
        Color shirt = Shirts[(int)(R(seed, 5) * Shirts.Length) % Shirts.Length];
        Color pants = Pants[(int)(R(seed, 6) * Pants.Length) % Pants.Length];
        float s = kid ? 0.72f : 0.93f + R(seed, 7) * 0.12f;
        h.baseScale = s;
        root.localScale = Vector3.one * s;

        var body = new GameObject("Body").transform;
        body.SetParent(root, false);
        h.body = body;

        // gövde
        var torso = new GameObject("Torso").transform;
        torso.SetParent(body, false);
        torso.localPosition = new Vector3(0f, 0.92f, 0f);
        h.torso = torso;
        float chest = female ? 0.33f : 0.38f;
        Part(PrimitiveType.Capsule, "Chest", torso, new Vector3(0f, 0.27f, 0f), new Vector3(chest, 0.29f, 0.22f), shirt, 0.15f);
        Part(PrimitiveType.Capsule, "Hips", torso, new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.12f, 0.21f), pants, 0.15f);
        if (!kid && R(seed, 8) > 0.55f)   // ceket / yelek
            Part(PrimitiveType.Capsule, "Jacket", torso, new Vector3(0f, 0.25f, 0.005f), new Vector3(chest + 0.025f, 0.26f, 0.235f), shirt * 0.62f, 0.1f);

        // bacaklar
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.09f : 0.09f;
            var leg = new GameObject(i == 0 ? "LegL" : "LegR").transform;
            leg.SetParent(body, false);
            leg.localPosition = new Vector3(x, 0.92f, 0f);
            Part(PrimitiveType.Capsule, "Leg", leg, new Vector3(0f, -0.43f, 0f), new Vector3(0.15f, 0.44f, 0.15f), pants, 0.12f);
            Part(PrimitiveType.Cube, "Shoe", leg, new Vector3(0f, -0.89f, 0.05f), new Vector3(0.13f, 0.08f, 0.28f), new Color(0.08f, 0.08f, 0.09f), 0.3f);
            if (i == 0) h.legL = leg; else h.legR = leg;
        }
        // kollar
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.23f : 0.23f;
            var arm = new GameObject(i == 0 ? "ArmL" : "ArmR").transform;
            arm.SetParent(body, false);
            arm.localPosition = new Vector3(x, 1.4f, 0f);
            Part(PrimitiveType.Capsule, "Arm", arm, new Vector3(0f, -0.26f, 0f), new Vector3(0.1f, 0.27f, 0.1f), shirt, 0.15f);
            Part(PrimitiveType.Sphere, "Hand", arm, new Vector3(0f, -0.56f, 0f), new Vector3(0.085f, 0.095f, 0.085f), skin, 0.3f);
            if (i == 0) h.armL = arm; else h.armR = arm;
        }
        // boyun + kafa
        Part(PrimitiveType.Cylinder, "Neck", body, new Vector3(0f, 1.5f, 0f), new Vector3(0.09f, 0.05f, 0.09f), skin, 0.3f);
        var head = new GameObject("Head").transform;
        head.SetParent(body, false);
        head.localPosition = new Vector3(0f, 1.57f, 0f);
        float hs = kid ? 1.22f : 1f;
        head.localScale = Vector3.one * hs;
        h.head = head;
        Part(PrimitiveType.Sphere, "Skull", head, new Vector3(0f, 0.08f, 0f), new Vector3(0.21f, 0.245f, 0.23f), skin, 0.35f);
        Part(PrimitiveType.Sphere, "Hair", head, new Vector3(0f, 0.125f, -0.018f), new Vector3(0.225f, 0.2f, 0.245f), hair, 0.5f);
        bool longHair = female && R(seed, 9) > 0.35f;
        if (longHair) Part(PrimitiveType.Capsule, "HairBack", head, new Vector3(0f, -0.01f, -0.095f), new Vector3(0.2f, 0.17f, 0.09f), hair, 0.5f);
        else if (female) Part(PrimitiveType.Sphere, "Pony", head, new Vector3(0f, 0.04f, -0.14f), new Vector3(0.07f, 0.09f, 0.07f), hair, 0.5f);
        Part(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.045f, 0.09f, 0.1f), new Vector3(0.028f, 0.03f, 0.02f), new Color(0.05f, 0.04f, 0.04f), 0.8f);
        Part(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.045f, 0.09f, 0.1f), new Vector3(0.028f, 0.03f, 0.02f), new Color(0.05f, 0.04f, 0.04f), 0.8f);
        Part(PrimitiveType.Sphere, "Nose", head, new Vector3(0f, 0.055f, 0.115f), new Vector3(0.035f, 0.04f, 0.035f), skin * 0.95f, 0.3f);

        // aksesuar: okul çantası (çocuk) / çanta (yetişkin)
        if (kid) Part(PrimitiveType.Cube, "Backpack", body, new Vector3(0f, 1.2f, -0.17f), new Vector3(0.3f, 0.38f, 0.16f), Packs[(int)(R(seed, 10) * Packs.Length) % Packs.Length], 0.3f);
        else if (R(seed, 11) > 0.5f) Part(PrimitiveType.Cube, "Bag", body, new Vector3(0.26f, 0.78f, 0.02f), new Vector3(0.1f, 0.28f, 0.3f), new Color(0.2f, 0.14f, 0.1f), 0.3f);
        return h;
    }

    void Start()
    {
        lastPos = transform.position;
        if (head != null) restHead = head.localRotation;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 d = transform.position - lastPos;
        d.y = 0f;
        float sp = d.magnitude / dt;
        lastPos = transform.position;
        speedSm = Mathf.Lerp(speedSm, Mathf.Min(sp, 6f), 1f - Mathf.Exp(-10f * dt));
        float k = Mathf.Clamp01(speedSm / 1.3f);
        idleT += dt;

        phase += speedSm * (kid ? 5.2f : 4.0f) * dt;
        float sw = Mathf.Sin(phase) * 36f * k;
        if (legL != null) legL.localRotation = Quaternion.Euler(sw, 0f, 0f);
        if (legR != null) legR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
        if (armL != null) armL.localRotation = Quaternion.Euler(-sw * 0.8f, 0f, 3f);
        if (armR != null)
        {
            if (wave && k < 0.15f)
                armR.localRotation = Quaternion.Euler(-158f + Mathf.Sin(idleT * 9f + seed) * 16f, 0f, -14f + Mathf.Sin(idleT * 9f + seed) * 10f);
            else armR.localRotation = Quaternion.Euler(sw * 0.8f, 0f, -3f);
        }
        if (body != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.045f * k;
            body.localPosition = new Vector3(0f, bob, 0f);
            body.localRotation = Quaternion.Euler(k * 3f, Mathf.Sin(phase) * 4f * k, 0f);
        }
        if (torso != null)
        {
            float br = 1f + 0.012f * Mathf.Sin(idleT * 1.7f + seed);
            torso.localScale = new Vector3(1f, br, 1f);
        }
        // başı çevir: hedef varsa ona, yoksa etrafa bak
        if (head != null)
        {
            float yaw = Mathf.Sin(idleT * 0.45f + seed) * 28f * (1f - k);
            float pitch = Mathf.Sin(idleT * 0.31f + seed * 2f) * 5f;
            if (lookAt != null)
            {
                Vector3 to = lookAt.position - transform.position;
                to.y = 0f;
                if (to.magnitude < lookRange && k < 0.2f)
                {
                    float want = Mathf.DeltaAngle(transform.eulerAngles.y, Quaternion.LookRotation(to).eulerAngles.y);
                    float rot = Mathf.MoveTowardsAngle(0f, want, 120f * dt);
                    transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y + rot, 0f);
                    yaw = Mathf.Clamp(want - rot, -50f, 50f);
                }
            }
            head.localRotation = restHead * Quaternion.Euler(pitch, yaw, 0f);
        }
    }

    /// <summary>Ayak tabanını zemine oturtur.</summary>
    public static float GroundY(Vector3 p, float fallback)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(p.x, fallback + 2.5f, p.z), Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            if (hit.normal.y > 0.5f) return hit.point.y;
        return fallback;
    }
}
