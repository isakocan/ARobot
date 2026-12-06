# Oyun kararları (konuşma günlüğü)

Son güncelleme: 6 Aralık 2026. Bu liste konuşarak verilen kararları tutar. `oyun-wiki.md` bu kararlara göre baştan yazılacak. Çelişirse **bu dosya geçerli**, wiki eski.

## Hikâye
- Şirket: **Stillhouse Inc.** Hayalet temizleme şirketi. Soğuk, kurumsal, İngilizce dil.
- İnsanlar evlerindeki hayaletten kurtulmak için şirketi çağırır. Şirket robotu yollar ve "robotun sinyali için" diye eve **sinyal kuleleri** kurar. Kuleler aslında evde yeniden yaratık üretir. Oyuncu bunu hikâyede sonradan fark eder.

## Mekân adları
- Duvardaki ArUco kâğıtları = **Sinyal Kulesi**. Robot kuleden uzaklaşınca sinyal zayıflar, görüntü parazitlenir: "en yakın kuleye git". Gerçekte bu, konum kaymasını düzeltmek için kuleyi görmek demek.
- Başlangıç noktası (eski M0) = **Kapı**. Diğer kulelerden büyük ve farklı görünür. Tuşa basınca portal açılır, şirkete bağlanılır.

## Kapı, portal, pil, para
- Her portal açılışı **sabit ücret**. Bir portalda alet değişimi, pil ve teslim birlikte yapılabilir.
- Pil azalınca yeni pil portaldan istenir, yani yine para gider.
- **Teşhis bildirmek ücretsiz**, kule üzerinden sinyalle gider. Portal yalnız fiziksel işler içindir: eşya, pil, teslim.
- Robot sahada ölürse enkaz olarak kalır, şirket yenisini yollar. Otomatik sigorta var ama para keser. (Öneri: enkazdaki eşyalar geri alınabilir. Enkaz modeli = robotumuzun LiDAR 3B taraması.)
- **3 slot** taşırsan tam hız. **4. eşyayı** alırsan robot yavaşlar ama bir portal daha az açarsın.

## İş yapısı
- **Tek kontrat**, kontrat panosu yok. İki tür iş var:
  1. **Tespit:** Tür bilinmiyor. Defterde yalnız olası enerji türleri var. Aletlerle enerjileri bulup türü belirlersin.
  2. **Yakalama:** Tür belli. Hakkında bilgi toplar, yakalarsın. Her yaratığın yakalanışı farklı. (Ayrıntı açık.)

## Enerjiler ve tür aletleri
- 5 enerji, her birini bir tür aleti ölçer (slot kaplar):
  - Madde → **Tuz**
  - Ses → **Sabun köpüğü**
  - Isı → **Mum**
  - Işık → **Prizma**
  - Elektrik → **Ampul**
- Her yaratık 3 enerjinin karışımı. 5 enerjiden 10 üçlü çıkar, yani **10 yaratık**. Her üçlü tek yaratığa ait.
- Aletler tükenebilir ya da bozulabilir. Tuz sınırlıdır, mum erir, ampul patlar (patlaması da ipucudur). **Prizma bitmez**, robot farıyla ışık tutulur, far pil yer.
- Yanıltma: Mum arada boşuna titrer, oyuncu irkilir. Bu gerilim yaratır.
- **Defter otomatik işaretlemez.** İpucunu gördüğünden emin olan oyuncu kendisi tıklar. Ne "var" ne "yok" kolay kesinleşmemeli. Alet tepki vermezse bu, yaratığın o an orada olmadığı anlamına da gelebilir.
- Varyantlar (10'dan fazla yaratık) sonra düşünülecek: aynı enerji üçlüsünü davranış ayırır.

## Konum bulma: robotun üstündeki sensörler (slot kaplamaz)
- **Bölge:** Her yaratığın küçük bir bölgesi var. İpuçları yalnız orada çıkar. Bölge her tur rastgele bir kulenin çevresine düşer, oda haritası gerekmez.
- Bedava ipucu yok. Keşif teması geçerli: her zaman bulunmak zorunda değil, oyuncu gerekirse dönüp malzeme alır.
- **Sarkaç** (ad açık, Witcher madalyonu gibi): yaklaşınca titrer. "Ruhsal" türlerde daha etkili.
- **Termometre:** normal ev 18-26°C. Bazı bölgeler soğuk ya da sıcak, ısıyla ilgili türlerde daha belirgin. Kalorifer gibi gerçek nesne modeli yok.
- **Telsiz:** robotun **gerçek buzzer'ından** rastgele cızırtı ve sesler gelir. Yakındaki tehlikeyi hissettirir. Gerekirse saklanmak gerekir, yaratık gelip öldürebilir.
- **Kamera:** Yaratık kısa an görünürse otomatik fotoğraf çekilir ve kanıt olarak deftere düşer.
- İlke: gerilimli ama kolay değil. Sensörler hemen ipucu vermez, bazen işe yarar.

## Rastgelelik
- Her tur: bölgenin yeri (başka kule), ortam şartı (o tur hangi aletin yanıltacağını değiştirir), yaratığın ruh hali (sakin/sinirli). Her tur farklı yaratık gelir.
- Oyun yükseltmeler ve zorlaşan şartlarla ilerler, bir noktada biter. Bitirme projesi için yeterli. **Öncelik prototip.**

## Yaratıklar (isimler onaylı)
Dünya folklorundan tek kelime. Wiki'de her biri için kısa köken/hikâye, özellikler, tür, tepkiler ve yakalanışı yazılacak.

| # | İsim | Köken | Enerji |
|---|---|---|---|
| 1 | Karakoncolos | Türk, kış gecesi yaratığı | Madde · Ses · Isı |
| 2 | Kobold | Alman, evde yaşayan yaramaz | Madde · Ses · Işık |
| 3 | Gremlin | İngiliz, makineleri bozar | Madde · Ses · Elektrik |
| 4 | Ifrit | Arap, ateş cini | Madde · Isı · Işık |
| 5 | Barghest | İngiliz, kara köpek | Madde · Isı · Elektrik |
| 6 | Changeling | Kelt, yerine geçen sahte (sahte kule kılığına girer) | Madde · Işık · Elektrik |
| 7 | Lampad | Yunan, meşale taşıyan | Ses · Isı · Işık |
| 8 | Dullahan | İrlanda, başsız atlı (sesle avlanır) | Ses · Isı · Elektrik |
| 9 | Kikimora | Slav, gece tıkırdayan ev ruhu | Ses · Işık · Elektrik |
| 10 | Wisp | Avrupa, bataklık ışığı | Isı · Işık · Elektrik |

## Açık
- Yakalama işinin ayrıntısı.
- Sarkaç'ın adı.
- Görsel asset istemleri (yaratıklar netleşince, tek şablonla).
