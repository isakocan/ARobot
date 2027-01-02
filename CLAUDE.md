# ARaki / ARobot — Bitirme Projesi

360° kameralı fiziksel robot araç + telefon (Unity) ile ev içinde oynanan AR oyunu ve Ar-Ge konumlandırma/haritalama sistemi. 2 kişilik ekip (YTÜ BLM9000). Türkçe yanıtla.

> **Önce `docs/guncel-durum.md` oku.** "Claude'un kaldığı yerden devam et" denirse oradaki **DEVİR** bölümünü uygula. Neredeyiz, ne yaptık, ne araştırdık orada. İş üç parçaya bölündü: `docs/1-konum-harita.md`, `docs/2-ar-sabitlik.md`, `docs/3-oyun.md`. Bu dosyayla çelişirse o belgeler geçerlidir. Gemini önerileri karar değildir, belgelerde "öneri" diye ayrı tutulur.

## Donanım (Sabit)
- **Jetson Nano 4 GB** (Maxwell, Orin DEĞİL; JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2.1, 5W pil modu).
- **Ricoh Theta S** (USB UVC, çift balık gözü MJPEG 1280×720 @ 15 fps, mercek yüksekliği ~18 cm — ArUco ile oto-kalibre).
- **Şasi & Kontrol:** 4 tekerlekli kızaklı (skid-steer) sumo robot (~0,45 m/s), Arduino Uno + Pololu Dual VNH5019, röle→LED (pin 3, LOW=açık), buzzer (pin 11). **Enkoder YOK, kalıcı IMU YOK, LiDAR/mesafe sensörü YOK.**
- **Pil:** 4S LiPo 14,8 V 5200 mAh — **15,0 V altına inilmez.**
- **Telefon:** Samsung S21+ (**Exynos 2100**, Mali-G78 GPU + 26 TOPS NPU; Android, Unity 6.3 LTS URP). iOS/Mac derleme desteği var. Tek çipe (ör. Qualcomm QNN) kilitlenmez; çoğu telefonda hızlı çalışacak çapraz platform motorlar (Vulkan/NCNN, LiteRT, ONNX Runtime, Unity Inference Engine) tercih edilir.

## Mimari (karar 5 Ara 2026, ayrıntı `docs/1-konum-harita.md`)
- **ROS kullanılmıyor.**
- **Jetson Nano 5W (hafif):** yalnız 15 fps H.264 video (`1280×720`, ~4 Mbit) + UDP motor kontrolü.
- **Telefon (S21+):** ArUco tespiti (C++ OpenCV, 15 fps, 18×18 cm işaretler) + ucuz CPU odometri (yalnız ArUco boşluğunda) + poz birleştirici + ön yüz derinlik **`MiDaS-V2` FP16 `256×256`** (Mali-G78 GPU ~24 ms, 2 m açık zemin haritası, yumuşak erimeli örtme, yumuşatılmış 3D fener/karanlık ve çarpışma freni için) + Unity 6.3 URP.
- **Bırakıldı:** XFeat, DINOv2 yer tanıma, SLAM/poz grafı, kayıtlı 2B harita, bulanıklık kapısı, Jetson'da ArUco. Depth Anything V2 Small S21+ GPU'sunda açılmıyor (CPU 158–222 ms).
- **Varsayım:** Robot oyunda ArUco işaretlerini büyük oranda görür (işaretsiz uzun bölüm istisna).
- **Oyun (Adım 3):** Sıfırdan tasarlanacak (eski `docs/oyun-kurgusu.md` geçersiz).
- **Hızlı oyun (ayrı uygulama, 17 Ara 2026):** Jüriye oynatılacak 2-3 dakikalık yarış (isimli hayalet, dönüşen dünyalar: çayır → şehir/uzay/deniz/lav, rampa ve yıldız, küçük gezegen bitişi, kompakt direksiyon başı ve eğerek sürme ayarları, yerel ağda 4 kişilik çok oyunculu Yarış/Safari/Serbest — ilk robota bağlanan gerçek robotla, diğerleri ev sahibinin 360° oda görüntüsü üstünde sanal arabayla, ortak yaratık/oyuncak/top/tema; 28 Ara gece gerçek çok cihazlı test düzeltmeleri tamamlanıp PC ve S21+'a kuruldu) ve yaratık yakalama (Safari, robot pistte kendisi gider, oyuncu voleybol topu atar, yakaladıkça nitro dolar), serbest sürüş (pistsiz, oda parka döner, tema seçimi var). Stillhouse'tan bağımsız. İş emri `docs/hizli-oyun/0-once-oku.md`, kod `unity/Assets/HizliOyun/`.

## Kurallar
- Robotu hareket ettiren her başlatma için o anki açık onay gerekir.
- Çalışılan ayrı dalda (`feat/...`) anlamlı değişikliklerden sonra kullanıcı sormadan otomatik `git commit` ve `git push` yap (`main`'e doğrudan push etme).
- **Derin Araştırma & Asset İstemleri (Gemini Deep Research / Görsel Üretim):** Yalnızca gerçekten büyük, kritik veya bilinmeyen konularda (basit/ufak işlerde değil — ufak soruları biriktirip toplu tek istemde) kopyala-yapıştır **Gemini Deep Research** istemi hazırla. **ÖNEMLİ:** Hem Deep Research hem görsel/asset üretimi için kullanıcıya ekstra `.md` dosyası ekletme (dosya eklemek bozuyor); her istemi **tek parça, kendi kendine yeterli (full self-contained)** olarak gerekli bağlamla birlikte doğrudan yaz.
- **AR çizimi silinmez, titremez:** yeni AR nesnesi yazmadan ya da görünürlük koduna dokunmadan önce `docs/2-ar-sabitlik.md` 2.5b okunur, sonra en az üç gerçek turda `tools/hizli_oyun/pist_olc.py` çalıştırılır (aynı hata iki oyunda da tekrarladı, 26 Ara 2026).
- UI/UX profesyonel, akıcı ve özgün olmalı; jenerik görünüm istenmiyor.
- Kullanıcıya sormadan tasarım kuralı/karar koyma, öneriyi karar gibi yazma.
- Güncel durum, ölçümler ve yapılacaklar: `docs/guncel-durum.md` ve parça belgeleri.
- **Belgeleri eksiksiz okuma kuralı (ZORUNLU):** Her teknik değişiklik, hata ayıklama veya yeni çözüm öncesi `docs/` altındaki ilgili tüm `.md` belgeleri (`guncel-durum.md`, `1-konum-harita.md`, `2-ar-sabitlik.md`, `olasi-sorunlar.md`, `revize-notlari.md`, `robot-teknik-notlar.md` vb.) satır satır okunur, daha önce bulunmuş nedenler ve kararlar atlanmaz.
