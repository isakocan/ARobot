# ARaki / ARobot — Bitirme Projesi

360° kameralı fiziksel robot araç + telefon (Unity) ile ev içinde oynanan AR oyunu ve Ar-Ge konumlandırma/haritalama sistemi. 2 kişilik ekip (YTÜ BLM9000). Türkçe yanıtla.

## Donanım (Sabit)
- **Jetson Nano 4 GB** (Maxwell, Orin DEĞİL; JetPack 4.6, Ubuntu 18.04, Python 3.6, TensorRT 8.2.1, 5W pil modu).
- **Ricoh Theta S** (USB UVC, çift balık gözü MJPEG 1280×720 @ 15 fps, mercek yüksekliği ~18 cm — ArUco ile oto-kalibre).
- **Şasi & Kontrol:** 4 tekerlekli kızaklı (skid-steer) sumo robot (~0,45 m/s), Arduino Uno + Pololu Dual VNH5019, röle→LED (pin 3, LOW=açık), buzzer (pin 11). **Enkoder YOK, kalıcı IMU YOK, LiDAR/mesafe sensörü YOK.**
- **Pil:** 4S LiPo 14,8 V 5200 mAh — **15,0 V altına inilmez.**
- **Telefon:** Samsung S21+ (Snapdragon 888, Android, Unity 6.3 LTS URP). iOS/Mac derleme desteği var.

## Mimari (Adım 1 Doğrulandı)
- **ROS kullanılmıyor.**
- **Jetson Nano 5W (Hafif):** 15 FPS H.264 (~4 Mbit, 2.4 GHz Wi-Fi dostu) + 3 aşamalı bulanıklık kapısı + sıkıştırılmamış ham görüntüde ArUco (18×18 cm) + motor kontrol.
- **Samsung S21+ (Ağır AI + AR):** Depth Anything V2 Small (`252×252`, Apache-2.0) + DINOv2-GeM ücretsiz döngü kapatma + `4×256×256` Küp Harita XFeat (Apache-2.0) + 2-Nokta Düzlemsel RANSAC + 3-DoF PnP + SE(2) Poz Grafı + Dinamik Gövde/Anten Maskesi + Canlı AR Occlusion + 2D Log-Odds Harita & Frontier.
- **Oyun (Adım 3):** Sıfırdan tasarlanacak (eski `docs/oyun-kurgusu.md` geçersiz).

## Kurallar
- Robotu hareket ettiren her başlatma için o anki açık onay gerekir.
- Çalışılan ayrı dalda (`feat/...`) anlamlı değişikliklerden sonra kullanıcı sormadan otomatik `git commit` ve `git push` yap (`main`'e doğrudan push etme).
- Derin araştırma gerektiğinde (yeni model, algoritma, mimari karar, bilinmeyen hız/uyumluluk) kullanıcıya sormadan doğrudan kopyala-yapıştır **Gemini Deep Research** istemi yaz.
- UI/UX profesyonel, akıcı ve özgün olmalı; jenerik görünüm istenmiyor.
- Güncel teknik durum, ölçümler ve adım planı: `docs/yeni-mimari-durum.md`.
