using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Açık/kapalı anahtarı (telefon tarzı).</summary>
public class UISwitch : MonoBehaviour, IPointerClickHandler
{
    public bool value;
    public Action<bool> onChanged;
    public Image track;
    public RectTransform knob;
    float k;

    public void SetInstant(bool v)
    {
        value = v;
        k = v ? 1f : 0f;
        Apply();
    }

    void Update()
    {
        k = Mathf.MoveTowards(k, value ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        Apply();
    }

    void Apply()
    {
        if (knob != null) knob.anchoredPosition = new Vector2(Mathf.Lerp(-23f, 23f, Mathf.SmoothStep(0f, 1f, k)), 0f);
        if (track != null) track.color = Color.Lerp(new Color(0.28f, 0.32f, 0.5f), Theme.Green, k);
    }

    public void OnPointerClick(PointerEventData e)
    {
        value = !value;
        UIAudio.Click();
        if (onChanged != null) onChanged(value);
    }
}
