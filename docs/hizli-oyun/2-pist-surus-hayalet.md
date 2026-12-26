# Pist, sürüş yardımı, rakip, hayalet, akıcı görüntü

`tools/hizli_oyun/pist_dene.py` bu belgedeki kuralların çalışan hâlidir. C# karşılığı aşama 1'de yazıldı ve sonra ayarlandı. **Sayılarda geçerli olan `Ayarlar.cs`'tir**, Python örneği eski hızladır.

Eksenler oyunla aynı: yer düzlemi (x, z), metre. `yaw` derece, 0 = +z, artınca **sağa** döner. İleri yön `(sin yaw, cos yaw)`. Pistin teğeti `t = (tx, tz)` ise sağ normali `n = (tz, −tx)`. Yan konum `d` sağa artı. Teker farkı `sol − sağ` artı ise robot sağa döner. Her şey ID 0 işaretinin çerçevesindedir.

## 1. Pist çizme (keşif turu, pist yokken ilk oyuncu ya da ekip)

1. Ekip robotu ID 0'ın önüne koyar. Keşif turu BAŞLAT ile (pist yokken) ya da ekip menüsündeki "Yeniden çiz" ile açılır. `ArucoKonumlayici.TurHaritasiniSifirla()` **yalnız burada** çağrılır.
2. Serbest sürüşle (çubuk dönüş, GAZ ileri, en çok 0,30 m/sn) odada bir halka çizilir. Bu sırada bütün işaretler de okunmuş olur. Ekranda sürülen yol parlak çizgi olarak uzar.
3. Her yeni pozda nokta eklenir (son noktadan 5 cm uzaksa ve `PozGuveni01 ≥ 0,5` ise).
4. Yol 5 m'yi geçip başlangıca 45 cm yaklaşınca tur kapanır: yaklaşma sürdükçe beklenir, uzaklaşmaya başlayınca en yakın noktada kesilir.
5. Pist hesaplanır, yerden kalkarak belirir. "Kullan" ya da "Yeniden çiz".

**Çıkarma:** 5 cm eşit aralık → küçük ilmekleri sil (kendini kesen yerde kısa parça atılır) → 600 tekrar yumuşatma (dar yerde güçlü, çizilen yoldan en çok 10 cm uzaklaşır) → 15 cm'lik son yumuşatma → 5 cm eşit aralık.

**Reddet:** kapanmadıysa "Başladığın yere dön", toplam 5 m altı "Pist çok kısa", 25 m üstü "Pist çok uzun", pistin iki ayrı kolu 60 cm'den yakınsa (yollar üst üste biner) "Yol çok dar, biraz daha açık geç".

**Ekibe söylenecek tek kural (ekranda çizimle):** robotun iki yanında en az **30 cm** boşluk kalsın. Benzetimde robot çizilen yoldan en çok 25 cm uzaklaştı.

Pist nesnesi her 5 cm için orta nokta, teğet, normal, yarıçap (±20 cm'den) ve hız sınırı tutar. Pist genişliği 58 cm (orta çizgiden ±29 cm).

### Düz pist (dar yer, 25 Ara)

Koridor gibi halka çizilemeyen yerde düz git, dön, aynı yoldan gel. Kod `Pist/DuzPist.cs`.

- **Algılama:** başlangıçtan en uzak nokta uçtur (en az 1,1 m). Dönüş yolunun gidiş yoluna uzaklığının ortancası 60 cm'den azsa pist düzdür. Bu yol eskiden "Yol çok dar" diye reddediliyordu. 5 m şartı burada aranmaz, ekranda "Düz pist! Aynı yoldan kapıya dön" yazar.
- **Çizgi:** iki kolun ortası alınır. Sapma 20 cm'den azsa cetvel gibi düz, çoksa hafif kıvrımlı tek çizgi olur. Başlangıç ucu kapının 45 cm gerisidir (robot oradan başladığı için boş).
- **Döngü:** `S` yine kapalı bir döngüdür, ama robotun değil ekrandaki arabanın yoludur: gidiş, uçta 44 cm yarıçaplı yarım daire, dönüş, yarım daire. Böylece altın, sıralama, tur ve hayalet değişmeden çalışır.
- **Uçta dönüş:** robot uca 9 cm (artı hızın 0,2 katı) kala durur, GAZ basılıyken yerinde sağa 180° döner (~2,3 sn, 1,35 rad/sn). Son 70 cm'de önü kapanırsa duvara dayanmadan orada döner. GAZ bırakılınca durur. Araba yayı çizerken burnu yayın yönüne bakar.
- **Yer:** çizginin iki yanında 30 cm, uçlarda 58 cm yarıçaplı dönüş alanı kadar boşluk. Yol yuvarlağa 50 cm yarıçapla genişleyerek açılır, kenar taşı kesilmez (`PistAgi.DonusAlanlari`).
- **Kayıt:** `PistKaydi.kol` doluysa düz pisttir, eski kayıtlarda boştur.

### Uygulama yeniden açılınca

Konum motoru öğrendiği işaretleri kapatınca unutur, ID 0 çerçevesi aynı kalır. Bu yüzden açılışta:
- Kayıtlı pist yüklenir, robot ID 0'ı görecek yere konur.
- **Isınma turu** istenir: yardımla 0,22 m/sn tek tur, GAZ ekipte. Yol boyunca öteki işaretler yeniden öğrenilir.
- Tur bitince işaretlerin yeri pistle birlikte kaydedilenle karşılaştırılır. Hepsi 15 cm içindeyse "Pist hazır". Biri daha çok oynadıysa adı söylenir: "3 numaralı işaret yerinden oynamış". Düzelt ya da yeniden çiz.

## 2. Pistte neredeyim

Her yeni pozda robotun pist üzerindeki yeri `s`, son yerin 20 cm gerisi ile 60 cm ilerisi arasındaki en yakın noktadır. Toplam yol `S` bu farkların toplamıdır, tur `S / pist boyu` ile sayılır. Yan uzaklık 50 cm'yi 1 sn boyunca geçerse bir kez bütün pistte aranır, `S` aynı turun içinde kalacak biçimde düzeltilir.

**Oyuncunun yeri:** `S_araba = S + 0,44 m`, `d_araba` oyuncunun tuttuğu şerit (robot birazdan oradan geçer). Robot şeritten 24 cm'den çok ayrıysa araba robotun gerçek yanındadır. 44 cm arabanın çizildiği uzaklıktır, altın tam arabanın üstünden geçerken toplanır. İkisi tek sabittir (`ArabaIleri`).

## 3. Sürüş yardımı

Her yeni pozda (15 Hz):

```
hız      = 0,31 (hızlandırıcı +0,065, nitro +0,065, ikisi 0,44, 5 altın +0,02, ısınma 0,22, engele çarpınca 1,8 sn durur)
serit    = çubuğun istediği yere 0,24 m/sn ile gider (en çok 17 cm, araba robottan en çok 28 cm ayrılır, `SeritTutus.cs`)
ileri    = 0,22 + 0,35 × hız         (metre, bakılan nokta)
hedef    = orta(s + ileri) + n · serit
a        = hedefin robota göre açısı (−180..180)
rv       = önümüzdeki 50 cm içindeki en küçük yarıçap
v        = hız × min(1, rv / 0,50),   en az 0,14
|a| > 55° ise v = 0 ve w = ±1,1 rad/sn (yerinde dön), değilse w = 2 · max(v, 0,16) · sin(a) / ileri, en çok ±1,3
D        = işaret(w) · ( |w| / k + e · min(1, |w| / 0,25) )        (dönüş tablosunun tersi)
sol = v + D/2, sağ = v − D/2, büyük olan 0,44'ü aşarsa ikisinden de fazlası çıkarılır
```

**Teker hızından komuta** (15 Ara kayıtlarından ölçüldü, arası düz çizgi, işaret korunur, 0,03 altı sıfır):

| m/sn | 0,17 | 0,24 | 0,28 | 0,32 | 0,42 | 0,44 |
|---|---|---|---|---|---|---|
| komut (0-255) | 45 | 100 | 120 | 160 | 200 | 255 |

`DriveCommand(sol/255, sağ/255)`, `PwmLimit = 1`.

**Pil düzeltmesi yalnız oyunda:** düz yerde (`rv > 1 m`, nitro yok) hedef hız / ölçülen hız oranının 5 sn'lik ortalaması alınır, 0,85-1,2 arasına sıkıştırılıp iki tekerin hızına çarpılır. Böylece pil azalınca sıradaki oyuncu haksızlığa uğramaz.

**Dönüş ayarı (isteğe bağlı, ekip menüsü, ~40 sn):** varsayılan `k = 3,5`, `e = 0,25` gerçek kayıtlardan ölçüldü (7. bölüm) ve her üç robot varsayımında da turu bitirdi, yani ayar şart değildir, yalnız turu hızlandırır. Ayar: GAZ basılıyken sırayla sağa ve sola, `v = 0,16`'da `D` = 0,30 / 0,45 / 0,60 ve yerinde `D` = 0,40 / 0,56 / 0,70. Her biri 1,6 sn, son 1,0 sn'nin ortalama dönüş hızı ölçülür. `w = k · max(0, D − e)` eğrisine en küçük kareyle `k` (1,5-10) ve `e` (0-0,5) bulunur, kaydedilir. 1,5 m boş alan ister.

### Duruş koşulları (sıra önemli)

1. GAZ basılı değil → dur.
2. Bağlantı yok ya da `IsWeak` → dur, duraklat, "Robot bağlantısı zayıf".
3. `SonGozlemYasi > 1,5 sn` ya da `KonumKilitli` değil → dur, duraklat, "İşaret aranıyor". 0,7-1,5 sn arası: hız en çok 0,16. 5 sn sürerse robot son bilinen yönde **kendisi dönmez**, ekibe "Robotu piste koy" yazılır.
4. `CarpismaFreniAktif` → ileri hız 0 ama dönüş serbest. `|a| < 15°` iken 1 sn sürerse duraklat, "Önün kapalı". (Duvara bakan virajda fren açılabilir, robot dönünce kendiliğinden söner.)
5. Uygulama arka plana geçti → dur.

Duraklatma: yarış saati, rakipler, hayaletler, Yakala süresi birlikte donar.

### Yarış sonunda

Bitişten sonra GAZ basılıysa robot başlangıç çizgisinde durur (ölçülen: 5-8 cm ilerisi), yani sıradaki oyuncu aynı yerden başlar. Sıradaki yarışta `s` −0,1 ile +0,6 m arasında değilse geri sayımdan önce "GAZ'a bas, başlangıca dönülüyor" (0,22 m/sn). Süre BAŞLA ile başlar, yarış `S_araba` pist boyu × tur sayısına ulaşınca biter.

## 4. Rakipler

`v = hız sınırı(S) × verim × kişilik × denge × (1 + 0,05 · yavaş dalga)`. Hız sınırı oyuncununkiyle aynı formül. `verim` = gerçek robotun ölçülen hızı / hız sınırı, 5 sn'lik ortalama, 0,5-1,05 arası (ilk değer 0,87). Böylece robot yavaşsa rakip de yavaştır. Kişilik: Turbo 1,16, Fıstık 1,07 (oyuncunun altın ve nitro kazancı `verim`e girmediği için 1'in üstünde). Denge oyuncuyla fark ±1,2 m'yi aşınca ±%6, yumuşak geçişli. Yan konum yavaş dalga ±15 cm, 60 cm önündeki engelden kaçar, oyuncuyla üst üste gelirse 16 cm yana açılır. Son 5 m'de denge kapanır, yarış dürüst biter.

## 5. Hayalet

Saniyede 15 kez şu kaydedilir: yarış saati (duraklamalar çıkarılmış), `S_araba`, `d_araba`, durum bitleri (1 nitro, 2 takla, 4 kıvılcım). Dünya konumu kaydedilmez: pist üzerindeki yer kaydedildiği için hayalet hep pistin üstünde kalır, haritanın birkaç santim oynaması onu kaydırmaz.

Oynatma: yarış saatine göre iki kayıt arası düz ara değer. Fark yazısı: oyuncunun şu anki `S_araba`'sına hayaletin **hangi anda** geldiği ikili aramayla bulunur, fark = yarış saati − o an.

Hangi hayaletler: aynı `pistId`, aynı tur sayısı, aynı `kural` içinden en kısa süreli ve en son bitiren (aynı kayıtsa bir tane). Yarıda bırakılan yarış kaydedilmez. Pist başına en yeni 20 koşu ve en iyi koşu tutulur, gerisi silinir.

## 6. Dosyalar

`Application.persistentDataPath/hizli/` altında, `JsonUtility` ile, önce `.yeni` yazılıp adı değiştirilir (yarım dosya kalmaz).

| Dosya | İçerik |
|---|---|
| `pist.json` | `surum, pistId (noktaların özetinden 8 harf), tarih, noktalar[x,z], isaretler[id,x,z]` |
| `donus.json` | `k, e, tarih` |
| `oyuncular.json` | liste: `ad, para, acik[], takili{araba,surucu,iz,sapka,korna}, yakalanan[]` |
| `kosular/<pistId>/<tarih>_<ad>.json` | `kural, ad, sure, turSuresi[], turSayisi, altin, takili, t[], s[], d[], b[]`. `kural` = `Ayarlar.KuralSurumu`, hız, altın, engel ya da nitro sayısı değişince elle bir artırılır |
| `yakala.json` | en iyi 20: `ad, para, adet, tarih` |

Ad karşılaştırması baş ve son boşluk atılıp Türkçe kültürle küçültülerek yapılır ("İsa" = "isa"). Dosya adında yalnız harf ve rakam kalır. Yalnız takma ad ya da ilk ad istenir, başka kişisel bilgi tutulmaz, veri telefondan çıkmaz.

## 7. Masaüstünde ölçülenler (17 Ara 2026, benzetim)

Benzetimde poz 160 ms eski, 1,5 cm ve 0,8° gürültülü, komut 100 ms gecikmeli, motor rampası 320 ms. Dönüş için üç varsayım: kaymasız ideal robot, orta, ve 15 Ara kayıtlarındaki iki ölçüme oturan en zor robot (`k = 8,3`, `e = 0,42`). **Gerçek robot orta tipe benziyor:** yedi gerçek kayıttan 164 parça (işaretin %97 göründüğü yerler) `w = 3,49 · max(0, D − 0,25)` eğrisine 1-10°/sn hatayla oturdu. Yerinde dönüşte 65-69°/sn, giderken iç teker ters dönerken 53°/sn (yalnız 5 örnek), iç teker ileriyken 10°/sn. Giderken dönüşün örneği az, bu yüzden 5. belgedeki dönüş ayarı yine yapılacak.

| Pist | Boy | 0,33 m/sn'de tur (ideal / orta / zor) | Şerit hatası, 100'de 95'i |
|---|---|---|---|
| Dikdörtgen 2,4 × 1,8 m | 7,4 m | 27 / 28 / 33 sn | 10 / 11 / 16 cm |
| L oda | 9,1 m | 33 / 34 / 41 sn | 10 / 11 / 17 cm |
| Dar 3,4 × 0,9 m | 7,6 m | 29 / 30 / 36 sn | 11 / 12 / 20 cm |
| Fasulye | 7,6 m | 27 / 28 / 33 sn | 10 / 10 / 17 cm |

Hepsi varsayılan dönüş değeriyle. Robotun dönüşü yanlış bilinse bile dikdörtgen pistte dokuz birleşimin hepsinde tur tamamlandı (`--yanlis-tablo`). Tahmini tur süresi = Σ 0,05 / hız sınırı × **1,15**, bir tur atılınca ölçülen süre kullanılır. Bütün tur nitro basılsa bile tur yalnız %4-10 kısalıyor (viraj sınırlıyor), yani kazanç düz yerde harcamakta. Bu bilerek böyle, hız hissini görüntü verir.

Yumuşatmadan sonra en dar yarıçap 29-37 cm çıktı. 45 cm hedefi tutmadı ama robot dönebildi.

## 8. Akıcı görüntü (`Goz`)

### Neden titriyordu

Robotun konumu ve görüntüsü saniyede ~15 kez geliyor, ekran saniyede 60 kez çiziliyor. Kamera yalnız yeni konum gelince yürüdüğü için dört karenin üçü donuk, biri sıçramaydı. Konum gürültüsü suçlu değil: robot dururken oynama yalnız ~1 mm.

### Çözüm: göz, robottan ayrı akar

Sınıf hazır: `tools/hizli_oyun/denge/Goz.cs`. Yaptığı iş:

1. **Hız** son dört **ölçülen konumdan** bulunur (en çok 0,6 m/sn ve 120°/sn). Motor komutu kullanılmaz.
2. Yeni konum gelene kadar göz bu hızla en çok **0,10 sn** yürütülür, üstüne 0,12 sn'lik yumuşatma. Konum kesilirse kendiliğinden durur.
3. **Bakış pistin yönüdür:** robotun 60 cm ilerisindeki yol noktasına bakar (yan yerin 0,7 katı eklenir), 0,30 sn yumuşak. Robotun burnundan en çok 35° ayrılır. Robotun yalpası, şerit değiştirirken dönmesi ve köşede yerinde dönüşü ekrana geçmez.
4. Küçük araba gövdesi ekranda robotun gerçek yönünü gösterir: gövde açısı = (robot yönü − bakış) × 0,6, en çok ±18°. Virajda araba hafif yan durur, kayıyor gibi görünür.

**Ölçülen (yedi gerçek kayıt, 60 karelik ekran):**

| Yöntem | Kare başı hız sıçraması, mm/sn (ortalama / en kötü %5) | Dönüş sıçraması, °/sn | Gerideliği |
|---|---|---|---|
| eski | 687 / 3065 | 9,0 / 45 | 15 mm |
| yalnız yumuşatma 0,15 sn | 22 / 54 | 0,4 | 67 mm |
| hız + yumuşatma 0,08 sn | 21 / 76 | 0,7 / 3,1 | 26 mm |
| **hız + yumuşatma 0,12 sn (seçilen)** | **13 / 44** | **0,5 / 2,2** | 41 mm |

Sanal robotla bütün yarış boyunca: hız sıçraması 12 / 34, dönüş sıçraması 0,3 / 0,9, gidilen yol ekran ortasından en çok (%95) 8° yanda, eskide 25°. Kaynaklar 6. belgede.

### Gerçek robotta görüntüyü de kaydırmak (`Yansitma`)

Sanal odada sahne zaten her karede çizilir, göz yeter. Gerçek robotta video karesi 15 Hz gelir, göz ilerleyince **son kare de yeni yerden bakılmış gibi** çizilmelidir, yoksa pist zeminde kayar.

Yöntem: son kare düz bir küreye değil, **gerçek ölçülü bir kutuya** kaplanır (zemin ve 2,5 m uzakta yuvarlak duvar). Kamera bu kutunun içinde birkaç santim yürüyünce zemin doğru akar. Gerçek kayıtta 44 kare çiftinde ölçüldü: zemin farkı 12,9 → 5,8, üst yarı 7,4 → 5,3. Yalnız dönüşü düzeltmek işe yaramıyor (12,9), yani ilerleme şart. Ekran videosunda donuk kare %83 → %0, zeminin dikey sıçraması 1,16 → 0,17 piksel.

`ARaki/DualFisheye` gölgelendiricisi köşe konumunun yalnız **yönünü** okur, bu yüzden `_Project`'te hiçbir şey değişmez, yalnız ağ değişir:

1. `canli.Kur(...)` çağrıldıktan **sonra** kürenin `MeshFilter.sharedMesh`'i `Yansitma.Ag()` yapılır, `localRotation = identity`, `localScale = 1`. Ağ: merkezde kamera, zemin diski `y = −0,189` yarıçap 2,5, duvar silindiri `−0,189 … 2,3`, tavan diski 2,3. 64 dilim. `mesh.bounds` 1000 m (kamera dışına düşüp kaybolmasın). Gölgelendirici iki yüzü de çizer.
2. Video karesi sunulunca (`KareSunuldu`) `aruco.SonucUygula(sonuc)` başarılıysa `kare = (aruco.Konum, aruco.YawDerece)` saklanır ve `goz.Poz(...)` çağrılır. Başarısızsa kare yine değişmiştir: `kare` son ölçülen hızla, son konumdan geçen süre kadar (en çok 0,10 sn) ilerletilir, `goz.Poz` çağrılmaz.
3. Her ekran karesinde, `goz.Guncelle`'den sonra:

```csharp
Vector2 f = goz.Konum - kare.yer; float a = kare.yaw * Mathf.Deg2Rad;
var yerel = new Vector3(f.x * Mathf.Cos(a) - f.y * Mathf.Sin(a), 0f, f.x * Mathf.Sin(a) + f.y * Mathf.Cos(a));
canli.BakisYaw = Mathf.DeltaAngle(kare.yaw, goz.Yaw);
canli.KonumAyarla(goz.Konum, kare.yaw);
yakalama.localPosition = Vector3.ClampMagnitude(yerel, 0.25f);   // canli.transform.Find("OnKameraYakalama")
```

Derinlik modeli aynı görüntüyü ve aynı kamera konumunu okuduğu için kendiliğinden tutarlı kalır. `KonumAyarla`'dan sonra ana kameranın görüş açısı yeniden 88° yapılır.

**Sıçrama:** yeni konum gözden 40 cm'den uzaksa ekran 0,1 sn'de kararır, `goz.Sifirla()`, `goz.Poz(...)`, 0,1 sn'de açılır.

**İyi:** kayıtla denemede pist çizgisi halının desenine yapışık, iki kare arasında ikisi birlikte kayar. **Kötü ve çaresi:** pist halının üstünde kayıyorsa yön işareti terstir (`yerel`'in sağ ve ileri bileşenini ayrı ayrı sıfırlayıp dene). Her yeni karede görüntü geri zıplıyorsa `kare` bir kare geç güncelleniyordur. Yakın dolap esniyorsa `KonumSure` 0,12 → 0,08.

### Çarpışma freni hangi yöne bakıyor

`DerinlikGorunurlukSistemi`'nin freni görüntünün ortasındaki banda bakar. Bakış artık burun yönü olmadığı için iki yoklama birleştirilir, **biri bile kapalı derse** ileri hız sıfırdır (dönüş serbest):

1. `CarpismaFreniAktif` (pistin gittiği yön).
2. Burun yönünde 35, 45 ve 55 cm ilerideki üç nokta için `CanliDerinlikAcikMi(nokta, 0,14)`. Üçünden ikisi 0,3 sn boyunca kapalıysa fren. Bakış burundan 15°'den az ayrıysa bu yoklama atlanır, birinci zaten oraya bakıyordur.

35° sınırı burnun hep kadrajda (±47°) kalması içindir, büyütülmez. Robotla denenmeden bu kural "çalışıyor" sayılmaz (5. belge, 6. sıra).
