using UnityEngine;
using UnityEngine.UI;

/// <summary>Yumuşak dolan ilerleme çubuğu (yakıt, can, süre, XP...).</summary>
public class UIBar : MonoBehaviour
{
    public Image track;
    public Image fill;
    public RectTransform fillRt;
    public float speed = 2.5f;
    float target, shown;

    public float Value
    {
        get { return target; }
        set { target = Mathf.Clamp01(value); }
    }

    public float Shown { get { return shown; } }

    public void SetInstant(float v)
    {
        target = shown = Mathf.Clamp01(v);
        Apply();
    }

    public void SetColor(Color c)
    {
        if (fill != null) fill.color = c;
    }

    void Update()
    {
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * speed);
        Apply();
    }

    void Apply()
    {
        if (fillRt == null) return;
        var rt = (RectTransform)transform;
        float w = rt.rect.width, h = rt.rect.height;
        float fw = shown <= 0.001f ? 0f : Mathf.Max(h, shown * w);
        fillRt.sizeDelta = new Vector2(fw, 0f);
        if (fill != null) fill.enabled = fw > 0.5f;
    }
}
