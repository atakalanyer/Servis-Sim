using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glb modelinden sürülebilir araç kurar: Rigidbody, gövde collider'ı, 4 WheelCollider, CarController, ses.
/// Tekerlek parçalarını modelden bulur (düğüm adı / lastik malzemesi / "wheel" ile başlayan parçalar);
/// iki tekerleği tek mesh'te birleşik olan modellerde mesh'i ayırır, ayıramazsa yedek tekerlek çizer.
/// Böylece her araç gerçekten dönen ve direksiyonla yönelen tekerleklere sahip olur.
/// </summary>
public static class VehicleFactory
{
    const float DefaultRadius = 0.37f;

    class Rig
    {
        public Transform[] mesh = new Transform[4];   // FL FR RL RR (CarController sırası)
        public Vector3[] center = new Vector3[4];
        public float radius = DefaultRadius;
        public float width = 0.22f;
        public bool ok;
    }

    /// <summary>Aracı kurar. Model bulunamazsa (ilk araç hariç) null döner.</summary>
    public static Transform Create(int id, Vector3 position, Quaternion rotation)
    {
        var spec = Vehicles.Get(id);
        var prefab = Resources.Load<GameObject>(spec.resource);
        GameObject go;
        if (prefab != null) go = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        else
        {
            if (id != 0) return null;
            Debug.LogWarning("[Araç] '" + spec.resource + "' modeli yüklenemedi (addon paketinin Resources/Bus klasörünü aktar). Yedek kutu servis kullanılıyor.");
            go = BuildPlaceholder();
        }
        go.name = spec.name;

        Rig rig = null;
        try { rig = BuildRig(go.transform, spec); }
        catch (System.Exception e) { Debug.LogWarning("[Araç] tekerlek kurulumu hatası: " + e.Message); }
        if (rig == null) rig = Fallback(go.transform);

        Vector3 boxCenter, boxSize;
        BodyBox(go.transform, out boxCenter, out boxSize);

        go.SetActive(false);   // bileşenler hazır olmadan Awake çalışmasın
        go.tag = "Player";
        go.transform.SetPositionAndRotation(position, rotation);

        var rb = go.GetComponent<Rigidbody>();
        if (rb == null) rb = go.AddComponent<Rigidbody>();
        rb.mass = spec.mass;
        rb.linearDamping = 0f;
        rb.angularDamping = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var bodyGo = new GameObject("BodyCollider");
        bodyGo.transform.SetParent(go.transform, false);
        var box = bodyGo.AddComponent<BoxCollider>();
        box.center = boxCenter;
        box.size = boxSize;

        var root = go.transform;
        var fl = MakeWheelCollider(root, "WheelCollider_FL", rig.center[0], rig.radius, 0.25f);
        var fr = MakeWheelCollider(root, "WheelCollider_FR", rig.center[1], rig.radius, 0.25f);
        var rl = MakeWheelCollider(root, "WheelCollider_RL", rig.center[2], rig.radius, 0.15f);
        var rr = MakeWheelCollider(root, "WheelCollider_RR", rig.center[3], rig.radius, 0.15f);

        var car = go.AddComponent<CarController>();
        car.frontLeftCollider = fl; car.frontRightCollider = fr; car.rearLeftCollider = rl; car.rearRightCollider = rr;
        car.frontLeftMesh = rig.mesh[0]; car.frontRightMesh = rig.mesh[1]; car.rearLeftMesh = rig.mesh[2]; car.rearRightMesh = rig.mesh[3];
        car.motorTorque = spec.motor;
        car.brakeTorque = spec.brake;
        car.handbrakeTorque = spec.handbrake;
        car.maxSpeedKmh = spec.maxSpeed;
        car.engineBrake = 400f;
        car.maxSteerAngle = spec.steer;
        car.steerSpeed = 0.8f;
        car.steerReturnSpeed = 2.5f;
        car.counterSteerMultiplier = 1.5f;
        car.useAckermann = true;
        car.centerOfMassOffset = new Vector3(0f, -0.6f, 0f);
        car.antiRollForce = 8000f;
        car.downforce = 50f;

        var info = go.AddComponent<VehicleInfo>();
        info.id = id;
        info.factoryMade = true;

        go.SetActive(true);
        return go.transform;
    }

    // ------------------------------------------------------------------ tekerlek kurulumu
    static Rig Fallback(Transform root)
    {
        var r = new Rig();
        r.center[0] = new Vector3(-0.844f, 0.37f, 1.862f);
        r.center[1] = new Vector3(0.845f, 0.37f, 1.862f);
        r.center[2] = new Vector3(-0.844f, 0.37f, -1.862f);
        r.center[3] = new Vector3(0.845f, 0.37f, -1.862f);
        return r;
    }

    static Rig BuildRig(Transform root, VehicleSpec spec)
    {
        if (spec.wheelMode == "tyre") return RigByTyre(root, spec);
        if (spec.wheelMode == "prefix") return RigByPrefix(root, spec);
        return RigByNodes(root);
    }

    static int Corner(Vector3 c, float midZ)
    {
        bool front = c.z > midZ, left = c.x < 0f;
        return front ? (left ? 0 : 1) : (left ? 2 : 3);
    }

    static Bounds BoundsOf(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        bool has = false;
        Bounds b = new Bounds(t.position, Vector3.zero);
        for (int i = 0; i < rs.Length; i++)
        {
            if (rs[i] is ParticleSystemRenderer || rs[i] is TrailRenderer || rs[i] is LineRenderer) continue;
            if (!has) { b = rs[i].bounds; has = true; } else b.Encapsulate(rs[i].bounds);
        }
        return b;
    }

    /// <summary>Adında "wheel" geçen en üst düzey 4 düğüm (okul servisi modeli: Wheel_FL/FR/RL/RR).</summary>
    static Rig RigByNodes(Transform root)
    {
        var matches = new List<Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != root && t.name.IndexOf("wheel", System.StringComparison.OrdinalIgnoreCase) >= 0) matches.Add(t);
        var tops = new List<Transform>();
        for (int i = 0; i < matches.Count; i++)
        {
            bool nested = false;
            for (int k = 0; k < matches.Count; k++)
                if (k != i && matches[i].IsChildOf(matches[k])) { nested = true; break; }
            if (!nested) tops.Add(matches[i]);
        }
        if (tops.Count != 4) return null;
        float midZ = 0f;
        for (int i = 0; i < 4; i++) midZ += root.InverseTransformPoint(tops[i].position).z * 0.25f;
        var r = new Rig();
        float rad = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 lp = root.InverseTransformPoint(tops[i].position);
            int c = Corner(lp, midZ);
            if (r.mesh[c] != null) return null;
            r.mesh[c] = tops[i];
            r.center[c] = lp;
            var b = BoundsOf(tops[i]);
            rad = Mathf.Max(rad, Mathf.Max(b.extents.y, b.extents.z));
        }
        if (rad > 0.2f && rad < 0.8f) r.radius = rad;
        r.ok = true;
        return r;
    }

    static bool MatHas(Renderer r, string key)
    {
        var ms = r.sharedMaterials;
        for (int i = 0; i < ms.Length; i++)
            if (ms[i] != null && ms[i].name.IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    /// <summary>Her tekerlek ayrı bir lastik mesh'idir (Ford Transit): lastik + yakınındaki jant/disk parçaları bir pivota toplanır.</summary>
    static Rig RigByTyre(Transform root, VehicleSpec spec)
    {
        var tyres = new List<Renderer>();
        var hubs = new List<Renderer>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (MatHas(r, spec.tyreKey)) tyres.Add(r);
            else if (!string.IsNullOrEmpty(spec.hubKey) && MatHas(r, spec.hubKey)) hubs.Add(r);
        }
        if (tyres.Count != 4) return null;
        float midZ = 0f;
        for (int i = 0; i < 4; i++) midZ += tyres[i].bounds.center.z * 0.25f;
        var r0 = new Rig();
        r0.width = spec.wheelWidth;
        float rad = 0f;
        for (int i = 0; i < 4; i++)
        {
            Bounds b = tyres[i].bounds;
            int c = Corner(b.center, midZ);
            if (r0.mesh[c] != null) return null;
            var pivot = new GameObject("Wheel_" + (c == 0 ? "FL" : (c == 1 ? "FR" : (c == 2 ? "RL" : "RR")))).transform;
            pivot.SetParent(root, false);
            pivot.position = b.center;
            pivot.rotation = Quaternion.identity;
            tyres[i].transform.SetParent(pivot, true);
            for (int h = hubs.Count - 1; h >= 0; h--)
            {
                Vector3 d = hubs[h].bounds.center - b.center;
                if (d.magnitude < Mathf.Max(b.extents.y, b.extents.z) * 1.1f) { hubs[h].transform.SetParent(pivot, true); hubs.RemoveAt(h); }
            }
            r0.mesh[c] = pivot;
            r0.center[c] = root.InverseTransformPoint(b.center);
            rad = Mathf.Max(rad, Mathf.Max(b.extents.y, b.extents.z));
        }
        if (rad > 0.15f && rad < 0.9f) r0.radius = rad;
        r0.ok = true;
        return r0;
    }

    /// <summary>İki tekerlek tek mesh'te birleşik (VW Crafter): mesh'i 4 tekerleğe böler; olmazsa yedek tekerlek çizer.</summary>
    static Rig RigByPrefix(Transform root, VehicleSpec spec)
    {
        var parts = new List<Renderer>();
        var tyres = new List<Renderer>();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            if (!n.StartsWith(spec.prefixKey, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.IsNullOrEmpty(spec.excludeKey) && n.IndexOf(spec.excludeKey, System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            parts.Add(r);
            if (n.IndexOf("tyre", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("tire", System.StringComparison.OrdinalIgnoreCase) >= 0) tyres.Add(r);
        }
        if (parts.Count == 0) return null;
        // ön / arka aks: tüm tekerlek parçalarının z merkezlerine göre iki küme (arka tekerlekler "tyre" adı taşımayabilir)
        float zMin = float.MaxValue, zMax = float.MinValue;
        for (int i = 0; i < parts.Count; i++) { float z = parts[i].bounds.center.z; zMin = Mathf.Min(zMin, z); zMax = Mathf.Max(zMax, z); }
        if (zMax - zMin < 1f) return null;
        float midZ = (zMin + zMax) * 0.5f;
        Bounds front = default(Bounds), rear = default(Bounds);
        bool hf = false, hr = false;
        for (int i = 0; i < parts.Count; i++)
        {
            Bounds b = parts[i].bounds;
            if (b.center.z > midZ) { if (!hf) { front = b; hf = true; } else front.Encapsulate(b); }
            else { if (!hr) { rear = b; hr = true; } else rear.Encapsulate(b); }
        }
        if (!hf || !hr) return null;

        var r0 = new Rig();
        r0.width = spec.wheelWidth;
        float rad = Mathf.Max(Mathf.Max(front.extents.y, front.extents.z), Mathf.Max(rear.extents.y, rear.extents.z));
        if (tyres.Count > 0)
        {
            Bounds tb = tyres[0].bounds;
            for (int i = 1; i < tyres.Count; i++) tb.Encapsulate(tyres[i].bounds);
            // lastik kümesi iki aksı birden kapsar: yalnızca y yüksekliği (çap) güvenilir
            rad = tb.extents.y;
        }
        if (rad > 0.15f && rad < 0.9f) r0.radius = rad;
        float halfX = Mathf.Max(front.extents.x, rear.extents.x);
        float cx = Mathf.Max(0.3f, halfX - r0.width * 0.5f);
        float yC = r0.radius;   // tekerlek merkezi: yere değen lastik
        float zF = front.center.z, zR = rear.center.z;
        r0.center[0] = new Vector3(-cx, yC, zF);
        r0.center[1] = new Vector3(cx, yC, zF);
        r0.center[2] = new Vector3(-cx, yC, zR);
        r0.center[3] = new Vector3(cx, yC, zR);
        string[] nm = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        for (int c = 0; c < 4; c++)
        {
            var pivot = new GameObject(nm[c]).transform;
            pivot.SetParent(root, false);
            pivot.localPosition = r0.center[c];
            r0.mesh[c] = pivot;
        }

        bool allSplit = true;
        for (int i = 0; i < parts.Count; i++)
        {
            bool ok = false;
            try { ok = SplitPart(parts[i], r0, midZ); } catch (System.Exception) { ok = false; }
            if (!ok) allSplit = false;
        }
        if (!allSplit)
        {
            // mesh okunamıyor: özgün tekerlek parçalarını gizle, yedek (silindir) tekerlek çiz
            for (int i = 0; i < parts.Count; i++) parts[i].enabled = false;
            for (int c = 0; c < 4; c++)
            {
                for (int k = r0.mesh[c].childCount - 1; k >= 0; k--) Object.Destroy(r0.mesh[c].GetChild(k).gameObject);
                MakeProceduralWheel(r0.mesh[c], r0.radius, r0.width, c % 2 == 0);
            }
            Debug.Log("[Araç] Tekerlek mesh'i okunamadı (Read/Write kapalı); yedek tekerlek çizildi.");
        }
        r0.ok = true;
        return r0;
    }

    /// <summary>Bir tekerlek parçasını (iki yan tekerlek tek mesh) dört pivota böler. Mesh okunamazsa false.</summary>
    static bool SplitPart(Renderer r, Rig rig, float midZ)
    {
        var mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return true;   // boş parça
        var mesh = mf.sharedMesh;
        if (!mesh.isReadable) return false;
        var verts = mesh.vertices;
        var norms = mesh.normals;
        var uvs = mesh.uv;
        var tans = mesh.tangents;
        int subs = mesh.subMeshCount;
        var mats = r.sharedMaterials;
        // her üçgenin hangi tekerleğe ait olduğu: ağırlık merkezi (dünya uzayı)
        var tris = new List<int>[subs][];
        for (int s = 0; s < subs; s++)
        {
            tris[s] = new List<int>[4];
            for (int c = 0; c < 4; c++) tris[s][c] = new List<int>();
            var t = mesh.GetTriangles(s);
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                Vector3 cen = (verts[t[k]] + verts[t[k + 1]] + verts[t[k + 2]]) / 3f;
                Vector3 w = r.transform.TransformPoint(cen);
                int c = Corner(w, midZ);
                tris[s][c].Add(t[k]); tris[s][c].Add(t[k + 1]); tris[s][c].Add(t[k + 2]);
            }
        }
        for (int c = 0; c < 4; c++)
        {
            int total = 0;
            for (int s = 0; s < subs; s++) total += tris[s][c].Count;
            if (total == 0) continue;
            var m = new Mesh();
            m.name = mesh.name + "_w" + c;
            m.vertices = verts;
            if (norms != null && norms.Length == verts.Length) m.normals = norms;
            if (uvs != null && uvs.Length == verts.Length) m.uv = uvs;
            if (tans != null && tans.Length == verts.Length) m.tangents = tans;
            m.subMeshCount = subs;
            for (int s = 0; s < subs; s++) m.SetTriangles(tris[s][c], s);
            m.RecalculateBounds();
            var g = new GameObject(r.gameObject.name + "_w" + c);
            g.transform.SetParent(rig.mesh[c], false);
            g.transform.position = r.transform.position;
            g.transform.rotation = r.transform.rotation;
            g.transform.localScale = r.transform.lossyScale;
            var nf = g.AddComponent<MeshFilter>();
            nf.sharedMesh = m;
            var nr = g.AddComponent<MeshRenderer>();
            nr.sharedMaterials = mats;
        }
        r.enabled = false;
        return true;
    }

    static void MakeProceduralWheel(Transform pivot, float radius, float width, bool left)
    {
        var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tire.name = "Tire";
        Object.Destroy(tire.GetComponent<Collider>());
        tire.transform.SetParent(pivot, false);
        tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        tire.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
        tire.GetComponent<Renderer>().sharedMaterial = Prim.Mat(new Color(0.05f, 0.05f, 0.05f), 0.15f);
        var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        rim.name = "Rim";
        Object.Destroy(rim.GetComponent<Collider>());
        rim.transform.SetParent(pivot, false);
        rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        rim.transform.localPosition = new Vector3(left ? -width * 0.02f : width * 0.02f, 0f, 0f);
        rim.transform.localScale = new Vector3(radius * 1.2f, width * 0.52f, radius * 1.2f);
        rim.GetComponent<Renderer>().sharedMaterial = Prim.Mat(new Color(0.72f, 0.74f, 0.78f), 0.8f, 0.8f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            var nut = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nut.name = "Nut";
            Object.Destroy(nut.GetComponent<Collider>());
            nut.transform.SetParent(pivot, false);
            float sx = left ? -width * 0.27f : width * 0.27f;
            nut.transform.localPosition = new Vector3(sx, Mathf.Cos(a) * radius * 0.36f, Mathf.Sin(a) * radius * 0.36f);
            nut.transform.localScale = new Vector3(0.03f, radius * 0.12f, radius * 0.12f);
            nut.GetComponent<Renderer>().sharedMaterial = Prim.Mat(new Color(0.25f, 0.25f, 0.28f), 0.6f, 0.7f);
        }
    }

    // ------------------------------------------------------------------ gövde ve yardımcılar
    static void BodyBox(Transform root, out Vector3 center, out Vector3 size)
    {
        bool has = false;
        Bounds b = new Bounds();
        foreach (var r in root.GetComponentsInChildren<Renderer>(false))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!r.enabled) continue;
            string n = r.transform.parent != null ? r.transform.parent.name : "";
            if (n.StartsWith("Wheel_") || r.gameObject.name.StartsWith("Wheel_")) continue;
            if (r.transform.IsChildOf(root) == false) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (has && b.size.x > 0.5f && b.size.z > 0.5f)
        {
            float yMin = Mathf.Max(b.min.y, 0.4f);
            float yMax = Mathf.Max(b.max.y, yMin + 0.5f);
            float w = Mathf.Min(b.size.x, 2.3f);
            center = new Vector3(b.center.x, (yMin + yMax) * 0.5f, b.center.z);
            size = new Vector3(w, yMax - yMin, b.size.z);
        }
        else
        {
            center = new Vector3(0f, 1.4656f, -0.1073f);
            size = new Vector3(2.46f, 2.285f, 6f);
        }
    }

    static WheelCollider MakeWheelCollider(Transform parent, string name, Vector3 localPos, float radius, float damping)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        var wc = g.AddComponent<WheelCollider>();
        wc.radius = radius;
        wc.mass = 20f;
        wc.wheelDampingRate = damping;
        wc.suspensionDistance = 0.3f;
        var spring = wc.suspensionSpring;
        spring.spring = 45000f; spring.damper = 5000f; spring.targetPosition = 0.5f;
        wc.suspensionSpring = spring;
        var f = wc.forwardFriction;
        f.extremumSlip = 0.4f; f.extremumValue = 1f; f.asymptoteSlip = 0.8f; f.asymptoteValue = 0.5f; f.stiffness = 1f;
        wc.forwardFriction = f;
        var s = wc.sidewaysFriction;
        s.extremumSlip = 0.2f; s.extremumValue = 1f; s.asymptoteSlip = 0.5f; s.asymptoteValue = 0.75f; s.stiffness = 1f;
        wc.sidewaysFriction = s;
        return wc;
    }

    /// <summary>Model yüklenemezse: sarı kutu servis + 4 silindir tekerlek.</summary>
    static GameObject BuildPlaceholder()
    {
        var root = new GameObject("SchoolBus");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        Object.Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 1.4f, -0.1f);
        body.transform.localScale = new Vector3(2.46f, 2.2f, 6f);
        body.GetComponent<Renderer>().sharedMaterial = Prim.Mat(new Color(1f, 0.78f, 0.1f), 0.3f);
        string[] nm = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        Vector3[] pos = { new Vector3(-0.844f, 0.37f, 1.862f), new Vector3(0.845f, 0.37f, 1.862f), new Vector3(-0.844f, 0.37f, -1.862f), new Vector3(0.845f, 0.37f, -1.862f) };
        for (int i = 0; i < 4; i++)
        {
            var node = new GameObject(nm[i]);
            node.transform.SetParent(root.transform, false);
            node.transform.localPosition = pos[i];
            MakeProceduralWheel(node.transform, DefaultRadius, 0.24f, i % 2 == 0);
        }
        return root;
    }
}
