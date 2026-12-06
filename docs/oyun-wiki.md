# Stillhouse Saha Kitabı (oyun wikisi)

Son güncelleme: 6 Aralık 2026. Kararlar `oyun-kararlar.md` dosyasından gelir, çelişirse o geçerli.

> **Ne karar, ne öneri:** Hikâye, aletler, sensörler, yaratık adları, kökenleri ve enerji üçlüleri **karar**. Kitap oyunun başından **tam dolu** gelir. Onaylanan yaratıklar: Karakoncolos, Kobold, Gremlin. Diğer yaratık sayfalarındaki baskın enerji, sıcak/soğuk, davranış, yanıltıcı özellik ve yakalama biçimi **öneri**, onayla karar olur. Eski wiki (15 yaratık, Pinti) git geçmişinde: `f874902`.

---

## 1. Hikâye

**Stillhouse Inc.** evlerdeki hayaletleri temizleyen bir şirket. Ev sahibi arar, şirket bir robot yollar. Robotun sinyali için evin duvarlarına **sinyal kuleleri** kurulur.

Oyuncu robotu telefondan uzaktan yöneten saha operatörü. İşler arttıkça bir şey dikkatini çeker: hep aynı evler, hep yeni yaratıklar. Kuleler sinyal taşımıyor, yaratık üretiyor. Şirket temizlediği evi kendisi kirletiyor.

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
- **3 slot** taşıyan robot tam hız gider. **4. eşya** alınırsa yavaşlar ama bir portal az açılır.
- Pil azalınca yenisi portaldan gelir, yani para gider.
- Robot ölürse **enkaz** sahada kalır, şirket yenisini yollar. Otomatik sigorta para keser.
- Fotoğraf çekmek **ekstra para** getirir.
- Sayılar (ücret, sigorta, ödül) **açık**, prototipte dengelenecek.

---

## 4. İşler

Tek kontrat, iki tür iş:

1. **Tespit:** Tür bilinmiyor. Tür aletleriyle yaratığın 3 enerjisini bul, defterde işaretle, türü bildir.
2. **Yakalama:** Tür belli. Baskın enerjiyi tahmin et, doğru yakalama aletini getir, yaratığı açığa çıkar ve yakala.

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

| Enerji | Alet | Tepki | Bitiyor mu |
|---|---|---|---|
| Madde | **Tuz** | Dökülen tuzda iz, dağılma | Sınırlı, dikkatli dök |
| Ses | **Sabun köpüğü** | Köpük titrer, ritimle patlar | Şişe biter |
| Isı | **Mum** | Sıcak türde harlar, soğuk türde söner | Erir. Arada boşuna titrer, irkiltir. |
| Işık | **Prizma** | Far prizmaya tutulunca renklerde fazladan bant | Bitmez, ama far pil yer |
| Elektrik | **Ampul** | Titrer, kendiliğinden yanar, patlar | Patlarsa yenisi gerekir. Patlama da ipucu. |

**Tepkiler olasılıklı.** Alet her denemede tepki vermez. Tepki yoksa ya o enerji yok, ya yaratık o an orada değil, ya da şans tutmadı.

---

## 7. Defter

- Defter 10 yaratığın enerji üçlüsünü gösterir.
- **Otomatik işaretlemez.** Oyuncu ipucunu gördüğünden eminse kendisi tıklar: "var", "yok" ya da boş.
- 3 "var" ya da 2 "yok" türü tek başına bırakır. Ama tepkiler olasılıklı olduğu için "yok" demek risklidir.

---

## 8. Yakalama aletleri

Her yaratığın 3 enerjisinden biri **baskın**. Yakalama aleti baskına göre seçilir. Yanlış alet çalışmaz ve robot ölebilir. Yakalama da olasılıklı: alet tutmazsa baskın mı yanlış, şans mı tutmadı, emin olunamaz.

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

**Yaratıklar öğrenir.** Kitaptaki taktikler oyunun başında çoğunlukla işe yarar. Oyun zorlaştıkça yaratıklar kanmamaya başlar: taktik birkaç denemede tutar ya da hiç tutmaz. Oyuncu o an yeni strateji kurmak zorunda kalır.

---

## 9. Yaratıklar

Genel bakış (baskın, ısı ve tür sütunları **öneri**):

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
*Türk folkloru. Zemheri gecelerinde dışarıda dolaşan, yolcuya adıyla seslenen kıllı kış yaratığı.*

- **Enerji:** Madde · Ses · **Isı** (soğuk)
- **Bölgede:** Termometre 10°C'nin altına iner. Mum söner ya da yana yatar. Tuzda kırağı gibi iz kalır. Köpükler donup yavaş düşer.
- **Davranış:** Sakinken köşede bekler. Sinirlenince robotun yolunu keser.
- **Yanıltıcı özellik:** Yaklaşırken **telsiz tamamen susar**. Cızırtı kesildiyse güvende değilsin, en yakın andasın.
- **Açığa çıkma:** Robot bir süre kıpırdamadan beklerse soğuk nefesi kamerada buğu olarak görünür.
- **Yakalama (Termos):**
  - Isı: Kapak açılınca soğuğu termosa çekilmeye başlar.
  - Madde: Ağır bedeni robotu kendine doğru sürükler. Geri giderek direnilir.
  - Ses: Arada telsizden adınla seslenir. O an kıpırdamadan durulur. Hareket edilirse kapak açılır, kaçar.
  - Özet: Termosu açıp robotu geri sür. Telsizden adın gelince dur, ses kesilince yine geri çek. Kitabı okumayan bunu ilk kaçışında öğrenir.

### 2. Kobold
*Alman folkloru. Küçük, yaramaz ev ruhu. Parlak şeylere bayılır, kobalt metalinin adı ondan gelir.*

- **Enerji:** **Madde** · Ses · Işık
- **Bölgede:** Tuzda küçük ayak izleri. Köpüklerde kıkırdama gibi titreşim. Prizmada kısa kıvılcım bandı.
- **Davranış:** Hızlı ve kaçak. Tehlikeli değil ama can sıkıcı.
- **Yanıltıcı özellik:** Yere dökülen tuzu **dağıtıp başka yere taşır**. İz gördüğün yer onun bölgesi olmayabilir.
- **Açığa çıkma:** Yeni dökülmüş tuza dayanamaz, gelip karıştırırken görünür.
- **Yakalama (Cam Fanus):**
  - Madde: Fanusu kapatmak için iyice yaklaşmak gerekir.
  - Ses: Kıkırdarken oyuna dalmıştır, o sırada yaklaşılır. Kıkırdama kesilince seni fark etmiştir, durulur. (Karakoncolos'un tersi.)
  - Işık: Far açık kalırsa gözü kamaşır, kaçar. Far kısa kısa yakılıp söndürülürse merak edip yaklaşır.
  - Özet: Farı kısa kısa yakıp söndürerek onu yakına çek. Kıkırdarken yaklaş, susunca dur. Yeterince yaklaşınca fanusu kapat.

### 3. Gremlin
*İngiliz folkloru. İkinci Dünya Savaşı pilotlarının uçakları bozan küçük yaratık efsanesi. Makineye bayılır.*

- **Enerji:** Madde · Ses · **Elektrik**
- **Bölgede:** Ampul titrer ve sık patlar. Tuzda tırnak izi. Köpükte metal tıkırtısı.
- **Davranış:** Robotun kendisine ilgi duyar. Yakına gelirse farı ve kamerayı bozabilir.
- **Yanıltıcı özellik:** Isı türü değildir ama yakındayken **termometre saçma değerler gösterir**. Sıcak ya da soğuk sanıp Isı işaretlemek kolaydır.
- **Açığa çıkma:** Robot bölgede tur atarsa motor sesine gelir, kamerada gölgesi görünür.
- **Yakalama (Leyden Şişesi):**
  - Elektrik: Şişe açılınca elektriği içine akar. Fazla tutulursa patlar, dolma göstergesi izlenir.
  - Madde: Robotun üstüne atlayıp iter, robot savrulur. Direksiyonla dengede tutulur.
  - Ses: Motor sesine bayılır. Robot hareket ettikçe yaklaşır, durursa sıkılıp uzaklaşır. Burada durmak yok.
  - Özet: Gremlin'in çevresinde durmadan daire çizerek sür. Üstüne atlayıp itince direksiyonla düz tut. Şişe göstergesi dolunca hemen kapat, geç kalırsan patlar.

### 4. Ifrit
*Arap folkloru. Dumansız ateşten yaratılmış güçlü cin. Gururlu ve sinsi.*

- **Enerji:** Madde · **Isı** (sıcak) · Işık
- **Bölgede:** Mum harlar, alev yükselir. Prizmada turuncu bant baskın. Tuz kararır, isli iz.
- **Davranış:** Uzun süre sakin kalır, sinirlenince en tehlikeli yaratıklardan biri.
- **Yanıltıcı özellik:** Isısını saklar. **Termometre normal görünür**, sıcaklığı yalnız mum ele verir.
- **Açığa çıkma:** Mumu söndürürsen (mum ona hakaret) öfkeyle belirir. Kamerada ısı dalgası.
- **Yakalama:** Termos. Öfkesi en yüksekken çok sıcaktır, kapak tam o an kapanmalı. Geç kalınırsa çıkar ve saldırır.

### 5. Barghest
*Kuzey İngiltere folkloru. Gece sokaklarda dolaşan, gözleri kor gibi yanan iri kara köpek. Ölüm habercisi sayılır.*

- **Enerji:** **Madde** · Isı (sıcak) · Elektrik
- **Bölgede:** Tuzda büyük pençe izi. Mum harlar. Ampul hırlamayla aynı anda titrer.
- **Davranış:** Kovalar. Robotu görürse peşine düşer, kaçmak gerekir.
- **Yanıltıcı özellik:** **Bölgesinin dışına çıkar.** Kovalarken başka kulelerin yanında iz bırakır, yaratığın yeri karışır.
- **Açığa çıkma:** Robot kaçarken görünür olur. Fotoğraf için en zor ve en kârlı yaratık.
- **Yakalama:** Cam Fanus. Kaçarken değil, Barghest saldırıya geçip yaklaştığında dön ve kapat.

### 6. Changeling
*Kelt folkloru. Perilerin bir çocuğu kaçırıp yerine bıraktığı sahte kopya.*

- **Enerji:** Madde · **Işık** · Elektrik
- **Bölgede:** Prizmada renkler kayar. Ampul sönük yanar. Tuzda iz yok gibi, ama arada belirir.
- **Davranış:** Kendini gizler. **Sahte kule** kılığına girer, robot yanlış kuleye giderek konumunu kaybeder.
- **Yanıltıcı özellik:** **En güçlü görünen enerjisi hiçbir zaman baskın olanı değildir.** Wikiyi okuyan bunu bilir.
- **Açığa çıkma:** Sahte kuleye doğrudan gitme. Yandan yaklaşıp kameraya alınca kule titreyip gerçek yüzü görünür.
- **Yakalama:** Ayna. Changeling kendi gerçek yansımasını görünce donar, o anda aynaları kapat.

### 7. Lampad
*Yunan mitolojisi. Yeraltı tanrıçası Hekate'nin meşale taşıyan perileri. Karanlıkta yol gösterir.*

- **Enerji:** Ses · Isı (sıcak) · **Işık**
- **Bölgede:** Prizmada parlak bant. Mum hafif harlar. Köpükte uzaktan şarkı gibi titreşim.
- **Davranış:** Uzakta bir ışık olarak görünür, robotu yanına çağırır.
- **Yanıltıcı özellik:** Işığı takip edilirse **robotu bölgenin dışına götürür**. Işığa giden boşa gider, bazen başka bir yaratığın bölgesine.
- **Açığa çıkma:** Farı kapatıp karanlıkta beklersen yanına gelir.
- **Yakalama:** Ayna. Meşalesini aynaya tutar, ışık iki ayna arasında sonsuzlaşınca kapat. Far pil yer, uzun sürerse pil biter.

### 8. Dullahan
*İrlanda folkloru. Kesik başını elinde taşıyan atlı. Durduğu yerde birinin adını söyler, o kişi ölür.*

- **Enerji:** **Ses** · Isı (soğuk) · Elektrik
- **Bölgede:** Köpükler nal sesiyle ritimli patlar. Mum söner. Ampul uzaktan titrer.
- **Davranış:** Görmez, sesle avlanır. Robotun motor sesine ve telsizine yönelir.
- **Yanıltıcı özellik:** Telsizden **kısa bir çağrı melodisi** gelir, robotun adını söyler. Birkaç saniye içinde kıpırdamadan saklanmazsan saldırır.
- **Açığa çıkma:** Sessiz yaklaşmak gerekir. Robot durunca nal sesi yaklaşır, kamerada başsız gölge görünür.
- **Yakalama:** Gramofon. Onu kızdırmaya gerek yok, çağrısını kaydet. Kayıtta tek kıpırtı onu üstüne çeker.

### 9. Kikimora
*Slav folkloru. Gece evde ip eğiren, tıkırdayan, uyuyanların üstüne çöken ev ruhu.*

- **Enerji:** **Ses** · Işık · Elektrik
- **Bölgede:** Köpükte düzenli tıkırtı. Prizmada gölge bandı. Ampul kısa kısa yanıp söner.
- **Davranış:** Sinsi. Robot dururken yaklaşır, hareket edince durur.
- **Yanıltıcı özellik:** **Başka yaratıkların seslerini taklit eder.** Telsizde Dullahan çağrısı ya da Barghest hırlaması duyulabilir.
- **Açığa çıkma:** Uzun süre kıpırdamayan robotun yanında tıkırtıya başlar.
- **Yakalama:** Gramofon. Kızdırmak yerine sabırla bekle, tıkırtı ritme dönünce kaydet.

### 10. Wisp
*Avrupa folkloru. Bataklıkta gece görünen, yolcuları yoldan çıkaran soluk ışık.*

- **Enerji:** Isı (soğuk) · Işık · **Elektrik**
- **Bölgede:** Ampul kendiliğinden yanar. Mum söner. Prizmada soluk mavi bant.
- **Davranış:** Ürkek. Fara yakalanınca kaçar.
- **Yanıltıcı özellik:** Far açıkken kaçtığı için **Işık tepkisi hep zayıf görünür**. Işık türünde olmadığını sanmak kolay.
- **Açığa çıkma:** Yalnız far kapalıyken görünür.
- **Yakalama:** Leyden Şişesi. Far kapalı, karanlıkta yaklaş, şişeyi aç. Işığını çekerken şişe ısınır, fazla tutma.

---

## 10. Açık

- Yaratıkların yakalama biçimleri ikincil enerji kuralına göre tek tek yeniden yazılıyor (Karakoncolos, Kobold, Gremlin bitti).
- Yaratık sayfalarındaki öneriler onay bekliyor: baskın, sıcak/soğuk, tür, davranış, yanıltıcı özellik, açığa çıkma, yakalama biçimi.
- Para sayıları ve denge.
- Varyantlar (10'dan fazla yaratık) sonra.
- Görsel asset istemleri, yaratıklar onaylanınca tek şablonla.
- Simülasyon (`tools/oyun_sim/salon.html`) hâlâ eski tasarımda.
