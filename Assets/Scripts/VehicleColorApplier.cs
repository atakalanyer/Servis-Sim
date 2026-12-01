using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Garajdaki seçimleri araç modeline uygular: boya + cila, jant rengi, cam filmi, far rengi, neon, stikerler, performans seviyeleri.
/// Boya sadece gövde materyallerini boyar; camlar, lastikler, farlar bozulmaz.
/// Hem klasik URP Lit (_BaseColor) hem de glTFast shader graph (baseColorFactor) materyallerini destekler.
/// </summary>
public class VehicleColorApplier : MonoBehaviour
{
    [Tooltip("Boyanacak materyal adında geçen kelimeler (küçük harf).")]
    public string[] bodyKeywords = { "govde", "gövde", "body", "karoseri", "car paint", "carpaint", "kaporta", "boya" };
    [Tooltip("Bu kelimeleri içeren materyaller boyanmaz (örn. Lamba_Govde).")]
    public string[] excludeKeywords = { "lamba", "far", "stop", "cam", "glass", "lastik", "jant", "tire", "tyre", "wheel", "rim", "interior", "dash" };

    static readonly string[] rimKeywords = { "jant_beyaz", "rimshape", "metal_steel_galv" };
    static readonly string[] glassKeywords = { "glass", "pencere_cam", "cam_siyah" };
    static readonly string[] glassExclude = { "headlight", "rearlam", "whiteglass", "far_", "stop", "lamp", "plastic", "mirror", "ayna" };

    readonly List<Material> bodyMats = new List<Material>();
    readonly List<Material> rimMats = new List<Material>();
    readonly List<Material> glassMats = new List<Material>();
    readonly Dictionary<Material, Color> orig = new Dictionary<Material, Color>();

    Transform decalRoot, kitRoot;
    readonly List<Material> ledMats = new List<Material>();
    readonly List<Light> ledLights = new List<Light>();
    Light neonLight;
    Mesh decalMesh;

    void Start() { Apply(); }

    // ------------------------------------------------------------------ malzeme yardımcıları
    static Color GetCol(Material m)
    {
        if (m.HasProperty("baseColorFactor")) return m.GetColor("baseColorFactor");
        if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
        if (m.HasProperty("_Color")) return m.GetColor("_Color");
        return Color.white;
    }

    static void SetCol(Material m, Color c)
    {
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);   // glTFast shader graph
    }

    static bool Has(string n, string[] keys)
    {
        for (int i = 0; i < keys.Length; i++) if (n.Contains(keys[i])) return true;
        return false;
    }

    void Collect()
    {
        bodyMats.Clear(); rimMats.Clear(); glassMats.Clear();
        var rs = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            string gn = r.gameObject.name;
            if (gn.StartsWith("VL_") || gn.StartsWith("CK_")) continue;
            var mats = r.materials;   // örnek kopyalar (paylaşılan model bozulmaz); sonraki çağrılarda aynı örnekler döner
            for (int j = 0; j < mats.Length; j++)
            {
                var m = mats[j];
                if (m == null) continue;
                string n = m.name.ToLowerInvariant();
                if (Has(n, rimKeywords)) { if (!rimMats.Contains(m)) rimMats.Add(m); if (!orig.ContainsKey(m)) orig[m] = GetCol(m); continue; }
                if (Has(n, glassKeywords) && !Has(n, glassExclude)) { if (!glassMats.Contains(m)) glassMats.Add(m); if (!orig.ContainsKey(m)) orig[m] = GetCol(m); continue; }
                if (!IsBody(m.name)) continue;
                if (!bodyMats.Contains(m)) bodyMats.Add(m);
            }
        }
    }

    public void Apply()
    {
        Collect();   // ışık betiği malzemeleri değiştirmiş olabilir; örnekler zaten varsa aynıları döner
        var d = GameData.D;
        ApplyPaint();
        ApplyRims(d.rim);
        ApplyGlass(d.tint);
        ApplyHead(d.head);
        ApplyNeon(d.neon);
        ApplyDecals();
        ApplyKit();
        ApplyPlate();
        var cc = GetComponent<CarController>();
        if (cc != null) cc.ApplyUpgrades();
    }

    // ------------------------------------------------------------------ boya
    void ApplyPaint()
    {
        Color c = GameData.SelectedColor;
        int f = GameData.D.finish;
        float smooth = GameData.FinishSmooth[Mathf.Clamp(f, 0, GameData.FinishSmooth.Length - 1)];
        float metal = GameData.FinishMetal[Mathf.Clamp(f, 0, GameData.FinishMetal.Length - 1)];

        for (int i = 0; i < bodyMats.Count; i++)
        {
            var m = bodyMats[i];
            if (m == null) continue;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);   // glTFast shader graph
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 1f - smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", metal);
        }
    }

    // ------------------------------------------------------------------ jant
    void ApplyRims(int idx)
    {
        idx = Mathf.Clamp(idx, 0, Garage.Rims.Length - 1);
        for (int i = 0; i < rimMats.Count; i++)
        {
            var m = rimMats[i];
            if (m == null) continue;
            Color o;
            if (!orig.TryGetValue(m, out o)) o = Color.white;
            if (idx == 0) { SetCol(m, o); continue; }
            Color c = Garage.Rims[idx];
            c.a = o.a;
            SetCol(m, c);
            bool chrome = idx == 3 || idx == 2 || idx == 4 || idx == 7;
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", chrome ? 0.9f : 0.3f);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", chrome ? 0.15f : 0.45f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", chrome ? 0.9f : 0.3f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", chrome ? 0.85f : 0.55f);
        }
    }

    // ------------------------------------------------------------------ cam filmi
    void ApplyGlass(int level)
    {
        level = Mathf.Clamp(level, 0, Garage.TintDark.Length - 1);
        float dark = Garage.TintDark[level];
        for (int i = 0; i < glassMats.Count; i++)
        {
            var m = glassMats[i];
            if (m == null) continue;
            Color o;
            if (!orig.TryGetValue(m, out o)) o = Color.white;
            if (level == 0) { SetCol(m, o); continue; }
            Color c = new Color(o.r * (1f - dark * 0.9f), o.g * (1f - dark * 0.9f), o.b * (1f - dark * 0.9f), o.a);
            if (o.a < 0.99f) c.a = Mathf.Lerp(o.a, 0.96f, dark);   // yarı saydam camlar koyulaşır
            SetCol(m, c);
        }
    }

    // ------------------------------------------------------------------ far rengi
    void ApplyHead(int idx)
    {
        var vl = GetComponent<VehicleLights>();
        if (vl != null) vl.SetHeadColor(Garage.HeadColors[Mathf.Clamp(idx, 0, Garage.HeadColors.Length - 1)]);
    }

    // ------------------------------------------------------------------ neon
    void ApplyNeon(int idx)
    {
        idx = Mathf.Clamp(idx, 0, Garage.Neons.Length - 1);
        if (idx == 0)
        {
            if (neonLight != null) neonLight.enabled = false;
            return;
        }
        if (neonLight == null)
        {
            var go = new GameObject("CK_Neon");
            go.transform.SetParent(transform, false);
            var dm = CarDims.Measure(transform);
            go.transform.localPosition = new Vector3(0f, dm.lowY + 0.5f, (dm.front + dm.rear) * 0.5f);
            neonLight = go.AddComponent<Light>();
            // aşağı bakan geniş spot: yalnız yolu/zemini aydınlatır, kabinin içini boyamaz
            neonLight.type = LightType.Spot;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            neonLight.spotAngle = 150f;
            neonLight.range = Mathf.Max(3.5f, dm.halfW * 2.2f);
            neonLight.intensity = 6f;
            neonLight.shadows = LightShadows.None;
            neonLight.renderMode = LightRenderMode.ForcePixel;
        }
        neonLight.enabled = true;
        if (idx != Garage.Neons.Length - 1) neonLight.color = Garage.NeonColors[idx];
    }

    void Update()
    {
        if (kitRoot != null && GameData.D.ledColor == Garage.LedColors.Length - 1 && (ledMats.Count > 0 || ledLights.Count > 0))
        {
            Color rc = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.3f, 1f), 0.9f, 1f);
            for (int i = 0; i < ledMats.Count; i++) if (ledMats[i] != null) SetCol(ledMats[i], rc);
            for (int i = 0; i < ledLights.Count; i++) if (ledLights[i] != null) ledLights[i].color = rc;
        }
        if (neonLight != null && neonLight.enabled && GameData.D.neon == Garage.Neons.Length - 1)
            neonLight.color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.25f, 1f), 0.85f, 1f);
    }

    // ------------------------------------------------------------------ stikerler
    static Mesh MakeDecalMesh()
    {
        var m = new Mesh();
        m.name = "DecalQuad";
        m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        m.RecalculateBounds();
        return m;
    }

    static Material MakeDecalMat(int id, Color tint)
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        Material m;
        if (sh != null)
        {
            m = new Material(sh);
            m.SetTexture("_BaseMap", Garage.DecalTexture(id));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);   // iki yüzlü: yön hatası olsa da görünür
            m.renderQueue = 2450;
        }
        else
        {
            m = new Material(Shader.Find("Sprites/Default"));
            m.mainTexture = Garage.DecalTexture(id);
            m.color = tint;
        }
        return m;
    }

    void ClearDecals()
    {
        if (decalRoot == null) return;
        var rs = decalRoot.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < rs.Length; i++) if (rs[i].sharedMaterial != null) Destroy(rs[i].sharedMaterial);
        Destroy(decalRoot.gameObject);
        decalRoot = null;
    }

    bool Factory { get { var vi = GetComponent<VehicleInfo>(); return vi != null && vi.factoryMade; } }
    VehicleSpec CurSpec { get { var vi = GetComponent<VehicleInfo>(); return vi != null ? vi.Spec : Vehicles.Get(0); } }

    void PlaceDecal(Transform t, DecalPlace dp, CarDims dm)
    {
        Vector3 pos, n, up, right; Vector2 lim;
        if (!Garage.Frame(CurSpec, dm, Factory, dp.zone, out pos, out n, out up, out right, out lim)) { t.gameObject.SetActive(false); return; }
        t.gameObject.SetActive(true);
        float u = Mathf.Clamp(dp.u, -lim.x, lim.x), v = Mathf.Clamp(dp.v, -lim.y, lim.y);
        t.localPosition = pos + right * u + up * v + n * 0.012f;
        t.localRotation = Quaternion.LookRotation(-n, Quaternion.AngleAxis(dp.rot, n) * up);
        float baseSize = Factory ? 0.62f : Mathf.Max(0.5f, dm.Height * 0.28f);
        t.localScale = new Vector3(baseSize * dp.size, baseSize * dp.size, 1f);
    }

    void ApplyDecals()
    {
        ClearDecals();
        var list = GameData.D.decals;
        if (list == null || list.Count == 0) return;
        decalRoot = new GameObject("CK_Decals").transform;
        decalRoot.SetParent(transform, false);
        var dm = CarDims.Measure(transform);
        if (decalMesh == null) decalMesh = MakeDecalMesh();
        for (int i = 0; i < list.Count; i++)
        {
            var dp = list[i];
            var g = new GameObject("CK_Decal_" + i);
            g.transform.SetParent(decalRoot, false);
            g.AddComponent<MeshFilter>().sharedMesh = decalMesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MakeDecalMat(dp.design, Garage.DecalColors[Mathf.Clamp(dp.color, 0, Garage.DecalColors.Length - 1)]);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            PlaceDecal(g.transform, dp, dm);
        }
    }

    /// <summary>Stiker konumu/boyutu/dönüşü değişince nesneleri yeniden kurmadan yerinde günceller.</summary>
    public void RefreshDecalPlacement()
    {
        var list = GameData.D.decals;
        if (decalRoot == null || decalRoot.childCount != list.Count) { ApplyDecals(); return; }
        var dm = CarDims.Measure(transform);
        for (int i = 0; i < list.Count; i++) PlaceDecal(decalRoot.GetChild(i), list[i], dm);
    }

    /// <summary>Dünya uzayındaki bir kaydırmayı (ekranda sürüklenen mesafe) stikerin yüzeyine uygular.</summary>
    public void MoveDecal(int index, Vector3 worldDelta)
    {
        var list = GameData.D.decals;
        if (index < 0 || index >= list.Count) return;
        var dp = list[index];
        Vector3 pos, n, up, right; Vector2 lim;
        var dm = CarDims.Measure(transform);
        if (!Garage.Frame(CurSpec, dm, Factory, dp.zone, out pos, out n, out up, out right, out lim)) return;
        Vector3 r = transform.TransformDirection(right), u = transform.TransformDirection(up);
        dp.u = Mathf.Clamp(dp.u + Vector3.Dot(worldDelta, r), -lim.x, lim.x);
        dp.v = Mathf.Clamp(dp.v + Vector3.Dot(worldDelta, u), -lim.y, lim.y);
        RefreshDecalPlacement();
    }

    // ------------------------------------------------------------------ kaporta parçaları + LED
    void ClearKit()
    {
        if (kitRoot == null) return;
        var rs = kitRoot.GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < rs.Length; i++) if (rs[i].sharedMaterial != null) Destroy(rs[i].sharedMaterial);
        Destroy(kitRoot.gameObject);
        kitRoot = null;
        ledMats.Clear(); ledLights.Clear();
    }

    GameObject KitBox(string nm, Vector3 pos, Vector3 size, Quaternion rot, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = "CK_" + nm;
        var col = g.GetComponent<Collider>();
        if (col != null) Destroy(col);
        g.transform.SetParent(kitRoot, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        g.transform.localScale = size;
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    Material LedMat(Color c)
    {
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        var m = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
        SetCol(m, c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        ledMats.Add(m);
        return m;
    }

    Light LedLight(string nm, Vector3 pos, Quaternion rot, LightType type, float range, float intensity, Color c)
    {
        var g = new GameObject("CK_" + nm);
        g.transform.SetParent(kitRoot, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = rot;
        var l = g.AddComponent<Light>();
        l.type = type; l.range = range; l.intensity = intensity; l.color = c;
        if (type == LightType.Spot) l.spotAngle = 80f;
        l.shadows = LightShadows.None;
        ledLights.Add(l);
        return l;
    }

    void ApplyKit()
    {
        ClearKit();
        int mask = GameData.D.kitMask;
        if (mask == 0) return;
        kitRoot = new GameObject("CK_Kit").transform;
        kitRoot.SetParent(transform, false);
        var sp = CurSpec; bool fac = Factory && sp.roofY > 0f;
        var dm = CarDims.Measure(transform);
        float L = dm.front - dm.rear;
        float halfB = fac && sp.sidePos.x > 0f ? sp.sidePos.x : dm.halfW * 0.82f;
        float roofY = fac ? sp.roofY : dm.highY - dm.Height * 0.04f;
        float roofF = fac ? sp.roofFront : dm.front - L * 0.28f;
        float roofR = fac ? sp.roofRear : dm.rear + L * 0.05f;
        float frontZ = fac ? sp.frontZ : dm.front;
        Color led = Garage.LedColors[Mathf.Clamp(GameData.D.ledColor, 0, Garage.LedColors.Length - 1)];
        var carbon = Prim.Mat(new Color(0.05f, 0.05f, 0.06f), 0.55f, 0.2f);
        var body = Prim.Mat(GameData.SelectedColor, GameData.FinishSmooth[Mathf.Clamp(GameData.D.finish, 0, 3)], GameData.FinishMetal[Mathf.Clamp(GameData.D.finish, 0, 3)]);
        var id = Quaternion.identity;

        if ((mask & 1) != 0)   // arka spoiler
        {
            float w = halfB * 1.7f, z = roofR + 0.12f, y = roofY + 0.26f;
            KitBox("SpoilerWing", new Vector3(0f, y, z), new Vector3(w, 0.05f, 0.36f), Quaternion.Euler(-9f, 0f, 0f), body);
            KitBox("SpoilerPostL", new Vector3(-halfB * 0.55f, roofY + 0.12f, z + 0.02f), new Vector3(0.06f, 0.28f, 0.07f), id, carbon);
            KitBox("SpoilerPostR", new Vector3(halfB * 0.55f, roofY + 0.12f, z + 0.02f), new Vector3(0.06f, 0.28f, 0.07f), id, carbon);
            KitBox("SpoilerPlateL", new Vector3(-w * 0.5f, y + 0.02f, z), new Vector3(0.04f, 0.18f, 0.4f), id, carbon);
            KitBox("SpoilerPlateR", new Vector3(w * 0.5f, y + 0.02f, z), new Vector3(0.04f, 0.18f, 0.4f), id, carbon);
        }
        if ((mask & 2) != 0)   // ön lip
        {
            KitBox("Lip", new Vector3(0f, dm.lowY + 0.17f, frontZ + 0.03f), new Vector3(halfB * 1.85f, 0.05f, 0.3f), Quaternion.Euler(4f, 0f, 0f), carbon);
            KitBox("LipEdgeL", new Vector3(-halfB * 0.93f, dm.lowY + 0.2f, frontZ), new Vector3(0.05f, 0.14f, 0.3f), id, carbon);
            KitBox("LipEdgeR", new Vector3(halfB * 0.93f, dm.lowY + 0.2f, frontZ), new Vector3(0.05f, 0.14f, 0.3f), id, carbon);
        }
        if ((mask & 4) != 0)   // yan etekler
        {
            float len = Mathf.Min(L * 0.42f, 2.4f), zc = (dm.axleF + dm.axleR) * 0.5f;
            KitBox("SkirtL", new Vector3(-(halfB + 0.02f), dm.lowY + 0.32f, zc), new Vector3(0.06f, 0.13f, len), id, carbon);
            KitBox("SkirtR", new Vector3(halfB + 0.02f, dm.lowY + 0.32f, zc), new Vector3(0.06f, 0.13f, len), id, carbon);
        }
        if ((mask & 8) != 0 && fac && sp.hoodPos.sqrMagnitude > 0.01f)   // kaput girişi
        {
            float p = sp.hoodPitch * Mathf.Deg2Rad;
            Vector3 n = new Vector3(0f, Mathf.Cos(p), Mathf.Sin(p));
            Quaternion r = Quaternion.Euler(sp.hoodPitch, 0f, 0f);
            Vector3 c = sp.hoodPos + n * 0.045f;
            KitBox("ScoopBase", c, new Vector3(0.46f, 0.07f, 0.5f), r, carbon);
            for (int i = -1; i <= 1; i++)
                KitBox("ScoopVent" + i, c + n * 0.04f + r * new Vector3(i * 0.13f, 0f, 0f), new Vector3(0.035f, 0.03f, 0.4f), r, body);
        }
        if ((mask & 16) != 0)   // çatı bagajlığı
        {
            float zr = Mathf.Min(roofF - 0.3f, roofR + 2.6f), z0 = roofR + 0.5f, len = Mathf.Max(0.8f, zr - z0), zc = (zr + z0) * 0.5f;
            float rx = halfB * 0.72f;
            KitBox("RackRailL", new Vector3(-rx, roofY + 0.09f, zc), new Vector3(0.05f, 0.05f, len), id, carbon);
            KitBox("RackRailR", new Vector3(rx, roofY + 0.09f, zc), new Vector3(0.05f, 0.05f, len), id, carbon);
            for (int i = 0; i < 4; i++)
            {
                float zz = z0 + len * i / 3f;
                KitBox("RackBar" + i, new Vector3(0f, roofY + 0.09f, zz), new Vector3(rx * 2f, 0.04f, 0.05f), id, carbon);
                KitBox("RackLegL" + i, new Vector3(-rx, roofY + 0.04f, zz), new Vector3(0.05f, 0.1f, 0.05f), id, carbon);
                KitBox("RackLegR" + i, new Vector3(rx, roofY + 0.04f, zz), new Vector3(0.05f, 0.1f, 0.05f), id, carbon);
            }
        }
        if ((mask & 32) != 0)   // çatı LED bar
        {
            float z = roofF - 0.12f, y = roofY + 0.07f, w = halfB * 1.5f;
            KitBox("LedBarHousing", new Vector3(0f, y, z - 0.03f), new Vector3(w + 0.1f, 0.09f, 0.1f), id, carbon);
            KitBox("LedBar", new Vector3(0f, y, z + 0.025f), new Vector3(w, 0.06f, 0.03f), id, LedMat(led));
            LedLight("LedBarLight", new Vector3(0f, y, z + 0.1f), Quaternion.Euler(8f, 0f, 0f), LightType.Spot, 28f, 9f, led);
        }
        if ((mask & 64) != 0)   // ön LED şerit
        {
            float y = fac ? sp.head.y - 0.26f : dm.lowY + 0.55f;
            float w = halfB * 1.45f, z = frontZ - 0.025f;
            KitBox("FrontLed", new Vector3(0f, y, z), new Vector3(w, 0.035f, 0.025f), id, LedMat(led));
            LedLight("FrontLedL", new Vector3(-w * 0.35f, y, z + 0.1f), id, LightType.Point, 4f, 2.5f, led);
            LedLight("FrontLedR", new Vector3(w * 0.35f, y, z + 0.1f), id, LightType.Point, 4f, 2.5f, led);
        }
    }

    bool IsBody(string matName)
    {
        string n = matName.ToLowerInvariant();
        for (int i = 0; i < excludeKeywords.Length; i++)
            if (n.Contains(excludeKeywords[i])) return false;
        for (int i = 0; i < bodyKeywords.Length; i++)
            if (n.Contains(bodyKeywords[i])) return true;
        return false;
    }

    // ------------------------------------------------------------------ plaka (gerçek 3B: arka + ön)
    Transform plateR, plateF;
    Material plateMat;
    Mesh plateMeshR, plateMeshF;

    static Mesh PlateQuad(bool rear)
    {
        var m = new Mesh();
        // rear: arkadan bakan görüntüleyici için (sağ = +x), normal -z. front: önden bakan için (sağ = -x), normal +z
        float a = rear ? -0.5f : 0.5f;
        m.vertices = new[] { new Vector3(a, -0.5f, 0f), new Vector3(a, 0.5f, 0f), new Vector3(-a, 0.5f, 0f), new Vector3(-a, -0.5f, 0f) };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        Vector3 n = rear ? Vector3.back : Vector3.forward;
        m.normals = new[] { n, n, n, n };
        m.RecalculateBounds();
        return m;
    }

    Transform MakePlate(string name, Mesh mesh)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = plateMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    /// <summary>Plaka: araç başına konum ve boyut (Vehicles.cs plateRear/plateFront/plateSize); servis aracında araç ölçülerinden hesaplanır.</summary>
    void ApplyPlate()
    {
        try
        {
            var tex = PlateTex.Get(GameData.D.plate);
            if (plateMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                if (sh == null) return;
                plateMat = new Material(sh);
                plateMat.name = "CK_PlateMat";
                if (plateMat.HasProperty("_Smoothness")) plateMat.SetFloat("_Smoothness", 0.35f);
                if (plateMat.HasProperty("_Metallic")) plateMat.SetFloat("_Metallic", 0f);
            }
            if (plateMat.HasProperty("_BaseMap")) plateMat.SetTexture("_BaseMap", tex);
            if (plateMat.HasProperty("_MainTex")) plateMat.SetTexture("_MainTex", tex);
            if (plateMat.HasProperty("_BaseColor")) plateMat.SetColor("_BaseColor", Color.white);

            var vi = GetComponent<VehicleInfo>();
            // Sahnedeki hazır servis (id 0) de aynı glb modelidir (ölçek 1) — plaka ölçüleri ona da uyar
            VehicleSpec sp = vi != null && (vi.factoryMade || vi.id == 0) ? vi.Spec : null;
            Vector3 pr, pf, nrm = Vector3.zero; Vector2 sz;
            var dm = CarDims.Measure(transform);
            if (sp != null && sp.plateRear != Vector3.zero)
            {
                pr = sp.plateRear; sz = sp.plateSize; nrm = sp.plateRearNormal;
                pf = sp.plateFront != Vector3.zero ? sp.plateFront : new Vector3(0f, dm.lowY + 0.6f, dm.front + 0.012f);
            }
            else
            {
                float w = Mathf.Clamp(dm.halfW * 2f * 0.24f, 0.4f, 0.75f);
                sz = new Vector2(w, w * 0.215f);
                pr = new Vector3(0f, dm.lowY + 0.95f, dm.rear - 0.012f);
                pf = new Vector3(0f, dm.lowY + 0.6f, dm.front + 0.012f);
            }
            if (plateMeshR == null) { plateMeshR = PlateQuad(true); plateMeshF = PlateQuad(false); }
            if (plateR == null) plateR = MakePlate("CK_PlateR", plateMeshR);
            if (plateF == null) plateF = MakePlate("CK_PlateF", plateMeshF);
            if (nrm != Vector3.zero)
            {
                // plakalık yüzeyine oturt: yüzey normali boyunca 5 mm dışarı (gömülmez, havada da durmaz), yüzeyle aynı eğim
                nrm.Normalize();
                plateR.localPosition = pr + nrm * 0.005f;
                plateR.localRotation = Quaternion.LookRotation(-nrm, Vector3.up);
            }
            else
            {
                plateR.localPosition = pr + new Vector3(0f, 0f, -0.006f);
                plateR.localRotation = Quaternion.identity;
            }
            plateF.localPosition = pf + new Vector3(0f, 0f, 0.006f);
            plateR.localScale = new Vector3(sz.x, sz.y, 1f);
            plateF.localScale = new Vector3(sz.x, sz.y, 1f);
        }
        catch (System.Exception e) { Debug.LogWarning("Plaka uygulanamadı: " + e.Message); }
    }

    void OnDestroy()
    {
        if (plateMat != null) Destroy(plateMat);
        if (plateMeshR != null) Destroy(plateMeshR);
        if (plateMeshF != null) Destroy(plateMeshF);
        if (decalMesh != null) Destroy(decalMesh);
        ClearKit();
    }
}
