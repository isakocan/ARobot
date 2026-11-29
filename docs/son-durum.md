# Son durum (29 Kasım 2026, konum / harita / otonom sürüş)

Yeni oturumda buradan devam edilir. Dal: `claude/stella-vslam-dense-mapping-5eff80`.

## Kısa özet

- Telefon odayı tarar (ARCore, ArUco işaretleri çapa). Robot 360 kamerayla o haritada yerini bulur.
- İşaret yakındayken (1-1,5 m) konum iyi. İşaretten uzaklaşınca kötüleşiyor.
- **28 Kas'ta asıl sebepler bulundu:**
  1. **Gidilen yol ölçülemiyor.** Robotun mesafe ölçümü (zemin takibi) parlak zeminde çalışmıyor. 1,5 sn sürüşte gerçek yol 0,70 m, kamera 0,01 m saydı. Rota sürüşlerinin engele gitmesinin ana sebebi bu.
  2. **İşaret 2 telefon haritasında yanlış yerde.** İşaret 0-2 arasını robot 3,37 m ölçüyor (25 ölçüm, 3,36-3,38), harita 2,90 m diyor. Telefonun iki yöntemi de birbirini tutmuyor: köşelerden 2,90 m, derinlikten 4,16 m. İşaret 0-1 arası iki yöntemde de aynı (6,55 / 6,60 m), yani harita ölçeği genel olarak doğru.
- Robotun işaret ölçümü doğru. Duvara 50 cm cetvelle ölçüldü, robot 0,48 m dedi. İşaretler 18x18 cm, ayarlar da 18.
- Enkoder takılmayacak (kullanıcı kararı). IMU kalıcı değil. Telefon jiroskobu yalnız deneme referansı.

## Oda ve dosyalar

- Robotik odası haritası **Ev 15**: `kayitlar/evler/ev_20261128_210807/` (ev.json, zemin.json). Bu yol depo kökünün bir üstündeki `ARobot/kayitlar`, git'te değil.
- Bu haritada işaretler 0, 1, 2. Robota yüklendi (`/api/ev`).
- `rota/`: rota.json ve rota.png. Rota 16,6 m, 60 cm pay. Parçaları: kısa düz yol işaret 2'ye, uzun düz yol uzak köşeye, zikzak, başlangıca dönüş.
- Telefonun tarama kaydı: `kayit/` (ozet.json, isaretler.json, kareler.jsonl).

## Yapılanlar (kod, hepsi push'lu)

**Robot (Jetson'a yüklendi, md5 repo ile aynı)**
- `robot/jetson/konum/isaret.py`: arama pencereleri 15° yukarı bakıyor. Yüksek işaret 0,5 m'den de bulunuyor.
- `surus_koprusu.py`: H.264 karelerine kare numarası ekliyor (`?sayac=1`). Ayrıca `/kucuk.jpg` var.

**Unity telefon uygulaması (YAZILDI, telefona YÜKLENMEDİ)**
- AR kare-konum eşleme: AR, 0,3 sn tahmin yerine kare numarasıyla eşleniyor.
- "İşarete yaklaş" uyarısı yalnız Dev modunda.
- "Çözme ms" kaldırıldı.
- Yüklemeden önce kullanıcıya haber verilecek.

**PC araçları (`tools/konum/`)**
- `rota_planla.py`: telefon haritasından test rotası çıkarır. Resim, uygulamanın harita görünümüyle çizilir.
- `uygulama_harita.py` ve `uygulama_harita/`: tarama uygulamasının kendi C# harita kodunu, Unity'nin .NET'iyle PC'de derleyip aynı resmi üretir. Harita resimleri hep bununla gösterilir.
- `rota_arayuz.py` ve `.html` (`.claude/launch.json` içinde "rota-arayuz", localhost:8770). İçindekiler:
  - canlı harita (sürükle, yakınlaştır) ve iki robot simgesi: mavi kamera tahmini, turuncu yönünü jiroskoptan alan;
  - H.264 360° görüntü ve görülen işaretlerin üstünde kutu;
  - DUR düğmesi (boşluk tuşu da durdurur);
  - Başlat (rota_sur.py ile) ve "jiroskopla sür" seçeneği;
  - adım adım sürüş: `POST /adim {"tur":"don","aci":d}`, `{"tur":"ileri","m":x}` ya da `"sn"`, `{"tur":"bak"}`; ayrıca `/hizala` ve `/adim_yon` (kamera | jiro);
  - elle kaldırmayı telefon eğiminden algılar, sürüşü durdurur.
- `rota_sur.py`: rotayı sürer. Önce başlangıca gider. `KAYNAK=jiro` ile yönü telefon jiroskobundan alır.
- `adim_yardim.py`: sıradaki hedefe yön, uzaklık ve haritadaki boşluğu verir.
- `zemin_dene.py`: zemin bölütlemeyi kayıt üzerinde dener.
- `zemin_isaret_olc.py`: zemin modelinin uzaklığını canlı robotta işaretle kıyaslar.
- `rota_analiz.py`, `jiro_eslestir.py`: sürüş kaydını jiroskopla karşılaştırır.
- XFeat TensorRT araçları: `xfeat_onnx_aktar.py`, `xfeat_trt_girdi.py`, `xfeat_trt_karsilastir.py`.

## Ölçümler (28 Kas, robotik odası)

| Konu | Sonuç |
|---|---|
| Robotun hızı (PWM 130) | 1,5 sn'de 0,70 m, kısa adımlarda (1,1-1,3 sn) 0,33-0,45 m. Kalkış etkisi var. Arayüzde `HIZ_MS=0.47` |
| Zemin takibi (kameranın mesafesi) | bu zeminde neredeyse sıfır, kullanılamaz |
| Telefon jiroskobu, düz yolda | kamerayla 2° içinde |
| Telefon jiroskobu, dönüşte | %10-35 fazla sayıyor. Telefon robotta sabit değil, sert vuruşta kayıyor. Bantlanmalı |
| Kablosuz adb jiroskop verisi | topluca ve 1,6 sn'ye kadar gecikmeli geliyor. Telefon saati PC'den ~26 sn geride |
| XFeat, Jetson TensorRT | FP32 79 ms, FP16 75 ms (ortanca, konum ve video çalışırken). FP16'da noktaların %98,3'ü aynı, eşleşme 1486/1500. **Karar: FP16** |
| Zemin modeli, işaret 0 (kasa önü, 1,83 m) | 1,89 m, +%3. İyi |
| Zemin modeli, işaret 2 (masa önü, 1,83 m) | 3,05 m. Masa altında zemin göründüğü için arkadaki duvarı ölçtü |
| Zemin modeli boyutu | FCN-ResNet18-SUN, 11,8 M parametre, 47 MB. PC CPU'da 42 ms. Nano'da resmi değer 28 FPS (FP16, MAX-N), bizde ölçülmedi |

## Gemini araştırmalarından alınanlar

Bağlam dosyası: `docs/arastirma-baglami.md`. Raporları kullanıcı okumuyor, ben özetliyorum.

- **Kare-konum eşleme (AR kayması):** yapıldı, telefona yüklenmedi.
- **Zemin bölütleme ile yerel fren:**
  - FCN-ResNet18-SUN seçildi.
  - Yakında iyi (+%3), ince ayak ve masa altı için ayrı kural gerekiyor.
  - Modelin sandalye, masa, kanepe ve yatak sınıfları var. Çevreleri girilmez yapılabilir.
- **Ufuk perspektif pencereleri (XFeat için):** denendi. Yakında iyi, uzakta kötü, panorama kaldı.
- **Sonraya:**
  - MegaLoc (yer tanıma);
  - haritada sabit iskelet ve taşınabilir eşyaları maskeleme.

## Yapılacaklar (öncelik sırası)

1. **İşaret 2'yi düzelt.** Robotu işaret 0 ve 2'yi birlikte göreceği yere koy, birkaç ölçümle işaret 2'nin yerini ve yönünü işaret 0'a göre hesapla, ev.json'a yaz ve robota yükle. Ya da işaret 2'ye yakından ve karşıdan bakarak yeniden tara. Ölçüm hazır: robot iki işareti görürken `gorulen` listesinden 0-2 arası 3,37 m. Yön için işaretin yüz açısı (isaret.py "aci") de alınmalı.
2. **Gidilen yolu ölç (enkodersiz).** XFeat ile görsel odometri ve yer tanıma: duvar ve tavan noktaları, ölçek zemin düzleminden. Jetson'a FP16 TensorRT motoru konacak. Bu olmadan uzun sürüş ve otonom haritalama olmaz.
3. **Zemin modeli ile yerel fren ve girilmez eşya çevresi.**
   - Jetson'da hızı ölçülecek. Mikro USB beslemede ağır iş yapma, robot kendi piliyle çalışırken ölç.
   - 0,45 m'den yakında dur.
4. **Robottan haritalama (kullanıcının yeni fikri).** Zemin modeliyle yakını kesin boya, yaklaştıkça kenarı netleştir. Eşya altına girme. Otonom keşif. 2 ve 3 oturmadan başlamaz.
5. **Telefona yeni APK** (AR eşleme). Yüklemeden haber ver.
6. **Tarama uygulamasında eşya kenarı payını bir tık azalt** (kullanıcı istedi, hatırlat).
7. **Telefonu robota bantla.** Jiroskop testleri ondan sonra.
8. **Köprünün UDP kanalının 17:30'daki takılması:** sebep bilinmiyor.

## Bağlantı ve çalışma notları

- **Robot ağı:** telefon paylaşımı "Diamond". Robot 172.20.243.106, telefon (ağ geçidi) 172.20.243.17, PC 172.20.243.x.
- **SSH:** `ssh jetson` (~/.ssh/config). Ethernet ile `bs@jetson.local`.
- **Telefona kablosuz adb:** `C:\platform-tools\adb.exe connect 172.20.243.17:5555`. Kablolu adb Unity'nin SDK'sında: `.../Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`.
- **Robotu kapatma:** `POST http://<robot>/api/guc {"islem":"kapat"}` (panel). 28 Kas gece böyle kapatıldı.
- **Jetson güç:** mikro USB adaptörle beslenirken kendi kendine yeniden başladı. Yealink 5V 0,6A adaptör uygun değil. Yuvarlak fiş için 5V 4A ve J48 köprüsü gerekir.
- **ROS kullanılmıyor.** Jetson'da Docker içinde kurulu ama boşta. Köprü düz Python: sürüş UDP, durum HTTP, görüntü WebSocket ile H.264.
- **Kurallar:**
  - Robotu hareket ettiren her başlatma için o anki açık onay gerekir. Araya sorun girerse eski onay geçersiz.
  - Telefona yüklemeden önce haber verilir.
  - Derin araştırmayı Gemini'de kullanıcı yapar.
  - Haritalar uygulamanın görünümüyle gösterilir.
