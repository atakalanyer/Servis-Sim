using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Kodla kurulan URP post-process (Volume): bloom, ACES tonemap, renk/kontrast, vinyet.
/// Grafik kalitesi DÜŞÜK ve ORTA iken kapalıdır; yalnızca YÜKSEK'te etkilidir. Proje dosyalarını değiştirmez.
/// </summary>
public static class PostFx
{
    static Volume vol;
    static VolumeProfile prof;
    static Vignette vignette;
    static Bloom bloom;
    static ColorAdjustments color;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { vol = null; prof = null; }

    public static void Ensure()
    {
        try
        {
            if (vol == null)
            {
                var go = new GameObject("PostFx");
                Object.DontDestroyOnLoad(go);
                vol = go.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 50f;
                prof = ScriptableObject.CreateInstance<VolumeProfile>();

                bloom = prof.Add<Bloom>(true);
                bloom.threshold.Override(0.95f);
                bloom.intensity.Override(0.5f);
                bloom.scatter.Override(0.65f);

                var tm = prof.Add<Tonemapping>(true);
                tm.mode.Override(TonemappingMode.ACES);

                color = prof.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.35f);
                color.contrast.Override(16f);
                color.saturation.Override(16f);

                vignette = prof.Add<Vignette>(true);
                vignette.intensity.Override(0.2f);
                vignette.smoothness.Override(0.55f);

                vol.sharedProfile = prof;
            }
            EnableOnCameras();
            Apply(GameData.GfxLevel);
        }
        catch (System.Exception e) { Debug.LogWarning("PostFx kurulamadı: " + e.Message); }
    }

    static void EnableOnCameras()
    {
        var cams = Camera.allCameras;
        for (int i = 0; i < cams.Length; i++)
        {
            var c = cams[i];
            if (c == null) continue;
            var d = c.GetComponent<UniversalAdditionalCameraData>();
            if (d == null) d = c.gameObject.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true;
        }
    }

    /// <summary>0 düşük ve 1 orta (kapalı; Orta = eski Düşük), 2 yüksek (tam).</summary>
    public static void Apply(int level)
    {
        if (vol == null) return;
        bool on = level >= 2;
        vol.weight = on ? 1f : 0f;
        if (vol.enabled != on) vol.enabled = on;
        if (bloom != null) bloom.active = on;
        if (vignette != null) vignette.active = on;
    }
}
