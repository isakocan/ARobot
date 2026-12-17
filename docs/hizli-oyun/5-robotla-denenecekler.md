# Robotla denenecekler

**Kendin başlatma.** Kullanıcı robotun başında "hazırım" yazınca, her başlatma için ayrı onayla. Önce pil ölçülür (15,0 V altıysa başlanmaz), robot 2,4 GHz'de mi bakılır.

Yer: en az 3 × 2,5 m boş alan, ID 0 ve en az iki işaret daha, hepsi sabitlenmiş. Robotun iki yanında 30 cm boşluk.

| Sıra | Ne | İyi | Kötüyse |
|---|---|---|---|
| 1 | **Dönüş ayarı** (40 sn) | `k` ve `e` çıkar, kaydedilir | Aynı isteğin sağı ve solu %30'dan çok farklıysa zemin ya da lastik, kullanıcıya söyle |
| 2 | Pist çiz, 7-10 m | Pist çizilen yolun üstünde, kapanma yerinde sıçrama yok | 10 cm'den büyük basamak varsa işaret eksik görülüyor, araya işaret koy |
| 3 | GAZ basılı tek tur, 0,22 m/sn | Takılmadan döner, hiçbir eşyaya değmez | Bir virajda takılırsa 55° eşiği 70° |
| 4 | Aynısı 0,33 m/sn, 3 tur | Tur süresi 2. belgedeki "zor" sütununu %20'den çok geçmez, şerit hatası 20 cm altı | Yalpalıyorsa `ileri` +6 cm. Geniş alıyorsa `rv / 0,50` yerine `0,65` |
| 5 | GAZ bırakma | 0,5 sn içinde durur | Durmuyorsa denemeyi bitir |
| 6 | Önüne karton koy, sonra işaretleri kapat | Durur, doğru cümle çıkar, saat donar | Fren boş yerde açılıyorsa hangi virajda olduğunu ve görüntüyü kaydet |
| 7 | Tam yarış, iki ad arka arkaya | Hayalet yan yana yarışır, iki yarış arası hazırlık 20 sn altı | |
| 8 | Yakala, 90 sn | Yaratıklar zeminde, duvarın içinde değil | Yan mesafeyi 24'ten 15 cm'ye indir |
| 9 | Uygulamayı kapat aç, ısınma turu | "Pist hazır" | İşaret farkı 15 cm'yi geçiyorsa farkları yaz, eşiği büyütmeden önce nedenine bak |
| 10 | Hiç oynamamış biri, anlatmadan | 20 sn içinde gaza basar, 3 dk'da bitirir, bir daha ister | Nerede duraksadıysa o ekranı sadeleştir |

Her turda `kosular/` klasörü ve uygulama günlüğü telefondan alınır. Ölçülen `k`, `e` ve tur süreleri 2. belgenin 7. bölümüne "gerçek robot" sütunu olarak yazılır.

**Jüri günü:** iki dolu pil, işaretler bantlı, pist bir gün önce çizilmiş, "gaz" tipiyle birkaç kolay hayalet kaydedilmiş (ilk oyuncu yalnız yarışmasın), telefonda parlaklık ve ses açık, rahatsız etmeyin modu açık.
