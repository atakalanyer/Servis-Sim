using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Araç radyosu: 8 istasyon (kodla üretilen özgün şarkılar; ilk üçü arabesk/fantezi), istasyon değişirken parazit sesi.
/// T: sonraki istasyon, Y: önceki, HUD'daki radyo düğmesi: sıradaki / kapat.
/// Kabin kamerasında ses net, dışarıdan bakınca boğuk (düşük geçiren filtre).
/// </summary>
public class CarRadio : MonoBehaviour
{
    public static CarRadio I;

    public int Station = -1;           // -1: kapalı
    AudioSource music, stat;
    AudioLowPassFilter lp;
    readonly AudioClip[] clips = new AudioClip[MusicSynth.Count];
    readonly float[][] pcm = new float[MusicSynth.Count][];
    readonly bool[] building = new bool[MusicSynth.Count];
    float statT, cutoff = 2200f, fade;
    int playing = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; }

    public static CarRadio Ensure()
    {
        if (I != null) return I;
        var go = new GameObject("CarRadio");
        DontDestroyOnLoad(go);
        I = go.AddComponent<CarRadio>();
        I.Init();
        return I;
    }

    void Init()
    {
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true; music.playOnAwake = false; music.spatialBlend = 0f; music.volume = 0f;
        lp = gameObject.AddComponent<AudioLowPassFilter>();
        lp.cutoffFrequency = 2200f;
        stat = gameObject.AddComponent<AudioSource>();
        stat.loop = true; stat.playOnAwake = false; stat.spatialBlend = 0f; stat.volume = 0f;
        var noise = new float[MusicSynth.SR];
        uint s = 12345u;
        float y = 0f;
        for (int i = 0; i < noise.Length; i++)
        {
            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            float n = (s & 0xFFFF) / 32767.5f - 1f;
            y += 0.55f * (n - y);
            noise[i] = y * 0.6f + n * 0.25f;
        }
        var c = AudioClip.Create("radioStatic", noise.Length, 1, MusicSynth.SR, false);
        c.SetData(noise, 0);
        stat.clip = c;
    }

    public string StationName { get { return Station < 0 ? "" : MusicSynth.Stations[Station]; } }
    public string SongTitle { get { return Station < 0 ? "" : MusicSynth.Titles[Station]; } }
    public string Genre { get { return Station < 0 ? "" : MusicSynth.Genres[Station]; } }

    /// <summary>Radyoyu açar (rastgele bir istasyon) ya da bir sonrakine geçer; sonuncudan sonra kapanır.</summary>
    public void Next()
    {
        if (Station < 0) Tune(0);
        else if (Station + 1 >= MusicSynth.Count) TurnOff();
        else Tune(Station + 1);
    }

    public void Prev()
    {
        if (Station < 0) Tune(MusicSynth.Count - 1);
        else if (Station == 0) TurnOff();
        else Tune(Station - 1);
    }

    public void TurnOff()
    {
        Station = -1;
        playing = -1;
        if (music != null) { music.Stop(); music.volume = 0f; }
        if (stat != null) stat.Stop();
        statT = 0f;
    }

    public void Play(int idx) { Tune(idx); }

    void Tune(int idx)
    {
        Station = Mathf.Clamp(idx, 0, MusicSynth.Count - 1);
        statT = 0.45f;
        if (!stat.isPlaying) stat.Play();
        if (playing != Station) music.Stop();
        playing = -1;
        fade = 0f;
        StartBuild(Station);
        // sonraki istasyonları önceden hazırla
        StartBuild((Station + 1) % MusicSynth.Count);
    }

    void StartBuild(int idx)
    {
        if (clips[idx] != null || building[idx]) return;
        building[idx] = true;
        int i = idx;
        Task.Run(() =>
        {
            try { pcm[i] = MusicSynth.Build(i); }
            catch (System.Exception) { pcm[i] = null; }
        });
    }

    void Update()
    {
        if (Station < 0) return;
        // hazır olan şarkıyı Unity ses klibine çevir
        for (int i = 0; i < MusicSynth.Count; i++)
        {
            if (clips[i] == null && pcm[i] != null)
            {
                var c = AudioClip.Create(MusicSynth.Titles[i], pcm[i].Length, 1, MusicSynth.SR, false);
                c.SetData(pcm[i], 0);
                clips[i] = c;
            }
        }
        bool ready = clips[Station] != null;
        if (ready && playing != Station)
        {
            music.clip = clips[Station];
            music.time = Random.value * Mathf.Max(0f, clips[Station].length - 6f);
            music.Play();
            playing = Station;
        }
        if (statT > 0f) statT -= Time.unscaledDeltaTime;

        float master = Mathf.Clamp01(GameData.D.music * 1.6f);
        float pausedMul = Time.timeScale <= 0.01f ? 0.35f : 1f;
        fade = Mathf.MoveTowards(fade, ready ? 1f : 0f, Time.unscaledDeltaTime * 3f);
        music.volume = master * pausedMul * fade * 0.9f;

        // parazit: istasyon değişirken ve şarkı hazırlanırken
        float sv = (statT > 0f ? Mathf.Clamp01(statT / 0.45f) * 0.5f : 0f) + (ready ? 0f : 0.22f);
        stat.volume = sv * Mathf.Max(0.35f, master);
        if (sv <= 0.001f && stat.isPlaying) stat.Stop();
        else if (sv > 0.001f && !stat.isPlaying) stat.Play();

        // kabin içinde net, dışarıda boğuk
        int cam = MapRuntime.I != null ? MapRuntime.I.CamMode : 0;
        float target = cam == 4 ? 22000f : (cam == 3 ? 7000f : 2000f);
        cutoff = Mathf.Lerp(cutoff, target, 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime));
        lp.cutoffFrequency = cutoff;
    }
}
