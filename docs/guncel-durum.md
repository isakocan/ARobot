# Güncel durum (tek kaynak)

Son güncelleme: 3 Aralık 2026.

Projenin bütün güncel bilgisi bu belgede. Yeni bir oturum önce bunu okur. Önemli bir karar, ölçüm ya da yön değişikliği olunca bu belge aynı gün güncellenir. Eski belgeler silinmedi ama güncel değil, listesi en sonda.

Etiketler: **kesin** = karar verildi, **deneniyor** = çalışıyor ama değişebilir, **açık** = henüz seçilmedi, **bırakıldı** = denendi, kullanılmıyor.

## 1. Proje

360° kameralı küçük bir kara robotu ve telefonla ev içinde oynanan AR oyunu. Aynı zamanda Ar-Ge projesi: robotun yeri ek sensör olmadan yalnızca kameradan bulunuyor.

- Ekip: İsa Koçan (22011056), Bilal Efe Uysal (22011031). Danışman: Dr. Öğr. Üyesi Furkan Çakmak. YTÜ Bilgisayar Mühendisliği, BLM9000 Bitirme Çalışması, Ar-Ge türü.
- İlham: Mario Kart Live (kameralı araç + AR) ve Pokémon GO (gezip keşfetme). Yarış modu denendi, sıkıcı bulundu, bırakıldı.
- Raporlar İngilizce teslim edilir. Önce Türkçe yazılıp sonra çevrilir.

## 2. Donanım (kesin)

| Parça | Bilgi |
|---|---|
| Robot bilgisayarı | NVIDIA Jetson Nano 4 GB (Maxwell), JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2, 5 W modunda çalışıyor |
| Kamera | Ricoh Theta S, USB, çift balık gözü, 1280×720, 15 kare/sn. Mercek yerden ~17 cm (elle ölçüldü), yeni hat ArUco ile 18-20,7 cm arası kendini ayarlıyor |
| Mikrodenetleyici | Arduino Uno + Pololu Dual VNH5019. Sol M1 (yön 2/4, PWM 9), sağ M2 (yön 7/8, PWM 10). Pin 3 röle → LED (LOW = açık), pin 11 buzzer, pin 5 boş röle. RGB LED takılmadı, takılacak (yalnız süs ve ambiyans için) |
| Şasi | 4 tekerlekli kızaklı (skid-steer) sumo şasi, HN-GH12-2217Y motorlar (12 V, 50:1, 120 dev/dk). En çok ~0,45 m/sn, PWM 130'da ~0,47 m/sn ölçüldü |
| Pil | 4S LiPo 14,8 V 5200 mAh. 15 V altına inilmez |
| Telefon | Samsung S21+ (Exynos 2100, Mali-G78). iOS derlemesi Mac'te yapılabilir |
| Geliştirme | Windows PC ve Mac (yeni hattın ağır işleri şu an Mac'te, MPS GPU ile) |
| Karşılaştırma | Intel RealSense D435 (derinlik doğrulaması için, robotta kalıcı değil) |

Enkoder, IMU, LiDAR ve mesafe sensörü yok, büyük ihtimalle olmayacak (hoca IMU için elektriksel gürültü dedi). Raporlarda bu sensörlerden söz edilmez. Parçaların hepsini danışman sağladı.

## 3. Yazılım hattı

**Jetson (sürüş köprüsü, düz Python, ROS yok):**
- Theta S görüntüsü donanımsal H.264 ile 15 kare/sn, ~4 Mbit/sn. Karelere kare numarası eklenir (AR eşlemesi için).
- Üç aşamalı bulanıklık kapısı (PWM oturma, SAD, Tenengrad). Bulanık kare işlenmez.
- ArUco sıkıştırılmamış ham karede aranır (H.264 kaybı olmasın diye).
- Sürüş: UDP 8081. Okul ağı (eduroam) cihazlar arası UDP'yi kestiği için TCP WebSocket (/kontrol) yedeği var. Kopma güvenliği üç katman: uygulama 0,9 sn, köprü 250 ms, Arduino 300 ms.
- Kayıt API'si (ham kayıt, komutlar, telemetri), RealSense köprüsü (:8082).
- Robot paneli (Wi-Fi, güç) tarayıcıdan ya da uygulamadan.

**İşleme (deneniyor, şu an Mac'te `tools/canli_panel`, hedef telefon):**
- 360° görüntü 4 adet 256×256 küp yüzüne çevrilir.
- Depth Anything V2 Small (252×252) ile tek kameradan derinlik. Ön yüz 10-15 kare/sn (fren ve AR örtme), 4 yüz 3-4 kare/sn (harita).
- Yön: küp yüzlerinde XFeat eşleme + 360° dairesel medyan / 1B RANSAC.
- İlerleme: zemin homografisiyle kuşbakışı (1 piksel = 1 cm) + DAv2 düz zemin maskesi + dönmeden arındırılmış Lucas-Kanade akışı.
- Yer tanıma: DINOv2 öznitelikleri GeM ile 360° parmak izi.
- Kayma düzeltme: SE(2) poz grafı, sağlam çekirdek (GNC-DCS), ArUco tekli faktörleri.
- Gövde ve anten maskesi saf dönüşlerden kendiliğinden öğreniliyor.
- 2B harita iki katman: A (8-35 cm, duvar, eşya) ve B (1,5-8 cm, kablo, ince profil). VFH+ ile engelden kaçınma, frontier ile otonom keşif.

**Telefon (Unity 6.3 LTS, `unity/`, URP):**
- Sürüş, kokpit, robotu otomatik bulma, robotsuz demo, foto/video (`Scenes/RealRobot`, `Scripts/Drive`). Klavyede kademeli dönüş ve Ayarlar'da Yumuşak/Keskin seçeneği var.
- AR kare-konum eşleme yazıldı, telefona yüklenmedi.
- Ayrı oda tarama uygulaması (ARCore, paket `com.ekip.artarama`). Telefonla tarama yolu bırakıldığı için şu an kullanılmıyor.

## 4. Konum yaklaşımı (3 Ara 2026, deneniyor)

- Temel işaretler. Eve güzel tasarlanmış birkaç işaret konur, robot her an en az birini görecek şekilde dizilir. 360° kamera sayesinde her yönden görmek kolay.
- İşaretler arasındaki kısa yolu kameranın görsel odometrisi köprüler (XFeat ile yön, zemin kuşbakışı ile ilerleme). Robot işaret görünce biriken hata sıfırlanır.
- Harita şart değil, yan ürün. İşaret görülürken zaten iyi çıkıyor.
- İşaret tasarımı önerisi (`docs/ar-world-locked-mimari.md`): 3D baskı, 4 yüzlü, 12×12 cm taban, 18 cm boy, mat PLA. Her yüzde ArUco 4×4 (11-12 cm). Görünen yüzler tek PnP çağrısında çözülür. Evde 4-6 istasyon, kısa bir kurulum turuyla yerleri kendiliğinden bulunur. Şu an düz 18×18 cm kâğıt işaretler kullanılıyor.
- AR çizimi (öneri): AR kamerası ön merceğin merkezine sabitlenir, görüntü ve poz kare numarasıyla birebir eşlenir. Sanal nesneler gerçek eşyaların arkasında kalır (DAv2 derinliği ile yumuşak örtme).

## 5. Ölçümler

| Konu | Sonuç | Kaynak |
|---|---|---|
| ArUco menzili (18 cm) | numara 2,5-2,8 m'ye kadar okunur, hassas konum ≤1,7-1,8 m | yeni-mimari-durum |
| ArUco uzaklık doğruluğu | 50 cm cetvelde 0,48 m | son-durum (28 Kas) |
| İşaret + görsel odometri (karma) | konum hatası ortancası 2,9-5,2 cm, yön 0,8-0,9° (72 sn, 15 kare/sn kayıt) | yeni-mimari-durum |
| İşaretsiz, yalnız görsel odometri | 70 sn sonunda ortanca 18 cm, son kare 7,5 cm, yön 3,9°, ölçek s = 0,995 | yeni-mimari-durum |
| Kaybolan robotun yerini bulma (DINOv2) | 15/15 başarı (önceki konum ve işaret olmadan) | yeni-mimari-durum |
| DAv2 derinlik | 1 m'de ortanca hata 3,5 cm, yerdeki 3-4 cm profiller yakalanıyor | yeni-mimari-durum |
| XFeat, Jetson TensorRT | FP16 75 ms, FP32 79 ms (karar FP16) | son-durum |
| Jetson yükü (15 kare/sn akış) | işlemcinin %72,5'i boş, 142 MB RAM, 31 °C | yeni-mimari-durum |
| Görüntü | H.264 ~3,5-4 Mbit/sn, komut gidip gelme 3 ms | proje-durumu |
| Ölçülmedi | uçtan uca görüntü gecikmesi, pil ömrü, Wi-Fi menzili | |

## 6. Veri setleri

- GitHub release `datasets-v1` (2 Ara 2026):
  - `oda_15fps_gt.tar.gz`: 1075 kare, 72,3 sn, ArUco M0-M2 (3,26 m) gerçek değer, telemetri. Ana kıyas verisi.
  - `oda_15fps_5_otonom.tar.gz`: 1761 kare, 118,2 sn, otonom keşif sürüşü.
  - `realsense_d435_kalibrasyon.tar.gz`: Theta S + RealSense eş zamanlı kareler, 7 duraklı test.
- Bu PC'de açılmış kopyası: `ARobot/veri_setleri/datasets-v1/` (git'te değil).
- Kasım kayıtları: `ARobot/kayitlar*` klasörleri (git'te değil).

## 7. Oyun

- **Taslak (deneniyor):** hayaletli ev. Gerçek oda aydınlık kalır, telefonda yapay karanlık ve 3D fener. Fener ve UV ışığı tamamen yazılımsal, ekranda çizilir (3 Ara kararı). Robottaki RGB LED oyun mekaniği değil, süs ve ambiyans içindir (renkle ruh hâli, uyarı rengi gibi). Buzzer tepki sesleri verir. Evdeki 3D baskı işaretler oyunda istasyon olur (üs, sığınak, şarj). Ayrıntı: `docs/oyun-tasarimi-taslak.md` (feat dalı).
- **Tasarım ilkeleri:** oyuncu hiç boş beklemez, tepki 1-2 sn içinde gelir. Yakalamalar kısa (6-10 sn), gerilim ve rahatlama sırayla gelir. Yük taşıyınca robot gerçekten yavaşlar.
- Unity'deki eski oyun (Ev teması, bulgular, Gölge, TENHA adı) geçersiz sayılıyor, kodda duruyor.

## 8. Rapor

- Ara Rapor 1 teslim edildi (`Proje_Şablon_2026version/AraRapor_EN.tex`).
- Hocanın notları:
  - Yasal ve Ekonomik Fizibilite eklenmeli.
  - Giriş cümlesi 2-3 cümleye çıkmalı.
  - "its position" yerine "the robot's position" yazılmalı.
  - Diğer işaretler onay. Giriş, literatür, karşılaştırma tablosu, şemalar ve fizibilite övüldü.
- Ara Rapor 2: Bölüm 3 Sistem Tasarımı (genel görünüm ve önerilen metot, materyal ve veri kümesi, yöntemlerin kısa açıklaması). Teslim 4 Aralık 2026 Cuma.
- Gemini Deep Research'e tek istemle yaptırıldı (3 Ara): yöntem makaleleri, eski kaynakların doğrulanması, yasal ve ekonomik fizibilite, parça fiyatları. Rapor bekleniyor.
- Üslup: noktalı virgül yok, az kalın yazı, zayıf yanlar öne çıkmaz, bol ve anlamlı tablo/şekil. Örnek: `Proje_Şablon_2026version/ÖrnekProjeler/Ornek_arge.pdf` (ana checkout'ta).

## 9. Denenip bırakılanlar

| Yol | Neden bırakıldı |
|---|---|
| stella_vslam (Kasım ortası) | beyaz duvarda boş harita, ışık değişince konum kaybı |
| Telefonla oda taraması (ARCore) + robotun o haritada konumu (25-29 Kas) | parlak zeminde ilerleme ölçülemedi, telefon haritasında işaret yeri hatalıydı (ölçülen 3,37 m, harita 2,90 m) |
| iPhone LiDAR taraması | hizalama hatası AR kenarlarında taşma yapıyor, eşya yer değişince hayalet duvar kalıyor |
| ORB anahtar kareler | farklı günler arasında neredeyse hiç eşleşmedi |
| FCN-ResNet18-SUN zemin modeli | DAv2 daha ayrıntılı ve doğru |
| PICCOLO / CPO (Ara Rapor 1'de önerilmişti) | denenmedi, yön değişti |
| Eşdikdörtgen + skybox AR çizimi | iki mercek arası paralaks |
| ROS | gerek kalmadı, Jetson'da Docker'da kurulu ama boşta |

## 10. Dallar

| Dal | İçerik |
|---|---|
| `main` | sürüş, Unity uygulaması, Ara Rapor 1. Yerelde 4 commit push edilmedi (kademeli dönüş, `kayit_videoya.py`) |
| `feat/derinlik-xfeat-mimari` | en yeni hat (DAv2, XFeat, DINOv2, BEV, otonom), RealSense, işaret ve AR mimarisi, oyun taslağı. Ana işler burada |
| `claude/stella-vslam-dense-mapping-5eff80` | telefonla tarama, rota arayüzü, XFeat TensorRT araçları, `docs/son-durum.md` |
| `claude/robot-mapping-localization-baf203` | stella_vslam, simde konum, ders planı |
| `claude/jetson-screen-wireless-7211df` | Jetson ekranı ve robotu bulma düzeltmesi (2 commit) |
| `claude/ara-rapor-2-prep-47c41b` | Ara Rapor 2 ve bu belge |

## 11. Yapılacaklar

1. Ara Rapor 2 (Cuma).
2. 3D baskı işaret kulesinin tasarımı ve evde yerleşimi (her an en az biri görünsün).
3. İşleme hattını telefona taşıma (LiteRT ya da ONNX Runtime) ya da Jetson/telefon arasında bölme kararı.
4. AR kare-konum eşlemeli APK'yı telefona yükleme (yüklemeden önce haber ver).
5. Uçtan uca gecikme, pil ömrü ve Wi-Fi menzili ölçümü.
6. Oyun: hayalet türleri, istasyon rolleri ve kontrol şemasının seçimi.
7. `feat` dalının ve bu dalın `main`'e birleştirilmesi.

## 12. Açık kararlar

- İşlem nerede çalışacak: telefon mu, Jetson mu, ikisi mi.
- İşaret deseni: ArUco 4×4 mü, daha uzaktan okunan bir desen mi.
- Oyunun son teması ve adı.
- Ağ: robotun kendi ağı mı, ev Wi-Fi'ı mı, telefon paylaşımı mı.

## 13. Belgelerin durumu

| Belge | Durum |
|---|---|
| `docs/guncel-durum.md` | **güncel, tek kaynak** |
| `docs/yeni-mimari-durum.md`, `docs/ar-world-locked-mimari.md`, `docs/otonom-ve-haritalama-mimarisi.md`, `docs/oyun-tasarimi-taslak.md` (feat dalı) | ayrıntı için geçerli, Gemini araştırma özetleri. Konumda işaretin ağırlığı bu belgedeki gibi okunmalı |
| `docs/arastirma-baglami.md` (feat dalı) | Gemini'ye verilen kısa bağlam, "seyrek ArUco" ifadesi eski |
| `docs/son-durum.md` (stella dalı) | 29 Kas durumu, telefonla tarama yolu için |
| `docs/robot-nasil-calisir.md`, `docs/robot-teknik-notlar.md`, `docs/olasi-sorunlar.md` | robot donanımı ve sürüş için hâlâ büyük ölçüde doğru |
| `docs/son-durum.md` (stella dalı), `docs/ar-konum-yol-haritasi.md`, `docs/konum-harita-*.md` (robot-mapping dalı) | arşiv, yalnız kendi dallarında |

3 Ara 2026'da silindi, git geçmişinde duruyor: `proje-durumu.md` (5-14 Kas durumu, telefonla tarama ve PICCOLO planı), `robot-yapilacaklar.md` (eski yapılacaklar), `architecture.md` ve `roadmap.md` (Ekim, ROS ve IMU varsayımları), `oyun-kurgusu.md` (eski oyun). Geri getirmek için: `git show 58eac6a:docs/<ad>`.
