# Oyun araştırmaları (özet)

Gemini Deep Research raporlarının kendi sözlerimizle özeti. Buradakiler **öneri**, karar değil. Karar olanlar `oyun-kararlar.md`'ye geçer. Orijinal PDF'ler repoda yok (`~/Downloads/`), silinse de öz burada kalır.

---

## 1. İyi oyun tasarımı ilkeleri

Kaynak: "ARobot İçin Özgün AR Oyun Tasarımı, Literatür Sentezi ve Etkileşim Mimarisi" (Aralık 2026 başı), bölüm 1 ve 5.

- **Özerklik ve yetkinlik (Öz-Belirlenim Kuramı):** Kalıcı eğlence, oyuncunun kararlarının dünyada karşılık bulmasından ve becerisinin geliştiğini hissetmesinden gelir. Puan ve seviye tek başına yetmez. Zengin görsel-işitsel geri bildirim yetkinlik hissini artırır.
- **Çekirdek döngü 4 aşama:** Eylem (tek sözcüklük ana fiil), anında geri bildirim, kazanılanın sonraki hamleyi güçlendirmesi, zorluğun artması. İç içe kurulur: saniyelik mikro, dakikalık orta, oturumlar arası makro döngü.
- **İlk 5 dakika testi:** Çekirdek fiil ve 20-30 saniyelik mikro döngü tek başına eğlenceli değilse, puan ya da hikâye oyunu kurtaramaz.
- **Merak boşluğu (Loewenstein 1994):** Merak, bir şeyi "neredeyse" bilip eksik parçayı fark etmekten doğar. Tatmin belirsizliğin sürmesinden değil, boşluğun kapanmasından gelir.
- **Akış ve gerilim-rahatlama ritmi:** Yoğun anlar kısa nefes aralarıyla bölünmeli (Left 4 Dead AI Director). Nefes arası sonraki gerilimi büyütür.
- **Juice ters-U:** Geri bildirimin hiç olmaması da aşırısı da motivasyonu düşürür. Telefonda net ses, kısa titreşim, okunaklı animasyon yeter.
- **Kısa oturum:** Kural tek cümlede anlaşılmalı, her karar risk-ödül doğurmalı. İlk 30 saniyede kavranmalı. Uzun öğretici ekranlar en sık eleştiri.
- **Demo için üç perde:** İlk 45 sn güvenli keşif ve ilk "vay be" anı, sonra tırmanan risk, son 60-90 sn zirve ve net kapanış.
- **Yavaş hız avantajdır:** Hızı sınırlı robot daha az iş yükü ve çarpışmayla görev bitirir (Rea vd., RO-MAN 2017). Yavaş tempo gerilime (Iron Lung, Duskers) ya da gözlem keyfine (Pokémon Snap) dönüşebilir.
- **360° görüntü telefonda:** 15 fps baş dönmesini artırır. Bakış yönünü sürüş yönünden ayırmak bulantıyı önler, ama yön işareti gerekir.

---

## 2. Tasarım denetimi (7 Aralık 2026)

Kaynak: "Bana Türkçe, eleştirel ve kaynaklı bir derin araştırma..." (Gemini, 13 sayfa). Soruları biz hazırladık, Stillhouse tasarımını denetledi.

### Yüksek öncelikli bulgular
1. **Mutlak belirsizlik bıktırır.** Phasmophobia'da en çok şikâyet, yüksek zorlukta hiç kanıt gelmemesi. Öneri: Olasılık yalnız tepkinin *ne zaman* geleceğinde olsun, tepkinin *ne olduğu* tutarlı kalsın. Yanıltıcı özellik rastgele yalan değil, çözülebilir **koşullu bir kurala** bağlansın (örn. "termometreyi yalnız ampul yanarken bozar"). Doğru teşhiste onay sesi ya da defterde kilit işareti ile boşluk kapansın (Obra Dinn'in 3'lü doğrulama kilidi).
2. **Refleks mekanikleri donanımla çatışır.** 15 fps, Wi-Fi ve derinlik tahmini birlikte 200-400 ms gecikme yapar. "Doğru anda bas" türü mekanikler haksız ölüm getirir. Öneri: Yakalama "basılı tut ve dengele" üzerine kurulsun (göstergeyi yeşil alanda tutmak gibi). "Hızlı geçince mum söner" 0,45 m/s robotta anlamsız, yerine "far açıkken mum erir" ya da "yaratık yaklaşınca söner".
3. **Bilişsel yük fazla.** 10 yaratık, 10 alet, 4 sensör ve ikili enerji etkileri çalışma belleğini aşar (Miller, Sweller). Öneri: Tam oyunda 3-4 enerji ve 4-6 yaratık. İkincil enerji kuralı tek bir ikincil özelliğe insin, yakalama anında ekranda gösterilsin.
4. **Ekran kalabalık.** Öneri: Bağlamsal arayüz, kullanılmayan sistemler açılır-kapanır katmanlara.
5. **360° görüntü.** Jiroskopla bakma varsayılan olmasın. Ekranın büyük kısmı sabit öne bakan geniş pencere (100-110°), üstte dikiz aynası gibi dar 360° şerit. Kaydırınca arkaya dönülür, tek dokunuşla öne kilitlenir.
6. **Tur süresi.** Bir tur 5-8 dakika. Tespit ve yakalama tek kontratın iki hızlı aşaması olsun.
7. **Oyun hatası ile donanım hatası karışmasın.** Yaratığın yaptığı parazit ile gerçek Wi-Fi ya da pil uyarısı görsel olarak tamamen ayrı dursun.

### Orta öncelikli bulgular
- **Öğrenen yaratık adil hissettirilmeli:** Yaratık bir taktiği öğrendiği an bunu sesle ve hareketle belli etsin, defterde "öğrendi" işareti çıksın (Alien: Isolation).
- **Wiki filtrelensin:** Oyuncu defterde "Isı var" işaretleyince wiki yalnız Isı'lı yaratıkları öne çıkarsın.
- **İlk kontrat gizli öğretici olsun:** 1 kule, 2 sensör (Tılsım, Termometre), 2 alet, kolay bir yaratık, 3 dakikada konuşmadan biten döngü.
- **Ses ve titreşim görev dağılımı:** Gerçek buzzer yaratık sesi ve telsiz için (odada "gerçekten bir şey var" hissi). Telefon titreşimi Tılsım (kalp atışı gibi) ve çarpma için. Telefon sesi arayüz, defter, portal, deklanşör, şirket anonsları için.
- **Enkaz yalnız AR'da** görünsün, fiziksel engel olmasın.
- **Yapay zekâ:** Basit sonlu durum makinesi (Bekle, İpucu ver, Takip et, Saldır, Yakalandı) ve olasılık ağırlıkları. Tek bir veri şablonu (Unity ScriptableObject): ad, baskın, ikinciller, tepki yüzdeleri, yanıltma kuralı, model. Davranış ağacı bu ölçekte gereksiz.
- **Oyun testi:** Projeyi bilmeyen 5 kişi (Nielsen). Ekip yardım etmez, sesli düşünme ile not alır. Ölçümler: kuleyi bulma süresi, aleti yardımsız anlama, tur süresi, sıkıldığı ve gerildiği anlar.
- **Görsel stil seçenekleri:** (1) holografik/termal tarayıcı, parlayan tel kafes, (2) PS1 tarzı düşük poligon retro korku, (3) gotik kâğıt kesimi, 2D billboard (üretimi en hızlı).

### Düşük öncelik: ekonomi başlangıç sayıları
Tespit 100, yakalama 200 (birlikte 300) kredi. İlk portal bedava, sonrakiler 30. Fotoğraf 25-50, ek portal masrafını karşılamalı. Ölümde ödülün %50'si ya da 75 kredi kesinti. Para sıfırın altına düşmez, borç maaştan kesilir (oyun kilitlenmez). Denge için basit tablo yeter.

### Dikey dilim önerisi (ilk 4 hafta)
1 kule ve Kapı, sürüş, 360° görüntü, yapay karanlık ve fener, örtme. 2 sensör (Tılsım, Termometre), 2 tür aleti (Mum, Sabun köpüğü), 2 yakalama aleti (Cam Fanus, Termos), 2 yaratık. Ekonomi, mağaza, öğrenen yaratık, hikâye bükümü ve kalan yaratıklar sona.
