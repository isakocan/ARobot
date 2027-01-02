# Robotla denenecekler

## Sıradaki açılışta (kullanıcı "unuttuklarımı bana hatırlat" dedi, 26 Ara)

Robot açılınca Claude bunları kısaca hatırlatır. Denenen satır silinir.

> 2 Oca 2027: PC ve telefon sürümü aynı koddan derlendi. Birlikte oynarken bütün cihazlarda bu sürüm olmalı. Yarış, safari, serbest, iki kişilik yarış ve serbest robotsuz denendi, hata yok. Serbest odasında misafire işaretlerin gitmemesi düzeltildi.

0. **SERBEST** modu: gaz bırakınca hemen durmalı, eşyaya yaklaşınca yavaşlamalı, çimen mobilyanın üstüne taşmamalı, telefonda akıcı kalmalı. İşareti kaybedince elle dönüş artık daha güçlü.
1. **Düz hatta gidip gelmeli pist:** 26 Ara denendi, beğenilmedi, uçları ve dönüşü yenilendi. Yeniden dene.
2. Bir işaretin önünü kapat ya da işaretsiz yere sür: oyun durmalı, işaret gelince kaldığı yerden sürmeli.
3. Safaride robot artık kendisi gidiyor: sağda TOP AT, solda NİTRO (yakaladıkça dolar), üstte yaratıkların yönünü gösteren pusula. Pist çizerken yerde yol çiziliyor.
4. Şerit değiştir ve virajda çubuğa bas: araba bastığın yana hemen gitmeli, etrafa bakınca pistte kalmalı.
5. Telefonda titreşim: altın, çarpma, nitro, geri sayım.
6. Güç farkı: normal %70, hızlandırıcı +%15, nitro +%15, ikisi birden %100. Üçü ayrı hissediliyor mu?
7. Bağlantı: robotun kendi Wi-Fi ağı ve telefonun internet paylaşımı.
8. Telefonda Kayıt açıkken bir tur, sonra kaydı PC'ye çek.

**Kendin başlatma.** Kullanıcı robotun başında "hazırım" yazınca, her başlatma için ayrı onayla. Önce pil ölçülür (15,0 V altıysa başlanmaz), robot 2,4 GHz'de mi bakılır.

**İlk denemeler PC'den yapılır** (klavye: W gaz, A ve D yön, Boşluk nitro), çünkü robotun videosu yalnız PC'de kaydedilir. `build/HizliOyun/HizliOyun.exe` açılır, robotu kendisi arar. Bulamazsa ana ekrandaki ROBOT AYARI düğmesiyle ekip menüsü açılır, Wi-Fi oradan ayarlanır. Kayıt kendiliğinden başlar, alttaki satırda "kayıt açık" yazar. Kayıt `C:/Users/PC/Desktop/ARobot/veri_setleri/turlar/TARIH_hizli/` içindedir.

Yer: en az 3 × 2,5 m boş alan, ID 0 ve en az iki işaret daha, hepsi sabitlenmiş. Robotun iki yanında 30 cm boşluk.

**Robotun ilk hareketi 5. sıradaki GAZ bırakma denemesidir** (0,22 m/sn, 1 m düz boşluk). Durmuyorsa ötekilere geçilmez.

| Sıra | Ne | İyi | Kötüyse |
|---|---|---|---|
| 1 | **Dönüş ayarı** (40 sn) | `k` ve `e` çıkar, kaydedilir | Aynı isteğin sağı ve solu %30'dan çok farklıysa zemin ya da lastik, kullanıcıya söyle |
| 2 | Pist çiz, 7-10 m | Pist çizilen yolun üstünde, kapanma yerinde sıçrama yok | 10 cm'den büyük basamak varsa işaret eksik görülüyor, araya işaret koy |
| 3 | GAZ basılı tek tur, 0,22 m/sn | Takılmadan döner, hiçbir eşyaya değmez | Bir virajda takılırsa 55° eşiği 70° |
| 4 | Aynısı normal hızda, 3 tur | Tur süresi 2. belgedeki "orta" sütununu %20'den çok geçmez, şerit hatası 20 cm altı | Yalpalıyorsa `ileri` +6 cm. Geniş alıyorsa `rv / 0,50` yerine `0,65` |
| 4b | **Ekran akıcı mı**, telefonda ekran kaydı 30 sn, sonra `video_akis.py` | Donuk kare %10 altı, pist halının deseniyle birlikte kayar, kullanıcı "titremiyor" der | Pist kayıyorsa 2. belgenin 8. bölümündeki "kötü ve çaresi" |
| 4c | Çubukla şerit değiştirme, düz yolda sağdan sola | 30 cm'yi 3 sn'de geçer, yalpalamaz | Geç kalıyorsa şerit hızı 0,22 → 0,16. Yalpalıyorsa `ileri` +6 cm |
| 5 | GAZ bırakma | 0,5 sn içinde durur | Durmuyorsa denemeyi bitir |
| 6 | Önüne karton koy (düz yolda, sonra viraj girişinde), sonra işaretleri kapat | İki yerde de kartona değmeden durur, doğru cümle çıkar, saat donar | Fren boş yerde açılıyorsa hangi virajda olduğunu ve görüntüyü kaydet |
| 7 | Tam yarış, iki ad arka arkaya | Hayalet yan yana yarışır, iki yarış arası hazırlık 20 sn altı | |
| 8 | Yakala, 90 sn | Yaratıklar zeminde, duvarın içinde değil | Yan mesafeyi 24'ten 15 cm'ye indir |
| 9 | Uygulamayı kapat aç, ısınma turu | "Pist hazır" | İşaret farkı 15 cm'yi geçiyorsa farkları yaz, eşiği büyütmeden önce nedenine bak |
| 10 | Hiç oynamamış biri, anlatmadan | 20 sn içinde gaza basar, 3 dk'da bitirir, bir daha ister | Nerede duraksadıysa o ekranı sadeleştir |
| 11 | Robot dururken sağa ve sola bak, yakına bir işaret koy | Birleşme yerinde tek işaret görünür, görüntü oynamaz | Telefonda `MercekDikis` 8 ms'yi geçiyorsa iki karede bir ölçülsün |

Her turda `kosular/` klasörü ve uygulama günlüğü telefondan alınır. Ölçülen `k`, `e` ve tur süreleri 2. belgenin 7. bölümüne "gerçek robot" sütunu olarak yazılır.

**İlk kısa deneme (15 dk) 1, 2, 3, 4, 4b ve 5. sıralardır.** Aşama 3b bitince, yani ses ve yaratıklar beklenmeden yapılabilir: en büyük bilinmeyen robotun kendisi. Kullanıcıya bu öneri olarak söylenir, "hazırım" demeden başlanmaz.

**Jüri günü:** iki dolu pil, işaretler bantlı, pist bir gün önce çizilmiş, "gaz" tipiyle birkaç kolay hayalet kaydedilmiş (ilk oyuncu yalnız yarışmasın), telefonda parlaklık ve ses açık, rahatsız etmeyin modu açık.
