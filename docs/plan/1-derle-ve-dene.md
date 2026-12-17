# 1. Derleme ve toplu deneme

Amaç: son iki günde yazılan kodun tamamını ilk kez çalışır hâlde görmek. Burada yeni özellik yazılmaz, yalnız kusur bulunur ve toplu düzeltilir.

## 1.1 İlk derleme

1. `bash tools/oyun_deneme/hizli_kontrol.sh` ve `dil_kontrol.py` (17 Ara 17:25'te ikisi de temizdi).
2. Kullanıcının oyunu açık mı bak (`tasklist | grep -i stillhouse`). Açık olsa da `deneme` klasörüne derleme ona dokunmaz.
3. `bash tools/oyun_deneme/derle.sh windows deneme`. Beklenen son satırlar: `cikis 0` ve `Build Finished, Result: Success`.
4. `git checkout -- unity/ProjectSettings/ProjectSettings.asset`
5. `grep kameraYukseklikM unity/Assets/_Project/Scenes/Stillhouse.unity` iki satırda da `0.189` göstermeli (sahneyi derleme yeniden kurar).

Hata çıkarsa: `error CS` satırını düzelt. `Shader error` büyük olasılıkla `ARakiOrtam.hlsl` ya da `StillhouseTilsimMadalyon.shader` içindedir. Ses ya da görsel içe aktarma uyarısı derlemeyi durdurmaz ama adını kusur listesine yaz.

Derleme temizse Unity'nin ürettiği yeni `.meta` dosyalarını da ekleyip commit et.

## 1.2 Toplu deneme

Koşuları bu sırayla arka arkaya, arka planda çalıştır (aynı anda iki oyun açma, ölçümler bozulur): `tur` → `tur -telefon` → `tur -dil en` → `egitim` → `huylar` → `yaratik` → kayıt tekrarı. Bir koşu biter bitmez onun görüntülerine bak, öbürü koşarken kusurları yaz.

Her koşunun sonunda "hata sayisi: 0" beklenir. Sıfır değilse `oyun.log` içinde ilk `Exception` ve altındaki satırları oku, o düzeltilmeden görüntülere güvenme.

Görüntüleri üçer dörder `kolaj.py` ile yan yana koyup bak, kuşkulu olanı tek başına aç.

### `tur` (1600×900) ve `tur -telefon` (1600×720)

Bütün ekranlarda aranacak ortak kusurlar: kutudan taşan ya da üst üste binen yazı, kesilen cümle, arkasındaki eşyanın göründüğü yarı saydam panel, bozuk oranlı fotoğraf, hizasız satır, okunmayacak kadar küçük yazı (telefon görüntüsünde 1600 pikselde harf boyu 14 pikselden küçükse küçüktür).

| Görüntü | İyi hâli | Kötüyse nereye bak (`U/`) |
|---|---|---|
| `01_acilis`, `03_tanitim` | Yazılar kısa, hiçbir yerde "1 dakikalık" yok | `BaglantiEkrani`, `TanitimEkrani` |
| `04_ofis_3b`, `04b_ofis_baska_gun` | Masa, etiketler, üstte seviye ve bakiye. Duvarda mantar pano ve dört çizim (`2-gelistirmeler.md` 2.2 ve 2.5) | `OfisEkrani`, `OfisSahnesi.PanoKur` |
| `05b_is_dosyasi` | Evin fotoğrafı, müşterinin adı ve sözü, gecenin hâli, rica ve ücreti. Fotoğraf ezilmemiş | `IslerSekmesi`, `IsDosyasi.cs` |
| `06_ofis_market` | 3B robot solda dönüyor, parçalar sağda | `MarketEkrani` |
| `06b_ofis_ekipman` | Tam **8** kart (2 sıra × 4). Panelin arkasından robot ya da eşya **görünmüyor** | `MarketEkrani` |
| `07_ofis_kitap`, `07b_kitap_elyazisi` | Sol sayfada anlatı ve üç enerji, sağda günlük. El yazısı başka yazının üstüne binmiyor | `KitapIkiSayfaCiz` |
| `07c_posta` ... `07e_posta_yanit` | Posta listesi, fotoğraflı posta, seçilen yanıt. Hiçbir postada kaç dakika sürdüğü ya da pilin kaç dakika gittiği yazmıyor | `PostaSekmesi` |
| `07f_bulunan_esyalar` | Dokuz göz, bulunanlar resimli, iade edilen soluk ve damgalı | `RaporlarSekmesi`, `EsyaDolabi` |
| `09_ayarlar` | DİL tuşu var, satırlar hizalı | `AyarlarKatmani` |
| `10_hazirlik` | Üç yuva ve aletler, seçili olan belli | `HazirlikSekmesi` |
| `11a_dosya_karti` | Tur açılışında dosya kartı ekranın ortasını kapatmadan görünüyor | `DosyaKartiCiz` |
| `11_tur_yeni_hud` | Far geniş ve yumuşak kenarlı, ortası parlatılmamış. Sol altta pirinç madalyon. Tuş adları okunuyor | `TurEkrani`, `SimulasyonEv.FarGuncelle` |
| `11b_foto_baskisi` | Solda hafif eğik polaroid. İçindeki kare net, yaratık görünüyor, robotun burnu görünmüyor | `PolaroidCiz`, `FotoKareYakalaSonra` |
| `11c_cam_catlagi` | Köşeden gelen ince çatlak, ekranın ortası açık | `CatlakCiz` |
| `11d_simsek`, `11e_araba_1`, `11e_araba_2` | `2-gelistirmeler.md` 2.1 | `EvGecesi.cs` |
| `12_yeni_defter`, `13_kapi_portal` | Defterde beş enerji, portalda eşyaların fiyatı | `DefterKatmani`, `KapiKatmani` |
| `14_rapor_fisi` | HESAP bölümünde satırlar hizalı, artı ve eksiler doğru, NET ile uyuşuyor | `RaporMetni`, `HesapSatiri` |
| `14b_rapor_kaset`, `15_kitap_fotografi` | `2-gelistirmeler.md` 2.6 ve 2.3 | `SahaKaseti.cs`, `KitapIkiSayfaCiz` |

**Telefonda ayrıca:** tuşlar en az 100 piksel (2400 genişlikte), kenardaki tuşlar çentik payının içinde, yazılar PC'dekinden iri.

### `tur -dil en`

"cevirisi eksik" 0 olmalı, değilse `eksik.txt`'deki satırları `dil_en.txt`'ye ekle. Görüntülerde: Türkçe kalan kelime, kutudan taşan İngilizce (İngilizce genelde kısa ama "evidence", "containment" gibi kelimeler uzar), bozuk para simgesi.

### `egitim`

Günlükte her adım için `[Egitim] <ad> <sn>` satırı düşer, son satırda `bitti=True` olmalı. Toplam süre 3,5 ile 7 dakika arası iyidir.

- Her `egNN_*.png`'de yalnız **tek** iş anlatılıyor, yazı en çok iki kısa cümle, parlatılan tuş doğru tuş.
- `Kule`, `Bolge`, `Portal`, `Don` adımlarında yerde ışıklı yol var ve duvardan geçmiyor.
- `eg19_hesap`: kazanç ve kesintileri gösteren örnek hesap okunuyor.
- Bir adım 60 saniyeyi aşarsa deneme sürücüsü orada takılmıştır. `EgitimDenemesi` içinde o adımın koluna ve `SahaEgitimi.cs`'te bitiş koşuluna bak. Gerçek oyuncu da takılır mı diye düşün, yalnız sürücüyü düzeltmek çözüm olmayabilir.

### `huylar`

`huylar.txt` sonunda `BITTI` yazar. Beklenen satırlar: Ifrit koru far kapalıyken 1'e yakın, açıkken 0. Kobold tuzun başında ~11 sn. Barghest sakin dönemde görünmez, saldırısı ~1,5 sn. Kikimora robot hareket ederken 0 yol, dururken > 0,2 m. Dullahan'da kararma ≥ 0,7.

Madalyon görüntüleri (`madalyon_*`): altı hâl birbirinden ayırt ediliyor (uzak sönük, yaklaştıkça dalgalar sırayla yanıyor, tehlikede kızıl, saklanırken turkuaz, parazitte bozuk).

Yaratık görüntülerinde: zeminde sis ve altında renkli soluk ışık var ama yaratığın biçimini kapatmıyor. Sis beyaz lekeye benziyorsa `TurHissi.VarlikIsle` içindeki 0,20 ve 0,30 alfaları %30 azalt.

### `yaratik`

`yaratik.txt`: on türün hepsinde `DURUYOR` satırında hasar 1 ve en yakın ~0,20 m, satır `Gizli` ile bitiyor, `YANLIS ALET` satırında `geri alindi True`. `KACIYOR` satırında hasar 0 ya da 1 olabilir.

### Kayıt tekrarı (gerçek oda)

`tekrar.ps1` ile `2026-12-15_22-49-15`, 110 sn, bir kez düz, bir kez `-ortam Sokak -cikti ...\tekrar_sokak`. Gerçek odadaki asıl sınav budur.

- **Yaratık duvarda ya da havada değil**, ayağı yerde, arkasındaki eşyanın önüne taşmıyor.
- **Far:** geniş, kenarı yumuşak, ortası kameranın kendi görüntüsü gibi. Yapay beyazlık yok. Bilinen kuşkulu yer: `k212` ve `k363` karelerinde masanın önündeki zemin beyaza patlıyordu. Aynı anı ham görüntüyle karşılaştır (kayıttaki `video.h264`'ten aynı saniyeyi `ffmpeg` ile çıkar). Ham görüntüde de beyazsa kusur değildir, yalnız bizde beyazsa `ARakiOrtam.hlsl`'deki çarpan 1'i aşıyor demektir.
- **Kule bağlanması:** robottan kuleye ışık gidip halka tırmanıyor. Işık mobilyanın üstünden geçmiyor.
- **Yerdeki eşya:** aynı eşya ardışık görüntülerde zeminin aynı noktasında duruyor. Kamera yüksekliği bugün 18,15'ten 18,9 cm'ye alındı, eşya artık robot ilerleyince kaymamalı.
- `oyun.log`: `poz_sicrama` olmamalı.

Ek olarak `python tools/oyun_deneme/tur_ozeti.py C:/Users/PC/Desktop/ARobot/veri_setleri/turlar/2026-12-16_19-34-24_gunluk` çalıştır. Bu turun günlüğüne henüz bakılmadı. Hata, takılma ya da olağan dışı bir sonuç varsa kusur listesine yaz.

### Sesler

Kulakla dinlemek kullanıcıya kalır. Senin bakacağın: `Resources/Ses` altındaki yeni seslerin (`sart_*`, `his_*`, `ev_*`, `telsiz/*`) tepe değeri -1 dB'yi aşmıyor, aralarındaki ortalama gürlük farkı 8 dB'den az. `ffmpeg -i <dosya> -af volumedetect -f null -` yeter. Aşan varsa oyundaki çalma gücünü (`StillhouseSesKontrol.cs`) düzelt, dosyayı yeniden üretme.

## 1.3 Toplu düzeltme

1. Kusur listesini `0-once-oku.md`'ye yaz, önem sırasına koy: hata ve takılma, yanlış yerde görünen nesne, okunmayan yazı, çirkinlik.
2. Hepsini kodda düzelt, `hizli_kontrol.sh` çalıştır, commit et. Yeniden derleme `3-son-derleme-ve-kurulum.md`'de, bütün düzeltmelerle birlikte.
3. Bir kusurun nedenini yazıyla kanıtlayamıyorsan (tahminse) kısa bir günlük satırı ekle, ikinci denemede ölç.

PlayMode testi bir kez çalıştırılır (oyun ve Unity kapalıyken, ~3 dk):

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Unity.exe" -batchmode -projectPath "$(cygpath -w unity)" -runTests -testPlatform PlayMode -testFilter TilsimTests -testResults "$(cygpath -w build/test.xml)" -logFile "$(cygpath -w build/test.log)"
```
