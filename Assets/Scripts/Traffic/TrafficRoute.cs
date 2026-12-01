using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Elle çizilen ek trafik rotası. Sahnede boş bir objeye ekle, altına noktalar (child) koy:
/// çocuk objeler sırayla rota noktalarıdır (ya da 'points' listesini doldur).
/// Menü: ServisMap/Traffic/Create Route (sahne kamerasının önünde yeni rota açar).
/// Rota iki yönlüdür; uçları 'joinRadius' içindeki mevcut yola otomatik bağlanır.
/// Oyun başlarken tüm TrafficRoute bileşenleri trafik ağına eklenir — başka kod gerekmez.
/// </summary>
public class TrafficRoute : MonoBehaviour
{
    [Tooltip("Boşsa çocuk objeler sırayla kullanılır.")]
    public Transform[] points;
    [Tooltip("Son noktayı ilk noktaya bağla (dairesel rota).")]
    public bool closedLoop;
    [Tooltip("Uçlar bu mesafedeki mevcut yola bağlanır (m).")]
    public float joinRadius = 15f;

    public List<Vector3> Positions()
    {
        var list = new List<Vector3>();
        if (points != null && points.Length > 0)
        {
            for (int i = 0; i < points.Length; i++) if (points[i] != null) list.Add(points[i].position);
        }
        else
        {
            for (int i = 0; i < transform.childCount; i++) list.Add(transform.GetChild(i).position);
        }
        if (closedLoop && list.Count > 2) list.Add(list[0]);
        return list;
    }

    public void Collect(TrafficGraph g)
    {
        var p = Positions();
        if (p.Count < 2) return;
        g.AddPolylineSnapped(p, closedLoop ? 0f : joinRadius);
    }

    void OnDrawGizmos()
    {
        var p = Positions();
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        for (int i = 0; i < p.Count; i++)
        {
            Gizmos.DrawSphere(p[i], 1.2f);
            if (i > 0) Gizmos.DrawLine(p[i - 1], p[i]);
        }
    }
}
