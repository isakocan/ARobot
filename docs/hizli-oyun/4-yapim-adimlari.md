# Yapım adımları

Aşamalar sırayla yapılır. Her aşama kendi başına çalışan bir hâl bırakır: 3. aşama bitince elde oynanabilir yarış vardır, zaman biterse orada durulabilir.

## Dosya düzeni (`unity/Assets/HizliOyun/`)

```
Kod/       HizliOyun.Runtime.asmdef  (başvuru: ARaki.Runtime, Unity.InputSystem, UnityEngine.UI, iki URP Runtime)
  Ayarlar.cs        bütün sayılar burada, başka dosyada çıplak sayı yok
  Varliklar.cs      sahnedeki tek başvuru bileşeni: modeller, sesler, gölgelendiriciler, yazı tipleri
  Uygulama.cs       durum makinesi ve bağlama
  Kaynak/           ISurusKaynagi.cs  RobotSurus.cs  SanalRobot.cs  SanalOda.cs
  Pist/             PistCikarici.cs  Pist.cs  Kayitlar.cs (bütün json)
  Surus/            OtoPilot.cs  DonusTablosu.cs
  Yaris/            YarisOyunu.cs  Rakip.cs  Hayalet.cs  PistNesneleri.cs
  Yakala/           YakalaOyunu.cs  Yaratik.cs  Top.cs
  Gorsel/           PistAgi.cs  Araba.cs  Efekt.cs  KameraHissi.cs  Gorunurluk.cs
  Arayuz/           Parca.cs  Hud.cs  Ekranlar.cs  EkipMenusu.cs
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
2. `video.ArkaKareIsleyici = aruco.ArkaKareIsle`. `video.KareSunuldu` → `aruco.SonucUygula(sonuc)` başarılıysa aynı anda `canli.KonumAyarla(aruco.Konum, aruco.YawDerece)`. Görüntü ile AR bu sayede ayrışmaz, araya başka poz yumuşatma koyma.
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

**Ölçülen (17 Ara, sanal robot):** dört pist, üç robot, üç oyuncu tipiyle 36 yarış. Süre 78-130 sn. İyi oynayan hep birinci, en yakın rakipten 3-8 sn önde. Yalnız GAZ'a basan ikinci ya da üçüncü. Gerçek hızda iki yarış: hata yok, en kötü kare 39 ms. Dokunma, kol ve duraklatma kodda, **denenmedi**.

## Aşama 3: Ad, hayalet, skor

- [ ] **Keşif turu** sanal robotla (1. belge): kapı, elle sürüş, arkada beliren yol, kapanış, ardından ad ve yarış. Gerçek robota 6. aşamada bağlanır.
- [ ] Ad ve sürücü ekranı (telefonda `TouchScreenKeyboard`), `Kayitlar`, hayalet kaydı ve oynatma, fark yazısı, sonuç ekranı, günün skor tablosu.
- [ ] `Deneme` modu `hayalet`: "Ahmet" `gaz` tipiyle, ardından "Mehmet" iyi tiple yarışır, sonra "Ahmet" yeniden. Görüntüler 2. ve 3. yarıştan.

**İyi:** 2. yarışta mavi yarı saydam araba pistte akıcı gider, üstünde "Ahmet" yazar, harita noktası doğru yerde. Bitişte fark yazısı, iki sürenin farkına 0,2 sn içinde eşit. Uygulama kapanıp açılınca hayalet duruyor. **Kötü:** hayalet titriyor → ara değeri `S` yerine nokta numarasıyla yapıyorsun. Yarış başında ileride doğuyor → süre BAŞLA'dan önce işliyor.

**Burada dur ve kullanıcıya haber ver:** oynanabilir yarış hazır, bilgisayarda kendisi deneyebilir.

## Aşama 4: Görünüm, ses, his

- [ ] Altı gölgelendirici, iki tema, görünürlük, `Efekt.Ver` tablosu, `KameraHissi`, müzik ve sesler.
- [ ] Sesleri tek dosyada diz (her birinden önce 0,4 sn boşluk, yanında sıra listesi), kullanıcıya gönder.
- [ ] Gerçek görüntü üstünde bakış: `tools/oyun_deneme/tekrar.ps1 -oyun build/HizliOyun/HizliOyun.exe -kayit C:\Users\PC\Desktop\ARobot\veri_setleri\turlar\2026-12-15_22-49-15 -sure 60 -cikti build/deneme_cikti/hizli_kayit`. `AROBOT_OTOTUR` açıkken uygulama ID 0'ın önüne 2,2 × 1,4 m oval bir deneme pisti kurar ve görüntü alır, motor komutu yollamaz. Betik şunları verir: `AROBOT_ROBOT` (adres), `AROBOT_KAYIT_YERI` (çıktı klasörü), `AROBOT_EKRAN_ARALIK` (kaç saniyede bir görüntü).

**İyi:** görüntü `hizli-onizleme` taslağıyla yan yana konunca aynı oyun gibi durur. Araba ve altın ilk bakışta seçilir. Gerçek kayıtta pist halıya yapışık, dolap ve duvarın arkasında kalan kısmı solmuş. Nitroda hız farkı tek kareden anlaşılır. **Kötü:** pist duvarın üstüne çiziliyor → görünürlük kesitlere işlememiş. Pist yanıp sönüyor → yumuşatma 0,25'ten 0,5 sn'ye. Ekran kalabalık → önce viraj oklarını yarıya indir, sonra altın yıldızını 4'ten 2'ye.

## Aşama 5: Yakala ve kozmetik

- [ ] Yaratık çıkma, halka, dokunma, top, seri, son 15 saniye, YellowDragon, podyum.
- [ ] Kasa, garaj, ödül sandığı, şapkalar (koni, silindir, küre ile kurulur), iz biçimleri, korna, taç.
- [ ] `Deneme` modu `yakala` (halka %45'teyken dokunur, beşte birinde erken) ve `garaj`.

**İyi:** 90 saniyede deneme oyuncusu 15-30 yaratık yakalar, ekranda her an en az iki yaratık ya da ok var, yakalama 1 sn'yi geçmez ve yeni dokunuşu engellemez. Kasadaki sürücü yarışta görünür, hayalette de takılı eşyalar görünür. **Kötü:** 10'un altıysa halka süresini 1,1'den 1,4'e çıkar. Yaratık havada duruyorsa ayak altı kutuya göre hizala (`Idle` hareketinin ilk karesinde ölç).

## Aşama 6: Ekip menüsü, gerçek robot, gösteri ekranı

- [ ] Bağlantı (`link.FindRobot`, `UseRobot`), pist çizme, ısınma turu ve işaret denetimi, dönüş ayarı, sürüş tipi (Usta dahil), tema, skorları sil (iki kez onay), sinyal yazısı (pil ölçümü robotta yok, yerine "pili ölç" hatırlatması).
- [ ] Gösteri: 40 sn dokunulmazsa kuşbakışı pistte son hayaletler yarışır, skor tablosu. Robot hareket etmez.
- [ ] `Deneme` modu `kurulum`: sanal robotla çiz → kullan → ısınma → yarış. Görüntüler.
- [ ] Duruş koşullarını sanal robotla tek tek zorla: bağlantı kop, işaret kaybol, önü kapat, arka plana at. Her birinde teker isteği bir karede sıfır olmalı, saat donmalı.

**İyi:** sıfırdan yarışa ekip işi 3 dakikadan kısa. Oyuncu ekip menüsüne yanlışlıkla giremiyor. **Kötü:** duruş koşullarından biri bile robotu durdurmuyorsa 7. aşamaya geçme.

## Aşama 7: Telefon

- [ ] Android derle. Yüklemeden önce kullanıcıya haber ver. Robotsuz açılışta sanal robotla `yaris`, kare süresi günlüğe yazılsın.

**İyi:** 60 kare/sn, en kötü %5 kare 22 ms altı, 10 dk'da ısınma uyarısı yok, Türkçe harfler tam, çentik düğmeleri kapatmıyor. **Kötü:** 45 kare altıysa sırayla: kontur geçişini yalnız oyuncu arabasında bırak, kesit görünürlüğünü saniyede 5'e indir, çizim ölçeğini 0,85 yap. Her adımdan sonra ölç.

## Aşama 8: Kapanış

- [ ] Son Windows ve Android sürümü, görüntüler kullanıcıya (`SendUserFile`).
- [ ] `docs/guncel-durum.md`'ye kısa bölüm (öteki dalla çakışmasın diye yalnız sona eklenir), `CLAUDE.md`'deki satır, Beyin.
- [ ] 5. belgedeki robotlu denemeler için kullanıcıdan "hazırım" iste.
