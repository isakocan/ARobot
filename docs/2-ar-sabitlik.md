# Parça 2 — AR'nin görüntüde sabit durması (Telefonda birleştirme)

Son güncelleme: 9 Aralık 2026. **Kararlar verildi — uygulama/kodlama aşamasına hazır.**

Etiketler: **karar** · **çalışıyor** · **öneri** · **açık** · **bırakıldı**

## Amaç

Parça 1'de kanıtlanan hattı (15 fps ArUco + boşlukta ucuz CPU odometri + mesafe-ağırlıklı SE(2) birleştirici + `MiDaS-V2` Mali-G78 GPU derinlik) **Samsung S21+ Unity 6.3 URP** içinde tek bir kilitli akışta birleştirmek.

> Poz ve derinlik doğrudan telefonda, çözülen o video karesinin üstünde hesaplanacağı için ağ kaynaklı video–poz senkron sorunu ortadan kalktı (**karar**).

---

## Verilen kararlar (5 Ara 2026)

### 2.1 Kamera görünümü ve 360° bakış (karar)
- **Bırakıldı:** Equirectangular + skybox çizimi, küçük ekranda dikiz aynası.
- **Karar:** Ana ekran düzleştirilmiş geniş **ön görüş (~95–100°)**.
- **360° kamera avantajı (karar):**
  - Telefon **jiroskobu** ile telefonu sağa/sola/yukarı çevirince 360° etrafa bakma (VR hissi).
  - Ekranda **kaydırma** ve **tek tuş arkaya bak** desteği.
  - **Bluetooth Gamepad (Xbox kumandası + telefon klipsi)** desteği (Sol analog = robot sürüşü, Sağ analog = 360° bakış, tetikler = fener/UV/eylem; dokunmatik kontrolle de oynanabilir).
  - Kullanıcı hangi yöne bakıyorsa `MiDaS-V2` derinliği de yalnızca o baktığı tek düz yüzde (`256×256`, 22 ms GPU) çalışır → sıfır ek yük.

### 2.2 Kamera kalibrasyonu (karar)
- **Karar:** Mevcut `teta_geometri.py` eşit uzaklıklı lens modeli 72 sn küp doğrulamasında temiz oturduğu için baştan ağır dama tahtası / Kalibr (Double Sphere) yapılmayacak. Mevcut model + tek seferlik düz zemin eğim ayarıyla başlanır; yalnızca gerçek telefonda kenar kayması görülürse dama tahtasına geçilir.

### 2.3 Aynı kareye kilitli akış & Native köprü (karar)
- **Akış (S21+):** Jetson 4 Mbit H.264 → Android `c2.exynos.h264.decoder` (`KEY_LOW_LATENCY = 1`, **`KEY_OPERATING_RATE` yasak**) → çözülen kare üzerinde:
  1. **Native C++ (OpenCV Android):** 15 fps ArUco (`M0–M7`, temporal IPPE) + boşlukta ucuz CPU odometri (Faz Korelasyonu + BEV LK + 4 satır anten maskesi) + mesafe-ağırlıklı SE(2) birleştirici.
  2. **LiteRT Mali-G78 GPU:** `MiDaS-V2` (`256×256` FP16, ~22–24 ms; hareketli/bakış değişince 15 fps, durgun 0 fps).
  3. **Unity 6.3 URP:** 60 fps UI + yeni kare geldikçe kilitli **15 fps** AR dünya çizimi.

### 2.4 3D fener shader'ı (karar)
- **Bırakıldı (9 Ara 2026):** Dikey engel örtmesi (`y > 9 cm`, piksel piksel kesme). MiDaS dik yüzeylerde güvenilir değil. Yerine 2.6 (açık zemin örtme kuralı).
- **Yapay karanlık + 3D Fener / UV:** `MiDaS-V2` metrik derinliğinden beslenen dairesel fener hüzmesi ve UV mor yansıma + kontak gölge.

### 2.5 Kayıttan oynatma test tezgâhı — **Parça 2 bitti ölçütü** (karar)
- Robotu açmadan `oda_15fps` kaydını Unity'de S21+ telefonda canlı akış gibi oynatıp üstüne sanal 3B küp + açık zemin örtmesi (2.6) + 3D fener oturtmak.
- Telefonda 15 fps akıcı, kaymasız ve ısınmadan çalıştığı görüldüğünde Parça 2 kapanır.

### 2.6 Açık zemin örtme kuralı (karar, 9 Ara 2026)
- **Karar:** Sanal nesne piksel piksel değil, bütün olarak örtülür. Bir eşyanın arkasında kalırsa 0,4 sn'de yavaşça solar, açığa çıkınca yine yavaşça belirir.
- **Neden:** MiDaS-V2'nin sağlam verdiği tek şey ~2 m'ye kadar zemin (simde 0,94–1,02 kat). Dik yüzeylerde 0,4–8 kat yanılıyor. Gerçek kayıtta 1,9 m'deki forklift arkasındaki duvardan ayrılmıyor.
- **Nasıl çalışır:**
  - Zemin geometrisinden her karede güncellenen kuşbakışı harita tutulur. Zemin boş, eşyanın zemine değdiği yer dolu sayılır (4 cm hücre).
  - Harita ya da canlı görüntü (ayaktan derinlikli sıralama) "arkada" diyorsa nesne solar. Harita robot kımıldamadan altı boş eşyayı (kanepe) bilemediği için canlı görüntü de kullanılır.
  - Yaratık eşyaya yaklaştıkça solar, içine girip kaybolur.
  - Robottan 1,6 m'den uzaklaşan nesne solar, 2 m'de yok olur.
- **Oyundaki karşılığı (karar):** Yaratık yalnız açık zeminde dolaşır, eşyaya ya da duvara girip çıkar. Eşya yalnız açık zemine bırakılır, robot uzaklaşınca kaybolur ("yaratık almış"). Sinyal kulesi ArUco işareti açıkça görünürken konur. Ayrıntı `oyun-kararlar.md`.
- **Ölçüm** (`tools/sim_ortme/SONUC.md` son bölüm, 1,6 m içi):
  - Simde bırakılan eşyalarda yanlış kare yok. Yaratıktaki yanlışların çoğu eşyaya girip çıkarken solmanın birkaç kare erken ya da geç olması.
  - Gerçek kayıtta (`oda_15fps`) 1088 karede yanlış solma yok. Bu kayıtta yakında bir eşyanın arkasına geçme örneği yok, o durum yalnız simde ölçüldü.
- **Açık:** Telefondaki işlem maliyeti ölçülmedi. Unity'ye eklenmedi. Ayar değerleri (eşikler, süreler, 1,6–2 m) telefonda denenince değişebilir.

---

## Ayrıntı kaynağı
- `arsiv/ar-world-locked-mimari.md`: Exynos 2100 MediaCodec bayrakları, Unity 6.3 URP RenderGraph (`AddRasterRenderPass`), OpenCV → Unity eksen dönüşümü ayrıntıları.
