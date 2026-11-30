# ARobot — Proje Bağlam Özeti (Araştırma Eki)

Bu belge, **ARobot** (YTÜ Bilgisayar Mühendisliği BLM9000 bitirme projesi, 2 kişilik ekip) için yapılan araştırmalarda ortak teknik ve fiziksel bağlamı verir. Araştırma istemindeki sorular bu donanım, mimari ve kısıtlar çerçevesinde yanıtlanmalıdır.

## 1. Proje Nedir?
360° kameralı fiziksel küçük bir kara robotunun, akıllı telefon (Unity) üzerinden kontrol edilerek sıradan bir kapalı odada (ev, sınıf, ofis — özel parkur kurmadan, mevcut mobilya ve kutularla) oynanan özgün bir **Artırılmış Gerçeklik (AR / Mixed Reality)** oyunu ve Ar-Ge görsel konumlandırma/haritalama sistemidir.

## 2. Sabit Donanım & Fiziksel Özellikler
- **Robot Şasi & Hareket:** 4 tekerlekli kızaklı (skid-steer) küçük sumo robot şasisi. Hız **~0,45 m/s** (hızlı yarış aracı değil; çevik keşif, gizlilik veya taktik temposuna uygun). Arduino Uno + Pololu Dual VNH5019 motor sürücü. **Enkoder, kalıcı IMU, LiDAR ve mesafe sensörü YOKTUR** (algılama tamamen görseldir).
- **Kamera & Perspektif:** **Ricoh Theta S** 360° kamera (USB UVC, çift balık gözü MJPEG 1280×720 @ 15 FPS). Optik mercek yerden **~18 cm** yüksektedir — sıradan bir odayı "kedi/böcek gözü" bakış açısıyla dev bir alana dönüştürür (masa altları tünel, kutular duvar, insan ayakları dev sütun gibi görünür).
- **Fiziksel Geri Bildirimler (Robot Üzerinde):** Yazılım kontrolünde bir **LED ışık** (röle) ve bir **buzzer** (sesli uyarıcı) bulunur. Oyun içi olaylarda gerçek odadan fiziksel ışık ve ses çıkışı verilebilir.
- **Robot Bilgisayarı:** **Jetson Nano 4 GB** (Maxwell mimarisi, Orin değildir; JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2.1, 5W pil modu, 4S LiPo 14,8 V 5200 mAh).
- **Telefon / İstemci:** **Samsung Galaxy S21+** (Snapdragon 888, Android, **Unity 6.3 LTS URP**). Robot ile iletişim **2.4 GHz Wi-Fi** üzerindendir.

## 3. Yazılım Mimarisi & Doğrulanmış Algılama Yetenekleri
*(ROS kullanılmamaktadır. Ağır yapay zekâ ve AR işlemleri telefonda çalışır.)*

- **Jetson Nano (Hafif Uç):** 15 FPS H.264 (~4 Mbit) canlı 360° video akışı + 3 aşamalı bulanıklık kapısı + sıkıştırılmamış ham görüntüde seyrek **ArUco** tespiti (18×18 cm etiket; ~2,5–2,8 m ID tanıma, ~1,7–1,8 m hassas konum) + motor/LED/buzzer kontrolü.
- **Canlı Derinlik & AR Occlusion (Samsung S21+):** **Depth Anything V2 Small** (`252×252`, Apache-2.0; S21+ NPU kapasitesi ön yüz ~70 FPS, tam 360° ~17–18 FPS). Gerçek kullanımda ön yüz 15 FPS, tam 360° 3–4 FPS çalışır. 1 metrede ~3,5 cm medyan derinlik hatası verir; yerdeki **3–4 cm inceliğindeki engelleri** (kablo, profil, masa/sandalye ayağı) temiz ayırır. Sanal AR objeleri/karakterleri gerçek duvarların, kutuların, mobilyaların ve **hareket eden insanların arkasına geçince gerçekçi biçimde gizlenebilir**.
- **Dinamik Gövde/Anten Maskesi:** Robotun kendi gövde/kablo/anten parçaları hareketten otomatik maskelenir (elle maske çizimi gerekmez).
- **Konumlandırma (Visual Odometry / SLAM):** `4×256×256` Küp Harita **XFeat** (Apache-2.0) + 2-Nokta Düzlemsel RANSAC + 3-DoF Küresel PnP + DAv2'den ücretsiz **DINOv2-GeM** döngü kapatma + SE(2) Poz Grafı + 1–3 seyrek ArUco çapası.
  - **Çalışma Alanı:** ~5×5 ila 10×10 m kapalı oda.
  - **Hedef Hassasiyet:** `<3–5 cm` konum, `<1–2°` yönelim.
- **Canlı 2D Engel Haritası & Otonomi:** Gerçek odadaki engellerin canlı 2D Log-Odds haritası sürekli güncellenir; robot **otonom keşif (Frontier)** veya hedef noktaya yönlendirme yapabilir. Bu canlı 2D harita, oyun tarafında sanal karakterlerin gerçek engellerin etrafından yol bulması, görüş hattı hesabı veya savaş sisi (fog of war) için de kullanılabilir.

## 4. Proje Hedefleri & Tasarım İlkeleri
- **2 Kişilik Ekip & Performans:** Telefonda AI modelleri eşzamanlı çalıştığı için görsel stil ve shader'lar mobil GPU dostu, temiz, yüksek kontrastlı ve stilize olmalı; arayüz (UI/UX) profesyonel, akıcı ve özgün olmalıdır (jenerik mobil oyun görünümü istenmez).
- **Oynanış & Demo Dengesi:** Hem gerçek bir oyuncunun keyifle tekrar tekrar oynayabileceği kadar eğlenceli olmalı, hem de **3–5 dakikalık canlı bitirme jürisi demosunda** hızlıca kurulup (ekstra özel parkur gerekmeden) güçlü bir "vay be" etkisi yaratmalıdır.
- **Açık Tasarım Alanı:** Bu belge yalnızca sabit donanım ve teknik temeli özetler; oyun türü, tema, hikâye, kamera sunumu ve kontrol şeması kasıtlı olarak açık bırakılmıştır.
