using UnityEngine;

/// <summary>Durak barınağı (cam, çatı, bank, reklam panosu) ve tabela direği. Kodla üretilir; collider yoktur.</summary>
public static class StopProps
{
    static GameObject Box(Transform parent, string n, PrimitiveType t, Vector3 lp, Vector3 sc, Color c, float smooth = 0.4f, float metal = 0f, bool glass = false, bool glow = false)
    {
        var go = GameObject.CreatePrimitive(t);
        go.name = n;
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = lp;
        go.transform.localScale = sc;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Prim.Mat(c, smooth, metal, glass, glow);
        if (glass) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static void Text(Transform parent, string text, Vector3 lp, float charSize, Color c)
    {
        try
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) { Object.Destroy(go); return; }
            tm.font = f;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) { mr.sharedMaterial = f.material; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
        catch (System.Exception) { }
    }

    /// <summary>Barınak: +Z yola bakar. pos zemindedir.</summary>
    public static Transform Shelter(Transform parent, Vector3 pos, Quaternion rot, string signText, Color accent, bool night)
    {
        var root = new GameObject("Shelter").transform;
        root.SetParent(parent, true);
        root.SetPositionAndRotation(pos, rot);
        Color steel = new Color(0.2f, 0.22f, 0.26f);
        Color wood = new Color(0.55f, 0.38f, 0.22f);
        Color glassC = new Color(0.62f, 0.82f, 0.92f, 0.22f);

        Box(root, "Floor", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(3.5f, 0.06f, 1.9f), new Color(0.55f, 0.55f, 0.57f), 0.2f);
        float[] px = { -1.5f, 1.5f };
        float[] pz = { -0.75f, 0.75f };
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
                Box(root, "Post", PrimitiveType.Cylinder, new Vector3(px[i], 1.25f, pz[j]), new Vector3(0.09f, 1.25f, 0.09f), steel, 0.6f, 0.6f);
        Box(root, "Roof", PrimitiveType.Cube, new Vector3(0f, 2.55f, 0.1f), new Vector3(3.7f, 0.12f, 2.1f), new Color(0.16f, 0.17f, 0.2f), 0.5f, 0.3f);
        Box(root, "RoofTrim", PrimitiveType.Cube, new Vector3(0f, 2.5f, 1.14f), new Vector3(3.7f, 0.16f, 0.05f), accent, 0.5f, 0f, false, true);
        Box(root, "BackGlass", PrimitiveType.Cube, new Vector3(0f, 1.3f, -0.78f), new Vector3(3.0f, 2.0f, 0.04f), glassC, 0.9f, 0f, true);
        Box(root, "SideGlassL", PrimitiveType.Cube, new Vector3(-1.5f, 1.3f, -0.1f), new Vector3(0.04f, 2.0f, 1.3f), glassC, 0.9f, 0f, true);
        Box(root, "SideGlassR", PrimitiveType.Cube, new Vector3(1.5f, 1.3f, -0.1f), new Vector3(0.04f, 2.0f, 1.3f), glassC, 0.9f, 0f, true);
        // bank
        Box(root, "Seat", PrimitiveType.Cube, new Vector3(0f, 0.5f, -0.5f), new Vector3(2.3f, 0.06f, 0.4f), wood, 0.3f);
        Box(root, "SeatBack", PrimitiveType.Cube, new Vector3(0f, 0.8f, -0.68f), new Vector3(2.3f, 0.34f, 0.05f), wood, 0.3f);
        Box(root, "SeatLegL", PrimitiveType.Cube, new Vector3(-1.0f, 0.25f, -0.5f), new Vector3(0.06f, 0.5f, 0.36f), steel, 0.6f, 0.6f);
        Box(root, "SeatLegR", PrimitiveType.Cube, new Vector3(1.0f, 0.25f, -0.5f), new Vector3(0.06f, 0.5f, 0.36f), steel, 0.6f, 0.6f);
        // aydınlatmalı reklam panosu (yan)
        Box(root, "AdFrame", PrimitiveType.Cube, new Vector3(2.0f, 1.1f, -0.2f), new Vector3(0.14f, 1.7f, 1.05f), steel, 0.6f, 0.6f);
        Box(root, "AdPanel", PrimitiveType.Cube, new Vector3(2.0f, 1.1f, -0.2f), new Vector3(0.16f, 1.5f, 0.88f), Color.Lerp(Color.white, accent, 0.35f), 0.5f, 0f, false, true);
        // tabela direği
        Box(root, "Pole", PrimitiveType.Cylinder, new Vector3(-2.2f, 1.7f, 0.9f), new Vector3(0.06f, 1.7f, 0.06f), steel, 0.6f, 0.6f);
        var plate = Box(root, "Plate", PrimitiveType.Cube, new Vector3(-2.2f, 3.15f, 0.9f), new Vector3(0.78f, 0.52f, 0.04f), new Color(0.08f, 0.32f, 0.78f), 0.4f);
        Text(plate.transform.parent, signText, new Vector3(-2.2f, 3.15f, 0.855f), 0.07f, Color.white);
        var tx = plate.transform.parent.Find("Text");
        if (tx != null) tx.localRotation = Quaternion.Euler(0f, 0f, 0f);
        if (night)
        {
            var l = new GameObject("ShelterLight").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, 2.3f, 0.2f);
            l.type = LightType.Point;
            l.color = new Color(1f, 0.92f, 0.78f);
            l.range = 9f;
            l.intensity = 26f;
            l.shadows = LightShadows.None;
        }
        return root;
    }
}
