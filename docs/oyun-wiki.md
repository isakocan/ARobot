# ARobot — Oyun Wiki'si (Parça 3)

Son güncelleme: 6 Aralık 2026. Oynanabilir prototip: [`tools/oyun_sim/salon.html`](../tools/oyun_sim/salon.html) (tarayıcıda çift tıkla aç).

Etiketler: **[karar]** = konuştuk, kilitli · **[öneri]** = bu belgede ilk kez yazıldı, onaylanınca karar olur.
Bu belge Gemini'deki `oyun_wiki.md` ve `parca3_oyun_arastirma.md` ile iki Deep Research raporunun (ekonomi/sigorta ve kutu dışı araçlar/şovlar) süzülmüş hâlidir. Elenen fikirler hiçbir yerde yok: Kuantum Polaroid Kilidi, Elastik Kanca, Zıplayan Ördek, Garanti İptal Turbo, Olasılık Büyüteci / Kutup Çevirici.

---

## 0. Donanımın oyuna söylediği (değişmez)

| Gerçek | Oyuna etkisi |
|---|---|
| Kamera yerden ~18 cm, 360°, 15 kare/sn | Dünya "fare gözünden": sehpa altı tünel, koltuk arkası siper. Bir olay en az **8 kare (~0,55 sn)** ekranda kalmalı, yoksa kaçırılır. |
| Robot en çok ~0,45 m/sn, dönüş 60-90°/sn | Kaçış yavaş → oyun refleksle değil **planla** kazanılır. Hızlı dönüş ArUco'yu bulanıklaştırır. |
| Telefonda `MiDaS-V2` derinlik, yalnız dikey engeller (y > 9 cm) örter | Yaratıklar gerçek mobilyanın **arkasına girer, içine kaybolur**. Halı/zemin hiçbir şeyi örtmez. |
| 5-8 ArUco: M0 = üs, M1-M7 = istasyon | Haritasız oyun: dünya bu noktalara bağlı. Yaratıkların yuvası bir istasyon çevresidir. |
| Pasif piezo buzzer (D11), beyaz LED rölesi (D3), 4 RGB LED (2+2 grup) | Ses ve ışık **gerçek odada** çıkar: Geiger tıkırtısı, korku cıyaklaması, renk sızması. |
| Xbox kumandası + sade dokunmatik | RT gaz (analog), LT fren/geri, sol analog direksiyon, sağ analog + jiroskop 360° bakış **[karar]** |

---

## 1. Hikâye ve ilerleme

### Dünya **[karar]**
**Pinti Enerji A.Ş.**, kara mizahlı, cimri bir enerji şirketi. Evlerde "anomali" denen görünmez yaratıklar beliriyor ve her biri saf enerji taşıyor. İnsan göndermek tazminat yüzünden pahalı olduğundan şirket evlere 18 cm'lik ucuz robotlar yollar. Sen o robotu uzaktan süren taşeron çalışansın. Yakaladığın her yaratık şirketin bir jeneratöründe enerji üretir. Örneğin Kinetik yaratıklar bildiğin hamster çarkında koşturulur ("çalışan memnuniyeti %100").

### Büyük sır **[karar]**
Başta evde tesadüfen enerji biriktiğini sanırsın. Gerçekte evdeki ArUco işaretlerini **şirket koymuştur**. İşaretler enerji harcayıp frekans yayar ve anomalileri bilerek eve çeker. Şirket enerji biriktirdikçe işaretlerin çekim gücünü artırır. Bu yüzden evde zamanla daha nadir ve tehlikeli türler, sonra da **aynı anda 2 yaratık** çıkar.

### İlerleme akışı **[öneri]**
Oyuncu hiçbir şeyin söylenmediği bir işe başlar. Wiki boştur: kılavuzda yalnız ipucu üçlüleri ve "???" yazan siluetler vardır.

| Şirket seviyesi | Açılan | Ne öğrenilir | Sırdan parça |
|---|---|---|---|
| **1 — Deneme Sözleşmesi** | T1: Tırtıklayıcı, Fıldır, Tıngırdak | Tespit aletleri, defterden eleme, M0'a dönüş | "Bu evde neden bu kadar anomali var?" Şirket konuyu geçiştirir |
| **2 — Akşam Vardiyası** | T2: Közcük, Ayazcık, Çınlak, Pervane, Fitilci. Yapay karanlık ve fener başlar | Yakalama setleri, sigorta, ilk av anları | Radyoda istasyon numaraları duyulmaya başlar ("M3… M4…") |
| **3 — Gece Vardiyası** | T3: Seğirtgen, Kör Uğultu, Buzgölge, Aynacık, Kıvılcık (ilk **Akım** türü) | Gerçek tehlike, Ölü Taklidi, tripod | **"Kayıp Robotun İzi"** kontratı: Zaman-Yankısı Saati'nde önceki robotun hurdası bulunur. Kara kutusunda "M3 işaretine çekim +%40, onay: Genel Müdür" yazar. Sır açılır |
| **4 — Kota Haftası** | T4: Taklitçi "M8", Hat Yılanı. Çift anomali kontratları | Aynı anda iki yaratık, sahte istasyon | İşaretler artık gözle görülür nabız atar. Hat Yılanı işaret ağının içinde yaşar. Final **[açık]** |

**Wiki'nin dolması [öneri]:** Kılavuzdaki her kart üç aşamada açılır:
1. **???** — yalnız ipucu üçlüsü ve seviye bilinir. Aile bile gizlidir.
2. **Teşhis edildi** (M0'da şirket doğruladı) — adı, ailesi, ipuçlarının nasıl göründüğü ve hangi kırıcıyı istediği açılır.
3. **Yakalandı** — gerçek 3B formu döner, şirket notu ve yakalama taktiği yazılır. Kartın köşesine enerji değeri düşer.

---

## 2. Tur döngüsü **[karar]**

1. **Kontrat seç.** Şirket önüne birden fazla kontrat koyar.
2. **M0'da 3 slotu doldur.** Önce tespit aletleri alınır.
3. **Keşif:** Görünmez yaratıktan 3 pozitif ipucu topla, defterden ele. Gerekirse M0'a dönüp alet değiştir.
4. **Aşama 1:** M0'a dön, teşhisi bildir → güvenli maaş. Burada turu bitirebilirsin.
5. **Aşama 2:** Teşhis doğruysa M0'da **yakalama setini** tak, yaratığı yakala, dolu tuzakla M0'a dön → büyük prim.

Bir tur 3-6 dakika sürer. Ritim: keşif (merak) → karşılaşma (adrenalin) → M0 (rahatlama + para).

### Görünürlük kuralı **[karar]**
1. **Keşifte görünmez.** Yaratık gerçek mobilyanın arkasına saklanır ya da içine girip kaybolur. Sen yalnız izlerini görürsün.
2. **Kısa gölge.** Arada bir, 1 saniyeliğine bulanık bir leke belirir. Bu leke hangi tür olduğunu söylemez.
3. **Kamuflaj kırılınca gerçek form.** Doğru kırıcı aletle kamuflaj kırılır ve gerçek 3B tasarım ortaya çıkar. Yakalanınca wiki'de görseli açılır.

---

## 3. Ortak 6 ipucu ve tespit aletleri **[karar]**

| Kod | İpucu | Alet (M0'dan) | Ne görürsün / duyarsın | Kullanım |
|---|---|---|---|---|
| **TUZ** | Tuz İzi | Tuz Şeridi | Robot giderken arkasına beyaz şerit döker. Üstünden geçen yaratık şeritte iz bırakır. İzin şekli türe özeldir. | 3 şerit |
| **YEM** | Nesne Etkileşimi | Parlak Yem | Yere bırakılan ışıklı yem. Tür onu sürükler, zıplatır, söndürür ya da yutar. | 2 yem |
| **DOTS** | D.O.T.S. Silueti | D.O.T.S. Projektörü | Yere bırakılır, 1,3 m'lik yeşil lazer noktası halısı yayar. İçinden geçen yaratık 1-2 sn nokta silueti olur. | 1 (geri alınır) |
| **ISI** | Termal Değişim | Termometre | Köşede derece sayacı. Yaratığa yakınken 0°C'nin altına düşer (soğuk nefes buharı) ya da 40°C'yi geçer. | sürekli |
| **SES** | Akustik İz | Parabolik Ses Çanağı | Baktığın yöne odaklanır. Mobilya arkasındaki kıkırdama, nefes ya da vızıltı yükselir, ses halkaları görünür. | sürekli |
| **SİNYAL** | Sinyal / Frekans | Radyo Tarayıcı | Basılı tutunca frekans tarar. Doğru türün yanında cızırtı kırılır, tek kelime ya da ritim gelir. | sürekli |

**Tepki süresi kuralı:** Her alet doğru türde 1-2 sn içinde tepki verir. Oyuncu boş beklemez.
**Olumsuz ipucu:** Yaratığın 1,5 m yakınında doğru kullanılan alet tepki vermiyorsa o ipucu yoktur. Defterde ✗ işaretlenir.

### İpucu matrisi: 15 yaratık, 15 benzersiz üçlü **[öneri]**

6 ipucundan 20 farklı üçlü çıkar. Bunların 15'i kullanıldı ve her yaratık başka bir üçlü taşır. Her ipucu 7 ya da 8 yaratıkta var, yani tek ipucu listeyi ancak yarıya indirir. İki ipucu bilinince 2-3 aday kalır, üçüncü ipucu (ya da bir ✗) sonucu kesinleştirir.

| # | Yaratık | Aile | Sv | TUZ | YEM | DOTS | ISI | SES | SİNYAL |
|---|---|---|---|:-:|:-:|:-:|:-:|:-:|:-:|
| 01 | Tırtıklayıcı | Kinetik | T1 | ● | ● | | | ● | |
| 02 | Fıldır | Kinetik | T1 | ● | | ● | | ● | |
| 03 | Tıngırdak | Rezonans | T1 | | ● | | | ● | ● |
| 04 | Közcük | Termal (kızıl) | T2 | ● | ● | | ● | | |
| 05 | Ayazcık | Termal (buz) | T2 | ● | | | ● | ● | |
| 06 | Çınlak | Rezonans | T2 | ● | | | | ● | ● |
| 07 | Pervane | Foton | T2 | ● | | ● | ● | | |
| 08 | Fitilci | Foton | T2 | | ● | ● | | ● | |
| 09 | Seğirtgen | Kinetik | T3 | | ● | ● | ● | | |
| 10 | Kör Uğultu | Rezonans | T3 | | | | ● | ● | ● |
| 11 | Buzgölge | Termal (buz) | T3 | | | ● | ● | ● | |
| 12 | Aynacık | Foton | T3 | ● | | ● | | | ● |
| 13 | Kıvılcık | Akım | T3 | | ● | | ● | | ● |
| 14 | Taklitçi "M8" | Akım | T4 | | ● | ● | | | ● |
| 15 | Hat Yılanı | Akım | T4 | ● | ● | | | | ● |
| | **toplam** | | | 8 | 8 | 7 | 7 | 8 | 7 |

Aile tek ipucundan anlaşılmaz. Örneğin üç Kinetik türün ortak ipucu yoktur. Bu yüzden kırıcıyı doğru seçmek için tam teşhis gerekir.

---

## 4. Yakalama aletleri ve M0 3-slot dengesi

### Kırıcılar: her aileye bir tane **[öneri]**
Kamuflajı yalnız ailenin kırıcısı kırar. Yanlış kırıcı kullanırsan yaratık öfkelenip kaçar ve alet harcanır.

| Aile | Renk (UI + RGB) | Kırıcı | Nasıl kırar |
|---|---|---|---|
| Kinetik | yeşil | **Sönüm Köpüğü** | Hareket enerjisini emen köpük, yaratığı bir anlığına "donmuş" yakalar |
| Rezonans | turkuaz | **Karşı-Faz Diyapazonu** | Yaratığın titreşimini tersiyle söndürür |
| Termal | buz mavisi / kızıl | **Termal Şok Kapsülü** | Yaratığın tersi ısı patlaması verir: soğuğa sıcak, sıcağa soğuk |
| Foton | mor / beyaz | **Karartma Kubbesi** | Yaratığın üstüne ışık geçirmeyen kubbe kapanır, saklandığı ışık söner |
| Akım | sarı | **Topraklama Kazığı** | Yaratığın yükünü toprağa akıtır |

### Hapsedici **[karar: Gemini wiki'deki Proton Tuzağı + halat]**
**Proton Tuzağı** yere bırakılır. Kamuflaj kırılınca yaratığa enerji halatı saplanır. Gerginlik çubuğunu kırmızıya taşırmadan yaratığı tuzağın üstüne çekersin. Aşırı asılırsan halat kopar. Gerçek robot halat çekişmesinde kısa bir fren sarsıntısı verir. Dolu tuzak robotu **%25 yavaşlatır** (0,45 → 0,34 m/sn).

### Taktik aletler **[öneri]**
Yaratığı kırıcının menziline getiren aletler. Bazıları tespit aletiyle aynıdır, iki işe yarar.

| Alet | İşi |
|---|---|
| Parlak Yem, Tuz Şeridi, Ses Çanağı, Radyo | Tespit aletleri. Bazı türlerde yakalama taktiği olarak da kullanılır |
| **Müzik Kutusu** | Yere bırakılır, ninni çalar. Sese gelen türleri çeker |
| **Isı Halkası** | Yerde 10 sn sıcak halka bırakır. Sıcağı sevenler gelir kıvrılır. Pil harcar |
| **Gözcü Tripodu** | Yere bırakılan 360° sabit kamera. Robot uzaktayken utangaç türler çıkar, sen tripoddan izlersin |
| **Strobe Flaş** | Robotun **gerçek beyaz LED'i** tam güç çakar. Sersemletir ya da aşırı besler. 4 hak |

### Robotta hep olanlar (slot istemez) **[öneri]**
- **Far:** robotun gerçek beyaz LED'i. Yakını aydınlatır, bazı türleri çeker.
- **Ölü Taklidi:** basılı tutunca robot durur, gerçek odada ışığı söner, buzzer susar. Sese ve ışığa gelen türler yanından geçip gider.
- **360° bakış / arkaya bak:** sağ analog, jiroskop ya da tek tuş.

### 3 slot dengesi **[öneri]**
- **Tespit turunda** 3 slot = 6 aletin yarısı. Her yaratıkta 3 ipucu olduğundan bir turda ortalama 1,5 pozitif alırsın. Hesap: hangi 3 aleti alırsan al, tam evet/hayır sonucuyla ortalama 2,1-2,5 aday kalır. Yani **yeni türde ikinci bir M0 dönüşü normaldir.** Erken seviyelerde aday havuzu küçük (3-8 tür) olduğu için tek gidiş genelde yeter.
- **Yakalama turunda** 3 slot = **kırıcı + taktik + tuzak.** İki Foton türünde (Pervane, Aynacık) taktik robotun kendi optiğidir, üçüncü slot boş kalır. Buraya fazladan bir alet alınabilir. Doğru teşhisin ödülü budur.
- **Bilinen türde kumar:** Daha önce teşhis ettiğin bir türün ipuçlarını tanıyorsan, keşfe doğrudan yakalama setiyle çıkabilirsin. Tahminin yanlışsa elinde tespit aleti yoktur ve M0'a dönmen gerekir.

---

## 5. Yaratık wiki'si: 5 aile × 3 = 15 **[öneri, #01 karar]**

Her yaratık "6 altın ilke"den en az birini öne çıkaracak biçimde tasarlandı (ilkeler en altta). Yakalama stratejileri birbirine benzemez: yem, pusu, dans, sıcak yatak, tuzla eritme, ses düellosu, ışıkla yürütme, aşırı besleme, refleks, sessiz pusu, bakış kuralı, ters yaklaşma, frekans kilidi, uzaktan izleme, tuz çemberi.

### KİNETİK (yeşil) — hareketin enerjisi

#### #01 Tırtıklayıcı · T1 · yaramaz **[karar]**
- **İpuçları:** TUZ (küçük, hızlı ayak izleri) · YEM (yemi sürükleyip koltuğun içine kaçırır) · SES (mobilya arkasından ince kıkırdama, tırmalama)
- **Keşifte:** Görünmez. Hareket eden yemden ve koltuk altında arada parlayan silik gölgeden belli olur.
- **Gerçek form:** ~22 cm, koyu taş/kabuk gövde, eklemlerinden yeşil enerji sızan, iri meraklı gözlü çevik yaratık.
- **Tehlike:** Yok, sen kovalarsın.
- **Yakalama seti:** Sönüm Köpüğü + **Parlak Yem** + Tuzak. Yemi tuzağın yanına at. Yaratık 1-2 sn içinde çıkıp yemle 5 sn oyalanır, köpüğü o an sık. Yemsiz kovalarsan mobilyanın içine kaçar.
- **İlke:** 2 (beklemesiz tepki), 4 (sen kovalarsın)

#### #02 Fıldır · T1 · sevimli
- **İpuçları:** TUZ (ayak izi yok, top yuvarlanmış gibi düz çizgi) · DOTS (yuvarlak top silueti) · SES (koltuk altından bilye yuvarlanma gürültüsü)
- **Keşifte:** Hep aynı devriye halkasında yuvarlanır, örneğin sehpa altı → koltuk önü → sehpa altı.
- **Gerçek form:** Tespih böceğiyle armadillo arası, yeşil çizgili zırh plakaları, top olup yuvarlanan avuç içi büyüklüğünde yaratık. Şirketin hamster çarkı yıldızı.
- **Tehlike:** Yok. Çarparsa robotu biraz iter.
- **Yakalama seti:** Sönüm Köpüğü + **Tuz Şeridi** + Tuzak. Pusu kur: devriye çizgisinin üstüne tuz dök, tuzağı çizginin ucuna koy. Tuzdan geçerken 5 sn yavaşlar, köpükle aç.
- **İlke:** 5 (yavaş robot, akıllı pusu)

#### #09 Seğirtgen · T3 · hızlı ve tehlikeli
- **İpuçları:** YEM (yemi hızla uzağa fırlatır) · DOTS (uzun, çizgi gibi iz) · ISI (sürtünmeden ısınmış sıcak lekeler, >40°C)
- **Keşifte:** Mobilyalar arasında çok hızlı koşar. Takip edilemez.
- **Gerçek form:** Gelincik gibi uzun ve ince, sırtında yeşil enerji çizgileri, sürtünmeden kızaran pençeler.
- **Tehlike:** ~10 sn'de bir robota hamle yapar. Hamleden önce ekranda **kırmızı halka** yanar ve 0,55 sn sürer.
- **Yakalama seti:** Sönüm Köpüğü + **Strobe Flaş** + Tuzak. Kovalama. Tuzağı arkana koy, bekle. Kırmızı halkada tek flaş çak, sersemlediği 5 sn'de köpük. Erken ya da geç çakarsan darbeyi yersin.
- **İlke:** 4 (seni kovalar), 1 (gerilim zirvesi)

### REZONANS (turkuaz) — titreşimin enerjisi

#### #03 Tıngırdak · T1 · neşeli
- **İpuçları:** YEM (yemi titreterek dans ettirir) · SES (mırıltılı, ritmik ezgi) · SİNYAL (radyoda "la-la-la" ritmi)
- **Keşifte:** Ezgi seven, ritim tutan küçük yaratık.
- **Gerçek form:** Diyapazon gibi iki boynuzlu, turkuaz kristal gövdeli, tek ayağıyla zıplayan minik. Her zıplayışta çınlar.
- **Tehlike:** Yok.
- **Yakalama seti:** Diyapazon + **Müzik Kutusu** + Tuzak. Kutuyu tuzağın yanına bırak. Gelip 7 sn dans eder, dans ederken diyapazon.
- **İlke:** 6 (ses yönlendirir), 2

#### #06 Çınlak · T2 · sinsi taklitçi
- **İpuçları:** TUZ (tuz titreşimle geometrik halka desenleri oluşturur) · SES (robotun kendi bip'lerini taklit eder) · SİNYAL (radyoda kendi bip'in gecikmeli geri gelir)
- **Keşifte:** M0 melodisini, görev bip'ini odanın yanlış köşesinden çalar. Ses yanılsamaları yapar.
- **Gerçek form:** Yüzü hoparlör zarına benzeyen, kulak biçimli kanatları olan papağanla yarasa arası bir yaratık.
- **Tehlike:** Seni yanlış yere çeker. Yakına gelince pilden çalar.
- **Yakalama seti:** Diyapazon + **Ses Çanağı** + Tuzak. Çanakla gerçek yerini 2 sn kilitle. Sonra **Buzzer Düellosu**: Çınlak 4 notalık bir dizi çalar, robotun gerçek buzzer'ı ve RGB'si aynı diziyi tekrarlar. Doğru tekrarlarsan büyülenir, o an diyapazon.
- **İlke:** 6 (360° ses), fiziksel şov

#### #10 Kör Uğultu · T3 · avcı
- **İpuçları:** ISI (sesi yuttuğu yerde hava soğur) · SES (derin kalp atışı gibi uğultu) · SİNYAL (radyoda 3 sn'de bir sonar "ping")
- **Keşifte:** Gözsüz, sesle avlanır. Robot tam gazda giderse (motor sesi) ya da korna çalarsa yönelir.
- **Gerçek form:** Gözsüz, kulak yaprağı gibi zarlarla kaplı turkuaz gövde. Yuttuğu sesle titrer.
- **Tehlike:** Yüksek. Gürültüye saldırır.
- **Yakalama seti:** Diyapazon + **Müzik Kutusu** + Tuzak. Tıngırdak'ın tersi: kutuyu uzağa bırak. Kör Uğultu kutuya saldırır ve 5 sn onu parçalamakla uğraşır (kutu kırılır). Yavaş sürüp arkasından yaklaş. Yanına gelirse **Ölü Taklidi**.
- **İlke:** 5 (yavaşlık avantaj), 4, 1

### TERMAL (buz mavisi / kızıl) — ısının enerjisi

#### #04 Közcük · T2 · sıcak, uyuşuk
- **İpuçları:** TUZ (eriyip camlaşmış tuz damlaları) · YEM (yemi ısıtıp kendine çeker) · ISI (>40°C)
- **Keşifte:** Sıcağı sever. Robotun motoru ısınınca (uzun sürüş) onu takip eder.
- **Gerçek form:** Kor kömür parçası gövde, kızıl çatlaklardan ışık, kısa çıra kolları.
- **Tehlike:** Düşük. Yaslandığı yerde robotu "ısıtır", pil hızlı biter.
- **Yakalama seti:** Termal Şok (soğuk) + **Isı Halkası** + Tuzak. Tuzağın yanına sıcak halka bırak. Közcük gelip kıvrılır ve uyuklar, o an kapsül.
- **İlke:** 3 (Isı Halkası pil yer: ne kadar harcarsın?)

#### #05 Ayazcık · T2 · ürkek, soğuk
- **İpuçları:** TUZ (tuzda kırağı yıldızları) · ISI (<0°C, soğuk nefes buharı) · SES (diş takırtısı, buz çatırtısı)
- **Keşifte:** Soğukta hızlanır, sıcakta yavaşlar. Koltuk altındaki soğuk ceplerde durur.
- **Gerçek form:** Buz kristalinden kirpi, buz mavisi. Her adımında kırağı tutar.
- **Tehlike:** Düşük. Kamera camını buğulatır.
- **Yakalama seti:** Termal Şok (sıcak) + **Tuz Şeridi** + Tuzak. Tuz buzu çözer: şeritten geçerken ayakları kayar, 5 sn yavaşlar.
- **İlke:** 2, gerçek dünyadan mizah (tuz buzu eritir)

#### #11 Buzgölge · T3 · bakış kuralı
- **İpuçları:** DOTS (alçak, uzun kollu silüet) · ISI (<0°C) · SES (ağır, soğuk nefes)
- **Keşifte:** Sehpanın altında yalnız iki beyaz göz görünür.
- **Gerçek form:** Sehpa altına sığacak kadar yassı, uzun kollu, buz mavisi gölge gövde. Ortada iki beyaz göz.
- **Tehlike:** Yüksek. **Kısa bakış (≤1 sn) onu geri çekilmeye zorlar. 3 sn'den uzun bakarsan fırlar.**
- **Yakalama seti:** Termal Şok (sıcak) + **Gözcü Tripodu** + Tuzak. Tripodu sehpaya bakacak şekilde bırak, 2 m uzaklaş. Robot uzaktayken Buzgölge dışarı süzülür, sen tripoddan izlersin. Çıktığı an arkadan yaklaş ve kapsülü at.
- **İlke:** 6 (360° bakış), 1, 18 cm bakış ve mobilya örtmesinin yıldızı

### FOTON (mor / beyaz) — ışığın enerjisi

#### #07 Pervane · T2 · ışık düşkünü
- **İpuçları:** TUZ (tuzda parıldayan kanat tozu) · DOTS (kanat çırpan silüet) · ISI (ışık yediği yer soğur, <0°C)
- **Keşifte:** Işığa gelir, karanlıkta kaybolur.
- **Gerçek form:** Mor-beyaz pullu, toz kanatlı iri güve. Gözleri ampul gibi parlar.
- **Tehlike:** Düşük. Fenerini "yer", fener kısa süre zayıflar.
- **Yakalama seti:** Karartma Kubbesi + *(boş slot)* + Tuzak. Robotun **gerçek beyaz farını** aç. Pervane gelip robotun etrafında döner. Onu ışıkla tuzağa kadar "yürüt", sonra kubbe.
- **İlke:** fiziksel şov (gerçek LED oyunun parçası), 4 (o seni izler)

#### #08 Fitilci · T2 · vızıltılı
- **İpuçları:** YEM (yemin ışığını emer, yem söner) · DOTS · SES (ölmekte olan floresan lamba vızıltısı)
- **Keşifte:** Işık kaynaklarının yanında durur, fenerin titremesine yol açar.
- **Gerçek form:** Eski floresan tüpüne benzeyen uzun ince gövde, uçlarında mor kıvılcımlar.
- **Tehlike:** Orta. Fenerini 3 sn söndürebilir.
- **Yakalama seti:** Karartma Kubbesi + **Strobe Flaş** + Tuzak. Aşırı besleme: 8 sn içinde 3 flaş çak. Fitilci ışıktan şişer ve ağırlaşır, o an kubbe. Seğirtgen tek ve zamanlı flaş ister, Fitilci üç hızlı flaş.
- **İlke:** 3 (flaş hakkı sınırlı), fiziksel şov

#### #12 Aynacık · T3 · yalnız arkadan görülür
- **İpuçları:** TUZ (ayna simetrisi, sağ-sol ters ayak izleri) · DOTS (baş aşağı silüet) · SİNYAL (radyoda "ARKANDA")
- **Keşifte:** Ona doğrudan bakarsan kaybolur ve robotun bağlantı sinyali düşer (ekranda parazit).
- **Gerçek form:** Cam ve ayna kırıklarından insansı bir silüet. Yansıması hep ters.
- **Tehlike:** Orta-yüksek. Doğrudan bakışta parazit, uzun bakışta bağlantı kopması.
- **Yakalama seti:** Karartma Kubbesi + *(boş slot)* + Tuzak. Robotu ters çevir, **geri geri** yaklaş ve 360° kamerayla arkana bak. Aynacık yalnız robotun arkasında kalırken görünür kalır.
- **İlke:** 6 (360° kamera bir oyun mekaniği oluyor)

### AKIM (sarı) — en nadir, en değerli; Seviye 3'te açılır

#### #13 Kıvılcık · T3 · kaotik
- **İpuçları:** YEM (yem statikle zıplar) · ISI (kıvılcım sıcağı, >40°C) · SİNYAL (radyoda çıtırtı ve yanıp sönen bir frekans numarası)
- **Keşifte:** Priz ve TV gibi elektronik noktalar arasında zıplar.
- **Gerçek form:** Sarı kıvılcım topu, çatal kuyruklu, iki nokta gözlü.
- **Tehlike:** Yakınındayken pil hızlı erir ve görüntü parazitlenir.
- **Yakalama seti:** Topraklama Kazığı + **Radyo** + Tuzak. 2 m yakınında radyoyu 2 sn tutup frekansını kilitle. Kilitliyken 5 sn sabit kalır, kazığı çak.
- **İlke:** 3, 1

#### #14 Taklitçi "M8" · T4 · sahte istasyon
- **İpuçları:** YEM (yemi yutar, yem kaybolur) · DOTS (içi boş kutu silüeti) · SİNYAL (radyoda "GEL… BONUS…")
- **Keşifte:** Boş bir köşede ekrana parlak, cazip bir **"BONUS M8 İSTASYONU"** gibi yansır. Odada M8 yoktur.
- **Gerçek form:** ArUco kâğıdı taklidi yapan yassı fener balığı. Ağzı istasyon kapağı gibi ikiye açılır.
- **Tehlike:** Çok yüksek. Sahte istasyonla etkileşime girersen robotu 4 sn içine çeker, pilin yarısını ve gövdeden bir can alır.
- **Yakalama seti:** Topraklama Kazığı + **Gözcü Tripodu** + Tuzak. Tripodu sahte istasyona baktır, 2 m uzaklaş. Robot gidince Taklitçi gerçek ağzını açar. Kapanması 5 sn sürer, o arada koşup kazığı çak. 0,45 m/sn ile 2 m = 4,4 sn, sıkı bir yarış.
- **İlke:** 3 (açgözlülük cezası), sırrın parçası (sahte işaret)

#### #15 Hat Yılanı · T4 · işaret ağının içinde yaşar
- **İpuçları:** TUZ (tuzda kömürleşmiş çizgi) · YEM (yemi başka bir istasyona ışınlar) · SİNYAL (radyoda istasyon numaraları: "M3… M4…")
- **Keşifte:** **Duvarın içinden geçebilen tek tür.** 15 sn'de bir bir işaretten ötekine şimşek gibi atlar. Bulunduğu istasyonun sinyali kuvvetlenir.
- **Gerçek form:** İşaretten işarete akan sarı akım yılanı. Gövdesinde ArUco desenine benzeyen kare pullar.
- **Tehlike:** Yüksek. Atladığı istasyondaki aletlerini başka yere taşır.
- **Yakalama seti:** Topraklama Kazığı + **Tuz Şeridi** + Tuzak. Sıradaki istasyonu tahmin et (radyo numarayı söyler). İstasyonun önüne tuz çemberi dök. İçine atlayınca çemberden çıkamaz, kazığı çak.
- **İlke:** 3, sırrın merkezi (işaretlerin enerjiyle beslendiğini gösterir)

### Şirket notları (wiki'ye düşen kara mizah) **[öneri]**
- Tırtıklayıcı: "Çarkta 9 saat koşar, mola istemez. Örnek çalışan."
- Fıldır: "Top olunca kendi kendine yuvarlanıyor. Lojistik departmanına transfer edildi."
- Kör Uğultu: "Kulaklık dağıtmadık, gerek yok."
- Taklitçi: "M8 diye bir istasyonumuz yok. Henüz."
- Hat Yılanı: *(sansürlü)* "Bu kayıt Genel Müdürlük onayıyla silinmiştir."

---

## 6. Kontratlar **[öneri]**

Şirket her tur önüne **2-3 kontrat kartı** koyar. Kartlar şirket seviyesine göre otomatik seçilir. Her kartta tip, zorluk, ihbar bölgesi ("M2 - Koltuk"), arıza modifikatörü, taban ödül ve sigorta primi yazar.

| Kontrat | Ne yaparsın | Öne çıkan duygu | Açılış |
|---|---|---|---|
| **Teşhis** | Türü bul, M0'a dön. Yakalama yok | Merak, güvenli para | Sv1 |
| **Yakalama Avı** | Aşama 1 + Aşama 2 | Aksiyon, tatmin | Sv1 |
| **Kalıntı Kurtarma** | Yaratık evdeyken 3 istasyona bırakılmış enerji çekirdeklerini topla. Her çekirdek +ödül getirir ama yaratığı huzursuzlaştırır | Açgözlülük | Sv2 |
| **Bilinmeyen Tür Deneyi** | Hiç görülmemiş türde 3 aleti dene, raporu doldur, sağ dön. Büyük **İlk Keşif Primi** | Keşif | Sv2 |
| **Kayıp Robotun İzi** | M1, M3, M5'te önceki robotların hurdası. **Zaman-Yankısı Saati** ile son anlarını incele. Hurda robot, **kendi gerçek robotumuzun LiDAR 3B taramasıdır** **[karar]**. Tutanak: hangi tür, hangi alet, şimdi nerede | Dedektiflik, hikâye | Sv3 (sırrın açıldığı kontrat) |
| **Sahte Sinyal Denetimi** | İstasyonları radyo ve çanakla ölç, sahte olanı damgala. Birisi Taklitçi'dir | Dikkat | Sv4 |
| **Çift Anomali** | Zıt kurallı 2 tür aynı evde, örneğin sese saldıran Kör Uğultu ile ışığa gelen Pervane | En yüksek gerilim | Sv4 |

---

## 7. Tekrarı kıran ama kalıbı bozmayan rastgelelik **[öneri]**

Aynı salonda 20+ tur oynanacak. Tekrar hissini doğuran şey oda değil, ezberlenen yaratık ve zamanlamadır. Dört katman var, ama hepsinin üstünde **3 sabit kural** duruyor.

**Sabit kurallar (oyuncu bunlara güvenir):**
1. Çekirdek döngü hiç değişmez: 3 slot, 3 ipucu, M0'a dönüş, kırıcı + tuzak.
2. Bir turda **en çok 1 arıza modifikatörü + en çok 1 sürpriz olay** olur.
3. Her türün ipuçları ve zaafı hep aynıdır. Rastgelelik "ne", "nerede" ve "ne zaman" sorularındadır, kurallarda değil.

| Katman | Ne değişir | Örnek |
|---|---|---|
| 1. Tür torbası | Açık türler torbaya girer ve hepsi çıkmadan tekrar yoktur. Aynı tür arka arkaya gelmez. ~3 turda bir hiç görülmemiş tür garanti edilir | 5 tur, 5 farklı yüz |
| 2. Yuva ve ihbar | Yaratığın yuvası her tur başka bir mobilya + istasyon çiftidir | Tırtıklayıcı bir tur koltukta, bir tur kitaplıkta |
| 3. Arıza modifikatörü (%50) | Tek bir genel çarpan | **Voltaj Dalgalanması** (oda daha karanlık) · **Soğuk Hava** (pil %20 hızlı biter, tuz izi uzun kalır) · **Akustik Parazit** (çanak gürültülü) · **Bereketli İhbar** (+2 kalıntı çekirdeği) |
| 4. Gerilim yönetmeni | Görünmez bir gerilim sayacı (0-100). Düşükken küçük olaylar olur (silüet, tıkırtı), ortada araç aksar (fener titremesi), tepede 15-25 sn av başlar, ardından **zorunlu 25 sn sakinlik** gelir | Ritim kuralı (ilke 1) |
| + Sürpriz olay (%30) | **Ek Mesai Talebi:** M0'a 1 m kala "M5'teki paketi de alırsan maaş ×2, 45 sn'n var" · **Şakacı Dost:** zararsız bir anomali kameranı siler, pile +%30 verir · **Tuhaf Arıza:** "korna çalınca robot 1 sn ileri fırlar", kuralını sen çözersin |

---

## 8. Ekonomi ve sigorta **[öneri: Deep Research rakamları, oynayarak ayarlanacak]**

| Seviye | Tur süresi | Taban ödül | Aşama 1 (teşhis) | Aşama 2 (yakalama) | İlk Keşif Primi | Sigorta primi |
|---|---|---|---|---|---|---|
| T1 | ~3,5 dk | 90 Cr | %35 → 32 Cr | 90 Cr | +60 Cr | 35 Cr |
| T2 | ~4,5 dk | 240 Cr | 84 Cr | 240 Cr | +140 Cr | 71 Cr |
| T3 | ~5,5 dk | 540 Cr | 189 Cr | 540 Cr | +260 Cr | 173 Cr |
| T4 | ~6,5 dk | 1.050 Cr | 368 Cr | 1.050 Cr | +420 Cr | 333 Cr |

- **Teşhis kontratı** yalnız Aşama 1'dir ve tabanın %60'ını öder.
- **Yanlış teşhis:** tabanın %15'i kesilir ve yaratık huzursuzlaşır.
- **Robot hurda olursa** (gövde 3 darbede sıfırlanır ya da sanal pil biter):
  - *Sigortasızsan:* o turun parası 0, taşınan tek kullanımlıklar yanar, toplanan ipuçlarının yalnız %35'i kurtulur, tamir bedeli maaştan kesilir.
  - *Sigortalıysan:* nakit tazminat yoktur. Ölüp para kasmak böylece imkânsız kalır. Ama eşyalar iade edilir, ipuçları %100 kaydolur (kara kutu) ve bir sonraki başarılı dönüşte İlk Keşif Priminin %75'i ödenir.
  - Mantık şu: tanıdığın türde sigortasız oynamak kârlıdır, yeni ve tehlikeli türde sigorta korkuyu sabitler. Sigorta her tur ödenen bir vergiye dönüşmez.
- **Grind karşıtı:** Aynı T1 kontratını 3 kez üst üste alana "Bölge Stabilizasyon Kesintisi" uygulanır (-%50). Üst seviye her zaman dakika başına daha kârlıdır.
- **Kalıcılık:** Kovulma ya da sıfırlama yok. Kredi, yükseltmeler ve wiki kalıcıdır.

**Yükseltmeler (örnek 6 tane, açılış şartı = wiki'de teşhis edilmiş tür sayısı):**

| Yükseltme | Fiyat | Şart | Etki | Şirket notu |
|---|---|---|---|---|
| Batarya Lv1 | 150 | — | Sanal pil +%25 | "Yedek hücre aktifleştirildi." |
| Fener Isı Bloğu | 200 | — | Flaş soğuma -%35 | "Eriyen plastik alüminyumla değişti." |
| Motor Yazılım Kilidi Lv2 | 320 | 1 tür | Oyun hız sınırı yükselir (gerçek tavan 0,45-0,47 m/sn, bkz. not) | "Motor zaten hızlıydı, lisans açtık." |
| Ağır Yük Tork Modu | 480 | 2 tür | Dolu tuzak cezası -%25 → -%15 | "Garanti dışı akım profili." |
| Işın Stabilizatörü | 1.000 | 4 tür | Halat çekme +%30 | "Titreme bastıran ikinci algoritma." |
| M0 Rezonatör | 1.500 | 5 tür | M0 sinyal menzili +%40 | "Robotu kaybederseniz bunu da ödersiniz." |

> **Not:** Robotun gerçek en yüksek hızı ~0,45-0,47 m/sn. Bu yüzden normal oyun hızı bunun altında tutulmalı (örn. 0,35 m/sn), "hız yükseltmesi" gerçek tavana doğru açılmalı. Deep Research'teki 0,52-0,58 m/sn değerleri donanımda yok. **[açık]**

---

## 9. Fiziksel oda şovu: buzzer + beyaz LED + RGB **[öneri]**

**RGB yerleşimi:** 4 adet 4 bacaklı RGB LED, iki bağımsız grup. **Grup A (ön, 2 LED)** robotun "duygusunu" ve seçili aleti gösterir. **Grup B (alt, 2 LED)** halıya vuran **renk sızmasıdır**: aile rengi ya da tehlike.

| An | Buzzer (pasif piezo) | Grup A | Grup B | Beyaz LED (röle) |
|---|---|---|---|---|
| Kontrat başlar | Kurumsal 3 nota (C5-E5-G5) | beyaz | söner | 1 göz kırpma |
| Yaratık yaklaşıyor (Geiger) | Uzakta 200-500 Hz tık, yakında 1-2 kHz, 1 m içinde 470→3200 Hz tarama | — | kırmızı yavaş nabız | — |
| İpucu bulundu | 880→1175 Hz neşeli iki bip | yeşil | — | — |
| Korkma (gölge belirdi) | 900→1900→650 Hz cıyaklama | beyaz-mor çakma | — | — |
| Kamuflaj kırıldı | Yükselen tarama 400→2400 Hz | aile rengi | **aile rengi sabit** (halı boyanır) | — |
| Strobe Flaş | Kısa "çat" 3 kHz | beyaz | beyaz | **tam güç tek çakma** |
| Ölü Taklidi | 1200→220 Hz "güç kesildi" sonra sessizlik | söner | söner | söner |
| Buzzer Düellosu (Çınlak) | 4 nota 500-3000 Hz, yanlışta 200 Hz çatlak ses | nota rengi | nota rengi | — |
| Son 30 sn / av | Hızlanan geri sayım bip'i | kırmızı hızlı nabız | kırmızı hızlı nabız | düzensiz titreme* |
| M0 zafer | 1,5 sn 8-bit maaş melodisi + yerinde sağ-sol sevinç dansı | yeşil | yeşil | 2 göz kırpma |
| M0 fiyasko | İnen "trombon" (600→150 Hz) | sönük turuncu | sönük turuncu | — |

\* Beyaz LED röleyle sürülüyor. Röle mekaniktir, hızlı titreme onu yıpratır. Titreme saniyede 2-3 çakmayı geçmemeli. Hızlı efektler RGB'ye bırakılmalı.

**Arduino bağlantı notu:** `robot_kontrol.ino` bugün `B <hz> <ms>`, `C <n>`, `X <n>`, `L`, `F`, `K` komutlarını biliyor ve buzzer şovunun çoğu bunlarla yapılabilir. RGB için yeni bir komut gerekir, örneğin `G <grup> <r> <g> <b> <mod>` **[öneri]**. Uno'nun PWM bacaklarının hepsi (3, 5, 6, 9, 10, 11) dolu ya da başka işte. İki grup × 3 renk = 6 bacak gerekir: 13, A2, A3, A4, A5 ve yedek röle sökülürse 5. Bunlarla 7 düz renk aç/kapa yapılabilir, ara tonlar ve "nefes" için yazılımsal PWM gerekir. **[açık]**

---

## 10. Arayüz ve kontrol özeti

**Xbox kumandası [karar: ilk 4 satır]**

| Tuş | İş |
|---|---|
| RT (analog) | Gaz |
| LT | Fren / geri |
| Sol analog | Direksiyon |
| Sağ analog + jiroskop | 360° bakış |
| A **[öneri]** | Seçili aleti kullan / bırak |
| LB / RB **[öneri]** | Slot değiştir (1-2-3) |
| X **[öneri]** | Far aç/kapa |
| B (basılı) **[öneri]** | Ölü Taklidi |
| Y **[öneri]** | Defter (ekranın %35'ini kaplayan yan panel, oyun durmaz) |
| Sağ analog tık **[öneri]** | Arkaya bak (anında 180°) |

**Dokunmatik [öneri]:** Sol altta sanal joystick. Sağ altta en çok 3 büyük tuş: Kullan, Slot, Arkaya bak. Üstte küçük bir Defter sekmesi. Kumanda bağlanınca dokunmatik tuşlar gizlenir.

**Ekran [öneri]:** Ekranda can barı ya da kalabalık HUD yok. Tehlike ekran kenarında nabız, kulaklıkta kalp atışı ve robottan gelen Geiger sesiyle duyulur. Sol üstte pil ve gövde (3 küçük kare), altta 3 slot ikonu, sağ üstte seçili sensörün okuması olur.

---

## 11. 6 altın ilke (her tasarımın kontrol listesi) **[karar]**

1. **Gerilim ↔ rahatlama ritmi.** Keşif → karşılaşma → M0.
2. **Pasif bekleme yok.** Her alet 1-2 sn içinde tepki görür.
3. **Risk-ödül.** "Şimdi dönüp güvenli maaşı mı alayım, yoksa yakalamaya mı gideyim?"
4. **Kovalayan ↔ kaçan dengesi.** T1'de sen kovalarsın, T3-T4'te yaratık da seni avlar.
5. **Yavaş hız avantaja.** 0,45 m/sn bir plan oyunudur. Dolu tuzak robotu daha da ağırlaştırır.
6. **Harita yok, ses ve 360° bakış var.** Yön 3B sesten ve robottan gelen gerçek seslerden bulunur.

---

## 12. Açık sorular (karar bekleyen)

- **Beyaz LED mekanik mi, ambiyans mı?** 3 Ara kaydında "robottaki LED oyun mekaniği değil, yalnız ambiyans" yazıyor. Bu wikide gerçek beyaz LED üç türde mekaniğin parçası: Strobe Flaş (Seğirtgen, Fitilci) ve Far (Pervane). Onaylanmazsa bunlar ekranda yazılımsal flaşa çevrilir, LED yine eşzamanlı çakar ama sonucu belirlemez.
- Oyun hızı tavanı: 0,35 m/sn mi, tam 0,45 m/sn mi? Hız yükseltmesi olacak mı?
- RGB için Uno bacak düzeni ve yeni `G` komutu.
- Final: sır açıldıktan sonra oyuncu ne seçer (şirketi ifşa mı, kota mı)?
- İlk dikey dilim (vertical slice): hangi 2-3 tür ve 2 kontrat önce cilalanacak? Öneri: Tırtıklayıcı + Fıldır + Buzgölge, Teşhis + Yakalama.
