# Güncel durum (dizin)

Son güncelleme: 16 Aralık 2026.

Yeni bir oturum önce bunu okur. Neredeyiz, ne yaptık, ne araştırdık burada. Ayrıntı parça belgelerinde.

Etiketler (bütün belgelerde aynı): **karar** = verildi · **çalışıyor/deneniyor** = kodda var, değişebilir · **öneri** = araştırmadan (çoğu Gemini) geldi, karar değil · **açık** = seçilmedi · **bırakıldı**

## DEVİR: Claude'un kaldığı yer (15 Ara 2026)

Kullanıcı "Claude'un kaldığı yerden devam et" derse **bu bölüm** uygulanır. Biten adım işaretlenir, hepsi bitince bölüm silinir.

**Nerede çalışılır:** en yeni iş (15 Ara istekleri) dal `claude/antigravity-test-issues-c5a7e6`, klasör `ARobot/.claude/worktrees/antigravity-test-issues-c5a7e6`. Bu dal `claude/arobot-game-phase-3-4be124` dalının `1c0d801` sürümünün devamıdır, oraya birleştirilmedi. Her anlamlı adımda commit + push, `main`'e asla. `scratch_realsense/`, `veri_setleri/` ve şifreler commit edilmez.

**Önce oku:** `CLAUDE.md`, bu belge, `revize-notlari.md` B4 ve B5 (kullanıcının bütün istekleri ve bulunan nedenler), `1-konum-harita.md`, `2-ar-sabitlik.md` 2.6, `oyun-kararlar.md`.

**Değişmez kurallar:** robot konumu motor komutundan tahmin edilmez. Robot yalnız kullanıcının o anki açık onayıyla hareket eder. Robot Wi-Fi'da hep 2,4 GHz. Bir şeye "oldu" demeden önce aynı kayıtta önce/sonra ölç. Kullanıcıyla Türkçe, kısa, jargonsuz konuş.

**Test verisi:** `veri_setleri/turlar/2026-12-14_13-55-56` (13,5 dk gerçek tur). Robot gerekmez: `python tools/sahte_robot.py <kayıt klasörü>` kaydı canlı robot gibi yayınlar, oyun `ARAKI_ROBOT=127.0.0.1 ARAKI_PANEL_PORT=8090 ARAKI_OTOTUR=1 ARAKI_KAYIT_YERI=<klasör>` ile açılır. Ek değişkenler: `AROBOT_OLUMSUZ=1` (tekrarda hasar ve pil bitmesi yok), `AROBOT_FAR=0` (far kapalı), `AROBOT_SEVIYE`. Yaratık denemesi (robotsuz, kayıtsız): `AROBOT_SHOT_DIR=<klasör> AROBOT_SHOT_MOD=yaratik`, 10 türün kovalama, vuruş, kaçınma ve yanlış alet sonucunu `yaratik.txt` dosyasına yazar.

**Derleme:** konum motoru `native/araki_konum/derle_windows.bat`. Oyun: `Unity.exe -batchmode -quit -projectPath unity -executeMethod ARaki.EditorTools.StillhouseSahneKurucu.Windows -logFile <dosya>` (Unity 6000.3.26f1), çıktı `build/Stillhouse/Stillhouse.exe`. Derlerken oyun kapalı olmalı. Yeni bir worktree'de `opencv_world4110.dll` (git dışı, 65 MB) `unity/Assets/Plugins/x86_64` içine elle kopyalanmalı, yoksa oyun açılır ama işaretleri okumaz ve robot hep Kapı'da görünür.

**Konum ölçümü (önce/sonra):**
1. `python tools/konum_olcum/ham.py <kayıt> ham.npz` (işaretlerin görüntüdeki yeri)
2. `python tools/konum_olcum/calistir.py unity/Assets/Plugins/x86_64 <kayıt> sonuc.npz` (motoru çalıştırır)
3. `python tools/konum_olcum/altin.py ham.npz sonuc.npz altin.npz` (kulelerin gerçek yeri)
4. `python tools/konum_olcum/altin_puan.py altin.npz eski.npz yeni.npz` (yere konan nesne ve kule ekranda kaç piksel kayıyor)

**Adımlar (sırayla):**
- [x] Nedenler ölçüldü: mercek formülü ortada %5 yanlış, kule erken ve yanlış yönle haritaya giriyor, dururken motor kendinden fazla emin oluyor.
- [x] **1. Konum motoru** (`araki_konum.cpp`, `araki_konum.dll` + Android `libaraki_konum.so` derlendi ve ölçüldü). 14 Ara turunda eski (`223399d^`) → v6: kule ekranda medyan 31,8 → 8,2 px (p95 116,8 → 102,7 px), yere konan eşya 38,0 → 17,8 px (p90 132,7 → 82,1 px), robot yer hatası 15,3 → 6,3 cm, yön hatası 2,51° → 1,04°. 16:39 halı turunda ileri-geri baş sallama titremesi ufuk eğim takibi (`egim_bul`) + yüksek geçiren sarsıntı dengelemesiyle giderildi: yer eşyası dikey titremesi medyan -%50 (1,05 → 0,53 px), maks -%63 (7,36 → 2,73 px), düz sürüş dikey hata p95 -%58 (18,9 → 7,9 px). ZUPT eşiği 6→2,2 mm, `RobotVideo.cs` tek paketlik kare atlaması kaldırıldı. Yapay ±2,5–3° eğim bozma testinde ±0,01° doğruluğa dönüyor.
- [x] **2. Yeni merceği her yere işle:** `ARakiDualFisheye.shader`, `Robot360.mat`, `RobotCameraMount.cs`, `teta_geometri.py`, `surus.html` (`a802d8b`).
- [x] **3. Kule ve Kapı çizimi:** `KuleGorseli` yalnız işareti yakın zamanda görülüp yeri kesinleşince çizer, `ARakiDuvarYama` kaldırıldı (`a802d8b`).
- [x] **4. Yere oturma ve ortama uyum:** yapay far azaltıldı, ışık/renk uyumu ve robot/kanca kararması eklendi, tuz sıkı tepecik (1-A) oldu, AR gerçekçilik dengeli netlik (2-C) ve sıkı taban gölgesine ayarlandı.
- [x] **5. Oynanış:** yere eşya koyma açık yer arar (`AcikYerBul`), Kapı yanında saklanma, gerçek rastgele yaratık kulesi, seçili yuvaya tekrar dokununca boş kanca, 2 m / görüş tabanlı sinyal gücü, Defterde Fotoğraflar sekmesi (3-B, temiz kameradan çekim), telefon ergonomisi ve 5 ayrı Android titreşim deseni eklendi.
- [x] **6. Kare hızı:** 14 Ara kaydı incelendi. Tüm 0,25–0,9 sn duraklamalar ve t=630 sn'deki 7,56 sn kopma ağ/Wi-Fi kaynaklı (paket gelişi `kareler.csv`'de durmuş, `kare_id` 112 kare atlamış, `dbm` -73 ve `rtt` 281 ms görmüş). Unity ana döngüsü (`durum.csv`) tüm 13,5 dk boyunca hiç takılmamış (en uzun aralık 104,8 ms). `RobotVideo.cs` kopma algılama (5→3 sn) ve yeniden bağlanma beklemesi (1→0,3 sn) kısaltıldı, `MidasDerinlik.cs` kare başı dizi ayırması kaldırıldı. Tekrar oynatmada yaratık görünürken (`yar=1`, 230 örnek) `kareMs` medyan 7 ms, p95 14 ms, maks 28 ms (sıfır düşüş, 14,9 fps sabit).
- [x] **7.** `sahte_robot.py` H.264 + sabit 15 fps (`--duz`, `--hiz`, `--cik`) eklendi, Windows `Stillhouse.exe` derlendi, 14 Ara turunun ilk 5 dk'sı 15 fps canlı tekrar oynatıldı (5 kule kilitlendi, `poz_sicrama` 1 → 0, `koy` %100, `yar=1` takılmasız, önce/sonra yan yana video üretildi). Sıradaki: robotla yeni tur.
- [x] **8.** Robot güçlü 2,4 GHz Wi-Fi noktasına kendisi geçsin (`robot_paneli.py`, 15/15 birim testi geçti, Python 3.6 uyumlu, yalnız 2,4 GHz, motor çalışırken geçmez, başarısızda eskiye döner). Robota kurulum sudo şifresi ister, tek satır komut kullanıcıya verildi.
- [ ] **9.** Geliştirici modu (ayrıntı B4'te) ve Gamepad/Tılsım güncellemeleri: `origin/feat/gamepad` (Bilal'in 3B kabartma Tılsım madalyonu + Gamepad sürüş/menü gezinme) dala eklendi ve Unity sahnesine bağlandı (`StillhouseSahneKurucu.Kur`). Tılsım her zaman mavi alevle yanar (yaklaşınca turuncu/kızıl, saklanırken turkuaz, parazitte mor-beyaz, tehlikede kızıl). Tam ekran çözünürlüğü korundu (`renderScale=1`), MiDaS hareketliyken ~3 Hz'e indirildi (`ModelSureMs` + `SonSureMs` loglu), dinamik ortam-duyarlı far/ufuk açısı (`_ARakiUfuk` + `_ARakiKamUyum.x`) eklendi. Ofise `?` tuşu kondu, gerçek robotta yapay motor sesi kapatıldı, `SAKLAN`/`AL` mesafeleri `0,30`/`0,32 m` daraltıldı, kulenin dibine eşya dökme engellendi, Kapı otomatik güvenli alan oldu, ön engel uyarısından cm kaldırıldı, yakın net ArUco kilidi hızlandı (14 Ara tekrar ölçümü: `kule` 8,5/99,6 px, `esya` 17,6/80,9 px). Sıradaki: `Stillhouse.apk` telefona kurulup test edilecek.
- [ ] **10. 15 Ara istekleri** (`revize-notlari.md` B5): kodda bitti. Windows sürümü (`build/Stillhouse/Stillhouse.exe`) ve Android sürümü (`build/Stillhouse.apk`) 15 Ara akşamı derlendi. Gece turu kaydıyla ve yaratık denemesiyle PC'de denendi. Görüntülü kanıt: `docs/kanit-15-aralik/README.md` (depo herkese açık olduğu için yalnız bu bilgisayarda, git dışı). Kalan: gerçek robotla tur, gerçek gamepad. Son APK 15 Ara 19:00'da S21+'a kuruldu: renkler PC ile aynı, 30 fps sabit (alıştırma turu, robotsuz). Robot bağlıyken telefonun hızı henüz ölçülmedi.
- [ ] **12. 16 Ara genel tarama** (`revize-notlari.md` B7): beş kitap-oynanış farkı eklendi, madalyon yeniden tasarlandı, sönük-yanan hatası ve ofis kusurları giderildi. Deneme betikleri: `tools/oyun_deneme/README.md`. Geliştirme fikirleri (öneri): `oyun-arastirmalari.md` bölüm 7. Kalan: gerçek robotla tur, gamepad, telefonda ısı ve 30 fps ölçümü.
- [ ] **11. 15 Ara akşam turunun istekleri** (`revize-notlari.md` B6): kodda bitti, 22:49 kaydıyla PC'de denendi (kare süresi ortancası 7 ms, konum sıçraması 0), 10 yaratığın denemesi geçti. Kalan: gerçek robotla tur, gerçek gamepad, telefonda yeni derinlik hızıyla ısı ve 30 fps.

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
