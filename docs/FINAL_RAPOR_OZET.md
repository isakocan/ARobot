# ARobot — Final Raporu İçin Güncel Proje Özeti

Son güncelleme: 21 Aralık 2026.

Ana dal (`main`) 10 Aralık 2026 tarihinde kaldı. Güncel tüm kod, ses, görsel ve belgeler aşağıdaki dallarda GitHub'a pushlanmış durumdadır.

## 1. GitHub Dalları Haritası

| Taraf | Dal | Son Commit | Tarih | Özet |
|---|---|---|---|---|
| **Mini Pist** (ayrı hızlı oyun: Yarış + Safari) | `claude/game-racing-pokemon-mode-037cd8` | `3228e7d` | 21 Ara 2026 | Piper pit telsizi sesi, canlı holografik AR pist/kemerler, 360° 3B ArUco yapıları, otomatik kilitli Safari |
| **Stillhouse** (ana AR korku/macera oyunu) | `claude/antigravity-test-issues-c5a7e6` | `629d823` | 20 Ara 2026 | Geniş yumuşak far, kapı/ofis/kaset geliştirmeleri, merkez telsizi, İngilizce, derinlik gizleme, Android APK |
| **Ara Rapor 2** (TR/EN LaTeX + PDF + görseller) | `claude/ara-rapor-2-prep-47c41b` | `f0d7b63` | 4 Ara 2026 | Hoca revizeli 21 sayfa Ara Rapor 2 (TR ve EN) |
| **Faz 3 oyun ara sürümü** | `claude/arobot-game-phase-3-4be124` | `1c0d801` | 14 Ara 2026 | Tılsım alev durumları, Gamepad, 3 Hz MiDaS, dinamik far, hızlı ArUco |
| **S21+ kayıt ve derinlik ölçümleri** | `claude/github-son-halini-cek-81c527` | `c5d4f28` | 10 Ara 2026 | Telefonda kayıt testi ve derinlik hız ölçümleri |
| **Danışman sunumu araçları** | `danisman-sunumu` | `e41f76d` | 3 Ara 2026 | 30 Kasım kaydından canlı hat videosu ve sayfa üretimi |
| **Ana dal (`main`)** | `main` | güncel | 21 Ara 2026 | Bu özet dosyası ve temel belgeler |

İkinci beyin (`ikincibeyin`) deposu da günceldir ve pushlanmıştır (`17e7e3e` / `eb1dad9`).

## 2. Donanım ve Sistem Mimarisi

- **Robot:** Jetson Nano 4 GB (128 çekirdek Maxwell GPU), Ricoh Theta S 360° kamera (`1280×720 @ 15 fps` USB canlı yayın), Arduino Uno, VNH5019 motor sürücü, 4S 5200 mAh LiPo pil (alt sınır 15,0 V), Wi-Fi kartı (sadece 2,4 GHz kullanılır, uzaklaşınca 5 GHz çekmiyor).
- **Telefon / İstemci:** Samsung Galaxy S21+ (Exynos 2100). Android tarafında `native/araki_konum/derle_android.bat` ile derlenmiş OpenCV 4.11 statik `arm64-v8a` kütüphanesi (`libaraki_konum.so`, ~5 MB, 16 KB hizalı).
- **Sade görev paylaşımı:** Jetson video ve motor köprüsünü çalıştırır. Telefon saniyede 15 ArUco karesi, ~1,87 ms CPU odometri ve ~22 ms GPU `MiDaS-V2` derinlik haritasını işler.
- **Konum güvenliği:** Robot konumu motor komutlarından asla tahmin edilmez, yalnız gerçek ArUco işaretleri ve kamera kullanılır.
- **Uçtan uca görüntü gecikmesi (LED ölçümü, aynı gün aynı ağ, robot dururken):** eski köprü 240 ms, yeni köprü 152–163 ms.

## 3. Stillhouse (Ana Oyun) — `claude/antigravity-test-issues-c5a7e6`

- **Son durum:** 16–20 Aralık geliştirmeleri kodda ve Windows/Android derlemeleri alınmış durumda.
- **Öne çıkan özellikler:**
  - Çevrimdışı **Piper (`tr_TR-dfki-medium`)** + telsiz süzgeci (`tools/ses_uret/telsiz.py`) ile merkez telsizi anonsları (Türkçe ve İngilizce).
  - Far huzmesi robota sabit, yuvarlak ve yumuşak kalarak genişletildi.
  - Kapı mesafesi ve onarımı, malzeme kesintisi iptali, zorluk seçici, arka tehlike ve AR efektleri.
  - Altı geliştirme: ev gecesi, ofis panosu, kitap fotoğrafı, kadraj ücreti, günlük ofis, saha kaseti.
  - Saha eğitimi, iş dosyası, para dengesi, his katmanı, işaret levhaları ve işaret ölçeği düzeltmesi.
  - Duvarda beliren yaratık düzeltildi (zemin sınırı ve işaretle ölçek), yüksek çözünürlüklü fotoğraf ve gerçek LED flaşı.
  - Otomatik tur günlüğü (son 40 tur telefonda ve PC'de görüntüsüz kaydedilir) ve sahte robotla robotsuz deneme aracı (`tools/sahte_robot.py`).
- **Ayrıntılı kaynak belgeler (dal içinde):** `docs/guncel-durum.md`, `docs/plan/0-once-oku.md`, `docs/plan/5-robotla-denenecekler.md`.

## 4. Mini Pist (Hızlı AR Oyun) — `claude/game-racing-pokemon-mode-037cd8`

- **Kapsam:** Stillhouse'tan bağımsız ayrı uygulama (`unity/Assets/HizliOyun/`, `docs/hizli-oyun/`, `tools/hizli_oyun/`). İki ana mod: **Yarış** (pist kur + keşif + hayalet + rakipler) ve **Pistsiz 360° Kristal Safari**.
- **Öne çıkan özellikler:**
  - **Doğal kamera iyileştirme:** üç aşamalı YCbCr renk yumuşatma, H.264 blok azaltma, gürültü korumalı AMD CAS keskinleştirme ve gölge açma (`Doğal Net` / `Canlı` / `Ham`).
  - **360° serbest bakış ve VR jiroskop:** dokunma, sağ çubuk, Q/E ve telefon jiroskopu desteği, robot gövdesini gizleyen eğim sınırı (`[-22°, 0°]`).
  - **360° tam hacimli 3B ArUco yapıları:** çift ID'lerde flamalı ve seyircili 3B stadyum köşkü, tek ID'lerde turda bir kez +%20 Nitro ve +1 altın veren elektrik arklı Şarj Kulesi, keşifte 6 yüzlü holografik radar totemi, Safari'de çift yüzlü girdap kristal portalı.
  - **Canlı AR görsel katman:** holografik akan pist okları, kenar neon rayları, müzik ritmiyle (`_HizliRitim`) akan neon enerji kemerleri, 3 F1 ışıklı ve flamalı başlangıç kemeri, çift 3B egzoz jet alevi, rüzgâr tüneli konisi, tezahürat podları, rüzgâr gülleri, festival balonları, iç portallı hava enerji halkaları ve yan raylı hız şeritleri.
  - **Pistsiz 360° Kristal Safari:** geniş manyetik otomatik kilitlenme, üçlü sarmallı Bezier kristal kement, sıkışan yakalama enerji küresi, kalkan kıran Sonar, 6 pilonlu holografik arena halkası, dönen zemin radar taraması, şok dalgaları ve Altın Ejder tacı/ışık sütunu.
  - **Ses:** çevrimdışı **Piper (`tr_TR-dfki-medium`)** + temiz/enerjik yarış pit telsizi / stadyum anonsu işleme (`tools/hizli_oyun/dublaj_uret.py`, 22 Türkçe anons + 5 arcade efekt = 27 `.ogg`, 360,1 KB), 3B mekânsal ses ve otomatik müzik kısma. Spiker varsayılan açık (`hizli_spiker_v3`).
- **Doğrulanan kontroller (21 Ara 2026):**
  - `tools/hizli_oyun/kontrol.sh`: 0 hata.
  - `tools/hizli_oyun/denge/denge.sh durus`: 8/8 güvenlik duruş koşulu `TAMAM` (gaz bırakma, bağlantı kopma, işaret kaybı, ön kapanma).
  - `tools/hizli_oyun/derle.sh windows`: `cikis 0`, `Build Finished, Result: Success` (`HizliOyun_Data` zaman damgası `21.12.2026 00:09:16`).
  - Not: `HizliOyun.exe` 21 Ara sürümüyle güncellendi (`MiniPist_PC_Ac.bat`).

## 5. Rapor, Fizibilite ve Önemli Notlar

- `docs/rapor-notlari.md` içinde doğrulanan literatür, lisanslar (Apache-2.0, CC0, BSD, LGPL vb.), KVKK/BTK/patent notları ve 3 Aralık 2026 tarihli ekonomik fizibilite rakamları (robot parçaları ~39.000 TL, RealSense D435 ~48.681 TL karşılaştırması, S21+ yenilenmiş 14.999 TL) yer alır.
- Final raporunda **doğrulanmış** ile **henüz canlı denenmemiş** işlerin ayrı yazılması önemlidir.

## 6. Henüz Gerçek Robotla / Sahada Doğrulanmamış İşler

- **Stillhouse:** 14–20 Aralık geliştirmelerinin tamamı kayıt ve simülasyonla denendi, gerçek robotla yeni tur bekleniyor (`docs/plan/5-robotla-denenecekler.md`), gerçek gamepad ve telefonda uzun süreli ısı/30 fps ölçümü bekliyor.
- **Mini Pist:** 21 Aralık Piper sesi ve yeni AR görselleri başsız Windows derlemesi, `kontrol.sh` ve `denge.sh durus` ile doğrulandı. Sanal robot testi, Android APK derlemesi ve gerçek robot/telefonla canlı tur henüz yapılmadı.
- **Donanım:** Yeni Arduino yazılımının robotta yüklü olduğunun sesle doğrulanması.
