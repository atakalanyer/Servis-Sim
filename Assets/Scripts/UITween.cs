using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>Zaman ölçeğinden bağımsız (duraklatmada da çalışan) küçük animasyon yardımcıları.</summary>
public static class UITween
{
    static UITweenRunner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { runner = null; }

    public static Coroutine Run(IEnumerator e)
    {
        if (runner == null)
        {
            var go = new GameObject("UITween");
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<UITweenRunner>();
        }
        return runner.StartCoroutine(e);
    }

    public static float OutBack(float t)
    {
        const float c1 = 1.70158f;
        float c3 = c1 + 1f, u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    public static float OutCubic(float t) { float u = 1f - t; return 1f - u * u * u; }

    static IEnumerator Delay(float s)
    {
        float d = 0f;
        while (d < s) { d += Time.unscaledDeltaTime; yield return null; }
    }

    // ---------------------------------------------------------------- pop
    public static void Pop(Transform tr, float dur = 0.35f, float from = 0.6f, float delay = 0f)
    {
        if (tr == null) return;
        tr.localScale = Vector3.one * from;
        Run(PopR(tr, dur, from, delay));
    }

    static IEnumerator PopR(Transform tr, float dur, float from, float delay)
    {
        if (delay > 0f) yield return Delay(delay);
        float t = 0f;
        while (t < dur)
        {
            if (tr == null) yield break;
            t += Time.unscaledDeltaTime;
            tr.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, OutBack(Mathf.Clamp01(t / dur)));
            yield return null;
        }
        if (tr != null) tr.localScale = Vector3.one;
    }

    // ---------------------------------------------------------------- fade
    public static void Fade(CanvasGroup cg, float to, float dur, Action done = null, float delay = 0f)
    {
        if (cg == null) return;
        Run(FadeR(cg, to, dur, done, delay));
    }

    static IEnumerator FadeR(CanvasGroup cg, float to, float dur, Action done, float delay)
    {
        if (delay > 0f) yield return Delay(delay);
        if (cg == null) yield break;
        float from = cg.alpha, t = 0f;
        while (t < dur)
        {
            if (cg == null) yield break;
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(from, to, OutCubic(Mathf.Clamp01(t / dur)));
            yield return null;
        }
        if (cg != null) cg.alpha = to;
        if (done != null) done();
    }

    // ---------------------------------------------------------------- kaydırma
    public static void Slide(RectTransform rt, Vector2 from, Vector2 to, float dur, float delay = 0f)
    {
        if (rt == null) return;
        rt.anchoredPosition = from;
        Run(SlideR(rt, from, to, dur, delay));
    }

    static IEnumerator SlideR(RectTransform rt, Vector2 from, Vector2 to, float dur, float delay)
    {
        if (delay > 0f) yield return Delay(delay);
        float t = 0f;
        while (t < dur)
        {
            if (rt == null) yield break;
            t += Time.unscaledDeltaTime;
            rt.anchoredPosition = Vector2.LerpUnclamped(from, to, OutCubic(Mathf.Clamp01(t / dur)));
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = to;
    }

    // ---------------------------------------------------------------- sayı sayma
    public static void Count(TMP_Text t, int from, int to, float dur, string prefix = "", string suffix = "", float delay = 0f)
    {
        if (t == null) return;
        t.text = prefix + from + suffix;
        Run(CountR(t, from, to, dur, prefix, suffix, delay));
    }

    static IEnumerator CountR(TMP_Text t, int from, int to, float dur, string prefix, string suffix, float delay)
    {
        if (delay > 0f) yield return Delay(delay);
        float e = 0f;
        while (e < dur)
        {
            if (t == null) yield break;
            e += Time.unscaledDeltaTime;
            int v = Mathf.RoundToInt(Mathf.Lerp(from, to, OutCubic(Mathf.Clamp01(e / dur))));
            t.text = prefix + v + suffix;
            yield return null;
        }
        if (t != null) t.text = prefix + to + suffix;
    }

    // ---------------------------------------------------------------- titreme
    public static void Shake(RectTransform rt, float amp = 10f, float dur = 0.35f)
    {
        if (rt == null) return;
        Run(ShakeR(rt, amp, dur));
    }

    static IEnumerator ShakeR(RectTransform rt, float amp, float dur)
    {
        Vector2 basePos = rt.anchoredPosition;
        float t = 0f;
        while (t < dur)
        {
            if (rt == null) yield break;
            t += Time.unscaledDeltaTime;
            float k = 1f - t / dur;
            rt.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 70f) * amp * k, 0f);
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = basePos;
    }

    // ---------------------------------------------------------------- gecikmeli çağrı
    public static void Wait(float seconds, Action a)
    {
        Run(WaitR(seconds, a));
    }

    static IEnumerator WaitR(float seconds, Action a)
    {
        yield return Delay(seconds);
        if (a != null) a();
    }
}
