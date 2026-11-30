# ARaki / ARobot — Bitirme Projesi

360° kameralı fiziksel robot araç + telefon (Unity) ile ev içinde oynanan AR oyunu ve Ar-Ge konumlandırma/haritalama sistemi. 2 kişilik ekip (YTÜ BLM9000). Türkçe yanıtla.

## Donanım (Sabit)
- **Jetson Nano 4 GB** (Maxwell, Orin DEĞİL; JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2.1, 5W pil modu).
- **Ricoh Theta S** (USB UVC, çift balık gözü MJPEG 1280×720 @ 15 fps, mercek yüksekliği ~18 cm — ArUco ile oto-kalibre).
- **Şasi & Kontrol:** 4 tekerlekli kızaklı (skid-steer) sumo robot (~0,45 m/s), Arduino Uno + Pololu Dual VNH5019, röle→LED (pin 3, LOW=açık), buzzer (pin 11). **Enkoder YOK, kalıcı IMU YOK, LiDAR/mesafe sensörü YOK.**
- **Pil:** 4S LiPo 14,8 V 5200 mAh — **15,0 V altına inilmez.**
- **Telefon:** Samsung S21+ (**Exynos 2100**, Mali-G78 GPU + 26 TOPS NPU; Android, Unity 6.3 LTS URP). iOS/Mac derleme desteği var. Tek çipe (ör. Qualcomm QNN) kilitlenmez; çoğu telefonda hızlı çalışacak çapraz platform motorlar (Vulkan/NCNN, LiteRT, ONNX Runtime, Unity Inference Engine) tercih edilir.

## Mimari (Adım 1 Doğrulandı)
- **ROS kullanılmıyor.**
- **Jetson Nano 5W (Hafif):** 15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi dostu) + 3 aşamalı bulanıklık kapısı + sıkıştırılmamış ham görüntüde ArUco (18×18 cm) + motor kontrol.
- **Telefon — S21+ & Genel Mobil (Ağır AI + AR):** Depth Anything V2 Small (`252×252`, Apache-2.0) + DINOv2-GeM ücretsiz döngü kapatma + `4×256×256` Küp Harita XFeat (Apache-2.0) + 2-Nokta Düzlemsel RANSAC + 3-DoF PnP + SE(2) Poz Grafı + Dinamik Gövde/Anten Maskesi + Canlı AR Occlusion + 2D Log-Odds Harita & Frontier.
- **Oyun (Adım 3):** Sıfırdan tasarlanacak (eski `docs/oyun-kurgusu.md` geçersiz).

## Kurallar
- Robotu hareket ettiren her başlatma için o anki açık onay gerekir.
- Çalışılan ayrı dalda (`feat/...`) anlamlı değişikliklerden sonra kullanıcı sormadan otomatik `git commit` ve `git push` yap (`main`'e doğrudan push etme).
- **Sürekli Derin Araştırma (Gemini Deep Research):** Tahmin yürütmek yerine belirsiz kalan her kritik konuda (yeni model, algoritma, oyun tasarımı, UI/UX, mobil/GPU hızlandırma, mimari karar, bilinmeyen performans/uyumluluk) kullanıcıyı proaktif olarak **Gemini Deep Research** kullanmaya yönlendir ve sormadan doğrudan kopyala-yapıştır derin araştırma istemi hazırla. Kullanıcı temel proje bağlamını içeren `docs/arastirma-baglami.md` dosyasını her araştırmaya ek olarak yükleyeceği için istemlerde donanım/mimari özetini tekrar etme; ekli dosyaya atıf yapıp doğrudan araştırma konusuna odaklan. (Mimari veya temel yetenekler değişirse `docs/arastirma-baglami.md` dosyasını da güncel tut.)
- UI/UX profesyonel, akıcı ve özgün olmalı; jenerik görünüm istenmiyor.
- Doğrulanmış teknik özet ve ölçüm sonuçları: `docs/yeni-mimari-durum.md`.
