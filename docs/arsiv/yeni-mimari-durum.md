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
- **Konum (Adım 2.2 15 FPS Güncellemesi):**
  - **Yönelim (Yaw):** `4×256×256` Tek-LUT Küp Harita XFeat (Apache-2.0) + **360° dairesel medyan/1D-RANSAC** *(eski `planar_2pt_ransac`'ın 15 FPS küçük dönüş açılarında işaret çevirme hatası giderildi; 72.3 sn + 360° hızlı spin dahil sıfır ArUco ile **`3.9°`** medyan/final!)*.
  - **Metrik Çeviri (`<2 ms/kare`, ölçek hatası `%0.5`!):** **`H_KAM` analitik kuşbakışı zemin (BEV, 1 px = 1 cm) + DAv2 düz-zemin maskesi + XFeat Δyaw ile dönmeden arındırılmış çift yönlü Lucas-Kanade akışı**. DAv2'nin monoküler duvar ölçek sapmasını (`s = 1.406`) tamamen ortadan kaldırıp **`s = 0.995`** (`7.0 cm` şekil doğruluğu) verir.
  - **Döngü Kapatma & Düzeltme:** Ham L2-normlu `ReLU-GeM-360` + Huber 3-DoF Küresel PnP + SE(2) Poz Grafı (`<0.8 ms`) + Unity `T_map_odom` yumuşatıcı.
  - Düz beyaz duvarda (`<25` inlier) sanal 2D LiDAR PL-ICP sadece yedek yaw olarak devreye girer (sürekli açık tutulmaz).
- **3'lü Tam Otomatik Öz-Kalibrasyon (Elle Ayar Yok):**
  1. **Dinamik Gövde/Anten Maskesi (`~0.5 ms/kare`):** İlk 5–10 hareketli karede öğrenir, sonra 1 FPS koruma moduna geçer.
  2. **Otomatik Kamera Direği Eğimi (`<1 ms`, sıfır marker):** İlk dönüşte 360° XFeat ışınlarının dikey salınımından (`Δr_y = -2·sin(Δψ/2)·(g_z·r_x - g_x·r_z)`) anlık `(Δpitch, Δroll)` çıkarır (kamera açılırken elle oynasa bile kendini düzeltir).
  3. **Otomatik Kamera Yüksekliği (`H_KAM`):** İlk net ArUco gözleminden `durgun_net` karelerde sürekli oto-kalibre edilir (`~18.0–20.7 cm`).
- **ArUco (18×18 cm, Theta S 1280×720):** ID tanıma ~2.5–2.8 m, hassas konum **≤1.7–1.8 m** (`>2.5 m` sadece yön açısı). Jetson'da sıfır-CPU donanım `GRAY8` ham karede çalışır (`belirsiz=False` karelerde yumuşak çapa).

## Gerçek Kayıt Ölçüm Sonuçları

### Adım 1 — 85 Kare (65 sn, 1.3 FPS JPEG)
| Senaryo | Tüm Kayıt Medyan | 65 sn Dönüş Medyan | Not |
|---|---|---|---|
| İlk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 KAPALI)** | 12.2 cm | 33.4 cm *(14.4°)* | Son kare 50.8 cm |
| İlk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 AÇIK)** | **9.1 cm** | **13.7 cm** *(6.4°)* | 12 LC; Kare #72'de `27.7 → 7.4 cm` (`#73`'te `3.4 cm`) |
| **GERÇEK HİBRİT** *(ArUco çapa + XFeat + DINOv2)* | **2.1 cm** | **4.1 cm** *(0.4°)* | 35.6 sn kör turda biriken `15.8 cm` → ilk görüşte `2.4 cm` |
| **Kayıp Robot** *(sıfır ArUco, sıfır önceki konum, 12 kare hafıza)* | **%100 (15/15)** | — | Tek geçiş hafıza yetiyor; en temiz kareler `7.8–14.3 cm` |

### Adım 2.2 — Gerçek 15 FPS Oda Kaydı (1075 Kare, 72.3 sn, `14.86 FPS`, `0` Kayıp, 360° Hızlı Spin Dahil)
*(Jetson Nano 5W canlı yük: `%72.5` boş CPU, `142 MB` RAM, `31°C`, `~3.5 Mbit/s` H.264. `M0–M2` gerçek mesafesi 96 ortak karede tam `3.26 m` doğrulandı.)*

| Yöntem (72.3 sn, ilk 3 sn kalibre → 70 sn SIFIR ArUco) | Tüm Kayıt Medyan | p90 | 70 sn Son Kare (M0) | Yönelim (Yaw) | Ölçek (`Sim(2)`) |
|---|---|---|---|---|---|
| Eski DAv2-PnP (LC kapalı) | 29.2 cm | 65.0 cm | 33.9 cm | 4.9° | `s=1.406` *(16.4 cm)* |
| DAv2-PnP + Çoklu Bakış LBA | 27.7 cm | 61.5 cm | 20.6 cm | 6.7° | — |
| **YENİ: BEV Zemin + DAv2 Düz-Zemin Maskesi + XFeat Yaw (LC=0!)** | **`18.0 cm`** | **`30.1 cm`** | **`7.5 cm`** | **`3.9°`** | **`s=0.995` (`7.0 cm`!)** |
| **Gerçek Hibrit** *(seyrek ArUco + 15 FPS XFeat + 3.75 FPS DAv2)* | **`2.9–5.2 cm`** | `13.3–17.0 cm` | — | **`0.8–0.9°`** | — |

- **DAv2 3.75 FPS vs 15 FPS Doğrulaması:** 360° (4 yüz) harita/SLAM için **3.75 FPS** = 15 FPS ile eşdeğer (%75 GPU/ısınma tasarrufu). Ön engel freninde (`<80 cm`) 3.75 FPS `p95 = 18.3 cm` geç kalıyor → **Ön yüz 10–15 FPS (fren + canlı AR Occlusion), 4 yüz 360° 3–4 FPS** kesinleşti.
- **DINOv2-GeM Merkezleme / Whitening Doğrulaması:** Tek odada çevrimiçi merkezleme (`Top-1: %86.8 → %70.6`) ve oda-içi PCA-whitening (`%15.5`) performansı düşürdü → **Ham L2-normlu `ReLU-GeM-360` (`%86.8` Top-1, `%63.1` Recall@%5FPR)** + sıkı XFeat PnP doğrulaması kesinleşti.
- **Bulanıklık Kapısı 15 FPS Düzeltmesi:** `if donuyor:` sert kuralı 15 FPS'te `%40` keskin dönüş karesini eliyordu; `bulaniklik.py` gerçek optik eşiklere (`SAD > 5.0/6.5`, `Tenengrad`, `R_hv`) geçirildi.
