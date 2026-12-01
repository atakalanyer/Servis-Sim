using System.Collections.Generic;
using ServisMap.Levels;
using UnityEditor;
using UnityEngine;

/// <summary>NPC trafik araçları (menü: ServisMap ▸ Traffic).</summary>
public static class TrafficTools
{
    [MenuItem("ServisMap/Traffic/Create Route", priority = 20)]
    static void CreateRoute()
    {
        var go = new GameObject("TrafficRoute");
        Undo.RegisterCreatedObjectUndo(go, "Create Traffic Route");
        go.AddComponent<TrafficRoute>();
        Vector3 origin = Vector3.zero;
        Vector3 dir = Vector3.forward;
        var sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            origin = sv.pivot; origin.y = 0f;
            Vector3 f = sv.camera.transform.forward; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) dir = f.normalized;
        }
        for (int i = 0; i < 3; i++)
        {
            var p = new GameObject("P" + i);
            p.transform.SetParent(go.transform, false);
            p.transform.position = origin + dir * (i * 40f);
        }
        go.transform.position = Vector3.zero;
        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
    }

    [MenuItem("ServisMap/Traffic/Validate Road Network", priority = 21)]
    static void Validate()
    {
        var cat = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/ServisMap/Levels/LevelCatalog.asset");
        if (cat == null) { Debug.LogError("[Traffic] LevelCatalog bulunamadı."); return; }
        var paths = new List<IList<Vector3>>();
        foreach (var l in cat.levels)
        {
            if (l == null) continue;
            if (l.routePath != null && l.routePath.Count > 1) paths.Add(l.routePath);
        }
        var st = Resources.Load<TrafficSettings>("Traffic/TrafficSettings");
        var g = TrafficGraph.Build(paths, st);
        int cars = Resources.LoadAll<GameObject>("Traffic/Cars").Length;
        Debug.Log("[Traffic] yol ağı: " + g.nodes.Count + " düğüm, " + g.totalLength.ToString("F0") + " m, geçerli: " + g.Valid + " — araç prefabı: " + cars);
    }
}
