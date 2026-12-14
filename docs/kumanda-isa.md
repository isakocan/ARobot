# Kumanda (gamepad) desteği: deneme notu (İsa için)

Oyun artık Bluetooth Xbox tipi kumandayla oynanıyor: hem turda (sürüş, bakış, aletler) hem menülerde (seçili tuş çerçevesi, A ile basma).
Bilal'in kumandası: Monster Pusat (Xbox düzeni, PC'ye ve telefona Bluetooth ile bağlanıyor).
Kod Bilal'in Mac'inde yazıldı. Mac'te Unity yok, bu yüzden **Unity'de hiç derlenmedi ve kumandayla hiç denenmedi**. Yalnız C# söz dizimi kontrol edildi. Bu notla sen deneyeceksin.

## Hangi dal

`feat/gamepad`. Bu dal `claude/arobot-game-phase-3-4be124`'ün son hâlini (Tılsım madalyonu `9cea5f8` dahil) içeriyor. Yani **Tılsım denemesini de aynı dalda yapabilirsin** (`docs/tilsim-madalyon-isa.md`). İkisi de sorunsuzsa `feat/gamepad`'i oyun dalına birleştiririz.

```
git fetch origin
git switch feat/gamepad
```

## Tuşlar

### Turda (pencere açık değilken)

| Kumanda | Ne yapar | Klavyedeki karşılığı |
|---|---|---|
| R2 | Gaz (ileri): ne kadar basılırsa o kadar hız | W |
| L2 | Geri: ne kadar basılırsa o kadar hız | S |
| R2 + L2 birlikte | Robot durur | |
| Sol çubuk (yalnız sağ-sol) | Dönüş: ne kadar itilirse o kadar keskin | A / D |
| Sağ çubuk | 360° bakış: ne kadar itilirse o kadar hızlı | Q / E |
| R3 (sağ çubuğa bas) | Bakışı ortaya döndür | R |
| A | KULLAN / bağlam tuşu (Saklan, Kapı, Al...). Tamir ve yakalamada basılı tut | Boşluk |
| X | Far | F |
| Y | Fotoğraf | C |
| LB / RB | Önceki / sonraki eşya yuvası (1→2→3→1) | 1-2-3 |
| D-pad ← ↑ → | 1. / 2. / 3. yuvayı doğrudan seç | 1-2-3 |
| Back (iki kare) | Defter aç/kapat | Tab |
| Start (üç çizgi) | Menü aç/kapat | Esc |
| B | Açık pencereyi kapat | Esc |

Tanıtım ekranında A = "Devam".

### Menülerde ve ofiste

- Seçili tuşun çevresinde yanıp sönen kehribar çerçeve olur.
- **D-pad ya da sol çubuk:** seçim o yöndeki en yakın tuşa geçer. Basılı tutunca tekrarlar.
- **A:** seçili tuşa basar. **B:** pencereyi kapatır.
- Pencere açılınca ana (kehribar) tuş seçili gelir, örneğin menüde DEVAM ET. KAPAT en son seçilir.
- **İlk basış yalnız çerçeveyi gösterir**, bir şeye basmaz. Ekrana dokununca ya da fareyle tıklayınca çerçeve gizlenir.
- **Uzun listeler** (raporlar, posta): seçim aşağı inince liste kendiliğinden kayar. Tuşu olmayan uzun yazıları sağ çubuk kaydırır.
- **Ses çubuğu:** seçiliyken sağ/sol sesi %5 değiştirir. Ses %0'dayken sola basınca SESSİZ tuşuna geçer.
- **Defter:** LB / RB sekme değiştirir.

### Hassasiyet ve güvenlik

- **Ölü bölge** (bunun altındaki hareket sıfır sayılır): tetikler %5, dönüş %10, bakış %12. Dönüşte ortaya yakın yerde biraz daha ince ayar var (eğri 1,3).
- **Kumanda koparsa ya da kapanırsa** sürüş sıfırlanır, robot durur. Menü ya da defter açıkken de robot durur.
- Kumandayla sürmeye başlanınca oto-tur kapanır, tıpkı ekrana dokununca olduğu gibi.
- **Titreşim:** kol bağlıyken yalnız kol titrer, telefon sessiz kalır. PC'de Xbox kumandada çalışır. Android'de çoğu Bluetooth kumandada kol titreşimi çalışmaz; o zaman telefonda kol bağlıyken hiç titreşim olmaz.

## `oyun-kararlar.md` ile farklar

Senin 14 Ara'da yazdığın gamepad kararı ile Bilal'in seçtiği düzen birkaç tuşta farklıydı. **Bilal kendi düzeninde kalmaya karar verdi** ve `oyun-kararlar.md` (Arayüz bölümü, Gamepad maddesi) buna göre güncellendi:

| Konu | Eski karar (PlayStation adlarıyla) | Yeni karar (Xbox adlarıyla) |
|---|---|---|
| Far | Üçgen (Xbox'ta Y) | X |
| Fotoğraf | Kare (Xbox'ta X) | Y |
| Defter | Yuvarlak (Xbox'ta B) | Back |
| Pencereyi kapat / geri | Yuvarlak | B |
| Yuva | L1 / R1 döngü | LB / RB önceki / sonraki, ayrıca D-pad ← ↑ → doğrudan |

Kararın geri kalanı da kodda:

- **Vites yok:** kumandayla sürerken R2 tam basılınca robotun en yüksek hızı (hızlı vitesle aynı, yükseltme ve hasar dahil). Ses yarıçapı ve pil tüketimi vitese bağlı olduğu için vites tetiğe göre kendiliğinden seçilir: hızın %35'ine kadar yavaş, %70'ine kadar normal, üstü hızlı. Ekrandaki vites tuşu da bunu gösterir. Dokunarak ya da klavyeyle sürülünce eski vites düzeni geri gelir (kumandanın son seçtiği vitesten devam eder).
- **Titreşim:** kol bağlıyken yalnız kol titrer, telefon sessiz. Kol çıkınca telefon kendi titreşimine döner.

## Neler eklendi / değişti

| Dosya | Ne |
|---|---|
| `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/OyunGirdisi.cs` | **Yeni.** Kumandayı tek yerden okur: sürüş, bakış, tuşlar, menü gezinme yönü, titreşim. Bütün ölü bölge ve hız sayıları en üstte. |
| `.../Uygulama/StillhouseGezinme.cs` | **Yeni.** Menüde gezinme: seçilebilir tuş listesi, yön seçimi, çerçeve, liste kaydırma. |
| `.../Uygulama/StillhouseArayuz.cs` | Sürüşe, bakışa, far/foto, yuva, KULLAN, Defter/Menü kısayollarına kumanda eklendi. `Tik()` ve `Basili()` gezinmeye bağlandı. Titreşim kumandaya da gidiyor. |
| `.../Uygulama/StillhouseUygulama.cs` | Uygulama durunca ya da kapanınca kumanda titreşimi kesilir. |
| `.../Uygulama/TurOyunu.cs` | `KumandaSurus`: kumandayla sürülürken en yüksek hız robotun en yükseği, vites tetiğe göre seçilir. |
| `unity/Assets/_Project/Scripts/Stillhouse/RobotDurumu.cs` | `EnYuksekHizMsn()` ve `VitesiHizaGoreAyarla()` eklendi. Hız hesabı tek yerde kaldı, sayılar değişmedi. |
| `unity/ProjectSettings/ProjectSettings.asset` | `androidGamepadSupportLevel: 0 → 1` ("gamepad destekler"). |

Nasıl çalışıyor: oyundaki her tıklanabilir şey zaten `Tik(r)`'ten geçiyor. Her kare `Tik`'e gelen dikdörtgenler "seçilebilir" listesine yazılıyor. A basılınca `Tik` seçili dikdörtgen için `true` dönüyor. Yeni bir pencere eklenirse kendiliğinden kumandayla gezilebilir olur.

Yeni dosyaların `.meta` dosyaları Mac'te elle üretildi (rastgele GUID). Unity bunları olduğu gibi kabul etmeli.

## Adım adım deneme

1. **Dalı çek, Unity'yi aç.** Console'da kırmızı derleme hatası olmamalı. Hata varsa büyük ihtimalle `OyunGirdisi.cs` ya da `StillhouseGezinme.cs`'tedir. Hatayı Bilal'e at.
2. **Kumandayı bağla.** Windows Bluetooth ayarlarından eşleştir. Kumandada mod düğmesi varsa X-input'u seç.
   - `Window > Analysis > Input Debugger` aç. Kumanda listede görünmeli. Çift tıklayıp R2/L2'ye bas: `rightTrigger` / `leftTrigger` 0'dan 1'e çıkmalı.
3. **Robotsuz sürüş:** Play → bağlantı ekranında **SİMÜLASYON EV**. Kontrol listesi:
   - [ ] R2'ye yavaşça basınca robot yavaşça, tam basınca hızlı gidiyor. Ekrandaki vites tuşu tetiğe göre YAVAŞ → NORMAL → HIZLI değişiyor.
   - [ ] Vites tuşu NORMAL'deyken bile R2 tam basılınca robot hızlı vites hızına çıkıyor.
   - [ ] L2 geri gidiyor. R2 + L2 birlikte robotu durduruyor.
   - [ ] Sol çubuk sağa-sola döndürüyor. Hafif itince hafif dönüyor. Çubuk bırakılınca dönüş tam duruyor (kendi kendine kayma yok).
   - [ ] Sağ çubuk etrafa bakıyor. Yukarı itince yukarı bakıyor. R3 ortaya döndürüyor.
   - [ ] A: KULLAN / Saklan / Kapı çalışıyor. Tamirde basılı tutunca dolum ilerliyor.
   - [ ] X far, Y fotoğraf, LB/RB ve D-pad yuva değiştiriyor.
   - [ ] Back defteri, Start menüyü açıp kapatıyor. B açık pencereyi kapatıyor.
   - [ ] Sürerken kumandayı kapatınca (ya da Bluetooth'u kesince) robot hemen duruyor.
   - [ ] Titreşim: fotoğraf çekince ya da tılsım yaklaşınca kumanda kısa titriyor ve sonra duruyor (sürekli titremiyor).
   - [ ] Kumanda bağlıyken telefon titremiyor. Kumanda kapatılınca telefon yine titriyor (telefon denemesinde).
4. **Menüler:**
   - [ ] Start ile menü açılınca DEVAM ET seçili. D-pad ile aşağı inince ses çubuğuna, sonra İŞİ BIRAK'a geçiyor.
   - [ ] Ses çubuğunda sağ/sol ses değiştiriyor.
   - [ ] Defterde LB/RB sekme değiştiriyor. Defterdeki tuşlar arasında gezilebiliyor.
   - [ ] Ofis ekranında (iş seçme, hazırlık, market, raporlar, posta) bütün tuşlara gidilebiliyor. Raporlar listesinde aşağı inince liste kayıyor.
   - [ ] Fareyle tıklayınca çerçeve kayboluyor, kumandaya basınca geri geliyor.
5. **Gerçek robotla:** önce düşük viteste, robotun önü açıkken dene. Robot, kumanda bırakılınca durmalı.
6. **Telefon (S21+):** `StillhouseSahneKurucu.Android` ile APK'yı al. Kumandayı telefonun Bluetooth ayarlarından eşleştir. Aynı 3. ve 4. adım listelerini dene. Telefonda en çok şuna dikkat et: **R2 / L2 gaz veriyor mu?** (Bazı kumandalar Android'de tetikleri farklı kanaldan gönderir.)

## Sorun çıkarsa

| Ne görüyorsun | Muhtemel neden | Ne yap |
|---|---|---|
| Kumanda hiç tepki vermiyor | Kumanda Xbox olarak tanınmadı | Input Debugger'da hangi aygıt olarak görünüyor bak. Kumandanın modunu değiştir (X-input). |
| Telefonda R2/L2 çalışmıyor ama çubuklar çalışıyor | Tetikler farklı eksenden geliyor | Telefonu USB hata ayıklamayla Unity'ye bağla, Input Debugger'da R2'ye basınca hangi kontrolün değiştiğini Bilal'e yaz |
| Robot kumandaya dokunmadan yavaşça dönüyor | Çubuk tam ortaya dönmüyor (kayma) | `OyunGirdisi.cs` → `DonusOluBolge` 0,10 → 0,15 |
| Dönüş çok sert ya da çok yumuşak | | `DonusEgrisi` (1 = düz orantı, büyüdükçe orta kısım daha yumuşak) |
| Bakış çok hızlı ya da yavaş | | `BakisYawHizi` (150) / `BakisPitchHizi` (90) |
| Sağ çubukla yukarı itince aşağı bakıyor | Yukarı/aşağı işareti ters | `StillhouseArayuz.cs` → `BakisSurukleCiz` içinde `pitch + pb.y` → `pitch - pb.y` |
| Menüde çerçeve beklenmedik tuşa atlıyor | Yön seçimi o düzende yanlış komşuyu buluyor | Hangi ekran olduğunu yaz. Ayar `StillhouseGezinme.cs` → `OdakTasi` (`yan * 2.5f`) |
| Bir tuş hiç seçilemiyor | O tuş `Tik()` kullanmıyor (ör. sürüklenen kontrol) | Hangi tuş olduğunu yaz |
| A'ya bir kez basınca iki şey oluyor | Aynı karede iki yer A'yı okuyor | Hangi ekranda olduğunu yaz |
| Vites çok erken ya da geç değişiyor | Eşikler | `RobotDurumu.VitesiHizaGoreAyarla` (0,35 / 0,70) |
| Kumanda durmadan titriyor | Titreşim durdurulmadı | Oyunu kapatınca durur. Hangi olaydan sonra başladığını yaz. |

## Yapılmayanlar

- Ekranda kumanda tuş ipuçları (ör. FAR'ın üstünde "X" simgesi).
- PC'de bir yazı alanına (Wi-Fi şifresi) A ile girilince kumandayla çıkılamıyor. Klavyede Enter/Esc gerekiyor. Telefonda dokunmatik klavye kapanınca çıkılıyor.
- Otomatik test yok.

Sonuçları (geçen ve geçmeyen maddeler) Bilal'e yaz. Hepsi geçerse `feat/gamepad` oyun dalına birleştirilir.
