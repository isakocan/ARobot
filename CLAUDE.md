# ARaki / ARobot — Bitirme Projesi

360° kameralı fiziksel robot araç + telefon (Unity) ile ev içinde oynanan AR oyunu ve Ar-Ge konumlandırma/haritalama sistemi. 2 kişilik ekip (YTÜ BLM9000). Türkçe yanıtla.

> **Önce `docs/guncel-durum.md` oku.** Neredeyiz, ne yaptık, ne araştırdık orada. İş üç parçaya bölündü: `docs/1-konum-harita.md`, `docs/2-ar-sabitlik.md`, `docs/3-oyun.md`. Bu dosyayla çelişirse o belgeler geçerlidir. Gemini önerileri karar değildir, belgelerde "öneri" diye ayrı tutulur.

## Donanım (Sabit)
- **Jetson Nano 4 GB** (Maxwell, Orin DEĞİL; JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2.1, 5W pil modu).
- **Ricoh Theta S** (USB UVC, çift balık gözü MJPEG 1280×720 @ 15 fps, mercek yüksekliği ~18 cm — ArUco ile oto-kalibre).
- **Şasi & Kontrol:** 4 tekerlekli kızaklı (skid-steer) sumo robot (~0,45 m/s), Arduino Uno + Pololu Dual VNH5019, röle→LED (pin 3, LOW=açık), buzzer (pin 11). **Enkoder YOK, kalıcı IMU YOK, LiDAR/mesafe sensörü YOK.**
- **Pil:** 4S LiPo 14,8 V 5200 mAh — **15,0 V altına inilmez.**
- **Telefon:** Samsung S21+ (**Exynos 2100**, Mali-G78 GPU + 26 TOPS NPU; Android, Unity 6.3 LTS URP). iOS/Mac derleme desteği var. Tek çipe (ör. Qualcomm QNN) kilitlenmez; çoğu telefonda hızlı çalışacak çapraz platform motorlar (Vulkan/NCNN, LiteRT, ONNX Runtime, Unity Inference Engine) tercih edilir.

## Mimari (deneniyor, ayrıntı `docs/1-konum-harita.md`)
- **ROS kullanılmıyor.**
- **Jetson Nano 5W (Hafif):** 15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi dostu) + 3 aşamalı bulanıklık kapısı + sıkıştırılmamış ham görüntüde ArUco (18×18 cm) + motor kontrol.
- **Telefon — S21+ & Genel Mobil (Ağır AI + AR):** Depth Anything V2 Small (`252×252`, Apache-2.0) + DINOv2-GeM ücretsiz döngü kapatma + `4×256×256` Küp Harita XFeat (Apache-2.0) + 2-Nokta Düzlemsel RANSAC + 3-DoF PnP + SE(2) Poz Grafı + Dinamik Gövde/Anten Maskesi + Canlı AR Occlusion + 2D Log-Odds Harita & Frontier.
- **Oyun (Adım 3):** Sıfırdan tasarlanacak (eski `docs/oyun-kurgusu.md` geçersiz).

## Kurallar
- Robotu hareket ettiren her başlatma için o anki açık onay gerekir.
- Çalışılan ayrı dalda (`feat/...`) anlamlı değişikliklerden sonra kullanıcı sormadan otomatik `git commit` ve `git push` yap (`main`'e doğrudan push etme).
- **Derin Araştırma & Asset İstemleri (Gemini Deep Research / Görsel Üretim):** Yalnızca gerçekten büyük, kritik veya bilinmeyen konularda (basit/ufak işlerde değil — ufak soruları biriktirip toplu tek istemde) kopyala-yapıştır **Gemini Deep Research** istemi hazırla. **ÖNEMLİ:** Hem Deep Research hem görsel/asset üretimi için kullanıcıya ekstra `.md` dosyası ekletme (dosya eklemek bozuyor); her istemi **tek parça, kendi kendine yeterli (full self-contained)** olarak gerekli bağlamla birlikte doğrudan yaz.
- UI/UX profesyonel, akıcı ve özgün olmalı; jenerik görünüm istenmiyor.
- Kullanıcıya sormadan tasarım kuralı/karar koyma, öneriyi karar gibi yazma.
- Güncel durum, ölçümler ve yapılacaklar: `docs/guncel-durum.md` ve parça belgeleri.
