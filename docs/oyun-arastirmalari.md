# Oyun araştırmaları (özet)

Gemini Deep Research raporlarının kendi sözlerimizle özeti. Buradakiler **öneri**, karar değil. Karar olanlar `oyun-kararlar.md`'ye geçer. Orijinal PDF'ler repoda yok (`~/Downloads/`), silinse de öz burada kalır.

---

## 1. İyi oyun tasarımı ilkeleri

Kaynak: "ARobot İçin Özgün AR Oyun Tasarımı, Literatür Sentezi ve Etkileşim Mimarisi" (Aralık 2026 başı), bölüm 1 ve 5.

- **Özerklik ve yetkinlik (Öz-Belirlenim Kuramı):** Kalıcı eğlence, oyuncunun kararlarının dünyada karşılık bulmasından ve becerisinin geliştiğini hissetmesinden gelir. Puan ve seviye tek başına yetmez. Zengin görsel-işitsel geri bildirim yetkinlik hissini artırır.
- **Çekirdek döngü 4 aşama:** Eylem (tek sözcüklük ana fiil), anında geri bildirim, kazanılanın sonraki hamleyi güçlendirmesi, zorluğun artması. İç içe kurulur: saniyelik mikro, dakikalık orta, oturumlar arası makro döngü.
- **İlk 5 dakika testi:** Çekirdek fiil ve 20-30 saniyelik mikro döngü tek başına eğlenceli değilse, puan ya da hikâye oyunu kurtaramaz.
- **Merak boşluğu (Loewenstein 1994):** Merak, bir şeyi "neredeyse" bilip eksik parçayı fark etmekten doğar. Tatmin belirsizliğin sürmesinden değil, boşluğun kapanmasından gelir.
- **Akış ve gerilim-rahatlama ritmi:** Yoğun anlar kısa nefes aralarıyla bölünmeli (Left 4 Dead AI Director). Nefes arası sonraki gerilimi büyütür.
- **Juice ters-U:** Geri bildirimin hiç olmaması da aşırısı da motivasyonu düşürür. Telefonda net ses, kısa titreşim, okunaklı animasyon yeter.
- **Kısa oturum:** Kural tek cümlede anlaşılmalı, her karar risk-ödül doğurmalı. İlk 30 saniyede kavranmalı. Uzun öğretici ekranlar en sık eleştiri.
- **Demo için üç perde:** İlk 45 sn güvenli keşif ve ilk "vay be" anı, sonra tırmanan risk, son 60-90 sn zirve ve net kapanış.
- **Yavaş hız avantajdır:** Hızı sınırlı robot daha az iş yükü ve çarpışmayla görev bitirir (Rea vd., RO-MAN 2017). Yavaş tempo gerilime (Iron Lung, Duskers) ya da gözlem keyfine (Pokémon Snap) dönüşebilir.
- **360° görüntü telefonda:** 15 fps baş dönmesini artırır. Bakış yönünü sürüş yönünden ayırmak bulantıyı önler, ama yön işareti gerekir.

---

## 2. Tasarım denetimi (7 Aralık 2026)

Kaynak: "Bana Türkçe, eleştirel ve kaynaklı bir derin araştırma..." (Gemini, 13 sayfa). Soruları biz hazırladık, Stillhouse tasarımını denetledi.

### Yüksek öncelikli bulgular
1. **Mutlak belirsizlik bıktırır.** Phasmophobia'da en çok şikâyet, yüksek zorlukta hiç kanıt gelmemesi. Öneri: Olasılık yalnız tepkinin *ne zaman* geleceğinde olsun, tepkinin *ne olduğu* tutarlı kalsın. Yanıltıcı özellik rastgele yalan değil, çözülebilir **koşullu bir kurala** bağlansın (örn. "termometreyi yalnız ampul yanarken bozar"). Doğru teşhiste onay sesi ya da defterde kilit işareti ile boşluk kapansın (Obra Dinn'in 3'lü doğrulama kilidi).
2. **Refleks mekanikleri donanımla çatışır.** 15 fps, Wi-Fi ve derinlik tahmini birlikte 200-400 ms gecikme yapar. "Doğru anda bas" türü mekanikler haksız ölüm getirir. Öneri: Yakalama "basılı tut ve dengele" üzerine kurulsun (göstergeyi yeşil alanda tutmak gibi). "Hızlı geçince mum söner" 0,45 m/s robotta anlamsız, yerine "far açıkken mum erir" ya da "yaratık yaklaşınca söner".
3. **Bilişsel yük fazla.** 10 yaratık, 10 alet, 4 sensör ve ikili enerji etkileri çalışma belleğini aşar (Miller, Sweller). Öneri: Tam oyunda 3-4 enerji ve 4-6 yaratık. İkincil enerji kuralı tek bir ikincil özelliğe insin, yakalama anında ekranda gösterilsin.
4. **Ekran kalabalık.** Öneri: Bağlamsal arayüz, kullanılmayan sistemler açılır-kapanır katmanlara.
5. **360° görüntü.** Jiroskopla bakma varsayılan olmasın. Ekranın büyük kısmı sabit öne bakan geniş pencere (100-110°), üstte dikiz aynası gibi dar 360° şerit. Kaydırınca arkaya dönülür, tek dokunuşla öne kilitlenir.
6. **Tur süresi.** Bir tur 5-8 dakika. Tespit ve yakalama tek kontratın iki hızlı aşaması olsun.
7. **Oyun hatası ile donanım hatası karışmasın.** Yaratığın yaptığı parazit ile gerçek Wi-Fi ya da pil uyarısı görsel olarak tamamen ayrı dursun.

### Orta öncelikli bulgular
- **Öğrenen yaratık adil hissettirilmeli:** Yaratık bir taktiği öğrendiği an bunu sesle ve hareketle belli etsin, defterde "öğrendi" işareti çıksın (Alien: Isolation).
- **Wiki filtrelensin:** Oyuncu defterde "Isı var" işaretleyince wiki yalnız Isı'lı yaratıkları öne çıkarsın.
- **İlk kontrat gizli öğretici olsun:** 1 kule, 2 sensör (Tılsım, Termometre), 2 alet, kolay bir yaratık, 3 dakikada konuşmadan biten döngü.
- **Ses ve titreşim görev dağılımı:** Gerçek buzzer yaratık sesi ve telsiz için (odada "gerçekten bir şey var" hissi). Telefon titreşimi Tılsım (kalp atışı gibi) ve çarpma için. Telefon sesi arayüz, defter, portal, deklanşör, şirket anonsları için.
- **Enkaz yalnız AR'da** görünsün, fiziksel engel olmasın.
- **Yapay zekâ:** Basit sonlu durum makinesi (Bekle, İpucu ver, Takip et, Saldır, Yakalandı) ve olasılık ağırlıkları. Tek bir veri şablonu (Unity ScriptableObject): ad, baskın, ikinciller, tepki yüzdeleri, yanıltma kuralı, model. Davranış ağacı bu ölçekte gereksiz.
- **Oyun testi:** Projeyi bilmeyen 5 kişi (Nielsen). Ekip yardım etmez, sesli düşünme ile not alır. Ölçümler: kuleyi bulma süresi, aleti yardımsız anlama, tur süresi, sıkıldığı ve gerildiği anlar.
- **Görsel stil seçenekleri:** (1) holografik/termal tarayıcı, parlayan tel kafes, (2) PS1 tarzı düşük poligon retro korku, (3) gotik kâğıt kesimi, 2D billboard (üretimi en hızlı).

### Düşük öncelik: ekonomi başlangıç sayıları
Tespit 100, yakalama 200 (birlikte 300) kredi. İlk portal bedava, sonrakiler 30. Fotoğraf 25-50, ek portal masrafını karşılamalı. Ölümde ödülün %50'si ya da 75 kredi kesinti. Para sıfırın altına düşmez, borç maaştan kesilir (oyun kilitlenmez). Denge için basit tablo yeter.

### Dikey dilim önerisi (ilk 4 hafta)
1 kule ve Kapı, sürüş, 360° görüntü, yapay karanlık ve fener, örtme. 2 sensör (Tılsım, Termometre), 2 tür aleti (Mum, Sabun köpüğü), 2 yakalama aleti (Cam Fanus, Termos), 2 yaratık. Ekonomi, mağaza, öğrenen yaratık, hikâye bükümü ve kalan yaratıklar sona.

---

## 3. Arayüz, görsel stil ve Gemini asset şablonu (7 Aralık 2026)

Kaynak: "Stillhouse Inc. Mobil AR Robot Oyunu İçin Arayüz Mimarisi, Özgün Görsel Stil ve Gemini Asset Üretim Sistemi" (Gemini, 53 sayfa). PDF: `~/Downloads/Mobil AR Robot Oyunu Tasarımı.pdf`. Tam istemler ve 9 örnek istem PDF'in sonunda (bölüm "Önerilen Sanat Yönü Özet Kartı" ve sonrası).

### Arayüz
- **Telefon = Stillhouse operatör konsolu.** Ekrandaki 2D kontroller kurgunun içindeki terminal gibi davranır, karanlık vinyet ve parazit ise üst katman. Dikiz şeridi, yön oku, arka uyarı yok (bizim kararla uyumlu).
- **Okunabilirlik kuralları:** Canlı görüntü üstüne çıplak metin ya da ince ikon konmaz, her kalıcı öğe en az %75 opak koyu panel (#101417) üstünde durur. Metinde en az 4,5:1, ikonda 3:1 kontrast. Hiçbir durum yalnız renkle anlatılmaz (renk + şekil + kısa etiket). Sürüşte menü tek katmandan derine inmez.
- **Sensör çekmecesi:** Sağ üstte küçük "Sensör" düğmesi, dokununca ince bir çekmece açılır. Tılsım yaklaşınca simge sessizce titreşir.
- **Çember menü:** Sağ altta tam daire taşar ve Android kenar hareketleriyle çakışır. Öneri: "Kullan" tuşu kenardan 14-16 mm içeride, sol-yukarıya açılan 210-225° yay. 6 dilim (3 alet + Fotoğraf + Far + Telsiz), 4. alet varsa 7. 25 mm yarıçapta dilim genişliği 6'da 16,1 mm, 7'de 13,8 mm. Merkezde 11-12 mm iptal bölgesi (parmağı geri çekip bırakınca iptal). Seçili dilimin adı başparmağın altında değil, yayın üstünde yazar. Her dilim geçişinde kısa titreşim.
- **Defter (bölünmüş tek ekran):** Sol %38'de 5 enerjinin üç durumlu işaret tablosu (boş, var, yok), sağ %62'de 2×5 yaratık ızgarası. Uymayanlar soluklaşıp üstü çizilir. Altta seçili yaratığın kısa taktik kartı. Sayfa çevirmek gerekmez.
- **Gerçek donanım uyarıları 6 eksende ayrı:** üst orta sabit şerit, oyun sanatında yasak saf sarı/kırmızı uyarı rengi, düz Türkçe (oyun içi dil soğuk İngilizce), farklı yazı tipi (Inter/Roboto Bold), uyarı üçgeni, yalnız telefondan kuru dijital ses.
- **Stillhouse kimliği:** Severance'taki Lumon gibi katı, mat, bürokratik kibarlık. Logo: kare ev ve üçgen çatı, ortasını bölen ince sinyal direği, çatıda üç kısa dalga çizgisi (önce huzurlu ev, sır açılınca evin kalbine saplanmış verici). Yazı tipi IBM Plex Sans (başlık, büyük harf) ve IBM Plex Mono (telemetri, tablo), ücretsiz (OFL). Renkler: panel #101417, kart #1A2024, metin #E4E8E6, ikincil metin #9BA6AC, kurumsal vurgu #7EB0A6. Sıcak renkler yalnız anomali ve enerjiye ayrılır.

### Görsel stil (3 seçenek)
1. **Gümüş-jelatin adli plaka (önerilen):** 19. yüzyıl sonu karanlık oda cam negatifleri, doğa tarihi taşbaskı gravürü ve adli kimyasal leke. Gümüş-gri monokrom (#EAE6DC, #B5B8B4, #4B545A, #121518), her assette yalnız %10-15'lik bir enerji lekesi: Ses #6BA89B, Isı #D96846, Işık #E2BE5B, Elektrik #699CE0, Madde fildişi. Orta kalın çizgi, düzenli tarama, mat gren, parlama yok. Yaratıklar Stillhouse'un 1920'ler okült arşivindeki aynı cam negatiften çıkmış gibi tek aile olur. Karanlıkta ve fenerde kontrast yüksek. Risk: çok ince tarama küçükte titreşir, renk lekesi küçük kalırsa yaratıklar tekdüze görünür.
2. **Linol baskı ve kâğıt kesim:** Kalın oyulmuş siyah hatlar, düz renk blokları, kâğıt lifi. Uzaktan çok iyi seçilir. Risk: sıcak parşömen ve kırmızı tonlar soğuk şirket kimliğiyle çelişir, "gotik masal"a kayar, bazı renkler fener altında okunmaz.
3. **Klinik Schlieren ve mineral floresans:** Bilimsel yanlış-renk ısı/hava taramaları. Enerji sistemine çok uyar. Risk: yapay zekâ bunu kolayca jenerik neon dumana çevirir, yumuşak kenarlar şeffaf arka planı zorlaştırır, folklor simgeleri erir.

### 2D mi 3D mi
- **Yaratıklar 2D:** Yalnız Y ekseninde dönen silindirik billboard, Unity 2D Animation ile hafif iskelet hareketi, ayak altına temas gölgesi. Görseller hafif alçak açıdan üretilir (kamera 18 cm'de). Küresel billboard 18 cm kamerada derinlikte kayar.
- **Sinyal Kulesi ve Kapı 3D:** Etrafından dönüldüğü için düşük poligonlu statik model.
- Görüntüden 3D araçlar bu iş için riskli: gömülü ışık, garip anatomiyi kemiklendirme zorluğu.

### Gemini ile üretim
- Model: Gemini görsel üretimi (rapor "Nano Banana Pro / Gemini 3 Pro Image" diyor, sürüm adları doğrulanmadı).
- **İki altın stil çapası:** Önce 2 görsel üretilip onaylanır (rapor: Karakoncolos ve Leyden Şişesi), sonraki her istemde bunlar stil referansı olarak eklenir. Fazla referans dikkati dağıtır.
- **Sabit stil bloğu** her istemde değişmeden kalır, yalnız konu, poz, enerji rengi ve kadraj boşlukları doldurulur.
- **Aynı sohbette tek değişiklik:** Düzeltmede "her şeyi aynı bırak, yalnız şunu değiştir" denir. Stil kaymaya başlarsa yeni sohbet açılıp çapalar yeniden verilir.
- **Şeffaf arka plan:** Gemini şeffaf PNG vermez. Beyaz zeminde üretilir. Opak ve tüylü olanlarda BiRefNet (MIT lisanslı arka plan silici). Yarı saydam olanlarda (alev, cam, ışık) aynı sohbette zemini siyaha çevirip beyaz-siyah farkından alfa çıkarılır.
- **Unity:** 8 px alfa taşırma, ASTC 4x4/6x6 sıkıştırma, AR sprite'larda mipmap açık. Toplam doku belleği 12-20 MB.
- **Etik ve telif:** YÖK Üretken Yapay Zekâ Etik Rehberi (2024) gereği raporun Yöntem bölümünde kullanılan araç ve aşama beyan edilmeli. Salt istemle üretilen görseller telif koruması almaz, mağazada yayında yapay zekâ beyanı gerekir.

## 4. Hikâye anlatımı ve metin yazımı (7 Aralık 2026)

Kaynak: "Stillhouse Inc. İçin Ara Sahnesiz Hikâye Anlatımı ve Metin Yazımı Rehberi" (Gemini, 27 sayfa). PDF: `~/Downloads/Stillhouse Inc. Anlatı Tasarımı.pdf`. Hazır İngilizce e-posta örnekleri ve kaynak listesi PDF'te. Hepsi **öneri**.

### Referanslardan teknikler
- **Lethal Company:** Artan "kota" ile neşeli şirket dili çatışır. Öneri: 2. aşamada haftalık enerji/yakalama kotası, 3. aşamada eski bir çalışanın silinmemiş günlüğü.
- **Papers, Please:** Mekanik anlatıyı taşır. Öneri: kule parazitini rapor eden oyuncunun maaşından "gereksiz bakım talebi" kesintisi. Ofis bülteninde her aşamada değişen tek satırlık prosedür.
- **Return of the Obra Dinn:** Sırrı tek itirafla verme, çapraz okuma. Örn. iş kartında "Kule kurulumu: 12 Ekim", müşteri bildiriminde "İlk aktivite: 13 Ekim".
- **Inscryption:** Ana menü etkileşimli masa. 3. aşamada ışık ve floresan uğultusu bozulur (bizim kararla uyumlu).
- **Severance:** Kayboluşu "Voluntary Transition / Saha Dışı Kariyer Hizalaması" diye duyur. Zor görevden sonra gülünç küçük ödüller (masaya minik yapay kaktüs).
- **Control/SCP:** E-posta 150 kelimenin altında. 1. aşamadaki kule belgesinde 2-3 ifade [REDACTED], 3. aşamada sansürsüz hâli açılır.
- **Her Story:** Posta kutusunda basit arama/etiket, "Tower", "Op-7" aranınca gizli 2-3 arşiv yazışması.

### Şüphe temposu
- **Üç ipucu kuralı:** Her kritik çıkarım için en az üç bağımsız ipucu, üç kanalda (e-posta/rapor, iş kartı/sensör, ofis/Operatör 7).
- İpucu türleri: önsezi (ilk anda sıradan teknik ayrıntı), sonuç (başka veriyle eşleşince çelişki), işaretçi (doğrudan gerçeğe götürür). 1. aşamada hiçbir ipucu şirketi doğrudan suçlamaz.
- Yanıltıcı kalkan hazır: "kuleler yalnız sinyal aktarıcısı". Karmaşık sahte suçlu katmanı kurma.
- Örnek: 1. aşamada robot kuleye çok yaklaşınca bir sensör 1 saniye sıçrar (parazit sanılır), 3. aşamada anlam kazanır. 3. aşamada robot kamerasıyla kule gövdesinde "SEEDER UNIT" etiketi okunur.

### E-posta dili ve sayısı
- Orwell'ın kurallarını tersine çevir: edilgen çatı, örtmece, içi boş jargon ("unscheduled environmental variance", "voluntary role sunsetting"). Kayıt uyumsuzluğu hem komik hem ürpertici.
- Mobil okuma: satır 30-50 karakter, yazı en az 15 px, kontrast en az 4,5:1.
- **Öneri bütçe:** 16 e-posta (60-120 kelime, yalnız sızıntı belgesi ~150), dağılım 5/6/3 + her son için 1 haber. Her konu satırı tek başına espri ya da ipucu taşır. Ampirik ideal sayı yok, rapor bunu belirtiyor.

### Operatör 7
- Şirketin tersine sıcak dil: küçük harf, dağınık, kahveden yakınır, yaratıklara takma ad takar. Asla "o da mı işbirlikçi?" şüphesi uyandırmaz.
- 12 mesaj dizisi, 4'ünde 2 seçenekli kısa yanıt. "Yazıyor..." göstergesi. Kayboluş öncesi "kuleler sinyal değil, resmen yaratık çağı—" yazılıp silinir.
- Yan masada kupa ve Post-it zamanla kaldırılır, geriye sökülmüş kablo ve "Temizlendi" kartı kalır.

### İki son
- İyi/kötü düğmesi ilk oyunda hep "iyi"ye gider (Lange 2014 anketi). Vicdanlı seçim bedel ödetmeli, iki son da savunulabilir olmalı.
- **3 davranış bayrağı** sonu kilitlemez, final e-postasının tonunu ve son görevin gerilimini değiştirir (örn. kule parazitini raporla ya da "nominal" onayla).
- Final eylemi: robot ana kulenin karşısına sürülür, telefonda **CALIBRATE & LOCK** (şirkette kal) ya da **PURGE & BROADCAST** (rest çek) çalıştırılır.
- Son A gerekçesi: "sen kalmazsan yerine daha acımasızı gelir." Son B pembe zafer değil: kulesiz kalan mahallelerde başıboş uyanık yaratıklar, oyuncu bağımsız operatör olarak müdahale eder.
- Ofis 4 evre: aydınlık → kupa gider → floresan titrer → 4A lüks yönetici masası ya da 4B karanlık ev/garaj masası ve haber ekranı.

### Folklor ve kültürel saygı
- Avantaj: yaratıkları "haşere" diye sınıflandıran zaten yozlaşmış şirket. Uyanık hâl özerkliği gösterir.
- **Changeling yüksek risk:** Tarihte çocuk değiştirme inancı engelli/otizmli çocuklara şiddeti meşrulaştırmış. Öneri: çocuk değiştirme temasını tamamen çıkar, "liminal taklitçi" olarak çerçevele.
- **Ifrit yüksek hassasiyet:** Oryantalist klişe (çöl, barbarlık) yok, Kur'an ayeti, dua, kutsal sembol silah/ekipman olmaz. Seküler folklor motifleri: zekâ, kaplara hapsedilme (Binbir Gece), özgür irade.
- **Karakoncolos:** Zemheri, tüylü, şakacı-korkutucu, "Nereden geliyorsun?" sorusu, tarak motifi, Balkanlarda Kalikantzaros ile ortak kök.
- **Kikimora:** Bataklık canavarı ya da dev örümcek değil (bunlar Witcher ve geç dönem), ocak arkasındaki ev ruhu, iplik eğirme sesi.
- **Dullahan:** Altından çekinir, ölümün kaçınılmazlığı. İnsan omurgası kamçısı ve Crom Dubh bağı modern eklemeler.
- Diğerleri: Kobold saygı görürse yardım eden ev/maden ruhu, Gremlin 1920'ler-2. Dünya Savaşı RAF folkloru, Barghest suyu geçemez, Lampad Hekate'nin meşaleli nemfi, Wisp yol şaşırtan bataklık ışığı.
- **Saha Defteri iki katman önerisi:** üstte şirketin kibirli sınıflandırması ("Class-IV Thermal Nuisance"), altta 2-3. aşamada Operatör 7'nin saygılı folklor notu.

### Araçlar (Unity 6, Android)
- Android'de IL2CPP fiilen zorunlu. Hazır, MIT lisanslı oyun içi e-posta paketi yok.
- **Öneri mimari:** e-posta, iş kartı ve yaratık kartı için ScriptableObject + string ID'li JsonUtility kaydı. Operatör 7 ve final dallanması için **Ink** (MIT), Türkçe yerelleştirme gerekirse **Yarn Spinner v3** (MIT). Arayüz için UI Toolkit + `sinanata/unity-ui-toolkit-design-system` (MIT, 48 px dokunma hedefleri).
- Kaçın: Fungus (bakımı bitmiş), DreamOS ve Pixel Crushers Dialogue System (pahalı ve ağır).
- İlk hafta gerçek telefonda ARM64 + IL2CPP deneme derlemesi.
