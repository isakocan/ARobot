# Stillhouse Saha Kitabı (oyun wikisi)

Son güncelleme: 13 Aralık 2026. Kararlar `oyun-kararlar.md` dosyasından gelir, çelişirse o geçerli.

> **Not:** Kitap oyunun başından **tam dolu** gelir. Aşağıdaki 10 yaratık sayfası oyundaki Saha Kitabı'na doğrudan aktarılır ve yalnızca oyunda gerçekten çalışan mekaniklere göre tek tip hikâyesel anlatımla yazılmıştır.

---

## 1. Hikâye

**Stillhouse Inc.** evlerdeki gölge varlıkları tespit edip muhafaza altına alan bir şirket. Ev sahibi arar, şirket içeri bir robot yollar. Robotun sinyali ve konum kilidi için evin duvarlarına **sinyal kuleleri** kurulur.

Oyuncu robotu uzaktan yöneten saha operatörüdür. Tılsım ile varlığın saklandığı bölgeyi arar, tür aletleriyle üç enerjisini doğrular, defterden teşhisini bildirir ve yakalama işlerinde doğru araçla varlığı muhafaza altına alır.

---

## 2. Ev ve kuleler

| Oyunda | Gerçekte | Ne işe yarar |
|---|---|---|
| **Kapı** | Başlangıç ArUco'su (ID 0), daha büyük ve farklı görünür | Portal açılır, alet ve pil alınır, iş teslim edilir |
| **Sinyal Kulesi** | Duvardaki ArUco kâğıtları (ID 1–7) | Robotun sinyalini taşır, konum kaymasını düzeltir ve kule gölgesinde saklanma sağlar |
| **Bölge** | Bir kulenin çevresi | Yaratığın saklandığı alan. Her tur rastgele başka bir kuleye düşer, kanıtlar orada çıkar |

---

## 3. Portal, vites ve para

- Kapıda portal açmak **sabit ücret**. Tek portalda alet değişimi, yeni pil ve teslim birlikte yapılır.
- **Teşhis bildirmek bedava**, kule sinyaliyle gider.
- Robot en fazla **3 eşya** taşır.
- Robotun **3 vitesi** var: yavaş, normal, hızlı. Hızlı sürüş pili daha çok yer ve motor sesini artırır. Sese duyarlı yaratıklar bunu daha çabuk fark eder.
- Kulede saklanırken far otomatik kapanır ve saklanma boyunca yeniden açılamaz.
- Hiç darbe almadan doğru teşhis koyan operatör **temiz tespit bonusu** alır. Hasarlı dönen robottan onarım kesintisi, bozulan robottan sigorta kesilir.
- Fotoğraf çekmek tur başına en fazla 3 kez ekstra kredi kazandırır, tehlike anında çekilen fotoğraf daha yüksek öder.

---

## 4. İşler

1. **Tespit:** Tılsım ile varlığın bölgesini bul, tür aletleriyle 3 enerjisini doğrula, defterde türü seçip Kapı'ya dön.
2. **Yakalama:** Türü doğruladıktan sonra Saha Kitabı'ndaki yakalama aracını getir ve varlık ortaya çıktığında yakala. İstersen yakalamadan dönüp yalnız tespit ödemesini alabilirsin.

---

## 5. Robotun üstündeki sensörler (slot kaplamaz)

| Sensör | Ne yapar | Özellik |
|---|---|---|
| **Tılsım** | Robotun sol önüne asılı şirket yapımı pirinç madalyon. Enerji dalgalanmalarında hızlanır, titrer ve kehribar renginde parlar. | Başta yanlış alarm verebilir, odada durdukça kalibre olur. Ama bölgede uzun süre oyalanmak varlığı kızdırır. |
| **Kamera** | Oyuncu fotoğraf çeker. | Ekstra kredi kazandırır, flaş kısa süre dolar. |

---

## 6. Tür aletleri (slot kaplar)

| Enerji | Alet | Tepki | Özellik |
|---|---|---|---|
| Madde | **Tuz** | Yere saçılır, varlık geçince türe özgü iz bırakır | Sınırlı, dikkatli kullan |
| Ses | **Diyapazon** | Yere konur, kendiliğinden çınlar ve ses halkası yayar | Bitmez ama çınlaması da sestir |
| Isı | **Mum** | Sıcak türde harlar, soğuk türde soğuk dumanla söner | Zamanla erir, soğuk türler söndürür |
| Işık | **Prizma** | Yere konur, far ışığı tutulunca renk bandı çıkarır | Bitmez ama far gerektirir |
| Elektrik | **Ampul** | Kendiliğinden yanıp titrer, aşırı yükte patlar | Patlarsa yenisi gerekir |

**Tepkiler olasılıklıdır.** Robot aletin dibinde beklerse varlık yaklaşmaz. Aleti yere bırak, biraz geri çekil ve izle.

---

## 7. Defter

- Defter 10 yaratığın enerji üçlüsünü gösterir.
- Oyuncu emin olduğu kanıtları kendisi "var" ya da "yok" diye işaretler, uymayan türlerin üstü çizilir.
- Tur bitince şirket raporu gerçeği açar.

---

## 8. Yakalama aletleri

Her yaratığın Saha Kitabı'nda yazılı bir yakalama aracı vardır. Yanlış araçla denemek işe yaramaz ve robot darbe alır. Yakalama sırasında varlığın taşıdığı diğer enerjiler çekimi zorlaştırır: kimi robotu iter veya çeker, kimi aleti hızla ısıtır ya da dondurur, kimi kamerayı parazitlendirir ya da farla oynar.

| Alet | Nasıl kullanılır |
|---|---|
| **Cam Fanus** | Varlığa çok yaklaşıp üstüne kapatılır. |
| **Gramofon** | Robot tamamen dururken varlığın sesini plağa kaydeder. |
| **Termos** | Varlığın sıcağını ya da soğuğunu içine çeker, dolunca kapağı zamanında bırakmak gerekir. |
| **Ayna** | Varlığı karşılıklı yansımaya hapseder. Kimi tür için far açık olmalıdır. |
| **Leyden Şişesi** | Elektrik yükünü kavanoza çeker. Dolduğu an bırakılmazsa patlar ve robot hasar alır. |

---

## 9. Yaratıklar

Genel bakış:

| # | İsim | Enerjiler | Isı | Yakalama Aracı |
|---|---|---|---|---|
| 1 | Karakoncolos | Madde · Ses · Isı | Soğuk | Termos |
| 2 | Kobold | Madde · Ses · Işık | - | Cam Fanus |
| 3 | Gremlin | Madde · Ses · Elektrik | - | Leyden Şişesi |
| 4 | Ifrit | Madde · Isı · Işık | Sıcak | Termos |
| 5 | Barghest | Madde · Isı · Elektrik | Sıcak | Cam Fanus |
| 6 | Changeling | Madde · Işık · Elektrik | - | Ayna |
| 7 | Lampad | Ses · Isı · Işık | Sıcak | Ayna |
| 8 | Dullahan | Ses · Isı · Elektrik | Soğuk | Gramofon |
| 9 | Kikimora | Ses · Işık · Elektrik | - | Gramofon |
| 10 | Wisp | Isı · Işık · Elektrik | Soğuk | Leyden Şişesi |

---

### 1. Karakoncolos
*Türk folkloru. Zemheri gecelerinde dışarıda dolaşan, yolculara adlarıyla seslenen kıllı kış varlığı.*

Karakoncolos girdiği odanın havasını sessizce dondurur. Yere konulan mumun alevini bir nefeste soğuk dumanla söndürür, dökülen tuzun üstüne mavi kırağı kristalleri serer ve diyapazonu buzlu, boğuk bir tınıyla çınlatır. Bölgesinde uzun süre kıpırdamadan bekleyen robotun merceğinde bile soğuk nefesinden ince bir buğu birikir.

En belirgin işareti geride bıraktığı ağır sessizliktir. Karakoncolos iyice yaklaştığında evdeki bütün ortam sesleri bir anda vakum gibi kesilir. Termos açıldığında ağır gövdesiyle robotu kendine doğru çekmeye çalışır. Karanlığın içinden seslendiği anlarda kıpırdamadan durmayı bilen operatör onu elinden kaçırmaz.

### 2. Kobold
*Alman folkloru. Parlak eşyalara düşkün, küçük ve yaramaz ev ruhu.*

Kobold yerinde durmayan, girdiği odada iz bırakıp hızla sıvışan haşarı bir varlıktır. Yere dökülen tuzu görünce dayanamaz, gelip karıştırırken minik ayak izleri bırakır ve bazen tuzu olduğu yerden biraz öteye sürükler. Diyapazonu ince, hızlı çınlamalarla titretir, far tutulan prizmada ise kısa ve parlak bir kıvılcım çakar.

Sürekli üstüne tutulan parlak fardan hoşlanmaz, gözü kamaşınca hemen gölgelere kaçar. Buna karşılık farı kısa bir an yakıp söndürmek merakını uyandırıp onu yeniden yakına çekebilir. Çok çevik olduğu için Cam Fanus ile yakalanırken doğru anı kollayıp iyice yaklaşmak gerekir.

### 3. Gremlin
*İngiliz folkloru. Makineleri bozup kablolarla oynadığına inanılan küçük gölge.*

Gremlin insanlardan çok çalışan makinelerin peşine düşer. Dolaştığı odada ampulleri titretip sık sık patlatır, tuzun üstünde tırnak çizikleri bırakır ve diyapazonda metalik, tiz bir tıkırtı çıkarır. Yakınındayken robotun Tılsım'ı bile sık sık şaşırıp yanlış alarmlar verebilir.

Motor sesi duydukça heyecanlanıp robota yaklaşır, duran bir robota ise çabucak ilgisini kaybeder. Saldırıya geçtiğinde ekranı karıncalandırıp farı söndürebilir. Leyden Şişesi ile yakalanırken hareket hâlinde kalmak dolumu hızlandırır, ama elektrik yükü şişeyi çok çabuk doldurduğu için dolduğu an bırakmazsan kavanoz elinde patlar.

### 4. Ifrit
*Arap folkloru. Ateşten doğmuş, gururlu ve çabuk öfkelenen varlık.*

Ifrit uzun süre karanlığın içinde sessizce süzülür ama geçtiği yerde sıcaklığını gizleyemez. Yere bırakılan mumu kuvvetle harlatır, tuzun üzerinde yanık siyah bir is halkası bırakır ve prizmadan geçirilen far ışığında belirgin bir turuncu bant çıkarır.

Far kapalıyken karanlıkta alevimsi, sıcak bir parıltı gibi seçilir. Üstüne far yakmak ise onun gözünde açık bir meydan okumadır: hızla öfkelenir, buna karşılık Termos açıldığında çekim daha çabuk dolar. Sıcaklığı kapağı zorladığından termos dolduğu anda tereddüt etmeden kapatmak gerekir.

### 5. Barghest
*Kuzey İngiltere folkloru. Kor gözlü, iri ve yırtıcı kara köpek.*

Barghest saklanmaktan çok avının üstüne yürümeyi seçen ağır ve hızlı bir varlıktır. Tuzda iri pençe izleri bırakır, yakılan mumu harlatır ve yakınındaki ampulleri titretip parazit yayar. Yaklaştığında kamera görüntüsü karıncalanmaya başlar ve hızla mesafeyi kapatır.

Cam Fanus ile yakalamak cesaret ister, çünkü fanusu kapatmak için neredeyse dibine kadar girmek gerekir. Sıcak nefesi fanusu kısa sürede zorladığı için dolum tamamlandığı an fırsatı kaçırmamak şarttır.

### 6. Changeling
*Kelt folkloru. Gerçeğinin yerine bırakılan sahte suret ve aldatmaca ruhu.*

Changeling operatörün gözüne güvenmesini engellemek için uğraşır. Prizmada renkleri yerinden oynatıp kaydırır, ampulleri cılız bir titremeyle yakar ve tuzdaki izini kimi zaman silikleştirip belirsiz bırakır. Öfkelendiğinde karşısına sahte bir kopyasını çıkarıp gerçeğiyle robotun arkasına dolanır. Sahte kopyanın ayağının altında gölge yoktur, yere gölge düşüren her zaman gerçek olandır.

Ayna ile yakalanırken farın açık olması gerekir. Kendi gerçek yansımasını aynada gördüğü ilk an kısa bir şaşkınlıkla donakalır, ama çırpınırken robotu geri iter ve yakınındaki elektrik yükü direksiyon tepkisini geciktirir.

### 7. Lampad
*Yunan mitolojisi. Yeraltı koridorlarında meşale taşıyan yol şaşırtıcı peri.*

Lampad karanlık odaların ucunda yanıp sönen sıcak bir meşale ışığıyla operatörü kendine çeker. Prizmada parlak altın bir bant yakar, mumu hafifçe harlatır ve diyapazonu yumuşak, tek bir notayla çınlatır.

Uzakta titreşen o meşale ışığı aslında bir yemdir: peşine düşen robotu kendi bölgesinden uzaklaştırıp boş köşelere sürükler. Oysa farı kapatıp bölgesinde sakince beklendiğinde kendisi yaklaşır. Ayna ile yakalanırken kendi meşalesi yansıma için yeterlidir, ama sıcaklığı aynaları çabuk zorladığından çekimi fazla uzatmamak gerekir.

### 8. Dullahan
*İrlanda folkloru. Kesik başını yanında taşıyan, kara atlı sessiz süvari.*

Dullahan gözleriyle değil, yalnızca sesle avlanır. Diyapazonda ağır nal vuruşlarını andıran tok bir çınlama bırakır, mumu soğuk bir esintiyle söndürür ve yakınındaki ampulleri titretir. Motor gürültüsü ve hızlı sürüş onu hızla üstüne çeker, bu yüzden bölgesinde yavaş viteste ilerlemek ya da kulenin gölgesinde beklemek en güvenli yoldur.

Gramofon ile yakalanırken robot tamamen hareketsiz durmalıdır. Kayıt sırasında yaydığı soğuk gramofonu zorlar ve elektrik yükü kamerayı ağır parazitle karartır, operatör o anlarda yalnız seslere kulak vererek sabretmek zorundadır.

### 9. Kikimora
*Slav folkloru. Geceleri evde dolaşıp tıkırdayan, sinsi ve sabırlı ev ruhu.*

Kikimora en çok operatörün durup beklediği anları sever. Diyapazonda düzenli ve ince bir tıkırtı çıkarır, prizmada koyu gölge bir bant oluşturur ve ampulleri kısa parlamalarla titretir. Karanlığın içinden başka varlıkların seslerini taklit edebildiği için duyduğun tek bir sese hemen kanmamak gerekir.

Robot hareket ettiği sürece olduğu yerde donup kalır, robot durduğunda ise sessizce yaklaşmaya başlar. Gramofon ile yakalanırken hem kıpırdamadan durmak hem de farı kapalı tutmak gerekir. Kayıt ortasında robotun farını kendi kendine yakıp susmaya çalışır, fark ettiğin an farı yeniden kapatıp kaydı sürdürmelisin.

### 10. Wisp
*Avrupa folkloru. Bataklıklarda gece süzülen, ürkek ve soluk mavi ışık.*

Wisp karşılaşılan en ürkek varlıklardan biridir. Ampulleri kendiliğinden yakıp parlatır, mumu soğukla söndürür ve prizmada soluk mavi, ince bir ışık bandı bırakır. Üstüne far ışığı vurduğu an gözden silinip kaçar, bu yüzden far sürekli açık gezilirse prizma tepkisini bile yakalamak zorlaşır.

Yalnızca karanlıkta, far kapalıyken havada süzülen soluk mavi bir parıltı gibi kendini gösterir. Leyden Şişesi ile yakalanırken de far kapalı kalmalıdır. Soğuk enerjisi şişeyi hızla zorladığı için dolum tamamlandığı an bırakıp varlığı içine hapsetmek gerekir.
