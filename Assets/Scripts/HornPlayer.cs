using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyun içi korna çalıcı. H tuşu, gamepad ve ekran/dokunmatik korna düğmesi CarController.HornPressed üzerinden gelir.
/// Seçili korna (GameData.D.horn) klip ise burada çalınır: küçük bir kaynak havuzu kullanır, tekrarlı basışlar
/// öncekini kesmez (kuyruğu kısa sönümle biter), bırakınca 80 ms'de yumuşakça susar (tıkırtı yok).
/// Seçili korna "Klasik" (0) ise hiçbir şeye dokunmaz: aracın kendi korna sesi çalar.
/// Ses seviyesi: Ayarlar'daki Efekt (GameData.D.sfx) x kornaya özel kazanç; Genel (master) AudioListener.volume ile uygulanır.
/// </summary>
public class HornPlayer : MonoBehaviour
{
    const int Voices = 4;
    const float MinHold = 0.25f, Fade = 0.08f;
    static HornPlayer inst;

    class Voice { public AudioSource src; public bool releasing; public float releaseAt, fadeFrom, fadeT, startT; }

    readonly Voice[] pool = new Voice[Voices];
    readonly List<AudioSource> muted = new List<AudioSource>();
    Voice active;
    bool wasDown;
    float scanT, carT;
    CarController car;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var g = new GameObject("HornPlayer");
        DontDestroyOnLoad(g);
        inst = g.AddComponent<HornPlayer>();
    }

    void Awake()
    {
        for (int i = 0; i < Voices; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f;
            pool[i] = new Voice { src = s };
        }
    }

    float Vol(int idx) { return Mathf.Clamp01(GameData.D.sfx) * HornSynth.Gain(idx); }

    Voice Take()
    {
        Voice best = null;
        for (int i = 0; i < Voices; i++)
        {
            var v = pool[i];
            if (!v.src.isPlaying) return v;
            if (best == null || v.startT < best.startT) best = v;
        }
        return best;   // hepsi dolu: en eskisini al
    }

    void Update()
    {
        float now = Time.unscaledTime;
        int idx = GameData.D.horn;
        var clip = HornSynth.Get(idx);

        // araç bul (sahne değişince yenilenir)
        if (car == null && now >= carT) { carT = now + 1f; car = Object.FindFirstObjectByType<CarController>(); }

        // eski (sahnedeki) korna kaynaklarını sustur / geri aç
        if (now >= scanT) { scanT = now + 1f; SyncOldSources(clip != null); }

        bool down = car != null && clip != null && car.HornPressed && Time.timeScale > 0.01f;
        bool oneShot = HornSynth.OneShot(idx);
        if (down && !wasDown && oneShot && active != null && active.src.isPlaying && !active.releasing) { }   // melodi sürüyor: yeniden başlatma
        else if (down && !wasDown)
        {
            var v = Take();
            if (v.src.isPlaying) { v.releasing = true; v.fadeFrom = v.src.volume; v.fadeT = 0f; v.releaseAt = 0f; }
            v.src.Stop();
            v.src.clip = clip;
            v.src.volume = Vol(idx);
            v.src.time = 0f;
            v.src.Play();
            v.releasing = false; v.startT = now;
            active = v;
        }
        else if (!down && wasDown && active != null && !active.releasing && !oneShot)
        {
            active.releasing = true; active.fadeT = -1f;
            active.releaseAt = Mathf.Max(now, active.startT + MinHold);
        }
        wasDown = down;

        for (int i = 0; i < Voices; i++)
        {
            var v = pool[i];
            if (!v.src.isPlaying) { if (v == active && !down) active = null; continue; }
            if (!v.releasing) { v.src.volume = Vol(idx); continue; }
            if (v.fadeT < 0f)
            {
                if (now < v.releaseAt) { v.src.volume = Vol(idx); continue; }
                v.fadeT = 0f; v.fadeFrom = v.src.volume;
            }
            v.fadeT += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(v.fadeT / Fade);
            v.src.volume = v.fadeFrom * k;
            if (k <= 0f) { v.src.Stop(); v.releasing = false; }
        }
    }

    void SyncOldSources(bool takeOver)
    {
        if (takeOver)
        {
            var all = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var s = all[i];
                if (s == null || s.transform.IsChildOf(transform)) continue;
                string n = s.gameObject.name;
                if ((n == "HornAudio" || n == "VS_Horn") && !s.mute)
                {
                    s.Stop(); s.mute = true; muted.Add(s);
                }
            }
        }
        else if (muted.Count > 0)
        {
            for (int i = 0; i < muted.Count; i++) if (muted[i] != null) muted[i].mute = false;
            muted.Clear();
        }
    }
}
