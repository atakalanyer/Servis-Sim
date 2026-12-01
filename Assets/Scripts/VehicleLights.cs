using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Araç ölçüleri (araç yerel uzayında). Modelin ölçeği/yönü ne olursa olsun ışık ve kamera yerleşimi buna göre yapılır.</summary>
public struct CarDims
{
    public float lowY, highY, front, rear, halfW, axleF, axleR;
    public float Height { get { return highY - lowY; } }

    public static CarDims Measure(Transform car)
    {
        var d = new CarDims { lowY = 0f, highY = 2.5f, front = 2.8f, rear = -2.8f, halfW = 1.1f, axleF = 1.8f, axleR = -1.8f };
        if (car == null) return d;
        bool has = false;
        Vector3 mn = Vector3.zero, mx = Vector3.zero;
        try
        {
            var rs = car.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                string n = r.gameObject.name;
                if (n.StartsWith("VL_") || n.StartsWith("CK_") || n.StartsWith("WC_")) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = b.center + new Vector3((k & 1) == 0 ? -b.extents.x : b.extents.x, (k & 2) == 0 ? -b.extents.y : b.extents.y, (k & 4) == 0 ? -b.extents.z : b.extents.z);
                    Vector3 lp = car.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!has) { mn = mx = lp; has = true; }
                    else { mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); }
                }
            }
        }
        catch (Exception) { has = false; }
        if (has && (mx.z - mn.z) > 2f && (mx.y - mn.y) > 0.8f)
        {
            d.lowY = mn.y; d.highY = mx.y; d.front = mx.z; d.rear = mn.z;
            d.halfW = Mathf.Max(Mathf.Abs(mn.x), Mathf.Abs(mx.x));
        }
        float fz = 0f, rz = 0f; int fc = 0, rc = 0;
        var all = car.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            string n = all[i].name;
            if (!n.StartsWith("Wheel_")) continue;
            float z = car.InverseTransformPoint(all[i].position).z;
            if (n.EndsWith("FL") || n.EndsWith("FR")) { fz += z; fc++; }
            else if (n.EndsWith("RL") || n.EndsWith("RR")) { rz += z; rc++; }
        }
        if (fc > 0 && rc > 0) { d.axleF = fz / fc; d.axleR = rz / rc; }
        return d;
    }
}

/// <summary>Gerçek araç ışıkları: far (kısa/uzun), stop, sinyal, geri vites, iç aydınlatma. Modelin kendi malzemelerini yakar.</summary>
public class VehicleLights : MonoBehaviour
{
    public static VehicleLights Cur { get; private set; }

    public int HeadMode;          // 0 kapalı, 1 kısa, 2 uzun
    public int Signal;            // -1 sol, 1 sağ, 2 dörtlü
    public bool BlinkOn, Braking, Reversing;
    public bool AutoLights = true;
    public bool InteriorOn { get { return HeadMode > 0; } }

    CarDims dm;

    /// <summary>Garajdan seçilen far rengini ön farlara uygular.</summary>
    public void SetHeadColor(Color c)
    {
        for (int i = 0; i < spots.Length; i++) if (spots[i] != null) spots[i].color = c;
    }
    CarController cc;
    bool built, manual, sidesSplit;
    float accum, straightT, signalAge, lastYaw, blinkT, beepT;
    Vector3 headL, headR, tailLp, tailRp, revP;
    readonly Light[] spots = new Light[2];
    readonly Light[] tails = new Light[2];
    Light revLight, dome, dashGlow;
    readonly List<Material> bulbMats = new List<Material>(), stopMats = new List<Material>();
    readonly List<Material> sigLeftMats = new List<Material>(), sigRightMats = new List<Material>(), sigAllMats = new List<Material>();
    readonly List<Material> lensLeftMats = new List<Material>(), lensRightMats = new List<Material>(), lensAllMats = new List<Material>();

    public static VehicleLights Ensure(Transform car)
    {
        if (car == null) return null;
        var vl = car.GetComponent<VehicleLights>();
        if (vl == null) vl = car.gameObject.AddComponent<VehicleLights>();
        Cur = vl;
        if (!vl.built) vl.Build();
        return vl;
    }

    void OnDestroy() { if (Cur == this) Cur = null; if (lensMat != null) Destroy(lensMat); if (brakeMat != null) Destroy(brakeMat); }

    static string Clean(Material m)
    {
        if (m == null) return "";
        string n = m.name;
        int k = n.IndexOf(" (Instance)", StringComparison.Ordinal);
        if (k >= 0) n = n.Substring(0, k);
        return n;
    }

    /// <summary>Alt malzeme i'nin köşelerinin araç yerel uzayındaki ortalaması (filtreden geçenler).</summary>
    bool AvgPos(Renderer r, Mesh mesh, int sub, Func<Vector3, bool> filter, out Vector3 avg)
    {
        avg = Vector3.zero;
        if (mesh == null || sub < 0 || sub >= mesh.subMeshCount) return false;
        var vs = mesh.vertices;
        var tris = mesh.GetTriangles(sub);
        Vector3 sum = Vector3.zero; int n = 0;
        for (int t = 0; t < tris.Length; t++)
        {
            Vector3 lp = transform.InverseTransformPoint(r.transform.TransformPoint(vs[tris[t]]));
            if (!filter(lp)) continue;
            sum += lp; n++;
        }
        if (n == 0) return false;
        avg = sum / n;
        return true;
    }

    Light MakeLight(string n, Vector3 lp, Quaternion lr, LightType type, Color c)
    {
        var go = new GameObject("VL_" + n);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = lp;
        go.transform.localRotation = lr;
        var l = go.AddComponent<Light>();
        l.type = type;
        l.color = c;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.range = 30f;
        return l;
    }

    void Build()
    {
        built = true;
        dm = CarDims.Measure(transform);
        cc = GetComponent<CarController>();
        if (cc == null) cc = GetComponentInParent<CarController>();
        if (cc == null) cc = GetComponentInChildren<CarController>();
        headL = new Vector3(-dm.halfW * 0.62f, dm.lowY + 0.75f, dm.front - 0.1f);
        headR = new Vector3(dm.halfW * 0.62f, dm.lowY + 0.75f, dm.front - 0.1f);
        tailLp = new Vector3(-dm.halfW * 0.62f, dm.lowY + 0.85f, dm.rear + 0.1f);
        tailRp = new Vector3(dm.halfW * 0.62f, dm.lowY + 0.85f, dm.rear + 0.1f);
        revP = new Vector3(0f, dm.lowY + 0.8f, dm.rear + 0.1f);

        var rs = GetComponentsInChildren<Renderer>(true);
        for (int ri = 0; ri < rs.Length; ri++)
        {
            var r = rs[ri];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.gameObject.name.StartsWith("VL_") || r.gameObject.name.StartsWith("CK_")) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            bool readable = mesh != null && mesh.isReadable;
            var shared = r.sharedMaterials;

            // konum tahmini: modelin kendi parçalarından
            if (readable)
            {
                for (int i = 0; i < shared.Length; i++)
                {
                    string nm = Clean(shared[i]);
                    Vector3 v;
                    if (nm.StartsWith("Ampul_Beyaz"))
                    {
                        if (AvgPos(r, mesh, i, p => p.z > 0f && p.x < 0f, out v)) headL = v;
                        if (AvgPos(r, mesh, i, p => p.z > 0f && p.x > 0f, out v)) headR = v;
                    }
                    else if (nm.StartsWith("Stop_Sinyal_Cami"))
                    {
                        if (AvgPos(r, mesh, i, p => p.z < 0f && p.x < 0f, out v)) tailLp = v;
                        if (AvgPos(r, mesh, i, p => p.z < 0f && p.x > 0f, out v)) tailRp = v;
                    }
                }
            }

            // sinyal ve stop camı parçalarını sol/sağ olarak ikiye böl (tek malzemeyi iki yöne ayırmak için)
            var rightOf = new Dictionary<int, int>();   // sol parça indeksi -> sağ parça indeksi
            if (readable)
            {
                try
                {
                    var m2 = Instantiate(mesh);
                    var vs = m2.vertices;
                    var arr = new List<Material>(shared);
                    for (int si = 0; si < shared.Length; si++)
                    {
                        string nm = Clean(shared[si]);
                        if (!(nm.StartsWith("Sinyal_Turuncu") || nm.StartsWith("Stop_Sinyal_Cami"))) continue;
                        var tris = m2.GetTriangles(si);
                        var lt = new List<int>(); var rt = new List<int>();
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            Vector3 c = (vs[tris[t]] + vs[tris[t + 1]] + vs[tris[t + 2]]) / 3f;
                            Vector3 lp = transform.InverseTransformPoint(r.transform.TransformPoint(c));
                            var dst = lp.x < 0f ? lt : rt;
                            dst.Add(tris[t]); dst.Add(tris[t + 1]); dst.Add(tris[t + 2]);
                        }
                        if (lt.Count == 0 || rt.Count == 0) continue;
                        int newIdx = m2.subMeshCount;
                        m2.subMeshCount = newIdx + 1;
                        m2.SetTriangles(lt, si);
                        m2.SetTriangles(rt, newIdx);
                        arr.Add(shared[si]);
                        rightOf[si] = newIdx;
                    }
                    if (rightOf.Count > 0)
                    {
                        mf.sharedMesh = m2;
                        r.sharedMaterials = arr.ToArray();
                        sidesSplit = true;
                    }
                }
                catch (System.Exception e) { Debug.LogWarning("Sinyal ayrıştırılamadı: " + e.Message); rightOf.Clear(); }
            }
            var rightIdx = new HashSet<int>(rightOf.Values);

            var inst = r.materials; // örnek malzemeler (paylaşılan modeli bozmaz)
            for (int i = 0; i < inst.Length; i++)
            {
                var mat = inst[i];
                if (mat == null) continue;
                string nm = Clean(mat);
                if (rightIdx.Contains(i))
                {
                    // sağ yarı: orijinal ismi paylaşır
                }
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                bool isRight = rightIdx.Contains(i);
                bool isLeftSplit = rightOf.ContainsKey(i);
                if (nm.StartsWith("Ampul_Beyaz")) bulbMats.Add(mat);
                else if (nm.StartsWith("Stop_Kirmizi")) stopMats.Add(mat);
                else if (nm.StartsWith("Sinyal_Turuncu"))
                {
                    if (isRight) sigRightMats.Add(mat);
                    else if (isLeftSplit) sigLeftMats.Add(mat);
                    else sigAllMats.Add(mat);
                }
                else if (nm.StartsWith("Stop_Sinyal_Cami"))
                {
                    if (isRight) lensRightMats.Add(mat);
                    else if (isLeftSplit) lensLeftMats.Add(mat);
                    else lensAllMats.Add(mat);
                }
            }
        }

        // yeni araçlarda (glb) model malzemeleri farklıdır: ışık konumları Vehicles.cs'ten alınır, camlar üst üste lens olarak çizilir
        VehicleSpec fspec = null;
        var vinfo = GetComponent<VehicleInfo>();
        if (vinfo != null && vinfo.factoryMade) { fspec = vinfo.Spec; BindModelLamps(fspec); BuildLenses(fspec); }

        Color head = Garage.HeadColors[Mathf.Clamp(GameData.D.head, 0, Garage.HeadColors.Length - 1)], tail = new Color(1f, 0.05f, 0.04f);
        spots[0] = MakeLight("SpotL", headL + new Vector3(0f, 0.05f, 0.3f), Quaternion.Euler(3f, 0f, 0f), LightType.Spot, head);
        spots[1] = MakeLight("SpotR", headR + new Vector3(0f, 0.05f, 0.3f), Quaternion.Euler(3f, 0f, 0f), LightType.Spot, head);
        for (int i = 0; i < 2; i++) spots[i].renderMode = LightRenderMode.ForcePixel;
        if (glbCar)
        {
            // glb araç: arkaya bakan spot (kabin içini boyamaz)
            tails[0] = MakeLight("TailL", tailLp + new Vector3(0f, 0f, -0.08f), Quaternion.Euler(10f, 180f, 0f), LightType.Spot, tail);
            tails[1] = MakeLight("TailR", tailRp + new Vector3(0f, 0f, -0.08f), Quaternion.Euler(10f, 180f, 0f), LightType.Spot, tail);
            for (int i = 0; i < 2; i++) { tails[i].spotAngle = 120f; tails[i].innerSpotAngle = 60f; }
        }
        else
        {
            tails[0] = MakeLight("TailL", tailLp + new Vector3(0f, 0f, 0.3f), Quaternion.identity, LightType.Point, tail);
            tails[1] = MakeLight("TailR", tailRp + new Vector3(0f, 0f, 0.3f), Quaternion.identity, LightType.Point, tail);
        }
        for (int i = 0; i < 2; i++) { tails[i].range = 7f; tails[i].intensity = 0f; }
        revLight = MakeLight("Rev", revP, Quaternion.Euler(20f, 180f, 0f), LightType.Spot, Color.white);
        revLight.range = 14f; revLight.spotAngle = 95f; revLight.intensity = 0f;
        // kabin içi aydınlatma (gece / farlar açıkken)
        dome = MakeLight("Dome", new Vector3(0f, dm.lowY + 2.0f, dm.axleF - 0.8f), Quaternion.identity, LightType.Point, new Color(1f, 0.88f, 0.65f));
        dome.range = 2.4f; dome.intensity = 0f;
        dashGlow = MakeLight("DashGlow", new Vector3(-0.38f, dm.lowY + 1.3f, dm.axleF - 0.35f), Quaternion.identity, LightType.Point, new Color(0.35f, 0.85f, 1f));
        dashGlow.range = 1.1f; dashGlow.intensity = 0f;
        if (fspec != null && fspec.cabin)
        {
            dome.transform.localPosition = new Vector3(fspec.eye.x * 0.4f, fspec.eye.y + 0.35f, fspec.eye.z - 0.25f);
            dashGlow.transform.localPosition = fspec.steerCenter + new Vector3(0.3f, 0.3f, -0.4f);
            dashGlow.range = 1.4f;
            dashGlow.color = new Color(1f, 0.85f, 0.6f);
        }

        if (MapRuntime.I != null && AutoLights) AutoForTime(MapRuntime.I.TimeOfDay);
        lastYaw = transform.eulerAngles.y;
        Debug.Log("[Işıklar] far:" + bulbMats.Count + " stop:" + stopMats.Count + " sinyalSol/Sağ/Hepsi:" + sigLeftMats.Count + "/" + sigRightMats.Count + "/" + sigAllMats.Count + " ayrıldı:" + sidesSplit);
        Apply();
    }

    static bool Has(string nm, string[] keys)
    {
        if (keys == null) return false;
        for (int i = 0; i < keys.Length; i++)
            if (nm.IndexOf(keys[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>Alt malzemenin (submesh) merkezi, araç yerel uzayında. Mesh okunabilir olmasa da çalışır (sadece sınır kutusu).</summary>
    Vector3 SubCenter(Renderer r, Mesh mesh, int sub)
    {
        if (mesh != null)
        {
            try
            {
                Bounds b = sub >= 0 && sub < mesh.subMeshCount ? mesh.GetSubMesh(sub).bounds : mesh.bounds;
                return transform.InverseTransformPoint(r.transform.TransformPoint(b.center));
            }
            catch (Exception) { }
        }
        return transform.InverseTransformPoint(r.bounds.center);
    }

    readonly List<Material> revMats = new List<Material>(), revL = new List<Material>(), revR = new List<Material>();
    // glb araçlar: yan yan ayrılmış arka stop/sinyal ve ön sinyal parçaları
    readonly List<Material> rearSigL = new List<Material>(), rearSigR = new List<Material>(), rearL = new List<Material>(), rearR = new List<Material>(), frontSigL = new List<Material>(), frontSigR = new List<Material>();
    float lampScale = 1f;
    bool glbCar;
    // glb araçlar: lamba yuvasına oturan sinyal lensleri (model parçaları ayrılamasa da çalışır); sönükken görünmez
    GameObject[] lensRearGo = new GameObject[2], lensFrontGo = new GameObject[2];
    Material lensMat, brakeMat;
    GameObject[] lensBrakeGo = new GameObject[2];

    void BuildLenses(VehicleSpec sp)
    {
        try
        {
            if (sp.lensRearSize == Vector2.zero) return;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) return;
            lensMat = new Material(sh);
            Color a = new Color(1f, 0.45f, 0.03f);
            if (lensMat.HasProperty("_BaseColor")) lensMat.SetColor("_BaseColor", a);
            if (lensMat.HasProperty("_Color")) lensMat.SetColor("_Color", a);
            for (int s = 0; s < 2; s++)
            {
                float sx = s == 0 ? -1f : 1f;
                lensRearGo[s] = MakeLens("VL_SigR" + s, new Vector3(sx * sp.lensRear.x, sp.lensRear.y, sp.lensRear.z), sp.lensRearSize, -1f);
                if (sp.lensBrakeSize != Vector2.zero)
                {
                    if (brakeMat == null)
                    {
                        brakeMat = new Material(sh);
                        if (brakeMat.HasProperty("_BaseColor")) brakeMat.SetColor("_BaseColor", new Color(1f, 0.04f, 0.03f));
                        if (brakeMat.HasProperty("_Color")) brakeMat.SetColor("_Color", new Color(1f, 0.04f, 0.03f));
                    }
                    var bg = MakeLens("VL_Brake" + s, new Vector3(sx * sp.lensBrake.x, sp.lensBrake.y, sp.lensBrake.z), sp.lensBrakeSize, -1f);
                    bg.GetComponent<MeshRenderer>().sharedMaterial = brakeMat;
                    lensBrakeGo[s] = bg;
                }
                lensFrontGo[s] = MakeLens("VL_SigF" + s, new Vector3(sx * sp.lensFront.x, sp.lensFront.y, sp.lensFront.z), sp.lensFrontSize, 1f);
            }
        }
        catch (System.Exception e) { Debug.LogWarning("Sinyal lensi kurulamadı: " + e.Message); }
    }

    GameObject MakeLens(string n, Vector3 lp, Vector2 size, float dirZ)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = n;
        var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = lp + new Vector3(0f, 0f, dirZ * 0.002f);
        go.transform.localScale = new Vector3(size.x, size.y, 0.012f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = lensMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.SetActive(false);
        return go;
    }

    /// <summary>
    /// glb araçlar (Transit, Crafter): ışıklar modelin kendi far / stop / geri vites / sinyal parçalarını yakar.
    /// Parça, malzeme adı + araç üzerindeki konumuyla (ön/arka, yükseklik, sağ/sol) seçilir; hiçbir ekstra nesne eklenmez.
    /// </summary>
    void BindModelLamps(VehicleSpec sp)
    {
        headL = new Vector3(-sp.head.x, sp.head.y, sp.head.z);
        headR = new Vector3(sp.head.x, sp.head.y, sp.head.z);
        tailLp = new Vector3(-sp.tail.x, sp.tail.y, sp.tail.z);
        tailRp = new Vector3(sp.tail.x, sp.tail.y, sp.tail.z);
        revP = new Vector3(0f, sp.rev.y, sp.rev.z);
        lampScale = 1.1f;
        glbCar = true;
        int nh = 0, nt = 0, nr = 0, ns = 0, nsp = 0;
        var rs = GetComponentsInChildren<Renderer>(true);
        for (int ri = 0; ri < rs.Length; ri++)
        {
            var r = rs[ri];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            string rn = r.gameObject.name;
            if (rn.StartsWith("VL_") || rn.StartsWith("CK_")) continue;
            var mf = r.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            var shared = r.sharedMaterials;
            // 1) her alt malzemenin türü: 1 far, 2 arka stop, 3 geri, 4/5 yan sinyal sol/sağ, 6 ön sinyal
            var kinds = new int[shared.Length];
            bool needSplit = false;
            for (int i = 0; i < shared.Length; i++)
            {
                if (shared[i] == null) continue;
                string nm = Clean(shared[i]);
                if (!(Has(nm, sp.headKeys) || Has(nm, sp.tailKeys) || Has(nm, sp.revKeys) || Has(nm, sp.sideKeys) || Has(nm, sp.frontSigKeys))) continue;
                Vector3 c = SubCenter(r, mesh, i);
                bool front = c.z > dm.front - 0.65f, rear = c.z < dm.rear + 0.65f;
                int kind = 0;
                if (Has(nm, sp.sideKeys) && Mathf.Abs(c.x) >= sp.sideMinX && c.z > dm.rear + 0.6f && c.z < dm.front - 0.3f && c.y < 1.7f) kind = c.x < 0f ? 4 : 5;
                else if (front && c.y < 1.5f && Has(nm, sp.frontSigKeys)) kind = 6;
                else if (front && c.y < 1.5f && Has(nm, sp.headKeys)) kind = 1;
                else if (rear && c.y < 1.6f && Has(nm, sp.revKeys) && !Has(nm, sp.tailKeys)) kind = 3;
                else if (rear && c.y > 0.55f && Has(nm, sp.tailKeys)) kind = 2;
                kinds[i] = kind;
                if (kind == 2 || kind == 6 || (kind == 3 && sp.revIsSignal)) needSplit = true;
            }
            // 2) arka stop ve ön sinyal parçalarını sol / sağ (arkada ayrıca stop / sinyal bölgesi) olarak böl
            var role = new List<int>(kinds);   // alt malzeme -> rol (20 stop sol, 21 stop sağ, 22 sinyal sol, 23 sinyal sağ, 24 ön sol, 25 ön sağ)
            if (needSplit && mesh != null && mesh.isReadable && mf != null)
            {
                try
                {
                    var m2 = Instantiate(mesh);
                    var vs = m2.vertices;
                    var arr = new List<Material>(shared);
                    bool changed = false;
                    for (int si = 0; si < kinds.Length; si++)
                    {
                        if (kinds[si] != 2 && kinds[si] != 6 && !(kinds[si] == 3 && sp.revIsSignal)) continue;
                        var tris = m2.GetTriangles(si);
                        var bk = new List<int>[4];
                        for (int q = 0; q < 4; q++) bk[q] = new List<int>();
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            Vector3 cc3 = (vs[tris[t]] + vs[tris[t + 1]] + vs[tris[t + 2]]) / 3f;
                            Vector3 lp = transform.InverseTransformPoint(r.transform.TransformPoint(cc3));
                            int side = lp.x < 0f ? 0 : 1;
                            int zone = 0;
                            if (kinds[si] == 2 && sp.rearSigY > 0f) zone = (sp.rearSigAbove ? lp.y > sp.rearSigY : lp.y < sp.rearSigY) ? 1 : 0;
                            var dst = bk[zone * 2 + side];
                            dst.Add(tris[t]); dst.Add(tris[t + 1]); dst.Add(tris[t + 2]);
                        }
                        int[] roles = kinds[si] == 2 ? new[] { 20, 21, 22, 23 } : (kinds[si] == 3 ? new[] { 26, 27, 26, 27 } : new[] { 24, 25, 24, 25 });
                        int used = 0;
                        for (int q = 0; q < 4; q++) if (bk[q].Count > 0) used++;
                        if (used < 2) continue;
                        bool first = true;
                        for (int q = 0; q < 4; q++)
                        {
                            if (bk[q].Count == 0) continue;
                            if (first) { m2.SetTriangles(bk[q], si); role[si] = roles[q]; first = false; }
                            else
                            {
                                int newIdx = m2.subMeshCount;
                                m2.subMeshCount = newIdx + 1;
                                m2.SetTriangles(bk[q], newIdx);
                                arr.Add(shared[si]);
                                role.Add(roles[q]);
                            }
                        }
                        changed = true;
                    }
                    if (changed) { mf.sharedMesh = m2; r.sharedMaterials = arr.ToArray(); }
                    else Destroy(m2);
                }
                catch (System.Exception e) { Debug.LogWarning("Lamba ayrıştırılamadı: " + e.Message); role = new List<int>(kinds); }
            }
            Material[] inst = null;
            for (int i = 0; i < role.Count; i++)
            {
                int kind = role[i];
                if (kind == 0) continue;
                if (inst == null) inst = r.materials;
                if (i >= inst.Length) continue;
                var mat = inst[i];
                if (mat == null) continue;
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                switch (kind)
                {
                    case 1: bulbMats.Add(mat); nh++; break;
                    case 2: stopMats.Add(mat); nt++; break;
                    case 20: rearL.Add(mat); nt++; break;
                    case 21: rearR.Add(mat); nt++; break;
                    case 22: rearSigL.Add(mat); nt++; break;
                    case 23: rearSigR.Add(mat); nt++; break;
                    case 26: revL.Add(mat); nr++; break;
                    case 27: revR.Add(mat); nr++; break;
                    case 24: frontSigL.Add(mat); nsp++; break;
                    case 25: frontSigR.Add(mat); nsp++; break;
                    case 6: bulbMats.Add(mat); nsp++; break;
                    case 3: revMats.Add(mat); nr++; break;
                    case 4: sigLeftMats.Add(mat); ns++; break;
                    default: sigRightMats.Add(mat); ns++; break;
                }
            }
        }
        sidesSplit = true;
        Debug.Log("[Işıklar] lamba bağlandı: arka cam sol " + rearL.Count + " / sağ " + rearR.Count + " (0 ise ayrılamadı), ön sinyal sol " + frontSigL.Count + " / sağ " + frontSigR.Count + " | model lambaları: far " + nh + ", stop " + nt + " (sol/sağ " + rearL.Count + "/" + rearR.Count + "), ön sinyal " + nsp + " (" + frontSigL.Count + "/" + frontSigR.Count + "), geri " + nr + ", yan sinyal " + ns);
    }

    // ------------------------------------------------------------------ kontrol
    public void CycleHeadlights()
    {
        HeadMode = (HeadMode + 1) % 3;
        manual = true;
        UIAudio.LampSwitch();
    }

    public void SetHeadMode(int m) { HeadMode = Mathf.Clamp(m, 0, 2); manual = true; }

    public void AutoForTime(int tod)
    {
        if (manual) return;
        HeadMode = tod > 0 ? 1 : 0;
    }

    public void ToggleSignal(bool left)
    {
        int want = left ? -1 : 1;
        Signal = Signal == want ? 0 : want;
        StartSignal();
    }

    public void ToggleHazard()
    {
        Signal = Signal == 2 ? 0 : 2;
        StartSignal();
    }

    void StartSignal()
    {
        accum = 0f; straightT = 0f; signalAge = 0f;
        lastYaw = transform.eulerAngles.y;
        blinkT = 0f; BlinkOn = Signal != 0;
        if (Signal != 0) UIAudio.RelayOn(); else UIAudio.Click();
    }

    public bool LeftOn { get { return Signal == -1 || Signal == 2; } }
    public bool RightOn { get { return Signal == 1 || Signal == 2; } }

    // ------------------------------------------------------------------ güncelleme
    void Update()
    {
        if (!built) return;
        float dt = Time.deltaTime;
        if (cc != null)
        {
            float fs = cc.ForwardSpeed;
            float th = cc.ThrottleInput;
            Braking = cc.HandbrakeOn || (th < -0.1f && fs > 0.6f);
            Reversing = fs < -0.4f || (th < -0.1f && Mathf.Abs(fs) <= 0.6f);
        }

        // sinyal rölesi
        if (Signal != 0)
        {
            blinkT += dt;
            signalAge += dt;
            if (blinkT >= 0.36f)
            {
                blinkT = 0f;
                BlinkOn = !BlinkOn;
                if (Time.timeScale > 0.01f) { if (BlinkOn) UIAudio.RelayOn(); else UIAudio.RelayOff(); }
            }
            // dönüş bitince sinyal kendiliğinden söner
            if (Signal != 2)
            {
                float yaw = transform.eulerAngles.y;
                float dy = Mathf.DeltaAngle(lastYaw, yaw);
                lastYaw = yaw;
                float dirD = dy * (Signal == 1 ? 1f : -1f);
                accum += dirD;
                if (accum > 45f && Mathf.Abs(dy) < 20f * dt) straightT += dt; else straightT = 0f;
                if (straightT > 0.7f || signalAge > 40f) { Signal = 0; BlinkOn = false; }
            }
        }
        else BlinkOn = false;

        // geri vites bip
        if (Reversing && Time.timeScale > 0.01f)
        {
            beepT += dt;
            if (beepT >= 0.9f) { beepT = 0f; UIAudio.Beep(); }
        }
        else beepT = 0.6f;

        // ışık/malzeme güncellemesi yalnızca durum değişince yapılır (her karede materyal ve ışık yazmak pahalıdır)
        int key = HeadMode | (Braking ? 4 : 0) | (Reversing ? 8 : 0) | (LeftOn ? 16 : 0) | (RightOn ? 32 : 0)
                | (BlinkOn ? 64 : 0) | (Signal == 2 ? 128 : 0) | (InteriorOn ? 256 : 0);
        if (key != lastApplyKey) { lastApplyKey = key; Apply(); }
    }

    int lastApplyKey = -1;

    static void Emit(List<Material> list, Color c, float k)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var m = list[i];
            if (m == null) continue;
            Color e = c * k;
            e.a = 1f;
            // glTFast shader graph: "emissiveFactor", klasik URP Lit: "_EmissionColor"
            if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", e);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", e);
        }
    }

    void Apply()
    {
        Color white = new Color(1f, 0.97f, 0.88f), amber = new Color(1f, 0.38f, 0.02f), red = new Color(1f, 0.03f, 0.03f);
        float headK = HeadMode == 0 ? 0f : (HeadMode == 1 ? 2.2f : 3.6f);
        Emit(bulbMats, white, headK * lampScale);
        float stopK = Braking ? 2.4f : (HeadMode > 0 ? 0.7f : 0.1f);
        Emit(stopMats, red, stopK);
        if (glbCar)
        {
            // arka stop / sinyal: fren kırmızı, sinyalde ilgili taraf turuncu (servis aracıyla aynı parlaklık)
            float headBase = HeadMode == 0 ? 0f : headK * lampScale * 0.45f;
            bool bl = LeftOn && BlinkOn, br = RightOn && BlinkOn;
            // tüm arka lamba camı: sinyalde o taraf tamamen turuncu (servis aracı gibi), değilse stop kırmızısı
            for (int q = 0; q < 2; q++)
            {
                bool lensOn = q == 0 ? bl : br;
                if (lensRearGo[q] != null) lensRearGo[q].SetActive(lensOn);
                if (lensFrontGo[q] != null) lensFrontGo[q].SetActive(lensOn);
            }
            if (brakeMat != null)
            {
                bool tailOn = Braking || HeadMode > 0;
                Color bcol = Braking ? new Color(1f, 0.04f, 0.03f) : new Color(0.5f, 0.015f, 0.012f);
                if (brakeMat.HasProperty("_BaseColor")) brakeMat.SetColor("_BaseColor", bcol);
                if (brakeMat.HasProperty("_Color")) brakeMat.SetColor("_Color", bcol);
                for (int q = 0; q < 2; q++) if (lensBrakeGo[q] != null) lensBrakeGo[q].SetActive(tailOn);
            }
            Emit(rearL, bl ? amber : red, bl ? 4.5f : stopK);
            Emit(rearR, br ? amber : red, br ? 4.5f : stopK);
            // sinyal bölgesi (varsa): o taraf yanıp sönerken turuncu, değilse stop gibi
            Emit(rearSigL, bl ? amber : red, bl ? 2.6f : (LeftOn ? 0f : stopK));
            Emit(rearSigR, br ? amber : red, br ? 2.6f : (RightOn ? 0f : stopK));
            Emit(frontSigL, bl ? amber : white, bl ? 2.6f : (LeftOn ? 0f : headBase));
            Emit(frontSigR, br ? amber : white, br ? 2.6f : (RightOn ? 0f : headBase));
        }
        Emit(revMats, white, Reversing ? 2.0f * lampScale : 0f);
        if (glbCar && (revL.Count > 0 || revR.Count > 0))
        {
            // geri vites lambası aynı zamanda sinyal yuvasıdır: sinyalde turuncu, değilse geri vitesteyse beyaz
            bool sl = LeftOn && BlinkOn, sr = RightOn && BlinkOn;
            Emit(revL, sl ? amber : white, sl ? 2.6f : (LeftOn ? 0f : (Reversing ? 2.0f * lampScale : 0f)));
            Emit(revR, sr ? amber : white, sr ? 2.6f : (RightOn ? 0f : (Reversing ? 2.0f * lampScale : 0f)));
        }

        float on = BlinkOn ? 1f : 0f;
        bool l = LeftOn && BlinkOn, r = RightOn && BlinkOn;
        float lensBase = Braking ? 0.9f : (HeadMode > 0 ? 0.4f : 0.2f);
        if (sidesSplit)
        {
            Emit(sigLeftMats, amber, l ? 2.6f : 0f);
            Emit(sigRightMats, amber, r ? 2.6f : 0f);
            Emit(lensLeftMats, amber, l ? 5f : lensBase);
            Emit(lensRightMats, amber, r ? 5f : lensBase);
        }
        bool hz = Signal == 2 && BlinkOn;
        Emit(sigAllMats, amber, hz ? 2.6f : 0f);
        Emit(lensAllMats, amber, hz ? 5f : lensBase);

        for (int i = 0; i < 2; i++)
        {
            if (spots[i] != null)
            {
                spots[i].enabled = HeadMode > 0;
                spots[i].range = HeadMode == 2 ? 80f : 36f;
                spots[i].spotAngle = HeadMode == 2 ? 52f : 78f;
                spots[i].innerSpotAngle = HeadMode == 2 ? 20f : 30f;
                spots[i].intensity = (HeadMode == 2 ? 320f : 100f) * (glbCar ? 1.35f : 1f);
                spots[i].transform.localRotation = Quaternion.Euler(HeadMode == 2 ? 0.5f : 4f, 0f, 0f);
            }
        }
        // arka lambalar: fren kırmızı, sinyal turuncu (ilgili taraf)
        for (int i = 0; i < 2; i++)
        {
            if (tails[i] == null) continue;
            bool sideSig = i == 0 ? LeftOn : RightOn;
            if (sideSig && BlinkOn) { tails[i].color = new Color(1f, 0.45f, 0.05f); tails[i].intensity = glbCar ? 3f : 12f; tails[i].enabled = true; }
            else
            {
                tails[i].color = new Color(1f, 0.05f, 0.04f);
                float ti = Braking ? (glbCar ? 3f : 10f) : (HeadMode > 0 ? (glbCar ? 0.6f : 2.5f) : 0f);
                if (sideSig && !BlinkOn && !Braking) ti = 0f;
                tails[i].intensity = ti;
                tails[i].enabled = ti > 0.01f;
            }
        }
        if (revLight != null) { revLight.enabled = Reversing; revLight.intensity = Reversing ? 35f : 0f; }
        bool inside = InteriorOn;
        bool soft = glbCar;   // glb araç kabini: tavan ışığı çok hafif, sadece ön konsol (gösterge/radyo) hafifçe aydınlık
        bool day = MapRuntime.I != null && MapRuntime.I.TimeOfDay == 0;
        float domeI = inside ? (soft ? 0.3f : 1.4f) : (soft && day ? 0.5f : 0f);   // gündüz glb kabini de loş kalmasın
        if (dome != null) { dome.enabled = domeI > 0.001f; dome.intensity = domeI; }
        if (dashGlow != null) { dashGlow.enabled = inside; dashGlow.intensity = inside ? (soft ? 0.28f : 0.5f) : 0f; }
    }
}
