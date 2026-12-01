using UnityEngine;
using UnityEngine.UI;

/// <summary>Arayüzde gösterilen yandan görünümlü servis aracı (boyanabilir, tekerlekleri döner).</summary>
public class BusView : MonoBehaviour
{
    public RectTransform visual;
    public Image body;
    public RectTransform[] wheels;
    public float spin;      // derece/sn (0 = duruyor)
    public float bob = 1f;  // sallanma çarpanı
    float phase;
    float baseY;

    public static BusView Create(Transform parent, float width, Color color, int finish = 0)
    {
        var root = Ui.NewRt("BusView", parent);
        root.sizeDelta = new Vector2(width, width * 0.5f);
        var v = root.gameObject.AddComponent<BusView>();
        float s = width / 800f;

        v.visual = Ui.NewRt("Visual", root);
        v.visual.Fill();

        var shadow = Ui.Img(v.visual, "Shadow", Sprites.Soft(30, 30), new Color(0f, 0f, 0f, 0.35f), true);
        shadow.rectTransform.At(0.5f, 0f, 0f, 20f * s, 640f * s, 40f * s);

        v.body = Ui.Img(v.visual, "Body", Sprites.BusBody(), Color.white);
        v.body.rectTransform.Fill();
        var det = Ui.Img(v.visual, "Detail", Sprites.BusDetail(), Color.white);
        det.rectTransform.Fill();

        float[] wx = { 215f, 610f };
        v.wheels = new RectTransform[2];
        for (int i = 0; i < 2; i++)
        {
            var w = Ui.Img(v.visual, "Wheel" + i, Sprites.Wheel(), Color.white);
            w.rectTransform.anchorMin = w.rectTransform.anchorMax = Vector2.zero;
            w.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            w.rectTransform.anchoredPosition = new Vector2(wx[i] * s, 92f * s);
            w.rectTransform.sizeDelta = new Vector2(112f * s, 112f * s);
            v.wheels[i] = w.rectTransform;
        }
        v.SetColor(color, finish);
        return v;
    }

    public void SetColor(Color c, int finish)
    {
        if (body == null) return;
        Color f = c;
        if (finish == 0) f = Color.Lerp(c, new Color(0.5f, 0.5f, 0.5f, 1f), 0.12f);
        else if (finish == 1) f = Color.Lerp(c, Color.white, 0.1f);
        else f = Color.Lerp(c, new Color(0.78f, 0.82f, 0.9f, 1f), 0.24f);
        f.a = 1f;
        body.color = f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (wheels != null)
        {
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null) wheels[i].Rotate(0f, 0f, -spin * dt);
        }
        if (visual != null)
        {
            if (spin > 1f)
            {
                phase += dt * 11f;
                visual.anchoredPosition = new Vector2(0f, Mathf.Sin(phase) * 2.2f * bob);
            }
            else visual.anchoredPosition = Vector2.Lerp(visual.anchoredPosition, Vector2.zero, 10f * dt);
        }
    }
}
