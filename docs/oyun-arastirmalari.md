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

## 5. Görsel asset pipeline'ı (7 Aralık 2026)

Kaynak: "Gemini Merkezli AR Asset Pipeline" (Gemini Deep Research, 54 sayfa). PDF: `~/Downloads/Gemini Merkezli AR Asset Pipeline.pdf`. Hepsi **öneri**. Model adları, fiyatlar ve tarihler raporun beyanı, kullanmadan önce doğrulanmalı. Rapor derinlik modeli olarak Depth Anything V2 Small varsaydı (parça 2'de seçili olan `MiDaS-V2`).

### Gösterim yolu
- **Gerçek zamanlı düşük poligonlu 3B** (yaratık başı 3.000-5.000 üçgen, tek materyal). 10 yaratık toplam ~16 MB bellek. 16-32 yönlü sprite atlası 300 MB ile 7,7 GB arası tutar ve alçak kamerada dikey perspektifi yine bozar. Octahedral impostor yakında hayaletlenir, Gaussian Splatting mobilde iskeletli animasyon için olgun değil.
- **Wisp ve Ifrit** için tam iskelet yerine küçük bir 3B çekirdek + URP Shader Graph + Shuriken parçacık.
- Asıl GPU yükü derinlik modeli. Derinlik yalnız yeni kamera karesi gelince (15 Hz) çalışmalı, Unity 30 fps. Derinliğin çalıştığı karede sahne çizimine ~11 ms kalır, sahne ≤10 ms tasarlanmalı.

### Üretim hattı
1. **Konsept:** Gemini Nano Banana 2.1 (API, `google-genai` Python SDK). Ortak stil referansı + yaratık başı bir 3/4 kahraman görseli, düz gri (#808080) fon, yönsüz ışık, yerde gölge yok. Dört ayaklılarda ayrıca 4 kanonik açı (0/90/180/270), aynı sohbet zincirinde ayrı ayrı. Tek resimde 5 açı istemek (bizim yön testimiz) piksel bütçesini böldüğü için kötü.
2. **Arka plan silme:** BiRefNet (MIT). Tuzak: `rembg`'nin yeni varsayılan modeli ticari-dışı, mutlaka `-m birefnet-general`.
3. **Görselden 3B:** TRELLIS.2 (MIT, Mac'te `trellis-mac` 24 GB+ bellekle, ya da Colab Pro L4 ~10 $), dört ayaklıda 4 açılı Pixal3D (MIT). Yedek: Tripo Pro ya da Meshy Pro (20 $/ay). Hunyuan3D'den kaçın (AB, Birleşik Krallık, Güney Kore yasağı).
4. **Temizlik:** Blender (otomatik betik) + Instant Meshes ile 3.000-5.000 üçgene indir, 1K albedo + 512 normal + 512 MRA pişir, `gltfpack` ile paketle.
5. **İskelet ve animasyon:** İnsansılar (Karakoncolos, Kobold, Gremlin, Changeling, Lampad, Kikimora) Mixamo ya da Mesh2Motion. Dört ayaklı (Barghest, Dullahan'ın atı) Mesh2Motion (MIT, animasyonlar CC0) ya da afk.ai. Tuhaf şekiller UniRig (MIT). Unity Animation Rigging ile ayak IK (ayak kayması), robota bakma. Dullahan üç parça: başsız binici, at, ayrı kesik baş.
6. **Unity:** glTFast ile içe aktar, Android'de ASTC doku.

### Kamera görüntüsüne uyum (6 katman)
1. 360° görüntüden canlı ortam ışığı (L2 spherical harmonics, saniyede 3-5 kez).
2. En parlak yöne tek yönlü ışık + zeminde şeffaf gölge yakalayıcı + ayak altı yumuşak temas gölgesi.
3. Derinlikle yumuşak kenarlı gizleme (zamansal yumuşatma + kenar filtresi).
4. Siyah seviyesini kamera görüntüsüne yükselt.
5. Sanal katmana hafif bulanıklık ve 15 Hz kumlanma.
6. Mat malzeme, parlak plastik yok. Koyu yaratıkta hafif kenar ışığı.
- Not: 360° görüntüde 90°'lik bakış yalnız ~320 piksel genişlik. İnce gerçekçi detay zaten kaybolur, belirgin silüet önemli.

### Sanat yönü önerisi
- Ham kamera görüntüsüne düz linol ya da kâğıt kesim koymak "yapıştırılmış çıkartma" etkisini büyütür (Fischer ve ark., IEEE VR 2005). Tam fotogerçekçilik de 3B sanatçısız ekipte kusurları gösterir.
- Öneri: **"Dokunsal karanlık folklor minyatürü"**. Müze figürü ya da sinema maketi gibi mat, fiziksel, yarı gerçekçi (keçeleşmiş kürk, isli taş, yıpranmış keten, kor gözler).
- Stil tutarlılığı: 2 sabit stil referans görseli her çağrıya eklenir, her yaratığın rengi ve özellikleri bir JSON listesinde.

### Diğer asset'ler
- Kule ve Kapı: Gemini konsept → TRELLIS.2 → Blender. Kapı'nın pivotu kâğıt işaretin merkezine.
- Robotun önü: yapay zekâ yok, gerçek ölçülerle Blender'da elle (1-2 saat).
- Ofis: CC0 kütüphanelerden birleştir (Poly Haven, ambientCG, Kenney, Quaternius), ışığı pişir.
- İkonlar: Gemini → BiRefNet → `vtracer` (SVG).
- Alet efektleri: VFX Graph değil (Mali GPU'da sorunlu), Shuriken + Shader Graph.

### Lisans tuzakları
Hunyuan3D bölge yasağı, `rembg` varsayılan modeli, TRELLIS.2 referans deposundaki `nvdiffrast` (ComfyUI yerel sürümü kullanmaz), Depth Anything V2 Base/Large ticari-dışı (Small serbest), Meshy/Tripo ücretsiz katman. Gemini görsel API'sinin ücretsiz katmanı yok, ücretli çıktılarda Google hak iddia etmez.

### Pilot ve emek
- **Barghest pilotu (3-4 gün):** stil çapası ve konsept, TRELLIS.2 ile Pixal3D karşılaştırması, temizlik, dört ayaklı iskelet + 4 hareket (bekle, yürü, kovala, ısır), Unity'de 6 katman, S21+'ta 10 dk ölçüm. Ölçütler: ≤4.500 üçgen, açı sıçraması yok, ayak kayması <2 cm, sahne ≤10 ms/kare, 10 dk sonra ≥28 fps.
- **Toplam:** 174-249 adam-saat (iki kişi haftada 20-30 saat ayırırsa 6-12 hafta), nakit ~15-29 $.
- Faydalı repolar raporda tablo olarak var: `googleapis/python-genai`, `microsoft/TRELLIS.2`, `shivampkumar/trellis-mac`, `soundling/TRELLIS.2-Colab`, `TencentARC/Pixal3D`, `Bingeljell/image-to-3dlab` (AssetFurnace), `ZhengPeng7/BiRefNet`, `wjakob/instant-meshes`, `zeux/meshoptimizer`, `Mesh2Motion/mesh2motion-app`, `VAST-AI-Research/UniRig`, `Unity-Technologies/com.unity.cloud.gltfast`, `Cyanilux/URP_ShaderGraphCustomLighting`, `pema99/SHTools`, `visioncortex/vtracer`.

## 6. Hazır modeller, bedava 3B üretim ve iskelet (8 Aralık 2026)

Kaynak: "Free Unity AR Creature Pipeline" (Gemini Deep Research, 42 sayfa). PDF: `~/Downloads/Free Unity AR Creature Pipeline.pdf`. Hepsi **öneri**. Üçgen sayıları, lisanslar ve VRAM rakamları raporun beyanı, kullanmadan önce sayfasından doğrulanmalı. Bağlantılar PDF'in kaynakçasında.

### Raporun ana önerisi: karma hat
- **Hazır model + elle ekleme (5 yaratık):** Barghest (itch.io Hollow Hound, rigli 8 animasyon + CC0 Dungeon Skull maske), Kobold (Quaternius Bestiary Goblin, QAL lisansı), Lampad (itch.io PSX Mohini Ghost, 711 üçgen, rigli 5 animasyon + meşale), Dullahan (Stylized Low Poly Animated Horse Pack + KayKit Skeleton/Knight + kafatası, at ve binici ayrı iskelet), Kikimora (Sketchfab Old Woman Widow 1.500 üçgen + kuş kafatası).
- **Görselden 3B (3 yaratık):** Karakoncolos, Gremlin, Changeling. Hazırda bu silüetler yok.
- **Elle/prosedürel (2 yaratık):** Ifrit üst gövde 3B + alt gövde Unity alev konisi ve parçacık, 12 kemikli basit iskelet. Wisp Blender eğrisiyle kök kafes + küre, kemiksiz, C# ile salınım.
- Uyarı (raporun kendisi de söylüyor): farklı sanatçıların modelleri farklı üslupta. Ortak koyu cel shader bunu kısmen kapatır. Bizim Gemini konseptlerimiz hazır modelle kullanılmaz olur.

### Görselden 3B (bedava)
- **Pixal3D (MIT):** "Low-VRAM" modunda ~10-12 GB VRAM, yani bedava Kaggle ya da Colab T4'te çalışabilir (topluluk kılavuzu beyanı, denenmeli). Tam GPU modu ~26 GB.
- **TRELLIS.2 (MIT):** en az 24 GB VRAM (Colab L4 ve üstü). Mac'te 16 GB'ta doğrulanmış port yok.
- **Hunyuan3D 2.1:** Kaggle çift T4'te çalışıyor ama lisansı AB, Birleşik Krallık ve Güney Kore'yi dışlıyor.
- **Mac M4 16 GB yerelde:** yalnız TripoSR ve SF3D (hızlı ama ince parçaları eritir, taslak kalitesi).
- **Web ücretsiz katman:** Meshy ayda 100 kredi (~10 model), çıktı CC BY 4.0 (atıfla ticari serbest). Tripo ücretsiz çıktısı ticari değil. Rodin tek seferlik 10 kredi.
- **Girdi kuralı:** kollar gövdeden açık (A-pose), pençe ve parmaklar hafif kalın, alev ve duman yok. Alev, duman, kor Unity'de parçacıkla.

### İskelet ve animasyon (bedava)
- **Mixamo** (tarayıcı, Adobe ID): insansılar. Dört ayaklı ve bacaksızda çalışmaz.
- **Mesh2Motion** (tarayıcı, MIT, animasyonlar CC0): dört ayaklı (Barghest, at).
- **AccuRIG** yalnız Windows. **UniRig** (MIT) iskelet çıkarır ama animasyon vermez. **Anything World** ücretsizi ticari değil.
- **Animasyon kütüphaneleri:** Quaternius Universal Animation Library 1 ve 2 (CC0, ~250 klip, zombi yürüyüşü dahil), Mixamo, KayKit Character Animations (CC0), Quaternius Ultimate Animated Animal Pack (CC0).
- Unity'de insansılar **Humanoid** (klipler paylaşılır, "In Place" klip seç). Barghest, at, Ifrit, Wisp **Generic**.

### Unity 6.3 URP ve S21+
- Unity 6.3'te URP Compatibility Mode kalktı. Eski ücretsiz outline/toon paketleri Render Graph desteklemiyorsa çalışmaz.
- Önerilen tek ortak shader: opak Shader Graph, 2 bantlı cel + Fresnel kenar ışığı + dissolve (belirme/kaybolma). Yaratık başı tek 512×512 doku, alfa kanalı parlayan yerlerin maskesi.
- Kontur: ikinci geçişte ters yüzlü şişirilmiş siyah kopya (inverted hull), ekran boyu kenar algılama değil.
- Zemin: ayak altı yumuşak gölge dokusu (blob shadow). Duman ve kor: VFX Graph değil Shuriken, yaratık başı 15-30 parçacık. Karanlık: yaratık yakınında kararan video shader'ı ve vinyet.
- Bloom kapalı, parlak göz için küçük parıltı sprite'ı. Doku ASTC 6×6, tek ışık, vertex başına en fazla 2-4 kemik.
- Referans oyunlar: Pokémon GO, Monster Hunter Now, The Witcher: Monster Slayer, Ghostbusters World, FNAF AR, Invizimals.

### Bizim denemelerle çelişen nokta
- Bölüm 5'teki rapor "tek resimde 5 açı kötü" demişti. Denedik: 21:9 sayfada her açı ~800-900 px kaldı, TRELLIS/Pixal3D girdiyi zaten ~518 px'e indirdiği için yeterli (`tools/gorsel_pilot/sayfa_bol.py`).

## 7. Geliştirme fikirleri (16 Aralık 2026, öneri, karar değil)

Kaynaklar: Mario Kart Live'da gerçek araç oyundaki olaya tepki verir ([Digital Trends](https://digitaltrends.com/gaming/mario-kart-live-home-circuit-review), [Nintendo](https://nintendo.com/au/games/nintendo-switch/mario-kart-live-home-circuit)). Phasmophobia'da korku ses ve sessizlikten gelir ([GamesRadar](https://www.gamesradar.com/phasmophobia-turned-this-scaredy-cat-into-a-fear-junkie), [PC Gamer](https://www.pcgamer.com/phasmophobia-is-the-best-ghost-game-ever-made)). Karma gerçeklikte bakışı kamera yerine ses ve ışık yönlendirir ([Microsoft](https://techcommunity.microsoft.com/blog/themixedrealityblog/mixed-reality-design-for-game-designers/2424119)).

| Konu | Eksik | Fikir |
|---|---|---|
| Robotun gerçek bedeni | Yaratık ekranda vuruyor, robot odada hiç etkilenmiyor | Vuruşta gerçek robot yarım saniye güç kaybeder, gerçek farı kırpışır, buzzer öter. Robotu kendiliğinden hareket ettiren hiçbir şey olmaz, yalnız oyuncunun verdiği hız kısılır |
| Gerçek oda | Yaratık odaya dokunmuyor | Geçtiği yerde halıda sönen ayak izi, duvarda gölgesi, kapı altında ışık |
| Tempo | 16 Ara turunda iki görünme arası 2 dakikayı aştı | Arada küçük izler: uzakta tıkırtı, bir anlık siluet, kendiliğinden dönen kadran |
| Ses | Sürekli fon sesi | Yaratık yaklaşınca fon susar, yalnız robotun motoru ve tek bir nefes kalır |
| Tur sonu | Rapor fişi düz yazı | "Saha kaseti": turun en iyi 3 anı 15 sn'lik titrek siyah beyaz görüntü, altında yaratığın odada gezdiği yol |
| Ofis | Ofis hep aynı | Teşhis edilen yaratığın çizimi panoya asılır, hikâye ilerledikçe ofis değişir |
| Arayüz | Fotoğraf sabit para veriyor, iyi kadrajın karşılığı yok | Yakınlık ve kadraja göre puan, kitaptaki sayfaya yapışan Polaroid |
