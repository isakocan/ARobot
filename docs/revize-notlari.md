# Stillhouse Inc. — Revize ve İyileştirme Listesi

Son güncelleme: 2026-12-12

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

## B2) Oynanış Dengesi ve Hissiyat İyileştirmeleri (Tamamlandı — 12 Ara)
- [x] **Tempo ve bekleme:** Alet bırakınca robot çok yakındaysa ya da Prizma'da far kapalıysa sayaç boşa yanmaz, ilk tepki bekleme süresi 3.5–5.5 sn ve devam aralığı 5–8.5 sn oldu, bölge yarıçapı 1.75 m'ye ve terk edilen alet süresi 45 sn'ye çıktı. Kare hızına bağlı rastgelelik kaldırıldı, yaratık ilk geçişte kendini bedava ele vermez (oyuncu kuleleri arayıp aletle doğrular), saldırı ve saklanma sonrası nefes arası eklendi.
- [x] **Tepkiler ve belirsizlik:** Mumda soğuk sönme buharı ve harlama sesi, Diyapazon'da görünen ses halkaları ve yaratığa özel perde, Prizma'da 3.2–4.4 m yönlü far algısı, Ampul'de elektrik çıtırtısı ve Tuz'da temas parıltısı/sesi eklendi. Eğitim'de ve Kapı yanında sahte Tılsım/alet alarmı kapatıldı, kaldırılan Telsiz'den kalan Dullahan/Karakoncolos/eğitim hataları temizlendi. Elektrikli yaratık, saldırı ve düşük pilde kontrollü far titremesi bağlandı.
- [x] **Yakalama ve tehlike:** Bozuk iki market yükseltmesi düzeltildi (Zırhlı Ön Tampon 4. can dilimi ve Yalıtımlı Kapak kapanma penceresi). İtme/çekme kuvveti sürüşe fiziksel olarak bağlandı, yakalama sırasında yaratık direnciyle yavaşlatma (Barghest/Fanus adil oldu), Changeling aynada donması, Kobold kısa far merakı, boş odada yanlış alet hasar koruması ve temiz kule saklanması eklendi.
- [x] **Ekonomi ve ilerleme:** Fotoğraf açığı kapatıldı (tur başı en fazla 3 kare, 3.5 sn bekleme, normal 25/45 SK ve tehlike anı 45/75 SK). Yakalama 2., Taşma 5., Son İş 7. seviyeye çekildi, portal 20 SK + parasız kalınca şirket avansı ile kilitlenme önlendi, sigorta 35–95 SK arası sınırlandı, %20 ve %10 pil uyarı sesleri bağlandı.
- [x] **Ambiyans, hissiyat ve zorluk:** Kullanılmayan hazır ses döngüleri (ofis floresanı, gramofon kaydı, yakalama şarjı, kule tamiri, çarpışma freni) bağlandı, yaratık ve alet sesleri stereo yönlü hale getirildi. Karakoncolos yaklaşınca oda tamamen sessizleşiyor, ev içi sis ve loş ışıklar gerilime göre tepki veriyor. Darbede 3B kamera sarsıntısı ve güçlü titreşim eklendi (sürüş pürüzsüz ve sabit). Zorluk eğrisi hız, nefes arası (tek canda gizli denge payı), yakalama tehlikesi ve yaratık kişilikleriyle (Wisp/Ifrit karanlık parıltısı, Lampad yanıltıcı meşalesi, Dullahan yavaş vites gizliliği) birleştirildi.
- [x] **6 ArUco'lu çok odalı ev, gerçek rastgelelik ve 3 aileli 4 kademeli görünürlük:** Simülasyon Evi 6 ArUco'lu (Kapı + Salon, Mutfak, Koridor, Çalışma Odası, Yatak Odası) çok odalı düzene genişletildi. Her turda yaratık ve oda gerçekten rastgele seçiliyor (aynı oda ve aynı yaratık üst üste gelmiyor). Yaratıklar 3 ortak gölge ailesine ayrıldı (Alçak, Dik, Süzülen), her ailenin kendine özel örtülü hareket animasyonu var. Kızgınlık arttıkça örtü inceliyor (saklı karaltı -> parlayan gözlü huzursuz gölge -> saldırıda koyu sisli 3B -> yakalama kilidinde %100 3B). Hasarsız temiz teşhise +30 SK/+15 TP bonusu, darbe alan robota ise darbe başına 15 SK gövde onarım kesintisi eklendi.

## B3) İlk Robotlu Oynanış Notları (13 Ara, kullanıcı istekleri, kodda bitti, gerçek robotla doğrulanacak)
- [x] Yaratık ilk kule bulunmadan gelmez, yalnız açık zeminde yürür.
- [x] Kapı ve kuleler yerden başlar, işaretin yerinde durur, kâğıt görünmez.
- [x] Kara duman bulutu kalktı, yerine hafif belli olan 3B silüet geldi.
- [x] "Saklan" tuşu kuleye 45 cm kala çıkar.
- [x] Yere bırakılan eşya ve titreme düzeldi, görüntü netleşti, tur kaydı doğrudan PC'ye gelir.
- [x] Sıradan ev Wi-Fi'ı (-60..-70 dBm) artık "sinyal zayıflıyor" uyarısı çıkarmaz.
- Far: gerçek LED ile yapay fener birlikte kalıyor (öneri, kullanıcı onayı bekliyor). Yalnız LED aydınlık odada görünmüyor.

## B4) 14 Ara robotlu tur: bulgular ve yapılacaklar
Kayıt: `veri_setleri/turlar/2026-12-14_13-55-56` (13,5 dk, robotun ham videosu + oyun ekranı + günlük). Robotsuz tekrar oynatılabilir (`tools/sahte_robot.py`).

**Bulunan nedenler (ölçüldü):**
- Mercek formülü ortada %5 yanlıştı. Yeni değerler üç ayrı kayıtta doğrulandı (`tools/konum_olcum/altin.py`).
- Kule 5 karede haritaya giriyordu, kâğıdın yönü yanlış okunursa kule yanlış yere konup sonra kayıyordu (haritada toplam 2-3 m gezinme, tek karede 44 cm).
- Robot dururken aynı görüntü "yeni kanıt" sayılıyordu, motor kendinden fazla emin oluyordu.

**Kullanıcı istekleri:**
- [x] Kule yalnız işareti açıkça görünüp yeri kesinleşince çizilsin. Önünde eşya (kova) varken çizilmesin. Kapı da.
- [x] Yere konan nesneler (diyapozon, tuz, mum) kaymasın, havada süzülüyor gibi durmasın. Hızlı yaklaşırken titremesin (ekranda eşya kayması medyan 38,0 → 18,1 px, kule 31,8 → 7,7 px).
- [x] Kamera eğimi elle oynayabilir, ayar sürekli kendini düzeltsin (`egim_gezinme`, ±2,5–3° bozma testinde doğrulandı). Anten maskesi de kendiliğinden uyum sağlasın.
- [x] Yapay far çok aydınlatıyor, azalt.
- [x] İşaret kâğıdını bulanıklaştırma/silme kalksın.
- [x] Nesneler ortama uysun: karanlıkta robotun gövdesi ve kancadaki alet de karanlık olsun, ışık ve renk kamera görüntüsüne benzesin.
- [x] Yaratık tuza/alete basınca ışık yanmış gibi olması saçma duruyor.
- [x] Yaratık görünürken kare hızı düşmesin, görüntü hep 15 fps (duraklamalar Wi-Fi kaynaklı çıktı, Unity `yar=1` iken medyan 7 ms, 14,9 fps sabit, kopma toparlanması hızlandırıldı).
- [x] Saklanma Kapı yanında da olsun.
- [x] Yere eşya konamıyor, düzelt (`AcikYerBul`, tekrarda %100 başarılı).
- [x] Yaratık rastgele bir kulenin çevresinde olsun, hep ilk kulede değil. Bölgesi hemen belli olmasın, oyuncu kuleleri gezsin.
- [x] Önceki oyunun kule sayısı ve yerleri yalnız ipucu olarak kullanılsın, ev değişmişse uyum sağlasın.
- [x] **Robot daha güçlü Wi-Fi noktasına kendisi geçsin** (kodda bitti ve 15 testte doğrulandı, robot açılınca yüklenecek). Yalnız 2,4 GHz, sürüş sırasında kopma olmadan, geçemezse eskiye döner. `robot/jetson/robot_paneli/robot_paneli.py`.
- [ ] **Deneme modu yerine geliştirici modu (sonra, Antigravity yapabilir):** teknik olarak ne varsa açılıp kapanan katmanlarla görülsün. Amaç, sistemin gerçekten doğru çalıştığını gözle denetlemek. Derinlik modelinin gördüğü, açık zemin haritası ve nesne yerleşim kararı, eşya arkasına saklama, yapay karanlık ve fener, ArUco çerçeveleri ile anlık x y z, yol ölçümü ve anten maskesi, ölçülen kamera eğimi, görüntü/konum/derinlik hızları (fps, ms).

## B5) 15 Ara: robotlu oynama testinden sonra gelen istekler (kodda bitti, gerçek robotla doğrulanacak)

Bulunan nedenler ve yapılanlar:
- **Far ve karanlık:** far bütün resmi eşit açıyordu. Artık ortası parlak, kenarı yumuşak sönen bir hüzme, ortam da belirgin karanlık. Marketteki güçlü far daha geniş, uzak ve parlak.
- **Eşyanın silinmesi, yaratığın duvarda görünmesi:** tek karelik derinlik yanılması yeterliydi. Zemini bir kez doğrulanan eşya silinmez. Yaratık yalnız birkaç kareyle kesinleşmiş engelde durur, içinde kalırsa kaybolur.
- **Otomatik hasar:** yakalama sırasında yaratık gelmeden hasar yazılıyordu. Artık hasar yalnız yaratık yürüyüp gerilip öne atıldığında ve robot hâlâ menzildeyse olur. Geri çekilen kurtulur. Her isabetten sonra 6 sn koruma vardır.
- **Yanlış alet:** 1,2 sn sonra elden fırlar, robotun önüne düşer, yanına gidip AL ile geri alınır. Art arda hasar yoktur.
- **Yaratık huyları:** hız, sabır, hazırlık süresi ve vuruş hareketi 10 türde ayrı (`TurNesneleri.cs` `Huylar`).
- **Yaratığın yeri (15 Ara akşam):** eskiden hep robotun önündeki dar açıda beliriyordu. Artık yan ve arka da var. 00:17 turunun kaydında 174 belirmenin 89'u önde, 35'i yanda, 50'si arkadaydı, tur sonundaki haritaya göre hiçbiri engelin içinde değildi (14'ü engele 10 cm'den yakın). Deneme: `AROBOT_BELIR_DENE=1`.
- **Yere konan eşya:** harita düzeltmesini zaten yumuşak alıyordu, kuleye aynı yumuşatma 15 Ara'da eklendi. Eşyada kalan kayma robotun konum hatasından gelir.
- **Yaratık denemesi notu:** `SHOT_MOD=yaratik` saldırıyı yalnız robotun önüne çağırır. Robot kule ya da duvar dibindeyse "belirmedi" yazar ya da yaratık vurmadan kaçar (15 Ara'da Lampad ve Dullahan birer kez). Oyun bu durumda diğer yönleri dener.
- **Telefonda renk ve hız (15 Ara akşam, S21+):** arayüz renkleri PC'den soluk çıkıyordu. `vulkanEnableSetSRGBWrite: 1` düzeltti (tuş rengi 242,181,68, PC ile aynı). Bu ayar açıkken kare süresi ortancası 67 ms'ye çıkıyordu. Neden, kare zamanlayıcısıyla (Swappy) birlikte kullanılmasıydı: `androidUseSwappy: 0` yapılınca ortanca 33 ms, en uzun 33 ms, tur içinde takılma 0 (40 sn'ye yakın alıştırma, robotsuz). İki ayar birlikte kalmalı. Arayüzü ara dokuya çizme denemesi açılış ekranını fazla kararttığı için bırakıldı.
- **Hızlı dokunuş:** çok kısa dokunuşlar kaçıyordu, düzeltildi ve telefonda denendi.
- **Soluk hâl:** her yaratık kendi modelinin soluk hayaletiyle görünür.
- **Ölüm:** robot bozulunca sürülemez, "BAĞLANTI KOPTU" gelir, rapor kendiliğinden açılır.
- **Pilin dolması:** pil %85'in altına inince kendini %100 yapan eski bir test kuralı vardı. Deneme modu açılmasa da, kayıt dosyasında eskiden açık kalmış bir anahtar yüzünden dört gece turunda da çalıştı ve bu sırada saldırıları da kapattı. Kural ve anahtar kaldırıldı. Kapı portalı hâlâ yeni pil takar (oyun kuralı).
- **Pil dengesi:** pil artık gerçekten bittiği için tüketim düşürüldü. Gece turlarının gerçek sürüşüyle hesap: eski sayılarla turlar pilin 0,77 / 1,51 / 1,01 / 0,89'unu yerdi, yeni sayılarla yaklaşık 0,58 / 1,15 / 0,75 / 0,69. Pil azalınca Kapı'nın yönü ve uzaklığı yazılır.
- **Ekonomi:** kullanılan tuz ve mum, geri getirilmeyen her alet rapordan düşer. Raporda tek tek yazar. Robot bozulursa sigorta payı takılı geliştirmelerle artar.
- **Market:** ROBOT ve EKİPMAN GELİŞTİRME bölümleri (uzun fitilli mum, parlak ampul, beş yakalama aletine kısa basılı tutma).
- **Rapor:** yazılırken kaydırılır, turun fotoğrafları altta durur, dokununca büyür (son 20 rapor).
- **Gamepad:** yukarı/aşağı bakış düzeltildi, çubuk ortası yumuşadı, tuşların üstünde X / Y / A yazar, sağ çubuk listeleri kaydırır.
- **Temizlik:** "Kanca boşaltıldı", ayarlardaki hikâye ve ofis eğitimi ile kullanılmayan yazılar kalktı.

Ölçüm (15 Ara 00:17 turunun ilk 192 saniyesi, PC): kare süresi medyan 14 ms, p95 28 ms, en uzun 76 ms. Gece turlarında tur başına 4-14 kez 150 ms üstü görüntü boşluğu var, 300 ms üstü yok ve çoğu robot dururken. Sürerken kare kaybı bulunmadı. Takılma hissinin nedeni bu kayıtlardan kesinleşmedi, otomatik tur günlüğü bir sonraki turda bunu yakalamak için kondu.

Titreşim ölçümü (15 Ara, iki gece kaydı, 1920 genişlikte): kule ekranda dururken 0,7-1,3 piksel, sürerken 1,7-1,9 piksel oynuyor (rms). Robot kamerasının bir pikseli ekranda 4,4 piksel, yani oynama kameranın çözünürlük sınırında. Sekiz ayar denendi, anlamlı kazanç vermedi, motor değiştirilmedi. Yalnız kulenin çizimi yumuşatıldı (bir kayıtta 1,25 → 0,94, diğerinde 0,66 → 0,64). Araç: `tools/konum_olcum/titreme.py`.

Aynı gün eklenenler: yazı renkleri ekranda fazladan koyulaşıyordu, düzeltildi. Yakalanan yaratık teslim edilmeden robot bozulursa ücreti ödenmez. Raporda "TEŞHİS YOK" damgası, yeni e-postalar, Saha Kitabı'nda 7 numaranın el yazısı notları.

## B6) 15 Ara akşam robotlu tur (22:49): istekler ve bulunan nedenler (16 Ara'da kodda bitti)

- [x] **Pil 8 dk çok:** gerçek sürüşle 4,4-5,9 dakika.
- [x] **Far öne sabit, karanlık gerçek:** `FarYonu.cs` + `ARakiOrtam.hlsl`. Hüzme ekrana değil robota bağlı.
- [x] **Kule başta havada, ileri geri gidince oynuyor:** kamera eğimi tur başında yanlış başlıyordu, gövde sallanması da tam izlenmiyordu (`1-konum-harita.md`). Ayrıca robotun yeri hiç bilinmeden Kapı ve kule varsayılan yerde çiziliyordu, artık ilk konum gelene kadar çizilmez.
- [x] **Derinlik geç kalıyor:** `2-ar-sabitlik.md` 2.6 tablosu.
- [x] **Bölgesinde dururken yaratık çıkmıyor:** far açıkken bazı türlerin ilgisi hiç yükselmiyordu ve yalnız dar bir halkada yer aranıyordu.
- [x] **Mum sönünce yanıyor gibi:** modelin içindeki küçük alev parçası kalıyordu, duman da ışık saçıyordu.
- [x] **Boş kanca, gamepad B ile ortaya dönme.** Boş kanca oyunda tuşla denendi. B tuşu gerçek gamepad ile denenmedi.
- [x] **Dullahan başını elinde tutmuyor:** baş artık kucakta, sol kol sarıyor, göz parıltısı da boş yakada değil o başta. Simülasyonda görüldü. Mum parıltısı da fitile bağlandı.
- [x] **Boş kancanın görüntüsü:** yuva boşken içi boş kanca çizilir, ekranda görüldü.
- [ ] Hepsi kayıtla denendi, gerçek robotla turda doğrulanacak.
- [x] **Saha Kitabı ile oynanış farkları (kullanıcı onayladı, 16 Ara'da eklendi):** Ifrit far kapalıyken uzaktan kor gibi seçilir, far açılınca görünmez olur. Lampad'ın ışığı da keşifte görünür. Kobold tuzun başında 11 sn oyalanır. Barghest sakin dönemde hiç görünmez, göründüğünde ~1,5 sn içinde saldırır. Kikimora robot giderken ve dönerken taş kesilir, robot durunca süzülerek yaklaşır. Dullahan plağa kaydedilirken görüntü kararır. `oyna.ps1 -mod huylar` ile ölçüldü.

Deneme notu: 16 Ara'da pencere modunda oyun bir süre 9,5 sn'lik donmalar yaptı. 14 Aralık sürümü de aynı anda aynı şekilde dondu, yani kod değişikliğinden değil. Bir süre sonra kendiliğinden geçti, nedeni kesinleşmedi (Windows yeniden başlatma bekliyordu). Yana bakışı kayıtla deneme: `AROBOT_BAKIS=60`.

## B7) 16 Ara: genel tarama (kodda bitti, robotsuz denendi)

- [x] **Madalyon yeniden tasarlandı:** eskimiş pirinç şirket rozeti, ortasında sinyal kulesi ve cam göz. Üç cam dalga yaklaştıkça içten dışa yanar (`tilsim-madalyon-isa.md`).
- [x] **Sönük ve yanan hâller ayrıldı:** ampulün teli ve camı yalnız yanarken parlar, patlayınca çizilmez, halesi yerde düz çizgiyle kesilmez.
- [x] **Alev duvarı, kesik baş, kırağı, göz kamaşması** gerçek biçimlerine kavuştu.
- [x] **Bildirimler üstte**, görev satırının altında. Ortadaki kutu yaratığı kapatmaz. Alet şeridinde ne işe yaradığı ikinci satırda yazar.
- [x] **Ofis:** saha kitabının ve şarj standının yırtık kenarları temizlendi, kupa kitabın etiketini kapatmaz, market noktaları parçaların gerçek yerinde. Pil yazısı gerçek süreyle uyumlu (yaklaşık 5 dakikadan 7 dakikaya).
- [x] **Gerçek robotlu tur (16 Ara 19:16, 11 dk, bu düzeltmelerden önceki sürüm):** konum sıçraması 0, kare süresi ortancası 6,9 ms, işaret görülen kare %94. Görüntü 37 kez 150 ms'den uzun durdu, en uzunu 340 ms. Yaratık turun %9,7'sinde göründü, iki görünme arası ilk yarıda 2 dakikayı aştı.
- [x] **Kaybolur kaybolmaz dibinde belirip vurma:** 16 Ara 19:42 turunda Dullahan gizlendikten 0,1 sn sonra yeniden çıkıp robotu bozdu. Yaratık artık gizlendikten sonra en az 5 sn pusuya dönmez.
- [ ] **Konum bir kez 22 cm düzeldi** (16 Ara 19:47 turu, 174. sn): robot uzun süre tek işaret görürken yeri kaymış, ikinci işaret görününce yerine oturmuş. O turda görüntü kaydı yok, neden kesinleşmedi. Tekrarlarsa görüntü kaydıyla bakılacak.
- [ ] Gerçek robotla, gamepad ile ve telefonda doğrulanacak.

## C) Sıradaki Fiziksel Robot Testi (Robot Yanına Gelince)
- [ ] Yeni `robot_paneli.py` dosyasını Jetson'a aktar (çoklu Wi-Fi kaydetme için).
- [ ] Android APK derle, onay alarak telefona kur ve gerçek robotla saha turu test et.

## D) En Son Yapılacak (Tüm Oyun Bitince Hatırlat!)
- [ ] **İngilizce / Türkçe dil desteği:** Ayarlardan değiştirilebilen tam İngilizce ve Türkçe dil seçeneği.
