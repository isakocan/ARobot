# Stillhouse Inc. — Revize ve İyileştirme Listesi

Son güncelleme: 2026-12-11

## A) Hızlı Düzeltmeler & 4 Temel Çekirdek Sorunu (Tamamlandı — 11 Ara)
- [x] **Ters derinlik / fren / açık zemin hatası:** `CanliOnKamera` ters çevirme kaldırıldı, MiDaS doğrudan GPU `RenderTexture` alıyor, anlık ön sensör kontrolüyle ileri sürüş takılmıyor, engel varsa ekranda temaya uygun `"Ön sensör: engel"` uyarısı çıkıyor.
- [x] **Canlı ArUco + ucuz görsel odometri + durgun kilit (`ZUPT`):** `GorselOdometri.cs` + `ArucoKonumlayici.cs` birleştirildi (gerçek kayıtta `0.35 ms/kare`, `%99.5` kilit, dururken `0°` titreme).
- [x] **360° dikiş yumuşatma + tam ekran 360° bakış:** 4:3 yan siyah boşluklar kalktı, ekranda sürükleyerek (PC'de Q/E) 360° bakma + `"Ortaya Dön"` tuşu eklendi.
- [x] **Sabit joystick, seri sürüş ve klavye:** Joystick sabitlendi, PC'de WASD/ok desteği eklendi, `"Sürüş Modu"` etiketi + titreşim hissi + zayıf sinyal uyarısı + kuleye ilk kilitlenmede sinyal ışını animasyonu eklendi.
- [x] **Büyük 3B Kapı (portal efektli) ve Sinyal Kulesi:** ArUco kâğıdını örtecek boyuta büyütüldü.
- [x] **Açılış, Türkçe postalar ve Menü:** `1978` kalktı, okunurluk arttı, tüm e-postalar (Operatör 7 dâhil) Türkçeye çevrildi, Menüye ses seviyesi geldi ve "İşi burada bitir" kaldırıldı.

## B) Büyük Tasarım & Oynanış Revizeleri (Tamamlandı — 11 Ara)
- [x] **Daha zengin açılış hikayesi + interaktif eğitim:** 5 sahnelik yeni tanıtım ("Kimsin / Neredesin / Ne yapıyorsun") eklendi, eğitim adımları yeni envanter çubuğuna göre güncellendi.
- [x] **Özel oyun parası simgesi (`SK`):** Tüm ekranlardaki `$` işareti yerine özel geometrik Stillhouse Kredi simgesi ve `SK` birimi getirildi.
- [x] **3B Etkileşimli Robot Marketi (eski Tedarik):** Adı "Market" oldu. Sol tarafta 3B robot standında dönüyor, üzerindeki 7 geliştirilebilir parçaya (`Batarya`, `Dişli`, `Far`, `Tampon`, `Kanca`, `Kamera`, `Kese`) doğrudan dokunulabiliyor.
- [x] **Saha Kitabı, Defter, Çalışan Belgesi ve Raporlar yenilemesi:**
  - Saha Kitabı yoğun düz yazı yerine renkli enerji rozetleri ve ferah kart bloklarıyla (`İZLERİ`, `HUYU`, `DİKKAT`, `YAKALAMA`) yenilendi.
  - Çalışan Belgesi vintage krem kâğıt, şirket arması ve `AKTİF PERSONEL` damgalı resmi personel kimliğine dönüştürüldü.
  - Teşhis Defteri 5 özel renkli enerji simgesi + 2×5 3B yaratık kataloğu ve hızlı kitap geçişiyle sıfırdan tasarlandı.
  - Raporlardaki ham 5 element satırı yerine temiz `"Kanıtlar"` özeti ve atmosferik vaka adı eklendi.
- [x] **Ofis akışı ve Bilgisayar:** "Sıradaki Görev" karmaşası `"VAKA DOSYASI ›"` ile tek akışa indirildi, `"İş #2"` yerine gerçek vaka adları getirildi (*Gece Yarısı Tıkırtısı*, *Soğuk Koridor* vb.), Bilgisayar ekranına CRT çizgileri ve yakın kamera odağı eklendi.
- [x] **Robot Standı ve zarif kaput görünümü:** Kafa karıştıran metinler sadeleştirildi, 3B kaput kamerada daha alçak ve zarif ("içindeymiş gibi") konumlandırıldı.
- [x] **Alet seçimi & Saha HUD yenilemesi:**
  - Çember yerine alt ortada 1 tıkla çalışan 3 slotluk envanter çubuğu (`1`, `2`, `3`) + titreşim eklendi.
  - **Far** (far simgeli), **Telsiz** ve **Fotoğraf** sağ altta 3 ayrı sabit simge tuşuna ayrıldı.
  - Sol üstte cam tüplü belirgin **Termometre** göstergesi eklendi.
  - Hazırlık ekranında 5 Tür + 5 Yakalama aleti ve 3 slot birlikte netleştirildi.
- [x] **Ses efektleri:** Tekrar spam'ini önleyen bekleme süresi ve daha dengeli ses seviyeleri ayarlandı.
- [x] **AR sabitliği (ucuz görsel odometri):** `GorselOdometri.cs` + `ZUPT` canlı robota bağlandı.

## C) Sıradaki Fiziksel Robot Testi (Robot Yanına Gelince)
- [ ] Yeni `robot_paneli.py` dosyasını Jetson'a aktar (çoklu Wi-Fi kaydetme için).
- [ ] Android APK derle, onay alarak telefona kur ve gerçek robotla saha turu test et.

## D) En Son Yapılacak (Tüm Oyun Bitince Hatırlat!)
- [ ] **İngilizce / Türkçe dil desteği:** Ayarlardan değiştirilebilen tam İngilizce ve Türkçe dil seçeneği.
