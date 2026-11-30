# ARobot — Otonom Keşif, Çift Katmanlı Haritalama ve Aktif SLAM Altın Mimarisi

> **Kaynak:** 30 Kasım 2026 Gemini Deep Research raporu (31 sayfa, 54 kaynak, 2023–2026 robotik literatürü + fiziksel gecikme/bulanıklık modeli + 100 düğümlü SE(2) GNC-DCS simülasyonu).
> **Hedef Donanım:** Ricoh Theta S (`1280×720 @ 15 FPS`, ~3.46 px/°), Jetson Nano 4GB (5W ince uç) + Arduino (enkodersiz/IMU'suz açık çevrim PWM), Mobil Unity 6.3 LTS URP + Burst/Jobs (Samsung S21+ Exynos 2100 + genel Android/iOS, ROS'suz / CUDA'sız).

## 1. Dört Ana Bileşen ("Altın Mimari")

1. **Keşif ve Yerel Kontrol:**
   - **İskelet Topolojik Grafik (STG / Budanmış GVG, `d_prune = 0.25 m`)** + **Monoküler Belirsizlik-Odaklı NBV** (yalnız bilinmeyen değil, `> 1.5 m` uzaktan zayıf görülmüş `0.15 < |L| < 1.2` hücreleri de ikincil hedef alır) + **Aktif SLAM** (`D_drift > 6.0 m` veya `Θ_drift > 360°` eşiğinde en yakın DINOv2-GeM hafıza düğümüne / ArUco'ya dönüp kaymayı sıfırlar).
   - **5 Durumlu Sıfır-Pinpon FSM:** `LOCAL_BRANCH_EXPLORE`, `APPROACH_AND_STEP`, `ACTIVE_LOOP_CLOSE`, `DEAD_END_ESCAPE` (arka 360° `> 0.25 m` doğrulanıp ~15 cm geri çekilme), `EXPLORATION_COMPLETE`. Histerezis: aktif hedef `%35` (`B_curr = 1.35`), aynı dal `%25` (`B_branch = 1.25`), başarısız hedef kara listesi (`r = 0.35 m`, `120 sn`).
   - **72-Sektör VFH+ (`5°/sektör`, `R_inf = 0.22 m`, min geçit `≥ 0.48 m`) + Sönümlü Adım-ve-Gör (Damped Step-and-See):**
     - `v ≤ 0.15–0.18 m/sn` (200 ms gecikmede kör ilerleme `3.0–3.6 cm`), `ω ≤ 30°/sn` (`1/60 sn` pozlamada `1.7 px` bulanıklık — XFeat sınırı `3.5 px`).
     - `|err_yaw| > 15°` dönüşlerde **Arduino yerel zamanlayıcılı mikro-darbe** (`PULSE(sol, sag, ms)` ~10–15° darbe + `250 ms` duraksama) → Wi-Fi gecikmesi aşım ve bulanıklık üretmez.
     - **Görsel Takılma (`STALL_DETECTED`):** Ardışık 3 sürüş komutunda BEV+XFeat hareketi `< 1.5 cm` ve `< 2°` ise motorları kesip `DEAD_END_ESCAPE`'e geçer.

2. **Kenar-Filtreli Sanal 360° LiDAR + Çift Katmanlı 2B Alt-Harita + Keyframe 3B Meshlet:**
   - **Uçan-Piksel (Flying-Pixel) Filtresi:** Depth Anything V2 çıktısında `5×5 Sobel` gradyanının üst `%95` dilimi (`radius = 3` genişletilmiş) projeksiyon dışı bırakılır.
   - **Mesafe-Belirsizlik Ağırlığı:** `w(r) = exp(-0.5 * (max(0, r - 1.2) / 0.65)^2)` (`≤ 1.2 m`: `1.00`, `1.5 m`: `0.90`, `2.0 m`: `0.47`, `2.5 m`: `0.14`, `3.0 m`: `0.02`).
   - **Yükseklik-Katmanlı Çift 2B Izgara (`4 cm/hücre`, `20×20 m` ≈ `977 KB/katman`):**
     - **Katman A (`z ∈ [8 cm, 35 cm]`, duvar/masa/yürüyen insan):** Tam DDA serbest-uzay oyması (`l_occ = +0.85`, `l_free = -0.45..-0.60`); yürüyen ayak 2–3 saniyede silinir.
     - **Katman B (`z ∈ [1.5 cm, 8 cm]`, `r ≤ 1.30 m`, 2–4 cm alüminyum profiller/kablolar):** Katman A duvar ışınlarıyla **ASLA oyulmaz**; yalnızca aynı hücrede düz zemin (`z < 1.5 cm, r ≤ 1.30 m`) gözlemlendiğinde boşaltılır.
     - Planlama haritası: `max(Katman A, Katman B)`.
   - **Öncül-Kovaryanslı 2-Seviyeli CSM + Bilineer Gauss-Newton (`r ≤ 1.50 m`):** Pencere `±15 cm @ 3 cm`, `±6° @ 1.5°`; geometrik yozlaşma (koridor) koruması (`min_eig(H_scan) > eşik`) ve maks düzeltme `±4 cm / ±2°`.
   - **3B Oda Yüzeyi:** CPU Voxblox (`227 ms`) ve CUDA-kilitli nvblox yerine **Alt-Haritaya Bağlı Keyframe 3B Meshlet** (`64×64 × 4` yüz, her `0.40 m` veya `25°` net duraklamada). Döngü kapanınca sadece alt-harita `Transform` matrisleri güncellenir.

3. **4 Kapılı Döngü Kapatma + Kademeli GNC-DCS SE(2) Poz Grafiği (ROS'suz, `1.5–3.0 ms`):**
   - **4 Kapı:** (1) `DINOv2-GeM` `cos_sim > 0.78` Top-3 (`≥ 15` KF eski), (2) `360° XFeat + RANSAC` (`inlier ≥ 35`, `ratio ≥ 0.35`), (3) Eski dondurulmuş alt-haritayla 2B CSM (`skor ≥ 0.65`), (4) İkili Tutarlılık Maksimizasyonu (`PCM`).
   - **GNC-DCS Tavlama Çizelgesi:** `Φ = [500, 50, 10, 2, 1]`, `s_ij(Φ) = min(1, 2Φ / (Φ + χ²))`, `Ω_eff = s² · Ω`.
   - **Neden Sabit `Φ = 1` DCS Yetmez?** 100 düğümlü simülasyonda (25.12 cm kayma, 2 gerçek + 1 ağır yanlış döngü): sabit `Φ = 1` gerçek döngüleri de bastırıp hatayı sadece `%3.2` (`24.32 cm`) düşürürken, **GNC-DCS** yanlış döngüyü `s² = 0.0000` ile silip gerçek döngüleri `1.0000` ile kapatarak hatayı **`-%72.5` (`6.90 cm`)** düşürür.
   - **Alt-Harita Boyutu:** Her `2.0 m` veya `20` anahtar karede bir alt-harita dondurulur; optimizasyon sonrası dondurulmuş alt-haritalar bilineer harmanlanır.

4. **Saf Dönüş Kapılı Sıfır-Akış Gövde Maskelemesi (Derinlik-Sonrası, Tek Seferde Kilitli):**
   - PWM'e sıfır güven! Başlangıçta 6 mikro-darbeli saf dönüş (`~15°`), yalnız görsel kapı (`|Δθ_XFeat| ≥ 10°`, `inlier ≥ 0.60`, `n_inliers ≥ 80`, `|Δt| < 2 cm`) açıldığında piksel oyu:
     - 15 cm duvar bile `≥ 34.6 px` kayarken yalnızca şasi/anten `0.0 px` sabit kalır (`err_static < 12` ve `err_world > 2.8 * err_static + 8`).
   - 6 dönüşün `≥ 5`'inde oy alan alt-yarımküre/anten pikselleri `morph_close(3×3) + dilate(4 px)` ile `M_ego` olarak **kalıcı kilitlenir** ve diske kaydedilir.
   - **Kritik Kural:** Depth Anything V2 **her zaman ham (maskesiz)** görüntüde çalıştırılır; `M_ego` maskesi **derinlik çıkarımından SONRA** uygulanır (öncesinde siyaha boyamak sahte yüksek kontrastlı duvar yaratır).

## 2. Unity 6.3 LTS (Burst/Jobs) Aşamalı Uygulama Fazları
1. **Faz 1:** Arduino `PULSE(sol, sag, ms)` yerel zamanlayıcılı mikro-darbe + 6 adımlı saf-dönüş görsel `M_ego` gövde maskesi kilidi.
2. **Faz 2:** `5×5 Sobel` uçan-piksel filtresi + Çift Katmanlı (`Katman A + Katman B`) `4 cm` 2B Alt-Harita + Gauss mesafe ağırlığı.
3. **Faz 3:** Öncül-kovaryanslı 2-seviyeli CSM + 5-iterasyonlu bilineer Gauss-Newton + Alt-Haritaya bağlı Keyframe 3B Meshlet.
4. **Faz 4:** 4 Kapılı Döngü Kapatma + Arka Plan GNC-DCS SE(2) Poz Grafiği (`Φ: 500→1`, Block-Jacobi PCG 30 iterasyon) + ArUco unary faktörleri.
5. **Faz 5:** Budanmış STG Topolojik Planlayıcı + Düşük Güvenli (`> 1.5 m`) NBV + Aktif SLAM FSM + 72-Sektör VFH+ & Sönümlü Step-and-See.
