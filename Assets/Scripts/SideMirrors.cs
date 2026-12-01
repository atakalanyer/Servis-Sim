using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// İç kamerada (kabin) aracın KENDİ ayna camlarının arkayı göstermesi: sol/sağ yan ayna ve iç dikiz aynası.
/// Her ayna camının üstüne (modeldeki cam konumuna) ince bir yüzey konur; görüntüsü düşük çözünürlüklü bir kameradan gelir.
/// Yan ayna kameraları sürücü gözünün aynadaki yansıma yönüne bakar. Yük azaltmak için kameralar sırayla çizer,
/// gölge ve post-process kapalıdır. İç kamera dışındaki kameralarda yüzeyler gizlenir (modelin kendi camı görünür).
/// </summary>
public class SideMirrors : MonoBehaviour
{
    class Mir
    {
        public Camera cam;
        public RenderTexture rt;
        public Transform quad;
        public Material mat;
        public Mesh mesh;
    }

    readonly List<Mir> mirrors = new List<Mir>();
    Transform boundCar;
    int boundVehicle = -1;
    int frame;
    bool shown;

    public static SideMirrors Create(Transform parent)
    {
        var go = new GameObject("SideMirrors");
        go.transform.SetParent(parent, false);
        return go.AddComponent<SideMirrors>();
    }

    // ------------------------------------------------------------------ kurulum
    void Clear()
    {
        for (int i = 0; i < mirrors.Count; i++)
        {
            var m = mirrors[i];
            if (m.cam != null) Destroy(m.cam.gameObject);
            if (m.quad != null) Destroy(m.quad.gameObject);
            if (m.rt != null) { m.rt.Release(); Destroy(m.rt); }
            if (m.mat != null) Destroy(m.mat);
            if (m.mesh != null) Destroy(m.mesh);
        }
        mirrors.Clear();
        shown = false;
    }

    /// <summary>Ayna yüzeyi: u ekseni ters çevrilmiş (ayna görüntüsü) dörtgen. Yüzü +Z dışına bakar (LookRotation ile -normal yönüne çevrilir).</summary>
    static Mesh MakeQuad(float w, float h)
    {
        var m = new Mesh();
        m.name = "MirrorQuad";
        float x = w * 0.5f, y = h * 0.5f;
        m.vertices = new[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(x, y, 0f), new Vector3(-x, y, 0f) };
        // Yüzey -Z yönünden görünür; bakan kişi için sağ = +X. Kamera arkaya baktığı için görüntü yatayda çevrilir.
        m.uv = new[] { new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        m.RecalculateBounds();
        return m;
    }

    static Material MakeMat(RenderTexture rt)
    {
        Material mat = null;
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit != null)
        {
            mat = new Material(unlit);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.mainTexture = rt;
        }
        else
        {
            // yedek: Lit materyalin emisyon haritası
            mat = Prim.Mat(Color.black, 0f, 0f, false, false);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", rt);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return mat;
    }

    Mir AddMirror(Transform car, Vector3 center, Vector2 size, Vector3 normalLocal, Vector3 camPos, Vector3 camDirLocal, float fov, string label)
    {
        var m = new Mir();
        int rtH = 192;
        int rtW = Mathf.Clamp(Mathf.RoundToInt(rtH * size.x / Mathf.Max(0.01f, size.y)), 96, 512);
        m.rt = new RenderTexture(rtW, rtH, 16, RenderTextureFormat.Default);
        m.rt.name = "MirrorRT_" + label;
        m.rt.filterMode = FilterMode.Bilinear;
        m.rt.antiAliasing = 1;
        m.rt.Create();

        var camGo = new GameObject("MirrorCam_" + label);
        camGo.transform.SetParent(car, false);
        camGo.transform.localPosition = camPos;
        camGo.transform.localRotation = Quaternion.LookRotation(camDirLocal.normalized, Vector3.up);
        m.cam = camGo.AddComponent<Camera>();
        m.cam.targetTexture = m.rt;
        m.cam.fieldOfView = fov;
        m.cam.nearClipPlane = 0.3f;
        m.cam.farClipPlane = 140f;
        m.cam.allowHDR = false;
        m.cam.allowMSAA = false;
        m.cam.clearFlags = CameraClearFlags.Skybox;
        m.cam.depth = -50f;
        m.cam.enabled = false;
        var ad = camGo.AddComponent<UniversalAdditionalCameraData>();
        ad.renderPostProcessing = false;
        ad.renderShadows = false;
        ad.antialiasing = AntialiasingMode.None;

        m.mesh = MakeQuad(size.x, size.y);
        m.mat = MakeMat(m.rt);
        var q = new GameObject("MirrorGlass_" + label);
        q.transform.SetParent(car, false);
        Vector3 n = normalLocal.normalized;
        q.transform.localPosition = center + n * 0.012f;                  // camın hemen önünde (z-çakışması olmasın)
        q.transform.localRotation = Quaternion.LookRotation(-n, Vector3.up);
        q.AddComponent<MeshFilter>().sharedMesh = m.mesh;
        var mr = q.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m.mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        m.quad = q.transform;
        q.SetActive(false);
        mirrors.Add(m);
        return m;
    }

    /// <summary>Sürücü gözünden aynaya bakış yönünün yansıması: kamera bu yöne bakar.</summary>
    static Vector3 Reflect(Vector3 eye, Vector3 center, Vector3 normal)
    {
        Vector3 d = (center - eye).normalized;
        Vector3 n = normal.normalized;
        return Vector3.Reflect(d, n);
    }

    void BindCar()
    {
        Clear();
        var map = MapRuntime.I;
        boundCar = map.Car;
        boundVehicle = map.VehicleId;
        var sp = map.Spec;
        if (boundCar == null || sp == null || !sp.cabin) return;

        // yan aynalar (sol: x<0, sağ: x>0; normal sürücüye/aracın iç tarafına bakar)
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            Vector3 c = new Vector3(s * sp.mirror.x, sp.mirror.y, sp.mirror.z);
            Vector3 n = new Vector3(s * sp.mirrorNormal.x, sp.mirrorNormal.y, sp.mirrorNormal.z);
            // gerçek yan ayna gibi: arkaya bakar, dış şeride doğru hafif açılır (9°), yola hafif eğik (-3°); sol/sağ ayna simetrik
            Vector3 dir = Quaternion.Euler(-3f, s < 0f ? 9f : -9f, 0f) * Vector3.back;
            AddMirror(boundCar, c, sp.mirrorSize, n, c + n.normalized * 0.03f, dir, 52f, i == 0 ? "L" : "R");
        }

        // iç dikiz aynası: aracın arkasından bakan kamera
        if (sp.mirrorIn.sqrMagnitude > 0.01f)
        {
            Vector3 camPos = new Vector3(0f, 1.5f, sp.tail.z - 0.1f);
            AddMirror(boundCar, sp.mirrorIn, sp.mirrorInSize, sp.mirrorInNormal, camPos, Quaternion.Euler(2f, 0f, 0f) * Vector3.back, 62f, "I");
        }
    }

    void SetShown(bool on)
    {
        if (shown == on) return;
        shown = on;
        for (int i = 0; i < mirrors.Count; i++)
        {
            var m = mirrors[i];
            if (m.quad != null) m.quad.gameObject.SetActive(on);
            if (!on && m.cam != null) m.cam.enabled = false;
        }
    }

    void LateUpdate()
    {
        var map = MapRuntime.I;
        bool want = map != null && map.HasCar && map.CabinCameraActive;
        if (map != null && map.HasCar && (boundCar != map.Car || boundVehicle != map.VehicleId))
        {
            BindCar();
        }
        if (!want || mirrors.Count == 0) { SetShown(false); return; }
        SetShown(true);

        // gece aynalar karanlık kalmasın: görüntü parlaklığı (gündüz 1x, akşam/gece yükseltilir) + ambiyans
        float boost = map.TimeOfDay == 0 ? 1f : (map.TimeOfDay == 1 ? 1.5f : 2.1f);
        for (int i = 0; i < mirrors.Count; i++)
        {
            var mt = mirrors[i].mat;
            if (mt == null) continue;
            Color bc = Color.white * boost; bc.a = 1f;
            if (mt.HasProperty("_BaseColor")) mt.SetColor("_BaseColor", bc);
            if (mt.HasProperty("_Color")) mt.SetColor("_Color", bc);
            if (mt.HasProperty("_EmissionColor")) mt.SetColor("_EmissionColor", bc);
        }

        // kameralar sırayla çizer
        frame++;
        int active = frame % Mathf.Max(1, mirrors.Count);
        for (int i = 0; i < mirrors.Count; i++)
            if (mirrors[i].cam != null) mirrors[i].cam.enabled = i == active;
    }

    void OnDestroy() { Clear(); }
}
