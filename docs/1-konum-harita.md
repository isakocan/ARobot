# Parça 1 — Konum ve harita

Son güncelleme: 13 Aralık 2026. **Parça 1 kararları ve ölçümleri tamamlandı — Parça 2'ye geçişe hazır.**

Etiketler: **karar** = verildi · **çalışıyor** = kodda var, denendi · **öneri** = araştırmadan geldi, karar değil · **açık** = seçilmedi · **bırakıldı**

## Amaç

AR'nin bu parçadan istediği iki şey:

1. **Her karede (15 fps) robotun pozu** `(x, z, yön)` — hedef **`< 1°` (~3,5 px)** ve **`≤ 3–5 cm`**. Zemin düz, kamera yüksekliği (~18 cm) ve eğimi sabit kilitlenir.
2. **Ön yüz anlık derinlik haritası** — konum/stabillik için **kullanılmaz**; yalnızca yapay karanlıkta 3D mesafe sönümlü fener ışığı, boş zeminde doğma ve eşya arkası örtme (occlusion) için kullanılır.

Kayıtlı 2B oda haritasına, başlangıç kurulum turuna ve görmediğimiz yerde hayalet doğurmaya gerek olmadığına karar verildi (**karar**).

---

## Yeni sade hedef mimari (karar, 5 Ara 2026)

Ağır Mac hattı (XFeat + DINOv2 + 4 yüz DAv2 + 2B harita + bulanıklık kapısı) yerine, **Jetson hafif + bütün beyin Telefonda (Samsung S21+)** mimarisine geçildi:

| Parça | Nerede | Hız | Ne yapıyor | Ölçülen performans |
|---|---|---|---|---|
| **Video + Motor** | **Jetson Nano** (5 W) | **15 fps** | Theta S → donanım H.264 (`1280×720`, 4 Mbit/s Baseline) + UDP motor | %72,5 boş CPU, 142 MB RAM, 31 °C |
| **1. ArUco Tespiti** | **Telefon (S21+)** *(native C++ OpenCV)* | **15 fps** | Yalnızca oyun ID'leri (`M0–M7`), `IPPE_SQUARE` + **önceki kareden ters-dönme seçimi** (*temporal IPPE*). Ayrı bulanıklık kapısı yok | 400 kare H.264 4 Mbit testi: hamla **0,28 cm / 0,40°** fark, algılama kaybı yok (`437 → 453`) |
| **2. Ucuz CPU Odometri** | **Telefon (S21+)** *(native C++ OpenCV)* | **Yalnızca ArUco boşlukta** *(normalde 0 ms)* | Dönüş (`Δyaw`): 360° üst duvar şeridinde Faz Korelasyonu (FFT). İlerleme (`Δx, Δz`): kuşbakışı zemin (`230×230`, 1 px=1 cm) + Lucas-Kanade + 4 satır otomatik anten maskesi *(düz zeminde 2B BEV Faz Kor. yedek)* | Mac CPU: **1,87 ms/kare** (S21+ tahmini ~3–5 ms). 0,5 sn boşluk: **6,5 cm / 2,1°**; 1 sn: **8,9 cm / 3,2°** |
| **3. Poz Birleştirici** | **Telefon (S21+)** | **15 fps** | Dururken kilit (**0 titreme**); ArUco gelince pozu yaslar; 0,2–2 sn boşlukta odometri taşır ve dönüşte farkı ~0,2 sn'de yumuşak eritir; >2–3 sn kör bölgede oyun uyarısı | `< 0,2 ms` CPU. `oda_15fps` 72 sn ön kamera 3B küp testiyle gözle doğrulandı |
| **4. Ön Yüz Derinlik** | **Telefon (S21+ Mali-G78 GPU)** | Hareketliyken **15 fps**, dururken **0 fps** | Tek ön yüz (`256×256`), fener mesafe sönümü + eşya arkası örtme. Maske gerekmez (anten önde kalır) | **`MiDaS-V2` FP16:** S21+ GPU **`22,2 ms`** (45 fps), 45 sn full 15 fps'te **`31,6 → 32,2 °C` (+0,6 °C!)**, RealSense yakın hata **`3,6–6,3 cm`** *(DAv2 252×252 notu aşağıda)* |

### Marker kayıt kuralı (karar)
- Harita resmi tutulmaz; yalnızca 6–8 satırlık **sabit oda koordinat listesi** tutulur (`M0: (0,00, 0,00, 0°)`, `M1: ...`).
- **Sıfır-drift kayıt kuralı:** Yeni bir marker, **yalnızca daha önce kayıtlı bir marker'la aynı 360° karede birlikte göründüğünde** listeye kilitlenir.
- **Menzil & yerleşim:** `18×18 cm` düz ArUco → `≤ 1,8–1,9 m` hassas, `~2,6–2,8 m` ID/yön (`20×20 cm` A4 ile `~2,0 m / ~3,0 m`). İki marker arası **`3,5–4,5 m`** olunca robot ortada ikisini birden görüp çift kilit yapar.

---

## Çalışan konum motoru (13 Ara 2026, yalnız Windows)

`native/araki_konum/araki_konum.cpp`: ArUco işaretleri + zemin odometrisi tek süzgeçte (EKF) birleşir, işaretlerin yeri de süzgecin içinde iyileşir. Motor komutundan yol ya da dönüş tahmin edilmez. Tek istisna (**karar**, kullanıcı, 14 Ara): motorlar duruyorsa **ve** kamera da neredeyse hareket görmüyorsa konum sabit tutulur, dururken titreme azalsın diye.
- **Kayma (ekranda, medyan):** 13 Ara canlı kaydı 16,6 → 4,0 px, `oda_15fps` 25,3 → 2,3 px. Titreme dururken 4,31 → 1,95 px, giderken 5,27 → 2,78 px.
- **İşaretsiz yol:** 29 sn hiç işaret görmeden dönüşte ~12 cm hata (eski yol 3 sn'de donuyordu).
- **Güven:** sabit süreden değil süzgecin belirsizliğinden hesaplanır (0,07-0,28 arası 1'den 0'a iner). "Sinyal zayıf" uyarısı böylece birkaç saniyelik işaret kaybında çıkmaz.
- **Kamera:** yükseklik 18,15 cm, eğim yan 2,05°, ileri 0,30° (`tools/konum_olcum/zemin_kalibre.py`).
- **Tur başı eğimi (16 Ara):** eğim artık son turlarda öğrenilen değerden başlar ve yavaş değişir. Eski motor tur başında 3°'ye kadar yanlıştı, kule bu yüzden havada görünüyordu. Altı turda ilk 5 sn hatası ~3° → ~0,9°.
- **Sarsıntı süzgeci (16 Ara):** ileri geri giderken gövde sallanması ayrı küçük bir süzgeçle izlenir. İşaretin görüntüdeki oynaması giderken 0,291 → 0,083°, dururken 0,246 → 0,103°. Son konum farkı ≤0,8 cm.
- **Ölçüm:** `tools/konum_olcum/`. **Derleme:** `native/araki_konum/derle_windows.bat`. Android: `derle_android.bat`.
- **Emin değilken öğrenme (26 Ara, yalnız Mini Pist):** kapı şart olmayan oyunda robot yerinden emin değilken de yeni işaret öğrenilir (`serbest()`), belirsizlik işarete taşınır. Stillhouse yolu değişmedi. Sınama `tools/hizli_oyun/isaret_dene.py`.

## Alt adımların son durumu

### 1.1 Kamera modeli ve kalibrasyon
- **Çalışıyor:** eşit uzaklıklı balık gözü modeli (`teta_geometri.py`), kamera yüksekliği `~17,2–18 cm`.
- **Kritik not (Parça 2 başında yapılacak):** 18 cm yükseklikte `0,5°` eğim hatası 2 m'de `~21 cm` zemin kayması yapar. Düz zeminde 1 kez hassas eğim/lens kalibrasyonu yapılıp sabitlenecek ve Theta S mekanik olarak sallanmayacak.

### 1.2 Odometri (kısa boşluk köprüsü) — **karar**
- **Karar:** `360° Üst Şerit Faz Korelasyonu (yaw)` + `Kuşbakışı BEV Lucas-Kanade (dx, dz)` + 4 satır otomatik anten maskesi.
- **Kayıt ölçümleri (`oda_15fps_gt`, 1075 kare, XFeat/DAv2 YOK):**
  - Toplam süre: **`1,87 ms/kare`** (Mac CPU).
  - 1,0 sn sıfır-marker boşlukları: durgun `0,6 cm / 0,2°`, sadece dönme `5,4 cm / 2,7°`, sadece ileri `10,9 cm / 3,2°`, hibrit (ileri+40° dönüş) `18,4 cm / 6,6°`.
  - ArUco temiz göründüğü karelerin ~%90'ında **hiç çalışmaz (0 ms)**.
  - *Not:* Antenleri şasi altına yatırmak donanımsal olarak mümkün olmadığı için BEV içindeki 4 satırlık otomatik anten maskesi korunur.

### 1.3 İşaretler / marker'lar — **karar (biçim açık)**
- **Karar:** 4 yüzlü ağır kule yerine öncelikle **1 yüzlü düz duvar/kenar marker'ları** (veya gerekirse 2 yüzlü köşe); `M0–M7` sabit ID filtresi + önceki kareden ters-dönme (temporal IPPE) seçimi + aynı karede ortak görüşle kayıt.
- **Açık:** Kesin boyut (`18×18 cm` vs `20×20 cm` A4) ve ev içi nihai yerleşim (3D kuşbakışı ev simülatörüyle denendi).

### 1.4 Kayma düzeltme ve birleştirme — **karar**
- **Karar:** Ağır SLAM / poz grafı yok. **SE(2) EKF + aykırı (uzak marker) eleme + durgun kilit (ZUPT) + ~0,2 sn yumuşak sıçrama eritme** yeterli (Parça 2'de Unity/native C++ içine yazılacak).

### 1.5 Anlık ön yüz derinlik (örtme & fener için) — **karar (MiDaS-V2 varsayılan)**
- **S21+ (`Exynos 2100 / Mali-G78`, Android 15) gerçek cihaz ölçümleri (5 Ara 2026):**
  - **`MiDaS-V2` FP16 (`256×256`, 66 MB):** Mali-G78 GPU **`22,2 ms`** (138/138 katman GPU'da), 45 sn kesintisiz **15 fps**'te **`24,3 ms` medyan** ve sıcaklık **`31,6 → 32,2 °C` (+0,6 °C)**. RealSense D435'e göre tüm oda `10,0 cm`, yakın (`<1,5 m`) `6,3 cm` hata.
  - **`MiDaS-V2` INT8 (`256×256`, 17,7 MB):** Mali-G78 GPU **`23,7 ms`**, CPU **`46,0 ms`**.
  - **`DAv2 Small` (`252×252`, 99,4 MB):** Kenar keskinliği daha yüksek (ince koltuk ayakları dahil), ancak LiteRT TFLite GPU delegesi ViT'in 3B `CONCAT` tensöründe hata verdiği için S21+ GPU'da açılamadı; CPU'da **`222 ms` (4,5 fps)**.
- **Oyundaki hız (16 Ara):** hareketliyken PC'de ~7 Hz, telefonda ~5 Hz, dururken 3 ve 2 Hz (eskiden 3 ve 1 Hz). Telefondaki ısı ve 30 fps etkisi robotlu turda ölçülecek.
- **Karar:** Varsayılan olarak sıfır ısınma ve 15 fps GPU hızıyla **`MiDaS-V2` (`256×256` FP16)** seçildi. İleride daha keskin kenar istenirse `DAv2 252×252` ONNX Runtime GPU veya 4D yama ile denenebilir — mimari değişmez.

### 1.6 Hat nerede çalışacak — **karar**
- **Jetson Nano:** Yalnızca 15 fps H.264 video + motor kontrolü.
- **Telefon (Samsung S21+):** ArUco (C++ OpenCV, 15 fps) + Ucuz Odometri (C++ OpenCV, yalnızca boşlukta) + Poz Birleştirici + Ön Yüz `MiDaS-V2` (Mali-G78 GPU, 15 fps hareketli / 0 fps durgun) + Unity 6.3 URP.
- **Gerçek zamanlı 15 fps bütçesi (`66,7 ms`):** H.264 decode ~5 ms + CPU (ArUco + birleştirici) ~10–15 ms + GPU (`MiDaS-V2` ~24 ms + Unity AR ~10 ms = ~35 ms) → **rahatça sığar**.

---

## Mevcut eski kod durumu (referans)
- Eski Mac sunucusu `tools/canli_panel/sunucu.py` (DAv2 4 yüz + XFeat + DINOv2 + 2B harita) hâlâ repoda duruyor; yeni telefon mimarisi Parça 2'de native C++ + Unity tarafında kurulacak.

## Bırakılanlar

| Yol | Neden |
|---|---|
| **XFeat** | Jetson'da 75 ms GPU; 1,87 ms saf CPU Faz Korelasyonu + BEV LK boşluklar için yetiyor |
| **DINOv2-GeM yer tanıma** | Marker ID'leri yer tanımayı doğrudan yapıyor |
| **Ağır SE(2) poz grafı / SLAM / 2B kayıtlı harita** | Ortak karede marker kaydı + anlık ön yüz derinlik yetiyor; görmediğimiz yerde hayalet doğmayacak |
| **Başlangıç kurulum turu** | Robot gezdikçe ortak karede gördüğü marker'ları otomatik kaydediyor |
| **Ayrı bulanıklık kapısı (`bulaniklik.py`)** | `SAD` kuralı net karelerin %37'sini yanlış eliyordu; gerçek aydınlık kayıtta optik bulanıklık ~%0. ArUco okuyamazsa zaten boş dönüyor |
| **Jetson'da ArUco (6 Hz, 145 ms)** | 4 Mbit H.264 testi algılamayı bozmadı (`0,28 cm` fark); telefonda 15 fps çok daha hızlı ve Jetson serin kalır |
| **4 yüzlü ağır kule (zorunluluk)** | 1 yüzlü düz duvar marker'ları yeterli (gerekirse 2 yüzlü köşe) |
| **stella_vslam / ARCore tarama / iPhone LiDAR / ORB / FCN-ResNet18 / ROS** | Önceki dönemlerde elendi |

## Ayrıntı kaynakları
- `arsiv/yeni-mimari-durum.md`: eski ölçümler
- `arsiv/ar-world-locked-mimari.md`: Unity kare eşleme, EKF, kamera kalibrasyonu ve soft occlusion önerileri (Parça 2 için kullanılacak)
- Veri: `datasets-v1` release (`oda_15fps_gt`, `oda_15fps_5_otonom`, `realsense_d435_kalibrasyon`)
