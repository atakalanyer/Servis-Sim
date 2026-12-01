# NPC Trafik Sistemi

Sadece **Görev haritasında (City)** çalışır. Görev başlarken `SceneLoader` → `TrafficSystem.Begin(level)` çağırır,
menüye dönüşte / yeniden başlatmada `TrafficSystem.End()` (UIBootstrap.TeardownRun) her şeyi siler.

| Dosya | Görev |
|---|---|
| `TrafficSystem.cs` | Yönetici: yol ağını kurar, araçları doğurur, uzak / sıkışmış araçları oyuncunun yakınına taşır |
| `TrafficGraph.cs` | Tüm level rotalarından + `TrafficRoute`'lardan yol ağı (kavşaklar otomatik) |
| `TrafficVehicle.cs` | Araç sürücüsü: şerit takibi, kavşakta dönüş, çarpışmadan kaçınma, kilitlenme çözümü |
| `TrafficRoute.cs` | Elle çizilen ek rota bileşeni |
| `TrafficSettings.cs` | Ayar ScriptableObject (`Assets/Resources/Traffic/TrafficSettings.asset`) |

## Kolay genişletme
* **Yeni araç:** prefabı `Assets/Resources/Traffic/Cars/` klasörüne at. Başka bir şey gerekmez
  (BoxCollider yoksa otomatik eklenir; "tire"/"wheel" adlı çocuklar otomatik döner).
  Pakette hazır ama kullanılmayan prefablar: `Assets/Awbmecreations/.../Prefabs` (Monster Truck, Military Vehicle).
* **Yeni rota:** menü `ServisMap ▸ Traffic ▸ Create Route`, noktaları (P0, P1...) yol üstüne taşı.
  Uçlar 15 m içindeki mevcut yola otomatik bağlanır. Rota iki yönlüdür.
* **Yoğunluk:** level'in `traffic` alanı (Low/Medium/High/RushHour) → `TrafficSettings` içindeki araç sayıları.
* **Kontrol:** `ServisMap ▸ Traffic ▸ Validate Road Network` yol ağı istatistiğini Console'a yazar.

## Harita ölçeği
`Assets/ServisMap/Runtime/City/CityScale.cs` → `Factor = 1.5`. City kök objesi, arazi, kamera/sis mesafeleri ve
100 level'in tüm konumları bu değerle ölçeklenmiştir (`LevelData.mapScale` ölçeği kaydeder).

## Performans ve kurallar
* **Uzak mod:** oyuncudan `farDistance` (220 m) uzakta ve ekranda görünmeyen araçlar kinematik / ışınsız sürer, yaklaşınca fiziğe döner.
  Böylece 80+ araç aynı anda aktif kalabilir.
* **Kavşak kuralı:** 3+ yollu kavşaklarda iki eksen dönüşümlü yeşil alır (`useSignals`, `signalGreen`, `signalClear`).
  Sahnedeki trafik ışığı modelleri durağan olduğundan bu sinyal görünmezdir.
* **Konsol:** Editor'de 15 sn'de bir "kaç araç hareket halinde" yazılır.

## v2: oyuncu / rota merkezli doğma
- Araçlar oyuncunun çevresindeki halkada (`spawnRing` 80-300 m) yol ağındaki ~15 m aralıklı aday noktalara doğar; aktif rota, rotada oyuncunun önündeki `routeAheadWindow` bölümü ve duraklar çevresi (`stopDensityRadius`) ağırlıklıdır.
- Yön rastgele: aynı yön ya da karşı şerit (çift yönlü trafik).
- Kamera görüşünde ve `popInDistance` (150 m) içinde doğma yok. Oyuncunun gerisinde `behindDespawnDistance`, ya da `despawnDistance` ötesinde kalan araçlar havuzdan geri alınıp önde yeniden konumlanır (yeni nesne üretilmez).
- Geliştirme derlemesinde 15 sn'de bir konsola yakın/rotadaki/karşıdan gelen araç sayısı yazılır.

## v3: hız, takip mesafesi, kurtarma
- Seyir 32-50 km/s, ivme 3.5 m/s²; 15°'den hafif kırıklarda viraj yavaşlaması yok.
- Takip: duran araçla en az `safeGap` (6.5 m), hareket edenle `safeGap + hız x followHeadway`. Öndeki aracın hızı doğrudan sürücüsünden okunur.
- Kırmızıda yalnızca kavşağa yaklaşan kesişen trafik varsa beklenir (`CrossTrafficNear`).
- Kurtarma: hareketsiz 3 sn → `Unstick` (yola yeniden bağla, engelleyeni kısa süre yok say); 5 sn → yeniden doğma. Bir kenarda çok uzun kalırsa da `Unstick`. 10 sn'den uzun süredir takılı araç görünür olsa da taşınır.

## v4: basit kavşak modu
- Kavşakta dönüş / dallanma yok: `ChooseNext` her zaman geliş yönüne en düz kenarı seçer. Sinyaller kapalı (`useSignals=false`). Kavşak içinde karşılıklı bekleme 2 sn içinde çözülür.
