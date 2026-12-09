# Stillhouse Saha Kitabı (oyun wikisi)

Son güncelleme: 7 Aralık 2026. Kararlar `oyun-kararlar.md` dosyasından gelir, çelişirse o geçerli.

> **Ne karar, ne öneri:** Hikâye, aletler, sensörler, yaratık adları, kökenleri ve enerji üçlüleri **karar**. Kitap oyunun başından **tam dolu** gelir. 10 yaratığın sayfası da onaylı. Eski wiki (15 yaratık, Pinti) git geçmişinde: `f874902`.

---

## 1. Hikâye

**Stillhouse Inc.** evlerdeki hayaletleri temizleyen bir şirket. Ev sahibi arar, şirket bir robot yollar. Robotun sinyali için evin duvarlarına **sinyal kuleleri** kurulur.

Oyuncu robotu telefondan uzaktan yöneten saha operatörü. Kuleler robotun sinyalini taşır, iş bitince evde kalır ve bakımını şirket yapar.

---

## 2. Ev ve kuleler

| Oyunda | Gerçekte | Ne işe yarar |
|---|---|---|
| **Kapı** | Başlangıç ArUco'su, daha büyük ve farklı görünür | Portal açılır, şirkete bağlanılır |
| **Sinyal Kulesi** | Duvardaki ArUco kâğıtları | Robot kuleden uzaklaşınca görüntü parazitlenir, "en yakın kuleye git" denir. Gerçekte konum kayması düzeltilir. |
| **Bölge** | Bir kulenin çevresi | Yaratığın saklandığı küçük alan. Her tur başka bir kuleye düşer. İpuçları yalnız orada çıkar. |

---

## 3. Portal ve para

- Kapıda portal açmak **sabit ücret**. Bir portalda alet değişimi, yeni pil ve teslim birlikte yapılır. Az portalla iş bitirmek ustalık.
- **Teşhis bildirmek bedava**, kule sinyaliyle gider.
- Robot en fazla **3 eşya** taşır. Neyi alacağını iyi seç.
- Robotun **3 vitesi** var: yavaş, normal, hızlı. Hızlı giden robot pili daha çok yer ve motoru daha çok ses çıkarır. Sese gelen yaratıklar bunu duyar.
- Pil azalınca yenisi portaldan gelir, yani para gider.
- Robot çok hasar alırsa ya da pili biterse **bozulur**. Bozuk robotu Kapı'ya geri sür. Şirket gerisini halleder, robot sigortasını da kendisi keser. Robot her bozulduğunda sigorta biraz pahalanır.
- Fotoğraf çekmek **ekstra para** getirir.
- Sayılar (ücret, sigorta, ödül) **açık**, prototipte dengelenecek.

---

## 4. İşler

Tek kontrat. Her iş tecrübe puanı (TP) kazandırır, TP biriktikçe seviye atlarsın.

1. **Tespit:** Yeni operatörler yalnız tespit yapar. Tür aletleriyle yaratığın 3 enerjisini bul, defterde işaretle, türü bildir ve Kapı'ya dön. Yakalamaya başka bir ekip gelir.
2. **Yakalama:** Seviyen yükselince yakalama işleri de gelir. Türü bul, baskın enerjiyi tahmin et, doğru yakalama aletini getir ve yakala. İstersen yakalamadan dönebilirsin, ama yalnız tespit parasını alırsın.

Temel ekipmanı şirket verir. Paranla portal, ekstra eşya ve kozmetik (robotun görünümü, ofis odan) alırsın.

---

## 5. Robotun üstündeki sensörler (slot kaplamaz)

| Sensör | Ne yapar | Kime daha duyarlı |
|---|---|---|
| **Tılsım** | Robotta asılı madalyon. Bölgeye yaklaşınca titrer. | Ruhsal türler |
| **Termometre** | Normal ev 18-26°C. Bölgede düşer ya da yükselir. | Isı türleri (ama başkaları da oynatabilir) |
| **Telsiz** | Robotun gerçek buzzer'ından cızırtı ve sesler. Tehlike yakınsa saklan. | Ses türleri |
| **Kamera** | Fotoğrafı oyuncu çeker. Yaratık genelde tehlike anında görünür. | Hepsi |

Sensörler hemen ipucu vermez. Bazen susar, bazen boşuna öter. Bedava ipucu yok.

---

## 6. Tür aletleri (slot kaplar)

| Enerji   | Alet             | Tepki                                                        | Bitiyor mu                                                                                    |
| -------- | ---------------- | ------------------------------------------------------------ | --------------------------------------------------------------------------------------------- |
| Madde    | **Tuz**          | Dökülen tuzda iz, dağılma                                    | Sınırlı, dikkatli dök                                                                         |
| Ses      | **Diyapazon**    | Yere konur. Kendiliğinden çınlar, çatalları titrer.          | Bitmez, ama çınlaması da sestir. Sese gelen yaratıklar onu duyar.                             |
| Isı      | **Mum**          | Sıcak türde harlar, soğuk türde söner                        | Zamanla kendiliğinden erir ve söner. Bazı yaratıklar söndürür. Arada boşuna titrer, irkiltir. |
| Işık     | **Prizma**       | Yere konur. Far ona tutulunca renklerde fazladan bant çıkar. | Bitmez, ama far pil yer                                                                       |
| Elektrik | **Ampul**        | Titrer, kendiliğinden yanar, patlar                          | Patlarsa yenisi gerekir. Patlama da ipucu.                                                    |

**Tepkiler olasılıklı.** Alet her denemede tepki vermez. Tepki yoksa ya o enerji yok, ya yaratık o an orada değil, ya da şans tutmadı. Aletler çoğunlukla yaratığın bölgesinde tepki verir, ama arada başka yerde de yanıltabilir. Robot aletin dibinde beklerse yaratık yaklaşmaz. Aleti bırak, biraz uzaklaş ve izle. Aletler ve sensörler arada boşuna tepki verir, ama sahte tepki tekrar etmez. Emin olmak için aynı yerde tekrar dene.

---

## 7. Defter

- Defter 10 yaratığın enerji üçlüsünü gösterir.
- **Otomatik işaretlemez.** Oyuncu ipucunu gördüğünden eminse kendisi tıklar: "var", "yok" ya da boş.
- Defterde 10 yaratığın tablosu var. Oyuncunun işaretlerine göre uymayan yaratıkların üstü çizilir, uyanlar yuvarlak içine alınır.
- 3 "var" ya da 2 "yok" türü tek başına bırakır. Ama tepkiler olasılıklı olduğu için "yok" demek risklidir.
- Tur bitince rapor gerçeği açar: yaratık kimdi, hangi tepki gerçekti, hangisi yanıltmaydı.

---

## 8. Yakalama aletleri

Her yaratığın 3 enerjisinden biri **baskın**. Yakalama aleti baskına göre seçilir. Yanlış alet çalışmaz ve robot hasar alır. Yakalama da olasılıklı: alet tutmazsa baskın mı yanlış, şans mı tutmadı, emin olunamaz.

| Baskın | Alet | Nasıl yakalar |
|---|---|---|
| Madde | **Cam Fanus** | Yaratığın üstüne kapatılır. Robot çok yaklaşmak zorunda. |
| Ses | **Gramofon** | Yaratık kızdırılır, ses, titreşim ya da şarkı çıkarır. Ses plağa kaydedilir, yaratık plak olur. Kayıtta robot kıpırdamaz, telsiz susar. |
| Isı | **Termos** | Yaratığın sıcağını ya da soğuğunu içine çeker. Kapak zamanında kapanmazsa yaratık geri çıkar ve saldırır. |
| Işık | **Ayna** | Far ile iki ayna karşılıklı tutulur. Yaratık aradaki sonsuz yansımaya hapsolur, aynalar yaklaşıp kutu gibi kapanır. |
| Elektrik | **Leyden Şişesi** | Eski elektrik kavanozu, yaratığı emer. Fazla tutulursa patlar: robot hasar alır, yavaşlar, yaratık kovalar. |

Ön hazırlık yok. Önemli olan aleti doğru anda, doğru biçimde kullanmak.

**Kullanma biçimini diğer iki enerji belirler.** Baskın enerji aleti seçer, ikincil enerjiler yakalamaya kendi zorluğunu ekler. Aynı aleti kullanan iki yaratığın ikincilleri farklı olduğu için hiçbiri aynı yakalanmaz. Kitabı okuyan, görmediği bir yaratığın nasıl yakalanacağını da tahmin edebilir.

| İkincil enerji | Yakalamaya etkisi |
|---|---|
| Madde | Bedeni ağır, robotu çeker ya da iter. Direksiyonla direnmek gerekir. |
| Ses | Sese tepki verir. Ne zaman durup ne zaman hareket edeceğini sesler belirler. |
| Isı | Alet ısınır ya da donar, süre sınırı vardır. |
| Işık | Farın açık ya da kapalı olması önemlidir. |
| Elektrik | Robotu bozar: kamera parazitlenir, kontrol takılır. |

---

## 9. Yaratıklar

Genel bakış:

| # | İsim | Enerji | Baskın | Isı | Tür | Yakalama |
|---|---|---|---|---|---|---|
| 1 | Karakoncolos | Madde · Ses · Isı | Isı | Soğuk | Bedenli | Termos |
| 2 | Kobold | Madde · Ses · Işık | Madde | - | Bedenli | Cam Fanus |
| 3 | Gremlin | Madde · Ses · Elektrik | Elektrik | - | Bedenli | Leyden Şişesi |
| 4 | Ifrit | Madde · Isı · Işık | Isı | Sıcak | Ruhsal | Termos |
| 5 | Barghest | Madde · Isı · Elektrik | Madde | Sıcak | Bedenli | Cam Fanus |
| 6 | Changeling | Madde · Işık · Elektrik | Işık | - | Bedenli | Ayna |
| 7 | Lampad | Ses · Isı · Işık | Işık | Sıcak | Ruhsal | Ayna |
| 8 | Dullahan | Ses · Isı · Elektrik | Ses | Soğuk | Ruhsal | Gramofon |
| 9 | Kikimora | Ses · Işık · Elektrik | Ses | - | Ruhsal | Gramofon |
| 10 | Wisp | Isı · Işık · Elektrik | Elektrik | Soğuk | Ruhsal | Leyden Şişesi |

Her yakalama aleti 2 yaratığa düşer. Isı türlerinin 3'ü sıcak, 3'ü soğuk.

---

### 1. Karakoncolos
*Türk folkloru. Zemheri denen en soğuk kış gecelerinde dışarıda dolaşan kıllı bir yaratık. Yolculara adlarıyla seslenir.*

- **Enerji:** Madde · Ses · **Isı** (soğuk)
- **İzleri:** Bölgesinde termometre 10°C'nin altına düşer. Yakılan mum söner. Dökülen tuzun üstünde kırağı oluşur. Diyapazon buz tutar, çınlaması boğuklaşıp kesilir.
- **Huyu:** Sakinken bir köşede bekler. Sinirlenirse robotun önüne geçip yolunu keser. Robot bir süre hiç kıpırdamazsa soğuk nefesi kamerada buğu olarak görünür.
- **Dikkat:** Yaklaştığında telsizdeki cızırtı tamamen kesilir. Telsiz susarsa Karakoncolos çok yakındadır.
- **Yakalama:** Termos ile yakalanır. Termos açılınca ağır bedeniyle robotu kendine doğru çeker. Telsizden adınla seslendiğinde robotu kıpırdatma, yoksa kaçar.

### 2. Kobold
*Alman folkloru. Küçük ve yaramaz bir ev ruhu. Parlak şeylere bayılır. Kobalt metalinin adı ondan gelir.*

- **Enerji:** **Madde** · Ses · Işık
- **İzleri:** Dökülen tuzda minik ayak izleri çıkar. Diyapazon kesik kesik, kıkırtı gibi titrer. Prizmaya ışık tutulunca kısa bir kıvılcım parlar.
- **Huyu:** Çok hızlıdır ve hemen kaçar. Robota pek zarar vermez ama işi uzatır. Yeni dökülmüş tuza dayanamaz, gelip karıştırırken görünür olur.
- **Dikkat:** Dökülen tuzu dağıtıp başka bir yere taşır. Bu yüzden tuzda iz bulduğun yer onun asıl bölgesi olmayabilir.
- **Yakalama:** Cam Fanus ile yakalanır. Kıkırdarken dikkati dağınıktır, yaklaşmak için en iyi an budur. Farın kısa kısa yanıp sönmesi onu meraklandırır, ama far sürekli açık kalırsa gözü kamaşır ve kaçar.

### 3. Gremlin
*İngiliz folkloru. İkinci Dünya Savaşı'nda pilotlar, uçaklarını bozduğuna inandıkları küçük yaratıklara Gremlin derdi.*

- **Enerji:** Madde · Ses · **Elektrik**
- **İzleri:** Ampul titrer ve sık sık patlar. Dökülen tuzda tırnak izleri kalır. Diyapazon, biri çatalına vuruyormuş gibi metalik tıkırdar.
- **Huyu:** Makinelere bayılır, bu yüzden robota ilgi duyar ve motor sesine gelir. Robota yaklaşırsa farı söndürebilir, kamerayı parazitlendirebilir.
- **Dikkat:** Isı türü değildir ama yanındayken termometre anlamsız değerler gösterir. Termometreye bakıp Isı işaretleme.
- **Yakalama:** Leyden Şişesi ile yakalanır. Elektriği şişeyi çok hızlı doldurur, geç kapatılırsa şişe patlar. Robot durursa ilgisini kaybedip uzaklaşır. Yanındayken robotun üstüne atlayıp onu savurabilir.

### 4. Ifrit
*Arap folkloru. Ateşten doğmuş, güçlü ve gururlu bir varlık.*

- **Enerji:** Madde · **Isı** (sıcak) · Işık
- **İzleri:** Mum harlar ve alevi yükselir. Prizmaya ışık tutulunca turuncu bant belirgin çıkar. Dökülen tuz isle kararır.
- **Huyu:** Uzun süre sakin kalır, ama sinirlenince en tehlikeli yaratıklardan biri olur. Yanında yanan mum eriyip sönerse bunu hakaret sayar ve öfkeyle ortaya çıkar. Ona yakın mum koyan bu tehlikeyi göze almış olur.
- **Dikkat:** Isısını saklar, termometre normal gösterir. Onun sıcaklığını yalnızca mum ele verir.
- **Yakalama:** Termos ile yakalanır. Far kapalıyken alevi karanlıkta parlar ve yerini belli eder. Far yakılırsa bunu meydan okuma sayar: termos daha çabuk dolar ama Ifrit daha çabuk saldırır.

### 5. Barghest
*Kuzey İngiltere folkloru. Gözleri kor gibi yanan iri bir kara köpek. Onu görenin başına kötü bir şey geleceğine inanılır.*

- **Enerji:** **Madde** · Isı (sıcak) · Elektrik
- **İzleri:** Dökülen tuzda iri pençe izleri çıkar. Mum harlar. Hırlaması duyulduğunda ampul de titrer.
- **Huyu:** Robotu görünce peşine düşer. Robot kaçarken arkasında görünür olur. Bu an fotoğraf için çok zordur ama en çok parayı getirir.
- **Dikkat:** Kovalarken kendi bölgesinin dışına çıkar ve başka kulelerin yanında da iz bırakır. İz gördüğün her yer onun bölgesi değildir.
- **Yakalama:** Cam Fanus ile yakalanır. Peşindeyken fanus kapatılamaz, ama üstüne atıldığı an en yakın olduğu andır. Sıcak nefesi fanusu kısa sürede buğular, bu yüzden hızlı olmak gerekir. Yanındayken ekran karıncalanır.

### 6. Changeling
*Kelt folkloru. Perilerin aldıkları bir şeyin yerine bıraktıkları sahte kopyaya Changeling denir.*

- **Enerji:** Madde · **Işık** · Elektrik
- **İzleri:** Prizmaya ışık tutulunca renkler yerinden kayar. Ampul sönük yanar. Dökülen tuzdaki iz bazen görünür, bazen kaybolur.
- **Huyu:** Bölgede kendisinin sahte bir kopyasını gösterir, kendisi başka bir yerde saklanır. Kopyaya yaklaşan robota gerçeği arkadan saldırır. Kopyanın ayağının altında gölge yoktur. Gölgesi olan gerçek Changeling'dir.
- **Dikkat:** Aletlere en güçlü tepkiyi verdiği enerji hiçbir zaman baskın enerjisi değildir. Yakalama aletini seçerken buna dikkat et.
- **Yakalama:** Ayna ile yakalanır. Aynada kendi gerçek yüzünü görünce bir an donar, aynaları kapatmak için en iyi an budur. Aynaların arasında çırpınırken robotu iter. Yanındayken direksiyon geç tepki verir.

### 7. Lampad
*Yunan mitolojisi. Yeraltı tanrıçası Hekate'nin meşale taşıyan perileri. Karanlıkta kaybolanlara yol gösterirler.*

- **Enerji:** Ses · Isı (sıcak) · **Işık**
- **İzleri:** Prizmaya ışık tutulunca parlak, altın renkli bir bant çıkar. Mum hafifçe harlar. Diyapazon uzaktan gelen bir ezgiyle aynı notada çınlar.
- **Huyu:** Uzakta yanıp sönen bir ışık olarak görünür ve robotu yanına çağırır. Far kapatılıp karanlıkta beklenirse kendisi yaklaşır.
- **Dikkat:** Işığının peşine düşen robotu bölgesinin dışına, boş bir köşeye götürür. Işığı takip etmek zaman ve pil kaybettirir.
- **Yakalama:** Ayna ile yakalanır. Meşalesinin ışığı aynalar arasında kendiliğinden yansır, far açmaya gerek kalmaz. Şarkısına telsizden aynı ezgiyle karşılık verilirse yaklaşır. Meşalesi aynaları hızla ısıtır, yakalama uzarsa aynalar çatlar.

### 8. Dullahan
*İrlanda folkloru. Kesik başını elinde taşıyan, kara atlı bir süvari. Atını durdurduğu evde birinin öleceğine inanılır.*

- **Enerji:** **Ses** · Isı (soğuk) · Elektrik
- **İzleri:** Diyapazon nal sesi ritmiyle, vuruş vuruş çınlar. Mum söner. Uzaktaki ampul titreyerek yanıp söner.
- **Huyu:** Gözleri yoktur, sesle avlanır ve robotun motor sesine yönelir. Robot durup beklerse nal sesi yaklaşır ve kamerada başsız bir gölge belirir.
- **Dikkat:** Telsizin cızırtısı da bir sestir. Telsiz açık kaldıkça Dullahan robotu daha kolay bulur, kapatırsan da uyarıları duyamazsın.
- **Yakalama:** Gramofon ile yakalanır. Telsizin sesiyle kışkırtılınca kırbacını şaklatır ve bu ses plağa kaydedilir. Soğuğu gramofonun iğnesini dondurur, kayıt uzarsa iğne takılır. Kayıt sırasında kamera kararır, olanları yalnızca seslerden anlarsın.

### 9. Kikimora
*Slav folkloru. Geceleri evde ip eğiren, tıkırdayan küçük bir ev ruhu. Uyuyanların göğsüne çöküp kâbus gördürdüğüne inanılır.*

- **Enerji:** **Ses** · Işık · Elektrik
- **İzleri:** Diyapazon düzenli bir tık tık ritmiyle titrer. Prizmaya ışık tutulunca koyu bir gölge bandı çıkar. Ampul kısa kısa yanıp söner.
- **Huyu:** Sinsidir. Robot dururken sessizce yaklaşır, robot hareket edince olduğu yerde donar. Uzun süre kıpırdamayan robotun yanında tıkırdamaya başlar.
- **Dikkat:** Başka yaratıkların seslerini taklit eder. Telsizde nal sesi ya da hırlama duyarsan bunun Kikimora olabileceğini unutma.
- **Yakalama:** Gramofon ile yakalanır. Karanlıkta sabırla beklenirse tıkırtısı ritme döner ve plağa kaydedilir. Kayıt sırasında robotun farını kendi kendine yakar, far yanınca susar, bu yüzden farı hemen yeniden kapatmak gerekir.

### 10. Wisp
*Avrupa folkloru. Bataklıklarda gece görünen soluk bir ışık. Yolcuların onu kayıp bir fener sanıp peşine düştüğü anlatılır.*

- **Enerji:** Isı (soğuk) · Işık · **Elektrik**
- **İzleri:** Ampul kendiliğinden yanar. Mum söner. Prizmaya ışık tutulunca soluk mavi bir bant çıkar, ama çoğu zaman çok zayıftır.
- **Huyu:** Ürkektir. Fara yakalanınca hemen kaçar ve bir süre görünmez. Yalnızca far kapalıyken, karanlıkta havada süzülen soluk bir ışık olarak görünür.
- **Dikkat:** Far açıkken kaçtığı için prizmadaki ışık tepkisi hep zayıf kalır. Işık enerjisi yok sanmak kolaydır.
- **Yakalama:** Leyden Şişesi ile yakalanır. Far kapalıyken, karanlıkta yaklaşmak gerekir. Soğuğu şişenin ağzını buz tutturur, şişe uzun süre açık kalırsa kapak kapanmaz ve Wisp kaçar.

---

## 10. Açık

- Para sayıları ve denge.
- Varyantlar (10'dan fazla yaratık) sonra.
- Görsel asset istemleri, tek şablonla (görsel aşamada).
- Simülasyon (`tools/oyun_sim/salon.html`) hâlâ eski tasarımda.
