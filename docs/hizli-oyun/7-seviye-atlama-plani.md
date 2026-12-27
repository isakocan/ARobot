# Seviye atlama planı

> **Durum: karar, yapıldı (27 Ara 2026).** Bütün aşamalar uygulandı, gerçek yarış kaydı üstünde PC'de ve bağlı S21+ telefonda denendi. Telefonda 60 fps sabit çalışıyor (aşağıdaki ölçüm tablosu). Geriye yalnız gerçek robotla deneme kaldı.

Kullanıcının sözleri: "genel olarak düşün bakalım oyuna seviye atlatalım", "çok da değişiklik olmadı", "5 güç ne lan, oyun basit olsun", arkadaştan "asphalt 8 tarzı bir şey", "gyro ile sağ sola gitme, kullanıcının tercihi olur", "fpv görüş açısı", "yaratıklar tam arabanın üstünde oturuyor havada durmuyor (daha güzel)", "bazı sahnelerde çim tam çizilmemiş, her ortama uyacak şekilde", "telefon ekranı küçük, telefonu düşünerek".

**İlke: zenginlik dünyada, basitlik kuralda.** Yeni düğme ve anlatım gerektiren hiçbir şey eklenmez. Oyunun tek cümlesi: altın topla, nitro dolsun, NİTRO'ya bas, geç.

## 1. Yarış nasıl akacak

| Zaman | Ne olur |
|---|---|
| 3-2-1 | Arabanın altından yeşil dalga yayılır, oda çayıra döner. BAŞLA'da dünya hazırdır |
| İlk tur ortası | Rampa: üstünden geçen herkes takla atar, tepede yıldızı kapar |
| Son tura girerken | Kapı parlar, geçince dalga yayılır, oda başka dünyaya döner (gece şehri, uzay, deniz, lav) |
| Son turun başı | O dünyanın yıldızı gelir: helikopter altın atar, uçan daire, sudan ya da lavdan çıkan dost dev |
| Son turun ortası | İkinci rampa, rakipler yanında takla atar |
| Bitiş | Kamera yükselir, oda ve pist küçük bir gezegene döner, yanında sıra, ad, süre |

Yaklaşık her 15-20 saniyede bir olay var, aralarda nefes payı kalıyor (`docs/oyun-arastirmalari.md` bölüm 1: ilk 45 saniyede ilk "vay be", son 60-90 saniye zirve ve net kapanış).

İlk yarış hep gece şehri (en etkileyicisi), sonrakiler sırayla: uzay, deniz, lav. Seçim ekranı yok.

## 2. Kalkanlar

- Beş güç ve "?" kutuları. Yerine tek yıldız, rampanın tepesinde, düğmesiz.
- Ekrandan: harita, fark yazısı, güç yuvası, simge balonları, "+NİTRO ŞARJ!" yazısı ve kule şarjı ışını.
- Pistten: ince yaylar, balonlar, rüzgârgülleri, bayraklar.
- İşaretlerin üstündeki tribün, pilon ve portal. Yerine her işarete tam oturan viraj tabelası.

Korna, altın, süre, sıra, tur, hızlandırıcı ped, dört engel (koni, benzin, lastik, yengeç) kalır. Paralar hep sağda ya da solda dizilir. Gösteri ekranı (ana menüde bekleyince) aynen kalır, kullanıcı beğendi. Safari ve serbest sürüşün kuralları değişmez. İkisi de yeni arabaları ve aynı çayırı alır (yaratıklar çimende dolaşır).

## 3. Telefon kuralları (her aşamada geçerli)

S21+ ekranı 155 × 70 mm. Arayüz 720 birim yüksek, yani **1 birim ≈ 0,1 mm**.

- **Yazı:** büyük harf boyu en az 1,8 mm (yazı tipi boyu en az 28). Bugün küçük kalanlar: rakip adı 21 → 32 (uzakta en çok %80'e küçülür, bugün %60), tur yazısı 26 → 32. Adlar yan yana gelince üst üste binmesin: arada en az 168 birim en, 56 birim boy.
- **Dokunulan yer:** en az 8 mm (82 birim).
- **Süs ayrıntısı:** telefonda 1 mm altına inen desen konmaz. Bina penceresi bu yüzden 14-20 mm yerine **23-30 mm** en, 31-40 mm boy.
- **Dikiz aynası:** kaldırıldı (27 Ara, kullanıcı isteği: "gerek yok").
- **Kameranın dibindeki nesne devleşmez.** Geçilen engel 0,40 → 0,27 m arasında küçülüp kaybolur, çiçek ve ağaç 0,42 → 0,27 m arasında.
- **Parlak pencere önünde yazı okunmuyor:** süre ve altın koyu, yarı saydam hap içine alınır.

**Hız bütçesi.** Telefondaki gerçek oyun kayıtlarından (S21+, 26-27 Ara, 13 bin yarış karesi): ortanca kare 16,7 ms, en kötü %10'da 33-42 ms, en kötü %1'de 50 ms. Yani pay az. Kabul ölçüsü: yeni hâli bu sayılardan kötü olmayacak. Ölçen araç: `python tools/hizli_oyun/kare_sure.py <kayıt klasörü>`.

Hafif kurmak için baştan verilen teknik kararlar:
1. **Oda yansıması tek küçük dokudan.** Taslakta her parlak yüzey balıkgözü görüntüyü kendisi çözüyor. Oyunda her yeni kamera karesinde (saniyede 15) bir kez 512 × 512 sekizyüzlü (octahedral) dokuya çizilir, basamakları (mip) üretilir. Asfalt, boya ve camlar ondan okur, bulanıklık bedavaya gelir.
2. **Şehir tek ağ.** Taslakta her bina ayrı nesne. Oyunda bütün binalar tek ağa yazılır, yükselme ve pencereler gölgelendiricide (binanın orta noktası ve sayısı köşe verisinde). Yansıması aynı ağın ters çizimi.
3. **Gezegen** küp dokusu 512, bitişten sonraki 1,3 saniyede kare başına bir yüz çizilir, sonra yine kare başına bir yüz tazelenir. Robot o sırada duruyor.
4. **Dikiz aynası** kaldırıldı (kullanıcı isteği, 27 Ara).
5. Derinlik modelinin sıklığı değişmez (çarpışma freni ona bakıyor).

Hız yetmezse kısma sırası: çizim çözünürlüğü 1,0 → 0,85 (yazı ve düğmeler tam boy kalır, nokta sayısı %28 azalır, telefonda gözle seçilmez), bina yansıması, ayna sıklığı, zemin deseni ayrıntısı, asfalt yansıması. Araba, yol ve rakip en son.

## 4. Kurallar ve sayılar

Kalıcı araç betikleri: `tools/hizli_oyun/araba/` (`arabalar.py`, `spor_araba.py`, `kokpit.py`, `rakip3.py`, `gor_dene.py`). Aşağıdaki sayılar oradan.

### 4.1 Zemin (çayır ve öbür dünyalar)
Eksik çimin nedeni: çim yalnız derinlik modelinin "kesin boş" dediği yere çiziliyordu. Model zemini ancak yaklaşınca tanıyor. Kural ters çevrildi, `2-ar-sabitlik.md` 2.5b'nin birinci maddesiyle aynı mantık (çizmek için kanıt gerekmez, gizlemek için gerekir).

- **Nereye:** pistin ortasından 0,90-1,26 m içi (kenarı düzensiz) ve pistin iç alanının tamamı. Gerisi gerçek oda kalır, insanlar ve duvarlar görünür.
- **Nereye değil:** en yakın yol noktasından o yere giderken üst üste iki hücrede (8 cm) kesin engel varsa. Yani çim eşyanın ön yüzünde biter, altına ve arkasına geçmez. Karar ekilirken bir kez verilir, sonra değişmez.
- **Ne zaman görünür:** en yakın yol kesiti görünüyorsa (`Gorunurluk.Deger`). Çimin kendi ayrı gizleme hesabı kalkar, yanıp sönme kaynağı buydu.
- **Yüksek şeyler ayrı:** ağaç ve çalı yalnız haritanın kesin boş dediği yere (çevresi 16 cm açık). Yoldan uzaklık: çiçek 0,42, mantar 0,56, çalı 0,72, ağaç 0,80 m.
- **Yayılma:** arabadan dışa saniyede 1,5 m, geri sayımla başlar.
- Serbest sürüşte de aynı kural, yol yerine robotun geçtiği iz.

Ölçüm (görüş alanındaki zeminin yeşeren payı, aynı gerçek kayıtlarda):

| Yer | Eski kural | Yeni kural |
|---|---|---|
| Büyük salon, ilk 32 sn | %12-39 | %93-99 |
| Büyük salon, 47. sn | %78 | %100 |
| Eşyalı, halılı oda | %0-10 (20. sn'ye kadar) | %94-97 |

### 4.2 Viraj tabelası
Her işarete tam oturan levha, 0,42 × 0,40 m, iki yanında 52° geriye kıvrık, üstünde tek ok olan 10 cm'lik kanat (yandan bakınca işaret görünmesin, boş levha gibi de durmasın), işaretin kendi yüksekliğinde (`IsaretYeri.y`, yüksekse ayaklı), işaretten 3,5 cm önde. Çayırda beyaz üstüne kırmızı üç ok, son dünyada koyu levha üstünde sırayla yanan ışıklı oklar. Oklar yolun aktığı yöne bakar. İşaret öğrenildikçe eklenir, yeri düzeldikçe yumuşak kayar. Böylece hiçbir işaret çıplak kalmaz ve levha ince olduğu için yola taşamaz. Yerler keşif turunda öğrenilir, yarışa hazır başlanır. Kayıtta sınandı: oda hiç gezilmeden başlayınca levha işaretin 10-30 cm yanında kalabiliyor, bir tur gezildikten sonra ilk turdan itibaren tam üstünde duruyor.

### 4.3 Rampa ve yıldız
- Yolun tam eninde, boy 0,30 m, yükseklik 0,08 m, tur başına bir. Düz levha gibi durmasın diye rengi yukarı doğru açılır, tepesinde parlak dudak, üstünde yukarı koşan üç ok. Yeri: turun %30-62'si arasında, 1 m boyunca en düz, engel ve hızlandırıcıdan 0,45 m geride, 0,75 m ileride boş olan nokta.
- Uçuş 1,05 sn, tepe ~0,19 m, bir tam yan takla. Robot aynı hızla gitmeye devam eder. Rakibin adı da onunla havalanır. İnişte toz, tek kuvvetli titreşim.
- Yıldız rampanın tepesinde, 0,215 m yükseklikte. Geçen alır. 5 saniye: araba renkli parlar, altınları çeker, engeller devrilir, hızlandırıcı kadar hız (güç %15). Kendiliğinden biter.
- Direksiyon başında kaput rampada 5° kalkar, takla yok (mide).

### 4.4 Rakipler hep yakında
Bugün yarışın yarısında önde rakip görünmüyor, en uzun boşluk ortalama 38 sn. Yeni kural 15 gerçek yarışta sınandı: görünürlük %97, en uzun boşluk 2,5 sn, yarış başına 5,3 geçiş, birincilik %53. Yol üç şerit (−0,19 / 0 / +0,19), rakip oyuncunun şeridinde durmaz, üst üste gelince noktalı erir (itişme yok).

```
vp += (clip(v,0,.6)-vp)*(1-exp(-dt/.7))      v oyuncunun hızı, kalan = Toplam - s
başlangıç S = s+.34, s+.30
on=(.85,1.45) ark=(-.45,-.7) bek=(2,4) gecil=.95 soguk=9 kp=.55 ivme=.30 son=4.0 yak=8.0 sonOn=(.35,.15) sonHiz=(.88,.84) fis=3.0
her k (0 Turbo, 1 Fıstık):  f = S[k]-s,  soguk[k] -= dt
kalan > son:
  mod 0: hed = kalan<yak ? sonOn[k] : on[k];  nitro && f<gecil && soguk<=0 && kalan>yak → mod=1, say=0, bek=rastgele(2,4)
  mod 1: hed = ark[k];  nitro yokken say+=dt;  say>bek+fis*k || kalan<yak → mod=0, soguk=9
  w = clip(vp+kp*(hed-f), f>.5 ? 0 : .05, hed>f+.25 ? .62 : .5)
kalan <= son:  w = oyuncunun nitrosuz hızı * sonHiz[k] * (vp>.08 ? 1 : .2)
V += clip(w-V, ±ivme*dt);  S += V*dt
```
Oyuncu GAZ'ı bırakınca rakipler de yavaşlar, uzaklaşıp gitmez. Şerit kuralı bitiş çizgisinden sonra da sürer ve o an hizamızda olan rakip geride durur (taslakta tam zafer anında oyuncunun içine giriyordu). Arkadaşların hayaletleri gerçek kayıttır, bu kurala girmez.

### 4.5 Dünya değişimi
- Kapıya 2,6 m kala kapının içi parlamaya başlar, 1,4 m'de tam. Kapı kameraya 0,42 m'den yakınsa kendisi çizilmez (ekranı kapatıyordu).
- Geçince dalga: yarıçap 0,10 + 1,15 t + 0,75 t² m. Çayırın bitkileri dalga geçince küçülür, yeni dünya yerden yükselir (0,75 sn, hafif taşmalı).
- **Gece şehri:** odayı yansıtan ıslak koyu asfalt, pembe ve turkuaz ışıklı kenarlar, minik gökdelenler. Bina yola ≥0,52 m, pistin içinde ≤0,12 m boy, dışında en çok ~0,55 m (yoldan uzaklaştıkça yükselir), işarete ≥0,30 m, yalnız kesin boş zemine.
- **Uzay:** gökkuşağı yol, mor nebula zemin, göktaşları, halkalı gezegen. **Deniz:** turkuaz su, köpüklü kıyı, dubalar. **Lav:** çatlaklı kor, küçük yanardağlar.
- **Helikopter / uçan daire:** arabanın 1,10 m önünde, 0,44 m yüksekte, 2,2 sn sonra gelir, ışığı yola vurur, 0,2 sn arayla altın bırakır (yedide beş, hep sağ ya da sol şerit).
- **Dost dev (deniz, lav):** pistin dışından, görüş alanında, sıçrayarak çıkar, el sallar, batar. Yola girmez.
- Kamera görüntüsü hiçbir dünyada karartılmaz.

### 4.6 Küçük gezegen
Bitişten 1,3 sn sonra. Odanın ve sahnenin küp dokusu, stereografik izdüşüm, 1,9 sn'de geçiş. Merkez 0,78 m yukarı çıkar, gezegen ekranın solunda yavaş döner (saniyede 11°), sağda sıra, ad, süre, sonra bugünkü sonuç listesi. Dış köşeler yıldızlı mor gök. Yazı, tavandaki lambaların halkasına binmesin diye ortadan 292 birim sağda başlar, uzun ad sığana kadar küçülür.

### 4.7 Arabalar
Hepsi üstü açık, sürücü koltukta (kullanıcı beğendi). Blender betiği `tools/hizli_oyun/taslak/betik/spor_araba.py`, 14.004 üçgen, malzemeler `boya, cam, koyu, stop, far, jant`. Altı koyu taban ve iki egzoz borusu, çünkü takla atarken görünüyor (boya renginde düz levha gibi duruyordu). Aynı betikten dört gövde: spor (hazır), klasik, buggy, formula. Motosiklet zaten açık, kalır. `Arac.Liste` sırası ve sayısı değişmez (eski oyuncuların arabası bozulmasın). Boya odayı yansıtır.

### 4.8 Direksiyon başı (ayar)
AYARLAR → "Görüş: Araba önde / Direksiyon başında". Varsayılan araba önde.
- Göz (0, 1,36, −0,42), direksiyon mili (0, 0,915, 0,20), eğim 30°, çember yarıçapı 0,182, kalınlık 0,0175, eller ±56°. Birim araba birimi, ölçek 0,275/2,12.
- Direksiyon açısı = `Clamp(çubuk*52 + Clamp(viraj*1.1, ±34), ±80)`, 0,07 sn yumuşak. **Ele anında uyar**, kamera görüntüsü geç gelse de gecikme hissi azalır (arkadaşın kokpit rehberinden).
- Kaput dönüşte 2,2° döner, 2,4° yatar. Kendi arabamızın egzoz alevi bu görüşte çizilmez (rampada havada asılı kalıyordu).
- **Dikiz aynası:** kaldırıldı (27 Ara, kullanıcı "dikiz aynası olmasın ya gerek yok" dedi). Süre yazısı normal yerinde kalır.
- Altın ve engel, kameranın gördüğü yerle (robotun gerçek yanı) hesaplanır. Yapımda ilk bakılacak şey: `Oyuncu.D` ile robotun yanı arasındaki fark.
- Yarış direksiyonu üç ekran genişliğinde değil: tek kaput, iki eldiven, bir direksiyon, bir ayna. Gösterge paneli eklenmez, hız ve nitro zaten ekranda.

### 4.9 Telefonu çevirerek sürme (ayar)
AYARLAR → "Telefonu çevirince: Etrafa bak / Direksiyon / Kapalı". Bugünkü jiroskop satırının yerine geçer.
- Düz sayılan duruş geri sayımda alınır. 3° ölü bölge, 22° tam. Eğim şeritte **hedef yeri** verir: `cubuk = clamp((hedef-D)/0.06)`. Telefonu düz tutunca araba ortaya döner.
- GAZ basılı tutulur, bırakınca robot durur. Sol çubuk gizlenir.
- Telefon yatarken oda düz kalır. **Yalnız son çizim döndürülür**, oyunun kamerası değil. Taslakta oyun kamerası döndürülünce zemin 64-936 kez yanıp söndü.
- Bakış gidilen yana 3-5° yumuşak döner. Ekran yönü yarış boyunca kilitli.

### 4.10 Ses ve titreşim
Yeni ses dosyası yok, hepsi oyunda zaten var (`Varlik/Ses/`). Örnek videoda duyulanlar bunlar.

| Olay | Ses (×perde) | Titreşim |
|---|---|---|
| Rampadan kalkış | `top_at` ×0,62 ve `phaserUp4` ×0,72 | `Dokunus` |
| İniş | `impact` ×0,85 | `Carpisma` |
| Yıldız | `powerUp11` ve `maskot_sevin` | `Kule` |
| Kapıdan geçiş | `phaseJump3` ×0,62 ve `powerUp12` ×0,80 | `Tur` |
| Helikopter | `engine` ×0,55, saniyede 12 vuruşla, 3B | yok |
| Dost dev | `impact` ×0,50 ve `maskot_sevin` ×0,70 | yok |
| Küçük gezegen | `spaceTrash1` ×0,70, sonra zafer müziği | `Bitis` |

## 5. Aşamalar

Her aşama tek başına oynanır. Her aşamada: `kontrol.sh`, Windows derlemesi, `gizli_dene.sh`, üç gerçek turda `pist_olc.py`, kareler gözle, PC sürümünü eşitle, Android derle, haber ver, yükle, telefonda `kare_sure.py`. Commit ve push. Kayıttan deneme gerçekteki gibi oda öğrenilmiş başlasın: `ON=542-1664,4351-4811 AROBOT_DENEME_ON=1 bash tools/hizli_oyun/gizli_dene.sh kayit build/telefon_kayit/2026-12-27_13-59-31_hizli 140 4811` (önce Safari turu 3,5 kat hızlı oynar, işaretlerin yeri oradan öğrenilir). Süre kendi işim olarak aşama başına ~45 dakika (Windows derlemesi ~40 sn, Android ~4 dk, deneme ~2 dk).

**Önce yedek:** bugünkü sürüm "jüri sürümü" olarak etiketlenir (`git tag juri-1`) ve APK kopyası `build/juri/` içine konur. Her kabul edilen aşamadan sonra yeni etiket. 3 Ocak'ta özellik eklemek biter, sınav 5 Ocak 09:00.

### A. Temel (en çok hissedilecek olan)
- [x] A0 Telefonda hız denemesi: S21+ gerçek yarış kaydında (gece şehri + direksiyon başı, `2026-12-27_21-12-07_hizli`) ölçüldü. Bütçe tutuyor (kısma gerekmedi): çayır 2398 kare ortanca **16,7 ms**, en kötü %10 **25,0 ms**, GPU ortanca **11,4 ms** / %90 **15,4 ms**. Gece şehri 2159 kare ortanca **16,7 ms**, en kötü %10 **25,0 ms**, GPU ortanca **12,7 ms** / %90 **17,9 ms**. Küçük gezegen 337 kare ortanca **16,7 ms**, en kötü %10 **33,4 ms**, GPU ortanca **20,4 ms** / %90 **28,4 ms**. Önceki sürümde en kötü %10 41,7 ms idi. (Ölçüm dikiz aynası açıkken alındı, kaldırıldığı için daha da hafif.)
- [x] Çayır ve yeni zemin kuralı (`Cimen.cs`, yeni `Dunya/DunyaZemin.cs`), geri sayımda yayılır. Serbest sürüşe de.
- [x] Viraj tabelaları (`Tabela.cs`, yarış ve keşifte).
- [x] Üstü açık arabalar (`Araba.cs`, `Govde.cs`, `Arac.cs`, dört gövde).
- [x] Rampa, takla, yıldız (`Yaris/Rampa.cs`), beş güç ve kutular silinir (`YarisSurpriz.cs`, `PistSurpriz.cs`, `Hud.cs`).
- [x] Çarpılan engel düzgün yatar: koni yan (altı koyu, içi boş görünür), lastik ve bidon düz (`PistSurpriz.cs`).
- [x] Rakip kuralı ve üç şerit (`Rakip.cs`). `denge.sh` yeni kurala uyarlandı (üç robot tipinde de iyi oyuncu yalnız gazdan ortalama +1,0..+2,2 sn hızlı).
- [x] Ekran: kalkanlar, yazı boyları, koyu haplar, yakın nesne kuralı.
- [x] Nitroda yoldan geçen ışık dalgası kenar taşını en çok %45 açar (`Pist.shader`).
- [x] Yolun yanıp sönmesi (`Gorunurluk.cs`): gizleme 1,5 sn, geri gelme 1,5 sn, 2,5 m ötesinde gizleme 2 sn. Üç ayrı gerçek turda (`12-19`, `12-26`, `12-27`) `pist_olc.py` geçti: üçünde de gizli **%0,0**, 2 m içinde **%0,0**, dakikada **0 yanıp sönme** (eski anlık kuralda 549–1126 yanıp sönme).

### B. Son tur ve bitiş
- [x] Kapı geçidi, dalga, gece şehri, helikopter.
- [x] Oda yansıması dokusu, tek ağ şehir.
- [x] Küçük gezegen bitişi, sonuç listesi yanında.

### C. Sürüş seçenekleri
- [x] Direksiyon başı (dikiz aynası kullanıcı isteğiyle kaldırıldı).
- [x] Telefonu çevirerek sürme (ekran yönü yarış boyunca kilitli). Gerçek robotla denenecek.
- [x] AYARLAR'da iki satır, Türkçe ve İngilizce (seçenek düğmeleri metin boyuna göre genişler, taşma yok).

### D. Öbür dünyalar
- [x] Uzay ve uçan daire, deniz ve dev, lav ve dev.

**İyi hâl:** ilk kez oynayan biri hiç soru sormadan bitirir, "bir daha" der. Hiçbir şey yanıp sönmez. Telefon bugünkünden yavaş değil. **Kötü hâl:** ekranda ne yapacağını arayan göz, araba süsün içinde kayboluyor, yazı okunmuyor.

## 6. Denenip elenenler
- **Buz dünyası:** açık zeminde seçilmiyor.
- **Nitro için ışık şeridi, gösterge paneli:** aynı bilgi NİTRO düğmesinde var.
- **Kokpiti yapay zekâya çizdirip kesmek (rehberdeki yol):** arabamız 3B, rengi garajdan değişiyor, dönüyor ve takla atıyor. Tek resim bunlara uymaz.
- **three.js:** tarayıcı için. Aynı işi oyunda Unity yapıyor.
- **Bütün odayı kaplayan zemin:** insanlar ve duvarlar kayboluyordu, AR olduğu anlaşılmıyordu.
- **Çimi engel sonradan çıkınca silmek:** denendi, 26-50 kez yanıp söndü. Karar ekilirken bir kez veriliyor.
- **Eğimle doğrudan sağ-sol hızı:** telefonu tam düz tutmak zor, araba kenara kayıyor. Eğim hedef yer veriyor.
- **Dikiz aynası:** kullanıcı "gerek yok" diyerek kaldırdı (27 Ara). Mobilde ayrıca ek çizim yükü ve MSAA uyumsuzluğu yaratıyordu.

## 7. Kaynaklar
- Son turda başka dünyaya geçmek: Sonic Racing: CrossWorlds ikinci turda oyuncuyu başka piste götürüyor, inceleme bunun her yarışı öngörülmez kıldığını söylüyor ([TechRadar](https://www.techradar.com/gaming/sonic-racing-crossworlds-review)).
- Odada AR yarışının sınırı: Mario Kart Live incelemesi temaları övüyor, basit pist şekillerini ve çabuk geçen yeniliği eleştiriyor ([Pocket Gamer](https://www.pocketgamer.com/articles/084608/mario-kart-live-home-circuit-review-a-novel-undertaking/)). Bizdeki cevap: her yarışta başka dünya, hayalet ve hep yakın rakip.
- Rampa ve abartılı uçuş: Asphalt 8 ([Pocket Gamer](https://www.pocketgamer.com/asphalt-8-airborne/review/)).
- Eğerek sürme: 16 kişiyle ölçümde eğimle hareket dokunmayla yakın sürede, duvara çarpma daha az, en hızlısı yine iki parmak ([Teather, Roth, MacKenzie 2017](https://www.yorku.ca/mack/ec2017.html)). Bu yüzden ayar, varsayılan değil.
- Küçük gezegen: 360 panoramanın stereografik izdüşümü ([Paul Bourke](https://paulbourke.net/panorama/littleplanet)).
- Direksiyonun ele anında uyması, 3° ölü bölge, dikiz aynası: arkadaşın kokpit rehberi (kullanıcı verdi, 27 Ara).
