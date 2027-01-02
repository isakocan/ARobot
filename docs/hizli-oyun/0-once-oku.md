# Hızlı oyun uygulaması: iş emri (önce bunu oku)

17 Ara 2026'da yazıldı. Jüriye, misafire oynatılacak **ayrı bir uygulama**: 2-3 dakikalık iki oyun, hikâye yok, öğrenme yok. Stillhouse'tan bağımsızdır, ona dokunmaz, ondan karar devralmaz. Çalışma adı **Mini Pist** (öneri, tek sabit, kullanıcı değiştirebilir).

Düşünme işi bitti. Burada yazanları sırayla uygula, tasarımı yeniden tartışma, yeni özellik ekleme.

> **Buradan başla:** 20 Ara 2026'da yüksek eforlu yeniden tasarım tamamlandı: doğal ve net kamera hattı, 360° serbest bakış + VR tarzı jiroskop + robot gövdesini gizleyen dinamik ufuk koruması, ArUco işaretlerini kapatan canlı 3B sahne (tribün, pilon, portal), fenerli keşif turu, yeni yarış mekanikleri (iki kademeli kıvılcım, rüzgâr tüneli, enerji halkaları, fırlayan koniler, 360° balonlar), pistsiz **360° Kristal Safari** yakalama oyunu ve iki sekmeli ayar menüsü. Sıradaki: Windows/telefon gözden geçirme, Android APK ve canlı robotla ilk test ([`5-robotla-denenecekler.md`](5-robotla-denenecekler.md)).

| Dosya | İçinde ne var |
|---|---|
| [`1-tasarim.md`](1-tasarim.md) | İki oyunun kuralları, ekran akışı, bütün oyun sayıları |
| [`2-pist-surus-hayalet.md`](2-pist-surus-hayalet.md) | Pist çıkarma, sürüş yardımı, hayalet, rakip, dosya biçimleri, ölçülen sonuçlar |
| [`3-gorsel-ses-his.md`](3-gorsel-ses-his.md) | Renk, gölgelendirici, efekt ve ses tablosu, ekran yerleşimi |
| [`4-yapim-adimlari.md`](4-yapim-adimlari.md) | Dosya listesi, aşamalar, her aşamanın bitti sayılma ölçüsü. **İş sırası burada** |
| [`5-robotla-denenecekler.md`](5-robotla-denenecekler.md) | Yalnız kullanıcı robot başındayken |
| [`6-kaynaklar.md`](6-kaynaklar.md) | Modeller, sesler, repolar, skill'ler, lisanslar, araştırma bulguları |
| [`7-seviye-atlama-plani.md`](7-seviye-atlama-plani.md) | 27 Ara 2026 seviye atlama planı: dönüşen oda, rampa ve yıldız, küçük gezegen, direksiyon başı, eğerek sürme. **Yapıldı, telefona kuruldu** |

Hazır araçlar: `tools/hizli_oyun/denge/denge.sh` (Unity açmadan 5 saniyede 108 yarış, oyunun kendi koduyla), `tools/hizli_oyun/video_akis.py` (ekran videosu akıcı mı), `tools/hizli_oyun/yansitma_dene.py` (kamera görüntüsünü ara karelere taşımanın çalışan örneği), `tools/hizli_oyun/pist_dene.py` (pist ve sürüş kurallarının çalışan örneği, C# bunun aynısı olacak), `tools/hizli_oyun/varlik_indir.py` (bütün modeller, sesler, yazı tipi), `tools/hizli_oyun/onizleme/` (hedef görünüm sayfası, sunucu adı `hizli-onizleme`).

## Karar durumu

| Konu | Durum |
|---|---|
| Ayrı uygulama, hikâyesiz, en çok 2-3 dk, yarış + yaratık yakalama, isimli hayalet, altın, süre, para, kozmetik | **karar** (kullanıcı) |
| Pist işaretler okutulurken otomatik oluşsun | **karar** (kullanıcı) |
| **Keşif turu:** pist yokken ilk kişi Başlat'a basar, kapı gelir, 3-2-1, odada bir tur sürer, pist arkasında oluşur. Aynı kişi hemen ardından yarışır, hayaleti **o yarıştan** kaydedilir. Sonraki herkes doğrudan yarışır | **karar** (kullanıcı, 17 Ara) |
| Aynı Unity projesi içinde ayrı klasör ve ayrı paket | öneri, plan buna göre |
| Oyuncu robotun üstünden bakar, çubuk robotu pist içinde gerçekten götürür, yol tutma yardımı sürer | **karar** (kullanıcı, 17 Ara). Hocanın zorlanmasına cevap bu |
| **Görüntü akıcı ve sakin olacak, ekran hiçbir durumda sallanmayacak** | **karar** (kullanıcı, 17 Ara gece) |
| Bakışın robotun burnuna değil pistin yönüne bağlanması | öneri, ölçüldü, plan buna göre (2. belge, 8. bölüm) |
| Hayalet varken de iki bilgisayar rakibi kalır | **karar** (kullanıcı, 17 Ara) |
| Görsel yön "Oyuncak pist", ikinci tema "Gece pisti" | **karar** (kullanıcı, 17 Ara): varsayılan Oyuncak pist. Gece pisti ekip menüsünde ikinci tema, öneri |
| **Safari pistte oynanır, robot kendisi gider** (26 Ara gece). Oyuncu sağda TOP AT, solda NİTRO kullanır, nitro yalnız yakaladıkça dolar. 18 Ara'daki "pistsiz yakalama" ve 26 Ara akşamki "robot durur" kararları geçersiz | **karar** (kullanıcı, 26 Ara: "robot normal pistte gitsin, basmasak da gitsin, yakaladıkça nitro biriksin") |
| Uygulama adı | açık, gelene kadar Mini Pist |

Eski "yarış modu sıkıcı, bırakıldı" notu (`docs/3-oyun.md`) Stillhouse içindir, bu uygulamayı bağlamaz.

## Nasıl çalışılır

1. Aşamalar sırayla. Aşama bitince kutusunu işaretle, commit ve push et. Dal `claude/game-racing-pokemon-mode-037cd8`. `main`'e asla.
2. **Görüntüyü açıp bakmadan "oldu" deme.** Her aşamada iyi ve kötü hâlin tarifi var.
3. Aynı kusura en çok üç tur uğraş. Olmazsa en sade hâline indir, "Çözülemeyenler"e yaz, geç.
4. Planda olmayan ufak kararda en sade olanı seç, "Verilen küçük kararlar"a yaz. Kullanıcıya yalnız robotu hareket ettirmek, kalıcı silmek, para ya da hesap isteyen şey sorulur.
5. Düzeltmeleri topla, her kusura ayrı derleme yapma. Derlerken bir sonraki işin kodunu yaz.
6. Kullanıcıya mesaj Türkçe, kısa, jargonsuz, noktalı virgülsüz.

## Değişmez kurallar

- Robotu hareket ettiren her deneme için kullanıcının o anki açık onayı gerekir. 1-7. aşamalarda robot hiç hareket etmez.
- Robotun yeri motor komutundan asla tahmin edilmez, yalnız işaret ve kamera. Robot Wi-Fi'da hep 2,4 GHz. Pil 15,0 V altına inmez.
- **GAZ bırakılınca robot durur.** Hiçbir ekran, geri sayım, bitiş ya da menü robotu kendi başına yürütmez. **Tek istisna safari oyunu** (kullanıcı istedi, 26 Ara gece): geri sayımdan sonra robot kendisi gider. AYARLAR açılınca, uygulama arkaya gidince, bağlantı ya da işaret kaybolunca ve oyun bitince durur.
- Telefona yüklemeden önce haber ver.
- Depo herkese açık. Oda görünen görüntü commit edilmez (`build/` ve `onizleme/kare/` git dışı), kullanıcıya `SendUserFile` ile gider. `veri_setleri/`, `scratch_realsense/`, şifreler commit edilmez.
- `unity/Assets/_Project/` altındaki dosyalar **değiştirilmez**, yalnız kullanılır. Orada gerçek bir hata bulursan düzeltme, "Verilen küçük kararlar"a yaz ve kullanıcıya söyle.
- Çıplak `git stash` yok. Yalnız kendi başlattığın programı kapat.

## Çalışma yeri ve komutlar

Klasör `C:/Users/PC/Desktop/ARobot/.claude/worktrees/game-racing-pokemon-mode-037cd8`. Her komuta buraya mutlak `cd` ile başla. Kod `unity/Assets/HizliOyun/` altında (aşağıda `H/`).

| İş | Komut | Süre |
|---|---|---|
| Varlıkları indir | `python tools/hizli_oyun/varlik_indir.py unity/Assets/HizliOyun/Varlik` | 1-2 dk, ~30 MB |
| Yarış dengesini ölç | `bash tools/hizli_oyun/denge/denge.sh` (sonuna `HizNormal=0.35` gibi yazınca yalnız o koşuda dener, `ayrinti` her pisti yazar) | 5 sn |
| Kameranın akıcılığını ölç | `bash tools/hizli_oyun/denge/denge.sh akis` | 10 sn |
| Ekran videosunu ölç | `python tools/hizli_oyun/video_akis.py <video.mp4>` | 1 dk |
| Pist ve sürüş kuralını sına | `PYTHONIOENCODING=utf8 python tools/hizli_oyun/pist_dene.py build/pist.png` | 5 sn |
| C# hatası var mı | `bash tools/hizli_oyun/kontrol.sh` (0. aşamada yazılır) | 10 sn |
| Deneme derlemesi | `bash tools/hizli_oyun/derle.sh windows` (0. aşamada yazılır) | 2 dk, ilki 10-25 dk |
| Robotsuz deneme ve görüntü | `pwsh -NoProfile -File tools/oyun_deneme/oyna.ps1 -oyun build/HizliOyun/HizliOyun.exe -mod yaris -cikti C:/Users/PC/Desktop/ARobot/.claude/worktrees/game-racing-pokemon-mode-037cd8/build/deneme_cikti/hizli_yaris -sure 240` | mod kadar. Çıktı klasörü tam adres olmalı, yoksa görüntü kaydolmaz |
| Görüntüleri tek resme diz | `python tools/oyun_deneme/kolaj.py <klasör> <çıktı.png> <en> <sütun> ad1 ad2` | |
| Android | `bash tools/hizli_oyun/derle.sh android` | 5-10 dk |

## Bilinen tuzaklar

- **Disk: temizlikten sonra C'de 34 GB boş (17 Ara gece).** Android derlemesi `Library`'yi 15 GB'ye kadar büyütebilir. 8 GB altına düşerse dur ve kullanıcıya söyle, kendin bir şey silme.
- Git dışı tek gerekli dosya: `unity/Assets/Plugins/x86_64/opencv_world4110.dll` (65 MB) ve `.meta`'sı. `../antigravity-test-issues-c5a7e6/` içinden aynı yere kopyala. Yoksa Windows'ta konum motoru çalışmaz.
- İki Unity işi aynı anda çalışmaz. Başka oturumun Unity'si açıksa bekle.
- Derlemeden sonra `git checkout -- unity/ProjectSettings` (başka dosyan yoksa). Commit edilmeyecek kendiliğinden değişenler: `Stillhouse.unity`, `ARaki_URP.asset`, `ARaki_URP_Mobile.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `RobotFirmware.txt`, `EditorBuildSettings.asset`, `GraphicsSettings.asset`, `ShaderGraphSettings.asset`.
- URP'de kameranın hedef dokusu derinlik tamponu ister (en az 16 bit), yoksa her karede hata.
- Kodda `Shader.Find` ile bulunan gölgelendirici derlemede yoktur. Her gölgelendirici sahnedeki bir alana bağlanır (`Varliklar` bileşeni).
- Windows PowerShell ve Python çıktısında Türkçe bozulursa `PYTHONIOENCODING=utf8`.
- `oyna.ps1` deneme penceresini ekranın dışında açar ve ortam değişkenlerini kendi kurar (`AROBOT_SHOT_DIR`, `AROBOT_SHOT_MOD`, `-telefon` ile `AROBOT_MOBIL_ONIZLEME`). Uygulama bunları `ARaki.AR.Ayar.Ortam("SHOT_DIR")` biçiminde okur.

## Kullanıcının ilk denemeden sonraki istekleri (17 Ara akşam)

- **Robotun üstünden bakış (yapıldı):** oyuncu robotun üstünden bakar, önde ayrı bir araba yok. Altta küçük, şirin bir araba gövdesi ve sürücü yaratık görünür, yolu kapatmaz (kullanıcı "araba gibi olsun gövde ama yolu kapamayacak şekilde şirin tatlı küçük" dedi, gidon ve kaput seçilmedi).
- **Gerçek sürüş (yapıldı):** çubuk robotu pist içinde gerçekten sağa sola götürür, yolu tutmaya yardım sürer. Kullanıcı "yapabilecekse ve güzel duracaksa okey" dedi.
- **Rakipler:** hayalet gelince de bilgisayar rakipleri kalır, yarış iki kişiye düşmez (kullanıcı kararı).
- **Hız çok yavaş geldi:** robot en çok 0,44 m/sn gidebiliyor. Altınla 0,41, nitro 0,44. **Sınır fiziksel:** robot dönerken dış teker sınıra dayanır, hız en çok ~0,30 m/sn olur. Bu yüzden nitro yalnız düz yolda kazandırır. Gerisi his: sık kenar taşı, yolda oyuncuya doğru akan ışık, kenarda bayraklar, motor sesi (3. belge, "Hız hissi"). Gövde titremesi ve kamera sarsıntısı **kaldırılıyor**.
- **Ekran titriyor (2b'de çözülüyor):** robotun konumu saniyede 15 kez geliyor, görüntü de o kadar adım atıyordu. Gerçek kayıtta ekran karelerinin %83'ü donuk, sonra birden sıçrıyor. Üstüne çarpınca kamera ±16° savruluyor, gövde ve rakipler titriyordu. Yeni kamerada donuk kare %0, sıçrama 687'den 13 mm/sn'ye iniyor.
- **Denge:** ilk ayarda yalnız GAZ'a basan ile iyi oynayanın süresi birbirine yakındı. 2c'deki sayılarla iyi oynayan 108 denemede ortalama 5-13 sn önde, yalnız GAZ hep 2. ya da 3.
- **Sanal robot:** ekrandaki robot en kötü dönen tipti. Yedi gerçek kayıttan ölçülen dönüş **orta tipe** uyuyor (`k` 3,49, `e` 0,25). Varsayılan artık orta tip olacak, yarış ~15-25 sn kısalır.
- Pist açık zemine çizilecekse eşyanın arkasında gizleme şart değil.
- Yedi gerçek kayıtta ölçülen: ileri hız en çok 0,45-0,46 m/sn, giderken dönüş ortanca 7-19, en çok 15-43 derece/sn, yerinde dönüş ortanca 22-42, en çok 67-80 derece/sn. Hiçbirinde yarış pisti gibi temiz bir tur yok, yani kayıt yalnız "pist yere oturuyor mu" sorusuna yarar.

## Yüksek eforda yeniden tasarlananlar (20 Ara 2026, tamamlandı)

1. **SAFARI (eski hâli pistsizdi, 26 Ara gece piste alındı, güncel hâli aşağıda "26 Ara gece"):** voleybol topu fırlatma, kişiliğe özel zemin halkaları, ekran dışındaki yaratık için kenar oku, Altın Ejder.
2. **İşaretlerin üstü heykelsi 3B sahneyle kapandı (IsaretSahnesi.cs):** eğimli kaide, grafik kalkan pano, yarı saydam ışık sütunu, yarışta seyirci tribünü ve çift halkalı aero-pilonlar, keşifte radar feneri, Safaride dönen girdaplı kristal portal.
3. **Keşif turunda yerde yol çizilir** (26 Ara gece, fenerler kalktı): arabanın altından çıkan mavi, kenarı beyaz yol şeridi, önünde direksiyona göre kıvrılan soluk devamı. 5 m sonra yol altına döner, altın kapıda hedef halkası döner.
4. **Canlı ve etkileşimli dünya + Türkçe spiker:** iki kademeli drift kıvılcımı, rüzgâr tüneli (slipstream), fırlayan koniler, 360° balonlar, çift aero iz şeridi, Squash & Stretch, ritim zarflı ışıklar, 3B mekânsal ses ve önceden üretilmiş 21 spiker repliği.
5. **360° serbest bakış ve VR tarzı jiroskop (BakisKontrol.cs):** dokunma, sağ çubuk, jiroskop (Kapalı / VR Pencere / Yola Hizalı), hassasiyet ve yön ayarı. Aşağı bakış kapalı, dinamik ufuk korumasıyla gerçek robot gövdesi hiçbir yönde kadraja girmez.
6. **Doğal ve net kamera hattı (Arka.shader):** soluk/karanlık görünüm kaldırıldı, yerine YCbCr bilateral chroma + hafif H.264 blok temizleme, halosuz AMD CAS ve loş odada gölge açma (Net Doğal / Canlı Kontrast / Ham).

## 27 Ara akşam: seviye atlama ve yerel ağ çok oyunculu tamamlandı (gerçek robotla denenecek)

Ayrıntı [`7-seviye-atlama-plani.md`](7-seviye-atlama-plani.md). Özet: çayır ve yeni zemin kuralı (serbest sürüşe de), her işarete oturan viraj tabelaları, dört üstü açık araba gövdesi, rampa/takla/yıldız (beş güç ve kutular kalktı), hep yakın rakipler ve üç şerit, son turda dünya değişimi (gece şehri, uzay, deniz, lav) + helikopter/uçan daire/dost dev, küçük gezegen bitişi, AYARLAR'da "Görüş: Araba önde / Direksiyon başında" (dikiz aynası kullanıcı isteğiyle kaldırıldı) ve "Telefonu çevirince: Etrafa bak / Direksiyon / Kapalı" (ekran yönü kilitli). `Gorunurluk.cs` (1,5 sn gizleme / 1,5 sn geri gelme / 2,5 m ötesi 2 sn) üç ayrı gerçek turda (`12-19`, `12-26`, `12-27`) `pist_olc.py` ile sınandı: üçünde de %0,0 gizli, 0 yanıp sönme. S21+ telefonda gerçek kayıt hız ölçümü: çayır ve gece şehri ortanca 16,7 ms, en kötü %10 25,0 ms, GPU ortanca 11,4–12,7 ms. `juri-1` etiketi önceki jüri sürümünü saklar.

**Yerel ağ çok oyunculu (27 Ara gece):** aynı Wi-Fi'da en çok 4 telefon/PC birlikte **Yarış**, **Safari** ve **Serbest** oynayabilir (`CokluOyun.cs`, `UygulamaCoklu.cs`, UDP 8095 keşif/konum, TCP 8096 oda/mod/başlat/bitiş/skor). Ev sahibi odanın üstünden mod ve dünya teması seçebilir (robota ilk bağlanan gerçek robotla sürer), diğerleri ana ekrandaki tek `ÇOKLU` / `KATIL · <ad>` düğmesiyle sanal arabayla aynı pistte/parkta katılır (turuncu canlı ad etiketi, Serbest'te sonradan katılma açık, Safari'de canlı skor sıralaması). Üç mod da iki PC örneğiyle başından sonuna doğrulandı.

**Gerçek çok cihazlı test sonrası düzeltmeler (28 Ara gece):**
- **Arabalar düz bakıyor:** yalnız spor ve formula gövdeleri ters dönmüştü, `Arac.cs` içinde düzeltildi (`Turbo` ve `Fıstık` dâhil hepsi ileri bakıyor).
- **Direksiyon başı ve eğerek sürme:** `Kokpit.cs` küçültülüp göz noktası ayarlandı (altta kaput + eldiven ve direksiyon üstü, pistin %86'sı açık), sağ-sol kaymaya göre hafif yan kaydırma eklendi. Eğerek sürme yönü düzeltildi ve tepkisi hızlandırıldı (`EgimBos = 2°`, `EgimTam = 16°`).
- **Ağ, çökme ve geri sayım:** VPN/WARP adaptörlerini atlayıp `/22` gibi geniş yerel ağlarda oda bulan `YerelAglarGenis()` eklendi. Misafir sanal arabaya geçince `TurKaydet` çökmesi engellendi. Ev sahibiyle misafir arasında `gerisayim` yarışı giderildi (`_cokluGeriSayimHazir`).
- **Ortak gerçek oda, ortak yaratık ve oyuncaklar:** ev sahibinin yakaladığı 360° oda kareleri misafire gönderilip `OdaKuresi.cs` ile arkaya çiziliyor (misafir kendi yönüne özgürce bakabiliyor). Safari'de yaratıklar ev sahibi kontrollü ortak (ilk vuran alır) ve temalar her oynayışta/odada eşitleniyor. Serbest'te futbol topu, balonlar, lobutlar, çiçekler ve tema düğmesi (`ÇAYIR/ŞEHİR/UZAY/DENİZ/LAV`) ortak eşitleniyor. `Ad` ekranlarındaki fazla `ODA AÇ` düğmesi kaldırıldı, çok oyunculu girişi `Ana` ekrandaki tek `ÇOKLU`/`KATIL` düğmesinde toplandı.

## 27 Ara öğleden sonra: engeller, başlangıca giriş, sürpriz kutuları (gerçek robotla denenecek)

Bunlar aşağıdaki eski satırlarla çelişirse geçerlidir.

| Kullanıcı ne gördü | Neden | Ne yapıldı |
|---|---|---|
| Koni ve benzin bozuk görünüyor | Rastgele diziliş gelince çizim hâlâ sıraya göre koni ya da benzin sayıyordu | Çizim engelin türüne göre, dört tür yeniden çizildi: koni öbeği, benzin, lastik yığını, yürüyen yengeç (`PistSurpriz.cs`) |
| Serbestte sağ sol gaz verip bırakınca oturamıyor | Gaz bırakılınca bakış robotun yönüne 10-48 derece savruluyordu (kayıtta ölçüldü) | `YonSurus.Birak`: bakış bırakılan yerde kalır. Sanal robotta en çok 1,5 derece |
| Pistin dışından yarış başladı | Robot çizgiden 44 cm yandaydı, oyun yine de saydı | `Yanasma.cs`: GAZ basılıyken robot kendi düzgün girer, yerde oklar yolu gösterir, çizgiye düz oturmadan geri sayım başlamaz. GAZ bırakılınca durur. Yarışta ve safaride |

Eklenen: "?" kutuları ve beş güç (mıknatıs, kalkan, turbo, rakibe top, altın yağmuru, `YarisGuc.cs`), engele takılan rakipler, serbest sürüşte sürpriz kutusu. Yeni güçlerde robotun gerçek farı da yanıp söner (Stillhouse'taki "aynı olay ekranda, seste, elde ve robotta" fikri).

Denemek için: `AROBOT_DENEME_TOHUM=<n>` dizilişi, `AROBOT_DENEME_BAS="ileri,yan,açı"` robotun başladığı yeri seçer, `yaris hizli0giris` yalnız girişi dener.

Ölçüm (sanal robot): dört ayrı yerden giriş, en çok 3 cm yan ve 6,3 derece hata. Gerçek tur (27 Ara, tek kaydın iki bölümü, `pist_olc.py`): 2 m içinde silinen %0,1 ve %0. İlk bölümde bir kez, 3 m uzakta 17 parça 1 sn gizlenip geri geldi (dakikada 19, sınır 10, KALDI). Görünürlük koduna dokunulmadı, üçüncü ayrı tur ölçülmedi.

Bağlantı (27 Ara, okul ağı, 2,4 GHz): gecikme çoğunlukla 10 ms, ama görüntü dakikada birkaç kez yarım saniyeden uzun kesiliyor. Bir Stillhouse turunda 22 sn kesildi.

## 27 Ara: serbest sürüş modu ve yarışta canlılık

Bunlar aşağıdaki eski satırlarla çelişirse geçerlidir. Kullanıcı: "sağ sol mekaniği güzel oldu" (sürüşe dokunulmadı), "daha görsel, efekt, hissiyat, canlılık", "sandbox gibi normal serbest sürüş modu, orayı sana bırakıyorum". Sanal robotta ve üç gerçek kayıtta denendi, gerçek robotla denenecek.

| Ne | Nasıl |
|---|---|
| **SERBEST** (ana ekranda üçüncü kart) | Pist gerekmez. Kurallar `1-tasarim.md` "Oyun 3" |
| **Oyuna giriş** (`Ekranlar.Ad`, `Uygulama.AdCiz`) | Kullanıcı: "3 karakter seçme mantıksız, onun yerine garaj olsa". Solda oyuncunun arabası ve GARAJ, sağda ad, altında son oynayan üç kişi ve "Yeni oyuncu". Ad önceki oyundan hazır gelir (`Kisi.son`), gösteri ekranından sonra boş gelir. Ödülden sonra SIRADAKİ yerine ANA MENÜ, ana düğme TEKRAR. Deneme: `gizli_dene.sh giris` |
| **TOP** (garajda yedinci sekme) | Kullanıcı: "topu da seçebilelim marketten, hem safaride hem normal sürüşte". 10 top (`Kod/Yakala/TopTuru.cs`: fiyat, sekiş, iz rengi, kodla çizilen desen), `Takili.top`. Sekiş yalnız görünüş, yakalamayı etkilemez. Denemede `AROBOT_DENEME_TOP=karpuz` |
| **AYARLAR** ekranı baştan | Kullanıcı: "en rahat anlaşılır şekilde, hiç bilmeyen kullanıcı için". Seçeneklerin hepsi yan yana görünür (`AyarSatiri.Secmeli`), aç kapa olanlar anahtar (`AcKapa`), iş yapanlar oklu düğme (`Is`), silme onayı kırmızı. Teknik sözcük yok: "Jiroskop" yerine "Telefonu çevirerek bak" |
| Derleme ve denemeler görünmez | `tools/gorunmez.py`: Unity ve oyun ayrı bir masaüstünde, düşük öncelikle çalışır, kullanıcının ekranına pencere çıkmaz. `derle.sh` ve `gizli_dene.sh` bunu kendisi kullanır |
| Çimen | `Serbest/Cimen.cs`, `Cimen.shader`, `CimenYaprak.shader`. Yalnız açık zeminde ve bitişikten yayılır, dikilen silinmez. Önünde kesin duvar varsa öbek hâlinde gizlenir (kurallar `docs/2-ar-sabitlik.md` 2.5b) |
| Modeller | `tools/hizli_oyun/park/modelle.py` (Blender, hepsi kendi yapımımız, tek palet dokusu) |
| Yarış | Başlangıç, tur, nitro ve hızlandırıcıda arabadan yayılan ışık dalgası kenar taşlarını sırayla zıplatır (`Pist.shader` `_HizliIsikDalga`). Son turda ve bitişte havai fişek (`HavaiFisek.cs`), sonuç listesinde herkesin sürücüsü dans eder |
| İşaretsiz dönüş | Güç tam çubukta %16 yerine ~%47 |
| Pist çizme | İşarete çok yakın geçen yol o yerde işaretten uzağa açılır |
| Hızlandırıcı | 1,5 yerine 2,6 sn, mavi ışık |
| Her yarışta yeni diziliş | Altın, engel ve hızlandırıcı yerleri değişir |
| "Arada takılıyor" | 23:34 kaydında telefon 60 kare/sn akıcı, robotun görüntüsü 29 kez 200 ms'den uzun kesilmiş (en uzunu 4,6 sn). Neden robot ile telefon arasındaki okul Wi-Fi'ı |

Gerçek kayıtta serbest sürüş ölçümü: `AROBOT_DENEME_SERBEST=1 CIKTI_AD=x bash tools/hizli_oyun/gizli_dene.sh kayit <tur> 110 <baş kare>`. 75 sn'de 2 m içinde gizli çimen %0 / %3,0 / %0,7, 3 sn içinde yanıp sönen hücre 1 / 299 / 112 (ilk hâli 299 / 2627). Sanal robotta `gizli_dene.sh serbest`.

## 26 Ara gece: arkadaşlar telefonda oynadıktan sonra

Aşağıdaki "26 Ara akşam" satırlarıyla çelişirse bunlar geçerlidir. Kayıt: `veri_setleri/turlar/2026-12-26_22-33-13_hizli` (git dışı). Sanal robotta ve üç gerçek kayıtta denendi (safari `AROBOT_DENEME_SAFARI=1`, pist dosyası vererek). Gerçek robotla denenecek.

| Kullanıcının dediği | Kayıttaki neden | Çözüm |
|---|---|---|
| "sağa sola bakınca araba pistten çıkıyor", "pistin soluna gidiyo ama ileri gidiyor" | Araba ekrana asılıydı: çubukta olduğu yerde dönüyor, robot bir saniye sonra kayıyordu | `Govde.Konumlandir`: araba pistin üstünde gerçek yerinde durur. `SeritTutus`: çubuğa basınca hemen yana kayar (0,42 m/s), robot aynı şeride kendi hızıyla (0,24 m/s) gelir |
| "sola döndürecek ama sağa gibi oluyor" | Burun robotla kamera arasındaki farka göre dönüyordu, sol virajların %55, sağ virajların %21 karesinde ters yana bakmış | Burun yolun 18 cm ilerisine bakar, yana kayarken ancak gerçekten kaydığı yana döner. Ön tekerler ve yatış virajla da çalışır. Ölçü: `gizli_dene.sh yaris` çıktısında "burun:" satırı |
| "sağ sol hissiyatını daha iyi vermek lazım" | Şeridin sonunda basınca hiçbir şey olmuyordu | Kenarda dış tekerden kıvılcım ve kısa titreşim (`KenarHissi`) |
| "rakipleri ittirmeyelim, içimize girsin, GTA'daki gibi" | İtme ve yana açma arabaları yoldan çıkarıyordu | Çarpışma ve `YanAc` kalktı. Üst üste gelen araba yarı saydam olur (`Araba.Icinden`), herkes kendi çizgisinde gider |
| "seyirci tribünü piste girmiş" | Yapı işaretin tam üstüne kuruluyordu | `IsaretSahnesi.Sigdir`: yoldan kayar, küçülür, sığmazsa terası kalkar |
| "normal %70, nitro +%15, hızlandırma +%15", "rakip yavaşlamasın, gerçek robot hızlansın" | Hızlandırıcı da nitro da aynı %100'ü veriyordu. Rakip temposu takviyeli sürüşten de ölçülüyordu | 0,31 / 0,375 / 0,44 m/s, takviyeler toplanır (`YarisOyunu.Guc`). Rakip temposu yalnız takviyesiz sürüşten ölçülür. `KuralSurumu` 4: eski hızla atılmış hayaletler gösterilmez, dosyaları durur |
| "safari pistte olsun" | | `YakalaOyunu`: GAZ, çubuk, nitro yarıştaki gibi. Ayrıntı `1-tasarim.md` |
| "düz pisti beğenemedim" | Uçta yol birden yuvarlağa yapışıyor, dönüş 3,2 sn sürüyordu | Yol genişleyerek yuvarlağa açılır, kenar taşı kesilmez, dönüş 2,3 sn (`DuzUcDonus`) |
| "robot açık, bağlanamadı" (23:32) | Robotun günlüğü: sinyal iyiyken (−55) Wi-Fi kendiliğinden okulun başka noktasına geçti (`34:85:84:3a:a6:94`), nokta kabul etti ama veri akmadı, robot kapatılana kadar takılı kaldı. Bilgisayarı çalışıyordu | Robot paneli `AkisBekcisi`: ağ geçidi 3 yoklamada (~6 sn) cevap vermezse son çalışan noktaya döner. Sınama `tools/ag_bekcisi_dene.py`. Robota kuruldu (26 Ara 23:49), gerçek kopmada henüz sınanmadı |
| "safaride sürmenin olayı yok, otomatik sürülse, sağda top, solda nitro" | | `Uygulama.Update`: safaride GAZ kendiliğinden basılı. `Kumanda.SafariElle`: GAZ ve çubuk yalnız işaret kaybolunca çıkar. Her yakalama nitronun üçte birini doldurur |
| "sağ sol oklar basılacak bir şey gibi" | Kenarda koyu daire içinde sabit duruyorlardı | `YakalaEkrani.Pusula`: üstte ince şerit, yaratık yüzleri yönlerine göre kayar, ortası ekranda görünen yer |
| "fenerli şeyler kötü, yerde çizgi olsun" | Fener ve ince çizgi yolu göstermiyordu | `KesifGorsel.IzGuncelle` ve `OnuGuncelle` |
| "sağ yapıyorum, animasyon hemen, robot biraz geç geçiyor" | Robot aynı şeride ~1,5 sn sonra geliyor (kayıtta ölçüldü) | **Değişmedi.** İleriye nişan aldırmak denendi: en çok 0,5 sn kazandırdı ama iyi oynayanın turunu 3-7 sn uzattı (`denge.sh`). Kullanıcı "daha kötü olacaksa değiştirme" dedi |
| (kendiliğinden) robot kalkışta 14 cm fazla kaymıştı | Görüntü 0,5 sn gecikmişti, robot döndüğünü geç gördü | `RobotSurus.Teker`: görüntü gecikince robot yavaşlar |


## 26 Ara akşam: gerçek robotla PC ve telefon denemesinden sonra düzeltilenler

Sanal robotta ve o günkü kaydın yeniden oynatılmasında denendi, gerçek robotla denenecek. Eski satırlarla çelişirse bunlar geçerlidir. Kayıt: `veri_setleri/turlar/2026-12-26_19-47-13_hizli` (git dışı).

| Kullanıcının dediği | Neden | Çözüm |
|---|---|---|
| "kameraya filtre mi var, kötü görünüyordu" | Filtre yok, merceğin kenarı ortasından karanlık | `CiftMercek.shader` kenar kararmasını merceğe göre açar |
| "işaretler apaçık dururken göremiyor" | Konum eklentisi robot yerinden emin değilken yeni işaret öğrenmiyordu: işareti okuyor ama kullanmıyordu, öğrenmeyince de yerinden hiç emin olamıyordu | `araki_konum.cpp` (`serbest()`, yalnız bu oyun, Stillhouse değişmedi): o an da öğrenir, robot işarete tutunur, belirsizlik haritaya taşınır. Aynı kayıtta okunup kullanılmayan kare 358 → 47, kör süre 21,7 → 10,0 sn. Sınama: `tools/hizli_oyun/isaret_dene.py` |
| "uzun süre göremiyorsa oynatmasın" | | `IsaretBekcisi`: 1,5 sn'den sonra yavaş, 4 sn'de oyun ve süre durur, pist gizlenir, oyuncu yavaşça elle sürer. Konum 0,6 sn düzgün gelince kaldığı yerden sürer (`gizli_dene.sh kor`) |
| "önümdeki pist siliniyor", "çevirince çizimler bozuluyor" | Görünürlük tek karelik derinlik kararıyla açılıp kapanıyordu | `Gorunurluk`: pist varsayılan görünür, gizlemek 1 sn, göstermek 0,4 sn kanıt ister, delik ve ada bırakılmaz. Ölçüm `tools/hizli_oyun/pist_olc.py`, sonuç aşağıda "Pist ölçümü" |
| "sağa sola bakınca araba havada" | Araba kameraya 0,30 m'de asılıydı | Araba baktığın yönde yerin üstüne konur, boyu sabit, tekerinin altında gölge |
| Safaride "kendi yapıyo, yönümü kaybediyom", "sürmesek de olur", "sağda solda arkamızda çıkabilsin, 360 kamera, çevirsin öyle avlasın", "nereye bakıyorsam ona doğru atsın" | Robot pisti kendi izliyordu | **Safaride robot durur, oyuncu 360° bakar** (parmak, jiroskop, kolda iki çubuk, klavyede A/D, Q/E). Yaratıklar her yanda çıkar, ekran dışındakini kenar oku gösterir (altın ok ejder). **TOP AT bakılan yöne atar**, bakışın ortasına 20° yakın yaratık hedef olur ve halkası çıkar, görünen yaratığa dokunmak ona atar. Araba da bakılan yöne döner. Ekranda av kalmayınca 2,5 sn sonra bakış öne gelir. Çubuk ve GAZ yalnız yer hiç bilinmiyorsa ya da çevrede açık yer yoksa çıkar (`CevirGerek`), o an süre durur. Derinlik modeli yalnız bakılan yönü gördüğü için robot dururken öbür yönler de sırayla ona verilir (`RobotSurus.Tara`, ilk 3-4 sn hızlı, sonra saniyede ~2), yaratık bilinmeyen yere konmaz |
| "normalde %80, nitro %100" | Motor normalde ~%70 güçteydi | 26 Ara gece yeniden ayarlandı: 0,31, her takviye +0,065, en çok 0,44 |
| "pist çizilirken arucoların üstüne geleni beğenmedim" | | Keşifte de seyirci köşkü, bulununca seyirciler sevinir |
| "uygun yerlerde titreşim" | Eski titreşim dokunma türündeydi, telefon ayarı onu kısıyordu | `Titresim.cs`: her olayın kendi ritmi, oyun türünde. Ayarlar, KONTROL: Titreşim |
| "kayıt diye ayar koy" | | Ayarlar, ROBOT: Oyunu kaydet. Varsayılan açık, telefonda dakikada ~30 MB. Telefonda da video, komut, olay ve saniyede bir ekran resmi (`TurYazici.cs`) |

Kendiliğinden düzeltilen: rakip araba virajda bizim arabanın içine giriyordu, çizimi yana açılıyordu (26 Ara gece kullanıcı isteğiyle kaldırıldı).

**Pist ölçümü (26 Ara gece, üç gerçek tur, `pist_olc.py`, aynı koşuda eski anlık kural ve yeni kural):**

| Kayıt | 2 m içinde silinen | Bütün pistte gizlenen | Dakikada yanıp sönen kesit |
|---|---|---|---|
| 15 Ara (duvarlı, kapılı) | %6,3 → 0 | %26,3 → %2,7 (duvar arkası) | 367 → 0 |
| 19 Ara | %2,6 → 0 | %20,7 → 0 | 768 → 0 |
| 26 Ara | %3,4 → 0 | %17,7 → 0 | 578 → 0 |
| 26 Ara gece, arkadaşların turu | %15,7 → 0 | %35,2 → 0 | 896 → 0 |

**Bilinen sınır:** robot bir işaretin yerini ancak farklı yerlerden görünce öğrenir, keşif turu bunu sağlar.

**Yeniden oynatma tuzağı:** `gizli_dene.sh kayit` odanın başlangıç noktasını her sürümde başka işaretten seçebilir, kayıttaki pist o zaman kaymış görünür. Pist önce yeni çerçeveye çevrilir (yollar üst üste oturtulur, 26 Ara'da kalan hata 1,3 cm).

## 26 Ara: oynanış kolaylaştırıldı (sanal robotta denendi, gerçek robotta ve telefonda denenecek)

Kullanıcı: "oynanış çok zordu, pist çizerken dönmek çok zor, nitro okları ters, jiroskop yukarı aşağıdan etkilenmesin, arabamızı kaktüsü göremiyordum, oyundan ana menüye dönme yok, robotu kapatma yok, en rahat hâle getir". Eski satırlarla çelişirse bunlar geçerlidir.

| Sorun (25 Ara kaydında ölçülen) | Çözüm |
|---|---|
| Pist çizerken çubuk bırakılınca robot 20-44 derece daha dönüyordu, 52 saniyede 14 kez ters çevirmek gerekti | Çubuk **yönü** çevirir: ekran o an döner (360 görüntü), robot o yöne kendisi yetişir, bırakınca yönü tutar (`Kesif.DonusIste`, `Goz` `yon`). Konum yine yalnız kameradan. Sanal robotta fazla dönme ortalama 31 → -1 derece, ters çevirme 19 → 10, çizme süresi 52 → 35 sn (`denge.sh elle`) |
| Kapıya denk getirmek zor, olmayınca bütün yol siliniyordu | Kapanma 45 → 65 cm, son 1,8 metrede çubuğu bırakan oyuncuyu robot kapıya götürür. Pist olmazsa yol silinmez, sürmeye devam edilir. Birbirine değen kollar kestirme yapılır |
| Jiroskop yukarı aşağı kayıyordu, telefonu geri çevirince bakış ters yana kaçıyordu | Jiroskop yalnız sağa sola. Telefon geri gelince bakış da ortaya gelir (`JiroEkle`). Yarışta ve keşifte yukarı bakış hiç yok, safaride de (26 Ara akşam) yok |
| Yana bakınca araba ve sürücü ekrandan çıkıyordu | Araba nereye bakılırsa bakılsın ekranın alt ortasında bütün görünür, burnu gidilen yönü gösterir (`Govde.Konumlandir`) |
| Safaride yana bakıp gaza basınca robot durmadan dönüyordu | Robot dönerken bakış odada yerinde kalırdı. 26 Ara akşamı kaldırıldı, safaride robot artık durur |
| Nitro okları geriyi gösteriyordu, viraj okları arkadan bakınca ters görünüyordu | Nitro oku ileri bakar ve ileri akar (`Pist.shader`), viraj okunun arkası çizilmez |
| Oyundan çıkış yoktu | Bütün oyun ekranlarında sol üstte **AYARLAR** (kullanıcı: "ayarlar tuşu koy direkt, istersem iptal edip menüye dönerim"). Oyun ve süre durur, robot kıpırdamaz. İçinde jiroskop, ses, müzik, kamera, DEVAM ET ve ANA MENÜ. Android geri tuşu, Esc ve kolda B de açıp kapatır. Robot bağlantısı koptuğunda da çalışır, telefona arama gelirse kendisi açılır |
| Robotu uygulamadan kapatma yoktu | Ayarlar, ROBOT: "Robotu kapat", iki basış. `POST /api/guc {"islem":"kapat"}` |
| Robot takılınca rakipler 5-19 sn öne geçiyordu | Geride kalan oyuncuyu beklerler (`Ayarlar.DengeBekle`), Zor'da az |
| 25 Ara 22.26 kaydı: Safari pistin ortasında bitince sonraki yarışta robotun başlangıç çizgisine dönmesi 50 sn sürdü | Çizgiye dönüş artık normal hızda (0,22 → 0,37 m/s), son 70 cm'de yavaşlar. Yukarıda "Başlangıç çizgisine 4 m" yazar |
| Aynı kayıtta bağlantı 45 sn koptu (sürüş kanalı ve görüntü birlikte, sinyal -53 dBm iyiyken, robotun kamerası çalışmayı sürdürdü). **Nedeni bilinmiyor** | 2 sn kopuklukta robot ağda yeniden aranır, 12 sn'de arama baştan başlar (`UygulamaBaglanti.cs`). Robotun kendi ağı aradaki modemi tamamen çıkarır |
| Tribün ve kule yakından ekranı kapatıyordu, KORNA çubuğun üstündeydi, normal turda "Düz pist!" yazısı çıkıyordu | Yapılar 1,4 metreden yakında küçülür. KORNA yukarı alındı. Düz pist ancak gerçekten ters yöne gidilince söylenir |

### Robota bağlanmanın üç yolu (kullanıcı, 26 Ara)

Ayarlar, ROBOT, "Robota bağlan". Kod `UygulamaBaglanti.cs`, telefon tarafı `RobotAgi.java` (`DerinlikLiteRT.androidlib`).

| Yol | Nasıl |
|---|---|
| Robotun kendi ağı | Robot başka ağdaysa `/api/kurulum-modu` ile kendi ağını açar, telefon `Robot-XXXX` ağına uygulamanın içinden girer (Android bir kez onay sorar). Şifre bir kez yazılır (Jetson'da `/etc/robot/kurulum_agi.json`). İnternetsiz ağda Android paketleri mobil veriye yolluyordu, uygulama artık Wi-Fi'a bağlanır (`bindProcessToNetwork`) |
| Telefonun interneti | Telefonun Wi-Fi'ı kapalıyken. Paylaşımın adı ve şifresi robota bir kez öğretilir (`/api/kaydet`, `/api/baglan`), paylaşım ayarı kendiliğinden açılır. Paylaşım 2,4 GHz olmalı. Robotta eski `robot_paneli.py` varsa `/api/kaydet` yoktur, doğrudan geçer: o zaman ilk denemede paylaşımı 40 sn içinde açmak gerekir |
| Ev Wi-Fi'ı | Eski "Robotun Wi-Fi'ı" ekranı |

Gerçek robotla **denenmedi**.

Deneme: `gizli_dene.sh cikis` (oyun içi AYARLAR, jiroskop, yana bakış), `gizli_dene.sh ayar` (ayar ve bağlanma ekranları, ağda robot arama), `denge.sh elle` (insan gibi süren oyuncu).

## 25 Ara gecesi: telefondaki ilk gerçek robot denemesi kötü geçti, düzeltildi (robotla yeniden denenecek)

Kullanıcı: "pisti çok kötü çizdi, çok sert dönüyor, görüntü çok kötü, jiroskop da kötü, arabamı göremiyordum, ilk hâli daha iyiydi". Kaydı yer açmak için kaldırıldı. Aşağıdaki kurallar daha eski satırlarla çelişirse bunlar geçerlidir.

| Neden (kayıtta ölçülen) | Çözüm |
|---|---|
| 20 Ara'da dönüş ve şerit hızlandırılmıştı, robot bu zeminde %30-50 fazla dönüyordu | Sayılar ilk hâle yakın (`YerindeDonus` 1,0, `DonusEnCok` 1,3, `SeritHiz` 0,24). `DonusTablosu.Izle` gerçek dönüşü kameradan ölçüp kazancı kendi ayarlar |
| Görüntü 0,5-1,6 sn takılınca robot son komutla dönmeyi sürdürüyordu | `KorSurus`: dönüş 0,2 sn'den sonra söner, 0,5 sn'de robot durur. Görüntü var ama işaret okunmuyorsa 0,7 sn'de durur, 1 sn'den sonra oyuncu yavaşça elle sürer |
| Pistin 42 cm yanından başlayınca dik dönüp geri dönüyordu | Uzaktayken daha ileriye bakar, yerinde dönüş hedefe yaklaşınca yavaşlar |
| Keşifteki yalpalama piste aynen geçmişti (en dar viraj 18 cm) | `PistCikarici` daha çok yumuşatır, içe giren çentikleri açar. Aynı kayıtta en dar viraj 29 cm |
| Görüntüde hale ve yağlı boya görünümü | Varsayılan kamera efektsiz (`KameraModu.Ham`), küre büyütmesi Catmull-Rom |
| Jiroskop açık geliyordu, bakış yana kayıp kalıyordu | Varsayılan kapalı, Ayarlar'da "Jiroskop: Açık / Kapalı". Gaza basılıyken bakış kendiliğinden öne döner |
| Kamera tribünün içine girince ekran kapanıyordu | İşaretin yapısı 55-70 cm'den yakında küçülüp kaybolur |
| Derinlik modeli APK'ya girmemişti | `StreamingAssets/midas_v21_small_256.tflite` git dışıdır (66 MB), yeni bir klasörde derlemeden önce elle kopyalanır |
| Telefonda çarpıştırıcı hatası | `HizliOyun/link.xml` |

Görüntü takılmasının nedeni kesin değil. Telefonun Wi-Fi uykusu ihtimaline karşı düşük gecikme kilidi eklendi (`Uygulama.WifiUyanik`). Unity'siz sınama: `denge.sh telefon` (42 cm yandan başlangıç, takılan görüntü, `build/denge/yol.csv` varsa gerçek keşif yolu). Çizgiden sapma ortalama 2-3 cm, en çok 10 cm.

## 25 Ara 2026 istekleri (PC sürümünde denendi, 25 Ara akşamı telefona yüklendi, telefonda deneme sonucu bekleniyor)

1. **Kamera videodaki kadar net:** `Arka.shader` "Doğal Net" modunda `arka.py`'nin iki kademeli netliği (sigma 1,6 ve 4 px, güç 1,0, `Ayarlar.ArkaNet`), iki halkada 16 örnekle. Güç videodakinden (0,55) yüksek, çünkü ham kare önce yumuşak büyütülüyor (`CiftMercek.shader`, Mitchell). Böylece kapı ve pencere kenarındaki merdiven tırtığı yarıya indi (0,44 → 0,31 ve 0,44 → 0,23 px). Yalnız parlaklıkta çalışır ve küçük farkları (sıkıştırma paraziti) dışarıda bırakır. Gerçek kayıtta robot dururken ölçülen: önceki hâline göre keskinlik 11,1 → 11,7, kareden kareye oynama 0,66 → 0,63. `Ham` aynen duruyor.
2. **Kement yerine voleybol topu:** `Kod/Yakala/Top.cs` yay, sekme ve yuvarlanma, kural `YakalaOyunu.At` ve `Isabet`. Yaratığa dokun ya da TOP AT (Boşluk, F, kolda A). Halka küçülüp altın olunca atılan mükemmel sayılır (×1,2). Halka en büyükken atılırsa çevik yaratıklar ve ejder yana kaçar. İri yaratıklar ve ejder iki isabet ister. Ekran sarsılmaz.
3. **Dublaj:** ElevenLabs sesiyle bitti (9. madde).
4. **Uzaklık sınırı yok (kullanıcı, 25 Ara):** "uygulamada niye sınır var ki? orda da koymasak?". Pist ve nesneler uzaklık yüzünden solmaz, yalnız duvar ya da eşya arkasında gizlenir (`Gorunurluk.cs`, kural `3-gorsel-ses-his.md` içinde). `_HizliUzak` ve `PistNesneleri.UzakSon` yalnız çekim modunda. **Ölçüldü (19 Ara turu, aynı koşuda eski kural ve yeni kural):** gerçek pistte 2 m ötesinde yanıp sönme 689 → 473, 4-6 m arasında açıktaki yolun çizilen kısmı %0 → %61 (oda haritası boş başlayınca. Robot odayı önceden gezmişken kuralın bir önceki hâlinde %97 ölçülmüştü). Bilerek duvarların 1 m arkasından geçirilen deneme pistinde duvar arkasında görünen kısım 0,6-2 m %81 → %31, 2-4 m %67 → %20, 4-6 m %2, 6 m ötesi %10. Yani duvar arkası tam kapanmıyor, kalan sızıntı çoğunlukla duvar dibinde ve oda henüz gezilmemişken. Telefonda ve canlı robotta denenmedi. Safari alanı da eski genişliğinde (2,3 m), top 4,2 m'ye kadar gider. **Ölçüldü (19 Ara turu, 4042 işaret ölçümü):** çizim 1920 genişlikte ortanca 1-4 px kayıyor, 2-4 m arasında da kötüleşmiyor, hareket ederken titreme 1 px'in altında (1 m'den yakında 2 px). İşaret en çok 0,8 sn kayboldu, dönünce düzeltme 2-4 cm. Uzaktaki yolun yanıp sönmesi derinliktendi, `Gorunurluk.cs` ile 793 → 207 değişime indi.
5. **360° birleşme yeri:** aynı kusur oyunda vardı (yandaki işaret iki tane görünüyordu). `Kod/Gorsel/MercekDikis.cs` her karede iki mercek arasındaki kaymayı ölçer (PC'de ~4 ms, çözücü iş parçacığında), `CiftMercek.shader` kapatır. `arka.py` ile farkı ortanca 0,1°.
6. **Düz pist (kullanıcı, 25 Ara):** "düz gittim, döndüm, onu algılayıp pisti tek çizgi yapıp dümdüz geri dönme". Keşifte gidilen yoldan geri dönülürse halka yerine tek çizgi pist kurulur, uçta robot olduğu yerde döner. Kural ve sayılar `2-pist-surus-hayalet.md`, kod `Kod/Pist/DuzPist.cs`, hızlı sınama `tools/hizli_oyun/denge/denge.sh duz`. Uçlardaki yuvarlak dönüş alanı, dönüşün hep sağa olması ve o an gidilmeyen yönün altınlarının gizlenmesi benim seçimim, kullanıcı oynayınca değişebilir.
7. **Hava halkası:** 21 Ara'da kullanıcı isteğiyle oyundan kalkmıştı, geriye kalan "Hava halkası!" repliği de silindi.
8. **Türkçe / İngilizce (kullanıcı, 25 Ara):** Ayarlar, GENEL içindeki Dil satırı (2 Oca'da ana ekrandan taşındı) yazıları ve spikeri birlikte değiştirir, seçim hatırlanır, açılışta Türkçedir. Çeviri `Kod/Arayuz/Dil.cs` içinde tek sözlüktür: **yeni bir Türkçe yazı ekleyince karşılığını oraya da ekle.** Eksik kalanı `gizli_dene.sh yaris hizli0english` günlüğe "cevrilmeyen" diye yazar.
   - **Menü düzeni (kullanıcı, 2 Oca):** ana ekranda BİRLİKTE OYNA, AYARLAR, GARAJ. Ayarlar dört sekme: GENEL, SÜRÜŞ, ROBOT, SIFIRLA (skorlar, oyuncular, pist, ayarlar ya da her şey, hepsi iki basışla). Çentikli telefon genişliği denemede `hizli0centik` ile görülür.
9. **Dublaj sesi seçildi (kullanıcı, 25 Ara):** ElevenLabs v4, "Adrian Vale" sesi, iki dilde 21'er replik. Kullanıcı sitede üretti, repliklere bölünüp `Varlik/Ses/dublaj/` içine kondu (İngilizcesi `en_` ile başlar). Ücretsiz planla üretildiyse ticari kullanılamaz ve kaynakta ElevenLabs yazılmalı.

### Dublaj sesi seçimi

**Bitti:** aşağıdakiler seçilene kadar denenenlerdir, hiçbiri oyunda değil. Eski Piper sesi de oyundan çıktı.

İlk örnekler (Ahenk, Supertonic erkek ve kadın, Freya) gönderildikten sonra kullanıcı "sesler çok kötü" dedi, elendiler. İkinci tur [Türkçe TTS Arena](https://huggingface.co/spaces/EmreAkgul/turkish-tts-arena) sıralamasının (dinleyici oyu, 25 Ara) başından seçildi. Seçim kullanıcıda, seçilene kadar oyunda eski Piper sesi durur.

| Model | Sıra | Lisans | Not |
|---|---|---|---|
| [Higgs TTS 3](https://huggingface.co/bosonai/higgs-tts-3-4b) | 1 | araştırma ve ticari olmayan | duygu etiketi var, örnek alınamadı (günlük ücretsiz kota doldu) |
| [FireRedTTS3](https://huggingface.co/FireRedTeam/FireRedTTS3) | 2 | Apache-2.0 | ses tarifle seçilir ("genç, heyecanlı erkek spor spikeri"), örnek gönderildi |
| [Kızagan](https://huggingface.co/AlicanKiraz0/Kizagan-TTS-v1.0) | 3 | Apache-2.0 | "Coşkulu ve enerjik" stili, örnek gönderildi |
| [Yazgı](https://huggingface.co/erkamk/yazgi-tts-1) | 5 | Apache-2.0 | PC'de çalışır, 8 ses, denenmedi (paket kurulumu izin istiyor) |

FireRed ve Kızagan 4 GB ekran kartına sığmaz, ikisine de oyundaki 22 replik Kaggle'da (özel iş) okutuldu ve Whisper ile denetlendi (25 Ara):

- **Kızagan (öneri): 22'de 22 doğru**, erkek sesi, perde replikten repliğe tutarlı. Dosyalar `build/ses_ornek/secilen/kizagan/` (git dışı), yerini aşağıdaki duygulu tur aldı.
- **Kullanıcı (25 Ara): "Kızagan iyi de hiç heyecan yok seste, repliğe duruma göre duygu olacak mı?"** Ses Kızagan, duygu eksikti. Nedeni: ilk seçimde perdeye en yakın (yani en düz) okuyuş alınmış ve hepsi aynı yüksekliğe getirilmişti. İkinci turda her replik kendi duygu yönergesiyle çok kez okutuldu, zayıf kalanlar en coşkulu iki kayda "devam" ettirilerek yeniden üretildi (asıl farkı bu yaptı). Whisper hepsini doğru okudu, kelimesi değişen tek replik "İnanılmaz! Yeni pist rekoru!". Seçim perde ve bağırma ölçüsüyle yapıldı, orta perde ~150 Hz yerine ~200-240 Hz. Dosyalar `build/ses_ornek/secilen/kizagan_duygu/`, betikler `build/ses_ornek/uretim/` (git dışı). **Kullanıcı dinleyip onaylayınca oyuna konur, oyunda hâlâ eski Piper sesi var.**
- **Kullanıcı (25 Ara): "daha coşkulu nasıl oluyor bi göstersene".** Üçüncü tur: bütün replikler (kapanış cümlesi dışında) en coşkulu kayıtlara devam ettirilerek 400 kez okutuldu, üç turun en ateşli doğru okuyuşları seçildi. 21 replik `build/ses_ornek/secilen/kizagan_coskulu/`, dinleme dosyası `build/ses_ornek/kizagan_coskulu.mp3`. Oyunda hâlâ eski Piper sesi, kullanıcı onaylayınca bu klasör konur.
- FireRed: tarifle üretince 22'de 0, kendi sesinden kopyalayınca en iyi 22'de 19 doğru. Türkçeyi yabancı aksanla okuyor.

Üretim betikleri `build/ses_ornek/uretim/`. Seçim kullanıcıda.

## Riskler ve cevapları

| Risk | Cevap | Nerede |
|---|---|---|
| Görüntü akıcı ama gerçek robotta yakın eşya hafif yüzer | Kaydırma zemin ve 2,5 m'lik duvar varsayar. Zemin tam oturur (hata 12,9 → 5,8), yakın eşyada ufak esneme kalır. Göze batarsa göz süresi 0,12 → 0,08 sn | 2. belge, 8. bölüm |
| Bakış burundan ayrılınca çarpışma freni yanlış yöne bakar | Bakış burundan en çok 35° ayrılır, burun yönü ayrıca yoklanır, ikisinden biri kapalıysa robot ilerlemez | 2. belge, 8. bölüm |
| Giderken dönüş gerçek robotta hiç iyi ölçülmedi (kayıtta 5 örnek) | Robotlu ilk iş dönüş ayarı. O zamana dek ölçülen değer varsayılan | 5. belge, 1. sıra |
| İşaret bir an kaybolup konum sıçrar | 40 cm'den küçük sıçrama 0,3 sn'de akar. Büyükse görüntü 0,2 sn kararıp yeni yerde açılır | 2. belge, 8. bölüm |
| Kural değişince eski hayalet haksız olur | Her koşuya `kural` sayısı yazılır, farklıysa o hayalet gösterilmez | 2. belge, 5. bölüm |
| İlk oynayan ne yapacağını bilemez | İki ipucu yeter: GAZ'a basılana kadar "BASILI TUT", ilk altın dizisinden önce "SAĞA SOLA KAYDIR" | 1. belge |
| Jüri günü robot ya da ağ çalışmaz | Aynı uygulama sanal robotla da yarışır, ekip menüsünden tek dokunuş | 4. belge, aşama 6 |

## Verilen küçük kararlar

- `AROBOT_SHOT_DIR` denemeleri ve kayıtla deneme `-batchmode` ile **penceresiz** de çalışır, görüntüleri yine kaydeder (`UygulamaDeneme.Cek`). Kullanıcı PC'deyken bu yol kullanılır: `bash tools/hizli_oyun/gizli_dene.sh yakala` ya da `gizli_dene.sh kayit <tur klasörü>`.
- Top halkası oranları (`HalkaMukemmel` 0,42, `HalkaKacis` 0,78) ve top hızı benim ilk ayarım, kullanıcı oynayınca değişebilir.
- Robot nesnesi sahnede **kapalı** durur. `RealRobotLink` açılır açılmaz robotu kendisi arıyor, bu yüzden nesneyi yalnız ekip menüsü açar (6. aşama).
- Modellerin kendi malzemesi içe aktarılmaz, `Varliklar.Kur` çalışırken hepsine `HizliOyun/Toon` verir.
- Yaratık dokuları arabalardan belirgin koyu. 4. aşamada yaratıklarda `_Renk` 1,4 ile başlanıp bakılacak.
- Görüntü 360° olduğu için bakış robotun burnundan bağımsızdır. Önce viraja biraz dönüyordu, 2b'den sonra hep pistin yönüne bakar (`Goz`).
- Sanal robotun konumu görüntülü denemede daha az gürültülüdür (0,15 kat), ölçümde tam gürültü kullanılır.
- `oyna.ps1 -mod pist -tek 0..3` dört deneme pistinden birini seçer.
- Yarış sayıları üç kez ölçümle değişti, geçerli olan 1. belgedeki tablodur.
- Klavye: W ya da yukarı ok gaz, Boşluk ya da Shift nitro, A ve D yön.
- Rakipler 2b'ye kadar yalnız yeni pozda ilerliyordu. `Goz` gelince her ekran karesinde akarlar, çünkü kamera da akar.
- `oyna.ps1 -mod yaris -tek iyi0` gibi: oyuncu tipi (gaz, orta, iyi) ve pist numarası. `-mod denge`: 36 hızlandırılmış yarış, `denge.csv`. Eski `pist` modu kalktı.
- `varlik_indir.py` 17 Ara akşamı yaratık paketinde takıldı (OpenGameArt yanıt vermedi). Varlıklar artık depoda, yeniden indirmek gerekmez.
- Gerçek robota bağlıyken her oturum kendiliğinden kaydedilir (`UygulamaKayit.cs`, kullanıcı istedi, 18 Ara). PC'de `veri_setleri/turlar/TARIH_hizli/`: robotun videosu, konum, ekran görüntüleri, gaz ve çubuk, istenen teker, pist, hatalar. `tekrar.ps1 -kayit` ile robotsuz yeniden oynatılır. Telefonda yalnız günlük. Bir saatte kapanır.
- Sanal pist ile gerçek pist ayrı dosyadadır, biri ötekini silmez.
- Oyuncunun hizasından geride kalan rakip saydamlaşıp kaybolur, ekranı kapatmaz.
- Mor araçta sürücü tavanda oturur, kasası kapalı.
- `oyna.ps1 -tek hizli` denemeyi 3 kat hızlı oynatır, `gece` gece temasıyla açar.
- Açılışta gerçek robot kendiliğinden aranır (kullanıcı, 18 Ara). Ekip menüsünden sanal robota geçilirse bu seçim saklanır. Robot hazır değilken ana ekranda ROBOT AYARI düğmesi çıkar.
- Ayarlar, "Robota bağlan", "Ev Wi-Fi'ı": robotun gördüğü ağlar, şifre, iki basışla bağlan, 5 GHz uyarısı. Robotun paneliyle Stillhouse'taki gibi konuşur.
- Menüler gamepad'le de kullanılır (kullanıcı, 18 Ara): yön tuşu ya da sol çubuk gezer, A basar, B geri, Select ile Start'a 1,5 sn basınca ekip menüsü. Ad boş bırakılırsa "Misafir N" olur. Wi-Fi şifresi yalnız klavyeyle yazılır. `oyna.ps1 -mod gamepad` sanal kolla dener.
- 0 numaralı işaret şart değil (kullanıcı, 18 Ara): yeni pist çizilirken robotun 3 m içinde ilk gördüğü düz işaret başlangıç olur. Pistle birlikte bu işaretin numarası kaydedilir, sonraki açılışlarda konum o işaretten başlar. Stillhouse'ta yine yalnız 0 numaralı işaret. Konum yokken (işaret aranırken) gaz ve çubukla yavaş elle sürülür. İşaret kaybolunca robot önce 1 sn durur.
- Başlangıcı oyuncu seçer (kullanıcı, 18 Ara): keşifte kapı robotun önünde onunla gezer, BURADAN BAŞLA ya da kolda A ile yerine oturur. İşaret kaybolunca konum kamera odometrisiyle sürer, 8 sn hiç işaret görülmezse pist gizlenir ve uyarı çıkar, sürüş durmaz.
- Ana ekranda `AYARLAR` düğmesi gerçek ve sanal robotta her zaman görünür (kullanıcı, 21 Ara), yoksa yeni pist çizilemiyor ve ayarlara girilemiyor.
- Oyun içinde üst ekranda sürekli duran `VR BAKIŞ` etiketi olmaz (kullanıcı, 20 Ara). Ayar menüsünden seçilir, yalnız kameradan uzaklaşınca `İLERİ DÖN` çıkar.
- 360° bakışta ve VR jiroskop modunda aşağı bakış kilitlidir (kullanıcı, 20 Ara). Yan ve arka açılarda ufuk koruması robot gövdesini gizler, hassasiyet ayarlardan seçilir.

## Çözülemeyenler

- Yer tutucu yakalama oyunu çok para dağıtıyor (bir turda 4345). Yeniden tasarımda ödül baştan ayarlanacak.
- Kötü sanal robotta iki yarış 150 sn sınırına takılıyor. Gerçek robotun hızı ölçülünce bakılacak.
