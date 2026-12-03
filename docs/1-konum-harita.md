# Parça 1 — Konum ve harita

Son güncelleme: 3 Aralık 2026. **Şu an üzerinde çalışılan parça bu.**

Etiketler: **karar** = verildi · **çalışıyor** = kodda var, denendi · **öneri** = araştırmadan geldi, karar değil · **açık** = seçilmedi · **bırakıldı**

## Amaç

AR'nin bu parçadan istediği üç şey:

1. **Her karede robotun pozu** (x, z, yön). Ekrana çizilen her kare için gerekli.
2. **Kulelerin (işaretlerin) oda içindeki yeri.** Bir kez kurulur, sonra herkes buna göre konum bulur.
3. **Zeminin neresi boş, neresi eşya** (2B harita). Hayaleti koyacağımız yerleri ve otonom sürüşü belirler.

Zemin düzleminin kendisi için ayrı bir harita gerekmez. Zemin düz ve kamera yüksekliği biliniyor, yani zemin "kameranın 18 cm altındaki düzlem".

## Şu an gerçekte nasıl çalışıyor (kodda olan)

Canlı hat `tools/canli_panel/sunucu.py` (Mac, MPS GPU). Jetson tarafı `robot/jetson/surus_koprusu/`.

| Adım | Nerede | Hız | Ne yapıyor |
|---|---|---|---|
| Görüntü | Jetson | 15 fps | Theta S → H.264, kare numarası eklenir |
| Bulanıklık kapısı | Jetson | her kare | Bulanık kare işaretlenir |
| ArUco | Jetson | **3,3 Hz** (normal), **5 Hz** (durgun ya da işaret yeni görüldü) | Yalnız net karelerde, ham gri görüntüde. `DICT_4X4_50`, 18 cm, IPPE_SQUARE PnP |
| Küp yüzleri | Mac | işlenen her kare | 4 × 256×256 sanal düz kamera |
| DAv2 + DINOv2-GeM | Mac | işlenen her kare, **4 yüzün hepsi** | Derinlik, zemin maskesi, 360° parmak izi |
| Yön (yaw) | Mac | işlenen her kare | XFeat (4 yüz, 220 nokta) eşleme, ışın açılarının ortancası |
| İlerleme | Mac | işlenen her kare | Kuşbakışı zemin (1 px = 1 cm) üzerinde Lucas-Kanade |
| İşaret düzeltmesi | Mac | işaret gelince | Pozu işarete doğru %6-14 çeker (basit harmanlama) |
| DINOv2 yer tanıma | Mac | işlenen her kare | Benzer yer bulunca sadece kayma sayacını düşürüyor, **pozu düzeltmiyor** |
| CSM | Mac | hareketliyken | Sanal 2B lidarla haritaya hizalama, en çok ±4 cm / ±2° |
| 2B harita (A ve B katmanı), frontier, otonom | Mac | işlenen her kare | |

İşleme hızı: hareket ederken ~10-12 fps (kod yorumu, ölçüm kaydı yok), dururken ~1 fps (bilerek yavaşlatılmış).

### Belgelerle kod arasındaki farklar (dikkat)

- **SE(2) poz grafı canlı hatta yok.** Yalnızca çevrimdışı kayıt işleyicide var (`tools/kayit_inceleme/isle.py`, `se2_poz_graf_optimize`). GNC-DCS hiçbir yerde yazılmadı, yalnızca öneri.
- **DINOv2 canlıda konumu düzeltmiyor.** Kayıp robotun yerini bulma (15/15) çevrimdışı ölçüldü.
- **DAv2 canlıda 4 yüzün hepsinde her karede çalışıyor.** Eski belgedeki "ön yüz 10-15 fps, 4 yüz 3-4 fps" ayrımı koda uygulanmamış.
- **"Karma hata 2,9-5,2 cm" ölçümü çevrimdışı kayıttan.** Canlı hatta ölçülmedi.

## Alt adımlar

### 1.1 Kamera modeli ve kalibrasyon
- **Çalışıyor:** eşit uzaklıklı balık gözü modeli, lens merkezi ve ölçeği iki lensin örtüşmesinden bulundu (`tools/lens_ayarla.py`, `teta_geometri.py`). Kamera yüksekliği ArUco'dan kendini ayarlıyor (18-20,7 cm), elle ölçüm ~17 cm.
- **Yapılmadı:** dama tahtasıyla gerçek iç parametre kalibrasyonu. Eğimin (pitch/roll) ölçülmesi ve doğrulanması.
- **Öneri (Gemini):** Double Sphere modeli (Kalibr), eğim < 0,1°. Gerekçe: 18 cm yükseklikte 0,5° eğim hatası 2 m'de ~20 cm zemin kayması yapar.
- **Açık:** mevcut model AR için yeterli mi? Bunu 2. parçanın ilk testi (kayıtta sabit nesne) gösterecek.

### 1.2 Odometri (işaretler arası boşluğu doldurma)
- **Çalışıyor:** yön XFeat ile, ilerleme kuşbakışı zemin + Lucas-Kanade ile. İşaretsiz 70 sn'de ortanca 18 cm, son kare 7,5 cm, yön 3,9°, ölçek 0,995.
- **Açık (denenecek):** XFeat'e gerek var mı? Aşağıdaki "Optimal senaryo" bölümüne bak.

### 1.3 İşaretler / kuleler
- **Çalışıyor:** düz kâğıt ArUco 18×18 cm. Numara 2,5-2,8 m'ye kadar okunuyor, hassas konum ≤ 1,7-1,8 m. 50 cm'lik cetvelde 0,48 m ölçüldü. İşaretlerin oda içindeki yeri, ilk 6 tutarlı görüşten otomatik kaydediliyor.
- **Öneri (Gemini):** 4 yüzlü 3D baskı kule (12×12 taban, 18 cm boy, mat PLA, her yüzde 11-12 cm ArUco). Görünen yüzlerin hepsi tek PnP'de çözülür. Evde 4-6 kule, kurulum turuyla yerleri bulunur. Ayrıntı: `arsiv/ar-world-locked-mimari.md`.
- **Açık:** kule tasarımı, desen (ArUco mu, başka mı), kaç kule, nasıl dizilecek.

### 1.4 Kayma düzeltme (SLAM kısmı)
- **Çalışıyor:** işaret görülünce basit harmanlama, CSM ile harita hizalaması.
- **Çevrimdışı var:** SE(2) poz grafı, DINOv2 ile yer tanıma.
- **Öneri (Gemini):** GNC-DCS poz grafı, 4 kapılı döngü kapatma. Ayrıntı: `arsiv/otonom-ve-haritalama-mimarisi.md`.
- **Açık:** kuleler sık olursa poz grafına ve DINOv2'ye ne kadar ihtiyaç var.

### 1.5 2B zemin ve engel haritası
- **Çalışıyor:** 4 cm hücre, iki katman (A 8-35 cm duvar ve eşya, B 1,5-8 cm kablo ve profil), frontier ile otonom keşif, VFH+ ile kaçınma. DAv2'ye bağlı.
- **Açık:** oyun için harita ne kadar gerekiyor (hayaletin konacağı boş zemin, otonom sürüş).

### 1.6 Hat nerede çalışacak
- **Açık.** Seçenekler: telefon, Jetson, ikisine bölünmüş, demo için dizüstü. Şu an Mac'te.
- **Ölçülenler:** Jetson 15 fps akışta işlemcinin %72,5'i boş, 142 MB RAM, 31 °C. XFeat Jetson TensorRT'de FP16 75 ms, FP32 79 ms. Telefonda hiçbir model denenmedi.

## Optimal senaryo için denenecekler (öneri, karar değil)

AR her karede (15 fps) poz istiyor. Ama ağır işlerin hepsinin 15 fps çalışması gerekmiyor. Denenip ölçülecek fikirler:

1. **ArUco'yu Jetson'da her karede çalıştırmak.** Şu an 3,3-5 Hz. Jetson işlemcisinin %72,5'i boş. Her karede çalışırsa işaret görünen anlarda odometriye daha az iş kalır. Ölçülecek: Jetson CPU yükü, ArUco süresi.
2. **Yönü XFeat yerine ucuz yöntemle bulmak.** 360° kamerada saf dönüş, panoramayı yatayda kaydırır. Panoramada faz korelasyonu ya da küp yüzlerinde klasik köşe + Lucas-Kanade denenebilir. Ölçülecek: aynı kayıtta (`datasets-v1`, `oda_15fps_gt`) yön hatası ve süre, XFeat ile kıyas.
3. **İlerlemeyi DAv2 olmadan bulmak.** Kuşbakışı Lucas-Kanade zaten ucuz. DAv2 sadece zemin maskesi için kullanılıyor. Gövde maskesi ve sabit bir zemin bölgesi yetiyor mu, bakılacak.
4. **Ağır işleri seyrekleştirmek.** DAv2 harita için 1-4 Hz, DINOv2 yalnız "kayboldum" durumunda.
5. **Konumu tamamen Jetson'da hesaplamak.** 1-3 ucuz çıkarsa poz, görüntüyle aynı pakette kare numarasıyla telefona gider. Bu, 2. parçadaki eşleme işini çok kolaylaştırır.

Bu denemelerin hepsi kayıt üzerinde, robot sürülmeden yapılabilir.

## Bitti ölçütü

**Açık.** Konumun kaç cm ve kaç derece doğru olması gerektiği, ekranda ne kadar kaymayı kabul ettiğimize bağlı (2. parça). Önce o toleransa karar verilir, cm ve derece hedefi oradan hesaplanır.

## Bırakılanlar

| Yol | Neden |
|---|---|
| stella_vslam | beyaz duvarda boş harita, ışık değişince konum kaybı |
| Telefonla önden oda taraması (ARCore) | parlak zeminde ilerleme ölçülemedi, haritada işaret yeri hatalı (3,37 m yerine 2,90 m) |
| iPhone LiDAR taraması | hizalama hatası AR kenarlarında taşma, eşya yer değiştirince hayalet duvar |
| ORB anahtar kareler | farklı günler arasında neredeyse hiç eşleşmedi |
| FCN-ResNet18-SUN zemin modeli | DAv2 daha ayrıntılı ve doğru |
| planar_2pt_ransac (yön) | 15 fps'teki küçük dönüşlerde işaret çevirme hatası |
| ROS | gerek kalmadı |

## Ayrıntı kaynakları
- `arsiv/yeni-mimari-durum.md`: ölçümlerin ayrıntısı
- `arsiv/otonom-ve-haritalama-mimarisi.md`: harita, otonom keşif ve poz grafı önerileri (Gemini, 30 Kas)
- `arsiv/ar-world-locked-mimari.md`: kule tasarımı önerisi (Gemini, 1-2 Ara)
- Veri: `datasets-v1` release (`oda_15fps_gt`, `oda_15fps_5_otonom`, `realsense_d435_kalibrasyon`)
