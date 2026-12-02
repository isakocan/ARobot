# ARobot — Yeni AR Oyun Tasarımı (Taslak, Araştırma Sentezi & Yol Haritası)

> **Durum:** Adım 3 devam ediyor (2 Aralık 2026). Ana tema yönü (**Hayaletli Ev — Yapay Karanlık + 3D Fener + Dedektiflik & Özel Ekipmanlı Yakalama**) ve tüm teknik/AR temelleri belirlendi; bu dosya 2 Aralık 2026 tarihli 23 sayfalık **Hibrit 360° AR Hayalet Avı Tasarım & Üretim Deep Research Raporu**'nun tüm altın bulgularını bir sonraki oturumda üzerinde ince ayar yapıp kesinleştirmek üzere derler.
> **İlgili Teknik Belgeler:** `docs/yeni-mimari-durum.md`, `docs/otonom-ve-haritalama-mimarisi.md`, `docs/ar-world-locked-mimari.md`.

---

## 1. Kesinleşen Ana Yön & Temel Tasarım Yasaları
- **Tema & İmza Fikir:** Gerçek oda %100 aydınlık kalır (marker/XFeat/DAv2 maksimum doğrulukta çalışır); telefonda **yapay gece/karanlık** + canlı `252×252` metrik derinlikten beslenen **3D mesafe sönümlü fener & UV mor ışık** çalışır ve fiziksel **4 bacaklı RGB LED** + **Arduino Buzzer** eşzamanlı tepki verir.
- **Referans Oyunlardan & İlk Araştırmadan 9 Altın Kural:**
  1. **Pasif Bekleme Sıfır (*Phasmophobia* dersi):** Oyuncu buzzer/fener/UV tetiklediğinde hayalet **1–2 sn içinde** net tepki vermeli veya haritada yer değiştirmeli (5–8 dk bekleme yasak).
  2. **Saf Siyah Karanlık Yasak:** Fener dışı pikseller `#000000` değil, desatüre soğuk mavi-yeşil **%8–12 parlaklık gece tabanı** + `>3,5 m` derinlik sisi olur → yakın masa ayağına çarpılmaz, uzak köşe gizemli kalır.
  3. **Kısa & Keskin Yakalama Düellosu (*Ghostbusters* dersi):** Her yakalama `6–10 sn` sürer; vaka bitince oda ferahça aydınlanır (*Luigi's Mansion* rahatlama ödülü).
  4. **Yük Ağırlığı = Fiziksel Gerilim (*Lethal Company / R.E.P.O.*):** Base'den ağır ekipman/yakalanmış hayalet alınca robotun yazılımsal hız limiti gerçekten düşer (`0,45 → ~0,27 → ~0,225 m/s`, dönüşlere hafif atalet).
  5. **Otopilot Paraziti (UX Güvenlik Ağı):** Hayalet Av Fazı başlatınca kokpitte *"OTOPİLOT PARAZİTİ — MANUEL KAÇIŞA GEÇ"* uyarısı verilir; hem gerilim artar hem skid-steer sapmaları hayaletin müdahalesi gibi hissedilir.
  6. **Özerklik + Yetkinlik, 20–30 sn Mikro Döngü, Merak Boşluğu, Risk–Ödül (*Push-Your-Luck*), Gerilim–Rahatlama Ritmi, Kontrollü "Juice" (Ters-U)** her aşamada temel kriterdir.
- **4 Aşamalı Çekirdek Döngü:**
  1. **Sızma & Aktif Tarama** (`~0,45 m/s` tam çeviklik, 3D fener + UV + buzzer sorgusu).
  2. **Çıkarım & Av Baskısı** (kanıt işaretleme; agresif sorgu/süre arttıkça Av Fazı → fener kapa, mobilya arkasına veya Faraday Sığınağı'na saklan).
  3. **Base'e Dön & Türe Özel Ekipman Yükle** (yazılımsal hız `-%40` düşüşle `~0,27 m/s`).
  4. **Özel Yakalama Düellosu (`6–10 sn`) & Ağır Tahliye** (`~0,22–0,25 m/s` hızla Base'e dönüş + oda aydınlanma zaferi).

---

## 2. Deep Research Öneri Havuzu *(Sonraki Oturumda Seçilip Özelleştirilecek)*

### 5 Özgün Hayalet Türü & Türe Özel Yakalama Düelloları
| Hayalet Türü | İmza Davranış | 3 Aktif Kanıt | Base'den Özel Ekipman | Özel Yakalama Mekaniği (`6–10 sn`) |
|---|---|---|---|---|
| **1. Gölge Sürüngeni** *(The Occluder)* | Açık alana çıkmaz; 18 cm'den eşya arkasından Soft Occlusion ile dikizler | Fener değince mobilya arkasına fırlar + duman; 2D haritada sahte gölge engeli; zeminde UV sürünme izi | **Flaş-Ağ Kapsülü** | Mobilya kenarında RGB tam beyaz flaşla `2 sn` sersemlet → ağ at → jiroskopla kaçış yönünün tersine çek |
| **2. Yankı Paraziti** *(Acoustic Mimic)* | Sessiz süzülür, 360° arka kör noktadan yaklaşır | Buzzer 3 notalı sorguya `1,5 sn` sonra 3D seste bozuk yankı; arkadan HUD parazit yayı; fener titreme + mavi-beyaz LED | **Rezonans Diyapazonu** | Buzzer'ın çaldığı hedef frekansı ekrandaki dalga barıyla `4 sn` ritmik eşleştirip kilitle |
| **3. Kıvılcım Poltergeist'i** *(Kinetic Saboteur)* | Robot elektroniğini bozar, sanal nesneleri mobilya derinliğine fırlatır | Yakında RGB LED kırmızı-yeşil kaotik çakar; savrulan yerde UV kırılma lekesi; buzzer'a statik "tık-tık" | **Manyetik Topraklama Kafesi** | Kule yakınına topraklama çapası bırak → *Ghostbusters* bağıyla kuleye sürüklerken direksiyonla dengeyi koru |
| **4. Zaman Sapması** *(Stutter Wraith)* | 60 FPS dünyada `7,5 FPS` kare atlamalı hareket; robot durunca görünmezleşir | Fener altında 3 saydam *afterimage*; 2D haritada engeli delmeden `2 m` sıçrama; havada mor UV rün izi | **Stasis Prizması** | `1,5 sn` Stasis ışınıyla sıçramasını dondur → ağır prizma kapsülüyle dibine girip mühürle |
| **5. Kızıl Mühür Bekçisi** *(Tower Revenant)* | Odadaki 4 yüzlü 3D kulelerden birini işgal eder, etrafına zincir örer | İşgal ettiği kulenin yalnızca **1 yüzünde** UV mühür (kulenin etrafında dön!); `1,5 m`'de fener kızıla döner; buzzer'a derin tek gong | **Mühür Sökücü Reaktör** | Kulenin UV mühürlü doğru yüzüne yanaşıp mührü çöz → açığa çıkan öfkeli hayaleti kısa kovalamacayla reaktöre çek |

### 4–7 Adet Fiziksel 3D Baskı Kulenin İstasyon Rolleri
- **Jüri Demosu (4 Kule, ~3,5×3,5 m, ~4 dk 15 sn akış):**
  1. **Komuta Üssü (BASE Dock):** Ekipman yükleme, kanıt/hayalet teslimi, yükseltme.
  2. **Faraday Sığınağı:** `~40 cm` içine girip fener kapatınca `15 sn` kalkan (`25 sn` soğuma — camping önler).
  3. **Rezonans Pilonu:** Yanında buzzer çalınca 2D haritada hayaletin saklandığı yerde geçici blip yakar *(bedeli: av barını hızla doldurur)*.
  4. **Mühür / Şarj İstasyonu:** UV & yakalama kapasitörünü `3 sn`'de doldurur (+ Kızıl Mühür Bekçisi işgal edebilir).
- **Ev Modu (5–7 Kule Ekstra Roller):**
  5. **Uzaktan Sensör Rölesi (Tripwire):** İki kule/mobilya arasına sanal lazer tetikleyici örer, hayalet geçince haritada alarm yakar.
  6. **Akustik Yem Vericisi (Decoy):** `6 sn` hayaleti kendi üstüne çeker (ağır yükle tahliye koridoru açar).
  7. **Overclock Kapısı (Turbo Gate):** Ağır yükle yanından geçince `4 sn` motor hız limitini geçici açar (LED mavi-beyaz).

### Hikâye, Vaka Modifiye Edicileri & Gelişim
- **Önerilen Çerçeve (*M.E.R.K.E.Z.*):** Parazit varlıklar 18 cm'lik yer katmanında yaşar; insan temasında algı bozdukları için odaya yalnızca zırhlı keşif robotu (*Kapsül-09*) ve pasif çapa kuleleri girer.
- **20+ Tur Tekrar Oynanabilirlik:** Her vakada rastgele **Oda Anomali Modifiye Edicisi** (*Yoğun Statik*, *Sessiz Avcı*, *Yalancı Yankı*, *Daralan Sığınak*, *Çift Katman*) + 3 vakalık **Sözleşme Kotası** (ekstra sanal kalıntı taşıma / hayalet-UV fotoğrafı çekme).
- **Fiziksel-Sanal Gelişim:**
  - *Şasi Motor Torku (PWM):* Ağır kitte hız kaybı `-%40 (0,27 m/s)` → `-%20 (0,36 m/s)`.
  - *Fener & UV:* `32° / 2,5 m` → `48° / 4 m`, düşük titreme.
  - *Arduino Buzzer:* Geniş sorgu + tek kullanımlık av saptırıcı **"Yem Sinyali"**.
  - *RGB LED & 2D Radar:* `1,5 sn → 2,5 sn` strobe, haritada yön izi `2 sn → 5 sn`.

---

## 3. Yapay Karanlık + 3D Fener/UV & Kokpit UI/UX Teknik Özeti
- **Unity 6.3 LTS URP (Exynos 2100 / Mali-G78 Dostu):**
  - Tek bir **Full Screen Pass Renderer Feature** HLSL shader'ı (ayrı Post-Processing Volume ve Bloom YOK — vignette, soğuk gece tabanı, hafif gren, 3D fener parlaması tek geçişte `half` hassasiyetle).
  - **Vulkan + Native RenderPass**, MSAA kapalı, **URP Depth Texture KAPALI** *(DAv2 `252×252` zaten elimizde → Copy Depth maliyetinden tam kurtuluş!)*, Render Scale `0.75–0.85` (UI yerel tam çözünürlükte keskin kalır), tüm 3D dokularda mipmap açık.
  - **4-Texel Joint Bilateral Örnekleme:** RGB luma kenar rehberiyle `252×252` derinlik kenarları gerçek mobilya kenarına yapışır (hale/halo yok).
  - **Eşzamanlı Fener Titremesi:** Tek `flickerIntensity` parametresi hem shader'daki 3D feneri hem gerçek robottaki beyaz RGB LED'i aynı anda titretir!
  - **60 FPS Fener/Jiroskop:** 15 FPS kamera üzerinde fener konisi ve UI 60 FPS akıcılıkta tepki verir. *(Not: AR dünya katmanı poz kilidi `ar-world-locked-mimari.md` kurallarına sadık kalır.)*
- **Kokpit Arayüzü & Kontrol Ergonomisi:**
  - Alt `%18–22` koyu metalik/cam **Rover Alt Kokpit Konsolu** (robot alt şasisini gizler; hız/ağırlık ibresi + fener/UV ısı barı); orta `%70–75` tamamen açık.
  - Gece dostu palet: `#0B132B` koyu lacivert zemin, `#00F5D4` siyan, amber, `#FF0054` kırmızı *(keskin `#FFFFFF` yasak)*.
  - **Sol alt:** 2D harita (tek dokunuş *Otonom Git*, basılı sürükle *Anlık Manuel Joystick*) · **Sağ alt:** Maks 3 büyük tuş (Fener/UV/Kapalı, Buzzer Sorgu, Yakalama) · **Üst sağ:** Oyunu durdurmayan katlanır Kanıt Defteri (`5×3` eleme matrisi) · **Kenarlar:** 360° ince tehdit nabız yayı · **Tüm gövde:** Jiroskop bakış/fener + çok katmanlı haptik (engel darbesi, ağır motor titreşimi, çift vuruşlu kalp atışı).

---

## 4. Doğrulanmış Ücretsiz / Açık Lisanslı Asset Kaynakları & 2 Kişilik Üretim Planı
- **3D Modeller (Tek Stil Bütünlüğü — CC0):**
  - **KayKit** (tek `128×128` gradient atlas, Unity ölçekli `.fbx`, CC0): https://kaylousberg.itch.io/ · https://itch.io/c/5279884/free-3d-kay-kit-assets
  - **Kenney** (48.000+ 2D/UI & 4.800+ glTF, CC0): https://kenney.nl · https://github.com/shorepine/kenney
  - **Quaternius** (rigli/animasyonlu düşük poligon canavarlar, CC0): https://quaternius.com/ · **Poly Pizza:** https://poly.pizza/
- **2D İkon & Font:**
  - **Game-icons.net** (CC BY 3.0 — **atıf zorunlu!**): https://game-icons.net/tags/abstract.html
  - **Fontlar:** Share Tech Mono (SIL OFL) & Orbitron (Google Fonts — Türkçe glyph kontrol edilecek).
- **VFX & Shader:**
  - **Cartoon FX Remaster Free** (50 efekt, URP): https://assetstore.unity.com/packages/vfx/particles/cartoon-fx-remaster-free-109565
  - **UniVFXShader (URP):** https://github.com/haw2fregel/UniVFXShader
- **Profesyonel Ses (SFX):**
  - **Sonniss GDC 2026** (7,47+ GB ücretsiz, atıf gerekmez — **KRİTİK LİSANS YASAĞI: AI/ML araçlarına eğitim/girdi olarak yüklemek KESİNLİKLE yasaktır!**): https://gdc.sonniss.com/
  - **CC0 Alternatifler:** Kaino SFX (https://kaino.dev/library/sfx), LotsOfSounds (https://www.lotsofsounds.com/), Freesound (yalnızca CC0 filtresi: https://freesound.org/).
- **AI 3D Üretim Hattı (Meshy v6/v7, Tripo):** Ham `.glb/.fbx` doğrudan Unity'ye alınmaz → Blender'da `1.500–3.000 üçgen` decimate + ortak `128×128` renk atlası veya tek tip URP Fresnel hayalet shader'ı.
- **2 Kişilik Ekip & 4 Haftalık Dikey Dilim (Vertical Slice) Kuralı:**
  - **Geliştirici A:** Theta S + DAv2 + 3D kule `SQPnP` + `SE(2) EKF` + Full Screen Pass fener/UV shader + RGB/buzzer/otonom kontrol.
  - **Geliştirici B:** Hayalet FSM'leri + kule istasyon mantığı + Kanıt Defteri & kokpit UI + ses/haptik + KayKit/Blender asset entegrasyonu.
  - **Kilitleme Kuralı:** İlk 4 haftada **1 hayalet + 4 kule + çalışan 3D fener & Soft Occlusion** ile oynanabilir çekirdek döngü kanıtlanmadan diğer 4 hayalete geçilmez!

---

## 5. Kaldığımız Yer (Bir Sonraki Oturumun İlk Gündemi)
- [ ] Bu rapordaki 5 hayalet türünü, 7 kule rolünü ve gelişim/modifiye edicileri birlikte inceleyip kendi özgün nihai setimizi seçmek/özelleştirmek.
- [ ] **Aşama 4:** Kontrol şemasını netleştirmek (jiroskop direksiyon vs. jiroskop bakış/fener ayrımı — ikisinin çakışmaması kritik!).
- [ ] **Aşama 5:** Kokpit UI tel kafesi + Gemini görsel üretim prompt şablonları.
- [ ] **Aşama 6:** RGB LED & Arduino buzzer ses/melodi sözlüğü + 3D baskı kule CAD/görünüm tasarımı.
- [ ] **Aşama 7:** Nihai `docs/oyun-tasarimi.md` ve canlı jüri demo akışı.
