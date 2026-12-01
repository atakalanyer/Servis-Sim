using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yolcu durağı. Pickup: yolcu bindirir. Dropoff: yolcu indirir (okul / iş yeri durağı).
/// Servis durakta yavaşlayıp kısa süre beklerse işlem yapılır. Görseli (disk, ışık huzmesi, tabela, bekleyen insanlar) kodla üretilir.
/// Haritaya elle de konabilir: boş GameObject + bu bileşen.
/// </summary>
public class ServiceStop : MonoBehaviour
{
    public enum Kind { Pickup, Dropoff, Arrive }

    public Kind kind = Kind.Pickup;
    public string stopName = "Durak";
    [Tooltip("Pickup: binen yolcu sayısı. Dropoff: 0 = araçtaki herkes.")]
    public int count = 1;
    public float radius = 9f;
    public float holdTime = 1.2f;
    public float maxSpeedKmh = 14f;
    public bool startActive = true;
    [Tooltip("Bu durak tamamlanınca açılacak durak (isteğe bağlı).")]
    public ServiceStop next;
    public bool autoVisual = true;
    [Tooltip("0'dan büyükse durak bu kadar saniye sonra yeniden açılır.")]
    public float reactivateAfter = 0f;
    [Tooltip("Görev varış noktası: tamamlanınca görev biter.")]
    public bool isFinal;
    [Tooltip("Durağın baktığı yön (derece). Doluysa yolcular aracın sağındaki kaldırımda beklerken bu yön kullanılır.")]
    public bool useYaw;
    public float yaw;

    public bool Active { get; private set; }
    public bool Completed { get; private set; }
    float progress;
    GameObject visual;
    Transform beam;
    Transform label;
    TextMesh labelText;
    bool wasInside;
    readonly List<Transform> crowd = new List<Transform>();
    readonly List<float> crowdPhase = new List<float>();
    Transform crowdRoot;

    void Start()
    {
        Active = startActive;
        if (autoVisual) BuildVisual();
        if (visual != null) visual.SetActive(Active);
        if (crowdRoot != null) crowdRoot.gameObject.SetActive(Active);
        if (GameManager.Instance != null) GameManager.Instance.RegisterStop(this);
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.UnregisterStop(this);
    }

    public void SetActive(bool v)
    {
        Active = v;
        progress = 0f;
        if (visual != null) visual.SetActive(v);
        if (crowdRoot != null && !boarding) crowdRoot.gameObject.SetActive(v);
    }

    // ------------------------------------------------------------------ görsel
    void BuildVisual()
    {
        Color c = kind == Kind.Pickup ? new Color(1f, 0.78f, 0.1f, 0.5f) : (kind == Kind.Arrive ? new Color(0.3f, 0.65f, 1f, 0.5f) : new Color(0.2f, 0.9f, 0.55f, 0.5f));
        visual = new GameObject("StopVisual");
        visual.transform.SetParent(transform, false);
        Prim.MakeGlow(PrimitiveType.Cylinder, "Disc", visual.transform, new Vector3(0f, 0.06f, 0f), new Vector3(radius * 1.6f, 0.04f, radius * 1.6f), c);
        var b = Prim.MakeGlow(PrimitiveType.Cylinder, "Beam", visual.transform, new Vector3(0f, 9f, 0f), new Vector3(1.8f, 9f, 1.8f), new Color(c.r, c.g, c.b, 0.26f));
        beam = b.transform;
        // direk + tabela
        Color sign = kind == Kind.Pickup ? new Color(1f, 0.78f, 0.1f) : new Color(0.2f, 0.85f, 0.5f);
        Prim.Make(PrimitiveType.Cylinder, "Pole", visual.transform, new Vector3(radius * 0.62f, 1.6f, 0f), new Vector3(0.14f, 1.6f, 0.14f), new Color(0.75f, 0.78f, 0.85f), false, 0.6f);
        Prim.Make(PrimitiveType.Cube, "Sign", visual.transform, new Vector3(radius * 0.62f, 3.4f, 0f), new Vector3(0.18f, 0.9f, 1.3f), sign, false, 0.4f);

        BuildLabel();

        if (kind == Kind.Pickup) BuildCrowd();
    }

    void BuildLabel()
    {
        try
        {
            var go = new GameObject("Label");
            go.transform.SetParent(visual.transform, false);
            go.transform.localPosition = new Vector3(0f, 6.2f, 0f);
            var tm = go.AddComponent<TextMesh>();
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) { Destroy(go); return; }
            tm.font = f;
            tm.text = stopName;
            tm.fontSize = 64;
            tm.characterSize = 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) { mr.sharedMaterial = f.material; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            label = go.transform;
            labelText = tm;
        }
        catch (System.Exception) { label = null; }
    }

    // yaya kaldırımı: yol ağından dışarıda kalan en yakın nokta
    Vector3 curbPoint, curbOut = Vector3.forward;
    bool hasCurb;

    bool FindCurb()
    {
        if (useYaw)
        {
            // Görev durağı: araç yol kenarında durur; kaldırım aracın sağındadır (sağdan trafik)
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            curbOut = right;
            Vector3 cp0 = transform.position + right * 3.4f;
            cp0.y = Human.GroundY(cp0, transform.position.y);
            if (Mathf.Abs(cp0.y - transform.position.y) > 1.2f) cp0.y = transform.position.y;
            curbPoint = cp0;
            return true;
        }
        var map = MapRuntime.I;
        var g = map != null ? map.Graph : null;
        if (g == null || !g.Valid) return false;
        float bestD = float.MaxValue;
        Vector3 bestDir = Vector3.forward;
        Vector3 c = transform.position;
        for (int a = 0; a < 16; a++)
        {
            float ang = a * Mathf.PI * 2f / 16f;
            Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
            for (float d = 3f; d <= 15f; d += 1f)
            {
                Vector3 p = c + dir * d;
                int n = g.Nearest(p);
                if (n < 0) continue;
                Vector3 q = g.P[n];
                float dist = Mathf.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z));
                if (dist > 4.6f)
                {
                    if (d < bestD) { bestD = d; bestDir = dir; }
                    break;
                }
            }
        }
        if (bestD >= float.MaxValue) return false;
        curbOut = bestDir;
        Vector3 cp = c + bestDir * (bestD + 0.4f);
        cp.y = Human.GroundY(cp, c.y);
        if (Mathf.Abs(cp.y - c.y) > 1.2f) cp.y = c.y;
        curbPoint = cp;
        return true;
    }

    bool KidsHere { get { var gm = GameManager.Instance; return gm != null && !gm.IsFree && Missions.Kids(gm.Level); } }

    void BuildCrowd()
    {
        crowdRoot = new GameObject("Crowd").transform;
        crowdRoot.SetParent(transform, true);
        hasCurb = FindCurb();
        int n = Mathf.Clamp(count, 1, 6);
        var map = MapRuntime.I;
        bool night = map != null && map.TimeOfDay > 0;
        Vector3 center, faceDir;
        if (hasCurb)
        {
            faceDir = -curbOut;
            Quaternion rot = Quaternion.LookRotation(faceDir, Vector3.up);
            StopProps.Shelter(crowdRoot, curbPoint + curbOut * 0.9f, rot, kind == Kind.Pickup ? "DURAK" : (KidsHere ? "OKUL" : "VARIŞ"), kind == Kind.Pickup ? new Color(1f, 0.78f, 0.1f) : new Color(0.2f, 0.9f, 0.55f), night);
            center = curbPoint + curbOut * 0.1f;
        }
        else
        {
            faceDir = Vector3.back;
            center = transform.position + new Vector3(0f, 0f, 2.2f);
        }
        Vector3 right = Vector3.Cross(Vector3.up, faceDir).normalized;
        for (int i = 0; i < n; i++)
        {
            float off = (i - (n - 1) * 0.5f) * 0.85f;
            Vector3 wp = center + right * off + faceDir * (0.3f + (i % 2) * 0.35f);
            wp.y = Human.GroundY(wp, center.y);
            var hm = Human.Create(crowdRoot, wp, i * 7 + stopName.Length * 13 + (int)(transform.position.x * 3f), KidsHere);
            hm.transform.rotation = Quaternion.LookRotation(faceDir, Vector3.up) * Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f);
            hm.wave = i % 2 == 0;
            crowd.Add(hm.transform);
            crowdPhase.Add(i * 1.3f);
        }
    }

    bool boarding;

    void StartBoarding(Transform bus)
    {
        if (crowdRoot == null || bus == null) return;
        boarding = true;
        UIAudio.DoorHiss();
        crowdRoot.gameObject.SetActive(true);
        StartCoroutine(BoardRoutine(bus));
    }

    Vector3 DoorPoint(Transform bus)
    {
        float side = 1f;
        if (hasCurb) side = Vector3.Dot(curbOut, bus.right) >= 0f ? 1f : -1f;
        Vector3 p = bus.position + bus.right * (1.35f * side) + bus.forward * 1.1f;
        return p;
    }

    IEnumerator BoardRoutine(Transform bus)
    {
        float t = 0f;
        int n = crowd.Count;
        var done = new bool[n];
        var delay = new float[n];
        for (int i = 0; i < n; i++)
        {
            delay[i] = i * 0.3f;
            var hm = crowd[i] != null ? crowd[i].GetComponent<Human>() : null;
            if (hm != null) { hm.wave = false; hm.lookAt = null; }
        }
        int left = n;
        while (left > 0 && t < 9f)
        {
            t += Time.deltaTime;
            if (bus == null) break;
            Vector3 door = DoorPoint(bus);
            for (int i = 0; i < n; i++)
            {
                if (done[i]) continue;
                if (crowd[i] == null) { done[i] = true; left--; continue; }
                if (t < delay[i]) continue;
                Vector3 pos = crowd[i].position;
                Vector3 to = door - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.55f)
                {
                    crowd[i].localScale *= 0.8f;   // kapıdan içeri girer
                    if (crowd[i].localScale.x < 0.1f) { Destroy(crowd[i].gameObject); done[i] = true; left--; }
                    continue;
                }
                Vector3 dir = to / dist;
                pos += dir * (Time.deltaTime * 3.2f);
                pos.y = Human.GroundY(pos, pos.y);
                crowd[i].position = pos;
                crowd[i].rotation = Quaternion.Slerp(crowd[i].rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
            yield return null;
        }
        UIAudio.Chime();
        if (crowdRoot != null) Destroy(crowdRoot.gameObject);
        crowd.Clear();
        boarding = false;
    }

    void StartAlighting(Transform bus, int n)
    {
        if (bus == null || n <= 0) return;
        StartCoroutine(AlightRoutine(bus, Mathf.Clamp(n, 1, 6)));
    }

    IEnumerator AlightRoutine(Transform bus, int n)
    {
        UIAudio.DoorHiss();
        var root = new GameObject("Alighting").transform;
        var people = new List<Transform>();
        var dirs = new List<Vector3>();
        Vector3 side = bus.right;
        side.y = 0f;
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        side.Normalize();
        bool kids = KidsHere;
        for (int i = 0; i < n; i++)
        {
            Vector3 wp = bus.position + side * 1.5f + bus.forward * 1.1f;
            wp.y = Human.GroundY(wp, bus.position.y - 1f);
            var hm = Human.Create(root, wp, i + 5 + stopName.Length * 3, kids);
            hm.transform.localScale *= 0.01f;
            people.Add(hm.transform);
            Vector3 dir = (side * 1.0f + bus.forward * (i % 2 == 0 ? 0.5f : -0.4f)).normalized;
            dirs.Add(dir);
            hm.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
        var fullScale = new List<Vector3>();
        for (int i = 0; i < people.Count; i++) fullScale.Add(people[i].localScale * 100f);
        float t = 0f;
        const float life = 5.2f;
        while (t < life)
        {
            t += Time.deltaTime;
            for (int i = 0; i < people.Count; i++)
            {
                if (people[i] == null) continue;
                float appear = Mathf.Clamp01(t / 0.3f);
                float fade = Mathf.Clamp01((life - t) / 0.7f);
                people[i].localScale = fullScale[i] * Mathf.Max(0.01f, Mathf.Min(appear, fade));
                float delayed = Mathf.Clamp01((t - i * 0.25f) / 0.4f);
                Vector3 pos = people[i].position + dirs[i] * (Time.deltaTime * 1.7f * delayed);
                pos.y = Human.GroundY(pos, pos.y);
                people[i].position = pos;
            }
            yield return null;
        }
        Destroy(root.gameObject);
    }

    // ------------------------------------------------------------------ güncelleme
    void Update()
    {
        if (!Active) return;
        if (visual != null && beam != null)
        {
            float s = 1f + Mathf.Sin(Time.time * 3f) * 0.08f;
            beam.localScale = new Vector3(1.8f * s, 9f, 1.8f * s);
        }
        if (label != null && Camera.main != null)
        {
            Vector3 d = label.position - Camera.main.transform.position;
            label.rotation = Camera.main.transform.rotation;
            float dist = d.magnitude;
            if (labelText != null) labelText.color = new Color(1f, 1f, 1f, Mathf.Clamp01((260f - dist) / 120f));
        }
        var gmx = GameManager.Instance;
        if (gmx != null && gmx.player != null)
            for (int i = 0; i < crowd.Count; i++)
            {
                if (crowd[i] == null) continue;
                var hm = crowd[i].GetComponent<Human>();
                if (hm != null && hm.lookAt == null && !boarding) hm.lookAt = gmx.player;
            }

        var gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying || gm.player == null) return;

        Vector3 dd = gm.player.position - transform.position;
        dd.y = 0f;
        bool inside = dd.magnitude <= radius;
        if (kind == Kind.Dropoff && gm.onboard <= 0) inside = false;

        if (inside)
        {
            wasInside = true;
            bool slow = gm.SpeedKmh <= maxSpeedKmh;
            if (slow) progress += Time.deltaTime / Mathf.Max(0.1f, holdTime);
            else progress = Mathf.Max(0f, progress - Time.deltaTime * 0.8f);
            if (UIManager.Instance != null)
                UIManager.Instance.SetStopProgress(progress, slow ? (kind == Kind.Pickup ? "Yolcular biniyor..." : (kind == Kind.Arrive ? "Varılıyor..." : "Yolcular iniyor...")) : "Yavaşla!");
            if (progress >= 1f) Perform(gm);
        }
        else
        {
            if (wasInside && UIManager.Instance != null) UIManager.Instance.SetStopProgress(0f, "");
            wasInside = false;
            progress = 0f;
        }
    }

    void Perform(GameManager gm)
    {
        // ÖNCE durağı kapat: GameManager (okul servisi) "alınacak çocuk kaldı mı?" diye bakacak
        Completed = true;
        SetActive(false);
        wasInside = false;
        if (UIManager.Instance != null) UIManager.Instance.SetStopProgress(0f, "");
        if (next != null) next.SetActive(true);

        Transform bus = gm.player;
        if (kind == Kind.Pickup)
        {
            StartBoarding(bus);
            gm.PassengerPickedUp(Mathf.Max(1, count));
        }
        else if (kind == Kind.Dropoff)
        {
            int n = count <= 0 ? gm.onboard : Mathf.Min(count, gm.onboard);
            StartAlighting(bus, n);
            gm.PassengerDropped(n);
        }
        if (isFinal) gm.MissionArrived();
        if (reactivateAfter > 0f) Invoke(nameof(Reactivate), reactivateAfter);
    }

    void Reactivate()
    {
        Completed = false;
        SetActive(true);
    }
}
