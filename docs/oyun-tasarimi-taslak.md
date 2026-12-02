# ARobot — Yeni AR Oyun Tasarımı (Taslak & Yön Kararları)

> **Durum:** Adım 3 devam ediyor (2 Aralık 2026). Ana tema yönü ve teknik/fiziksel zemin belirlendi; detaylı hayalet türleri, ekipman/yakalama mekanikleri, level/gelişim ve kokpit arayüzü yeni oturumda **Gemini Deep Research** sonucuyla sıfırdan derinleştirilecek.
> **İlgili Teknik Belgeler:** `docs/yeni-mimari-durum.md`, `docs/otonom-ve-haritalama-mimarisi.md`, `docs/ar-world-locked-mimari.md`.

---

## 1. Kesinleşen Temel Yön ve Kararlar

### Ana Evren & Oynanış Yönü
- **Tema & His:** Gerçek bir ev/sınıf odasında geçen **Hayaletli Ev — Dedektiflik, Gerilim, Keşif ve Yakalama** oyunu (*Phasmophobia* esinli ama kendi özgün kurgusu ve *Luigi's Mansion* tadında canlı/eğlenceli yakalama aksiyonuyla hibrit).
- **Yapay Karanlık + Derinlikli 3D Fener + UV Modu (Özgün İmza Mekanik):**
  - Gerçek oda tamamen aydınlık kalır (marker, XFeat, Depth Anything V2 en yüksek doğrulukta çalışır).
  - Telefonda Unity URP shader'ı görüntüyü yapay gece/loş moda alır; elimizdeki canlı derinlik haritası sayesinde kokpit feneri gerçek 3D mesafeye göre yalnızca önündeki eşyaları aydınlatır (arkadaki duvar karanlıkta kalır).
  - Fener/UV açıldığında gerçek robottaki **4 bacaklı RGB LED** de eşzamanlı yanar.
- **Ana Döngü İskeleti (Detaylar sonraki oturumda yeniden tasarlanacak):**
  1. Evde/odada farklı dedektif araçlarıyla gezip ipuçları/kanıtlar toplama ve işaretleme (buzzer tepkisi, fiziksel form/siluet, UV izi vb.).
  2. Eleme sonucunda tek bir hayalet türüne ulaşma; bu sırada hayaletin tehdit/av anlarında gerçek eşya arkasına veya 3D kule sığınaklarına saklanma.
  3. Yakalanmadan **Base**'e dönüp o hayalet türüne **özel yakalama ekipmanını** alma → tekrar gidip ölmeden hayaleti yakalama ve Base'e getirme.
  4. **Çeşitlilik şartı:** Hep aynı döngü/aynı yakalama değil — farklı hayaletler, farklı ekipmanlar, farklı yakalama mekanikleri, şans işi nadir durumlar ve anlamlı gelişim (motor gücü, yük alınca fiziksel yavaşlama, RGB LED / buzzer / fener / ekipman yükseltmeleri).

### Fiziksel Kuleler (Markerlar) & AR Stabilitesi
- **3D Baskı Kuleler (Konsept A — 4 Yüzlü Pahlı Obelisk, Pilsiz):** Evde/odada ~2–2,5 m aralıklarla 4–7 adet şık, mat PLA gömme desenli 3D baskı kule (`~12×12×18 cm`, `%0 flip`, `2,3 cm` tek kule / `<1 cm` çoklu kule).
- **Her Kule = Oyunda Bir Olay:** Base (ana üs), saklanma/sığınak noktaları, sensör/şarj/tuzak istasyonları vb. (kesin roller sonraki oturumda detaylanacak).
- **Yere Çivili AR:** `0 ms` frame-locked video+poz (`60 FPS UI + 15 FPS kilitli AR dünya`), Double Sphere + `SE(2) EKF` + `DAv2` Soft Occlusion + Blob Shadow. **Önden iPhone Pro LiDAR taraması kullanılmayacak.**

### Arayüz & Fiziksel Donanım Fikirleri (Detaylanacak)
- **Araç İçi Kokpit / Vizör Arayüzü:** Robotun alt şasisini/kablolarını doğal biçimde gizler, göstergeleri dünya-içi (*diegetic*) ama okunaklı (Dead Space dersi) sunar.
- **Kontrol & His:** Jiroskop yatırma (direksiyon) + Dokun-Git (otonom A\*) + hassas manuel kontrol + 360° bakış + telefon haptik titreşimi.
- **Fiziksel Robot Dili:** 4 bacaklı **RGB LED** (renk/nabız) + **Arduino Buzzer** (özel efektler, hayalet tepkileri, kısa müzikler) + yazılımsal motor hız/ağırlık profili.

---

## 2. İlk Derin Araştırmadan Kilitli 7 İyi Oyun Yasası (Her Aşamada Pusula)
1. **Özerklik + Yetkinlik:** Puan/seviye tek başına yetmez; kararlar sonucu değiştirmeli ve oyuncu ustalaştığını hissetmeli.
2. **20–30 sn Mikro Döngü Testi:** Sık tekrar edilen ana eylem kendi başına ilk 5 dakikada keyif vermeli.
3. **Merak Boşluğu (Loewenstein):** Boş odada gezmek değil, yarım görünen iz/parıltı/ses boşluğu merak yakar ve kapanınca net karşılık vermelidir.
4. **Risk–Ödül (*Push-Your-Luck*):** Kısa oturumda derinlik, her kararın bir bedeli olmasından doğar.
5. **Gerilim – Rahatlama Ritmi (*Breather*):** Sürekli stres uyuşturur; sakin keşif ile yoğun gerilim dalgalar halinde akmalıdır.
6. **Kontrollü "Juice" (Ters-U):** Ne sıfır ne ekranı boğan aşırı efekt — orta–yüksek, temiz, çok duyulu (ses + haptik + RGB + buzzer) tepki.
7. **Yavaş Hız Avantajı & İlk 30 Saniye:** Uzun metinli öğretici yok; 0,45 m/s hız gerilim ve beklenti aracı olarak kullanılır.

---

## 3. 7 Aşamalık Tasarım Planı — Kaldığımız Yer
- [x] **Teknik & Fiziksel Zemin:** 3D baskı kuleler + World-Locked AR mimarisi + LiDAR kararı kesinleşti.
- [x] **Ana Tema Yönü:** Yapay karanlık + 3D fenerli Hayaletli Ev (Dedektiflik + Gerilim + Özel Ekipmanlı Yakalama).
- [ ] **Sıradaki Oturum (Deep Research Sonucu İle):**
  1. Hayalet türleri, özgün kanıtlar, her türe özel ekipman & yakalama mekanikleri, 3D kule rolleri ve level/gelişim yapısını sıfırdan güçlü kurgulamak.
  2. **Aşama 4:** Sürüş hissi & kontrol mimarisi (jiroskop + dokun-git + 360° + haptik).
  3. **Aşama 5:** Kokpit arayüzü (UI/UX), yapay karanlık/3D fener shader görselliği + hazır/üretilebilir Unity asset kaynakları ve Gemini görsel üretim şablonları.
  4. **Aşama 6:** Fiziksel robot dili (RGB LED + buzzer efekt/müzik + 3D kule CAD tasarımı).
  5. **Aşama 7:** 3–5 dakikalık canlı jüri demosu senaryosu & 2 kişilik ekibin MVP → Tam Sürüm geliştirme planı (`docs/oyun-tasarimi.md`).
