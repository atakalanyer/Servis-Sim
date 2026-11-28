using UnityEngine;

/// <summary>
/// Araç sesleri:
///  - EngineAudio       : Gaz verince artar, bırakınca yavaşça azalıp kaybolur
///  - ReverseMusicAudio : Sadece araç geri giderken çalar
///  - HornAudio         : Sadece korna tuşuna basılıyken çalar
/// CarController ile aynı objeye (veya sahnedeki herhangi bir objeye) eklenebilir.
/// </summary>
public class CarAudio : MonoBehaviour
{
    [Header("Referanslar")]
    public CarController car;
    [Tooltip("Boş bırakırsan 'EngineAudio' isimli child AudioSource otomatik aranır")]
    public AudioSource engineAudio;
    [Tooltip("Boş bırakırsan 'ReverseMusicAudio' isimli child AudioSource otomatik aranır")]
    public AudioSource reverseMusicAudio;
    [Tooltip("Boş bırakırsan 'HornAudio' isimli child AudioSource otomatik aranır")]
    public AudioSource hornAudio;

    [Header("Motor Sesi")]
    [Range(0f, 1f)] public float minEngineVolume = 0.35f;  // hafif gazdaki ses
    [Range(0f, 1f)] public float maxEngineVolume = 1f;     // tam gazdaki ses
    [Tooltip("Gaza basınca sesin yükselme hızı (saniyede)")]
    public float engineFadeInSpeed = 2f;
    [Tooltip("Gazı bırakınca sesin azalma hızı. Düşük değer = daha yavaş kaybolur")]
    public float engineFadeOutSpeed = 0.35f;
    public float minPitch = 0.8f;
    public float maxPitch = 2.0f;
    public float pitchSmoothing = 3f;

    [Header("Geri Vites Müziği")]
    [Range(0f, 1f)] public float reverseVolume = 1f;
    public float reverseFadeInSpeed = 4f;
    public float reverseFadeOutSpeed = 4f;

    void Awake()
    {
        if (car == null) car = GetComponentInParent<CarController>();
        if (car == null) car = FindFirstObjectByType<CarController>();

        // İsme göre otomatik bul (Inspector'dan atamadıysan)
        if (engineAudio == null) engineAudio = FindSourceByName("EngineAudio");
        if (reverseMusicAudio == null) reverseMusicAudio = FindSourceByName("ReverseMusicAudio");
        if (hornAudio == null) hornAudio = FindSourceByName("HornAudio");

        Setup(engineAudio, true);
        Setup(reverseMusicAudio, true);
        Setup(hornAudio, true);

        if (engineAudio != null) engineAudio.volume = 0f;
        if (reverseMusicAudio != null) reverseMusicAudio.volume = 0f;
    }

    void Update()
    {
        if (car == null) return;

        UpdateEngine();
        UpdateReverse();
        UpdateHorn();
    }

    // ---------------- MOTOR ----------------
    void UpdateEngine()
    {
        if (engineAudio == null) return;

        float throttle = Mathf.Abs(car.ThrottleInput);
        bool gasPressed = throttle > 0.01f;

        // Gaz varsa hedef ses gaz miktarına göre, yoksa 0
        float targetVolume = gasPressed ? Mathf.Lerp(minEngineVolume, maxEngineVolume, throttle) : 0f;

        // Yükselirken hızlı, düşerken yavaş
        float rate = targetVolume > engineAudio.volume ? engineFadeInSpeed : engineFadeOutSpeed;
        engineAudio.volume = Mathf.MoveTowards(engineAudio.volume, targetVolume, rate * Time.deltaTime);

        // Pitch hıza göre artar
        float speedRatio = Mathf.Clamp01(car.SpeedKmh / car.MaxSpeedKmh);
        float targetPitch = Mathf.Lerp(minPitch, maxPitch, speedRatio);
        engineAudio.pitch = Mathf.Lerp(engineAudio.pitch, targetPitch, Time.deltaTime * pitchSmoothing);

        PlayStopByVolume(engineAudio);
    }

    // ---------------- GERİ VİTES ----------------
    void UpdateReverse()
    {
        if (reverseMusicAudio == null) return;

        float target = car.IsReversing ? reverseVolume : 0f;
        float rate = target > reverseMusicAudio.volume ? reverseFadeInSpeed : reverseFadeOutSpeed;
        reverseMusicAudio.volume = Mathf.MoveTowards(reverseMusicAudio.volume, target, rate * Time.deltaTime);

        PlayStopByVolume(reverseMusicAudio);
    }

    // ---------------- KORNA ----------------
    void UpdateHorn()
    {
        if (hornAudio == null) return;

        if (car.HornPressed)
        {
            if (!hornAudio.isPlaying) hornAudio.Play();
        }
        else if (hornAudio.isPlaying)
        {
            hornAudio.Stop();
        }
    }

    // ---------------- YARDIMCILAR ----------------
    /// <summary>Ses duyulabiliyorsa çal, tamamen kısıldıysa durdur.</summary>
    void PlayStopByVolume(AudioSource src)
    {
        if (src.volume > 0.001f)
        {
            if (!src.isPlaying) src.Play();
        }
        else if (src.isPlaying)
        {
            src.Stop();
        }
    }

    void Setup(AudioSource src, bool loop)
    {
        if (src == null) return;
        src.playOnAwake = false;
        src.loop = loop;
    }

    AudioSource FindSourceByName(string objectName)
    {
        foreach (var src in GetComponentsInChildren<AudioSource>(true))
            if (src.gameObject.name == objectName) return src;

        // Aynı objenin çocuğu değilse sahnede ara
        foreach (var src in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (src.gameObject.name == objectName) return src;

        return null;
    }
}
