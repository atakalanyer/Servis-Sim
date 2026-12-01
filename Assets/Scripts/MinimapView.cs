using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Minimap: haritadan okunan yol ağından çizilen doku üzerinde servis, duraklar ve yakıt istasyonları.
/// follow = true  : yuvarlak, servisi ortalar, istersen servisin baktığı yön yukarı olacak şekilde döner.
/// follow = false : tüm haritayı gösteren büyük harita (duraklatma menüsü).
/// </summary>
public class MinimapView : MonoBehaviour
{
    RectTransform rt, holder, mapRt, arrowRt;
    bool follow;
    float mapSize;
    bool built;
    readonly Dictionary<ServiceStop, Image> stopMarks = new Dictionary<ServiceStop, Image>();
    readonly List<Image> pumpMarks = new List<Image>();
    readonly List<FuelStation> pumpRefs = new List<FuelStation>();
    float markSize;

    public static MinimapView Create(RectTransform parent, float size, bool follow)
    {
        var rt = Ui.NewRt(follow ? "Minimap" : "BigMap", parent);
        rt.sizeDelta = new Vector2(size, size);
        var v = rt.gameObject.AddComponent<MinimapView>();
        v.rt = rt;
        v.follow = follow;
        v.Build(size);
        return v;
    }

    void Build(float size)
    {
        var map = MapRuntime.I;
        if (map == null || map.Graph == null || map.MinimapTex == null) { built = false; return; }
        var g = map.Graph;
        markSize = follow ? 22f : 26f;

        if (follow)
        {
            var back = Ui.Img(rt, "Back", Sprites.Circle(), new Color(0.04f, 0.06f, 0.16f, 0.9f));
            back.rectTransform.Fill();
            var clip = Ui.Img(rt, "Clip", Sprites.Circle(), Color.white);
            clip.rectTransform.Fill(7f, 7f, 7f, 7f);
            var mask = clip.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            holder = Ui.NewRt("Holder", clip.rectTransform);
            holder.At(0.5f, 0.5f, 0f, 0f, 0f, 0f);
            mapSize = g.Span * 0.95f;
            var raw = Ui.Raw(holder, "Map", map.MinimapTex);
            mapRt = raw.rectTransform;
            mapRt.anchorMin = mapRt.anchorMax = new Vector2(0.5f, 0.5f);
            mapRt.pivot = Vector2.zero;
            mapRt.sizeDelta = new Vector2(mapSize, mapSize);
            var ring = Ui.Img(rt, "Ring", Sprites.Ring(10), new Color(1f, 1f, 1f, 0.28f));
            ring.rectTransform.Fill();
            var ar = Ui.Icon(rt, "arrow", 38f, Theme.Yellow);
            ar.rectTransform.At(0.5f, 0.5f, 0f, 0f, 38f, 38f);
            arrowRt = ar.rectTransform;
        }
        else
        {
            var back = Ui.Panel(rt, "Back", 26, new Color(0.04f, 0.06f, 0.16f, 0.95f));
            back.rectTransform.Fill();
            var clip = Ui.NewRt("Clip", rt);
            clip.Fill(10f, 10f, 10f, 10f);
            clip.gameObject.AddComponent<RectMask2D>();
            mapSize = (size - 20f);
            var raw = Ui.Raw(clip, "Map", map.MinimapTex);
            mapRt = raw.rectTransform;
            mapRt.anchorMin = mapRt.anchorMax = Vector2.zero;
            mapRt.pivot = Vector2.zero;
            mapRt.anchoredPosition = Vector2.zero;
            mapRt.sizeDelta = new Vector2(mapSize, mapSize);
            var ar = Ui.Icon(mapRt, "arrow", 40f, Theme.Yellow);
            ar.rectTransform.anchorMin = ar.rectTransform.anchorMax = Vector2.zero;
            ar.rectTransform.sizeDelta = new Vector2(40f, 40f);
            arrowRt = ar.rectTransform;
        }
        built = true;
    }

    Image NewMark(string icon, Color c, float size)
    {
        Image im = icon == null ? Ui.Img(mapRt, "Mark", Sprites.Circle(), c) : Ui.Icon(mapRt, icon, size, c);
        var r = im.rectTransform;
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(size, size);
        // işaretçi, arrow'un altında kalmasın diye ok her zaman en üstte
        if (arrowRt != null && arrowRt.parent == mapRt) arrowRt.SetAsLastSibling();
        return im;
    }

    /// <summary>Her karede çağrılır.</summary>
    public void Refresh(GameManager gm)
    {
        if (!built || gm == null || gm.player == null || MapRuntime.I == null || MapRuntime.I.Graph == null) return;
        var g = MapRuntime.I.Graph;
        Vector2 uv = g.ToUV(gm.player.position);
        float yaw = gm.player.eulerAngles.y;

        if (follow)
        {
            mapRt.anchoredPosition = new Vector2(-uv.x * mapSize, -uv.y * mapSize);
            bool rot = GameData.D.mapRotate;
            holder.localRotation = rot ? Quaternion.Euler(0f, 0f, yaw) : Quaternion.identity;
            arrowRt.localRotation = rot ? Quaternion.identity : Quaternion.Euler(0f, 0f, -yaw);
        }
        else
        {
            arrowRt.anchoredPosition = new Vector2(uv.x * mapSize, uv.y * mapSize);
            arrowRt.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        }

        var target = gm.NearestStop();
        float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);

        // durak işaretleri
        var dead = new List<ServiceStop>();
        foreach (var kv in stopMarks)
            if (kv.Key == null || kv.Key.Completed) dead.Add(kv.Key);
        for (int i = 0; i < dead.Count; i++)
        {
            Image im;
            if (stopMarks.TryGetValue(dead[i], out im) && im != null) Destroy(im.gameObject);
            stopMarks.Remove(dead[i]);
        }
        for (int i = 0; i < gm.stops.Count; i++)
        {
            var s = gm.stops[i];
            if (s == null || s.Completed) continue;
            Image mark;
            if (!stopMarks.TryGetValue(s, out mark) || mark == null)
            {
                mark = NewMark(null, s.kind == ServiceStop.Kind.Pickup ? Theme.Yellow : Theme.Green, markSize);
                stopMarks[s] = mark;
            }
            Vector2 u = g.ToUV(s.transform.position);
            mark.rectTransform.anchoredPosition = new Vector2(u.x * mapSize, u.y * mapSize);
            bool isTarget = s == target;
            float a = s.Active ? 1f : 0.4f;
            Color c = s.kind == ServiceStop.Kind.Pickup ? Theme.Yellow : Theme.Green;
            c.a = a;
            mark.color = c;
            mark.rectTransform.localScale = Vector3.one * (isTarget ? pulse * 1.25f : 1f);
        }

        // yakıt istasyonları
        if (pumpMarks.Count != gm.pumps.Count)
        {
            for (int i = 0; i < pumpMarks.Count; i++) if (pumpMarks[i] != null) Destroy(pumpMarks[i].gameObject);
            pumpMarks.Clear();
            pumpRefs.Clear();
            for (int i = 0; i < gm.pumps.Count; i++)
            {
                pumpMarks.Add(NewMark("fuel", Theme.Orange, markSize * 1.05f));
                pumpRefs.Add(gm.pumps[i]);
            }
        }
        for (int i = 0; i < pumpMarks.Count; i++)
        {
            if (pumpMarks[i] == null || pumpRefs[i] == null) continue;
            Vector2 u = g.ToUV(pumpRefs[i].transform.position);
            pumpMarks[i].rectTransform.anchoredPosition = new Vector2(u.x * mapSize, u.y * mapSize);
        }
    }
}
