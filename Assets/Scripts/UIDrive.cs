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
    static void ResetStatics() { Locked = true; ClearTouch(); PowerScale = 1f; SteerScale = 1f; tiltZeroAngle = 0f; tiltCalibrated = false; tiltInit = false; tiltOrient = ScreenOrientation.AutoRotation; }

    public static void ClearTouch()
    {
        Throttle = 0f;
        Steer = 0f;
        Handbrake = false;
        Horn = false;
    }

    // ------------------------------------------------------------------ eğim (telefonu yatırarak direksiyon)
    /// <summary>Direksiyonun tam kilitleneceği yatma açısı (derece, nötrden ölçülür). Küçük = daha hassas.</summary>
    public static float TiltMaxAngle = 30f;
    /// <summary>Bu açının (derece) altındaki yatma sıfır sayılır (titreme / elde sabit durmama payı).</summary>
    public static float TiltDeadZone = 2f;
    /// <summary>true: yön ters çevrilir (yalnızca bir cihaz doğrulanmış ters çıkarsa kullan; telefonun simgesi sağa dönen yöne bakar).</summary>
    public static bool TiltInvert = false;

    static float tiltZeroAngle;          // nötr duruşun düzlem içi yerçekimi açısı (derece)
    static bool tiltCalibrated, tiltInit;
    static ScreenOrientation tiltOrient = ScreenOrientation.AutoRotation;

    static void InitTilt()
    {
#if ENABLE_INPUT_SYSTEM
        // Cihaz ilk karede hazır olmayabilir: bulunana kadar tekrar dene.
        if (!tiltInit && Accelerometer.current != null)
        {
            tiltInit = true;
            try { InputSystem.EnableDevice(Accelerometer.current); } catch (System.Exception) { }
        }
#else
        tiltInit = true;
#endif
    }

    /// <summary>
    /// Ivmeölçeri ekran eksenlerinde okur: x = ekranın sağı, y = ekranın üstü (yerçekimi yönü nötrde ~ -y).
    /// Input System varsayılanında (compensateForScreenOrientation açık) değerler zaten ekrana göre döndürülmüştür;
    /// kapalıysa ya da eski Input Manager'daysa cihazın doğal (portre) eksenlerinden ekran yönüne burada çevrilir.
    /// </summary>
    static bool ReadScreenAccel(out Vector2 a)
    {
        a = Vector2.zero;
        Vector3 raw;
        bool aligned;
#if ENABLE_LEGACY_INPUT_MANAGER
        raw = Input.acceleration;
        aligned = false;
#elif ENABLE_INPUT_SYSTEM
        var acc = Accelerometer.current;
        if (acc == null) return false;
        raw = acc.acceleration.ReadValue();
        aligned = InputSystem.settings != null && InputSystem.settings.compensateForScreenOrientation;
#else
        return false;
#endif
        float x = raw.x, y = raw.y;
        if (!aligned)
        {
            switch (Screen.orientation)
            {
                case ScreenOrientation.LandscapeLeft: { float nx = -y, ny = x; x = nx; y = ny; break; }   // cihazın üstü sola
                case ScreenOrientation.LandscapeRight: { float nx = y, ny = -x; x = nx; y = ny; break; }  // cihazın üstü sağa
                case ScreenOrientation.PortraitUpsideDown: x = -x; y = -y; break;
            }
        }
        a = new Vector2(x, y);
        return true;
    }

    /// <summary>
    /// Telefonun direksiyon gibi çevrilmesinden (ekran düzleminde dönme / roll) -1..1 direksiyon değeri; pozitif = sağa.
    /// KÖK NEDEN (eski sürüm): yatay ekranda yalnızca ivmeölçerin y ekseni okunuyordu. O eksen ekranın DİKEY ekseni: roll açısı θ'da -cos θ gibi
    /// davranır (iki yöne de aynı yönde değişir, çift taraflı değil) ve telefonun eğimini (pitch) da taşır. SIFIRLA ile nötr y kaydedilince
    /// sola da sağa da yatış (raw - zero) > 0 verdi → araç yalnızca sağa döndü; sola yatış hiç sol üretmedi.
    /// Düzeltme: düzlem içi yerçekimi vektörünün (x, y) açısı kullanılır; nötr açıdan işaretli fark roll'dür. Telefon saat yönünde çevrilince
    /// cihaz çerçevesinde yerçekimi vektörü saat yönünün tersine döner (ivmeölçerin yerçekimi ya da tepki işareti fark etmez, dönme yönü aynıdır) → pozitif açı = sağa.
    /// Eğim (pitch) düzlem içi açıyı bozmaz; telefon düz yatıyorsa (düzlem içi bileşen çok küçük) 0 döner.
    /// </summary>
    public static float Tilt()
    {
        InitTilt();
        Vector2 a;
        if (!ReadScreenAccel(out a)) return 0f;
        if (a.sqrMagnitude < 0.04f) return 0f;                      // |a| < 0.2 g: telefon yatay duruyor, açı belirsiz

        // ekran yönü değişti (yatay sol <-> sağ): nötr açı artık geçersiz, yeni duruşu nötr al
        var so = Screen.orientation;
        if (so != tiltOrient) { tiltOrient = so; tiltCalibrated = false; }
        float ang = Mathf.Atan2(a.y, a.x) * Mathf.Rad2Deg;
        if (!tiltCalibrated) { tiltZeroAngle = ang; tiltCalibrated = true; }   // ilk okumada ya da yön değişince otomatik nötr

        float d = Mathf.DeltaAngle(tiltZeroAngle, ang);             // nötrden işaretli fark (derece), CCW pozitif = telefon saat yönünde = sağa
        if (TiltInvert) d = -d;
        float dz = Mathf.Max(0f, TiltDeadZone);
        if (Mathf.Abs(d) <= dz) return 0f;
        d -= Mathf.Sign(d) * dz;
        return Mathf.Clamp(d / Mathf.Max(5f, TiltMaxAngle - dz), -1f, 1f);
    }

    /// <summary>Şu anki duruşu nötr (direksiyon = 0) olarak kaydeder.</summary>
    public static void CalibrateTilt()
    {
        InitTilt();
        Vector2 a;
        if (ReadScreenAccel(out a) && a.sqrMagnitude >= 0.04f)
        {
            tiltZeroAngle = Mathf.Atan2(a.y, a.x) * Mathf.Rad2Deg;
            tiltCalibrated = true;
            tiltOrient = Screen.orientation;
        }
    }

    /// <summary>Eğim direksiyonu bırakıldığında (şema değişti / kontrol kapandı) bir sonraki okumada yeniden nötr alınır.</summary>
    public static void ResetTiltNeutral() { tiltCalibrated = false; }
}
