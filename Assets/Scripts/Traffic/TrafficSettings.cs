using UnityEngine;

/// <summary>
/// NPC trafik ayarları. Assets/Resources/Traffic/TrafficSettings.asset dosyasını Inspector'da düzenle.
/// (Dosya silinirse bu sınıftaki varsayılanlar kullanılır.)
/// Yeni araç eklemek için prefabı Assets/Resources/Traffic/Cars klasörüne at — başka bir şey gerekmez.
/// Yeni rota eklemek için sahnede TrafficRoute bileşeni kullan (menü: ServisMap/Traffic/Create Route).
/// </summary>
[CreateAssetMenu(menuName = "ServisMap/Traffic Settings", fileName = "TrafficSettings")]
public class TrafficSettings : ScriptableObject
{
    [Header("Araç sayısı (level'deki Trafik yoğunluğuna göre)")]
    public int countLow = 36;
    public int countMedium = 50;
    public int countHigh = 68;
    public int countRushHour = 90;
    [Tooltip("Mobilde araç sayısı bu çarpanla azaltılır.")]
    [Range(0.2f, 1f)] public float mobileCountFactor = 0.6f;

    [Header("Sürüş")]
    [Tooltip("Seyir hızı aralığı (km/s).")]
    public Vector2 cruiseSpeedKmh = new Vector2(32f, 50f);
    [Tooltip("Kavşakta / dönüşte hedef hız (km/s).")]
    public float turnSpeedKmh = 20f;
    public float acceleration = 3.5f;
    public float brakeDeceleration = 8f;
    [Tooltip("Yol ekseninin sağına kayma (m). Sağdan trafik.")]
    public float laneOffset = 2.2f;
    [Tooltip("Hedef nokta mesafesi = min..max (hıza göre).")]
    public Vector2 lookahead = new Vector2(6f, 14f);
    [Tooltip("Haritadaki kısa çıkmaz sokak parçaları bu uzunluktan kısaysa trafik ağından silinir (m).")]
    public float minSpurLength = 150f;

    [Header("Çarpışmadan kaçınma")]
    [Tooltip("Öndeki araçla bırakılacak boşluk (m).")]
    public float safeGap = 6.5f;
    [Tooltip("Hareketli öndeki araçla ek takip aralığı: hız (m/s) x bu süre (sn) kadar fazla mesafe.")]
    public float followHeadway = 0.6f;
    [Tooltip("Bu süre boyunca engelde kalırsa yol vermeyi dener / yeniden doğar (sn).")]
    public Vector2 stuckTimes = new Vector2(5f, 14f);

    [Header("Doğma / yeniden kullanma")]
    public float minSpawnDistanceFromPlayer = 70f;
    public float vehicleSpacing = 22f;
    [Tooltip("Oyuncudan bu kadar uzaktaki (ve görünmeyen) araçlar oyuncunun yakınına taşınır.")]
    public float recycleDistance = 600f;
    public Vector2 respawnRing = new Vector2(180f, 420f);

    [Header("Oyuncu / rota merkezli doğma (v2)")]
    [Tooltip("Oyuncunun etrafındaki halka: araçlar en az / en çok bu mesafede doğar (m).")]
    public Vector2 spawnRing = new Vector2(80f, 300f);
    [Tooltip("Oyun başında araçlar bundan yakına doğmaz (m); görünür olabilir.")]
    public float initialMinDistance = 45f;
    [Tooltip("Bu mesafeden uzakta doğan araç görünür alanda olsa bile doğabilir (m): ani belirme fark edilmez.")]
    public float popInDistance = 150f;
    [Tooltip("Oyuncudan bu kadar uzaklaşan araç havuza geri alınıp önde yeniden doğar (m).")]
    public float despawnDistance = 360f;
    [Tooltip("Oyuncunun gergisinde kalıp bu mesafeyi aşan araç geri alınır (m).")]
    public float behindDespawnDistance = 150f;
    [Tooltip("Aktif rotada oyuncunun önündeki bu kadar metrelik bölüm yoğun doldurulur (m).")]
    public float routeAheadWindow = 450f;
    [Tooltip("Durağın bu kadar yakınında ek yoğunluk (m).")]
    public float stopDensityRadius = 70f;
    public int maxRespawnsPerTick = 3;

    [Header("Performans")]
    [Tooltip("Oyuncudan bu kadar uzaktaki ve ekranda görünmeyen araçlar ucuz (kinematik, ışınsız) modda sürer.")]
    public float farDistance = 220f;

    [Header("Kavşak kuralları")]
    [Tooltip("3+ yollu kavşaklarda dönüşümlü yeşil ışık (görünmez sinyal; sahnedeki ışık modelleri durağandır).")]
    public bool useSignals = false;   // basit mod: kavşakta sinyal / bekleme yok
    public float signalGreen = 7f;
    public float signalClear = 2f;

    [Header("Sensörlü uyarlanabilir kavşak ışığı (IntersectionController)")]
    [Tooltip("Yeşil en az bu kadar sürer (sn); dolmadan bitirilmez.")]
    public float minGreen = 6f;
    [Tooltip("Çakışan kolda bekleyen varsa yeşil en çok bu kadar sürer (sn). Giriş olaylarıyla sıfırlanmaz: açlığı önler.")]
    public float maxGreen = 25f;
    [Tooltip("Gap-out: aktif yeşil koldan bu kadar sn yeni araç GİRMEZSE (ve çakışan kolda bekleyen varsa, minGreen dolduysa) yeşil biter. Her yeni giriş sayacı sıfırlar; aracın kavşağı geçme süresi değildir.")]
    public float gapOut = 4f;
    [Tooltip("Sarı süresi (sn).")]
    public float yellowTime = 3f;
    [Tooltip("Hepsi-kırmızı en az bu kadar sürer (sn); ayrıca kavşak sensörlerle boşalana dek çakışan yeşil başlamaz.")]
    public float allRedMin = 1f;
    [Tooltip("Çıkış sayılması için araç ARKASININ da geçmesi gereken kavşak kutusu yarıçapı (m). En geniş kesişen yol yarı genişliğinden (bulvar ~9.4 m) büyük olmalı.")]
    public float intersectionExtent = 10f;
    [Tooltip("Entry (fiili giriş) sensörü uzunluğu (m): kavşak merkezinden 3 m'den itibaren. Doluluğu YALNIZCA bu sensör kaydeder.")]
    public float sensorEntryLength = 7f;
    [Tooltip("Approach (yaklaşma/bekleme) sensörü uzunluğu (m): Entry bölgesinin bittiği yerden başlar. Yalnızca talep bilgisi verir, doluluk kaydetmez.")]
    public float sensorApproachLength = 46f;
    [Tooltip("Çıkış sensörü uzunluğu (m): kavşak merkezinden 6 m'den itibaren.")]
    public float sensorExitLength = 18f;
    [Tooltip("Kol başına şerit slotu (4 kollu kavşakta 4 x 2 = 8 gelen slot; her slot Approach + Entry + Exit = 24 sensör). NPC'ler tek şerit kullanır; ikinci slot boş kalır.")]
    public int sensorLanesPerApproach = 2;
    public float sensorLaneWidth = 3.2f;
    [Tooltip("Kavşakta bu kadar sn'den uzun kayıtlı kalan NPC için (teşhis) log yazılır; araç ASLA süre/mesafe ile otomatik 'çıkmış' sayılmaz.")]
    public float occupancyTimeout = 20f;
    [Tooltip("Kavşağa girmeyi seçmiş ama kutuya girmemiş hareketli araç bu kadar sn'den uzun beklerse kutu dışında sayılır (sn).")]
    public float pendingCommitTimeout = 6f;
    [Tooltip("[IntersectionSensor] logları yalnızca oyuncuya bu kadar yakın kavşaklar için (m).")]
    public float sensorLogRadius = 120f;
    [Tooltip("Her sensör teması ve araç girişi/çıkışı için ayrıntılı log (çok log üretir).")]
    public bool sensorVerboseLog = false;

    [Header("Fizik")]
    public Vector2 massRange = new Vector2(1100f, 1700f);
    [Tooltip("Çarpışmadan sonra sürücü kontrolü bu süre bırakır (sn).")]
    public float stunSeconds = 2f;

    static TrafficSettings cached;
    public static TrafficSettings Get()
    {
        if (cached != null) return cached;
        cached = Resources.Load<TrafficSettings>("Traffic/TrafficSettings");
        if (cached == null) cached = CreateInstance<TrafficSettings>();
        return cached;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cached = null; }

    public int CountFor(ServisMap.Levels.TrafficDensity d)
    {
        int n;
        switch (d)
        {
            case ServisMap.Levels.TrafficDensity.Low: n = countLow; break;
            case ServisMap.Levels.TrafficDensity.Medium: n = countMedium; break;
            case ServisMap.Levels.TrafficDensity.High: n = countHigh; break;
            default: n = countRushHour; break;
        }
        if (Application.isMobilePlatform) n = Mathf.RoundToInt(n * mobileCountFactor);
        return n;
    }
}
