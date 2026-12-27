# Tasarım: iki oyun, ekranlar, sayılar

## Tek cümlede

Telefonu alan kişi adını yazar, GAZ'a basar, salonun ortasında beliren pistte rakiplerle ve bir önceki oyuncunun hayaletiyle yarışır. Süre 2 dakikayı bulmaz, kumandayı sıradakine verir.

Ölçüler: ilk gaza basma, uygulamayı eline alandan sonra **20 saniye içinde**. Bir oyun 90-120 saniye. Oyuncuya okutulan en uzun yazı 5 kelime.

## Neden robot yolu kendisi izliyor

Gerçek robot yavaş (en çok 0,45 m/sn), giderken zor dönüyor (15 Ara ölçümü: iç teker yavaş ileriyken saniyede yalnız ~10°) ve görüntü 0,15 sn geriden geliyor. Üçü birleşince elle sürmek acemi için zor, hocada olan buydu ("bizim robot zor dönüyor" ölçümle de doğrulandı, 2. belge). Çözüm, işi ikiye bölmek:

- **Robot** pisti kendisi izler, yalnız GAZ basılıyken yürür.
- **Oyuncu robotun üstünden bakar.** Ekranın altında küçük bir araba gövdesi görünür, bu gövde robotun kendisidir. Çubuk robotu pist içinde gerçekten sağa sola götürür, bırakınca robot o şeritte yolu izler ve yoldan çıkmaz.

Yani yolu robot tutar, yolun içinde nereden gideceğine oyuncu karar verir. Oyuncu altın toplar, engelden kaçar, nitroyu doğru yerde harcar, virajda iç şeride yatıp kıvılcım biriktirir.

## Ekran akışı

```
Bağlantı → Ana ekran → Ad ve sürücü → 3-2-1 → Oyun → Sonuç ve ödül → Ana ekran
               ↑ 40 sn dokunulmazsa: gösteri (kuşbakışı pistte hayaletler yarışır, skor tablosu)
Ekip menüsü (sağ üst köşeye 1,5 sn basılı tut): pist çiz, ısınma turu, dönüş ayarı, tema, robot ya da sanal robot, skorları sil
```

- **Ana ekran:** üç kart, YARIŞ, SAFARI ve SERBEST. Altta günün en iyi üç adı. Arkada canlı robot görüntüsü ve pist görünür.
- **Ad ve sürücü:** tek satır ad (en çok 10 harf, boşsa "Misafir 7"), üç sürücü yaratık arasından seçim, BAŞLA. Aynı ad yeniden yazılırsa o kişinin parası ve eşyaları gelir.
- **Sonuç:** sıra, süre, en iyi tur, altın. Ardından **ödül sandığı**: üç kozmetik karttan biri seçilir. Sonra SIRADAKİ ve TEKRAR düğmeleri. 25 sn dokunulmazsa ana ekran.
- Pist yoksa YARIŞ kartının yerinde PİST KUR durur. SERBEST pistsiz de oynanır.

### Keşif turu (pist yokken ilk oyuncu, 40-60 sn)

1. BAŞLAT'a basılır, robotun 60 cm önünde damalı kapı yerden yükselir. Tek cümle: "Odada bir tur at, kapıya dön". 3-2-1.
2. Oyuncu robotu kendisi sürer (çubuk dönüş, GAZ ileri, en çok 0,30 m/sn). Geçtiği yol yerde mavi yol olarak çizilir, arabanın önünde soluk devamı direksiyonla kıvrılır. İşaretler bu sırada okunur, her yeni işarette kısa ses ve "İşaret 2 bulundu".
3. Yol 5 m'yi geçince kapıyı gösteren ok çıkar. Kapıya dönünce pist yerden kalkar, altınlar dizilir, "PİST HAZIR". Dar yerde düz gidip aynı yoldan dönmek de olur, tek çizgi düz pist kurulur.
4. Pist reddedilirse nedeni tek cümleyle söylenir, aynı kişi yeniden dener.
5. Hemen ardından ad ekranı ve **aynı kişinin yarışı**. Hayalet bu yarıştan kaydedilir, keşif turu hayalet olmaz (elle ve yavaş sürülür, altın ve nitro yoktur, tek turdur).

Ekip isterse keşif turunu jüri gelmeden kendisi atar. "Yeniden çiz" ekip menüsünde kalır.

## Oyun 1: Yarış

| Kural | Değer |
|---|---|
| Tur sayısı | `round(100 / tahmini tur süresi)`, en az 2, en çok 6. 7-9 m pistte 3 tur |
| Üst sınır | 150 sn. Dolunca yarış o anki sıraya göre biter |
| Başlangıç | 3-2-1-BAŞLA. GAZ'a ilk basış son 0,6 sn içindeyse **roket kalkış**: 1,4 sn +%15 hız. Robot BAŞLA'dan önce asla yürümez |
| Hız | Gerçek robotun hızı: normal 0,31 m/sn (%70), hızlandırıcı +%15, nitro +%15, ikisi birden 0,44 (%100). 5 altın 0,02 ekler. Rakip oyuncu hızlanınca yavaşlamaz. Virajda yardım hızı kendisi düşürür (2. belge) |
| Şerit | Çubuk ekrandaki arabayı hemen kaydırır (saniyede 42 cm), robot aynı şeride saniyede 24 cm ile gelir. Ortadan en çok 17 cm |
| Altın | 7'li dizi, 16 cm aralık, dizi başına şerit −15 / 0 / +15 cm, her 2,4 m'de bir dizi. Her turda yeniden çıkar. Toplama: boyuna 9 cm, yana 8 cm. Seyrek ve uzun dizi bilerek: sık şerit değiştirmek robotu yavaşlatıyor, iyi oynayan kazanamıyordu |
| Nitro deposu | Altın başına +%12. En az %25 doluyken basılır, basılıyken saniyede %30 boşalır |
| Hız şeridi | Pistte 2 tane, düz yerlerde. Üstünden geçince 1,5 sn +%15 hız, nitroyla toplanır |
| Viraj kıvılcımı | Yarıçapı 0,7 m altındaki virajda çubuk en az %50 içe yatıkken birikir. 0,8 sn dolunca viraj çıkışında 0,8 sn bedava nitro |
| Engel | Koni ya da yağ lekesi, her 2,4 m'de bir, altın dizisinin **olmadığı** şeritte, en az biri orta şeritte. Çarpınca ekrandaki küçük araba 360° döner, robot 1,8 sn durur, 3 altın saçılır. **Kamera sallanmaz.** Sonraki 1,5 sn yeniden çarpılmaz |
| Rakip | 2 yapay araba (Turbo, Fıstık), hayalet varken de kalır. Oyuncunun hızına göre ayarlanır: 1,2 m'den çok öndeyse %6 yavaş, gerideyse %6 hızlı |
| Hayalet | En çok 2: bu pistin **en iyisi** ve **son oynayanı**. Yarı saydam, üstünde adı. Çarpışma yok |
| Çarpışma | Yok (26 Ara, kullanıcı: "GTA'daki gibi"). Üst üste gelen araba yarı saydam olur, içinden geçilir |
| Sıra | Toplam pist yoluna göre: oyuncu, rakipler ve hayaletler birlikte (2/5 gibi) |
| Süre yazısı | Üst ortada. Altında tek satır: "Ahmet 0,8 sn önde" ya da "Ahmet'i 0,4 sn geçtin". 0,5 sn'de bir yenilenir |
| Bitiş | Çizgiyi geçince süre donar, robot (GAZ basılıysa) başlangıç çizgisine kadar gidip durur, konfeti, gerçek kornadan fanfar, farlar yanıp söner. Kamera dönmez |
| Para | Altın × 10 + sıra ödülü 100 / 60 / 30 |

**Durursa kimse kaybetmez.** Robot işaret göremezse, bağlantı zayıflarsa ya da önüne biri çıkarsa yarış saati, rakipler ve hayaletler birlikte donar, ekranda tek cümle çıkar. GAZ'ı bırakmak duraklatmaz.

**Usta sürüş** kalktı: çubuk artık herkes için robotu gerçekten götürüyor.

**Öğretme yok, iki ipucu var.** Geri sayımda GAZ düğmesi yavaşça büyüyüp küçülür, üstünde "BASILI TUT" yazar, basınca kaybolur. İlk altın dizisine 1,2 m kala çubuğun üstünde "SAĞA SOLA KAYDIR" çıkar, çubuk bir kez oynayınca kaybolur. Aynı adla ikinci yarışta ikisi de çıkmaz.

**Ölçülen denge (17 Ara gece, 3 robot × 4 pist × 3 çizim × 3 oyuncu = 108 yarış):** orta robotta yalnız GAZ 105 sn, iyi oynayan 99 sn. Yalnız GAZ 2 kez ikinci, 10 kez üçüncü. Orta oyuncu 12'de 9, iyi oyuncu 12'de 10 birinci. Kazanmak kolay tutuldu: jüri üyesi ilk denemesinde kazanabilmeli, asıl yarış hayaletle.

## Oyun 2: Safari (Yakala, pistte)

60 saniye, yarışın pistinde. **Robot pistte %70 güçle kendisi gider. Oyuncu 360° etrafına bakar, sağda TOP AT ile top atar (top bakılan yöne gider), solda NİTRO ile robotu %100'e çıkarır** (kullanıcı, 26 Ara gece). Altın, engel ve hayalet yoktur. Pist yoksa SAFARİ önce keşif turunu açar. İşaret uzun süre görünmezse yarıştaki gibi durur, o sırada GAZ ve çubuk çıkar, robot elle bir işarete çevrilir. Uzun duraklamadan sonra robot 0,8 sn bekleyip kalkar.

| Kural | Değer |
|---|---|
| Aynı anda | En çok 3 yaratık, son 15 sn'de ("SON 15 SANİYE!") 5 |
| Çıkış yeri | Çoğu 1,1-2,6 m ileride yolun kenarında (yer yoksa yolun üstünde), kalanı her yanda, yalnız açık zeminde. Yoldaki yaratık araba gelirken kenara kaçar. 2,7 m geride ve ekran dışında kalan sessizce gider |
| Kişilikler | **Uysal** (Kaktüs, Mantar, Domuzcuk, Tavuk: 7 para, 1 top), **Çevik/Uçan** (Yengeç, Uzaylı, Yeşil Cin, Arı: 11 para, 1 top, erken atılırsa kaçar), **İri** (Uzun Uzaylı, Tekgöz, Kızıl Cin, Yeti: 18 para, 2 top) |
| Voleybol topu (25 Ara, kullanıcı istedi) | Bakışın ortasına yakın yaratık hedef olur, çevresinde `1,1 sn`'de bir halka daralır. Görünen yaratığa dokunmak ya da **`TOP AT`** (Gamepad `A` / Klavye `Boşluk`) topu atar. Top yay çizer, isabette oyuncuya geri seker, yerde zıplayıp yuvarlanır. İki atış arası `0,45 sn`, menzil `4,2 m`. Hedefsiz atılan top da yolundaki yaratığı yakalar |
| Seri / Mükemmel | Seri ×1 → ×1,6 (en çok 4). Halka altın rengindeyken atış ×1,2 ("MÜKEMMEL") |
| Altın Ejder | Oyunun 32. saniyesinde açık olan bir yanda `1–1,65 m` uzakta 110°'lik yayda uçar (45 para, 2 top, erken atılırsa hızlanıp kaçar) |
| Nitro | Depo boş başlar, her yakalama +%34 (üç yakalama doldurur, ~3,3 sn sürer). Basınca robot %100, yaratıklar da o kadar sık çıkar |
| Arayüz | Süre, seri, para, ortada nişan noktası, hedefin adı, üstte yaratık yüzlerinin yönlerine göre kaydığı pusula. Sonunda en iyi dört, oyuncunun kendi satırı yeşil |

## Oyun 3: Serbest (27 Ara)

Pist, süre ve kaybetme yok. GAZ basılıyken robot oyuncunun çevirdiği yöne gider, bırakınca durur. Önünde bilinen eşya varsa kendiliğinden yavaşlar, nitro yalnız önü açıkken çalışır. İşaret uzun süre görünmezse öteki oyunlardaki gibi durur ve elle dönülür.

| Ne | Kural |
|---|---|
| Çimen | Arabanın çevresindeki açık zemin yeşerir, içinden çiçek, mantar, çalı ve ağaç çıkar. Araba değince yatıp kalkarlar |
| Oyuncaklar | Öne 1-2 m, aynı anda en çok 4: balonlar (10'ar para), 6 lobut (STRIKE 60), top ve kale (GOL 50), rampa (araba takla atar, 25), altın yolu (5'er, hepsi +20) |
| Sürü | Yanına gidilen yaratık katılır (25), arabanın iki yanında koşar, kornada zıplar. Altısı tamam olunca havai fişek ve 200 para |
| Dokunma | Yere dokununca ağaç ve çiçek öbeği dikilir, yaratığa dokununca sevinir |
| Bitiş | BİTİR kısa final ve kazanılan parayı gösterir. Ayarlardan çıkılsa da para kalır |

## Para ve kozmetik

İki oyun tek kasayı paylaşır, kasa ada bağlıdır. **Yakaladığın yaratık yarışta arabanın kasasına sürücü olarak oturur**, iki oyunu bağlayan şey budur. Kozmetik başkasının hayaletinde de görünür: Mehmet, Ahmet'in taçlı, gökkuşağı izli arabasını görür.

| Yuva | Seçenekler (fiyat) |
|---|---|
| Araba | kırmızı (açık), yeşil 150, mor 150, sarı 150, motosiklet 400 |
| Sürücü | Cactus, Panda, Mushroom (açık), ötekiler **bir kez yakalanınca** açılır |
| İz | duman (açık), yıldız 100, kalp 100, konfeti 200, gökkuşağı 250 |
| Şapka | yok (açık), koni 80, parti şapkası 120, pervane 200, **taç** yalnız pist rekoru sahibinde |
| Top | voleybol (açık), futbol ve basketbol 100, tenis ve plaj 150, karpuz 250, bilardo 300, gezegen 400, disko 600, lav 800. Safaride atılan ve serbest sürüşte itilen top |
| Korna | düz (açık), `EF_EZGI1` 60, `EF_EZGI2` 60, `EF_EZGI3` 60, `EF_CUCARACHA` 120. Robotun gerçek kornasından çalar |

Ödül sandığı her oyun sonunda bir kez: sahip olunmayan üç rastgele kozmetik (motosiklet hariç), biri bedava. Hepsi alındıysa 100 para. Garaj ekranı sonuçtan ve ana ekrandan açılır. Çıkartma, seviye, görev, günlük ödül **yok**.

## Bilerek yapılmayanlar

Eşya kutusu ve silah (öğrenme ister), çok oyunculu canlı yarış (tek robot var), hikâye, ses kaydı, çevrimiçi skor. İlk sürüm oynandıktan sonra kullanıcıyla konuşulur.
