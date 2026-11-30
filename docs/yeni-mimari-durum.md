# ARobot — Doğrulanmış Teknik Özet (Adım 1)

65 saniyelik (85 kare, 1.3 FPS JPEG) gerçek oda kaydı ve derin araştırmalarla kesinleşen kararlar ve ölçümler:

## Kesinleşen Mimari
- **Jetson Nano 5W (Hafif):** 15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi uyumlu) + 3 aşamalı bulanıklık kapısı (PWM oturma 250 ms + 64×36 SAD + 256×144 Tenengrad/`R_hv`) + **sıkıştırılmamış ham görüntüde ArUco** (H.264 sıkıştırma kaybı olmaz, ~%10 CPU) + motor kontrol.
- **Telefon (S21+ Exynos 2100 & Genel Android/iOS):** Tüm ağır AI + SLAM + Unity 6.3 AR. Qualcomm QNN'e kilitlenmeden çapraz platform motorlar (Vulkan/NCNN, LiteRT, ONNX Runtime, Unity Inference Engine) kullanılır.

## Optimal Modeller & Parametreler
- **Derinlik & Engel:** **Depth Anything V2 Small (`252×252`, Apache-2.0)** — eski `FCN-ResNet18-SUN` (`13×16`) bırakıldı.
  - `252×252` çözünürlük `518×518`'den **4.3× hızlı** (ara boyutlar `308/392/448` daha yavaş ve daha hatalı). 1 m'de medyan hata **3.5 cm**; **2.8–26 cm** çarpışma koridorunda yerdeki **3–4 cm alüminyum profiller** bile temiz yakalanıyor, parlak zeminde sıfır yanlış fren.
  - Ön yüz **10–15 FPS** (fren + **canlı AR Occlusion** — gerçek eşya/duvar arkasına gizlenme), tam 360° (4 yüz) **3–4 FPS** (harita, ısınma dengesi).
  - **Ücretsiz DINOv2-GeM (`<0.2 ms`):** DAv2 içinden ek maliyet olmadan 384 boyutlu 360° oda parmak izi çıkarılır (yer tanıma / döngü kapatma adayı).
- **Konum:** **`4×256×256` Tek-LUT Küp Harita XFeat (Apache-2.0)** + **2-Nokta Düzlemsel RANSAC** + **Huber 3-DoF Küresel PnP** + **SE(2) Poz Grafı (`<0.8 ms`)** + Unity `T_map_odom` yumuşatıcı.
  - Düz beyaz duvarda (`<25` inlier) sanal 2D LiDAR PL-ICP sadece yedek yaw olarak devreye girer (sürekli açık tutulmaz).
- **Kamera Yüksekliği (`H_KAM`):** Eski `17.0 cm` yerine Marker 0 ile ölçülen gerçek değer **`18.0 cm`** (`17.93–18.01 cm` → derinlik hatası `5.6 cm → 2.3 cm`). Sadece `durgun_net` karelerde sürekli oto-kalibre edilir.
- **Dinamik Gövde/Anten Maskesi (`~0.5 ms/kare`, elle çizim yok):** İlk 5–10 hareketli karede öğrenir, sonra 1 FPS koruma moduna geçer. Hareketli karelerde sabit kalan `((Z < 0.50 m & yükseklik > 3 cm) VEYA (Z < 0.29 m))` piksellerini maskeler → arka plaka, antenler ve kablo tam maskelenir, düz zemin korunur, XFeat hatası düşer.
- **ArUco (18×18 cm, Theta S 1280×720):** ID tanıma ~2.5–2.8 m, hassas konum **≤1.7–1.8 m** (`>2.5 m` sadece yön açısı). OpenCV'nin temiz (`belirsiz=False`) okuduğu her karede yumuşak çapa olarak kullanılır.

## Gerçek Kayıt Ölçüm Sonuçları (85 Kare, 1.3 FPS)
| Senaryo | Tüm Kayıt Medyan | 65 sn Dönüş Medyan | Not |
|---|---|---|---|
| İlk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 KAPALI)** | 12.2 cm | 33.4 cm *(14.4°)* | Son kare 50.8 cm |
| İlk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 AÇIK)** | **9.1 cm** | **13.7 cm** *(6.4°)* | 12 LC; Kare #72'de `27.7 → 7.4 cm` (`#73`'te `3.4 cm`) |
| **GERÇEK HİBRİT** *(ArUco çapa + XFeat + DINOv2)* | **2.1 cm** | **4.1 cm** *(0.4°)* | 35.6 sn kör turda biriken `15.8 cm` → ilk görüşte `2.4 cm` |
| **Kayıp Robot** *(sıfır ArUco, sıfır önceki konum, 12 kare hafıza)* | **%100 (15/15)** | — | Tek geçiş hafıza yetiyor; en temiz kareler `7.8–14.3 cm` |

*(Not: Eski telefon `ev.json`'ında Marker 0–2 mesafesi gerçek `3.26 m` yerine `2.90 m` kaydedilmişti. 15 FPS gerçek akışta 35–60 sn kör tur kaymasının `<5 cm`'ye inmesi ve 3–4 FPS vs 15 FPS DAv2 farkı sahada ölçülecek.)*
