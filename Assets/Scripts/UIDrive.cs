using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Arayüz ile araç arasındaki köprü. Ekrandaki dokunmatik kontroller (direksiyon, oklar, gaz, fren...)
/// değerleri buraya yazar; CarController her karede buradan okur (klavye ve gamepad ile birlikte çalışır).
/// </summary>
public static class UIDrive
{
    /// <summary>true iken araç hiçbir girdi almaz (menü, geri sayım, duraklatma, bitiş).</summary>
    public static bool Locked = true;
    /// <summary>-1 (fren / geri) .. +1 (gaz)</summary>
    public static float Throttle;
    /// <summary>-1 (sol) .. +1 (sağ)</summary>
    public static float Steer;
    public static bool Handbrake;
    public static bool Horn;
    /// <summary>Hasar arttıkça motor gücü düşer (0.6 .. 1).</summary>
    public static float PowerScale = 1f;
    /// <summary>Direksiyon hassasiyeti çarpanı (klavye / gamepad / dokunmatik). Ayarlardan gelir.</summary>
    public static float SteerScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Locked = true; ClearTouch(); PowerScale = 1f; SteerScale = 1f; tiltZero = 0f; tiltInit = false; }

    public static void ClearTouch()
    {
        Throttle = 0f;
        Steer = 0f;
        Handbrake = false;
        Horn = false;
    }

    // ------------------------------------------------------------------ eğim (telefonu yatırarak direksiyon)
    static float tiltZero;
    static bool tiltInit;

    static void InitTilt()
    {
        if (tiltInit) return;
        tiltInit = true;
#if ENABLE_INPUT_SYSTEM
        try { if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current); } catch (System.Exception) { }
#endif
    }

    static bool ReadAccel(out Vector3 a)
    {
        a = Vector3.zero;
#if ENABLE_LEGACY_INPUT_MANAGER
        a = Input.acceleration;
        return true;
#elif ENABLE_INPUT_SYSTEM
        var acc = Accelerometer.current;
        if (acc == null) return false;
        a = acc.acceleration.ReadValue();
        return true;
#else
        return false;
#endif
    }

    /// <summary>Telefonun yan yatış açısına göre -1..1 direksiyon değeri (yatay ekranda).</summary>
    public static float Tilt()
    {
        InitTilt();
        Vector3 a;
        if (!ReadAccel(out a)) return 0f;
        // Yatay (landscape) ekranda sağa/sola yatma: ivmeölçerin y ekseni
        float raw = Mathf.Clamp(a.y, -1f, 1f);
        float v = (raw - tiltZero) * 2.6f;
        if (Mathf.Abs(v) < 0.06f) return 0f;
        return Mathf.Clamp(v, -1f, 1f);
    }

    public static void CalibrateTilt()
    {
        InitTilt();
        Vector3 a;
        if (ReadAccel(out a)) tiltZero = Mathf.Clamp(a.y, -1f, 1f);
    }
}
