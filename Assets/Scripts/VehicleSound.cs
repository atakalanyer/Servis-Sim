using UnityEngine;

/// <summary>
/// Motor, korna ve geri vites sesleri (Salih'in paketindeki Resources/Bus/EngineSound, Horn, ReverseMelody).
/// Araçta eskiden kalma bir CarAudio varsa devre dışı bırakılır, çift ses çıkmaz. Ses dosyası yoksa sessiz kalır.
/// </summary>
public class VehicleSound : MonoBehaviour
{
    public const string EnginePath = "Bus/EngineSound", ReversePath = "Bus/ReverseMelody", HornPath = "Bus/Horn";

    CarController car;
    AudioSource engine, reverse, horn;
    bool ok;
    int hornIdx = -1;
    float master = 1f;

    public static void Attach(Transform carRoot)
    {
        if (carRoot == null) return;
        var vs = carRoot.GetComponent<VehicleSound>();
        if (vs == null) vs = carRoot.gameObject.AddComponent<VehicleSound>();
    }

    void Awake()
    {
        car = GetComponent<CarController>();
        if (car == null) car = GetComponentInParent<CarController>();
        var ce = Resources.Load<AudioClip>(EnginePath);
        var cr = Resources.Load<AudioClip>(ReversePath);
        var ch = Resources.Load<AudioClip>(HornPath);
        if (ce == null && cr == null && ch == null) return;   // ses dosyaları içe aktarılmamış

        // eski CarAudio'yu kapat
        var beh = GetComponents<MonoBehaviour>();
        for (int i = 0; i < beh.Length; i++)
            if (beh[i] != null && beh[i].GetType().Name == "CarAudio") beh[i].enabled = false;
        // Eski CarAudio kapatıldığı için onun kaynakları (sahnede nerede olursa olsun) kendiliğinden durmaz:
        // "playOnAwake" ile başlamış korna/motor döngüleri sonsuza dek çalardı. Hepsini durdurup sessize alıyoruz.
        var old = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < old.Length; i++)
        {
            string n = old[i].gameObject.name;
            if (n == "EngineAudio" || n == "ReverseMusicAudio" || n == "HornAudio")
            {
                old[i].Stop();
                old[i].playOnAwake = false;
                old[i].loop = false;
                old[i].mute = true;
            }
        }

        engine = Make("VS_Engine", ce);
        reverse = Make("VS_Reverse", cr);
        horn = Make("VS_Horn", ch);
        ok = car != null;
    }

    AudioSource Make(string n, AudioClip clip)
    {
        var g = new GameObject(n);
        g.transform.SetParent(transform, false);
        var a = g.AddComponent<AudioSource>();
        a.clip = clip;
        a.playOnAwake = false;
        a.loop = true;
        a.spatialBlend = 0f;
        a.volume = 0f;
        return a;
    }

    void Update()
    {
        if (!ok || car == null) return;
        float dt = Time.unscaledDeltaTime;
        bool paused = Time.timeScale < 0.01f;
        float sfx = GameData.D.sfx;

        if (engine != null && engine.clip != null)
        {
            float th = paused ? 0f : car.ThrottleInput;
            float fs = car.ForwardSpeed;
            bool braking = Mathf.Abs(th) > 0.01f && Mathf.Abs(fs) > 1f && th * fs < 0f;
            bool accel = Mathf.Abs(th) > 0.01f && !braking;
            float ratio = Mathf.Clamp01(car.SpeedKmh / Mathf.Max(1f, car.MaxSpeedKmh));
            float target = accel ? Mathf.Lerp(0.1f, 0.3f, ratio) * sfx : 0f;
            float rate = target > engine.volume ? 1.5f : (braking ? 3f : 0.35f);
            engine.volume = Mathf.MoveTowards(engine.volume, target, rate * dt);
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Lerp(0.8f, 2f, ratio), dt * 3f);
            Toggle(engine);
        }

        if (reverse != null && reverse.clip != null)
        {
            float t = (!paused && car.IsReversing) ? 0.6f * sfx : 0f;
            reverse.volume = Mathf.MoveTowards(reverse.volume, t, 4f * dt);
            Toggle(reverse);
        }

        if (horn != null) horn.mute = GameData.D.horn > 0;   // kayıtlı kornalar HornPlayer ile çalar; klasik (0) bu kaynaktan
        if (horn != null && horn.clip != null)
        {
            horn.volume = sfx;
            if (!paused && car.HornPressed) { if (!horn.isPlaying) horn.Play(); }
            else if (horn.isPlaying && horn.loop) horn.Stop();
        }
    }

    static void Toggle(AudioSource s)
    {
        if (s.volume > 0.001f) { if (!s.isPlaying) s.Play(); }
        else if (s.isPlaying) s.Stop();
    }
}
