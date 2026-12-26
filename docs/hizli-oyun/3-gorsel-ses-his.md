# Görsel, ses ve his

Hedef görünüm: `preview_start` ile `hizli-onizleme`, adres `?stil=oyuncak`, `?stil=neon`, `?stil=oyuncak&mod=av`. Robotun gerçek karesi, gerçek kamera açısı ve gerçek ölçülerle çizildi. Kareler git dışı, yoksa gerçek turdan çıkarılır (`onizleme/kare/`, 2400×1080, yatay 95°, 4° aşağı) ya da kullanıcının elindeki üç taslağa bakılır. Oyunun ilk görüntüsü bu taslakla yan yana konup karşılaştırılır.

## İlke

Kamera görüntüsü doğal rengini ve parlaklığını korur, ezilip karartılmaz. `HizliOyun/Arka` 3 aşamalı hafif bir iyileştirme yapar: (1) YCbCr bilateral chroma ve düz bölgede hafif H.264 blok temizleme, (2) halosuz AMD CAS uyarlamalı keskinleştirme, (3) loş odada `KameraUyumu`'ndan beslenen gölge açma ve hafif doğal kontrast. Ayarlardan **Net Doğal**, **Canlı Kontrast** veya **Ham** seçilebilir.

**360° Bakış ve Gövde Koruması (`BakisKontrol.cs`):** oyuncu jiroskop (`Kapalı / VR Pencere / Yola Hizalı`), dokunmatik sürükleme, sağ çubuk veya `Q/E` ile 360° etrafa bakabilir. Aşağı bakış kapalıdır (`[-22°, 0°]`). Yana/arkaya dönüldüğünde dinamik ufuk koruması kamera alt kenarını gerçek robotun `-21,5°`'deki arka gövde/kablo hattının üstünde tutar (`-18,8°`). `Govde` (AR araba) sürüş eksenine bağlı kalır, duvarlara dönmez.

**Sakinlik kuralı (kullanıcı, 17 Ara gece):** ekran sallanmaz, savrulmaz, titremez. Kamerayı yalnız `Goz` ve oyuncunun bilinçli 360° bakışı oynatır, başka hiçbir olay kameraya dokunmaz. Coşku nesnelerden gelir: küçük araba hacim koruyarak yaylanır (Squash & Stretch), hava halkalarında varil dönüşü yapar, çift aero şeridi ve zemin telemetri halkası parlar, koniler takla atarak fırlar, yaratıklarda 50 ms nesne-içi donma ve WCAG sınırlı flaş çalışır, 3B mekânsal ses, ritim zarflı ışıklar, 22 Türkçe spiker repliği ve telefon titreşimi eşlik eder.

## Renk ve ölçü

| | Oyuncak (varsayılan) | Gece |
|---|---|---|
| Kamera doygunluk / parlaklık | 1,08 / 1,02 (`Net Doğal`), 1,18 / 1,05 (`Canlı Kontrast`), 1 / 1 (`Ham`) | 0,85 / 0,80 |
| Yol | `#2B50D8`, saydamlık 0,84 | `#0A0F24`, 0,72 |
| Kenar taşı | `#FF5A36` ve beyaz, 10 cm'de bir değişir, 2,2 cm yüksek | `#25F0E0` ışıklı çizgi, 11 cm yumuşak parıltı |
| Orta çizgi | beyaz kesik | `#FF2FA8` kesik |
| Ana düğme | `#FF4B3E` | `#FF2FA8` |
| Nitro, hız şeridi | `#29C7FF` | `#25F0E0` |
| Altın | `#FFC21A` | aynı |
| Hayalet | `#5D6FE0`, saydamlık 0,6, kenarı parlak | `#AAB8FF` |

Araba modeli 0,088 ile küçültülür (boy ~17 cm). Altın yarıçap 2,7 cm, yerden 5,5 cm. Başlangıç kemeri 36 cm. Viraj oku 12,5 cm kare, yarıçapı 70 cm altındaki virajın **dışında**, 19 cm'de bir. Yaratık boyu 22 cm, halka dış yarıçap 15 cm.

Yazı tipi: büyük yazı ve sayı `Kanit BlackItalic`, küçük yazı `Kanit ExtraBold` (OFL, Türkçe harfleri tam, denetlendi). Taslaktaki Lilita One'da ğ, ş, İ **yok**, kullanılmaz.

## Gölgelendiriciler (`H/Golgelendirici/`, hepsi URP, ışıksız)

| Ad | İş |
|---|---|
| `HizliOyun/Arka` | Kamera görüntüsü: `ARakiFenerKaranlik.shader`'daki kenar netleştirme satırları aynen alınır, karanlık ve fener alınmaz. Sonra doygunluk, parlaklık, ton, kenar karartma |
| `HizliOyun/Pist` | Köşe rengi + köşe saydamlığı, saydam kuyruk, derinliğe yazmaz. Oyuncuya doğru akan hafif ışık dalgası (aşağıda "Hız hissi") |
| `HizliOyun/Toon` | Doku × renk, üç kademeli gölge, doygunluk ×1,3, kenar ışığı, parlama, saydamlıkla çözülme. İkinci geçiş: 3 mm şişirilmiş, ters yüzlü koyu kontur `#1A1D2B` |
| `HizliOyun/Hayalet` | Kenarı parlak saydam, önce derinlik geçişi (iç yüzler üst üste binmesin) |
| `HizliOyun/Parcacik` | Köşe rengi × doku, toplama ya da normal karışım |
| `HizliOyun/Cizgi` | Tam ekran hız çizgileri, yalnız nitroda, ortası boş. Saniyede 14 yerine 8 kez değişir, saydamlık en çok 0,45, 0,3 sn'de gelir gider. Nitro dışında kapalı |

Kenney ve yaratık modelleri içe aktarılınca malzemeleri `HizliOyun/Toon` ile değiştirilir, dokuları korunur.

**Gerçek eşyanın arkasında kalma:** her 5 cm'lik pist kesiti için saniyede 10 kez `Gorunurluk.Acik` sorulur, uzaklık tek başına gizlemez (25 Ara). Sıra: son karede önünde dik yüzey varsa ya da oda haritası (`AcikZeminHaritasi`) arada duvar biliyorsa gizli. 2,5 m'den uzakta arası açık zemin biliniyorsa her uzaklıkta görünür. Kalanında 4 m'ye kadar anlık derinliğe (`CanliDerinlikAcikMi(orta, 0,14)`) bakılır, ötesi bilinene kadar çizilmez. Pistin üstü duvar sayılmaz, çünkü robot oradan geçti. Ekrandaki kesit ancak yeni cevap üst üste gelince değişir (1,5 m'ye kadar 0,2 sn, 4 m'de 0,8 sn), kadraja yeni giren ilk cevabı hemen alır ve tek kesitlik delik kapanır. Sonuç 0,25 sn'de yumuşatılıp o kesitin saydamlığı olur. Altın, engel, rakip ve hayalet üstünde durduğu kesitle, kemer, seyirci, rüzgâr gülü ve balon en yakın kesitle birlikte görünür. Robota 60 cm'den yakın kesit hep görünür. Oyuncunun arabası hiç gizlenmez.

**Temas gölgesi:** her yerde duran nesnenin altında yumuşak koyu leke (`ARaki/TemasGolgesi`). Gerçek gölge yok.

## His tablosu

Tek giriş noktası: `Efekt.Ver(olay, yer)`. Başka hiçbir yer ses, parçacık, titreşim başlatmaz. Saniyede en çok 3 parlama. **Zaman yavaşlatma yok**, çünkü gerçek robot yavaşlamaz.

Kamera ve arayüz sarsıntısı **yok**. Vuruş hissi küçük arabanın tek zıplaması (`Govde.Sars`), ses ve telefon titreşimiyle verilir.

Telefon titreşimi 26 Ara'dan beri süre değil ritimdir, güncel ritimler ve önem sırası `Kod/Gorsel/Titresim.cs` içinde. Tablodaki süreler ilk taslaktır.

| Olay | Görüntü | Ses | Telefon titreşimi | Robotun kendisi |
|---|---|---|---|---|
| Altın | 4 yıldız, sayı %25 zıplar, altın arayüze uçar | `dijital/powerUp2`, dizide her altında perde +%6 | 15 ms | |
| Nitro | hız çizgisi, görüş 88°→92° (0,5 sn'de, başı ve sonu yumuşak), yol ışığı hızlanır, araba arkası alev | `dijital/phaserUp5` + motor perdesi +%35 | 60 ms | farlar bir kez parlar |
| Hız şeridi | şerit parlar, mavi halka | `dijital/phaserUp3` | 40 ms | |
| Viraj kıvılcımı | arka tekerden mavi, dolunca turuncu kıvılcım, iz | `skid` kısık | yok | |
| Engel | küçük araba 360° döner ve bir kez zıplar, 3 altın saçılır, toz | `impact` + `dijital/lowDown` | 120 ms | `EF_HASAR` |
| Rakip ya da hayalet geçildi | adıyla kısa yazı, 8 kıvılcım | `dijital/twoTone2` | 30 ms | |
| Geri sayım | rakam büyüyüp söner | `dijital/tone1`, BAŞLA'da `threeTone2` | 30 / 90 ms | `EF_TIK`, BAŞLA'da `EF_ZIL` |
| Son tur | ekran kenarı bir kez parlar, "SON TUR" | `fanfar/jingles_HIT05`, müzik %8 hızlanır | 60 ms | |
| Bitiş | 40 konfeti, "KAZANDIN" | `fanfar/jingles_PIZZA07`, birinciyse `jingles_STEEL10` | 200 ms | takılı korna, farlar 3 kez |
| Yaratık çıktı | duman halkası, 6 toz | `dijital/pepSound1-5` rastgele | yok | |
| Top atıldı | arabanın üstündeki top yay çizerek gider, beyaz (mükemmelde altın) iz | `dublaj/top_at` | 12 ms | yok |
| Top yaratığa değdi | şaklama, yıldız, top geri seker, yerde zıplar (`dublaj/top_sek`) | `dublaj/top_vur` | 60 ms | yok |
| Yakalandı | yaratık büyüyüp dönerek yıldızlara karışır, "+40" | `dijital/powerUp7` | 60 ms | her 5 yakalamada `EF_YAKALANDI` |
| Mükemmel | yeşil halka, 20 yıldız, "MÜKEMMEL" | `dijital/powerUp11` | 90 ms | |
| Kaçtı | toz, yaratık `No` hareketi | `dijital/phaserDown2` | 20 ms | |
| Düğme | %94'e iner, geri yaylanır | `arayuz/click1` | 10 ms | |

Ses adları isimlerine bakılarak seçildi, **dinlenmedi**. 4. aşamada `ffmpeg` ile tek dosyada arka arkaya dizilip kullanıcıya gönderilir, beğenmediği değişir.

Motor sesi `engine`: perde 0,7 (dur) → 1,5 (tam hız) → 2,0 (nitro), ses 0,35. Müzik: yarış `Muzik/yaris`, yakala `Muzik/av`, menü `Muzik/menu`, hepsi 0,35, geri sayımda 0,15.

## Arabanın canlılığı

Yatma: çubuk × 14° (yumuşatma 0,10 sn). Ön tekerler çubuk × 30°. Tekerler hıza göre döner. Hızlanınca burun 4° kalkar, durunca 4° iner. Boşta titreme yok. Takladan sonra iki kez yaylanır. Sürücü yaratık kasada oturur (boy 7 cm): normalde `Idle`, birinciyken `Dance`, çarpınca `HitRecieve`, bitişte `Yes` ya da `No` (o hareket yoksa `Idle`). Kasa modelde arkadadır, oyuncu sürücüyü arkadan görür, geçtiği rakiplerin sürücüsünü önden.

Bakış: 2. belgenin 8. bölümü. Çubuk kamerayı döndürmez, gövdeyi yatırır.

## Hız hissi

Robot en çok 0,44 m/sn gidiyor, his görüntüyle büyütülür. Araştırmaya göre hızı en çok **yol kenarından geçen şeylerin sıklığı** hissettirir, sallama ve bulanıklık gerekmez (6. belge).

| Ne | Değer |
|---|---|
| Kenar taşı | 10 cm'de bir renk (var) |
| Yolda akan ışık | enine yumuşak bantlar **oyuncuya doğru** akar. Hız = 0,5 × (oyuncu hızı / 0,33) m/sn, nitroda 1,6. Parlaklık 0,10, nitroda 0,28, geçiş 0,5 sn. Robot durunca durur |
| Kenar bayrağı | pistin iki yanında, ortadan 36 cm uzakta, 60 cm'de bir, 11 cm boyunda ince direk ve üçgen bayrak. Renk sırayla turuncu, sarı, beyaz. Pistin öbür koluna 34 cm'den yakın düşen dikilmez |
| Motor sesi | hızla incelir (aşağıda) |
| Teker tozu | var, altın hızı doluyken iki kat |

Akan ışıkta `_Time × hız` yazılmaz, hız değişince sıçrar. Yol C#'ta biriktirilir (`akis += hız × dt`) ve `_HizliAkis` adıyla gönderilir, gölgelendiricide `sin((yol + _HizliAkis) × 4,2)`. Şimdiki satır ters yöne akıyor (`yol − zaman`), düzeltilir.

Görüş açısı: ana kamera yatay 88°, nitroda 0,5 sn'de 92°. Arka plan düzlemi kameranın çocuğu olduğu için görüntü ve AR birlikte büyür, hizası bozulmaz.

## Ekran yerleşimi (1600×720 ölçek, `uGUI`, Canvas Scaler yüksekliğe göre)

- **Sol üst:** sıra (92 punto "2", yanında küçük "/5"), altında "TUR 2 / 3".
- **Orta üst:** süre (46 punto, onda bire kadar), altında koyu hap içinde fark yazısı.
- **Sağ üst:** altın ve küçük pist haritası (160 px, oyuncu kırmızı, rakip yeşil, hayalet mavi nokta).
- **Sol alt:** yön çubuğu (330×120 hap). Dokunulan yerden başlar, 90 px tam sapma.
- **Sağ alt:** GAZ (178 px), solunda NİTRO (124 px, çevresinde dolan halka). GAZ'dan kayıp NİTRO'ya geçen parmak ikisini birden basılı tutar.
- **Yakala:** sağda yalnız TOP AT, solda KORNA (26 Ara akşam). Sol üstte seri, orta üstte süre, sağ üstte para. Çubuk ve GAZ yalnız robotun çevrilmesi gerekince TOP AT'ın yerine çıkar.
- Çentik payı `Screen.safeArea`. Gamepad: sol çubuk yön, R2 gaz, A nitro ya da atış (en yakın yaratığa), B geri.
- Yazılar yalnız değişince yenilenir. Her düğmenin basılma tepkisi vardır. Koyu hap `#000` %56, köşe yarıçapı 20, gölge 5 px. Gradyan ve cam efekti yok.

Duraklama tek biçim: ortada hap içinde tek cümle, arkası %40 koyu.
