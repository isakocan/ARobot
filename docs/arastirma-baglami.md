# ARobot — Hap Proje Bağlamı

- **Nedir:** 360° kameralı fiziksel küçük kara robotu + akıllı telefon (Unity) ile sıradan kapalı odada (~5×5–10×10 m, özel parkur olmadan) oynanan AR oyunu ve Ar-Ge konumlandırma/haritalama projesi (2 kişilik bitirme projesi).
- **Robot:** 4 tekerlekli kızaklı (skid-steer) şasi, **~0,45 m/s** maksimum hız (yazılımla hız/ivmelenme profili ayarlanabilir; enkoder, IMU ve LiDAR yok). Üzerinde yazılım kontrollü **RGB LED** (4 bacaklı) ve **buzzer** var (gerçek odada fiziksel renkli ışık ve ses/melodi çıkışı).
- **Kamera & Perspektif:** **Ricoh Theta S 360°** (15 FPS), mercek yerden **~18 cm** yüksekte ("kedi/böcek gözü" bakış açısı).
- **İşlem & Ağ:** **Jetson Nano 4 GB** (5W, hafif uç: 15 FPS H.264 video + 3 aşamalı bulanıklık kapısı + sıkıştırılmamış ham ArUco + motor/LED/buzzer) → 2.4 GHz Wi-Fi → **Samsung S21+** (**Exynos 2100**, Mali-G78 MP14 GPU + 26 TOPS NPU; **Unity 6.3 LTS URP**, tüm AI + AR burada; ROS yok; Qualcomm QNN gibi tek çipe kilitlenmeden genel Android/iOS uyumlu).
- **Canlı AR Occlusion:** Depth Anything V2 (ön yüz 15 FPS, 360° 3–4 FPS); yerdeki 3–4 cm engelleri ayırır. Sanal AR objeleri gerçek duvar, kutu, mobilya ve hareket eden insanların arkasına geçince gerçekçi gizlenir.
- **Konumlandırma:** 360° görsel odometri/SLAM (XFeat + DINOv2 döngü kapatma + 1–3 seyrek ArUco); hedef **<3–5 cm** konum, **<1–2°** yönelim.
- **Canlı 2D Harita & Otonomi:** Odadaki engellerin canlı 2D haritası çıkarılır; robot otonom keşif (Frontier) veya hedefe gitme yapabilir.
- **Tasarım Hedefi:** Telefonda AI ile eşzamanlı çalışacağı için GPU dostu ama stilize, özgün ve profesyonel UI/UX; hem oyuncuyu bağlayan yüksek eğlence hem de 3–5 dakikalık canlı demo etkisi. (Oyun türü, tema ve kontrol şeması açık.)
