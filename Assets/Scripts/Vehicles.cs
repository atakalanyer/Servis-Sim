using UnityEngine;

/// <summary>Bir aracın modelinden bağımsız tanımı: dosya yolu, açılma şartı, fizik ayarı, ışık/kabin konumları.</summary>
public class VehicleSpec
{
    public int id;
    public string name, short_, tagline;
    /// <summary>Resources içindeki model yolu (glb, glTFast ile içe aktarılmış).</summary>
    public string resource;
    /// <summary>Kaç görev tamamlanınca açılır (0 = baştan açık).</summary>
    public int unlockWins;
    /// <summary>Araç modelinin kendi iç dizaynı var mı (iç kamera)?</summary>
    public bool cabin;

    // fizik (sürüş hissi)
    public float mass = 2500f, motor = 6000f, brake = 18000f, handbrake = 9000f, maxSpeed = 70f, steer = 40f;

    /// <summary>Tekerlek bulma yöntemi: "nodes" (adında wheel geçen 4 düğüm), "tyre" (lastik malzemesi), "prefix" (adı wheel ile başlayan parçalar).</summary>
    public string wheelMode = "nodes";
    public string tyreKey = "Rubber_Tire", hubKey = "Metal_Steel_Galv", prefixKey = "wheel", excludeKey = "bracket";
    public float wheelWidth = 0.22f;

    // ışık demirleri (araç yerel uzayı, sağ taraf x>0; sol taraf aynalanır)
    public Vector3 head = new Vector3(0.7f, 0.8f, 2.7f);
    public Vector3 tail = new Vector3(0.7f, 0.9f, -2.5f);
    public Vector3 sigRear = new Vector3(0.7f, 0.7f, -2.5f);
    public Vector3 sigFront = new Vector3(0.8f, 0.7f, 2.7f);
    public Vector3 rev = new Vector3(0.4f, 0.55f, -2.5f);

    // modelin KENDİ lamba malzemeleri (glb araçlar): ışıklar bu parçaların kendisini yakar, ekstra parça eklenmez
    public string[] headKeys, tailKeys, revKeys, sideKeys, frontSigKeys;
    public float sideMinX = 1f;
    public Vector3 lensRear, lensFront, lensBrake; public Vector2 lensBrakeSize, lensRearSize, lensFrontSize;   // sinyal / fren lensi yuvaları (sağ taraf; sol aynalanır)
    public bool revIsSignal = false;   // geri vites lambası aynı zamanda sinyal yuvası
    public float rearSigY = 0f; public bool rearSigAbove = false;   // arka lambada sinyal bölgesi (yerel y eşiği)
    // plaka: arka (zorunlu) ve ön yüzey; merkez, en/boy (metre)
    public Vector3 plateRear = Vector3.zero, plateFront = Vector3.zero;
    public Vector2 plateSize = new Vector2(0.52f, 0.11f);
    /// <summary>Arka plakalığın (tampondaki çukur) yüzey normali, araç yerel uzayında (dışa/arkaya bakar). Sıfırsa plaka düz durur.</summary>
    public Vector3 plateRearNormal = Vector3.zero;

    // kabin: sürücü gözü ve direksiyon (sürücü solda: x < 0)
    public Vector3 eye = new Vector3(-0.35f, 1.4f, 1.0f);
    public float eyePitch = 3f;
    public float eyeFov = 76f;
    // stiker yerleri (araç yerel uzayı): kaput merkezi, eğimi (derece, burun aşağı), boyutu; yan kapı (sağ taraf için, sol aynalanır)
    public Vector3 hoodPos = Vector3.zero;
    public float hoodPitch = 15f, hoodSize = 0.7f;
    public Vector3 rearPos = Vector3.zero;
    public float roofY, roofFront, roofRear, frontZ;   // kaporta parçaları için çatı ve ön uç ölçüleri   // arka kapı yüzeyi (x=0)
    public Vector3 sidePos = Vector3.zero;
    public float sideSize = 0.7f;
    public const float ChaseDist = 8.5f, ChaseHeight = 3.6f;   // takip kamerası: üç araçta da aynı
    public Vector3 steerCenter = new Vector3(-0.35f, 1.2f, 1.5f);
    public float steerRadius = 0.22f;

    // aynalar: modelin kendi ayna camının konumu/boyutu/yönü (araç yerel uzayı). Yan ayna sağ taraf için verilir, sol aynalanır.
    public Vector3 mirror = new Vector3(1.1f, 1.3f, 1.7f);          // yan ayna camı merkezi
    public Vector2 mirrorSize = new Vector2(0.2f, 0.3f);            // genişlik, yükseklik
    public Vector3 mirrorNormal = new Vector3(-0.09f, 0f, -1f);     // cam yüzünün baktığı yön (sağ ayna için)
    public Vector3 mirrorIn = Vector3.zero;                         // iç dikiz aynası merkezi (sıfır = yok)
    public Vector2 mirrorInSize = new Vector2(0.25f, 0.07f);
    public Vector3 mirrorInNormal = new Vector3(0f, -0.1f, -1f);
}

/// <summary>Araç listesi. İlk araç (okul servisi) haritadaki Ata'nın aracıdır; diğerleri görev bitirdikçe açılır.</summary>
public static class Vehicles
{
    static readonly VehicleSpec[] list =
    {
        new VehicleSpec
        {
            id = 0, name = "Okul Servisi", short_ = "Servis", tagline = "Klasik sarı dolmuş. Güvenilir ve dengeli.",
            resource = "Bus/okul-servisi-beyaz_fixed", unlockWins = 0, cabin = false,
            mass = 2500f, motor = 6000f, maxSpeed = 70f, wheelMode = "nodes",
            // plakalık: arka tamponun sol-altındaki çukur (model geometrisinden ölçüldü: x -0.75..-0.085, y 0.53..0.715, taban z -3.0455)
            plateRear = new Vector3(-0.417f, 0.623f, -3.0455f), plateSize = new Vector2(0.55f, 0.117f), plateRearNormal = new Vector3(-0.0572f, 0.139f, -0.9886f)
        },
        new VehicleSpec
        {
            id = 1, name = "Ford Transit", short_ = "Transit", tagline = "Hafif ve çevik. İç kamera ile sür.",
            resource = "Cars/ford-transit-l2h2-okul-tasiti", unlockWins = 10, cabin = true,
            mass = 2300f, motor = 6200f, maxSpeed = 82f, wheelMode = "tyre", tyreKey = "Rubber_Tire", hubKey = "Metal_Steel_Galv", wheelWidth = 0.21f,
            head = new Vector3(0.78f, 0.82f, 2.77f), tail = new Vector3(0.88f, 1.12f, -2.37f), sigRear = new Vector3(0.88f, 0.86f, -2.37f),
            sigFront = new Vector3(0.9f, 0.62f, 2.72f), rev = new Vector3(0.5f, 0.6f, -2.5f),
            // plakalık: arka tamponun sol-altındaki çukur (geometriden ölçüldü: x -0.56..-0.065, y 0.57..0.69, taban z -2.348)
            plateRear = new Vector3(-0.312f, 0.63f, -2.348f), plateRearNormal = new Vector3(0.0009f, 0.1027f, -0.9947f), plateFront = new Vector3(0f, 0.5f, 2.99f), plateSize = new Vector2(0.47f, 0.100f),
            headKeys = new[] { "LightBulb_White", "Light_White", "Plastic_Clear_Rainbow" }, tailKeys = new[] { "Plastic_Red" }, revKeys = new[] { "LightBulb_White", "Light_White" },
            sideKeys = new[] { "Plastic_Clear_Rainbow" }, sideMinX = 1.1f, frontSigKeys = new[] { "Light_White_E50" }, lensRear = new Vector3(0.875f, 1.06f, -2.343f), lensRearSize = new Vector2(0.075f, 0.26f), lensBrake = new Vector3(0.90f, 1.33f, -2.368f), lensBrakeSize = new Vector2(0.11f, 0.22f), lensFront = new Vector3(0.9f, 0.62f, 2.76f), lensFrontSize = new Vector2(0.16f, 0.045f), 
            eye = new Vector3(-0.46f, 1.68f, 0.94f), eyePitch = 6f, eyeFov = 82f, hoodPos = new Vector3(0f, 1.42f, 2.3f), hoodPitch = 17f, hoodSize = 0.7f, sidePos = new Vector3(1.0f, 1.0f, -0.8f), rearPos = new Vector3(0f, 1.1f, -2.4f), roofY = 2.53f, roofFront = 0.7f, roofRear = -2.2f, frontZ = 3.0f, sideSize = 0.75f,  steerCenter = new Vector3(-0.46f, 1.36f, 1.45f), steerRadius = 0.22f,
            mirror = new Vector3(1.113f, 1.393f, 1.72f), mirrorSize = new Vector2(0.213f, 0.325f), mirrorNormal = new Vector3(-0.09f, -0.01f, -1f),
            mirrorIn = new Vector3(-0.015f, 1.893f, 1.453f), mirrorInSize = new Vector2(0.279f, 0.077f), mirrorInNormal = new Vector3(-0.22f, -0.2f, -0.95f)
        },
        new VehicleSpec
        {
            id = 2, name = "VW Crafter", short_ = "Crafter", tagline = "Güçlü motor, geniş iç mekân. İç kamera var.",
            resource = "Cars/volkswagen-crafter-okul-tasiti", unlockWins = 30, cabin = true,
            mass = 2600f, motor = 6800f, maxSpeed = 78f, wheelMode = "prefix", prefixKey = "wheel", excludeKey = "bracket", wheelWidth = 0.22f,
            head = new Vector3(0.55f, 0.72f, 2.7f), tail = new Vector3(0.62f, 0.95f, -2.65f), sigRear = new Vector3(0.66f, 0.64f, -2.65f),
            sigFront = new Vector3(0.68f, 0.62f, 2.72f), rev = new Vector3(0.35f, 0.5f, -2.66f),
            // plakalık: arka tamponun sol-altındaki çukur (geometriden ölçüldü: x -0.475..-0.088, y 0.392..0.49, taban z -2.635)
            plateRear = new Vector3(-0.281f, 0.441f, -2.635f), plateRearNormal = new Vector3(-0.0794f, 0.2329f, -0.9693f), plateFront = new Vector3(0f, 0.46f, 2.818f), plateSize = new Vector2(0.37f, 0.079f),
            headKeys = new[] { "glow_white", "diodShape" }, tailKeys = new[] { "Rearlams_red", "glow_red" }, revKeys = new[] { "Rearlams_white", "whiteGlassShape" },
            sideKeys = new[] { "e_headlight_orange" }, sideMinX = 0.6f, frontSigKeys = new[] { "diodShape" }, lensRear = new Vector3(0.653f, 0.755f, -2.598f), lensRearSize = new Vector2(0.07f, 0.19f), lensBrake = new Vector3(0.66f, 0.47f, -2.652f), lensBrakeSize = new Vector2(0.08f, 0.2f), lensFront = new Vector3(0.68f, 0.62f, 2.76f), lensFrontSize = new Vector2(0.16f, 0.045f),
            eye = new Vector3(-0.34f, 1.34f, 1.14f), eyePitch = 4f, eyeFov = 80f, hoodPos = new Vector3(0f, 1.06f, 2.3f), hoodPitch = 19f, hoodSize = 0.62f, sidePos = new Vector3(0.775f, 0.82f, -0.7f), rearPos = new Vector3(0f, 1.1f, -2.65f), roofY = 2.0f, roofFront = 0.9f, roofRear = -2.45f, frontZ = 2.8f, steerCenter = new Vector3(-0.335f, 1.08f, 1.55f), steerRadius = 0.2f,
            mirror = new Vector3(0.83f, 1.107f, 1.69f), mirrorSize = new Vector2(0.175f, 0.226f), mirrorNormal = new Vector3(-0.43f, 0f, -0.9f),
            mirrorIn = new Vector3(0f, 1.415f, 1.692f), mirrorInSize = new Vector2(0.2f, 0.06f), mirrorInNormal = new Vector3(0.02f, -0.14f, -0.99f)
        }
    };

    public static int Count { get { return list.Length; } }

    public static VehicleSpec Get(int id) { return list[Mathf.Clamp(id, 0, list.Length - 1)]; }

    public const string DevUnlockKey = "servis_dev_unlock";

    /// <summary>Sadece Unity Editor'de: Tools > Servis Test menüsüyle tüm araçlar denemek için açılır (yapılandırılmış oyunda etkisizdir).</summary>
    static bool DevUnlock { get { return Application.isEditor && PlayerPrefs.GetInt(DevUnlockKey, 0) == 1; } }

    public static bool Unlocked(int id) { return DevUnlock || GameData.WonCount() >= Get(id).unlockWins; }

    public static int Selected
    {
        get { int v = Mathf.Clamp(GameData.D.vehicle, 0, Count - 1); return Unlocked(v) ? v : 0; }
        set { GameData.D.vehicle = Mathf.Clamp(value, 0, Count - 1); GameData.Save(); }
    }

    /// <summary>Resources'ta modeli var mı (içe aktarılmış mı)?</summary>
    public static bool HasModel(int id)
    {
        if (id == 0) return true;   // ilk araç sahnedeki servistir
        return Resources.Load<GameObject>(Get(id).resource) != null;
    }

    public static string UnlockText(int id)
    {
        var v = Get(id);
        if (Unlocked(id)) return "AÇIK";
        return v.unlockWins + " görev tamamla (" + Mathf.Min(GameData.WonCount(), v.unlockWins) + "/" + v.unlockWins + ")";
    }
}

/// <summary>Sahnede duran araca hangi tanımın bağlı olduğunu söyler (ışık, kamera ve kabin buna bakar).</summary>
public class VehicleInfo : MonoBehaviour
{
    public int id;
    public bool factoryMade;
    public VehicleSpec Spec { get { return Vehicles.Get(id); } }
}
