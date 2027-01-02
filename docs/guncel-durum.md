# Güncel durum (dizin)

Son güncelleme: 17 Aralık 2026.

Yeni bir oturum önce bunu okur. Neredeyiz, ne yaptık, ne araştırdık burada. Ayrıntı parça belgelerinde.

Etiketler (bütün belgelerde aynı): **karar** = verildi · **çalışıyor/deneniyor** = kodda var, değişebilir · **öneri** = araştırmadan (çoğu Gemini) geldi, karar değil · **açık** = seçilmedi · **bırakıldı**

## DEVİR: Claude'un kaldığı yer (17 Ara 2026)

Kullanıcı "Claude'un kaldığı yerden devam et" derse **bu bölüm** uygulanır.

**Sıradaki iş: [`docs/plan/0-once-oku.md`](plan/0-once-oku.md)'yi oku, plandaki kutuları baştan sona uygula.** Kullanıcının 16 Ara istekleri ve altı geliştirme kodda, konum motoru yeni işaret ölçeğiyle derlendi. Kalan: ekranda bakmak, ayarlamak, son derlemeler, belgeler. Tasarım kararları verildi, yeniden tartışılmaz.

**Nerede çalışılır:** dal `claude/antigravity-test-issues-c5a7e6`, klasör `ARobot/.claude/worktrees/antigravity-test-issues-c5a7e6`. Her anlamlı adımda commit + push, `main`'e asla. `scratch_realsense/`, `veri_setleri/` ve şifreler commit edilmez. Yeni bir worktree'de `opencv_world4110.dll` (git dışı, 65 MB) `unity/Assets/Plugins/x86_64` içine elle kopyalanır.

**Değişmez kurallar:** robot konumu motor komutundan tahmin edilmez. Robot yalnız kullanıcının o anki açık onayıyla hareket eder. Robot Wi-Fi'da hep 2,4 GHz. Bir şeye "oldu" demeden önce aynı kayıtta önce/sonra ölç. Kullanıcıyla Türkçe, kısa, jargonsuz konuş.

**Ölçüm ve deneme araçları:** robotsuz deneme `tools/oyun_deneme/README.md`. Konum: `tools/konum_olcum/` (`calistir.py` motoru kayıtta çalıştırır, `ham.py` + `altin.py` + `altin_puan.py` yere konan eşyanın ekranda kaç piksel kaydığını verir, `zemin_olcek.py` zemin ölçeğini ve kamera yüksekliğini denetler). İşaretlerin okunurluğu: `tools/isaret_uret/okunurluk.py`.

**Plan dışında açık kalanlar:**
- [ ] Gerçek robotla tur (14-16 Ara isteklerinin hepsi yalnız kayıtla ve simülasyonda denendi): sırası `plan/5-robotla-denenecekler.md`.
- [ ] Geliştirici modu (`revize-notlari.md` B4).
- [ ] Gerçek gamepad, telefonda ısı ve 30 fps ölçümü.

## Şu an (13 Ara 2026)

- **PC sürümüyle gerçek robotta ilk tur atıldı (14 Ara).** Çalışıyor ama kayma, süzülme ve ortama uyum sorunları var (yukarıdaki devir bölümü). Yeni konum motoru, yerden başlayan kapı/kule, silüet, net görüntü ve PC kaydı yalnız kayıtlarla denendi. Canlı robota bir kez bağlanıldı (robot dururken), çıkan siyah ekran hatası düzeltildi ve sahte robotla doğrulandı.
- **Gecikme (LED ile uçtan uca, robot dururken, aynı gün aynı ağ):** eski köprü 240 ms, yeni köprü 152-163 ms. Yeni köprü robotta yüklü. Daha önceki sayılar yalnız ağın gidip gelme süresiydi, uçtan uca ilk kez ölçüldü. Ölçüm aracı `tools/goruntu_gecikmesi_olc.py` (eski ağ ölçümü `tools/gecikme_olc.py`).
- **Siyah ekran (çözüldü):** robot, oyun açılışı bitmeden bulunursa saha kamerası gizliyken maskesi saklanıyor, tur simsiyah kalıyordu. Yalnız panel (port 80) cevap verince oluyordu.
- **Robotsuz deneme:** `tools/sahte_robot.py <kayıt klasörü>` kaydı canlı robot gibi yayınlar (`--dbm`, `--dalga`, `--bant`). Oyun `ARAKI_ROBOT=127.0.0.1 ARAKI_PANEL_PORT=8090 ARAKI_OTOTUR=1` ile açılır. Otomatik turda motor komutu hep sıfırdır.
- **Otomatik tur günlüğü (15 Ara):** her tur, telefonda da PC'de de, görüntüsüz olarak kendiliğinden kaydedilir (takılmalar, sinyal, gecikme, konum, pil, olaylar, hatalar). Son 40 tur saklanır. Telefon PC'ye bağlanınca `python tools/kayit_cek.py` kayıtları `veri_setleri/turlar` içine çeker ve özet yazar (telefonla henüz denenmedi, özet kısmı PC kaydıyla denendi).
- **Görüntü kaydı:** Ayarlar'daki "GÖRÜNTÜ KAYDI" açıkken PC + robot turunun videosu ve ekranı da kaydedilir. Telefonda görüntü kaydı yoktur. Oyunun kurallarını değiştirmez.
- **Android sürümü (14 Ara):** `native/araki_konum/derle_android.bat` ile OpenCV 4.11 statik `arm64-v8a` (`libaraki_konum.so`, 5 MB, 16 KB hizalı) derlendi ve `build/Stillhouse.apk` Samsung S21+'a yüklendi. `robot_paneli.py` (yalnız 2,4 GHz + güçlü erişim noktasına güvenli geçiş) robota yüklendi. Yeni Arduino yazılımı 13 Ara 18:31'de robotta derlenmiş, yüklendiği sesle doğrulanacak.

## İş üç parçaya bölündü

| Parça | Belge | Durum |
|---|---|---|
| 1. Konum ve harita (odometri, işaretler, kayma düzeltme, derinlik) | [`1-konum-harita.md`](1-konum-harita.md) | **Kararlar ve S21+ ölçümleri tamamlandı (5 Ara).** Sade mimari: Jetson (video+motor) + Telefon (15 fps ArUco, 1,87 ms CPU odometri, `MiDaS-V2` GPU 22 ms) |
| 2. AR'nin görüntüde sabit durması (kamera eşleme, kare-poz eşleme, gecikme, örtme) | [`2-ar-sabitlik.md`](2-ar-sabitlik.md) | **Kararlar, görsel kanıt ve Unity derinlik/örtme/fener/fren kodları hazır (10 Ara).** Sırada diğer parçalarla toplu Unity + S21+ testi |
| 3. Oyun (kurgu, karakterler, arayüz, asset, ses) | [`3-oyun.md`](3-oyun.md) | **Stillhouse Inc. Unity uygulaması çalışıyor (11 Ara).** Gerçek 3B ofis, 10 yaratık, 50 ses, akıllı Wi-Fi, canlı ArUco + ucuz görsel odometri + MiDaS derinlik bağlı. Tasarım revize listesi `revize-notlari.md` içinde. |

**Robotsuz Unity test tezgâhı (10 Ara, Windows PC, çalışıyor):** `Scenes/KayitTest.unity` `oda_15fps` kaydını canlı akış gibi oynatır. 10 yaratık (animasyonlu, yönlü sesli) ve tur aletleri kayıttaki zemine oturur, derinlikle örtme, fener/karanlık ve fren çalışır. Hazırlık: `tools/unity_aktar/modelleri_aktar.py` (GLB'ler, WebP → PNG) ve `kayit_aktar.py --on_isle tools/hareketli_nesne/cikti/on_isle.npz` (çıktı `veri_setleri/unity/oda_15fps`, git dışı). Sırada telefon köprüsü (ArUco, odometri, MiDaS telefonda) ve wikiden oynanabilir döngü.

**Kayıt testi telefonda (10 Ara, S21+, çalışıyor):** Sade sahne (2 yaratık yürüyüp durup eşyanın içine girerek kaybolur, 2 eşya, ekranın altında robot kapağı şeridi), yükleniyor ekranı, geliştirici kutuları (modelin o anki gerçek şeklinden), kamera uyumu (pozlama, renk, kumlanma, bulanıklık her karede görüntüden ölçülür). Ölçümler:
- Derinlik: Unity Inference Engine telefonda 290 ms, bırakıldı. LiteRT + GPU vekili, Java ile ortak bellek: **ekran 30 fps sabit, derinlik saniyede 14,5–15 (her kamera karesi), model 39–60 ms.** Model tek başına 22–24 ms. Unity aynı ekran kartında çizerken iş paylaşıldığı için 2 kat uzuyor (ekran 15 fps'te model yine 22–30 ms). İşlemci (3/4 çekirdek) ~180 ms, NNAPI 140–170 ms, GPU OpenGL 125 ms: hepsi daha kötü.
- Arka uç adb ile seçilebilir: `am start -n com.bitirme.kayittest/com.unity3d.player.UnityPlayerGameActivity --es derinlik gpu|gpu-tek|gpu-gl|cpu|nnapi --es fps 30`.
- Düzeltilen hatalar: kayıt gerçek hızdan yavaş oynuyordu, yürüme klibi yol hızına eşlenmemişti (ayak kayması), sis rengi doğrusal renk uzayında gri görünüyordu (uzakta gri perde), CreatePrimitive telefonda çarpışma modülü olmadığı için gölge ve kutuları yarım bırakıyordu.

Sıra: 1 → 2 → 3. Her alt adım ölçülebilir bir bitti ölçütüyle kapanır, sonra bir sonrakine geçilir. 1. parçanın doğruluk hedefi, 2. parçadaki ekran kayma toleransından çıkacak.

## Proje

360° kameralı küçük bir kara robotu ve telefonla ev içinde oynanan AR oyunu. Aynı zamanda Ar-Ge projesi: robotun yeri ek sensör olmadan yalnızca kameradan bulunuyor.

- Ekip: İsa Koçan (22011056), Bilal Efe Uysal (22011031). Danışman: Dr. Öğr. Üyesi Furkan Çakmak. YTÜ Bilgisayar Mühendisliği, BLM9000 Bitirme Çalışması, Ar-Ge türü.
- İlham: Mario Kart Live (kameralı araç + AR) ve Pokémon GO (gezip keşfetme). Yarış modu denendi, sıkıcı bulundu, bırakıldı.
- Raporlar İngilizce teslim edilir. Önce Türkçe yazılıp sonra çevrilir.

## Donanım (karar)

| Parça | Bilgi |
|---|---|
| Robot bilgisayarı | NVIDIA Jetson Nano 4 GB (Maxwell), JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2, 5 W modunda çalışıyor |
| Kamera | Ricoh Theta S, USB, çift balık gözü, 1280×720, 15 kare/sn. Mercek yerden 18,15 cm (13 Ara, zemin dokusunun hareketinden ölçüldü) |
| Mikrodenetleyici | Arduino Uno + Pololu Dual VNH5019. Sol M1 (yön 2/4, PWM 9), sağ M2 (yön 7/8, PWM 10). Pin 3 röle → LED (LOW = açık), pin 11 buzzer, pin 5 boş röle. RGB LED takılmadı, takılacak (yalnız süs ve ambiyans için) |
| Şasi | 4 tekerlekli kızaklı (skid-steer) sumo şasi, HN-GH12-2217Y motorlar (12 V, 50:1, 120 dev/dk). En çok ~0,45 m/sn, PWM 130'da ~0,47 m/sn ölçüldü |
| Pil | 4S LiPo 14,8 V 5200 mAh. 15 V altına inilmez |
| Telefon | Samsung S21+ (Exynos 2100, Mali-G78). iOS derlemesi Mac'te yapılabilir |
| Geliştirme | Windows PC ve Mac (yeni hattın ağır işleri şu an Mac'te, MPS GPU ile) |
| Karşılaştırma | Intel RealSense D435 (derinlik doğrulaması için, robotta kalıcı değil) |

Enkoder, IMU, LiDAR ve mesafe sensörü yok, büyük ihtimalle olmayacak (hoca IMU için elektriksel gürültü dedi). Raporlarda bu sensörlerden söz edilmez. Parçaların hepsini danışman sağladı.

## Veri setleri

- GitHub release `datasets-v1` (2 Ara 2026):
  - `oda_15fps_gt.tar.gz`: 1075 kare, 72,3 sn, ArUco M0-M2 (3,26 m) gerçek değer, telemetri. Ana kıyas verisi.
  - `oda_15fps_5_otonom.tar.gz`: 1761 kare, 118,2 sn, otonom keşif sürüşü.
  - `realsense_d435_kalibrasyon.tar.gz`: Theta S + RealSense eş zamanlı kareler, 7 duraklı test.
- Bu PC'de açılmış kopyası: `ARobot/veri_setleri/datasets-v1/` (git'te değil).
- Kasım kayıtları: `ARobot/kayitlar*` klasörleri (git'te değil).


## Açık genel kararlar

- Hat nerede çalışacak: **Karar verildi (5 Ara)** — Jetson (yalnızca video+motor+hafif ArUco) + Telefon/PC Unity (ucuz görsel odometri + durgun kilit + `MiDaS-V2` LiteRT GPU 22 ms + 3B AR). Detay: `1-konum-harita.md`.
- Oyunun teması ve adı: **Kesinleşti** — **Stillhouse Inc.** (Tespit ve Muhafaza).
- Büyük arayüz ve oynanış revizeleri (3B robotlu Market, özel para simgesi, Defter/Kitap/Belge yenilemesi, envanter çubuğu, en son İngilizce dil seçeneği): [`revize-notlari.md`](revize-notlari.md).
- `claude/arobot-game-phase-3-4be124` dalının onay sonrası `main`'e birleştirilmesi.

## Rapor

Ara Rapor 1 teslim edildi. Ara Rapor 2 bitti (3 Ara), teslim 4 Ara Cuma. Hocanın notları, fizibilite bilgileri ve kaynaklar: [`rapor-notlari.md`](rapor-notlari.md).

## Bitirme videosu ve posteri

Video İngilizce, seslendirmeli ve altyazılı, 2 dk 22 sn (sınır 2–3 dk). Kararlar (25 Ara): bütün görüntüler tek kayıttan (19 Ara Mini Pist turu), Stillhouse yok, kamera görüntüsü filtresiz ve ham kareden, tek bakışta anlaşılır sade ekranlar. Yarış sahnesi aynı sürüş kaydından oyunun son sürümüyle yeniden çizildi, ekranda böyle yazıyor. Sayılar final rapordan alınır. Derinlik "açık zemini bulup oyunu oraya çizmek için" diye anlatılır, engele çarpmama denmez. Canlı görünüşte taslak 2 esas: sert 2 m çizim sınırı yok, oyun gidebildiği kadar çizilir, etrafa bakış pistin öbür tarafına (sağa), balonlar kalır, işaretsiz kalma süresi ve derinliğin sınırı anlatılmaz. Gecikme (160 ms) ve gizleme (273/273) sayıları çıkarıldı, sonuçlar 4,6 cm konum hatası, 0,8° yön hatası (ikisi de rapordaki ortanca) ve tek kamera. Açık zemin videoda modelin ayırabildiği yere (duvar dibine) kadar gösterilir, uygulamanın haritası ise 2,5 m ile sınırlıdır. Uzak nesnelerin yanında durmasının nedeni konum kaydındaki kısa yön hatalarıydı (50,6. saniyede yaklaşık 2,5°): `uzak.py` uzak ve bulanık işaretleri bulur, `oturt.py` yolu bunlarla düzeltir (3,5–7 m arasında yanal kayma p90 17,2 → 6,5 cm). Düzeltme süzgeçten sonra uygulanır (yön oynaması p90 0,16 → 0,11°), arka plan da işaretlerin çevrelediği gerçek oda sınırıyla açılır (kareden kareye sıçrama altı anın ortalamasında 2,5 → 1,6 piksel, `arka.py` `ODA`). Bunlar yalnız videoda, kayıt üzerinde sonradan yapıldı, canlı uygulamada yok.

`tools/bitirme_videosu/`: metin `metin.py`, seslendirme `seslendir.py`, oyunu çizme `oyunu_ciz.sh`, sahneler `film.py`, ses ve birleştirme `ses_kur.py`, zemin haritası `zemin.py`, yol düzeltme `uzak.py` ve `oturt.py` (düzeltilmiş yol üzerinde yeniden çalıştırılmaz). Poster `poster_gorsel.py`, sonra `poster.py` (A1 dikey PPTX, QR için `--link`, teknoloji simgeleri `simge.py`), PDF için `pdf_yap.ps1`. Oda göründüğü için video, poster ve kareler depoya konmaz.

25 Ara akşam: video onaylandı (taslak 5). Poster fotoğrafı 77,4. saniyeden: pist düz ve iki yana eşit, robot dönmüyor. Çizgi çapraz ve arabanın hemen solundan geçer, kaktüslü araba bütün görünür. Netlik için ardışık 9 gerçek kare hizalanıp ortalanır (`poster_gorsel.py` `yigin`), kalan yumuşaklık 360° kameranın çözünürlüğüdür. Teknoloji satırı başlıksız logolar, yalnız yazılım: Unity, C#, C++, Python, OpenCV (yöntemler "How it works" bölümünde). Teslim dosyaları ana proje klasöründe `teslim/` içinde, oda göründüğü için depoya girmez (`.git/info/exclude`). Masaüstünde yalnız YouTube için `Bitirme Videosu.mp4` durur.

Video: https://youtu.be/iczUhHMYPIM (herkese açık, posterdeki QR buraya gider, kod son posterden okutularak doğrulandı). Rapor (26 Ara): zorunlu bölümler, atıflar, tablo ve şekiller tam. 24 Aralık tarihli PDF üzerinde iki düzeltme yapıldı: eklere video linki ve QR, sayfa 18'de "Stillhouse shows no creatures beyond 2 m". LaTeX kaynağı Bilal'de, orada yok. Yüklenecekler `teslim/` içinde: Turnitin'e `FÇ_Bitirme_22011031_22011056.pdf`, Google Form'a aynı adlı zip (Rapor.pdf ve Poster.pdf). Rapor 26 Ara 16.57'de İsa'nın hesabından Turnitin'e yüklendi, benzerlik %2. Classroom'daki 26 Ara 21.00 listesinde (yapay zekâ, intihal, başlık) adımız yok, yani şartlar sağlandı. Danışman onayladı, Google Form 26 Ara 21.50'de gönderildi ("Yanıtınız kaydedildi"). Teslim bitti. Açık: sınav programı ve poster baskı boyutu Classroom'da duyurulacak, poster bastırılacak. Poster için üç farklı düzen denendi (26 Ara, `teslim/eski taslaklar/poster seçenekleri/`: gezegen, pist, katmanlar), kullanıcı beğenmedi, hocanın onayladığı ilk poster kaldı. Kod: `tools/bitirme_videosu/posterler.py`, `gezegen/`, `poster_pist.py`, `poster_yigin.py`, `poster_katman.py`. Dikey (reels) sürüm (30 Ara, danışman istedi): `teslim/Bitirme Videosu Dikey.mp4`, 1080×1920, 61 sn. İlk 46 saniyelik kurgu fazla hızlı ve özet gibi bulundu: anlatım konuşur gibi tam cümlelerle yeniden yazıldı, konum hatası sayısı çıkarıldı, açık zemin odaya sabit ızgara olarak gösteriliyor. Son hâlinde derinlikten künyeye kadar tek kesintisiz çekim (geri sayım, yarış, tam tur etrafa bakış) ve baştan sona tek müzik var, ayrı 360 kamera sahnesi çıkarıldı. 30 Ara akşam: görünüş Mini Pist'in 28 Ara sürümüyle (`claude/frosty-hofstadter-16dcd7`, 1bcbb7d) yenilendi: çim, viraj tabelaları, üstü açık arabalar, rampa. Çekim için gereken küçük kod farkı `tools/bitirme_videosu/yama/yeni_oyun_cekim.patch` (o dala işlenmedi). Çim, `zemin_dikey.py` ile derinlikten çıkarılan açık zemine ekilir. Etrafa bakış 80 derecede döner, 95'ten sonra robotun anteni görünüyor. Sonraki sürüm (63 sn): arabanın titremesi giderildi (yeri artık robotun ham yönünden değil, süzülmüş pist yolundan gelir), burnu gerçek gidiş yönüne oturtuldu, sonda oda anlatılmadan gece şehrine döner (kullanıcı: tek farklı harita yeter, anlatılmasın). Kullanıcı bu hâli kabul etti, YouTube Shorts ve hocaya gönderim kullanıcıda. Hoca (30 Ara) daha uzun olmasını ve robotun ayrıntılı görünmesini istedi. Kullanıcı kararı: kısa video mantığı ve malzeme listesi yok, **dikey sürüm yatay videonun birebir dikeyidir** (`film_tam.py`, 2 dk 22 sn, aynı anlatım ve sahneler). Kullanıcının sonraki istekleri: konum hatası üstten de gösterilir (pist robotun altından kayar), ikinci turda gece şehri ve helikopter gelir, kapanışta başlıktaki aynı an oyunlu hâliyle döner. **Kullanıcı bu sürümü kabul etti (30 Ara).** Robotun dışarıdan çekilmiş görüntüsü yok, eldeki bütün görüntüler kendi kamerasından. Kırpma değil, oyun ve kamera dikey olarak yeniden çizildi. Kod: `tools/bitirme_videosu/{metin,plan,film,ses}_dikey.py`, oyun katmanı `AROBOT_SHOT_BOYUT=dikey` ile çizilir.

**Stillhouse videosu (2 Oca 2027, yatay beğenilmedi, yeni tur bekliyor):** İlk yatay video (27 Aralık turunun ham görüntüden yeniden çizimi) çok titriyor. Nedeni ölçüldü: her an için en yakın ham kare iki ayrı sürüşten toplanıyor, görüntü ileri geri zıplıyor, karelerin konumu da art arda karelerde bile oynuyor. Kareler arası hız sıçraması burada ortalama 4-8 piksel, beğenilen bitirme videosunda 2. Bu yöntemle devam edilmeyecek.
Kullanıcı bir tur daha oynayacak. Tur `Stillhouse_Kayitli_Tur.bat` ile açılan ayrı sürümde oynanır (`build/Stillhouse_Kayit`, asıl oyunla aynı ilerlemeyi kullanır, İngilizce açılır). Ekran kaydı gerekmez: her tur `veri_setleri/turlar/<tarih>/` içine robotun ham görüntüsünü (`video.h264`), ekranı (`ekran.mkv`), sesi (`ses.f32`), robotla yaratığın kare kare yerini (`sahne.csv`) ve olayları yazar. Robotsuz denendi, gerçek robotla henüz denenmedi. Eki `tools/stillhouse_videosu/yama/tur_videosu.patch`.
**Dikkat:** canlı ekran da takılıyor (robottan 15 kare/sn düzensiz geliyor, sıçrama ortalama 7-15 piksel). Video `ekran.mkv`'den değil, ham görüntünün tek sürüşünden bitirme videosundaki çiziciyle (`tools/bitirme_videosu/arka.py`, `yol.py`) 30 kare/sn üretilip oyunun çekim kipinde oynatılacak. Kurgu, anlatım ve çekim araçları hazır (`tools/stillhouse_videosu/`). Yatay beğenilirse dikeyi yapılacak.
**Kullanıcı kararı (2 Oca):** robotu açınca haber verecek, çeşit olsun diye bir iki tur oynayacak. Anlatım metni baştan yazılacak, önceki videoların cümleleri aynen kullanılmayacak (`metin.py` yenilenecek).

Asıl oyunda duran çeviri kusurları: İngilizce defterde onaylı kanıtlar Türkçe kalıyor (Madde, Isı, Işık), menüdeki KAPAT "SHUT DOWN" diye çevriliyor ("CLOSE" olmalı).

## Dallar

| Dal | İçerik |
|---|---|
| `feat/derinlik-xfeat-mimari` | ana çalışma dalı: yeni hat, belgeler, Ara Rapor 2 (3 Ara'da birleştirildi) |
| `main` | sürüş, Unity uygulaması, Ara Rapor 1 |
| `danisman-sunumu` | `tools/sunum`: 30 Kas kaydından sunum videoları ve sayfası |
| `claude/ara-rapor-2-prep-47c41b` | Ara Rapor 2 (feat'e birleştirildi) |
| `claude/stella-vslam-dense-mapping-5eff80` | telefonla tarama, XFeat TensorRT araçları (bırakılan yol) |
| `claude/robot-mapping-localization-baf203` | stella_vslam (bırakılan yol) |
| `claude/jetson-screen-wireless-7211df` | Jetson ekranı düzeltmesi |

## Belge haritası

| Belge | Ne |
|---|---|
| `guncel-durum.md` | bu dizin |
| `1-konum-harita.md`, `2-ar-sabitlik.md`, `3-oyun.md` | parça belgeleri, güncel |
| `revize-notlari.md` | kullanıcı geri bildirimleri ve tasarım yapılacaklar listesi |
| `rapor-notlari.md` | rapor notları, fizibilite, kaynaklar |
| `robot-nasil-calisir.md`, `robot-teknik-notlar.md`, `olasi-sorunlar.md` | robot donanımı ve sürüş |

3 Ara 2026'da silinenler git geçmişinde: `proje-durumu.md`, `robot-yapilacaklar.md`, `architecture.md`, `roadmap.md`, `oyun-kurgusu.md` (`git show 58eac6a:docs/<ad>`).

## Hızlı oyun (ayrı uygulama)

18 Ara 2026: yarış baştan sona oynanıyor (keşif turu, pist, altın, nitro, iki rakip, önceki oyuncuların hayaleti, skor, garaj, ekip menüsü, gösteri ekranı). Titreme çözüldü. 15 Ara'nın gerçek robot kaydında pist halıya oturdu. Canlı robotta henüz denenmedi. Gerçek robota bağlanınca oturum PC'ye kendiliğinden kaydedilir. Yüksek eforda yeniden tasarlanacaklar: yakalama oyunu (pistsiz, ayrı konsept), işaretlerin üstünü kapatan canlı nesneler, keşif turunun görünüşü, daha etkileşimli bir dünya. İş emri [`hizli-oyun/0-once-oku.md`](hizli-oyun/0-once-oku.md), dal `claude/game-racing-pokemon-mode-037cd8`.
