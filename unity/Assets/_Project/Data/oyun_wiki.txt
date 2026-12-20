# Stillhouse Saha Kitabı (oyun wikisi)

Son güncelleme: 15 Aralık 2026. Kararlar `oyun-kararlar.md` dosyasından gelir, çelişirse o geçerli.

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

- Kapıda portal açmak **sabit ücret**. Tek portalda alet değişimi, yeni pil, gövde onarımı ve teslim birlikte yapılır. Hasarlı robot Kapı'da doğrudan da onarılabilir.
- **Teşhis bildirmek bedava**, kule sinyaliyle gider.
- Robot en fazla **3 eşya** taşır.
- Robotun **3 vitesi** var: yavaş, normal, hızlı. Hızlı sürüş pili daha çok yer ve motor sesini artırır. Sese duyarlı yaratıklar bunu daha çabuk fark eder.
- Kulede saklanırken far otomatik kapanır ve saklanma boyunca yeniden açılamaz.
- Hiç darbe almadan doğru teşhis koyan operatör **temiz tespit bonusu** alır. Hasarlı dönen robottan onarım kesintisi, içeride kalan robottan sigorta primi kesilir. Robota takılı her parça bu primi biraz daha artırır, parçalar ise sende kalır.
- Robot son darbesini aldığında ya da pili bittiğinde bağlantı kopar ve iş orada biter.
- **Malzeme geri götürme ve kesinti yok.** Yere bırakılan, kullanılan veya kaybolan aletlerden ücret kesilmez. İstersen aletini `AL` ile başka odaya taşıyabilirsin.
- Çektiğin fotoğraflar saha fişinin altına iğnelenir, arşivden yeniden bakılabilir.
- Fotoğraf çekmek tur başına en fazla 3 kez ekstra kredi kazandırır, tehlike anında çekilen fotoğraf daha yüksek öder. Yakından ve tam ortadan çekilen kareye merkez biraz daha öder.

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

Her yaratığın Saha Kitabı'nda yazılı bir yakalama aracı vardır. Yanlış araç varlığı tutmaz: ısrar edersen elinden fırlar ve varlığı kızdırır. Kaçırdığın araç robotun önüne düşer, yerden geri alabilirsin. Kızan varlık önce geri çekilir, sonra huyuna göre üstüne gelir ya da gözden kaybolur. Vurmadan önce gerilir, o an geri çekilen robot darbeden kurtulur. Yakalama sırasında varlığın taşıdığı diğer enerjiler çekimi zorlaştırır: kimi robotu iter veya çeker, kimi aleti hızla ısıtır ya da dondurur, kimi kamerayı parazitlendirir ya da farla oynar.

| Alet | Nasıl kullanılır |
|---|---|
| **Cam Fanus** | Varlığa çok yaklaşıp üstüne kapatılır. |
| **Gramofon** | Robot tamamen dururken varlığın sesini plağa kaydeder. |
| **Termos** | Varlığın sıcağını ya da soğuğunu içine çeker, dolunca kapağı zamanında bırakmak gerekir. |
| **Ayna** | Varlığı karşılıklı yansımaya hapseder. Kimi tür için far açık olmalıdır. |
| **Leyden Şişesi** | Elektrik yükünü kavanoza çeker. Dolduğu an bırakılmazsa aşırı yüklenir, elinden fırlar ve varlık serbest kalır. |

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

En sert zemheri gecelerinde kapı altından sızan ayaz, bazen rüzgârdan değil eski bir misafirden gelir. Anadolu'nun ücra evlerinden gelen çağrılarda operatörlerin ilk fark ettiği şey dondurucu soğuk değil, evin üstüne aniden çöken o tuhaf sessizliktir. Saatlerin tıkırtısı, rüzgârın uğultusu, hatta kendi düşüncelerin bile bir anda yutulmuş gibi kesilir.

Sakin kaldığında köşelerde sessizce bekler ama dondurucu nefesi camları buğulandırıp en ufak bir ışığı bile ürpertmeye yeter. Eski operatörler, muhafaza sırasında karanlığın içinden bir sesin adını fısıldadığını duyarsan kumandadan elini çekmeni öğütler. Karakoncolos'un karşısında telaş edenin nefesi yarıda kalır.

### 2. Kobold
*Alman folkloru. Parlak eşyalara düşkün, küçük ve yaramaz ev ruhu.*

Eski Alman madenlerinden ve kilerlerden taşınan bu ufak ev ruhu, karanlıktan çok parlak ve gürültülü şeylerin peşindedir. Çoğu vakada robota doğrudan zarar vermeye çalışmaz, ama işi yokuşa sürmekten çocuksu bir keyif alır. Parlak camlara ve yere bırakılan eşyalara duyduğu merak yüzünden elini sürmeden edemez, bazen sırf kurcalamak için etraftaki ampulleri bile kıpırdatıp operatörü yanlış izlere sürükler.

Sürekli üzerine tutulan sert bir ışık gözünü kamaştırıp onu gölgelere kaçırır. Oysa feneri kısa bir an yakıp söndürmek merakını kabartır. Eski saha kayıtlarında, yeni dökülmüş bir avuç tuzun başında oyalanırken yakalanan pek çok Kobold vakasına rastlanır.

### 3. Gremlin
*İngiliz folkloru. Makineleri bozup kablolarla oynadığına inanılan küçük gölge.*

Savaş yıllarının hangarlarından kalma efsaneler abartı değildir. Gremlin'in insanlarla değil, dönen dişlilerle ve çalışan kablolarla derdi vardır. Sessiz duran bir makineye dönüp bakmaz bile, ama motor sesi yükseldiği an karanlıktan çıkıp gövdenin etrafında dolanmaya başlar.

Yakınındayken şirket Tılsımı bile sağlıklı ölçüm yapamaz, havada sıçrayan kıvılcımları ise bazen cam yüzeylerde yanıltıcı bir parıltı bırakır. Onu durgun bir köşede kıstırmaya çalışmak boşunadır. Hareket hâlindeyken şişeyi hızla doldurur, fakat göz açıp kapayıncaya kadar aşırı yüklenip patlayabileceğini unutmayan operatörler sağlam döner.

### 4. Ifrit
*Arap folkloru. Ateşten doğmuş, gururlu ve çabuk öfkelenen varlık.*

Ateşten doğanların en gururlusu, karanlık bir odada uzun süre tek bir çıt bile çıkarmadan bekleyebilir. Varlığını çoğu zaman ancak ortamın ağırlaşan sıcaklığı ve genleşen metallerin arada çıkardığı boğuk bir çatırtı ele verir. Farı kapatıp karanlığa bakan dikkatli gözler, uzakta kor gibi titreşen o soluk parıltıyı seçebilir.

Üzerine doğrudan ışık yakmak Ifrit'in gözünde açık bir meydan okumadır. Öfkesi bir anda kabarır, ama aynı gurur onu çekim aracına daha hızlı teslim eder. Ne var ki sabırsız ateşi kapağı içeriden zorlar, son anda tereddüt edenin karşısında öfkesiyle dikilir.

### 5. Barghest
*Kuzey İngiltere folkloru. Kor gözlü, iri ve yırtıcı kara köpek.*

Kuzey İngiltere'nin sisli geçitlerinde anlatılan kara tazı, saklanarak avlanan gölgelere benzemez. Varlığını fark ettirdiği an doğrudan üstüne yürür. Eski ahşap döşemeyi sarsan ağır adımları, odanın öbür ucundaki metal aletleri bile anlık bir titreşimle şaşırtabilir.

Yaklaştığında kamera görüntüsü karıncalanmaya başlar ve aradaki mesafeyi şaşırtıcı bir hızla kapatır. Onu muhafaza altına almak soğukkanlılık ister, çünkü neredeyse nefesinin sıcaklığını hissedecek kadar yaklaşmadan kapanmaz. Sıcaklığı camı çabuk zorladığı için fırsat doğduğu an beklememek gerekir.

### 6. Changeling
*Kelt folkloru. Gerçeğinin yerine bırakılan sahte suret ve aldatmaca ruhu.*

Perilerin gerçeğin yerine bıraktığı bu sahte suret, bir operatörün en çok güvendiği şeye, yani kendi gözlerine saldırır. Rüzgârsız bir odada bile mum alevini anlık bir ürpertiyle sallayıp dikkati dağıtabilir. Daha da kötüsü, köşeye sıkıştığında karşısına kendisinin birebir bir kopyasını çıkarıp gerçeğiyle arkadan dolaşır.

Stillhouse arşivlerindeki tek güvenilir kural basittir: sahte suret ne kadar gerçek görünürse görünsün yere gölge düşürmez. Aynanın karşısında kendi hakiki yüzüyle burun buruna geldiği an kısa bir şaşkınlıkla donakalır, ama o sırada robotun direksiyonu bile elinden kayıyormuş gibi ağırlaşır.

### 7. Lampad
*Yunan mitolojisi. Yeraltı koridorlarında meşale taşıyan yol şaşırtıcı peri.*

Yeraltı koridorlarının meşale taşıyan perisi, karanlıkta yolunu arayanlara yardım ediyormuş gibi görünür. Odanın uzak bir köşesinde yanıp sönen sıcak ışığı gören acemi operatörler hep o ışığın peşinden gider, oysa bu yalnızca bölgeyi gizlemek için kurulan bir yemdir. Sıcak meşale esintisi yere dökülen tuzu bile iz varmış gibi dalgalandırıp aklı karıştırabilir.

Işığının peşine takılmak yerine bölgesinde farı kapatıp sessizce beklemeyi seçenler, onun kendi isteğiyle karanlıktan süzülüp yaklaştığına tanık olur. Aynalar arasına girdiğinde kendi meşalesi ona yeter, ama yükselen hararet yüzünden çekimi uzun tutmamak gerekir.

### 8. Dullahan
*İrlanda folkloru. Kesik başını yanında taşıyan, kara atlı sessiz süvari.*

İrlanda'nın kara atlı süvarisi gözleriyle değil, yalnızca kulaklarıyla avlanır. Koridorun derinliklerinden gelen o ağır nal sarsıntısı bazen yerdeki tuzu bile iz bırakmadan dağıtır. Yüksek devirde çalışan bir motor ya da dikkatsizce çıkarılan her gürültü onu anında robotun üstüne çeker.

Onun olduğu evde acele etmek hatadır. Yavaş viteste süzülmek ve gerektiğinde bir sinyal kulesinin gölgesinde nefesini tutmak çoğu vakayı kurtarmıştır. Plak kaydı başladığında robot tek bir santim bile kıpırdamamalıdır. Yaydığı soğuk ve parazit ekranı neredeyse tamamen kararttığında operatörün elinde yalnız kulakları kalır.

### 9. Kikimora
*Slav folkloru. Geceleri evde dolaşıp tıkırdayan, sinsi ve sabırlı ev ruhu.*

Slav evlerinin sinsi gölgesi, hareketli hedeflerden hazzetmez. Robot ilerlediği sürece olduğu yerde taş kesilir, tekerlekler durduğu an ise karanlıktan sessizce yaklaşmaya başlar. Hızla yanından geçerken çıkardığı ince hava akımı mum alevini bile ürpertip geçebilir. Üstelik başka varlıkların seslerini taklit etmeyi sevdiğinden, karanlıktan gelen tek bir ulumaya ya da nal sesine hemen inanmamak gerekir.

Kayıt sırasında hem kıpırdamadan durmak hem de karanlığı korumak şarttır. Tam yakalanmak üzereyken robotun farını kendi kendine açıp sesini kesmeye çalışır. Işığın yandığını fark ettiği an kapatmayı başaran operatör bu oyunu kazanır.

### 10. Wisp
*Avrupa folkloru. Bataklıklarda gece süzülen, ürkek ve soluk mavi ışık.*

Bataklık gecelerinin soluk mavi kıvılcımı, kayıtlardaki en ürkek varlıktır. Üzerine sert bir far ışığı vurduğu an karanlığın içinde eriyip kaybolur, bu yüzden ışığı hiç kapatmadan dolaşan operatörler onun izini bile zor yakalar. Taşıdığı soğuk elektrik yükü bazen yakındaki metallere değip kısa bir cızırtı bırakabilir.

Onu gerçekten görebilmenin tek yolu farı söndürüp karanlığa gözünü alıştırmaktır. Havada süzülen o soluk parıltı yalnız karanlıkta yaklaşmaya cesaret eder. Muhafaza sırasında da ışık kapalı kalmalı, soğuğu şişeyi kilitlemeden hemen önce dolum tamamlandığı an hamle yapılmalıdır.
