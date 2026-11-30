# ARobot — Adım 1 Kesinleşen Bulgular & Adım 2 Planı

> **Dal:** `feat/derinlik-xfeat-mimari` · **Tarih:** 30 Kasım 2026  
> Bu dosya, 65 saniyelik (85 kare, 1.3 FPS JPEG) gerçek oda kaydı ve 3 derin araştırma raporuyla doğrulanan tüm kesin kararları ve Adım 2 yol haritasını özetler.

---

## 1. Kesinleşen Algılama & Konum Mimarisi (Adım 1 Tamamlandı ✅)

### Donanım Görev Paylaşımı
| Birim | Görevler | Neden? |
|---|---|---|
| **Jetson Nano 4 GB (5W pil modu)** | 15 FPS USB yakalama + **H.264 (~4 Mbit, 2.4 GHz Wi-Fi dostu)** akış + **3 aşamalı bulanıklık kapısı** + **sıkıştırılmamış ham görüntüde ArUco (18×18 cm)** + motor PWM kontrol | 5W pil modunda ağır modeller ~3 FPS'te tıkanıyor; ham görüntüde ArUco (~%10 CPU) H.264 sıkıştırma kaybını sıfırlar. |
| **Samsung Galaxy S21+ (Snapdragon 888, Unity 6.3 LTS URP)** | Tüm derin öğrenme + SLAM + 2D/3B Harita + AR Occlusion + 60 FPS AR çizimi | NPU + GPU + CPU paralel; Jetson'dan 5–10× hızlı ve AR görüntüsüyle 0 ms senkron. |

### Kullanılacak 2 AI Modeli + Hafif Matematik Yardımcıları
1. **Depth Anything V2 Small (`252×252`, Apache-2.0)** — *Eski `FCN-ResNet18-SUN` (`13×16`) tamamen bırakıldı.*
   - **En optimal çözünürlük:** **`252×252`** (`518×518`'den **4.3× hızlı**; ara boyutlar `308/392/448` hem daha yavaş hem daha hatalı çıktı!).
   - **S21+ NPU hızı:** Ön yüz **~70 FPS**, tam 360° (4 yüz) **~17–18 FPS**.
   - **Çalışma planı:** Ön yüz **10–15 FPS** (anlık fren + **canlı AR Occlusion** — sanal objelerin gerçek kutu/duvar/bacak arkasına gizlenmesi!), tam 360° (4 yüz) **3–4 FPS** (harita, telefon ısınmasın).
   - **Doğruluk (gerçek 1 m ölçüm):** `252×252` ile **3.5 cm** medyan hata; yerdeki **3–4 cm alüminyum profiller** ve masa/sandalye ayakları (`2.8–26 cm` çarpışma koridoru) net ayrılıyor; parlak zeminde sıfır yanlış fren.
   - **Ücretsiz DINOv2-GeM Döngü Kapatma (`<0.2 ms`):** DAv2'nin içindeki DINOv2 ViT-S omurgasından ek maliyet olmadan 384 boyutlu 360° oda parmak izi çıkarılıyor *(Adım 2'de merkezleme/whitening eklenecek)*.
2. **XFeat (`4×256×256` Tek-LUT Küp Harita, Apache-2.0)** — *2024–2026 kıyaslamasında (LiftFeat, ALIKED, SuperPoint, DISK, MASt3R-SLAM, DPVO) en optimal kazanan.*
   - **S21+ hızı:** Tam 360° (4 yüz) **~150–200 FPS** kapasiteli (`~5 ms`) → tüm net karelerde **10–15 FPS**.
   - **Geometri:** Parlak zemin maskeli birim küre ışınları + **Choi-Kim 2-Nokta Düzlemsel RANSAC** + **Huber 3-DoF Küresel PnP** + **SE(2) Poz Grafı (`<0.8 ms`)**.
   - **Koşullu yedek:** Düz beyaz dokusuz duvarda XFeat inlier `<25`'e düşerse sanal 2D LiDAR **PL-ICP** sadece yüksek yaw ağırlığıyla devreye girer (sürekli açık tutulmaz; monoküler ölçek dalgalanması ötelemeyi bozar).
   - **Unity sıfır zıplama:** `T_map_odom` ara matrisi `FixedUpdate` içinde hız-kapılı üstel süzgeç + SLERP ile eritilir.
3. **Otomatik Kalibrasyon & Maske Kuralları (Gerçek Kayıtta Doğrulandı):**
   - **Kamera Yüksekliği (`H_KAM`):** Eski `17.0 cm` yerine Marker 0 ile otomatik ölçülen gerçek optik yükseklik **`18.0 cm`** (`17.93–18.01 cm`). Bu 1 cm düzeltme 1 m'deki derinlik hatasını `5.6 cm → 2.3 cm`'ye düşürdü. Kural: **sadece `durgun_net` karelerde** ArUco ile sürekli oto-kalibre et.
   - **Dinamik Gövde/Anten Maskesi (`~0.5 ms/kare`, ~%0 CPU):** Elle çizim yok. İlk 5–10 hareketli karede hızlı öğrenir, sonra 1 FPS koruma moduna geçer. Kural: hareketli karelerde sürekli sabit kalan **`((Z < 0.50 m & yükseklik > 3 cm) VEYA (Z < 0.29 m))`** piksellerini maskele → arka şasi plakası, iki arka destek çubuğu, kablo halkası ve sonradan öne eğilen anten ucu dahil pikseline kadar maskelenir; düz zemin 22 cm'ye kadar yeşil kalır ve XFeat'teki yalancı sabit noktalar silinir.
   - **ArUco Politikası (18×18 cm, Theta S 1280×720):** ID tanıma ~2.5–2.8 m, 1–3 cm hassas konum **≤1.7–1.8 m** (`>2.5 m` sadece yön açısı / bearing). OpenCV'nin `belirsiz=False` olarak temiz okuduğu her karede (hareketli + durgun) yumuşak çapa olarak kullan (`0.6–2.1 cm` doğruluk!).
   - **Hafıza İhtiyacı:** Aynı yeri tekrar tekrar gezmeye gerek yok; tek bir sakin turda her 0.5–1.0 m'de 1 net 360° anahtar kare (5×5 m oda için ~15–25 kare) tüm odayı hatırlamaya yetiyor.

---

## 2. 85 Karelik (1.3 FPS) Gerçek Kayıt Ölçüm Özeti

| Test Modu *(85 kare, 65 sn, 1.3 FPS)* | Tüm Kayıt Medyan | 65 sn Dönüş Medyan | Son Kare | Not |
|---|---|---|---|---|
| Sadece ilk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 KAPALI)** | 12.2 cm | 33.4 cm *(14.4°)* | 50.8 cm | 0 döngü kapatma |
| Sadece ilk 3 kare kalibre → 82 kare **MARKERSIZ (DINOv2 AÇIK)** | **9.1 cm** | **13.7 cm** *(6.4°)* | **13.7 cm** | 12 LC; Kare #72'de tek hamlede `27.7 → 7.4 cm` (`#73`'te `3.4 cm`) |
| **GERÇEK HİBRİT** *(ArUco çapa + XFeat + DINOv2)* | **2.1 cm** | **4.1 cm** *(0.4°)* | **3.5 cm** | 35.6 sn tamamen markersız tur sonunda biriken sadece `15.8 cm` → ilk görüşte `2.4 cm` |
| **Kayıp Robot** *(sıfır ArUco, sıfır önceki konum, 12 karelik hafıza)* | **%100 (15/15)** tanıdı | — | — | En temiz karelerde `7.8–14.3 cm`, `1.1°–3.1°` |

*(Not: Eski telefon `ev.json` taramasında Marker 0–2 mesafesi gerçek `3.26 m` yerine `2.90 m` kaydedilmişti; telefon taramasındaki `IsaretYoneticisi.cs` 5-gözlem kilidi gerekirse Adım 2'de düzeltilecek.)*

---

## 3. Adım 2 Planı (Robota Bağlanınca Yapılacaklar)

1. **Jetson Nano 5W Sadeleştirme:**
   - Eski ağır modelleri (FCN, Jetson XFeat) sürüş döngüsünden çıkar.
   - **15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi)** video akışı + **3 aşamalı bulanıklık kapısı** + **sıkıştırılmamış ham görüntüde ArUco** (küçük JSON telemetri olarak telefona) + motor PWM + 15.0 V pil korumasını temiz kur.
2. **Gerçek 15 FPS Kayıt & Saha Doğrulaması (Ölçüp Emin Ol!):**
   - Yeni 15 FPS H.264 + ham ArUco + PWM kaydı al (60–90 sn, ~1000 kare).
   - Ölç ve teyit et:
     - (a) 35–60 sn markersız tur kaymasının `15.8 cm`'den **`<5 cm`**'ye indiğini,
     - (b) **3–4 FPS vs 15 FPS DAv2** (ön yüz occlusion + harita) farkını,
     - (c) DINOv2-GeM merkezleme/whitening ile yer tanıma keskinliğini.
3. **Samsung Galaxy S21+ (Unity 6.3 LTS URP) Entegrasyonu:**
   - Tek-LUT `4×256×256` GPU shader + Qualcomm QNN/ONNX (`252×252` DAv2-Small w8a16 + `4×256×256` XFeat) + 2-Nokta RANSAC / 3-DoF PnP / SE(2) Poz Grafı + `T_map_odom` yumuşatıcı + Canlı AR Occlusion shader + 2D Log-Odds harita & Frontier.

*(Not: Adım 3 — yeni AR oyun kurgusu — ayrı oturumda tasarlanıyor.)*
