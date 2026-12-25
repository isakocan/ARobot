# Yapım adımları

Aşamalar sırayla yapılır: **2b → 2c → 3 → 3b → 4 → 5 → 6 → 7 → 8**. Her aşama kendi başına çalışan bir hâl bırakır, zaman biterse orada durulabilir. Kullanıcı beklenmez, her aşamanın sonunda kısa haber verilir.

Her aşamanın sonunda aynı beş iş: `kontrol.sh`, Windows derle, deneme modunu koştur, görüntüleri **açıp bak**, kutuları işaretleyip commit ve push. Derlemeden sonra `git checkout -q -- unity/ProjectSettings unity/Assets/_Project unity/Assets/UniversalRenderPipelineGlobalSettings.asset`.

## Dosya düzeni (`unity/Assets/HizliOyun/`)

```
Kod/       HizliOyun.Runtime.asmdef  (başvuru: ARaki.Runtime, Unity.InputSystem, UnityEngine.UI, iki URP Runtime)
  Ayarlar.cs        bütün sayılar burada, başka dosyada çıplak sayı yok
  Varliklar.cs      sahnedeki tek başvuru bileşeni: modeller, sesler, gölgelendiriciler, yazı tipleri
  Uygulama.cs       durum makinesi ve bağlama
  Kaynak/           ISurusKaynagi.cs  RobotSurus.cs (3b)  SanalRobot.cs  SanalOda.cs
  Pist/             PistCikarici.cs  Pist.cs  Kayitlar.cs (3, bütün json)  Kesif.cs (3)
  Surus/            OtoPilot.cs  DonusTablosu.cs
  Yaris/            YarisOyunu.cs  Rakip.cs  DenemeOyuncusu.cs  PistNesneleri.cs  Hayalet.cs (3)
  Yakala/           YakalaOyunu.cs  Yaratik.cs  Top.cs (5)
  Gorsel/           PistAgi.cs  Araba.cs  Govde.cs  Bicim.cs  Parcaciklar.cs  Goz.cs (2b)  Yansitma.cs (3b)  Efekt.cs  Gorunurluk.cs (4)
  Arayuz/           Parca.cs  Hud.cs  Ekranlar.cs (3)  EkipMenusu.cs (6)
  Ses.cs  Deneme.cs
Editor/    HizliOyun.Editor.asmdef  SahneKurucu.cs  (başvuru: HizliOyun.Runtime, ARaki.Runtime, ARaki.Editor, URP, InferenceEngine)
Golgelendirici/  Varlik/ (indirilenler)  Sahne/HizliOyun.unity
```

Ad alanı `HizliOyun`. Oyun kuralı sınıfları (`Pist`, `PistCikarici`, `OtoPilot`, `YarisOyunu`, `Rakip`, `Hayalet`) `MonoBehaviour` değildir, zamanı dışarıdan alır. Böylece deneme hızlı çalıştırılabilir.

```csharp
public interface ISurusKaynagi {
    bool Hazir { get; }            // görüntü ve bağlantı var
    string Durum { get; }          // ekip için tek cümle
    bool KonumVar { get; }         // kilitli ve SonGozlemYasi <= 1,5
    float KonumYasi { get; }
    Vector2 Konum { get; }         // x, z
    float YawDerece { get; }
    float Hiz { get; }
    bool OnKapali { get; }         // derinlik freni
    int PozNo { get; }             // her yeni pozda artar, OtoPilot yalnız değişince çalışır
    void Teker(float solMs, float sagMs);
    void Guncelle(float dt);
    void Durdur();
}
```

## Altyapıyı bağlama (hazır sınıflar, kopyalama yok)

Örnek kod: `_Project/Scripts/Stillhouse/Uygulama/StillhouseUygulama.cs` (Awake, `VideoKaresiSunuldu`, `RobotlaOyna`, Update başı) ve `OyunKaynagi.cs` (`RobotKaynagi`). Yapılacaklar:

1. `new ArucoKonumlayici("hizli_oda.json", kaliciKayit: false)`. `EgimKalibreEdildi` → `RobotCameraMount.DinamikEgimAyarla(yan, ileri)`.
2. `video.ArkaKareIsleyici = aruco.ArkaKareIsle`. `video.KareSunuldu` → `aruco.SonucUygula(sonuc)` ile kare ve konumu birlikte alınır. Kamerayı `Goz` yürütür, görüntüyü `Yansitma` aynı yere kaydırır (2. belge, 8. bölüm). İkisi **birlikte** yapılır: yalnız kamerayı yumuşatıp görüntüyü kaydırmamak pisti zeminden koparır.
3. Her karede `aruco.RobotDuruyor` motor durumundan yazılır, bağlıyken `aruco.Guncelle(link.Status, dt)` çağrılır.
4. `CanliOnKamera.Kur(video, kure, kamera, arkaPlan, uyum, midas)`, `canli.IsaretleriYaz` → `aruco.GorunenYuzleriYaz(liste, 0.30f)`. MiDaS'ın `DerinlikHazir`'ı derinlik sistemine Stillhouse'taki gibi bağlanır. Yerel konum motoru açıkken `VoKaresiGeldi` boş bırakılır.
5. `RobotSurus.Teker` komutu `link.SendDrive` ile her Unity karesinde yollar (son istek tekrarlanır). `RobotKaynagi.Sur` **kullanılmaz**, onun dönüş karışımı zayıf olan hâlidir. Kurulurken `PwmLimit = 1`, `State.ReverseBeep`, `EngineSound`, `AutoEffects` kapalı.
6. `AROBOT_OTOTUR=1` ise `Teker` hep sıfır yollar (`RealRobotLink` de ayrıca keser).
7. Buzzer: `FirmwareData.Load()["EF_TIK"]` → `State.Effect = n`, `State.EffectCount++`. Far: `SetLed`, selektör `State.FlashCount++`.
8. Telefon titreşimi: `StillhouseEkranlar.cs` içindeki `TelefonTitret` özeldir, o ~12 satır yeni dosyaya yeniden yazılır. Kol bağlıysa `OyunGirdisi.Titret`.

`SahneKurucu.cs` için örnek `StillhouseSahneKurucu.Kur()`: kamera, arka plan düzlemi, derinlik sistemi, `KameraUyumu`, MiDaS (`KayitSahnesiKurucu.MidasHazirla()` herkese açık), küre, robot nesnesi aynen. Stillhouse nesneleri, `KayitOynatici` ve Wiki alınmaz. `SceneBuilder.SetRef` ve `LoadOrCreateMaterial` yalnız kendi derlemesine açık, `H264EklentileriniAyarla` ve `ShaderBul` özeldir: karşılıkları `SahneKurucu` içine kısa yazılır. Windows çıktısı `build/HizliOyun/HizliOyun.exe`, Android `build/HizliOyun.apk`, paket `com.bitirme.hizlioyun`, IL2CPP ARM64, yatay. FBX içe aktarma: yaratıklarda `animationType = Generic`, `Idle`, `Walk`, `Flying`, `Dance` döngülü. Klip adları `MonsterArmature|Idle` biçiminde.

---

## Aşama 0: Zemin (bitti, 17 Ara)

- [x] `git fetch` ve `git log --oneline claude/antigravity-test-issues-c5a7e6 -5`. O dalda konum, video ya da derinlik değiştiyse `git merge` et.
- [x] OpenCV dosyasını kopyala, disk boşluğunu kontrol et, varlıkları indir.
- [x] `tools/hizli_oyun/derle.sh` ve `kontrol.sh`: `tools/oyun_deneme/derle.sh` ve `hizli_kontrol.sh`'ın kopyası. Derlemede yöntem `HizliOyun.EditorTools.SahneKurucu.{Windows,Android}`, günlük `build/hizli_<hedef>.log`. Kontrolde `HizliOyun.Runtime.rsp` ve `Assets/HizliOyun/Kod`. Derlenmiş `ARaki.Runtime.dll`'e başvuru rsp'de zaten vardır.
- [x] asmdef'ler, `Varliklar`, `SahneKurucu`, boş `Uygulama`. Windows derle.

**İyi:** uygulama açılır, adı ve simgesi kendinindir, günlükte hata yok. Simge: koyu mavi zeminde damalı bayrak ve altın, `System.Drawing` ya da PIL ile üretilir. **Kötü:** pembe malzeme (gölgelendirici `Varliklar`'a bağlanmamış), `opencv_world` hatası (dosya kopyalanmamış).

## Aşama 1: Pist ve sürüş (robotsuz, bitti, 17 Ara)

- [x] `PistCikarici`, `Pist`, `OtoPilot`, `DonusTablosu`: `pist_dene.py`'nin karşılığı.
- [x] `SanalRobot`: `pist_dene.py`'deki `Robot` sınıfı (gecikme, gürültü, üç dönüş tipi: `AROBOT_SANAL=iyi|orta|kotu`, varsayılan `kotu`). `SanalOda`: aydınlık, sade bir oda. 5 × 4 m, açık gri duvar, halı dokulu zemin, iki dolap, bir masa, bir koltuk, duvarda dört işaret. Korku evine (`SimulasyonEv`) dokunma.
- [x] `PistAgi`: yol, kenar taşı, orta çizgi, kemer, viraj okları, tek ağda.
- [x] `Deneme` modu `olc`: dört şekli çizip üçer tur atar, 20 kat hızda, sonucu `olc.csv`'ye yazar.

**İyi:** `olc.csv` tur süreleri 2. belgedeki tablonun ±%10'u içinde, şerit hatası (100'de 95) 22 cm altında, ekranda pist yere yapışık, kıvrımı kırıksız. **Kötü:** robot bir köşede yerinde salınıyor → `ileri`yi 0,22'den 0,28'e çıkar. Köşede takılıyor → 55° eşiğini 70° yap. Python'da olup C#'ta olmuyorsa işaret hatası ara (`n = (tz, −tx)`, yaw derece ya da radyan).

**Ölçülen (17 Ara, Unity):** dört pistte, iki çizimle, üç robot tipinde 24 denemenin hepsi üç turu bitirdi. Aynı ayarlı Python sonucuyla benzer: 7,4 m dikdörtgende tur 26 / 27 / 34 sn. Şerit hatasının 100'de 95'i ideal ve orta robotta 9-12 cm, en zor robotta 20-24 cm (hedef 22, sekiz denemenin ikisi az aştı). Bu ölçüm robotu ±14 cm şerit değiştirmeye zorlar, oyunda en çok 8 cm istenir. GAZ bırakılınca robot ~10 cm daha gider.

## Aşama 2: Yarış çekirdeği (bitti, 17 Ara)

- [x] `Araba` (Kenney modeli, sürücü, yatma, teker), çubuk ve GAZ (dokunma, klavye `A/D/W/Boşluk`, kol).
- [x] Geri sayım, roket kalkış, altın, nitro, hız şeridi, viraj kıvılcımı, engel, tur sayma, süre, bitiş, duraklatma.
- [x] İki rakip ve sıra.
- [x] `Hud` ilk hâli.
- [x] `Deneme` modu `yaris`: kendi kendine oynar (çubuk en yakın altına gider, engelden kaçar, nitroyu düz yolda basar). 3, 8, 20, 45 saniyede ve bitişte görüntü alır. `-tek gaz`: yalnız GAZ'a basar.

**İyi:** yarış 80-130 sn sürer. Hiçbir şeye dokunmadan yalnız GAZ'a basan da bitirir ve sonuncu ya da sondan ikinci olur. İyi oynayan birinci olur, aradaki fark 5-15 sn. **Kötü:** GAZ'a basan birinci oluyorsa rakip kişilikleri +0,05. Deneme oyuncusu hep kaybediyorsa −0,05. Yarış 130 sn'yi geçiyorsa hedef 100'ü 85 yap.

Sonradan robotun üstünden bakış ve çubukla gerçek sürüş eklendi (17 Ara akşam). Dokunma, kol ve duraklatma kodda, **denenmedi**.

## Aşama 2b: Akıcı ve sakin görüntü (bitti, 18 Ara)

Kullanıcının asıl derdi. Yalnız bu iş bitmeden başka şeye geçme.

- [x] `git mv tools/hizli_oyun/denge/Goz.cs unity/Assets/HizliOyun/Kod/Gorsel/Goz.cs`. `denge.sh` yeni yeri kendiliğinden bulur. Sınıf değiştirilmez, yalnız varsayılan sayılar `Ayarlar`'a taşınır (`GozKonum .12`, `GozBakis .30`, `GozIleri .60`, `GozYan .7`, `GozAyrilma 35`).
- [x] `Uygulama.Update` sırası: `_oyun.Guncelle` → `PozNo` değiştiyse `_goz.Poz(_kaynak.Konum, _kaynak.YawDerece)` → `_goz.Guncelle(dt, _pist, _oyun.Oto.S, _oyun.Oto.Yan)` → kamera yeri `(Konum.x, KameraYukseklik, Konum.y)`, yönü `Euler(Egim, Yaw, 0)`.
- [x] Sil: `_rakipYer` (rakipler `Rakip.S` ve `Rakip.D` ile her karede çizilir), `Bak` içindeki çubuk ve viraj bakışı, `_sarsinti` ve `salla`, `Ayarlar`'da `BakisCubuk`, `BakisViraj`, `BakisIleri`, `BakisEnCok`, `BakisYumusatma`.
- [x] `Govde`: `titre` silinir. Gövde açısına `clamp(DeltaAngle(goz.Yaw, goz.RobotYaw) × 0,6, ±18°)` eklenir (0,10 sn yumuşak). `Sars` kalır, yalnız gövdeyi zıplatır. `Araba`: `Sin(Time.time × 34)` silinir.
- [x] Nitro: `NitroGorus` 92, `SmoothDamp` 0,25 sn (yaklaşık 0,5 sn'de yerleşir). `Hud` hız çizgisi yalnız nitroda (3. belge).
- [x] Ekran hızı: masaüstünde `QualitySettings.vSyncCount = 1`. Telefonda `vSyncCount = 0`, `targetFrameRate = 60`.
- [x] Sanal robot: `Tip.Orta` → `(3.49f, 0.25f)`, `DonusE` → 0,25, `Uygulama`'da varsayılan tip `Orta`, poz gürültüsü 0,15 → 0,3. `oyna.ps1`'e `-sanal iyi|orta|kotu` parametresi (betik `AROBOT_` değişkenlerini temizlediği için dışarıdan verilen değer kayboluyor, temizlikten sonra yazılmalı).
- [x] `Goruntule` yarış boyunca her karede kamera hızını ve dönüşünü ölçer, günlüğe tek satır yazar: `akicilik: hiz sicramasi ort / p95 mm/sn, donus sicramasi ort / p95 der/sn`. 25 ms'den uzun kare ve ardındaki kare sayılmaz (ekran görüntüsü takılması). Gerçek kare hızı 60 değilse sıçrama 1/60 sn'ye çevrilir.
- [x] `-tek iyi0video`: `Time.captureFramerate = 60`, 8. saniyeden sonra 900 kare (15 sn) `ScreenCapture.CaptureScreenshotAsTexture` ile jpg, sonra uygulama kapanır. `ffmpeg -framerate 60 -i k%04d.jpg -c:v libx264 -crf 20 -pix_fmt yuv420p akici.mp4`, ardından `python tools/hizli_oyun/video_akis.py akici.mp4`. Jpg'ler silinir.

**İyi:** `denge.sh akis` "goz" satırları hız sıçraması ort 12, %95'i 34 civarı. Oyunun kendi günlüğünde ort ≤ 25, %95'i ≤ 60 mm/sn, dönüş ort ≤ 1,0, %95'i ≤ 3,0 °/sn. Videoda donuk kare %2 altı, alt dikey sıçrama 0,4 altı. Çarpma anının on karesi yan yana konunca ufuk çizgisi yerinden oynamaz. **Kötü:** kamera yağ gibi ama geç kalıyorsa `GozKonum` 0,12 → 0,08. Viraja geç bakıyorsa `GozBakis` 0,30 → 0,22. Yol köşede ekranın kenarına kaçıyorsa `GozAyrilma` 35 kalır, `GozIleri` 0,60 → 0,50. Rakip arabalar titriyorsa hâlâ 15 Hz'lik bir yer okunuyordur.

**Bitince:** videoyu kullanıcıya gönder, "titreme gitti mi, oyunu açıp bakabilirsin" de, **beklemeden** 2c'ye geç.

**Ölçülen (18 Ara, oyunun içinde, tam yarış, 143 kare/sn):** hız sıçraması 12 / 36 mm/sn, dönüş sıçraması 0,32 / 0,95 °/sn. Videoda alt dikey sıçrama 0,04 piksel.

## Aşama 2c: Denge ve hız hissi (bitti, 18 Ara)

- [x] `Ayarlar`: `HizNormal .33`, `AltinHiz .08`, `AltinDolu 5`, `AltinDizi 7`, `AltinDiziAralik 2.4`, `AltinYana .08`, `EngelSure 1.8`, `DengeGuc .06`, `TurboKisilik 1.16`, `FistikKisilik 1.07`, `ArabaIleri .36`. Yeni sabit `KuralSurumu = 1`.
- [x] `Hud`'daki altın hızı ve fark göstergeleri yeni sayılarla doğru mu bak (`AltinDolu` 10 sanan çıplak sayı kalmasın).
- [x] Hız hissi tablosu (3. belge): akan ışığın yönü ve `_HizliAkis`, kenar bayrakları (tek ağda birleştirilir, `HizliOyun/Toon`), teker tozu.
- [x] İki ipucu: "BASILI TUT" ve "SAĞA SOLA KAYDIR" (1. belge).

**İyi:** `denge.sh` çıktısı şuna benzer (±4 sn, ±2 yarış): orta robot, Gaz 105 sn 0/2/10, Orta 107 sn 9/3/0, İyi 99 sn 10/2/0. Hiçbir yarış 150 sn'ye dayanmaz (yalnız en kötü robotta Gaz dayanabilir). Altın tam gövdenin üstünden geçerken kaybolur. Görüntüde bayraklar yolun dışında, pist hâlâ ilk bakışta okunuyor. **Kötü:** iyi oyuncu 12'de 7'nin altındaysa iki kişiliği 0,03 düşür. Gaz 12'de 1'den çok birinciyse 0,03 artır. Ekran kalabalıksa bayrak aralığı 60 → 90 cm.

## Aşama 3: Keşif turu, ad, hayalet, skor (bitti, 18 Ara)

- [x] **Keşif turu** (`Kesif.cs`, kurallar 1. belgede, çıkarma 2. belgenin 1. bölümünde) sanal robotla. Sürüş: GAZ basılıysa `v = 0,30`, çubuk `w = 1,0 rad/sn × çubuk`, teker farkı `DonusTablosu.Fark(w)`, büyük teker 0,44'ü aşarsa ikisinden fazlası düşülür. GAZ yokken çubuk robotu yerinde **döndürmez**, robot yalnız GAZ ile hareket eder. `|çubuk| > 0,8` ise `v = 0,12` (dar dönebilsin). `Goz`'e pist yerine `null` verilir, bakış robotun yönüdür.
- [x] Kapı: 36 cm damalı kemer (`PistAgi`'deki kemer), robotun 60 cm önünde, 0,5 sn'de yerden yükselir. Geçilen yol, her 5 cm'de bir kesitle arkada mavi şerit olur (geçici ağ, kenar taşsız, robotun 25 cm gerisinde başlar). 5 m'yi geçince kapıyı gösteren ok ekranın üst ortasında.
- [x] Kapanınca: şerit 0,4 sn'de solar, `PistAgi` 0,8 sn'de yerden kalkar (y ölçeği 0 → 1, başlangıçtan ileri doğru dalga), altınlar sırayla düşer, "PİST HAZIR". Reddedilirse nedenini söyle, şerit silinir, aynı kişi yeniden.
- [x] `Kayitlar` (2. belge, 6. bölüm), ad ve sürücü ekranı (masaüstünde klavye, telefonda `TouchScreenKeyboard`), sonuç ekranı, günün skor tablosu, SIRADAKİ ve TEKRAR.
- [x] `Hayalet`: kayıt ve oynatma, en çok iki hayalet, **iki bilgisayar rakibi de yarışta kalır**, sıra en çok beş kişi. Hayalet arabası `HizliOyun/Hayalet`, üstünde ad. Fark yazısı önce hayaleti, yoksa en yakın rakibi gösterir.
- [x] `Uygulama` durum makinesi: `Ana → (pist yoksa Kesif) → Ad → Yaris → Sonuc → Ana`. Her geçiş 0,25 sn kararma ile.
- [x] `Deneme` modları: `kesif` (bot dört şekli elle sürer gibi çizer, iki köşeyi geniş alır) ve `hayalet` ("Ahmet" `gaz` tipiyle, ardından "Mehmet" iyi tiple, sonra "Ahmet" yeniden). Kayıtlar geçici klasöre yazılır, gerçek skora dokunmaz.

**İyi:** dört şeklin dördünde keşif turundan pist çıkar, bot hemen yarışır. 2. yarışta mavi yarı saydam araba pistte akıcı gider, üstünde "Ahmet" yazar, harita noktası doğru yerde. Bitişte fark yazısı, iki sürenin farkına 0,2 sn içinde eşit. Uygulama kapanıp açılınca hayalet duruyor. **Kötü:** hayalet titriyor → ara değeri `S` yerine nokta numarasıyla yapıyorsun. Yarış başında ileride doğuyor → süre BAŞLA'dan önce işliyor. Keşifte tur kapanmıyor → kapanma uzaklığı 45 → 60 cm.

**Haber ver, bekleme:** "keşif turu ve hayalet hazır, bilgisayarda deneyebilirsin".

## Aşama 3b: Gerçek robota ve gerçek görüntüye bağlama (robot hareket etmeden) (bitti, 18 Ara)

En büyük bilinmeyen robotun kendisi. Bu yüzden ses ve yaratıklardan önce yapılır.

- [x] `RobotSurus : ISurusKaynagi`: yukarıdaki "Altyapıyı bağlama" 1-8. `PozNo` her başarılı `SonucUygula`'da artar. `Konum` ve `YawDerece` doğrudan `aruco`'dan. `Hiz` son dört konumdan.
- [x] `Yansitma.cs` ve iki yoklamalı fren (2. belge, 8. bölüm, kod orada).
- [x] `HizliOyun/Arka` gölgelendiricisi (3. belge) bu aşamada yazılır, yoksa kayıt denemesinde pist okunmaz.
- [x] Başlangıçta kaynak seçimi: `AROBOT_ROBOT` doluysa ya da ekip menüsünden robot seçildiyse `RobotSurus`, değilse `SanalRobot`. Telefonda açılış sanal robotladır, robot **hiçbir zaman** kendiliğinden aranmaz.
- [x] Teker komutu yalnız şu dördü birlikte doğruysa sıfırdan farklı olabilir: GAZ basılı, `KonumVar`, duraklama yok, `AROBOT_OTOTUR` kapalı. Bu denetim `RobotSurus.Teker`'in **içinde** de vardır, oyun kuralına güvenilmez.
- [x] Kayıtla deneme: `AROBOT_OTOTUR=1` iken uygulama kayda bağlanır ve motor komutu yollamaz. Ekranda iki şey çizilir: robotun geçtiği yol (keşif turundaki mavi şerit) ve robotun önünde, ilk güvenilir konumdan ileri doğru 3 m'lik düz bir deneme yolu (kenar taşlı, üç altınlı). Zemine oturma bu ikincisinde görülür. `pwsh -NoProfile -File tools/oyun_deneme/tekrar.ps1 -oyun build/HizliOyun/HizliOyun.exe -kayit C:\Users\PC\Desktop\ARobot\veri_setleri\turlar\2026-12-15_22-49-15 -sure 80 -cikti <TAM adres>/build/deneme_cikti/hizli_kayit`. İşe yarar yer kaydın 47-64. saniyesi (5,5 m kesintisiz sürüş).
- [ ] (video alınamadı, pencere yakalama oyun yerine masaüstünü çekti. Yerine kamera akıcılığı oyunun içinde ölçüldü) Aynı koşuda 15 sn'lik video (2b'deki yöntem, ama `captureFramerate` **kullanılmaz**, kayıt gerçek zamanlı akar: ekran `ffmpeg -f gdigrab -framerate 60 -i title="Mini Pist"` ile alınır, pencere bu denemede ekranın içinde açılır) ve `video_akis.py`. Görüntü siyah çıkarsa masaüstünün tamamı **çekilmez**: oyun kendi ekranını 480×216'ya küçültüp `AsyncGPUReadback` ile belleğe alır (900 kare, ~370 MB), sonda ham dosyaya yazar, `ffmpeg` birleştirir.

**İyi:** pist halının deseniyle birlikte kayar, donuk kare %10 altı, işaret kâğıtları görüntüde iki kare arasında zıplamaz. Duruş koşullarının her biri (bağlantı kop, işaret kaybol, önü kapat, arka plan) sahte kaynakla zorlanınca teker isteği aynı karede sıfır olur. **Kötü:** 2. belgenin 8. bölümünde. Duruş koşullarından biri bile robotu durdurmuyorsa ileri geçme.

**Haber ver, bekleme:** "gerçek robotla 15 dakikalık ilk deneme yapılabilir, uygun olunca robotun başında *hazırım* yaz" (5. belge). Kullanıcı gelene kadar 4'e devam.

**Sonuç (18 Ara, 15 Ara kaydıyla):** 6 işaretin 6'sı bulundu, pist halıya oturuyor, hata 0, tekerlere giden istek hep 0. Karelerin %95'i 8 ms altında, kamera sıçraması %95'te 34 mm/sn ve 1,6 °/sn. Sekiz duruş denemesinde (gaz bırakma, bağlantı kopması, işaret kaybı, ön kapanması, yarış ve keşif) ileri hareket aynı karede kesildi: `bash tools/hizli_oyun/denge/denge.sh durus`.

## Aşama 4: Görünüm, ses, his (bitti, 18 Ara, sesleri kullanıcı dinleyecek)

- [x] Kalan gölgelendiriciler (`Hayalet`, varsa eksikler), iki tema, görünürlük, `Efekt.Ver` tablosu, müzik ve sesler. `Uygulama`'daki geçici parçacık kodu `Efekt`'e taşınır.
- [x] Sesleri tek dosyada diz (her birinden önce 0,4 sn boşluk, yanında sıra listesi), kullanıcıya gönder, beklemeden devam et.
- [x] Aynı kayıtla gerçek görüntü üstünde bakış.

**İyi:** görüntü `hizli-onizleme` taslağıyla yan yana konunca aynı oyun gibi durur. Altın ve rakip ilk bakışta seçilir. Gerçek kayıtta pist halıya yapışık, dolap ve duvarın arkasında kalan kısmı solmuş. Nitro tek kareden anlaşılır. Sesler açıkken hiçbir olayda kamera oynamaz (2b ölçüleri aynen tutar). **Kötü:** pist duvarın üstüne çiziliyor → görünürlük kesitlere işlememiş. Pist yanıp sönüyor → yumuşatma 0,25'ten 0,5 sn'ye. Ekran kalabalık → önce viraj oklarını yarıya indir, sonra altın yıldızını 4'ten 2'ye.

## Aşama 5: Yakala (360° Kristal Safari) ve kozmetik (bitti, 20 Ara)

- [x] Pistsiz 360° Kristal Safari: 3B kristal kement, kalkan kıran SONAR, 360° pusula şeridi, 4 kişilik (uysal, çevik, kalkanlı, 45. sn Altın Ejder), dengeli para ekonomisi (200-350/tur).
- [x] 25 Ara istekleri, PC: iki kademeli netlik, 360° birleşme düzeltmesi, 2 m çizim sınırı, kement yerine voleybol topu (`0-once-oku.md`, "25 Ara 2026 istekleri"). Telefonda denenmedi.
- [x] Kasa, garaj, ödül sandığı, şapkalar, iz biçimleri, korna, taç.
- [x] `Deneme` modu `yakala` ve `garaj`.

## Aşama 5b: Kamera, 360° jiroskop, canlı dünya (bitti, 20 Ara)

- [x] Doğal ve net 3 aşamalı kamera hattı (`Arka.shader`: YCbCr chroma/deblock, CAS, gölge açma) ve `Net Doğal / Canlı Kontrast / Ham` ayarı.
- [x] 360° serbest bakış (`BakisKontrol.cs`: jiroskop, dokunma, sağ çubuk, `Q/E`), aşağı bakış kilidi ve dinamik gövde gizleme ufuk koruması.
- [x] Çıplak ArUco işaretlerini örten canlı 3B sahne (`IsaretSahnesi.cs`) ve fenerli keşif turu (`KesifGorsel.cs`).
- [x] Yarış dengesi ve etkileşim: `HizNormal=0,37`, iki kademeli kıvılcım, rüzgâr tüneli, 3 hava enerji halkası (varil dönüşü), takla atarak fırlayan koniler, 360° festival balonları.
- [x] İki sekmeli ayar menüsü (`GÖRÜNÜM VE KONTROL`, `ROBOT VE PİST`).

**İyi:** 90 saniyede deneme oyuncusu 15-30 yaratık yakalar, ekranda her an en az iki yaratık ya da ok var, yakalama 1 sn'yi geçmez ve yeni dokunuşu engellemez. Kasadaki sürücü yarışta görünür, hayalette de takılı eşyalar görünür. **Kötü:** 10'un altıysa halka süresini 1,1'den 1,4'e çıkar. Yaratık havada duruyorsa ayak altı kutuya göre hizala (`Idle` hareketinin ilk karesinde ölç).

## Aşama 6: Ekip menüsü ve gösteri ekranı (bitti, 18 Ara)

- [x] Robota bağlan (`link.FindRobot`, `UseRobot`), **sanal robotla oyna** (yedek plan), yeniden çiz, ısınma turu ve işaret denetimi, dönüş ayarı, tema, skorları sil (iki kez onay), bağlantı gücü yazısı (pil ölçümü robotta yok, yerine "pili ölç" hatırlatması).
- [x] Gösteri: 40 sn dokunulmazsa kuşbakışı pistte son hayaletler yarışır, skor tablosu. Robot hareket etmez.
- [x] `Deneme` modu `kurulum`: sanal robotla çiz → kullan → ısınma → yarış. Görüntüler.

**İyi:** sıfırdan yarışa ekip işi 3 dakikadan kısa. Oyuncu ekip menüsüne yanlışlıkla giremiyor. **Kötü:** menüde 8'den çok satır varsa ikiye böl.

## Aşama 7: Telefon

- [ ] Android derle. Yüklemeden önce kullanıcıya haber ver. Robotsuz açılışta sanal robotla `yaris`, kare süresi günlüğe yazılsın.

**İyi:** 60 kare/sn, en kötü %5 kare 22 ms altı, 10 dk'da ısınma uyarısı yok, Türkçe harfler tam, çentik düğmeleri kapatmıyor, 2b akıcılık ölçüleri telefonda da tutuyor. **Kötü:** 45 kare altıysa sırayla: kontur geçişini yalnız küçük arabada bırak, kesit görünürlüğünü saniyede 5'e indir, çizim ölçeğini 0,85 yap. Her adımdan sonra ölç.

## Aşama 8: Kapanış

- [ ] Son Windows ve Android sürümü, görüntüler ve bir yarışın videosu kullanıcıya (`SendUserFile`).
- [ ] `docs/guncel-durum.md`'ye kısa bölüm (öteki dalla çakışmasın diye yalnız sona eklenir), `CLAUDE.md`'deki satır, Beyin.
- [ ] 5. belgedeki kalan robotlu denemeler için kullanıcıdan "hazırım" iste.
