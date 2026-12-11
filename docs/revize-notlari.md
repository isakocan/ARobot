# Stillhouse Inc. — Revize ve İyileştirme Listesi

Son güncelleme: 2026-12-11

## A) Hızlı Düzeltmeler & 4 Temel Çekirdek Sorunu (Tamamlandı — 11 Ara)
- [x] **Ters derinlik / fren / açık zemin hatası:** `CanliOnKamera` ters çevirme kaldırıldı, MiDaS doğrudan GPU `RenderTexture` alıyor, anlık ön sensör kontrolüyle ileri sürüş takılmıyor, engel varsa ekranda temaya uygun `"Ön sensör: engel"` uyarısı çıkıyor.
- [x] **Canlı ArUco + ucuz görsel odometri + durgun kilit (`ZUPT`):** `GorselOdometri.cs` + `ArucoKonumlayici.cs` birleştirildi (gerçek kayıtta `0.35 ms/kare`, `%99.5` kilit, dururken `0°` titreme).
- [x] **360° dikiş yumuşatma + tam ekran 360° bakış:** 4:3 yan siyah boşluklar kalktı, ekranda sürükleyerek (PC'de Q/E) 360° bakma + `"Ortaya Dön"` tuşu eklendi.
- [x] **Sabit joystick, seri sürüş ve klavye:** Joystick sabitlendi, PC'de WASD/ok desteği eklendi, `"Sürüş Modu"` etiketi + titreşim hissi + zayıf sinyal uyarısı + kuleye ilk kilitlenmede sinyal ışını animasyonu eklendi.
- [x] **Büyük 3B Kapı (portal efektli) ve Sinyal Kulesi:** ArUco kâğıdını örtecek boyuta büyütüldü.
- [x] **Açılış, Türkçe postalar ve Menü:** `1978` kalktı, okunurluk arttı, tüm e-postalar (Operatör 7 dâhil) Türkçeye çevrildi, Menüye ses seviyesi geldi ve "İşi burada bitir" kaldırıldı.

## B) Büyük Tasarım & Oynanış Revizeleri (Yarın — Özenli Tasarım Turu)
- [ ] **Daha zengin açılış hikayesi + interaktif eğitim (tutorial):** "Ben neredeyim, neciyim, ne yapıyorum?" sorusunu kademeli ve merak uyandırıcı şekilde anlatsın; aletleri ve oyunu öğreten kısa eğitim.
- [ ] **Özel oyun parası simgesi:** `$` dolar işareti yerine Stillhouse'a özel oyun parası simgesi.
- [ ] **Market (eski Tedarik):** Adı "Market" olsun. Ortada robotun 3B modeli dursun, geliştirilebilir parçalar model üzerinde seçilsin, 4 yerine daha çeşitli yükseltmeler olsun.
- [ ] **Saha Kitabı, Defter, Çalışan Belgesi ve Raporlar yenilemesi:**
  - Daha kaliteli, az yoran tipografi ve görsel hiyerarşi (Saha Kitabı yoğun düz yazı olmaktan çıksın).
  - Çalışan Belgesi gerçek kağıt/kimlik kartı gibi görünsün.
  - Defter ve 5 enerji/element simgeleri sıfırdan daha şık, katalog/kart tarzında tasarlansın.
  - Raporlar ekranındaki "Defter: 5 element" garip satırı düzeltilsin, daktilo raporu daha estetik olsun.
- [ ] **Ofis akışı ve Bilgisayar:**
  - "Sıradaki Görev" tuşu karmaşasını çöz (Bilgisayarla aynı işi yapıp kafa karıştırmasın; ya tek kapı olsun ya doğrudan hazırlığı açsın).
  - "İş #2 / İş #3" yerine gerçek atmosferik görev/vaka adları olsun.
  - Bilgisayara basınca kamera monitöre iyice yaklaşsın, ekran gerçekten monitörün içindeymiş gibi hissettirsin.
- [ ] **Robot Standı gerçek önizleme + temiz metin:** "Kayıtlı saha turuyla deneme modu" gibi kafa karıştıran metni sadeleştir; Kaput / Gizli / Kanca Ucu önizlemelerinde şematik çizim yerine gerçek oyun içi görüntü kullan.
- [ ] **Robot gövdesi (kaput) görünümü:** Gövde kamerada fazla ileri ve kaba duruyor; gerçek 3B robot modelinin üst/burun kısmını daha zarif, "içindeymiş gibi" konumlandır.
- [ ] **Alet seçimi & HUD yenilemesi:**
  - Çember yerine (veya alternatif) üstte/yanda tek tıkla seçilen envanter çubuğu (hotbar) + basma hissi + titreşim.
  - **Far** (far simgeli), **Telsiz** ve **Fotoğraf** ayrı sabit tuşlar olsun (envanter slotu yemesin).
  - **Termometre** sol üstte ayrı, belirgin simgeyle gösterilsin.
  - Slot/alet mekaniği netleştirilsin (yakalama aleti için geri dönme garip olmasın).
- [ ] **Ses efektleri:** Daha az spam, daha profesyonel ve dengeli ses tasarımı.
- [ ] **AR sabitliği (ucuz görsel odometri):** Canlı robot testinde ArUco görünmediği anlar için telefon tarafında ucuz görsel takip (optical flow) eklenerek 3B nesnelerin kayması engellensin.

## C) En Son Yapılacak (Tüm Oyun Bitince Hatırlat!)
- [ ] **İngilizce / Türkçe dil desteği:** Ayarlardan değiştirilebilen tam İngilizce ve Türkçe dil seçeneği.
