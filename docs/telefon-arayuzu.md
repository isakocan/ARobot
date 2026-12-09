# Telefon arayüzü ve kontrol tasarımı (Parça 3)

Kararların kaynağı: `docs/oyun-kararlar.md` ("Arayüz", "Yakalama", "Ses ve müzik") ve `docs/oyun-wiki.md`.
Görsel taslaklar (sadeleştirilmiş iki durumlu tasarım, Stil F koyu çelik + eskitilmiş pirinç):
- Normal sürüş HUD'u: `tools/gorsel_pilot/resimler/arayuz/telefon_hud_surus.png` (Unity: `unity/Assets/_Project/UI/Stillhouse/telefon_hud_surus.png`)
- Alet çemberi (gerçek zamanlı): `tools/gorsel_pilot/resimler/arayuz/telefon_hud_cember.png` (Unity: `unity/Assets/_Project/UI/Stillhouse/telefon_hud_cember.png`)
- 15'li ikon seti ve şeffaf PNG'ler: `unity/Assets/_Project/UI/Stillhouse/Ikonlar/`
- Ofis posteri: `unity/Assets/_Project/UI/Stillhouse/stillhouse_poster.png`

## Temel ilke: tek bakışta anlaşılır, sıfır kalabalık
İlk tasarım fazla kalabalık bulunduğu için arayüz **iki temiz duruma** ayrıldı (10 Ara kararı):
1. **Normal sürüşte ekranın %85'i boş kalır.** Ağır metal çerçeveler, sabit sensör kutuları ve açık menüler yoktur. Her tuşun altında ne olduğu açıkça Türkçe yazar.
2. **`ALETLER` tuşuna basılı tutulunca sade çember menü gerçek zamanlı açılır (ağır çekim yok).** 15 fps görüntü akıcı kalır ve oyuncu alet seçerken gizlenme ya da mesafe açma riskini kendisi yönetir.

## 1. Normal sürüş ekranı (ultra sade)
| Bölge | Öğeler | Davranış |
|---|---|---|
| Sol üst | Çerçevesiz tek ince şerit: Pil `%` · Sinyal çubuğu · `11°C` · küçük Tılsım simgesi | Kutu/çekmece yok, tek bakışta okunur. Tılsım bölgeye yaklaşınca hafif titreyip parlar. |
| Sağ üst | Yalnız 2 sade etiketli tuş: `DEFTER` ve `MENÜ` | Defter tek dokunuşla açılır, Saha Kitabı Defter'in ikinci sekmesindedir. |
| Sol alt | İnce dairesel joystick + üstünde tek etiketli vites hapı (`VİTES: YAVAŞ / NORMAL / HIZLI`) | Dokununca vites değişir, kısa titreşim verir. |
| Sağ alt | Yalnız 2 tuş: büyük `ALETLER` (altında `BASILI TUT`) + solunda küçük `FAR` | Yakalama aleti kancada hazırsa büyük tuş o aletin adını gösterir (örn. `TERMOS`). |
| Alt orta | Hafif 3B robot burnu ve kanca (yalnız yakalama aleti hazırlanmışsa dolma çubuğu) | Normal sürüşte ekranı kapatmaz. |
| Geçici bağlam tuşu | `SAKLAN` / `TAMİR` / `PORTAL` / `AL` | Yalnız kule, Kapı ya da düşen aletin dibine gelince sağ ortada belirir. |

## 2. Gerçek zamanlı çember menü (`ALETLER` basılı tutulunca)
- Arka plan hafif kararır ama **oyun normal hızda (`1.0×`) akmaya devam eder** (ağır çekim yok, seçim yaparken tehlike sürer).
- Yalnız o an robotta bulunan **3 eşya slotu** + `FOTOĞRAF` + `TELSİZ` (+ varsa 6. dilim) ferah dilimlerde açılır.
- **Her dilimde hem ikon hem altında net isim yazar** (`TUZ`, `MUM`, `DİYAPAZON`, `TERMOS`, `FOTOĞRAF`, `TELSİZ`).
- Dilim rengi işlevi ayırır: kehribar kenar = bırakınca hemen çalışır (tür aleti/foto/telsiz), bakır-kırmızı kenar = ön kancaya hazırlanır (yakalama aleti).
- Çemberin ortasında seçili aletin adı ve tek satırlık kısa açıklaması görünür (örn. `MUM — Yere bırak · Isı ölçer`).

## 3. Çekirdek C# bağlantısı
- `StillhouseOyunYonetici.AletCemberiAyarla(bool acik)`: `ALETLER` çemberi açılış/kapanış durumunu yönetir (`Time.timeScale` değişmez, gerçek zamanlı kalır).
- Sol alt joystick + vites → `RobotDurumu.SonrakiVites()`, `HedefHizMsn()`, `MotorSesYaricapi()`
- Sağ alt `ALETLER` çemberi → `StillhouseOyunYonetici.TurAletiDene()`, `Yakalama.AletHazirla()`, `YakalamaGuncelle()`
- Sağ üst `DEFTER` → `DefterMantigi.IsaretCevir()`, `UyanYaratiklar()`, `TeshisSec()`
