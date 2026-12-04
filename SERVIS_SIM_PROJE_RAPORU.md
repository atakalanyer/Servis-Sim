<p align="center" data-size="26"><b>FATİH SULTAN MEHMET VAKIF ÜNİVERSİTESİ</b></p>
<p align="center" data-size="22"><b>(FSMVÜ)</b></p>
<p align="center" data-size="14"> </p>
<p align="center" data-size="20">OYUN PROGRAMLAMA DERSİ</p>
<p align="center" data-size="14"> </p>
<p align="center" data-size="40"><b>SERVİS SİM</b></p>
<p align="center" data-size="22">Proje Raporu</p>
<p align="center" data-size="14"> </p>
<p align="center" data-size="20"><b>Öğretim Elemanı:</b> Muhammet Emin Aydınalp</p>
<p align="center" data-size="20"><b>Teslim Tarihi:</b> 07.12.2026</p>
<p align="center" data-size="14"> </p>
<p align="center" data-size="20"><b>Proje Ekibi</b></p>

| Ad Soyad | Öğrenci Numarası | Görev |
|---|---|---|
| Ata KALANYER | 2540791003 | Proje Yöneticisi, Araç Modelleme ve Sürüş Fiziği |
| Salih DİNÇ | 2540791021 | Harita ve Sahne Tasarımı |
| Enes Bacağıkırık | 2540791011 | Ses ve Müzik |
| Ömer Faruk Gurur | 2540791027 | UI/UX Tasarımı |

<div style="page-break-after: always;"></div>

## 1. Kapak ve Ekip Bilgileri

### 1.1. Proje Künyesi

| Alan | Bilgi |
|---|---|
| Oyun adı | Servis Sim (oyunun menü ekranında "SERVİS SİMÜLATÖR" başlığıyla görünür) |
| Üniversite | Fatih Sultan Mehmet Vakıf Üniversitesi (FSMVÜ) |
| Ders | Oyun Programlama |
| Öğretim elemanı | Muhammet Emin Aydınalp |
| Teslim tarihi | 07.12.2026 |
| Oyun motoru | Unity 6 (6000.6.10f1) |
| Programlama dili | C# |
| Kaynak kod deposu | Git (GitHub uzak deposu: `https://github.com/atakalanyer/Servis-Sim.git`) |

### 1.2. Grup Üyeleri ve Görevleri

| Ad Soyad | Öğrenci Numarası | Görev |
|---|---|---|
| Ata KALANYER | 2540791003 | Proje Yöneticisi, Araç Modelleme ve Sürüş Fiziği |
| Salih DİNÇ | 2540791021 | Harita ve Sahne Tasarımı |
| Enes Bacağıkırık | 2540791011 | Ses ve Müzik |
| Ömer Faruk Gurur | 2540791027 | UI/UX Tasarımı |

Bu görev dağılımı, oyunun "Hakkında" ekranında da yer almaktadır (`Assets/Scripts/MenuUI.Misc.cs`, `Team` dizisi, satır 10–16). Bireysel katkıların ayrıntıları ve doğrulama noktaları Bölüm 7'de verilmiştir.

---

## 2. Oyun Fikri ve Amacı

### 2.1. Oyunun Türü

Servis Sim, **üç boyutlu, arcade tarzında bir servis aracı sürüş simülasyonudur**. Oyun, "sürüş simülasyonu" ile "görev tabanlı yolcu taşımacılığı" türlerini birleştirir.

### 2.2. Konu ve Tema

Oyunun teması **servis şoförlüğüdür**. Oyuncu bir okul servisini veya personel servisini kullanır; durakları sırayla ziyaret ederek yolcuları alır ve hedefe bırakır. Bu sırada şehir trafiğini, yol engellerini, yakıtı ve süreyi yönetmek zorundadır.

Görev türleri `Assets/ServisMap/Runtime/Levels/LevelEnums.cs` dosyasında tanımlıdır:

| Görev türü | Açıklama |
|---|---|
| Okul Servisi (`SchoolService`) | Öğrencileri evden okula ya da okuldan eve götürmek |
| Personel Servisi (`StaffService`) | Personeli evden işe ya da işten eve götürmek |
| Organizasyon (`Organization`) | Misafirleri bir etkinliğe götürmek (her 10. görev). Etkinlik türleri: maç, konser, düğün, kongre, fuar |

Her görev **gidiş** (evlerden hedefe) veya **dönüş** (hedeften evlere) yönündedir (`TripDirection`).

### 2.3. Oyuncunun Rolü ve Hedefi

- **Rol:** Servis şoförü.
- **Görev Modunda hedef:** Süre, yakıt ve araç sağlığı bitmeden yolcuları alıp bırakmak ve varış noktasına ulaşmaktır. Başarı; puan, kombo ve 1–3 yıldız ile ödüllendirilir.
- **Serbest Modda hedef:** Süre, yakıt ve hasar baskısı olmadan şehri keşfetmektir. İsteğe bağlı olarak yolcu görevleri sürekli üretilir.

### 2.4. Hedeflenen Oynanış Deneyimi

Oyun, gerçekçi bir sürüş simülatöründen çok **erişilebilir ve rahat bir deneyim** hedefler. Bu durum kodda şu unsurlarla görülür: el freni ve servis freni yardımları, anti-roll mekanizması, aracı yola geri koyma (R), durakta kesin durma yerine yavaşlamanın yeterli olması ve devrilme/düşme durumunda otomatik kurtarma. Menüde garaj (boya, jant, neon, çıkartma), günlük ödül, başarımlar, istatistikler ve rekorlar bulunur. Oyunda hem klavye/gamepad hem de dokunmatik ekran kontrolleri vardır (`TouchControls.cs`, `UIDrive.cs`).

### 2.5. Serbest Mod ve Görev Modu'na Kısa Giriş

| Özellik | Görev Modu | Serbest Mod |
|---|---|---|
| Sahne | `City` (`Assets/ServisMap/Scenes/City.unity`) | `SampleScene` (`Assets/Scenes/SampleScene.unity`) |
| Bölüm yapısı | 100 görev (`Level_001` … `Level_100`) | Bölüm yok |
| Süre sınırı | Var (ör. 1. görev: 7:20) | Yok |
| Yakıt | Var | Yok |
| Hasar / can | Var | Hasar uygulanmaz |
| NPC trafiği ve kavşaklar | Var | Yok |
| Kazanma / kaybetme | Var | Yok; oyuncu "Bitir" ile sonlandırır |
| Yolcu görevleri | Rotaya bağlı duraklar | İsteğe bağlı, rastgele çift durak |

Kaynak: `GameManager.cs` (satır 4–9, 270–284), `SceneLoader.cs` (satır 261), `Session.cs`.

---

## 3. Oyun Mekanikleri ve Akışı

### 3.1. Oyuncu Kontrolleri

Sürüş girdisi `CarController.ReadInput()` içinde, diğer işlevlerin girdisi `UIManager.Update()` içinde okunur.

| Tuş | İşlev |
|---|---|
| W, A, S, D | Sürüş (gaz, direksiyon, fren/geri) |
| C | Kamera değiştirme |
| Q | Sol sinyal |
| E | Sağ sinyal |
| X | Dörtlü flaşör |
| L | Farlar |
| H | Korna |
| T | Radyo |
| M | Harita |
| R | Aracı yola geri koyma |

Kodda bulunan ek girdiler:

| Girdi | İşlev | Kaynak |
|---|---|---|
| Yön tuşları | W, A, S, D ile aynı sürüş girdisi | `CarController.cs` satır 234–237 |
| Boşluk | El freni | `CarController.cs` satır 238 |
| Y | Radyoda sonraki istasyon | `UIManager.cs` satır 588 |
| 1–6 | Kamera modunu doğrudan seçme | `UIManager.cs` satır 589–594 |
| Esc, P | Duraklatma | `UIManager.cs` satır 577 |
| Tab | Fotoğraf modu (HUD gizleme; dokunmatik olmayan cihazda) | `UIManager.cs` satır 596 |
| Gamepad | Sağ tetik gaz, sol tetik fren/geri, sol çubuk direksiyon, South el freni, North korna | `CarController.cs` satır 242–253 |
| Ekran düğmeleri | Dokunmatik gaz, fren, el freni, direksiyon, korna | `UIDrive.cs`, `TouchControls.cs` |

T tuşu, güncel kodda radyo panelini açar veya kapatır (`UIManager.OpenRadio`, satır 587); sonraki istasyona geçiş Y tuşuyla yapılır. `CarRadio.cs` sınıf açıklamasındaki "T: sonraki istasyon" ifadesi güncel değildir; bu raporda kodun gerçek davranışı esas alınmıştır.

### 3.2. Araç Fiziği ve Sürüş

Sürüş, Unity'nin **WheelCollider** tabanlı araç fiziğiyle gerçekleştirilmiştir. Sorumlu sınıf `Assets/CarController.cs` dosyasındaki `CarController` sınıfıdır (`[RequireComponent(typeof(Rigidbody))]`). Araç gövdesi bir `Rigidbody`, dört tekerlek ise `WheelCollider` ile temsil edilir. Başlıca özellikler:

1. **Arkadan çekiş:** Motor torku yalnızca arka tekerleklere uygulanır (`ApplyMotor`). Ön tekerlekler direksiyon ve fren için kullanılır.
2. **Hıza bağlı direksiyon sınırı:** Yüksek hızda tekerleğin dönebileceği açı, bir `AnimationCurve` ile azaltılır (`steerLimitBySpeed`).
3. **Ackermann geometrisi:** Viraj içindeki tekerlek, dıştakinden daha fazla döner (`useAckermann`, `ApplySteering`).
4. **Yumuşatılmış direksiyon girdisi:** Çevirme, merkeze dönme ve karşı direksiyon farklı hızlarda uygulanır.
5. **Anti-roll bar:** Virajda yalpalamayı ve devrilmeyi azaltır (`ApplyAntiRoll`).
6. **Alçaltılmış ağırlık merkezi:** `centerOfMassOffset = (0, -0.6, 0)`.
7. **Yere bastırma kuvveti:** Hızla orantılı olarak yüksek hızda kararlılık sağlar.
8. **El freni ve servis freni yardımı:** Tekerlek freni tek başına yetmediğinde, yatay hıza ters yönde yavaşlama kuvveti eklenir.
9. **Hasarın etkisi:** `UIDrive.PowerScale` (0,55–1,00) motor torkunu çarpar; sağlık düştükçe araç güç kaybeder.
10. **Garaj seviyeleri:** Motor, fren ve lastik seviyeleri orijinal değerlere çarpan olarak uygulanır (`ApplyUpgrades`).
11. **Güvenlik önlemleri:** NaN veya sonsuz hız saptanırsa hız sıfırlanır; `GameManager.WatchCar` devrilen veya haritadan düşen aracı yola geri alır.

Ackermann geometrisinin kod karşılığı (`Assets/CarController.cs`, satır 358–376):

```csharp
if (useAckermann && wheelBase > 0.01f && Mathf.Abs(steerAngle) > 0.01f)
{
    float radius = wheelBase / Mathf.Tan(Mathf.Abs(steerAngle) * Mathf.Deg2Rad); // dönüş yarıçapı
    float half = trackWidth * 0.5f;

    float inner = Mathf.Atan(wheelBase / Mathf.Max(radius - half, 0.01f)) * Mathf.Rad2Deg;
    float outer = Mathf.Atan(wheelBase / (radius + half)) * Mathf.Rad2Deg;

    if (steerAngle > 0f) // sağa dönüş: sağ teker iç
    {
        rightAngle = inner;
        leftAngle = outer;
    }
    else                 // sola dönüş: sol teker iç
    {
        leftAngle = -inner;
        rightAngle = -outer;
    }
}
```

Garaj seviyelerinin sürüşe etkisi (`CarController.cs`, satır 115–118):

```csharp
int m = GameData.D.tuneMotor, b = GameData.D.tuneBrake, t = GameData.D.tuneTire;
motorTorque = baseMotor * (1f + 0.12f * m);
maxSpeedKmh = baseMaxSpeed * (1f + 0.05f * m);
brakeTorque = baseBrake * (1f + 0.2f * b);
```

**Araç kurulumu.** `VehicleFactory`, bir `.glb` modelinden sürülebilir araç kurar: `Rigidbody`, gövde `Collider`'ı, dört `WheelCollider`, `CarController` ve ses bileşenleri eklenir. Tekerlekler modelden düğüm adına, lastik malzemesine veya "wheel" önekine göre bulunur. Her aracın kütle, motor gücü ve azami hız gibi sürüş değerleri `VehicleSpec` sınıfında tanımlanmıştır. Projede üç araç vardır: Okul Servisi (baştan açık), Kestro Tarvo (10 görev kazanınca) ve Halden Voyo (30 görev kazanınca) (`Vehicles.cs`).

### 3.3. Kamera Sistemi

C tuşu kamerayı sırayla değiştirir (`UIManager.CycleCamera`). Toplam altı kamera modu vardır (`MapRuntime.CamNames`): Takip, Uzak, Yüksek, Kaput, Kabin ve Sinematik. Seçim `GameData.D.camMode` içinde saklanır. Kabin kamerası yalnızca iç mekânı olan araçlarda kullanılabilir; olmayan araçta C tuşu bu modu atlar. Hız arttıkça görüş açısı (FOV) hafifçe genişler. Kabin kamerasında yan aynalar ve iç dikiz aynası ek kameralarla çizilir (`SideMirrors.cs`).

### 3.4. Sinyaller, Dörtlü Flaşör, Farlar ve Korna

**Sinyaller ve dörtlü flaşör.** Q sol, E sağ sinyali açıp kapatır; X dörtlü flaşörü açıp kapatır. Üç durum tek bir `Signal` değişkeniyle tutulur (-1 sol, 1 sağ, 2 dörtlü) (`VehicleLights.cs`, satır 528–539):

```csharp
public void ToggleSignal(bool left)
{
    int want = left ? -1 : 1;
    Signal = Signal == want ? 0 : want;
    StartSignal();
}

public void ToggleHazard()
{
    Signal = Signal == 2 ? 0 : 2;
    StartSignal();
}
```

Ekrandaki sinyal ve flaşör simgeleri, lambaların gerçek durumunu okuyarak yanıp söner (`UIManager.cs`, satır 702–709).

**Farlar.** L tuşu üç durum arasında döner: kapalı, kısa, uzun (`CycleHeadlights`). Oyuncu elle müdahale etmediği sürece, gün zamanı akşam veya gece ise kısa farlar otomatik açılır (`AutoForTime`).

**Korna.** H tuşu girdisi `CarController.hornPressed` üzerinden gelir; `HornPlayer` seçili korna sesini çalar. Seçili korna "Klasik" ise aracın kendi sesi, aksi hâlde `Assets/Resources/Horns` altındaki klip çalınır. Projede yedi ek korna sesi bulunur. Çalma, kısa süreli sönümle (80 ms) kesilir ve art arda basışlar birbirini kesmez.

### 3.5. Radyo ve Harita

**Radyo.** `CarRadio`, sekiz istasyonlu bir araç radyosu sunar. Şarkılar ses dosyasından okunmaz, **kodla üretilir**: `MusicSynth` sınıfı lo-fi, Anadolu (Hicaz makamı, 9/8), pop, rock ve bossa nova türlerinde parçaları arka plan iş parçacığında sentezler. İstasyon değişirken parazit sesi çalınır; kabin kamerasında ses net, dışarıdan bakıldığında alçak geçiren filtreyle boğuk duyulur.

**Harita.** İki harita vardır: ekranın köşesindeki yuvarlak **minimap** (servis, duraklar ve yakıt istasyonları) ve M tuşuyla açılan **büyük harita**. Büyük harita açıldığında oyun duraklatılır (`UIManager.OpenMap`). Harita dokusu, çalışma anında üretilen yol ağından çizilir (`RoadGraph.cs`: 5 metrelik ızgarada yukarıdan aşağı ışın atılarak yol yüzeyleri bulunur).

### 3.6. Aracı Sıfırlama ve Otomatik Kurtarma

R tuşu `GameManager.RequestRecover()` metodunu çağırır; araç `MapRuntime.RecoverCar()` ile yola yerleştirilir. **Görev Modunda 25 puan düşülür**, Serbest Modda ceza yoktur. Ayrıca `WatchCar` şu durumlarda aracı otomatik kurtarır: araç 3,5 saniyeden uzun süre devrik ve 6 km/sa altındaysa, haritanın altına düşerse veya fizik değerleri bozulursa (NaN/sonsuz).

### 3.7. Yapay Zekâ Trafiği ve Kavşaklar

NPC trafiği `Assets/Scripts/Traffic/` klasöründeki yedi dosyayla kurulmuştur. **Trafik yalnızca Görev Modu'nda (City sahnesi) çalışır**; Serbest Mod'da NPC trafiği ve kavşak denetimi yoktur.

| Dosya | Sorumluluk |
|---|---|
| `TrafficSystem.cs` | Yönetici: yol ağını kurar, araçları oyuncunun çevresinde doğurur, uzak veya sıkışmış araçları yeniden konumlandırır |
| `TrafficGraph.cs` | Level rotalarından ve elle çizilen rotalardan yol ağını (graf) oluşturur; kesişen kenarlar bölünerek kavşaklar kendiliğinden oluşur |
| `TrafficVehicle.cs` | Tek bir NPC aracın sürücü davranışı |
| `IntersectionController.cs` | Her kavşağın kendi sensörlü (uyarlanabilir) ışık denetleyicisi |
| `IntersectionSensor.cs` | Kavşak kolundaki yaklaşma, giriş ve çıkış algılayıcıları |
| `TrafficRoute.cs` | Elle çizilen ek rota bileşeni |
| `TrafficSettings.cs` | Ayar `ScriptableObject`'i (`Resources/Traffic/TrafficSettings.asset`) |

**NPC araç davranışı.** NPC araç bir `Rigidbody` ve `Collider` üzerinde çalışır; hız ve dönüş doğrudan `Rigidbody`'ye yazılır (`WheelCollider` kullanılmaz). Sınıf açıklamasına göre davranışlar şunlardır:

- **Yol takibi:** Graf kenarında, yol ekseninin sağındaki şeritte hedef noktayı izler.
- **Çarpışmadan kaçınma:** Önüne `BoxCast` atar; öndeki araç, oyuncu veya barikat varsa hızını keser ve durur.
- **Kilitlenme çözümü:** Karşılıklı bekleyen araçlardan biri yol verir; uzun süre sıkışan araç yeniden doğurulur.
- **Çarpışma sonrası:** Sert çarpışmada sürücü kontrolü bırakır, ardından en yakın yola döner.
- **Performans:** Oyuncudan uzak (varsayılan 220 m) ve görünmeyen araçlar kinematik "uzak mod"da çalışır; yaklaşınca fiziğe döner.

Önden engel algılamanın kod karşılığı (`TrafficVehicle.AvoidanceSpeed`, satır 609–621):

```csharp
float look = Mathf.Clamp(speed * 2f + st.safeGap + 6f, 12f, 45f);
...
Vector3 centerW = rb.position + rb.rotation * boxCenterLocal;
Quaternion rot = Quaternion.LookRotation(new Vector3(fwd.x, 0f, fwd.z), Vector3.up);
Vector3 origin = centerW + rot * Vector3.forward * (halfL + 0.15f);
Vector3 half = new Vector3(halfW * 0.9f, sizeY * 0.35f, 0.1f);
int n = Physics.BoxCastNonAlloc(origin, half, rot * Vector3.forward, castHits, rot, look, ~0, QueryTriggerInteraction.Ignore);
```

**Trafik yoğunluğu.** Her görevin `traffic` alanı (Low, Medium, High, RushHour), `TrafficSettings.asset` içindeki araç sayısına çevrilir: sırasıyla 36, 50, 68 ve 90 araç. Mobil cihazlarda bu sayı 0,6 çarpanıyla azaltılır (`mobileCountFactor`).

**Kavşaklar.** Üç veya daha fazla komşusu olan her düğüm bir kavşaktır (`TrafficSystem.BuildLights`). Her kavşağın kendi denetleyicisi vardır; ortak zamanlayıcı yoktur. `IntersectionController` bir **sensörlü (actuated) trafik ışığı** mantığıyla çalışır:

- Faz dizisi: Yeşil, Sarı, Hepsi Kırmızı, ardından karşı eksen yeşil.
- Her kolda üç sensör bölgesi vardır: *Approach* (talep), *Entry* (giriş kaydı), *Exit* (çıkış kaydı).
- Yeşil, `minGreen` (6 sn) dolmadan bitmez. Karşı kolda araç bekliyorsa ve son girişten beri `gapOut` (4 sn) boyunca araç girmediyse yeşil biter. `maxGreen` (25 sn) dolunca yeşil zorla bitirilir; böylece sürekli gelen trafik karşı yönü bekletemez.
- Karşı eksene yeşil verilmeden önce kavşakta kayıtlı araç kalmamalıdır; oyuncu da doluluk sayılır.

Süre değerleri `TrafficSettings.cs` varsayılanlarıdır. Yeşil fazının sonlanma kararı (`IntersectionController.Tick`, satır 380–391):

```csharp
case Ph.Green:
    greenT += dt; sinceEntry += dt;
    if (greenT >= st.minGreen)
    {
        int other = 1 - group;
        if (Demand(other) > 0)                                  // çakışan kolda bekleyen yok → yeşil değişmez
        {
            if (greenT >= st.maxGreen) EndGreen("max-green (...)");
            else if (sinceEntry >= st.gapOut) EndGreen("gap-out (...)");
        }
    }
    break;
```

Trafik klasöründeki `README.md` dosyasında "basit kavşak modu" (sinyallerin kapalı olduğu) bir sürüm notu yer alır; güncel kod ise `TrafficSystem.LightsEnabled = true` ile her görev başında sensörlü denetleyicileri kurmaktadır. Rapor güncel kodu esas almıştır. Sahnedeki ışık modellerinin sinyal durumunu görsel olarak gösterip göstermediği ayrıca doğrulanmamıştır.

### 3.8. Oyun Akışı, Sahneler ve Bölümler

Oyun menüsü **çalışma anında kodla üretilir** (`UIBootstrap.cs`). Menü, Serbest Mod haritasında (`SampleScene`) açılır. "Oyna" ile başlayan geçiş `SceneLoader.RunGame()` içinde şu sırayla yürür (`SceneLoader.cs`, satır 203–269):

1. Yükleme ekranı açılır, menü kaldırılır.
2. Seçilen moda göre sahne yüklenir (Görev: `City`, Serbest: `SampleScene`); sahne zaten yüklüyse yeniden yüklenmez.
3. Araç kurulur, başlangıç noktasına konur ve günün saati ayarlanır.
4. Görev Modu ise rota planı üretilir (`RouteBuilder.BuildMission`).
5. `GameManager` ve `UIManager` oluşturulur.
6. Görev Modu ise `TrafficSystem.Begin(level)` ile NPC trafiği başlatılır.
7. Geri sayımın ardından `GameManager.BeginPlay()` oyunu başlatır.

Görev haritası yüklenemezse veya görev verisi bulunamazsa `Abort` ile menüye hata mesajıyla dönülür. `GameManager` durumları: `Ready`, `Playing`, `Paused`, `Ended`.

**Görev Modu.** 100 görev vardır (`GameConfig.Levels = 100`). Her görev; durak listesi, yolcu sayısı, süre sınırı, trafik yoğunluğu, hava durumu (açık, yağmur, sağanak), günün saati (sabah, öğle, akşam, gece), zorluk ve yol engelleri içerir (`LevelData`).

- Duraklar sırayla açılır. Gidişte yolcu alınır ve varışta bırakılır; dönüşte yolcular araçta başlar ve duraklarda iner (`GameManager.SpawnMission`).
- Durakta işlem için hız 14 km/sa altına inmelidir; ilerleme çubuğu dolunca yolcu biner veya iner (`ServiceStop.Update`).
- **Yol engelleri** (`MissionObstacle`): çukur, tümsek, barikat, kasis, yol çalışması, kaygan zemin. Engeller görev ilerledikçe açılır (çukur 1. görevden, tümsek 4., barikat 8., kasis 12., yol çalışması 18., kaygan zemin 30. görevden itibaren).
- **Yakıt istasyonları** (`FuelStation`): servis yavaşça girerse depo dolar.
- **Altın paralar** (`Collectibles`): yol üzerinde toplanır ve puan verir.

**Serbest Mod.** Süre, yakıt ve hasar uygulanmaz. Ayarlardan açıksa iki duraktan oluşan yolcu görevleri sürekli üretilir; bir görev bittikten 2,5 saniye sonra yenisi gelir (`SpawnFreePair`). "Bitir" ile sürüş sonlandırılır. Kurulum penceresinde gün saati (gündüz, akşam, gece) ve yolcu görevleri seçeneği bulunur (Şekil 2).

**Menü.** Ana menüden görevler, başarımlar, istatistikler, rekorlar, yardım ve hakkında ekranlarına ulaşılır; ayrıca garaj, ayarlar ve kontroller ekranları vardır (`MenuUI`, altı `partial` dosya). Oyun verisi `PlayerPrefs` içinde JSON olarak saklanır (`GameData.Save`, anahtar `ServisSim_Save_v2`).

### 3.9. Kazanma ve Kaybetme Koşulları

`GameManager.Update` içinde, Görev Modu'nda üç **kaybetme** koşulu vardır (satır 270–284):

| Koşul | Mesaj |
|---|---|
| Süre bitti (`timeLeft <= 0`) | "Süre doldu!" |
| Yakıt bitti (`fuel <= 0`) | "Yakıt bitti!" |
| Sağlık bitti (`health <= 0`) | "Servis çok hasar aldı!" |

```csharp
if (IsFree) return;

if (timeLeft <= 0f)
{
    timeLeft = 0f;
    End(false, "Süre doldu!");
}
else if (fuel <= 0f)
{
    End(false, "Yakıt bitti!");
}
else if (health <= 0f)
{
    End(false, "Servis çok hasar aldı!");
}
```

**Kazanma** koşulları: rota görevlerinde varış durağına ulaşmak (`MissionArrived`: "Varış noktasına ulaştın!"); rota görevi olmayan planlarda tüm yolcuların bırakılması (`CompleteLevel`: "Tüm yolcular hedefe ulaştı!"). Sonuç `GameData.RegisterRun(...)` ile kaydedilir ve sonuç ekranı gösterilir.

### 3.10. Puan, Kombo, Yakıt, Can ve Yıldız Sistemi

Bu sistemler `GameManager.cs` içinde uygulanmıştır:

| Sistem | Kural | Kaynak |
|---|---|---|
| Yolcu bindirme | Her yolcu için +10 puan | `PassengerPickedUp`, satır 351–359 |
| Yolcu indirme | `50 + 15 × (min(kombo, 10) − 1)` puan | `PassengerDropped`, satır 373–374 |
| Kombo | Her indirmede artar; süre penceresi 22 sn; hasar alınınca veya süre dolunca sıfırlanır | satır 28, 236–240, 420 |
| Hasar | Yalnızca Görev Modu: `health` azalır, puan `hasar × 100` kadar düşer, kombo sıfırlanır | `TakeDamage`, satır 410–422 |
| Çarpışma hasarı | Bağıl hız ≥ 4 m/sn ve yatay olmayan temasta; hasar `Clamp((v − 3) × 0,018; 0,01; 0,25)`; 0,6 sn bekleme süresi | `VehicleCollisionReporter`, satır 496–510 |
| Yakıt tüketimi | `(0,0022 + hız × 0,00006) × fuelDrain × dt`; görev süresine ve zorluğa göre ölçeklenir | `Update` satır 254, `Awake` satır 92 |
| Aracı sıfırlama cezası | −25 puan (yalnızca Görev Modu) | `RequestRecover` |
| Görev sonu bonusu | Kazanılırsa `kalanSüre × 2 + sağlık × 100` puan eklenir | `End`, satır 453 |
| Yıldız | 1 yıldız: görevi kazanmak. 2 yıldız: kalan süre > %20 ve sağlık > %50. 3 yıldız: kalan süre > %35 ve sağlık > %75 | `CalcStars`, satır 436–444 |

Serbest Modda süre, yakıt ve can sistemi çalışmaz (`TakeDamage` içinde `if (IsFree) return;`); yalnızca puan, yolcu ve altın sayaçları işler.

---

## 4. Teknik Geliştirme

### 4.1. Kullanılan Teknolojiler

| Öğe | Bilgi | Kaynak |
|---|---|---|
| Unity sürümü | **6000.6.10f1** (revizyon `40e81493c67d`) | `ProjectSettings/ProjectVersion.txt` |
| Programlama dili | C# | `Assets/**/*.cs` |
| Grafik hattı | Universal Render Pipeline (URP) 17.6.0 | `Packages/manifest.json` |
| Girdi sistemi | Unity Input System 1.20.0 | `manifest.json`, `CarController.cs` |
| Arayüz | uGUI 2.6.0 ve TextMesh Pro; arayüz kodla üretilir | `UIKit.cs`, `UIManager.cs` |
| 3B model aktarımı | glTFast 6.21.0 (`.glb` araç modelleri) | `manifest.json` |
| Sürüm kontrolü | Git | `.git` |
| Geliştirme ortamı | `.vsconfig` ve `Servis-Sim.slnx` dosyaları Visual Studio uyumlu çözüm yapısını gösterir | proje kökü |

Projede `Assets/Scripts` altında 61 C# dosyası (yaklaşık 18.800 satır) ve `Assets/Editor` ile `Assets/ServisMap` altında yaklaşık 3.550 satır editör ve harita kodu bulunur.

### 4.2. Proje Yapısı

| Klasör | İçerik |
|---|---|
| `Assets/Scripts/` | Oyun mantığı, arayüz, araç ve ses kodları |
| `Assets/Scripts/Traffic/` | NPC trafik ve kavşak sistemi |
| `Assets/ServisMap/` | Harita verisi, 100 görev varlığı, harita çalışma zamanı kodu ve editör araçları |
| `Assets/Scenes/`, `Assets/ServisMap/Scenes/` | `MainMenu`, `SampleScene` ve `City` sahneleri |
| `Assets/Resources/` | Araç modelleri, korna sesleri, trafik araçları ve ayarı |
| `Assets/Editor/` | Kurulum ve test araçları |

Build Settings'te etkin sahneler `SampleScene` ve `City`'dir. `MainMenu.unity` dosyası projede vardır ancak derleme listesinde yer almaz; menü çalışma anında `UIBootstrap` ile üretilir.

### 4.3. Temel C# Scriptleri ve Sorumlulukları

| Sınıf | Sorumluluk |
|---|---|
| `CarController` | `WheelCollider` tabanlı sürüş, direksiyon, fren, anti-roll, garaj seviyeleri |
| `GameManager` | Süre, puan, kombo, yolcu, yakıt, can; bitiş koşulları; devrilme ve düşme kurtarma |
| `MapRuntime` | Haritadaki araç, kameralar, gün zamanı, hava durumu, aracı yerleştirme ve kurtarma |
| `SceneLoader`, `Session`, `SceneRouter` | Sahne seçimi ve yükleme akışı |
| `Vehicles`, `VehicleSpec`, `VehicleFactory` | Araç tanımları ve `.glb` modelinden sürülebilir araç kurulumu |
| `VehicleLights` | Far, stop, geri vites, sinyal, flaşör |
| `VehicleColorApplier`, `Garage` | Boya, jant, cam filmi, neon, çıkartma, performans seviyeleri |
| `HornPlayer`, `HornSynth`, `VehicleSound` | Korna ve motor sesleri |
| `CarRadio`, `MusicSynth`, `UIAudio` | Kodla üretilen müzik, radyo ve arayüz sesleri |
| `ServiceStop`, `FuelStation`, `Collectibles`, `MissionObstacle` | Durak, yakıt, altın ve yol engelleri |
| `RoadGraph`, `RouteBuilder`, `MinimapView` | Yol ağı çıkarımı, rota ve durak planı, minimap |
| `TrafficSystem`, `TrafficVehicle`, `IntersectionController` vb. | NPC trafiği ve kavşaklar |
| `WorldStreamer` | Uzak nesneleri kapatıp yakınları açan akış sistemi; grafik seviyesine göre profiller |
| `GameData` | Kayıt verisi, kalite seviyesi, `RegisterRun` |
| `UIManager`, `UIKit`, `UIWidgets`, `MenuUI` | Oyun içi arayüz ve ana menü ekranları |
| `TouchControls`, `UIDrive`, `UIInput` | Dokunmatik ve ekran kontrolleri, klavye girdisi soyutlaması |

### 4.4. Önemli Sistemlerin Çalışma Mantığı

- **Başlatma:** `UIBootstrap`, `RuntimeInitializeOnLoadMethod` ile arayüzü sahneye nesne eklemeden başlatır.
- **Yol ağı çıkarımı:** `RoadGraph` yolları önceden tanımlı veri olmadan, haritayı 5 m'lik ızgarada ışınlarla tarayarak bulur. Duraklar ve minimap bu ağa dayandığı için duraklar her zaman ulaşılabilir yollara konur.
- **Trafik:** NPC araçlar oyuncunun çevresindeki halkada (80–300 m) doğar; oyuncunun gerisinde kalanlar yeniden kullanılır, yeni nesne üretilmez (Bölüm 3.7).
- **Performans yönetimi:** `WorldStreamer`, grafik seviyesine (`GameData.GfxLevel`: 0 Düşük, 1 Orta, 2 Yüksek) göre farklı mesafe profilleri kullanır. Değerlendirme birkaç kareye bölünür (`EvalSlice`) ve kare başına açma/kapama bütçesi vardır. `GameData` render ölçeğini, MSAA'yı, LOD ayarını ve gölgeyi seviyeye göre uygular; `AutoQuality` kare hızına göre ölçeği ayarlar. Bu düzenlemelerin cihaz üzerindeki etkisi ölçülmemiştir.
- **Kayıt:** `GameData.Save()`, `SaveData` nesnesini `JsonUtility.ToJson` ile serileştirip `PlayerPrefs` içine yazar.
- **Platforma özel kod:** `GameManager.TakeDamage` içindeki titreşim çağrısı (`Handheld.Vibrate`) yalnızca Android ve iOS için derlenir (`#if UNITY_ANDROID || UNITY_IOS`); WebGL'de atlanır.

### 4.5. Nesne Yönelimli Programlama (OOP)

**Kapsülleme.** Durum değişkenlerine dış erişim sınırlandırılmış, okuma özellikleri sunulmuştur (`GameManager.cs`, satır 14 ve 51):

```csharp
public static GameManager Instance { get; private set; }
...
public bool IsPlaying { get { return state == State.Playing; } }
```

`TrafficVehicle` de iç durumunu salt okunur özelliklerle açar (satır 16–31):

```csharp
public bool WantsRespawn { get; private set; }
public float Speed { get { return speed; } }
public Rigidbody Body { get { return rb; } }
```

*Sınırlama:* `GameManager` içindeki `score`, `health`, `fuel` gibi alanlar `public` alandır ve dışarıdan doğrudan yazılabilir; kapsülleme tutarlı biçimde uygulanmamıştır.

**Soyutlama.** Araç verisi, davranıştan ayrı bir veri sınıfında soyutlanmıştır. `VehicleSpec` (`Vehicles.cs`, satır 4–64) bir aracın model yolunu, açılma şartını, fizik ayarını, lamba, kamera ve ayna konumlarını tanımlar; `Vehicles` statik sınıfı bu tanımlara erişim sağlar:

```csharp
public static VehicleSpec Get(int id) { return list[Mathf.Clamp(id, 0, list.Length - 1)]; }
public static bool Unlocked(int id) { return DevUnlock || GameData.WonCount() >= Get(id).unlockWins; }
```

Böylece `VehicleFactory`, `VehicleLights` ve `MapRuntime` belirli bir araç modeline gömülü değildir. Ayrıca `Missions` sınıfı, harita paketinin (`ServisMap.Levels`) ayrıntılarını gizleyen bir cephe (facade) görevi görür; sınıf açıklamasına göre bu paketle ilgili tüm bağımlılık o sınıfta toplanır (`Missions.cs`, satır 11).

**Kalıtım.** Kalıtım çoğunlukla `MonoBehaviour` sınıfından türetme biçimindedir (`CarController`, `GameManager`, `TrafficSystem` vb.). `Assets/Scripts` altında C# `override` anahtar sözcüğü yalnızca bir yerde kullanılmıştır (`UIGradient.cs`, satır 19: `public override void ModifyMesh(VertexHelper vh)`). `virtual` ve `abstract` kullanımı ile `interface` tanımı yoktur; ekibin kendi tanımladığı bir sınıf hiyerarşisi bulunmamaktadır.

**Çok biçimlilik.** Kendi sınıf yapımızda çok biçimlilik uygulanmamıştır. Yalnızca Unity'nin yaşam döngüsü metotları (`Update`, `FixedUpdate`, `Awake`) ve `UIGradient.ModifyMesh` üzerinden dolaylı olarak kullanılmaktadır.

**Bileşim ve kısmi sınıflar.** Unity'nin bileşen mimarisi gereği işlevler nesneye bileşen eklenerek kurulur (`GameManager.SetPlayer`, satır 122–123):

```csharp
if (t.GetComponent<VehicleCollisionReporter>() == null) t.gameObject.AddComponent<VehicleCollisionReporter>();
if (t.GetComponent<VehicleColorApplier>() == null) t.gameObject.AddComponent<VehicleColorApplier>();
```

`CarController`, `[RequireComponent(typeof(Rigidbody))]` ile bağımlılığını bildirir. Büyük `MenuUI` sınıfı, `partial class` ile altı dosyaya bölünmüştür.

### 4.6. SOLID Prensipleri

| İlke | Uygulanma durumu | Kanıt ve açıklama |
|---|---|---|
| **S** – Tek Sorumluluk | Kısmen uygulanmış | Sorumluluklar çoğunlukla ayrı sınıflardadır: oyun kuralları `GameManager`, durak `ServiceStop`, yakıt `FuelStation`, engel `MissionObstacle`, çarpışma hasarı `VehicleCollisionReporter`, ışıklar `VehicleLights`, korna `HornPlayer`, kavşak `IntersectionController`. Buna karşılık `UIManager` (yaklaşık 1.011 satır) ve `MapRuntime` (yaklaşık 1.026 satır) birden fazla sorumluluğu bir arada taşır. |
| **O** – Açık/Kapalı | Kısmen uygulanmış (veri odaklı) | Genişleme çoğunlukla veriyle yapılır: yeni NPC aracı için prefab'ı `Resources/Traffic/Cars` klasörüne koymak yeterlidir; trafik davranışı `TrafficSettings` değerleriyle ayarlanır; yeni araç `Vehicles` listesine bir `VehicleSpec` eklenerek tanımlanır. Bu, davranışsal çok biçimlilikle değil, veriyle genişletilebilirlik biçimindedir. |
| **L** – Liskov | Uygulanabilir değil | Kendi sınıf hiyerarşimiz bulunmadığı için bu ilke somut olarak uygulanmamıştır. |
| **I** – Arayüz Ayrımı | Uygulanmamış | Projede `interface` tanımı yoktur. |
| **D** – Bağımlılığın Tersine Çevrilmesi | Büyük ölçüde uygulanmamış | Sınıflar soyutlama üzerinden değil, statik tekil erişimle bağlıdır: `GameManager.Instance`, `MapRuntime.I`, `UIManager.Instance`, `TrafficSystem.I`, `CarRadio.I`, `VehicleLights.Cur`, `WorldStreamer.I`. Tek kısmi örnek, harita paketi bağımlılığının `Missions` sınıfında toplanmasıdır. |

---

## 5. Özgün Yönler

### 5.1. Grubun Geliştirdiği Özgün Unsurlar

Aşağıdaki unsurlar projenin kodunda ve veri dosyalarında bulunan, standart bir Unity bileşeni olarak hazır gelmeyen çalışmalardır:

1. **Servis aracına özel sürüş modeli.** `WheelCollider` üzerine Ackermann geometrisi, hıza bağlı direksiyon sınırı, anti-roll, yere bastırma, el freni ve servis freni yardımları ile garaj seviyeleri eklenmiştir (`CarController`).
2. **NPC trafik sistemi.** `Rigidbody` tabanlı sürücü (şerit takibi, `BoxCast` ile engel algılama, kilitlenme çözümü, uzak mod), oyuncu merkezli doğma ve yeniden kullanım, görev yoğunluğuna bağlı araç sayısı.
3. **Sensörlü kavşak denetleyicisi.** Her kavşak için bağımsız faz makinesi; yaklaşma, giriş ve çıkış sensörleri; `gapOut` ve `maxGreen` mantığı; kavşak boşalmadan çakışan yeşil verilmemesi.
4. **Çalışma anında yol ağı çıkarımı.** Yolların haritadan ışınlarla taranması ve bu ağın minimap, durak yerleştirme ve rota üretiminde kullanılması (`RoadGraph`, `RouteBuilder`).
5. **Şehir keşfi ve görev yapısı.** Okul, personel ve organizasyon türlerine ayrılmış, gidiş/dönüş, hava durumu, günün saati, trafik yoğunluğu ve kademeli açılan engellerle zenginleştirilmiş 100 görevlik yapı; serbest keşif modu.
6. **Kodla üretilen içerik.** Radyo müziği (`MusicSynth`), arayüz sesleri ve menü müziği (`UIAudio`), insan figürleri (`Human`), durak donanımı (`StopProps`), plaka dokusu (`PlateTex`) ve garaj çıkartma dokuları ses ve görsel dosyası kullanılmadan koddan üretilir.
7. **Garaj ve kişiselleştirme.** Boya, cila, jant, cam filmi, far rengi, neon, çıkartma ve performans seviyeleri (`VehicleColorApplier`, `Garage`).
8. **Kabin kamerası ve aynalar.** İç mekânı olan araçlarda aracın kendi ayna camlarının ek kameralarla arkayı göstermesi (`SideMirrors`) ve direksiyonun modelden bulunup girdiyle döndürülmesi (`VehicleCabin`).
9. **Performans ölçeklendirmesi.** Üç kalite seviyesi, `WorldStreamer` profilleri, otomatik kalite ve mobil cihazlar için arayüz ölçekleme.

### 5.2. Uyarlanan ve Üçüncü Taraf İçerik

| İçerik | Durum |
|---|---|
| NPC trafik araç modelleri | Awbmecreations "Low Poly Cars" paketi (`Assets/Awbmecreations`, `Resources/Traffic/Cars`) |
| Yol ve araç dokuları | BrokenVector "Low Poly Road Pack" (`Assets/BrokenVector`) |
| Doğa varlıkları | "Idyllic Fantasy Nature" (`Assets/Idyllic Fantasy Nature`) |
| Şehir modelleri | "POLYGON city pack" (`Assets/POLYGON city pack`) |
| Yazı bileşeni ve paketler | TextMesh Pro, URP, Input System, uGUI, glTFast |
| Araç modelleri (`.glb`) | Üç araç modeli `Assets/Resources` altındadır. Kestro Tarvo ve Halden Voyo adları kurgusaldır; modeller üzerinde amblem ve adlandırma düzenlemesi yapılmıştır. Modellerin asıl kaynağı projede kayıtlı değildir |
| Motor, korna ve geri vites sesleri | `VehicleSound.cs` açıklamasına göre `Resources/Bus` altındaki ses dosyaları harita paketiyle birlikte gelmiştir. `Resources/Horns` altındaki yedi korna sesinin kaynağı projede kayıtlı değildir |

Üçüncü taraf paketler özgün çalışma olarak sunulmamıştır. Bu paketlerin ve kaynağı kayıtlı olmayan model/ses dosyalarının lisans koşulları projede belgelenmemiştir; özellikle halka açık yayından önce ekip tarafından belgelenmelidir.

| Alan | Özgün (ekip) | Üçüncü taraf veya uyarlanmış |
|---|---|---|
| Sürüş | `CarController` ve ilgili sınıflar | Unity `WheelCollider` ve `Rigidbody` altyapısı |
| Trafik | `Traffic/*.cs` | Trafik araç modelleri |
| Harita | `ServisMap` kodu ve görev verileri | Şehir, yol ve doğa varlık paketleri |
| Ses | `MusicSynth`, `UIAudio` | Korna ve motor ses dosyaları |
| Araçlar | Düzenlemeler ve araç tanımları | `.glb` taban modelleri |
| Arayüz | `UIKit`, `UIManager`, `MenuUI` kodları | TextMesh Pro, uGUI |

---

## 6. Oyun İçi Görseller

Aşağıdaki görüntüler, projenin ana klasöründeki `Screenshots` klasöründe bulunan gerçek oyun ekran görüntüleridir. Raporda kullanım kolaylığı için `rapor_gorselleri` klasörüne kopyalanmıştır. Görüntüler üzerinde düzenleme yapılmamıştır.

### 6.1. Ana Menü

![Ana menü](rapor_gorselleri/01_ana_menu.png)

*Şekil 1. Ana menü: oyun başlığı, "Oyna", "Devam" ve "Garaj" düğmeleri; Görevler, Başarımlar, İstatistik, Rekorlar, Yardım ve Hakkında kısayolları; oyuncu seviyesi, altın sayısı ve günlük ödül kutusu.*

### 6.2. Serbest Mod

![Serbest Mod kurulum penceresi](rapor_gorselleri/02_serbest_mod_kurulum.png)

*Şekil 2. Serbest Mod kurulum penceresi: "Süre, yakıt ve can sınırı yok" açıklaması, gün saati seçimi (gündüz, akşam, gece) ve yolcu görevleri seçeneği.*

![Serbest Mod sürüşü](rapor_gorselleri/03_serbest_mod_oynanis.png)

*Şekil 3. Serbest Mod sürüşü: geçen süre sayacı, "Yolcu al" hedefi ve mesafesi, minimap, hız göstergesi, kontrol ipucu paneli ve sinyal, far, flaşör, korna düğmeleri. Bu modda yakıt ve can göstergeleri görünmez.*

### 6.3. Görev Modu

![Görev seçimi](rapor_gorselleri/04_gorev_secimi.png)

*Şekil 4. Görev Modu seçim ekranı: kilitli ve açık görevler, seçili görevin türü (Okul Servisi, gidiş), süresi, yolcu ve durak sayısı, koşulu (açık, sabah), zorluğu ve yıldız durumu.*

![Görev Modu sürüşü](rapor_gorselleri/05_gorev_modu_oynanis.png)

*Şekil 5. Görev Modu sürüşü: kalan süre, yakıt ve can çubukları, yolcu teslimi sayacı (0 / 2), hedef durağın adı ve uzaklığı, minimap ve hız göstergesi.*

### 6.4. Trafik ve Kavşaklar

![Trafik ve kavşak](rapor_gorselleri/06_trafik_ve_kavsaklar.png)

*Şekil 6. Görev haritasında kavşak yaklaşımı: servis aracının önünde ve yanında NPC araçlar, kavşakta karşı yönden gelen ve kesişen araçlar.*

### 6.5. Araç İçi Görünüm

![Kabin kamerası](rapor_gorselleri/07_kabin_kamerasi.jpg)

*Şekil 7. Kabin kamerası ve dokunmatik arayüz: iç mekân görünümü, yan ayna, gaz, fren ve el freni düğmeleri, "Eğim direksiyonu" seçeneği, 4 yolcunun bulunduğu bir dönüş görevi (Görev 11) ve yolcu teslimi sayacı (0 / 4). Görüntünün sol üst köşesinde "17 FPS" göstergesi vardır; görüntünün alındığı cihaz bilgisi kayıtlı değildir.*

### 6.6. Alınamayan Ekran Görüntüleri

Aşağıdaki ekranların görüntüsü proje klasöründe bulunmadığından rapora eklenememiştir:

| Eksik görüntü | Açıklama |
|---|---|
| Garaj / araç seçimi | Araçların ve kişiselleştirme seçeneklerinin görüldüğü ekran |
| Yolcu durağı | Durak ışık huzmesi, bekleyen yolcular ve ilerleme çubuğu |
| Tam ekran harita | M tuşuyla açılan harita |
| Görev sonu ekranı | Puan, kombo ve yıldız sonuçları |

---

## 7. Görev Dağılımı ve Bireysel Katkılar

### 7.1. Değerlendirme Esası

Ekip görevleri Bölüm 1'deki tabloda belirtildiği gibidir. Git deposunda dört işlem (commit) vardır ve tamamı tek bir kullanıcı hesabıyla yapılmıştır; bu nedenle işlem geçmişi, hangi üyenin hangi işi geliştirdiğini doğrulamak için yeterli değildir. Bu rapor, kanıtlanmamış teknik çalışmayı kişilere atfetmez. Aşağıdaki tablolar her üyenin **görev alanını** ve proje içinde bu alanla ilişkili bileşenleri gösterir; bileşenlerin hangi üye tarafından geliştirildiği, ilgili üyenin kendi beyanıyla doğrulanmalıdır.

### 7.2. Üyelere Göre Görev Alanları

| Üye | Görev alanı | Projede bu alanla ilişkili bileşenler | Üyenin doğrulaması gereken noktalar |
|---|---|---|---|
| **Ata KALANYER** (2540791003) | Proje yönetimi, araç modelleme ve sürüş fiziği | Sürüş: `CarController`; araç tanımları: `Vehicles`, `VehicleFactory`; araç modelleri (`Assets/Resources/Bus`, `Cars`). Git deposu bu hesapla oluşturulmuştur | Sürüş fiziği ve araç kurulumu kodlarının yazarlığı; araç modellerinin hazırlanma biçimi ve kaynağı; proje yönetimi faaliyetlerinin içeriği |
| **Salih DİNÇ** (2540791021) | Harita ve sahne tasarımı | `City` ve `SampleScene` sahneleri; `Assets/ServisMap` altındaki harita verisi, 100 görev varlığı ve harita editör araçları. Kod yorumlarında "Salih'in City haritası" ve "Salih'in 100 level'i" ifadeleri geçer | Hangi sahnelerin ve görev verilerinin kendisi tarafından hazırlandığı; Serbest Mod haritasının (`SampleScene`) tasarımcısı |
| **Enes Bacağıkırık** (2540791011) | Ses ve müzik | Radyo ve müzik (`CarRadio`, `MusicSynth`), arayüz sesleri (`UIAudio`), korna sistemi (`HornPlayer`, `HornSynth`), `Resources/Horns` ses dosyaları | Hangi ses ve müzik bileşenlerinin kendisi tarafından üretildiği; korna ses dosyalarının kaynağı ve kullanım izni |
| **Ömer Faruk Gurur** (2540791027) | UI/UX tasarımı | Menü ve oyun içi arayüz (`MenuUI`, `UIManager`, `UIKit`, `UIWidgets`, `TouchControls`) ve ekran tasarımları (Şekil 1–7) | Arayüz ekranlarının tasarımı ve kodlanmasındaki payı |

### 7.3. Ekibin Ortak Doğrulaması

Teslim öncesinde her üyenin, kendi satırındaki "doğrulaması gereken noktaları" kontrol etmesi ve gerekirse bu bölümü kendi katkı beyanıyla güncellemesi beklenir. Raporun diğer bölümlerindeki teknik açıklamalar, kaynak kodun incelenmesiyle hazırlanmıştır ve yazarlık bilgisi içermez.

---

## 8. Test ve Genel Değerlendirme

### 8.1. Testin Durumu

- **Çalıştırılan oyun görüntüleri:** Bölüm 6'daki ekran görüntüleri; ana menünün, Serbest Mod kurulumu ve sürüşünün, Görev Modu seçimi ve sürüşünün, NPC trafiğinin ve kabin kamerasının çalışan oyunda görüntülendiğini gösterir. Bu görüntüler özelliklerin çalıştığına dair bir kanıttır; ancak sistemli test sonucu yerine geçmez.
- **Otomatik test:** Projede yazılmış otomatik test yoktur (Unity Test Framework paketi yüklüdür ancak kullanılmamıştır).
- **Derleme kaydı:** `build/outputs/` klasöründe yalnızca 38 baytlık bir günlük dosyası bulunur; bir derleme çıktısı (APK, WebGL klasörü vb.) yoktur.
- Bu rapor hazırlanırken oyun çalıştırılmamış, hiçbir platformda derleme yapılmamıştır. Aşağıdaki tablo bu nedenle yalnızca görüntü kanıtını gösterir.

| Özellik | Kodda | Ekran görüntüsünde görülen | Sistemli test kaydı |
|---|---|---|---|
| Ana menü ve Serbest Mod kurulumu | Uygulanmış | Şekil 1, 2 | Yok |
| Serbest Mod sürüşü | Uygulanmış | Şekil 3 | Yok |
| Görev seçimi ve Görev Modu sürüşü | Uygulanmış | Şekil 4, 5 | Yok |
| NPC trafiği ve kavşak yaklaşımı | Uygulanmış | Şekil 6 | Yok (kavşak ışık fazları görüntüde belirlenemiyor) |
| Kabin kamerası ve dokunmatik kontroller | Uygulanmış | Şekil 7 | Yok |
| Sinyal, far, korna, radyo, harita, aracı sıfırlama | Uygulanmış | Düğmeler ve kontrol ipuçları görünür; işlevleri görüntüden doğrulanamaz | Yok |
| Puan, kombo, yıldız, yakıt tüketimi, kaybetme koşulları | Uygulanmış | Yakıt ve can çubukları görünür | Yok |
| Garaj, kayıt sistemi, başarımlar | Uygulanmış | Görüntü yok | Yok |

### 8.2. Platformlar ve Derleme

| Platform | Durum |
|---|---|
| Unity Editor / çalıştırma | Ekran görüntüleri oyunun çalıştırıldığını gösterir; kullanılan platform ve cihaz bilgisi kayıtlı değildir. Şekil 7 dokunmatik arayüzle alınmıştır |
| WebGL | Derleme sırasında `GameManager.cs` satır 414'te `CS0103: 'Handheld' does not exist in the current context` hatası alınmıştır. Hata, `Handheld.Vibrate()` çağrısının `#if UNITY_ANDROID \|\| UNITY_IOS` ile sarılmasıyla kod düzeyinde giderilmiştir. **Düzeltmeden sonra Web derlemesi çalıştırılıp doğrulanmamıştır** |
| Android | Dokunmatik kontroller ve bir Editor kurulum aracı (`ServisMobil.cs`) vardır; derleme ve cihaz testi kaydı yoktur |
| Windows (bağımsız derleme), iOS | Derleme veya test kaydı yoktur |

### 8.3. Tespit Edilen ve Giderilen Sorunlar

| Sorun | Giderme | Doğrulama |
|---|---|---|
| WebGL derlemesinde `Handheld` hatası (`GameManager.cs:414`) | Çağrı `#if UNITY_ANDROID \|\| UNITY_IOS` bloğuna alındı; Android ve iOS davranışı korundu, Web'de titreşim atlanır | Web derlemesiyle doğrulanmadı |
| `WorldStreamer.cs` içinde bir yorum satırında kalan kapanış parantezi (derleme hatası riski) | Parantez ayrı satıra alındı; parantez dengesi kontrol edildi | Unity derlemesiyle doğrulanmadı |
| Kontroller ekranının dar ve uzun ekranlarda taşması | Güvenli alan, sabit başlık ve kaydırılabilir içerik yapısı kuruldu (`MenuUI.Controls.cs`) | Cihazda doğrulanmadı |
| Harita akışında takılma ve düşük kalite profilleri | Profiller yeniden düzenlendi; parçalı değerlendirme ve bütçeli açma/kapama eklendi (`WorldStreamer.cs`, `GameData.cs`) | Cihazda ölçülmedi |

### 8.4. Bilinen Eksikler ve Kalan Sorunlar

1. Web, Android ve Windows için başarılı derleme kaydı yoktur.
2. Serbest Mod'da NPC trafiği ve kavşak sistemi yoktur; yalnızca Görev Modu'nda çalışır.
3. Trafik klasöründeki `README.md` ("sinyaller kapalı" notu) ile güncel kod (sensörlü ışık denetleyicisi) uyuşmamaktadır; sahnedeki ışık modellerinin sinyal durumunu gösterip göstermediği doğrulanmamıştır.
4. `CarRadio.cs` sınıf açıklaması güncel değildir (T tuşu radyo panelini açar, Y sonraki istasyona geçer).
5. Üçüncü taraf paketlerin, araç modellerinin ve korna seslerinin kaynak ve lisans kaydı projede tutulmamıştır.
6. Şekil 7'de görülen "17 FPS" göstergesi, görüntünün alındığı cihazda performansın incelenmesi gerektiğine işaret eder; cihaz bilgisi kayıtlı olmadığından bir sonuç çıkarılamamaktadır.
7. Bazı sınıflar çok büyüktür (`UIManager`, `MapRuntime`, `TrafficVehicle`); arayüz tanımı yoktur ve bağımlılıklar statik tekil nesnelerle sağlanır (Bölüm 4.6).
8. Proje sürümü `0.1.0`'dır; Unity ürün adı `ServisSimulator`, oyunun menü başlığı "Servis Simülatör", proje adı ise "Servis Sim"dir.

### 8.5. Genel Değerlendirme

Servis Sim; menü, garaj, görev ve serbest mod, kayıt, başarım ve istatistik sistemleriyle kapsamlı bir oyun döngüsü sunan, teknik olarak iddialı bir ders projesidir. Projenin güçlü yönleri; ayrıntılı sürüş modeli, kendi geliştirilmiş NPC trafik ve sensörlü kavşak sistemi, kodla üretilen müzik ve ses içeriği, mobil cihazlara yönelik kalite ölçeklendirmesi ve 100 görevlik içerik yapısıdır. Zayıf yönleri; sistemli test ve derleme kaydının bulunmaması, SOLID ilkelerinin tutarsız uygulanması (özellikle arayüz kullanımının ve bağımlılık soyutlamasının olmaması) ve varlık lisanslarının belgelenmemiş olmasıdır.

### 8.6. Olası Gelecek Geliştirmeler

1. WebGL, Android ve Windows için derleme ve test sürecinin kurulması; sonuçların kayıt altına alınması.
2. Sürüş, görev, kayıt ve trafik için otomatik Play Mode testleri yazılması.
3. Serbest Mod'a NPC trafiği ve kavşak sisteminin eklenmesi.
4. Kavşak ışıklarının sahnede görünür ve denetleyiciyle eşgüdümlü çalışması.
5. Ortak arayüzler ve bağımlılık enjeksiyonu ile statik tekil nesnelerin azaltılması; `UIManager` ve `MapRuntime` sınıflarının bölünmesi.
6. Tarayıcı titreşim desteği (`navigator.vibrate`); iOS Safari'de desteklenmediği göz önünde bulundurulmalıdır.
7. Varlıkların lisans kaydının tutulması ve kaynağı belirsiz içeriklerin yayın öncesi yenilenmesi.

<div style="page-break-after: always;"></div>

<!--imza-->
**PROJE RAPORU HAZIRLAYAN VE İMZA**

**Ad Soyad:** Ata KALANYER

**Öğrenci Numarası:** 2540791003

**Tarih:** ....................................

**İmza:**
