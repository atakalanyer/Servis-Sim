using UnityEngine;

/// <summary>
/// Tüm arayüz sesleri kodla üretilir (ses dosyası gerekmez): tıklama, para, geri sayım, başarı,
/// korna, sinyal ve menü müziği. Ses seviyeleri Ayarlar'dan yönetilir.
/// </summary>
public class UIAudio : MonoBehaviour
{
    const int SR = 44100;
    static UIAudio inst;
    static System.Random rng = new System.Random(11);

    AudioSource sfx, music;
    AudioClip click, hover, back, coin, tick, go, success, fail, unlock, error, whoosh, horn, blinker, relayOn, relayOff, lampSw, beep, doorHiss, chime, musicLoop;
    AudioClip[] star = new AudioClip[3];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { inst = null; }

    public static void Ensure()
    {
        if (inst != null) return;
        var g = new GameObject("UIAudio");
        DontDestroyOnLoad(g);
        inst = g.AddComponent<UIAudio>();
        inst.Build();
    }

    // ---------------------------------------------------------------- genel API
    public static void Click() { Play(c => c.click, 0.9f); }
    public static void Hover() { Play(c => c.hover, 0.35f); }
    public static void Back() { Play(c => c.back, 0.8f); }
    public static void Coin() { Play(c => c.coin, 0.9f); }
    public static void Tick() { Play(c => c.tick, 0.9f); }
    public static void Go() { Play(c => c.go, 1f); }
    public static void Success() { Play(c => c.success, 1f); }
    public static void Fail() { Play(c => c.fail, 1f); }
    public static void Unlock() { Play(c => c.unlock, 1f); }
    public static void Error() { Play(c => c.error, 0.7f); }
    public static void Whoosh() { Play(c => c.whoosh, 0.45f); }
    public static void Horn() { Play(c => c.horn, 0.9f); }

    static AudioClip carHornClip;
    static bool carHornTried;
    AudioSource hornSrc;
    float hornStopAt, hornPrevVol = 0.9f;

    /// <summary>Aracın gerçek korna sesi (Resources/Bus/Horn); dosya yoksa kodla üretilen korna çalar. Kısa süre çalıp durur.</summary>
    public static void CarHorn() { CarHorn(-1); }

    /// <summary>Seçili (ya da verilen) kornayı çalar: garaj önizlemesi, ayarlarda korna testi. Aynı korna çalarken tekrar çağrılırsa baştan başlar.</summary>
    public static void CarHorn(int idx)
    {
        Ensure();
        if (idx < 0) idx = GameData.D.horn;
        var clip = HornSynth.Get(idx);
        bool classic = false;
        if (clip == null && idx == 0)
        {
            // Klasik korna: oyunda VehicleSound bu klibi (Resources/Bus/Horn) çalar; önizleme de aynısını çalmalı (kodla üretilen UI kornası değil).
            if (!carHornTried) { carHornTried = true; carHornClip = Resources.Load<AudioClip>(VehicleSound.HornPath); }
            clip = carHornClip;
            classic = clip != null;
        }
        if (clip == null) { Horn(); return; }
        if (inst.hornSrc == null)
        {
            inst.hornSrc = inst.gameObject.AddComponent<AudioSource>();
            inst.hornSrc.playOnAwake = false;
            inst.hornSrc.loop = false;
            inst.hornSrc.spatialBlend = 0f;
        }
        inst.hornSrc.Stop();
        inst.hornSrc.clip = clip;
        inst.hornPrevVol = classic ? Mathf.Clamp01(GameData.D.sfx) : Mathf.Clamp01(GameData.D.sfx) * HornSynth.Gain(idx);   // klasik: oyundakiyle aynı (sfx)
        inst.hornSrc.volume = inst.hornPrevVol;
        inst.hornSrc.Play();
        // Melodili (OneShot) kornalar önizlemede sonuna kadar çalar; diğerleri en çok 4 sn (oyunda basılı tutulduğu kadar çalarlar)
        inst.hornStopAt = Time.unscaledTime + (HornSynth.PreviewFull(idx) ? clip.length : Mathf.Min(clip.length, 4f));
    }

    /// <summary>Önizleme kornasını hemen susturur.</summary>
    public static void StopHorn() { if (inst != null && inst.hornSrc != null) inst.hornSrc.Stop(); }

    void Update()
    {
        if (hornSrc != null && hornSrc.isPlaying)
        {
            float left = hornStopAt - Time.unscaledTime;
            if (left <= 0f) hornSrc.Stop();
            else if (left < 0.15f) hornSrc.volume = hornPrevVol * (left / 0.15f);
        }
    }
    public static void Blink() { Play(c => c.blinker, 0.5f); }
    /// <summary>Sinyal rölesi: tik (yanarken) / tok (sönerken).</summary>
    public static void RelayOn() { Play(c => c.relayOn, 1f); }
    public static void RelayOff() { Play(c => c.relayOff, 0.9f); }
    /// <summary>Kapı açılırken/kapanırken hava (pnömatik) sesi.</summary>
    public static void DoorHiss() { Play(c => c.doorHiss, 0.55f); }
    /// <summary>Yolcu bindi / durak tamam: iki notalı zil.</summary>
    public static void Chime() { Play(c => c.chime, 0.7f); }
    public static void Beep() { Play(c => c.beep, 0.45f); }
    public static void LampSwitch() { Play(c => c.lampSw, 0.8f); }
    public static void Star(int i) { Play(c => c.star[Mathf.Clamp(i, 0, 2)], 1f); }

    public static void PlayMusic()
    {
        Ensure();
        if (inst.music == null || inst.musicLoop == null) return;
        inst.music.clip = inst.musicLoop;
        inst.music.volume = GameData.D.music * 0.55f;
        if (!inst.music.isPlaying) inst.music.Play();
    }

    public static void StopMusic()
    {
        if (inst != null && inst.music != null) inst.music.Stop();
    }

    public static void Refresh()
    {
        AudioListener.volume = GameData.D.master;
        if (inst != null && inst.music != null) inst.music.volume = GameData.D.music * 0.55f;
    }

    static void Play(System.Func<UIAudio, AudioClip> pick, float vol)
    {
        Ensure();
        var c = pick(inst);
        if (c == null || inst.sfx == null) return;
        inst.sfx.PlayOneShot(c, vol * GameData.D.sfx);
    }

    // ---------------------------------------------------------------- üretim
    void Build()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.ignoreListenerPause = true;
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;

        click = Make("click", 0.08f, t => 0.55f * Env(t, 0.002f, 0.08f) * Sine(880f - 500f * (t / 0.08f), t) + 0.12f * Noise() * Env(t, 0.001f, 0.02f));
        hover = Make("hover", 0.05f, t => 0.25f * Env(t, 0.003f, 0.05f) * Sine(1500f, t));
        back = Make("back", 0.11f, t => 0.5f * Env(t, 0.002f, 0.11f) * Sine(560f - 180f * (t / 0.11f), t));
        coin = Make("coin", 0.4f, t => Note(988f, 0f, t, 0.14f) + Note(1319f, 0.07f, t, 0.3f));
        tick = Make("tick", 0.16f, t => 0.7f * Env(t, 0.002f, 0.16f) * Sine(880f, t));
        go = Make("go", 0.6f, t => 0.6f * (Note(659f, 0f, t, 0.5f) + Note(880f, 0f, t, 0.5f) + Note(1319f, 0.04f, t, 0.5f)));
        success = Make("success", 1.5f, t =>
            0.6f * (Note(523f, 0f, t, 0.3f) + Note(659f, 0.12f, t, 0.3f) + Note(784f, 0.24f, t, 0.3f) + Note(1047f, 0.36f, t, 0.5f)
                    + 0.7f * (Note(523f, 0.5f, t, 0.9f) + Note(659f, 0.5f, t, 0.9f) + Note(784f, 0.5f, t, 0.9f) + Note(1047f, 0.5f, t, 0.9f))));
        fail = Make("fail", 0.9f, t =>
            0.6f * (Tri(392f, t, 0.3f) + Tri(330f, t - 0.15f, 0.3f) + Tri(262f, t - 0.3f, 0.55f)));
        unlock = Make("unlock", 0.9f, t =>
            0.55f * (Note(784f, 0f, t, 0.25f) + Note(988f, 0.07f, t, 0.25f) + Note(1175f, 0.14f, t, 0.25f) + Note(1568f, 0.21f, t, 0.3f) + Note(1976f, 0.28f, t, 0.5f)));
        float[] sf = { 1175f, 1397f, 1760f };
        for (int i = 0; i < 3; i++)
        {
            float f = sf[i];
            star[i] = Make("star" + i, 0.55f, t => 0.6f * (Note(f, 0f, t, 0.5f) + 0.5f * Note(f * 1.5f, 0f, t, 0.35f)));
        }
        error = Make("error", 0.2f, t => 0.22f * Mathf.Sign(Sine(170f, t)) * Env(t, 0.003f, 0.2f));
        float lp = 0f;
        whoosh = Make("whoosh", 0.35f, t =>
        {
            float k = Mathf.Lerp(0.04f, 0.5f, t / 0.35f);
            lp += (Noise() - lp) * k;
            return 0.7f * lp * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
        });
        horn = Make("horn", 0.7f, t =>
        {
            float a = Mathf.Min(1f, t / 0.02f) * Mathf.Min(1f, (0.7f - t) / 0.08f) * 0.22f;
            float v = 0f;
            float[] fs = { 311f, 392f };
            for (int i = 0; i < fs.Length; i++) v += Sine(fs[i], t) + 0.5f * Sine(fs[i] * 3f, t) + 0.28f * Sine(fs[i] * 5f, t);
            return a * v;
        });
        blinker = Make("blink", 0.05f, t => 0.3f * Env(t, 0.001f, 0.05f) * Sine(1800f, t) + 0.1f * Noise() * Env(t, 0.001f, 0.015f));
        // sinyal rölesi: gerçek bir flaşör gibi çift "tak" (armatür + kontak) ve gövde sesi
        relayOn = Make("relayOn", 0.09f, t =>
            Click(t, 0f, 2500f, 1f) + Click(t, 0.0085f, 3700f, 0.7f) + 0.55f * Mathf.Exp(-t / 0.018f) * Sine(190f, t));
        relayOff = Make("relayOff", 0.09f, t =>
            Click(t, 0f, 1600f, 0.9f) + Click(t, 0.0095f, 2300f, 0.6f) + 0.5f * Mathf.Exp(-t / 0.022f) * Sine(150f, t));
        doorHiss = Make("doorHiss", 0.7f, t => 0.5f * Noise() * Env(t, 0.02f, 0.65f) * (1f - t / 0.7f));
        chime = Make("chime", 0.55f, t => 0.35f * Env(t, 0.004f, 0.25f) * Sine(880f, t) + (t > 0.2f ? 0.3f * Env(t - 0.2f, 0.004f, 0.3f) * Sine(1175f, t) : 0f));
        lampSw = Make("lampSw", 0.08f, t => 0.5f * Env(t, 0.0005f, 0.02f) * Sine(1200f, t) + 0.4f * Noise() * Env(t, 0.0004f, 0.012f) + 0.3f * Env(t, 0.002f, 0.06f) * Sine(300f, t));
        beep = Make("beep", 0.2f, t => 0.35f * Mathf.Min(1f, t / 0.005f) * Mathf.Min(1f, (0.2f - t) / 0.01f) * (Sine(1000f, t) + 0.3f * Sine(2000f, t)));
        lampSw = Make("lampSw", 0.08f, t => 0.5f * Env(t, 0.0005f, 0.02f) * Sine(1200f, t) + 0.4f * Noise() * Env(t, 0.0004f, 0.012f) + 0.3f * Env(t, 0.002f, 0.06f) * Sine(300f, t));
        musicLoop = BuildMusic();
        Refresh();
    }

    // ---------------------------------------------------------------- sentez yardımcıları
    delegate float Gen(float t);

    static AudioClip Make(string name, float dur, Gen g)
    {
        int n = Mathf.CeilToInt(dur * SR);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(g(i / (float)SR), -1f, 1f);
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    static float Sine(float f, float t) { return Mathf.Sin(2f * Mathf.PI * f * t); }
    /// <summary>Kısa metalik tık: gürültü patlaması + rezonans.</summary>
    static float Click(float t, float t0, float f, float amp)
    {
        float x = t - t0;
        if (x < 0f) return 0f;
        return amp * (0.7f * Noise() * Mathf.Exp(-x / 0.0012f) + 0.55f * Mathf.Exp(-x / 0.009f) * Sine(f, x) + 0.3f * Mathf.Exp(-x / 0.005f) * Sine(f * 1.51f, x));
    }
    static float Noise() { return (float)(rng.NextDouble() * 2.0 - 1.0); }
    static float Env(float t, float attack, float dur) { return Mathf.Min(1f, t / attack) * Mathf.Exp(-4.5f * t / dur); }

    static float Note(float f, float t0, float t, float dur)
    {
        float x = t - t0;
        if (x < 0f) return 0f;
        return Env(x, 0.003f, dur) * (Sine(f, x) + 0.3f * Sine(f * 2f, x));
    }

    static float Tri(float f, float x, float dur)
    {
        if (x < 0f) return 0f;
        float ph = Mathf.Repeat(f * x, 1f);
        float tri = 4f * Mathf.Abs(ph - 0.5f) - 1f;
        return Env(x, 0.004f, dur) * (0.7f * tri + 0.3f * Sine(f, x));
    }

    AudioClip BuildMusic()
    {
        const float bpm = 84f;
        float beat = 60f / bpm;
        float bar = beat * 4f;
        int bars = 8;
        int n = Mathf.CeilToInt(bar * bars * SR);
        var buf = new float[n];

        // Am - F - C - G
        float[][] chords =
        {
            new[] { 220f, 261.6f, 329.6f }, new[] { 174.6f, 220f, 261.6f },
            new[] { 261.6f, 329.6f, 392f }, new[] { 196f, 246.9f, 293.7f }
        };
        float[] bass = { 110f, 87.3f, 130.8f, 98f };
        var r = new System.Random(5);

        for (int b = 0; b < bars; b++)
        {
            int c = b % 4;
            int start = Mathf.RoundToInt(b * bar * SR);
            int len = Mathf.RoundToInt(bar * SR);
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Sin(Mathf.PI * i / len);
                    env *= env;
                    buf[(start + i) % n] += 0.10f * env * (Sine(chords[c][k], t) + 0.4f * Sine(chords[c][k] * 2f, t));
                }
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Sin(Mathf.PI * i / len);
                buf[(start + i) % n] += 0.16f * env * Sine(bass[c], t);
            }
            // arpej: sekizlik notalar
            for (int s = 0; s < 8; s++)
            {
                if (r.NextDouble() < 0.18) continue;
                int pick = r.Next(3);
                float f = chords[c][pick] * (r.NextDouble() < 0.5 ? 2f : 4f);
                int ns = start + Mathf.RoundToInt(s * beat * 0.5f * SR);
                int nl = Mathf.RoundToInt(0.45f * SR);
                for (int i = 0; i < nl; i++)
                {
                    float t = i / (float)SR;
                    float e = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-9f * t);
                    buf[(ns + i) % n] += 0.07f * e * (Sine(f, t) + 0.25f * Sine(f * 2f, t));
                }
            }
        }

        float peak = 0.0001f;
        for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
        float g = 0.8f / peak;
        for (int i = 0; i < n; i++) buf[i] *= g;

        var clip = AudioClip.Create("menuMusic", n, 1, SR, false);
        clip.SetData(buf, 0);
        return clip;
    }
}
