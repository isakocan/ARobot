# Oyunu derleme ve robotsuz deneme

Proje kökünden çalışır. İki derleme aynı anda çalışmaz. Çıktılar `build/` altına gider (git dışı).

| İş | Komut | Süre |
|---|---|---|
| C# hatalarını Unity açmadan bulma (derlemeden önce) | `bash tools/oyun_deneme/hizli_kontrol.sh` | ~10 sn |
| İngilizce sözlükte eksik yazı var mı | `PYTHONIOENCODING=utf8 python tools/oyun_deneme/dil_kontrol.py` | ~2 sn |
| Deneme derlemesi (açık oyuna dokunmaz) | `bash tools/oyun_deneme/derle.sh windows deneme` | ~2 dk |
| Asıl Windows sürümü (oyun kapalı olmalı) | `bash tools/oyun_deneme/derle.sh windows` | ~2 dk |
| Telefon sürümü | `bash tools/oyun_deneme/derle.sh android` | ~5-9 dk |
| Bütün ekranların görüntüsü | `pwsh -NoProfile -File tools/oyun_deneme/oyna.ps1 -mod tur` | ~1,5 dk |
| Türlere özel davranışlar, madalyon | `... oyna.ps1 -mod huylar` | ~4 dk |
| 10 yaratığın kovalama ve vuruşu | `... oyna.ps1 -mod yaratik` (yalnız görüntü için tek tür: `-tek Dullahan`, ölçüm yazmaz) | ~8 dk |
| Saha eğitimini baştan sona oynatma | `... oyna.ps1 -mod egitim` | ~6 dk |
| Telefon düzeninde ya da İngilizce | yukarıdakilere `-telefon` ve `-dil en` eklenir | |
| Kayıtlı gerçek tur | `... tekrar.ps1 -kayit <kayıt klasörü>` | seçilen süre |
| Görüntüleri tek resme dizme | `python tools/oyun_deneme/kolaj.py <klasör> çıktı.png <en> <sütun> ad1 ad2` | |
| Tur günlüğü özeti | `python tools/oyun_deneme/tur_ozeti.py <kayıt klasörü>` | |

Deneme penceresi ekranın dışında açılır. Ayrı klasöre derlenen sürüm denenip beğenilince `build/Stillhouse` içine kopyalanır, masaüstündeki `.bat` onu açar.
