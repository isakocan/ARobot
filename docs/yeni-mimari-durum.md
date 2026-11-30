# ARobot — Güncel Mimari & Adım Planı

## Tamamlanan: Adım 1 (85 Karelik 360° Gerçek Oda Kaydı Doğrulaması) ✅
65 saniyelik 85 karelik (1.3 FPS JPEG) gerçek oda kaydı üzerinde çevrimdışı doğrulama tamamlandı (`tools/kayit_inceleme/`):

- **Zemin + Engel (Depth Anything V2 Small `252×252`, Apache-2.0):**
  - Eski `FCN-ResNet18-SUN` (`13×16`) tamamen bırakıldı.
  - `252×252` çözünürlük `518×518`'den **4.3× daha hızlı** (S21+ NPU: ön yüz ~70 FPS, tam 360° ~17–18 FPS) ve 1 metrede **3.5 cm** medyan derinlik hatası veriyor; yerdeki 3–4 cm alüminyum profilleri ve masa/sandalye ayaklarını temiz ayırıyor (`2.8–26 cm` çarpışma koridoru).
  - **Kamera Yüksekliği Oto-Kalibrasyon:** ArUco Marker 0 ile gerçek optik mercek yüksekliği **17.93 cm (~18.0 cm)** olarak ölçüldü (`17.0 → 18.0 cm` ile derinlik hatası 5.6 cm'den 2.3 cm'ye düştü).
- **Dinamik Gövde/Anten Maskesi (`0.54 ms/kare`):**
  - Elle çizim yok. Robot hareket ederken `<50 cm` içinde VE yerden `>3 cm` yukarıda sürekli sabit kalan pikseller 5 hareketli karede otomatik maskeleniyor (arka destek çubukları, kablo halkası ve sonradan öne eğilen anten ucu dahil; düz zemin korunuyor).
- **Konum Bulma (Sıfır ArUco ile 65 sn Tam Tur Testi):**
  - `4×256×256` Tek-LUT Küp Harita **XFeat** (Apache-2.0) + **2-Nokta Düzlemsel RANSAC** + **Huber 3-DoF Küresel PnP** + DAv2'den **ücretsiz DINOv2-GeM** döngü kapatma + **SE(2) Poz Grafı**.
  - 1.3 FPS zorlu kayıtta (0. kareden sonra sıfır ArUco): Marker 0 tüm kayıt medyanı **7.0 cm**, 65 sn tur dönüş medyanı **10.4 cm**.
  - Hedef (15 FPS gerçek akış + 1–3 seyrek ArUco çapası): **<3–5 cm** konum, **<1–2°** yönelim.
- **ArUco Menzili (18×18 cm, Theta S 1280×720):** ID tanıma ~2.5–2.8 m, 1–3 cm hassas konum ~1.7–1.8 m.
- **Canlı AR Occlusion:** Ön yüz `252×252` derinlik (~70 FPS kapasiteli) 15 FPS çalıştırılarak AR objelerinin gerçek eşya/duvar arkasına gizlenmesi sağlanacak.

## Sıradaki Adımlar
- **Adım 2 (Robota bağlanınca):**
  1. Jetson 5W tarafını sadeleştir: **15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi)** + 3 aşamalı bulanıklık kapısı + **sıkıştırılmamış ham görüntüde ArUco** + motor kontrol.
  2. Gerçek **15 FPS** oda kaydı alıp (a) `<5 cm` konum hedefini, (b) 4 FPS vs 15 FPS derinlik farkını sahada ölçerek teyit et.
  3. Samsung S21+ (Unity 6.3 LTS URP) tarafına QNN/ONNX (`252×252` DAv2 + `4×256×256` XFeat + `T_map_odom` yumuşatıcı + AR Occlusion) entegrasyonu.
- **Adım 3 (Şimdi — yeni oturumda):**
  - Eski `docs/oyun-kurgusu.md` çöpe atıldı. Yeni algılama yetenekleriyle (360° robot, canlı 2D engel haritası, eşya/duvar arkasına gizlenebilen AR objeleri, telefon ekranından sürüş) sıfırdan eğlenceli bir AR oyun kurgusu tasarla.
