# Parça 2 — AR'nin görüntüde sabit durması (Telefonda birleştirme)

Son güncelleme: 10 Aralık 2026. **Kararlar ve derinlik/örtme/fener/fren Unity kodları hazır — diğer parçalarla toplu Unity + S21+ testine geçilecek.**

Etiketler: **karar** · **çalışıyor** · **öneri** · **açık** · **bırakıldı**

## Amaç

Parça 1'de kanıtlanan hattı (15 fps ArUco + boşlukta ucuz CPU odometri + mesafe-ağırlıklı SE(2) birleştirici + `MiDaS-V2` Mali-G78 GPU derinlik) **Samsung S21+ Unity 6.3 URP** içinde tek bir kilitli akışta birleştirmek.

> Poz ve derinlik doğrudan telefonda, çözülen o video karesinin üstünde hesaplanacağı için ağ kaynaklı video–poz senkron sorunu ortadan kalktı (**karar**).

---

## Verilen kararlar (5 Ara 2026)

### 2.1 Kamera görünümü ve 360° bakış (karar)
- **Bırakıldı:** Equirectangular + skybox çizimi, küçük ekranda dikiz aynası.
- **Karar:** Ana ekran düzleştirilmiş geniş **ön görüş (~95–100°)**.
- **360° kamera avantajı (karar):**
  - Telefon **jiroskobu** ile telefonu sağa/sola/yukarı çevirince 360° etrafa bakma (VR hissi).
  - Ekranda **kaydırma** ve **tek tuş arkaya bak** desteği.
  - **Bluetooth Gamepad (Xbox kumandası + telefon klipsi)** desteği (Sol analog = robot sürüşü, Sağ analog = 360° bakış, tetikler = fener/UV/eylem; dokunmatik kontrolle de oynanabilir).
  - Kullanıcı hangi yöne bakıyorsa `MiDaS-V2` derinliği de yalnızca o baktığı tek düz yüzde (`256×256`, 22 ms GPU) çalışır → sıfır ek yük.

### 2.2 Kamera kalibrasyonu (karar)
- **Karar:** Mevcut `teta_geometri.py` eşit uzaklıklı lens modeli 72 sn küp doğrulamasında temiz oturduğu için baştan ağır dama tahtası / Kalibr (Double Sphere) yapılmayacak. Mevcut model + tek seferlik düz zemin eğim ayarıyla başlanır; yalnızca gerçek telefonda kenar kayması görülürse dama tahtasına geçilir.

### 2.3 Aynı kareye kilitli akış & Native köprü (karar)
- **Akış (S21+):** Jetson 4 Mbit H.264 → Android `c2.exynos.h264.decoder` (`KEY_LOW_LATENCY = 1`, **`KEY_OPERATING_RATE` yasak**) → çözülen kare üzerinde:
  1. **Native C++ (OpenCV Android):** 15 fps ArUco (`M0–M7`, temporal IPPE) + boşlukta ucuz CPU odometri (Faz Korelasyonu + BEV LK + 4 satır anten maskesi) + mesafe-ağırlıklı SE(2) birleştirici.
  2. **LiteRT Mali-G78 GPU:** `MiDaS-V2` (`256×256` FP16, ~22–24 ms; hareketli/bakış değişince 15 fps, durgun 0 fps).
  3. **Unity 6.3 URP:** 60 fps UI + yeni kare geldikçe kilitli **15 fps** AR dünya çizimi.

- **Uygulandı (13 Ara, PC):** konum sonucu çözülen kareyle birlikte taşınır, ekrana basılan görüntü ile AR kamerası hep aynı karenin pozunu kullanır. Görüntü donarsa kuleler de o karede kalır.
- **Gecikme (13 Ara):** asıl birikme köprünün TCP tamponundaydı. Köprü kareyi bütün hâlde hemen yollar, ağ yavaşlarsa eski kareleri atar. Uçtan uca 240 → 152-163 ms. Kötü ağ için yalnız benzetim var (1,6 Mbit'te p95 1206 → 250 ms).
- **Netlik (13 Ara):** kamera görüntüsü 384 satırlık ara dokudan geçiyordu, ekran satır sayısına çıkarıldı ve sınırlı kenar belirginleştirme eklendi. Kalan yumuşaklık kameranın sınırı (dereceye ~3,5 piksel).
- **İşaret kâğıdı (13 Ara):** kapı ve kulenin arkasındaki kâğıt `ARakiDuvarYama` ile duvar rengine boyanır.

### 2.4 3D fener, yapay karanlık ve derinlik sisi (karar, 10 Ara 2026)
- **Bırakıldı (9 Ara 2026):** Dikey engel örtmesi (`y > 9 cm`, piksel piksel kesme). MiDaS dik yüzeylerde güvenilir değil. Yerine 2.6 (açık zemin örtme kuralı).
- **Yapay karanlık + yumuşatılmış 3D fener (karar, 10 Ara 2026):** Fener ham MiDaS derinliğine bağlanmaz (dik yüzeylerde titrer). Bunun yerine 64×64'e indirilip iki geçişli bulanıklaştırılmış ve bir önceki kareyle harmanlanmış (`EMA = 0,25`) yumuşak MiDaS yakınlığı kullanılır. Fenerin keskin konisi bakış açımızdan gelir, yumuşak derinlik yalnız mesafe sönümünü (yakın eşya parlak, uzak duvar loş) ve `1,45–2,55 m` karanlık sisini sürer. Bu hem korku atmosferi verir hem de MiDaS'ın bozulduğu 2 m ötesini doğal olarak kapatır.

### 2.5 Kayıttan oynatma test tezgâhı — **Parça 2 bitti ölçütü** (karar)
- Robotu açmadan `oda_15fps` kaydını Unity'de S21+ telefonda canlı akış gibi oynatıp üstüne sanal 3B nesne + açık zemin örtmesi (2.6) + 3D fener oturtmak.
- Telefonda 15 fps akıcı, kaymasız ve ısınmadan çalıştığı görüldüğünde Parça 2 kapanır (diğer oyun parçalarıyla toplu Unity testinde yapılacak).

### 2.5b Çizim silinmesin, titremesin: iki oyunda da geçerli kurallar (26 Ara 2026)
Aynı hata Stillhouse'ta (9 ve 16 Ara) ve Mini Pist'te (18, 25, 26 Ara) yeniden çıktı: anlık derinliğe güvenen kod çizimi siliyor. Yeni bir AR nesnesi yazarken önce buraya bakılır.
1. **Çizim varsayılan olarak görünür.** Gizlemek için kanıt gerekir, göstermek için gerekmez.
2. **Anlık derinlik çizim gizleyemez.** Dik yüzeylerde 0,4–8 kat yanılır, üst üste 1 sn yanıldığı da ölçüldü. Yalnız birçok karenin biriktiği oda haritasındaki kesin duvar gizler, o da 1,5 sn sürmeli (2,5 m ötesinde 2 sn). Geri gelmek 1,5 sn (`Gorunurluk.cs`).
3. **Robotun geçtiği yer duvar sayılmaz**, harita orada duvar dese de.
4. **Bütün parça birlikte görünür ya da gizlenir**, delik ve ada bırakılmaz, geçiş yumuşaktır.
5. **Bakılmayan yön bilinmez:** derinlik yalnız bakılan yönü görür. Arkaya bir şey koymadan önce orası da taranır (`RobotSurus.Tara`, robot dururken).
6. **Tek kayıtta denemek yetmez.** Bu koda dokununca en az üç ayrı gerçek turda `tools/hizli_oyun/pist_olc.py` çalıştırılır, KALDI yazmamalı.
7. **Yere serilen kaplama (çim, su, asfalt) "kesin boş zemin" kanıtı beklemez** (27 Ara, kullanıcı "bazı sahnelerde çim tam çizilmemiş" dedi). Derinlik modeli zemini ancak yaklaşınca tanıdığı için kanıt bekleyen çim görünen zeminin yalnız %0-39'unu kaplıyordu. Doğrusu: yolun çevresi baştan dolu sayılır, yalnız yoldan oraya giderken üst üste iki hücrede kesin engel varsa boş bırakılır (%93-99 kaplıyor, eşyanın ön yüzünde bitiyor). Karar bir kez verilir, görünürlük en yakın yol kesitine bağlanır. Sonradan silmek ya da kaplamaya ayrı gizleme hesabı yapmak denendi, 26-83 kez yanıp söndü. Boyu olan nesne (ağaç, bina) ise yalnız kesin boş zemine konur.

### 2.6 Açık zemin örtme, temas gölgesi ve çarpışma freni (karar, 9–10 Ara 2026)
- **Karar:** AR nesneleri zor yerlere (koltuk altı, sandalye bacakları, 2 m ötesi) sokulmaz. Piksel piksel kesme yapılmaz. Bir eşyanın arkasında kalınca nesne altındaki temas gölgesiyle birlikte **0,4 sn'de yumuşak duman çözülmesiyle** komple kaybolur, açığa çıkınca geri belirir.
- **Neden:** `MiDaS-V2` S21+ GPU'da 22–24 ms ile serin ve stabil çalışır ama sağlam verdiği tek şey ~2 m'ye kadar zemin (0–2 m'de 0,94–1,02 kat). Dik yüzeylerde 0,4–8 kat yanılıyor. `Depth Anything V2 Small` ise S21+ GPU'sunda açılmıyor (CPU 158–222 ms) ve alçak 17 cm kamera açısında duvar mesafesinde yine sapma veriyor.
- **Nasıl çalışır:**
  - Zemin geometrisi + MiDaS ile her karede 4 cm hücreli kuşbakışı açık/dolu haritası güncellenir (zemin boş, eşya tabanı dolu).
  - Nesnenin 15 noktasından kameraya ışın yürütülür, %60'ı eşya arkasında kalırsa solar, %30'un altına inince belirir (3 kare tutma). Haritanın robot kımıldamadan göremediği altı boş eşyalar için canlı bütün kipi yedek olarak kullanılabilir.
  - Yaratık eşyaya yaklaştıkça son 20 cm'de yumuşakça erir, içine girip kaybolur.
  - Robottan 1,6 m'den uzaklaşan nesne karanlıkta solar, 2 m'de yok olur.
  - **Çarpışma freni ve eşya bırakma (10 Ara 2026):** Aynı 4 cm haritanın robotun hemen önündeki `28–58 cm` şeridinde (genişlik `±16 cm`) ≥3 dolu hücre üst üste 2 kare görülünce çarpışma freni tetiklenir. Yere alet bırakılırken de hedefin açık ve çevresi temiz zemin olduğu aynı haritadan doğrulanır.
- **Gizleme dengesi (16 Ara, üç gerçek turun görüntüsünde tarandı):** duvar arkasında kalan eşya ya hiç gizlenmiyor ya saniyelerce geç gizleniyordu. Artık iki kanıttan biri yeter: birikmiş harita ya da üst üste 3 karede önünde belirgin yakın yüzey gören anlık derinlik. Harita kapalı, anlık derinlik açık diyorsa gizlenmez. Ölçüt: turun sonundaki oda haritası, hesap `AcikZeminHaritasi` kodunun kendisiyle PC'de.
  | Kayıt | Gizlenmede gecikme (%90) | Kapalıyken görünen süre | Açıkken yanlış gizlenen süre |
  |---|---|---|---|
  | 00:05 | 10,1 → 0,24 sn | %70 → %32 | %0,0 → %0,2 |
  | 00:17 | 15,4 → 0,80 sn | %77 → %32 | %0,0 → %0,1 |
  | 22:49 | değişmedi (0 → 0,6 sn) | %61 → %48 | %1,7 → %6,4 |
  Kalan sınır: MiDaS bazı engelleri hiç görmüyor ve 22:49 turunda yanlış gizlemeyi artırdı. Bu bir dengedir, gerçek turda gözle denetlenecek.
- **Oyundaki karşılığı (karar):** Yaratık yalnız açık zeminde dolaşır, eşyaya ya da duvara girip çıkar. Eşya yalnız açık zemine bırakılır, robot 2 m uzaklaşınca kaybolur ("yaratık almış"). Sinyal kulesi ArUco işareti açıkça görünürken konur. Ayrıntı `oyun-kararlar.md`.
- **Görsel doğrulama ve ölçüm (10 Ara 2026):**
  - Önizleme kodu: `tools/sim_ortme/recete_onizleme.py`, 4'lü özet kart: `tools/sim_ortme/sonuc/recete_ozet.png`, videolar: `recete_gercek.mp4` ve `recete_sim.mp4`.
  - Sayısal ölçüm (`tools/sim_ortme/SONUC.md` son bölüm, 1,6 m içi): simde bırakılan eşyalarda 0 yanlış, gerçek kayıtta (`oda_15fps`) 1088 karede 0 yanlış solma.
- **Unity kodu (hazır, 10 Ara 2026):**
  - `unity/Assets/_Project/Scripts/AR/AcikZeminHaritasi.cs`: 4 cm kuşbakışı harita, ışın yürütme, çarpışma freni, eşya koyma kontrolü (sıfır bellek ayırmalı).
  - `unity/Assets/_Project/Scripts/AR/DerinlikGorunurlukSistemi.cs`: harita güncelleme, 64×64 bulanık+EMA derinlik dokusu, fener/sis global shader parametreleri, nesne görünürlük ve fren yöneticisi.
  - `unity/Assets/_Project/Scripts/AR/DerinlikliARObjesi.cs`: yaratık/alet prefab bileşeni (`MaterialPropertyBlock` ile nesne ve temas gölgesini birlikte eritir).
  - `unity/Assets/_Project/Shaders/ARakiFenerKaranlik.shader`, `ARakiHayaletCozulme.shader`, `ARakiTemasGolgesi.shader`: URP gölgelendiricileri.
- **Açık (sonraki toplu testte):** Diğer oyun parçalarıyla birlikte Windows PC'de Unity'ye bağlanıp S21+ telefonda canlı/kayıtlı test edilecek, robot elde olunca yakın engel (55 cm fren) ve eşya arkası geçiş eşikleri son kez ayarlanacak.

---

## Ayrıntı kaynağı
- `arsiv/ar-world-locked-mimari.md`: Exynos 2100 MediaCodec bayrakları, Unity 6.3 URP RenderGraph (`AddRasterRenderPass`), OpenCV → Unity eksen dönüşümü ayrıntıları.
