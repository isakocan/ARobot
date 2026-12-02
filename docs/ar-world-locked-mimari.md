# ARobot — Fiziksel İşaretçi & Yere Çivili (World-Locked) AR Mimarisi

> **Kaynaklar:** 1–2 Aralık 2026 tarihli iki Gemini Deep Research raporu (3D Fiziksel İşaretçi Tasarımı + Unity 6.3 URP / Android MediaCodec / Jetson Nano 5W World-Locked AR Mühendislik Rehberi).
> **Hedef:** Ricoh Theta S (`1280×720 @ 15 FPS`, `~3,46 px/°`, `h ≈ 18 cm`), Jetson Nano 4 GB (5W), Samsung S21+ (Exynos 2100 / Mali-G78, Unity 6.3 LTS URP) üzerinde yere doğrudan oturan AR nesnelerinin hareket ve dönüşlerde kaymadan/titremeden sabit durması.

---

## 1. Fiziksel İşaretçi (3D Oyun İstasyonu) Kararı
- **Neden düz kağıt küçültülemez?** `18×18 cm` düz ArUco kağıdı bile 2 m'de `%29,1` ters dönme (*pose-flip*) yaşar; `10×10 cm`'ye inince `%60,8` flip ve `5,79 cm` RMSE olur. `AprilTag Circle21h7 / Custom48h12`, `STag`, `RUNE-Tag`, `CylinderTag`, `Seedmarkers`, `DeepTag` gibi yoğun/ağır sistemler `3,46 px/°` + 5W bütçesinde 10–12 cm'de 2 m'den çalışmaz.
- **Seçilen Konsept (A — Runik Monolit, Pilsiz 4 Yüzlü Pahlı Obelisk):**
  - **Geometri:** `12×12 cm` taban, `18 cm` boy, hafif daralan (`~82°`) 4 dik/pahlı yüz; okuma bandı yerden `6–20 cm`; tepede tavan parlamasını kesen `8–10 mm` mimari saçak; tabanda gömülü ağırlık (M12 somun/pul) + kaymaz silikon ped.
  - **3D Baskı:** Mutlaka **mat (matte) PLA** (parlak/silk yasak), sıfır çıkıntılı gömme (*flush inlay* veya *pause at Z* tak-çıkar plaka), 1 bit mat beyaz *quiet zone*.
  - **Desen & Çözücü:** Hızlı prototip için **ArUco 4×4_50** (`11–12 cm` yüz), `2,0–2,5 m` uzun menzil + düşük frekans estetiği için **LFTag 3×3** veya **TopoTag 3×3**. Görünen tüm yüzler tek bir **`solvePnP(SQPNP)`** çağrısında çözülür → 2 m'de **`2,28–2,31 cm` konum, `2,27°–2,48°` açı, `%0` flip**.
  - **360° Bearing Nirengisi & Sıfır-Mezura Kurulum:** 10–15 sn kurulum turu + `SE(2)` Poz Grafı ile 4–6 istasyon otomatik haritalanır. Açık odada 2+ kule eşzamanlı görününce `0,20 px` merkez hatası `0,20 cm` yanal kararlılık verir.
  - **Opsiyonel İleri Aşama:** Yalnızca Ana Üs (Base) kulesine veya modüler üst başlığa 5 difüzörlü LED takımyıldızı (`1,4 cm`, `1/250 s` enstantane).

---

## 2. 0 ms Diferansiyel Gecikme — Frame-Locked AR Senkronizasyonu
- Kaymayı (*swimming*) yaratan toplam ağ gecikmesi değil, **video karesi ile AR kamera pozu arasındaki zaman farkıdır** (1 kare = `66,7 ms` sapma, `90 °/s` dönüşte `20,8 px` kayma üretir).
- **Jetson Nano 5W Hattı:** NVMM sıfır-kopya `nvjpegdec → NV12 → nvv4l2h264enc (profile=0, poc-type=2, idrinterval=30, 4 Mbit)` + renk dönüşümsüz `GRAY8` (Y-düzlemi) ham dalında CPU marker tespiti + `SQPnP`. Her kare atomik paketle `[frame_id, motor_cmd, detections, H.264 AU]` olarak yollanır. (Sürekli kodlamada aktif 5V fan önerilir.)
- **Android Exynos 2100 (`c2.exynos.h264.decoder`):**
  - `KEY_LOW_LATENCY = 1` + Exynos düşük gecikme anahtarları (`vendor.rtc-ext-dec-low-latency.enable = 1`, `vendor.sec-dec-output.delay = 0`, fallback ile). **`KEY_OPERATING_RATE` KESİNLİKLE EKLEME (Exynos'ta crash üretir!).** `WIFI_MODE_FULL_LOW_LATENCY` kilidi alınır.
  - `queueInputBuffer(..., ptsUs = frame_id * 1000L)` → çıkışta mutlaka `releaseOutputBuffer(outIdx, true)` (nanosaniye overload'ı KULLANMA!) → `SurfaceTexture.getTimestamp() / 1_000_000L == frame_id` ile kesin 1:1 kilit.
- **Unity 6.3 URP Çift Hızlı Çizim & Yarış Önleme:**
  - `3–4` yuvalı **Değişmez `FrameSlot` Ring Buffer** `{frame_id, videoTexSlot, cameraPoseSE2, depthTexSlot, affineAB}` (OpenGL ES 3.2 FBO blit veya Vulkan açık RGBA8 kopya; `GL_TEXTURE_EXTERNAL_OES` doğrudan örneklenmez).
  - **`60 FPS UI + 15 FPS Kilitli AR Dünya`:** `Application.targetFrameRate = 60`; 3D AR kamerası `enabled = false`, yalnızca yeni `FrameSlot` geldiğinde `ARWorldRT`'ye çizilir (`4×` 3D GPU tasarrufu). 60 FPS ekran kamerası `ARWorldRT`'yi BackBuffer'a aktarıp üzerine 60 FPS kokpit UI + 2D haritayı çizer. *(IMU'suz 60 FPS ATW/ASW warping 18 cm'de 5 px paralaks yırtılması ve rubber-banding ürettiği için KULLANILMAZ.)*

---

## 3. Çift Balık Gözü → Unity Piksel-Altı Hizalama
- **Equirectangular + Skybox İPTAL:** Theta S iki lens arası taban mesafesi `24,14 mm` (0,5 m'de `4,8–9,6 px` paralaks). Birincil AR kamerası doğrudan **Ön Lens optik merkezine (`Cam_Front`)** sabitlenir → ön yarımkürede `0,3 m`'ye kadar sıfır paralaks.
- **5 Aşamalı Kalibrasyon:**
  1. **Double Sphere (DS) Intrinsics** (Kalibr `--models ds-none` / Basalt, `<0,4 px` RMSE; `190°` lens için trigonometrisiz kapalı-form unprojection, shader'da ucuz).
  2. **Lensler Arası 6-DoF (`T_front←back`)** (`CALIB_FIX_INTRINSIC` + 360° oda demet dengelemesi).
  3. **Statik Zemin (`h_cam`, `pitch_0`, `roll_0` < `0,1°`):** 18 cm'de `+0,5°` pitch hatası 2 m'de `+21,6 cm` zemin kayması üretir → ChArUco + kulelerle tek seferde kilitlenir.
  4. **OpenCV → Unity Dönüşümü:** `S = diag(1, -1, 1)` ile `R_Unity = S R_CV S`, `t_Unity = S t_CV`; shader'da `v_cv = 1.0 - uv.y` ve `(u + 0.5) / W`.
  5. **Rolling Shutter Koruması:** Dönüş hızı `≤ 75–90 °/s` sınırlanır (veya yüksek oda ışığı / `1/120–1/250 s` enstantane).

---

## 4. Hareket Halinde Yere Çivili Stabilite & Soft Occlusion
- **Filtre (`1€ Filter` YASAK → `SE(2) EKF`):** `1€ Filter` 15 FPS'te `159 ms` faz gecikmesiyle `90 °/s` dönüşte `49,6 px` sürüklenir.
  - **Sert Düzlem Kilidi:** Durum yalnızca `[x, z, yaw] ∈ SE(2)`; `y = 0`, `pitch = pitch_0`, `roll = roll_0` sabit kilitli (`1°` PnP eğim gürültüsü 2 m'de `48,5 cm` kayma yapar).
  - **Füzyon:** Zemin homografisi (`h_cam = 18 cm`) ölçekli **XFeat VO** + **Motor Komutu ZUPT** (`v_cmd == 0, ω_cmd == 0` ve optik akış `<0,8 px` → `σ_p = 0,8 mm` durgun titreme sıfır) + **Uyarlamalı Çok-Kuleli Marker** (tercihen 2D kerteriz açıları) + **Mahalanobis elemesi** (`d²_M > 16` red, `6–16` Huber). Benzetim sonucu: durgun `0,69 cm`, sürüş `0,92 cm`, dönüş+kesinti `0,70°`.
  - **Sıçrama Maskeleme (`ΔT_vis`):** Tek karede `>0,5 cm` / `>0,3°` düzeltme görsel ofsete alınıp hareketliyken `τ = 0,20 s`, durgunken `τ = 0,80 s` üstel sönümlemeyle eritilir.
- **Unity 6.3 URP RenderGraph Grounding:**
  - **AI Çalışma Zamanı:** Android 15'te NNAPI deprecated → **LiteRT (`play-services-litert`, CompiledModel + OpenCL/OpenGL GPU delegesi)** veya **ONNX Runtime Mobile** (native arka plan thread'i; Unity Sentis ana thread'i bloklayabildiği için kaçınılır).
  - **Huber IRLS Metrik Derinlik (`<0,1 ms`):** DAv2 Small (`252×252`) her karede analitik zemin + görünür kule çapalarıyla (`4×` ağırlık) ters-derinlik uzayında metrik ölçeklenir + EMA yumuşatma.
  - **RenderGraph Pass (`AddRasterRenderPass` + `Blitter.BlitTexture`):** `BeforeRenderingOpaques` aşamasında **`3×3 Joint Bilateral Upsampling (JBU)`** ile kenarları RGB'ye kilitleyip `_EnvMetricDepthTex` global yayınlanır *(Mali-G78'de `AddBlitPass` yerine `AddRasterRenderPass` güvenli)*.
  - **Zemin-Ayak Korumalı Soft Occlusion:** Mesafeye ölçekli `_EnvDepthBias` (`0,045–0,06`) + tabanı `y < 6 cm` olan nesnelerde düz zemin gürültüsünün ayakları kesmesini önleyen koruma + yumuşak geçiş (`_SoftBandRatio = 0,03`).
  - **4 Katmanlı Gerçekçilik:** (1) `Contact Blob Shadow`, (2) Soft Occlusion'lı şeffaf `Shadow Catcher`, (3) 360° üst yarımküreden canlı oda ışık yönü/rengi (`2–5 Hz`), (4) Bilinen 4–6 fiziksel kuleye görünmez derinlik-yazıcı (`ColorMask 0, ZWrite On`) kesin occlusion kutuları.

---

## 5. Önden iPhone Pro LiDAR Taraması Kararı: KULLANILMAYACAK
- Bağımsız ölçümlerde tüketici LiDAR mesh'leri `4–17 cm` hata verir; RoomPlan masa altlarını kapalı kutu gibi kapatır; `2–3 cm` harita hizalama hatası + `1°` canlı yaw artığı `0,5–1,5 m` mesafede **`6–15 px` hayalet kenar taşması** oluşturur ve çekilen sandalyeler "hayalet duvar" bırakır.
- Görüntü uzayında çalışan canlı `252×252 DAv2 + Huber IRLS + JBU` (`~1–2 px` kenar keskinliği, sıfır kurulum) oyunda tek occlusion kaynağıdır. (iPhone Pro yalnızca istenirse bitirme raporunda çevrimdışı ölçüm/kıyaslama için kullanılabilir.)
