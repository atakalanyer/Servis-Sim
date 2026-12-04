using UnityEngine;

/// <summary>
/// Korna ses kataloğu. 0 = servisin kendi (ücretsiz) sesi (sahnedeki araç sesi / UIAudio), diğerleri
/// Resources/Horns/&lt;Garage.HornFiles[i]&gt; klibi. Sesleri değiştirmek için dosyayı aynı adla değiştir ya da Garage dizilerine ekle.
/// Çalma işi <see cref="HornPlayer"/> (oyun) ve <see cref="UIAudio.CarHorn(int)"/> (önizleme) tarafındadır.
/// </summary>
public static class HornSynth
{
    static AudioClip[] cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache = null; }

    /// <summary>Klip ya da null (0 = klasik korna: ses sahnedeki kaynaktan gelir).</summary>
    public static AudioClip Get(int idx)
    {
        if (idx <= 0 || idx >= Garage.HornFiles.Length) return null;
        if (cache == null || cache.Length != Garage.HornFiles.Length) cache = new AudioClip[Garage.HornFiles.Length];
        if (cache[idx] == null) cache[idx] = Resources.Load<AudioClip>("Horns/" + Garage.HornFiles[idx]);
        return cache[idx];
    }

    /// <summary>Kayıtlı kornalar basılı tutunca kendi uzunluğunca çalar, döngü yapmaz.</summary>
    public static bool Loops(int idx) { return false; }

    /// <summary>
    /// Melodili kornalar: tuşa kısa basılsa da klip sonuna kadar çalar (bırakınca kesilmez, çalarken yeni basış baştan başlatmaz).
    /// Başka bir kornayı da böyle yapmak için dosya adını buraya ekle.
    /// </summary>
    public static bool OneShot(int idx)
    {
        if (idx <= 0 || idx >= Garage.HornFiles.Length) return false;
        string f = Garage.HornFiles[idx];
        return f == "Horn_BabaKorna";
    }

    /// <summary>
    /// Garaj önizlemesinde klip sonuna kadar çalsın mı? Oyunda (HornPlayer) yalnızca <see cref="OneShot"/> kornalar sonuna kadar çalar;
    /// Okan Buruk oyunda basılı tutunca çalar, bırakınca susar, ama önizleme düğmesi uzun melodiyi baştan sona çalar.
    /// </summary>
    public static bool PreviewFull(int idx)
    {
        if (OneShot(idx)) return true;
        return idx > 0 && idx < Garage.HornFiles.Length && Garage.HornFiles[idx] == "Horn_OkanBuruk";
    }

    /// <summary>Her kornanın gerçekçi ses seviyesi çarpanı (0-1); genel Efekt ayarıyla çarpılır.</summary>
    public static float Gain(int idx) { return 0.9f; }
}
