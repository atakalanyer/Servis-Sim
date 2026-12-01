using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Ortada açılan pencere (karartma + kart + başlık + kapat düğmesi).</summary>
public class UIModal
{
    public RectTransform root, card, content;
    public CanvasGroup group;
    public Action onClose;
    bool closing;

    public static UIModal Open(Transform parent, string title, float w, float h, bool closable = true, Action onClose = null)
    {
        var m = new UIModal();
        m.onClose = onClose;
        m.root = Ui.NewRt("Modal_" + title, parent);
        m.root.Fill();
        m.group = m.root.gameObject.AddComponent<CanvasGroup>();
        m.group.alpha = 0f;

        var dim = Ui.Img(m.root, "Dim", Sprites.White(), new Color(0.02f, 0.03f, 0.1f, 0.78f), false, true);
        dim.rectTransform.Fill();
        if (closable)
        {
            var btn = dim.gameObject.AddComponent<UIButton>();
            btn.silent = true;
            btn.onClick = m.Close;
            btn.hoverScale = 1f;
        }

        m.card = Ui.Card(m.root, "Card", Theme.Bg1, 34);
        m.card.At(0.5f, 0.5f, 0f, 0f, w, h);

        var head = Ui.Panel(m.card, "Head", 34, Theme.Card2);
        head.rectTransform.StretchX(1f, 0f, 104f);
        head.rectTransform.pivot = new Vector2(0.5f, 1f);
        head.rectTransform.anchoredPosition = Vector2.zero;
        var t = Ui.Txt(m.card, title, 44, Color.white, TextAlignmentOptions.Center, true);
        t.rectTransform.StretchX(1f, -52f, 70f);
        if (closable)
        {
            var x = Ui.IconButton(m.card, "close", 68f, BtnStyle.Red, m.Close);
            x.GetComponent<RectTransform>().At(1f, 1f, -22f, -18f, 68f, 68f);
            x.GetComponent<RectTransform>().pivot = new Vector2(1f, 1f);
        }
        m.content = Ui.NewRt("Content", m.card);
        m.content.Fill(34f, 34f, 124f, 30f);

        UIAudio.Whoosh();
        UITween.Fade(m.group, 1f, 0.18f);
        UITween.Pop(m.card, 0.32f, 0.82f);
        return m;
    }

    public void Close()
    {
        if (closing || root == null) return;
        closing = true;
        UIAudio.Back();
        var r = root;
        UITween.Fade(group, 0f, 0.15f, () => { if (r != null) UnityEngine.Object.Destroy(r.gameObject); });
        if (onClose != null) onClose();
    }

    public bool IsOpen { get { return root != null && !closing; } }
}

/// <summary>Üstten kayan bildirim (altın kazandın, başarım açıldı vb.).</summary>
public static class UIToast
{
    static Canvas canvas;
    static readonly Queue<Action> queue = new Queue<Action>();
    static bool busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { canvas = null; queue.Clear(); busy = false; }

    static void EnsureCanvas()
    {
        if (canvas != null) return;
        canvas = Ui.MakeCanvas("ToastCanvas", 900);
        UnityEngine.Object.DontDestroyOnLoad(canvas.gameObject);
    }

    public static void Show(string msg, string icon = "info", Color? col = null)
    {
        EnsureCanvas();
        Color c = col ?? Theme.Yellow;
        queue.Enqueue(() => Spawn(msg, icon, c));
        if (!busy) UITween.Run(Pump());
    }

    static IEnumerator Pump()
    {
        busy = true;
        while (queue.Count > 0)
        {
            var a = queue.Dequeue();
            a();
            float t = 0f;
            while (t < 2.6f) { t += Time.unscaledDeltaTime; yield return null; }
        }
        busy = false;
    }

    static void Spawn(string msg, string icon, Color c)
    {
        if (canvas == null) return;
        var card = Ui.Card(canvas.transform, "Toast", Theme.Card2, 30);
        float w = Mathf.Clamp(140f + msg.Length * 19f, 420f, 1100f);
        card.At(0.5f, 1f, 0f, 120f, w, 92f);
        var ring = Ui.Img(card, "Accent", Sprites.Circle(), c);
        ring.rectTransform.At(0f, 0.5f, 22f, 0f, 58f, 58f);
        var ic = Ui.Icon(card, icon, 34f, Theme.Ink);
        ic.rectTransform.At(0f, 0.5f, 34f, 0f, 34f, 34f);
        var t = Ui.Txt(card, msg, 32, Color.white, TextAlignmentOptions.MidlineLeft, true);
        t.rectTransform.Fill(96f, 24f, 0f, 0f);
        var cg = card.gameObject.AddComponent<CanvasGroup>();
        UIAudio.Unlock();
        UITween.Slide(card, new Vector2(0f, 120f), new Vector2(0f, -36f), 0.4f);
        UITween.Wait(2.1f, () =>
        {
            if (cg != null) UITween.Fade(cg, 0f, 0.3f, () => { if (card != null) UnityEngine.Object.Destroy(card.gameObject); });
        });
    }
}

/// <summary>Konfeti yağmuru (kazanma ekranı, ödül açılışı).</summary>
public class UIConfetti : MonoBehaviour
{
    class P { public RectTransform rt; public Vector2 v; public float rot, spin, life; }
    readonly List<P> ps = new List<P>();
    float age;

    public static void Burst(Transform parent, int count = 90)
    {
        var rt = Ui.NewRt("Confetti", parent);
        rt.Fill();
        var c = rt.gameObject.AddComponent<UIConfetti>();
        c.Init(count);
    }

    void Init(int count)
    {
        Color[] cols = { Theme.Yellow, Theme.Orange, Theme.Teal, Theme.Green, Theme.Red, Theme.Blue, Color.white };
        for (int i = 0; i < count; i++)
        {
            var im = Ui.Img(transform, "p", Sprites.White(), cols[UnityEngine.Random.Range(0, cols.Length)]);
            var rt = im.rectTransform;
            float sz = UnityEngine.Random.Range(10f, 22f);
            rt.sizeDelta = new Vector2(sz, sz * UnityEngine.Random.Range(0.4f, 0.9f));
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.35f);
            rt.anchoredPosition = Vector2.zero;
            float ang = UnityEngine.Random.Range(35f, 145f) * Mathf.Deg2Rad;
            float sp = UnityEngine.Random.Range(500f, 1400f);
            ps.Add(new P
            {
                rt = rt,
                v = new Vector2(Mathf.Cos(ang) * sp * 1.1f, Mathf.Sin(ang) * sp),
                rot = UnityEngine.Random.Range(0f, 360f),
                spin = UnityEngine.Random.Range(-540f, 540f),
                life = UnityEngine.Random.Range(2.2f, 3.4f)
            });
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        for (int i = 0; i < ps.Count; i++)
        {
            var p = ps[i];
            if (p.rt == null) continue;
            p.v.y -= 1700f * dt;
            p.v.x *= 1f - 0.8f * dt;
            p.rt.anchoredPosition += p.v * dt;
            p.rot += p.spin * dt;
            p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
            if (age > p.life - 0.5f)
            {
                var im = p.rt.GetComponent<Image>();
                if (im != null)
                {
                    Color c = im.color;
                    c.a = Mathf.Clamp01((p.life - age) / 0.5f);
                    im.color = c;
                }
            }
        }
        if (age > 3.6f) Destroy(gameObject);
    }
}
