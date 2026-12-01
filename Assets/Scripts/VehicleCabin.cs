using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// İç kamerası olan araçlarda (Ford Transit, VW Crafter) modelin kendi direksiyonunu bulup bir pivota toplar;
/// MapRuntime bu pivotu direksiyon girdisiyle döndürür. Bulunamazsa direksiyon sabit kalır (oyun etkilenmez).
/// </summary>
public static class VehicleCabin
{
    /// <summary>Direksiyon parçalarını bir pivota toplar. Parça bulunamazsa null.</summary>
    public static Transform BuildSteering(Transform car, VehicleSpec spec, out Vector3 axis)
    {
        axis = Vector3.back;
        if (car == null || spec == null || !spec.cabin) return null;
        var existing = car.Find("SteerPivot");
        if (existing != null) { axis = TiltedAxis(); return existing; }

        Vector3 centerWorld = car.TransformPoint(spec.steerCenter);
        var parts = new List<Renderer>();
        var named = new List<Renderer>();
        var all = car.GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < all.Length; i++)
        {
            var r = all[i];
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!r.enabled) continue;
            string n = r.gameObject.name;
            if (n.StartsWith("VL_") || n.StartsWith("Wheel") || (r.transform.parent != null && r.transform.parent.name.StartsWith("Wheel_"))) continue;
            if (n.IndexOf("steering", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // adı "direksiyon" olan parça: direksiyon simidinin yakınındaysa
                if ((r.bounds.center - centerWorld).magnitude < spec.steerRadius * 2.2f) named.Add(r);
                continue;
            }
            Bounds b = r.bounds;
            float maxSize = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxSize <= spec.steerRadius * 2.6f && (b.center - centerWorld).magnitude < spec.steerRadius * 0.75f) parts.Add(r);
        }
        var use = named.Count > 0 ? named : parts;
        if (use.Count == 0) return null;

        var pivot = new GameObject("SteerPivot").transform;
        pivot.SetParent(car, false);
        pivot.localPosition = spec.steerCenter;
        pivot.localRotation = Quaternion.identity;
        for (int i = 0; i < use.Count; i++) use[i].transform.SetParent(pivot, true);
        axis = TiltedAxis();
        return pivot;
    }

    /// <summary>Direksiyon düzleminin normali: sürücüye doğru (geri) ve biraz yukarı.</summary>
    static Vector3 TiltedAxis()
    {
        return (Quaternion.Euler(25f, 0f, 0f) * Vector3.back).normalized;
    }
}
