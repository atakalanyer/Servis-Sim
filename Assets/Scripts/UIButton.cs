using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Oyun tarzı 3 boyutlu görünümlü buton: üzerine gelince büyür, basınca çöker, ses çıkarır.</summary>
public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public Action onClick;
    public bool interactable = true;
    public bool silent;
    public RectTransform face;
    public UIGradient grad;
    public Image lipImg;
    public TMP_Text label;
    public Image icon;
    public float lip = 6f;
    public float hoverScale = 1.045f;
    public Color top = Color.white, bottom = Color.white, textColor = Color.white;
    public Color iconColor = Color.clear;

    bool hover, down, baseSet;
    float press;
    Vector3 baseScale = Vector3.one;

    void OnEnable()
    {
        if (!baseSet) { baseScale = transform.localScale; baseSet = true; }
        hover = false;
        down = false;
    }

    void Update()
    {
        float s = interactable ? (down ? 0.97f : (hover ? hoverScale : 1f)) : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * s, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
        press = Mathf.MoveTowards(press, (down && interactable) ? 1f : 0f, Time.unscaledDeltaTime * 14f);
        if (face != null)
        {
            face.offsetMin = new Vector2(0f, lip * (1f - press));
            face.offsetMax = new Vector2(0f, -lip * press);
        }
    }

    public void SetInteractable(bool v)
    {
        interactable = v;
        ApplyColors();
    }

    public void SetLabel(string s)
    {
        if (label != null) label.text = s;
    }

    public void SetStyle(BtnStyle st)
    {
        Color l;
        Ui.StyleColors(st, out top, out bottom, out l, out textColor);
        if (lipImg != null) lipImg.color = l;
        ApplyColors();
    }

    public void ApplyColors()
    {
        Color gray = new Color(0.45f, 0.47f, 0.55f, 1f);
        if (grad != null)
        {
            grad.Set(interactable ? top : Color.Lerp(top, gray, 0.75f), interactable ? bottom : Color.Lerp(bottom, gray, 0.75f));
        }
        float a = interactable ? 1f : 0.55f;
        if (label != null) label.color = new Color(textColor.r, textColor.g, textColor.b, a);
        if (icon != null)
        {
            Color ic = iconColor.a > 0f ? iconColor : textColor;
            icon.color = new Color(ic.r, ic.g, ic.b, a);
        }
    }

    public void OnPointerEnter(PointerEventData e)
    {
        hover = true;
        if (interactable && !silent) UIAudio.Hover();
    }

    public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
    public void OnPointerDown(PointerEventData e) { down = true; }
    public void OnPointerUp(PointerEventData e) { down = false; }

    public void OnPointerClick(PointerEventData e)
    {
        if (!interactable)
        {
            UIAudio.Error();
            return;
        }
        if (!silent) UIAudio.Click();
        if (onClick != null) onClick();
    }
}
