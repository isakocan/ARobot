# Rapor notları

- Ara Rapor 1 teslim edildi (`Proje_Şablon_2026version/AraRapor_EN.tex`).
- Hocanın notları:
  - Yasal ve Ekonomik Fizibilite eklenmeli.
  - Giriş cümlesi 2-3 cümleye çıkmalı.
  - "its position" yerine "the robot's position" yazılmalı.
  - Diğer işaretler onay. Giriş, literatür, karşılaştırma tablosu, şemalar ve fizibilite övüldü.
- Ara Rapor 2: Bölüm 3 Sistem Tasarımı (genel görünüm ve önerilen metot, materyal ve veri kümesi, yöntemlerin kısa açıklaması). Teslim 4 Aralık 2026 Cuma.
- Ara Rapor 2 bitti (3 Ara): Türkçe `AraRapor2.tex` / `AraRapor2_TR.pdf`, İngilizce `AraRapor2_EN.tex` / `AraRapor2_EN.pdf` (21 sayfa, 26 kaynak). Masaüstünde "Ara Rapor 2.pdf" ve "Ara Rapor 2 ENG.pdf". Şekiller 30 Kas kaydından (robotik odası), kişiler bulanık. MiKTeX ile yerelde derlendi.
- Gemini Deep Research raporu geldi (3 Ara, masaüstünde "AR Robot Bitirme Projesi Araştırması.pdf", 77 sayfa). Süzülmüş sonuçlar aşağıda.

**Kaynaklar:** 45 künye Crossref ve arXiv'den tek tek doğrulandı, `Proje_Şablon_2026version/kaynaklar_ara2_aday.bib` içinde. Gemini klasik makalelerin çoğunu "doğrulanamadı" bırakmıştı, onlar da tamamlandı. Ara Rapor 1'deki PICCOLO sayfaları yanlıştı, 3293-3303 olarak düzeltildi. Gemini'nin "Coronado başlığı eksik" demesi yanlış, bizde tam. Gemini'nin "Look Both Ways" makalesi için verdiği konu yanlış, kullanılmayacak.

**Yasal fizibilite için:**
- Lisanslar: Depth Anything V2 Small Apache-2.0, Base/Large/Giant CC-BY-NC-4.0 (ticari kullanıma kapalı, Small'u seçme gerekçelerinden biri). XFeat ve DINOv2 Apache-2.0. Unity Personal son 12 ayda 200 bin USD gelirin altında ücretsiz. Poly Haven, Kenney, Quaternius CC0. OpenCV (4.5 ve sonrası) Apache-2.0, PyTorch BSD, GStreamer LGPL, JetPack NVIDIA lisansı. Bu son dördünü Gemini doğrulayamadı, yazmadan önce lisans sayfalarından bakılacak.
- Wi-Fi: BTK Kısa Mesafe Erişimli Telsiz (KET) Cihazları Yönetmeliği, 2,4 ve 5 GHz lisanssız. Birincil metnin linki bulunacak.
- KVKK (6698): kamera görüntüsü kişisel veri sayılabilir. Görüntü yalnız yerel ağda işleniyor, buluta gitmiyor. Kullanıcı denemesinde aydınlatma metni ve açık rıza alınır.
- Patent: EP2105179B1 (2008 başvurusu, kameralı uzaktan kumandalı araç, optik akışla konum, AR oyun). Akademik çalışmaya engel değil, ticarileşirse patent araştırması (FTO) gerekir.

**Ekonomik fizibilite için (kur 3 Ara 2026, 1 USD = 50,89 TL):**
- Jetson Nano 4 GB ~20.667 TL (direnc.net, Waveshare kiti), Theta S ikinci el ~108 USD (~5.496 TL, üretimden kalktı, yerine Theta X ~650 USD), Arduino Uno 1.922,50 TL, VNH5019 39,95 USD (~2.033 TL), 4S 5200 mAh LiPo 4.284 TL, şarj cihazı 1.990 TL, Wi-Fi kartı 1.644,50 TL, 1 kg mat PLA 612 TL. Doğrulanan robot parçaları ~39.000 TL.
- Fiyatı bulunamayanlar: motorlar, şasi, microSD, adaptör, RGB LED. Röle, buzzer ve kablo satırlarının linkleri başka ürüne gidiyor, yeniden bakılmalı.
- Karşılaştırma: RealSense D435 Türkiye'de 48.681 TL (yurt dışı ~490 USD). Yazılımsal derinlik bu maliyeti ortadan kaldırıyor. S21+ yenilenmiş 14.999 TL.
- İş gücü: yeni mezun yazılımcı net 40-60 bin TL/ay (anketler, resmi veri yok).
- Benzer ürünler: Mario Kart Live 99,99 USD, 2022 sonuna kadar 1,73 milyon adet satıldı. DJI RoboMaster S1 499 USD.
- Pazar: AR oyun 2026'da 13,8-23,7 milyar USD, yıllık büyüme %17-26. Akıllı oyuncak 15,7-25,7 milyar USD, %14,5-16.
- Mağaza: Google Play 25 USD tek sefer, App Store 99 USD/yıl, küçük geliştiricide komisyon %15.

**Donanım doğrulaması:** Jetson Nano 128 çekirdekli Maxwell GPU, 472 GFLOPS, 4 GB LPDDR4, 5/10 W. Theta S USB canlı yayın 1280×720 @ 15 kare/sn. Exynos 2100 Mali-G78 MP14, 26 TOPS. D435 ideal aralık 0,3-3 m, 2 m'de hata %2'nin altında.
- Üslup: noktalı virgül yok, az kalın yazı, zayıf yanlar öne çıkmaz, bol ve anlamlı tablo/şekil. Örnek: `Proje_Şablon_2026version/ÖrnekProjeler/Ornek_arge.pdf` (ana checkout'ta).
