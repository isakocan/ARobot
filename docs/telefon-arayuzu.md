# Telefon arayüzü ve kontrol tasarımı (Parça 3)

Kararların kaynağı: `docs/oyun-kararlar.md` ("Arayüz", "Yakalama", "Ses ve müzik") ve `docs/oyun-wiki.md`.
Görsel taslaklar (Nano Banana, Stil F koyu çelik + eskitilmiş pirinç):
- HUD maketi: `tools/gorsel_pilot/resimler/arayuz/telefon_hud_taslak.png` (Unity kopyası: `unity/Assets/_Project/UI/Stillhouse/telefon_hud_taslak.png`)
- 15 ikon seti: `tools/gorsel_pilot/resimler/arayuz/ikon_seti.png` (bölünmüş şeffaf ikonlar: `unity/Assets/_Project/UI/Stillhouse/Ikonlar/`)
- Ofis posteri: `tools/gorsel_pilot/resimler/arayuz/stillhouse_poster.png`

## 1. Ekran yerleşimi (yatay, iki başparmak, sade ekran)
Ekrana gereksiz bilgi yığılmaz, dikiz aynası ve arka tehlike kenar parlaması yoktur. Oyuncu çevreyi 360° kaydırarak ya da jiroskopla kendisi tarar, tek dokunuşla kamerayı öne sıfırlar.

| Bölge | Öğeler | Davranış |
|---|---|---|
| Sol alt | Sürüş joystick'i + 3 vites düğmesi (`1 / 2 / 3`) | Tek parmak ileri-geri ve dönüş. Sağ üst kenardaki küçük vites düğmesi dokununca Yavaş → Normal → Hızlı döner, halka çentikleri ve kısa titreşimle bildirir. |
| Alt orta | 3B robot ön kaputu + pirinç kanca + dolma göstergesi | Hazırlanan yakalama aleti (Fanus, Gramofon, Termos, Ayna, Leyden) burada görünür, robotu yaratığa çevirmek nişan almaktır. |
| Sağ alt | Büyük `USE` (Kullan) tuşu + 6 dilimli çember menü | Basılı tut-kaydır-bırak: far, fotoğraf, telsiz ve yere bırakılan tür aletleri hemen çalışır. Yakalama aleti seçilince ön kancaya alınır, `USE` o aletin basılı tut/kapat tuşuna dönüşür. |
| Sol üst | Batarya çubuğu + Sinyal Kulesi gücü | Kuleden uzaklaşınca sinyal düşer ve kenarlarda hafif analog parazit artar. |
| Sağ üst | 3 kompakt tuş (Defter, Saha Kitabı, Duraklat) + açılır sensör çekmecesi | Çekmece dokununca açılır: Tılsım (titreşimli madalyon), Termometre (°C), Telsiz dalga göstergesi ve aç/kapat. |
| Geçici bağlam tuşu | `Saklan` / `Tamir` / `Portal` / `Al` | Yalnız kule, Kapı ya da Kobold'un çaldığı aletin yanına gelince sağ orta kenarda belirir. |

## 2. Çekirdek C# bağlantısı
Arayüz düğmeleri doğrudan `unity/Assets/_Project/Scripts/Stillhouse/` altındaki sınıflara bağlanır:
- Sol alt joystick + vites → `RobotDurumu.SonrakiVites()`, `HedefHizMsn()`, `MotorSesYaricapi()`
- Sağ alt `USE` + çember menü → `StillhouseOyunYonetici.TurAletiDene()`, `Yakalama.AletHazirla()`, `YakalamaGuncelle()`
- Sağ üst Defter → `DefterMantigi.IsaretCevir()`, `UyanYaratiklar()`, `TeshisSec()`
- Sağ üst sensör çekmecesi → `StillhouseOyunYonetici.TermometreOku()`, `Robot.TelsizAcik`
