# Hızlı oyun uygulaması: iş emri (önce bunu oku)

17 Ara 2026'da yazıldı. Jüriye, misafire oynatılacak **ayrı bir uygulama**: 2-3 dakikalık iki oyun, hikâye yok, öğrenme yok. Stillhouse'tan bağımsızdır, ona dokunmaz, ondan karar devralmaz. Çalışma adı **Mini Pist** (öneri, tek sabit, kullanıcı değiştirebilir).

Düşünme işi bitti. Burada yazanları sırayla uygula, tasarımı yeniden tartışma, yeni özellik ekleme.

| Dosya | İçinde ne var |
|---|---|
| [`1-tasarim.md`](1-tasarim.md) | İki oyunun kuralları, ekran akışı, bütün oyun sayıları |
| [`2-pist-surus-hayalet.md`](2-pist-surus-hayalet.md) | Pist çıkarma, sürüş yardımı, hayalet, rakip, dosya biçimleri, ölçülen sonuçlar |
| [`3-gorsel-ses-his.md`](3-gorsel-ses-his.md) | Renk, gölgelendirici, efekt ve ses tablosu, ekran yerleşimi |
| [`4-yapim-adimlari.md`](4-yapim-adimlari.md) | Dosya listesi, aşamalar, her aşamanın bitti sayılma ölçüsü. **İş sırası burada** |
| [`5-robotla-denenecekler.md`](5-robotla-denenecekler.md) | Yalnız kullanıcı robot başındayken |
| [`6-kaynaklar.md`](6-kaynaklar.md) | Modeller, sesler, repolar, skill'ler, lisanslar, araştırma bulguları |

Hazır araçlar: `tools/hizli_oyun/pist_dene.py` (pist ve sürüş kurallarının çalışan örneği, C# bunun aynısı olacak), `tools/hizli_oyun/varlik_indir.py` (bütün modeller, sesler, yazı tipi), `tools/hizli_oyun/onizleme/` (hedef görünüm sayfası, sunucu adı `hizli-onizleme`).

## Karar durumu

| Konu | Durum |
|---|---|
| Ayrı uygulama, hikâyesiz, en çok 2-3 dk, yarış + yaratık yakalama, isimli hayalet, altın, süre, para, kozmetik | **karar** (kullanıcı) |
| Pist işaretler okutulurken otomatik oluşsun | **karar** (kullanıcı) |
| **Keşif turu:** pist yokken ilk kişi Başlat'a basar, kapı gelir, 3-2-1, odada bir tur sürer, pist arkasında oluşur. Aynı kişi hemen ardından yarışır, hayaleti **o yarıştan** kaydedilir. Sonraki herkes doğrudan yarışır | **karar** (kullanıcı, 17 Ara) |
| Aynı Unity projesi içinde ayrı klasör ve ayrı paket | öneri, plan buna göre |
| Robot yolu kendisi izler, oyuncu gaz, nitro ve şerit kullanır | öneri, plan buna göre. Hocanın zorlanmasına cevap bu |
| Görsel yön "Oyuncak pist", ikinci tema "Gece pisti" | **karar** (kullanıcı, 17 Ara): varsayılan Oyuncak pist. Gece pisti ekip menüsünde ikinci tema, öneri |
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
- **GAZ bırakılınca robot durur.** Hiçbir ekran, geri sayım, bitiş ya da menü robotu kendi başına yürütmez.
- Telefona yüklemeden önce haber ver.
- Depo herkese açık. Oda görünen görüntü commit edilmez (`build/` ve `onizleme/kare/` git dışı), kullanıcıya `SendUserFile` ile gider. `veri_setleri/`, `scratch_realsense/`, şifreler commit edilmez.
- `unity/Assets/_Project/` altındaki dosyalar **değiştirilmez**, yalnız kullanılır. Orada gerçek bir hata bulursan düzeltme, "Verilen küçük kararlar"a yaz ve kullanıcıya söyle.
- Çıplak `git stash` yok. Yalnız kendi başlattığın programı kapat.

## Çalışma yeri ve komutlar

Klasör `C:/Users/PC/Desktop/ARobot/.claude/worktrees/game-racing-pokemon-mode-037cd8`. Her komuta buraya mutlak `cd` ile başla. Kod `unity/Assets/HizliOyun/` altında (aşağıda `H/`).

| İş | Komut | Süre |
|---|---|---|
| Varlıkları indir | `python tools/hizli_oyun/varlik_indir.py unity/Assets/HizliOyun/Varlik` | 1-2 dk, ~30 MB |
| Pist ve sürüş kuralını sına | `PYTHONIOENCODING=utf8 python tools/hizli_oyun/pist_dene.py build/pist.png` | 5 sn |
| C# hatası var mı | `bash tools/hizli_oyun/kontrol.sh` (0. aşamada yazılır) | 10 sn |
| Deneme derlemesi | `bash tools/hizli_oyun/derle.sh windows` (0. aşamada yazılır) | 2 dk, ilki 10-25 dk |
| Robotsuz deneme ve görüntü | `pwsh -NoProfile -File tools/oyun_deneme/oyna.ps1 -oyun build/HizliOyun/HizliOyun.exe -mod yaris -cikti C:/Users/PC/Desktop/ARobot/.claude/worktrees/game-racing-pokemon-mode-037cd8/build/deneme_cikti/hizli_yaris -sure 240` | mod kadar. Çıktı klasörü tam adres olmalı, yoksa görüntü kaydolmaz |
| Görüntüleri tek resme diz | `python tools/oyun_deneme/kolaj.py <klasör> <çıktı.png> <en> <sütun> ad1 ad2` | |
| Android | `bash tools/hizli_oyun/derle.sh android` | 5-10 dk |

## Bilinen tuzaklar

- **Disk: C'de 17 Ara'da 15 GB boş vardı.** Bu klasörde Unity ilk kez açılacak, `Library` ilk açılışta 3-4 GB, Windows ve Android derlemeleriyle zamanla 15 GB'ye kadar çıkar (öteki iki ağaçta ölçülen 14,8 ve 16 GB, çoğu `Library/Bee`). 8 GB altına düşerse dur ve kullanıcıya söyle, kendin bir şey silme.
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
- **Hız çok yavaş geldi (yapıldı):** normal hız 0,36, altınla 0,42, nitro 0,44 m/sn. **Sınır fiziksel:** robot dönerken dış teker sınıra dayanır, hız en çok ~0,30 m/sn olur. Bu yüzden nitro yalnız düz yolda kazandırır. Gerisi his: 10 cm'lik sık kenar taşları, gazda hafif hız çizgisi, titreyen gövde.
- **Denge (36 hızlandırılmış yarış, 17 Ara gece):** yalnız GAZ 2. ya da 3., iyi oynayan 12 yarışın 7'sinde 1., 5'inde 2. Süre 84-150 sn. **Bilinen zayıflık:** temiz süren ile yalnız GAZ'a basanın süresi hâlâ birbirine yakın, çünkü sağa sola gitmek de yavaşlatıyor. Hayalet aşamasında gerçek oyuncularla bakılacak. Ekrandaki sanal robot bilerek en kötü dönen tiptir, orta tipte yarış ~30 sn kısa.
- Pist açık zemine çizilecekse eşyanın arkasında gizleme şart değil.
- Yedi gerçek kayıtta ölçülen: ileri hız en çok 0,45-0,46 m/sn, giderken dönüş ortanca 7-19, en çok 15-43 derece/sn, yerinde dönüş ortanca 22-42, en çok 67-80 derece/sn. Hiçbirinde yarış pisti gibi temiz bir tur yok, yani kayıt yalnız "pist yere oturuyor mu" sorusuna yarar.

## Verilen küçük kararlar

- Robot nesnesi sahnede **kapalı** durur. `RealRobotLink` açılır açılmaz robotu kendisi arıyor, bu yüzden nesneyi yalnız ekip menüsü açar (6. aşama).
- Modellerin kendi malzemesi içe aktarılmaz, `Varliklar.Kur` çalışırken hepsine `HizliOyun/Toon` verir.
- Yaratık dokuları arabalardan belirgin koyu. 4. aşamada yaratıklarda `_Renk` 1,4 ile başlanıp bakılacak.
- Viraja bakış 4. aşamadan 1. aşamaya alındı, çünkü araba keskin virajda ekrandan çıkıyordu. Ayrıca görüntü arabayı hep ortadan en çok 24° uzakta tutar (`ArabaKadraj`). Gerçek robotta da aynı kural geçerli olacak, görüntü 360° olduğu için mümkün.
- Sanal robotun konumu görüntülü denemede daha az gürültülüdür (0,15 kat), ölçümde tam gürültü kullanılır.
- `oyna.ps1 -mod pist -tek 0..3` dört deneme pistinden birini seçer.
- **Yarış sayıları ölçümle değişti (aşama 2).** İlk sayılarla iyi oynayan, yalnız GAZ'a basanla aynı sürede bitiriyordu, hayalet yarışı anlamsız olurdu. Normal hız 0,33 → 0,30, robotun yana kayması %45 → %20, çarpma cezası %45 → %15 hız. Artık iyi oynayan 3-9 sn hızlı. 2. belgenin 7. bölümündeki tur tablosu eski hızladır (0,33).
- Klavye: W ya da yukarı ok gaz, Boşluk ya da Shift nitro, A ve D yön.
- Rakipler ekranda yalnız yeni pozda ilerler, kamera ile birlikte oynar, yoksa titrer.
- Araba görüntü ortasından en çok 17° uzakta tutulur (24 idi), NİTRO düğmesinin altına girmesin.
- `oyna.ps1 -mod yaris -tek iyi0` gibi: oyuncu tipi (gaz, orta, iyi) ve pist numarası. `-mod denge`: 36 hızlandırılmış yarış, `denge.csv`. Eski `pist` modu kalktı.
- `varlik_indir.py` 17 Ara akşamı yaratık paketinde takıldı (OpenGameArt yanıt vermedi). Varlıklar artık depoda, yeniden indirmek gerekmez.

## Çözülemeyenler

(uygularken buraya yaz)
