using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Image üzerine dikey renk geçişi uygular (butonlara derinlik verir).</summary>
[AddComponentMenu("")]
public class UIGradient : BaseMeshEffect
{
    public Color top = Color.white;
    public Color bottom = Color.white;

    public void Set(Color t, Color b)
    {
        top = t;
        bottom = b;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        var verts = new List<UIVertex>();
        vh.GetUIVertexStream(verts);
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < verts.Count; i++)
        {
            float y = verts[i].position.y;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
        float h = Mathf.Max(0.0001f, maxY - minY);
        for (int i = 0; i < verts.Count; i++)
        {
            UIVertex v = verts[i];
            Color c = Color.Lerp(bottom, top, (v.position.y - minY) / h);
            Color orig = v.color;
            v.color = new Color(c.r * orig.r, c.g * orig.g, c.b * orig.b, c.a * orig.a);
            verts[i] = v;
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }
}
