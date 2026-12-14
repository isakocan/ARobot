# Yeni Tılsım: 3B madalyon tasarımı

Tarih: 14 Aralık 2026 · Durum: taslak, onay bekliyor · Commit yok (kullanıcı istedi)

## Amaç ve neden
Tılsım, yaratığın bölgesine yaklaşınca titreyen sensör. Şimdiki ekran simgesi (pirinç oktahedron kafes + kristal) belgedeki "asılı madalyon" tarifine uymuyor. Bilal yeni bir konsept seçti: gümüş, alev çerçeveli, ortasında çığlık atan hayalet kabartması olan madalyon (`tools/gorsel_pilot/resimler/tilsim/konsept_4asama.jpg`). Görselin 4 parçası yakınlık aşamalarını gösterir: sönük metal → soluk mavi → yoğun mavi/mor → kızıl alev.

## Hedefler
- Sol üstteki Tılsım simgesi bu madalyonun **sadeleştirilmiş 3B modeli** olur.
- Yakınlık (`TurOyunu.Tilsim01`, 0–1) arttıkça madalyonun oyukları ve hayalet figürü konseptteki renklerle ışır, etrafında duman → kıvılcım → alev/kor efektleri belirir.
- Şimdiki titreme, hızlanma ve nabız davranışı korunur.

## Hedef olmayanlar
- Ofis sahnesindeki masadaki 3B Tılsım (`tilsim.glb`) bu işte değişmez, sonraya kalır.
- Ses (`tilsim_ugultu.wav`) ve telefon titreşimi değişmez.
- Tılsım'ın oyun mantığı (yanlış alarm, kalibrasyon) değişmez.

## Olmaması gerekenler
- Telefonda kare hızını düşürmek. GPU bütçesi sıkışık (MiDaS ~24 ms + Unity AR ~10 ms, kare başı 66,7 ms).
- 104×104 pt'de okunmayan bir leke: dış hat (alev çerçeve) ve ışıyan merkez her aşamada net seçilmeli.

## Kısıtlar
- Ekranda `StillhouseArayuz.cs:1871` 104×104 pt çiziyor, kaynak `RobotOnu.cs` içindeki 192×192 RenderTexture (ayrı HUD kamerası, katman 28).
- Bu Mac'te (MacBook Air M4, 16 GB) Blender ve Unity kurulu değil. Unity sürümü 6000.3.26f1.
- Hiçbir şey commit edilmez.

## Yaklaşımlar
1. **Sadeleştirilmiş 3B madalyon (seçildi).** Konseptten kabartma model; canlı 3B, metal parlaması, ışıma ve parçacık efektleri. Artı: gerçek metal hissi, diğer 3B eşyalarla uyumlu. Eksi: daha uzun iş, biraz GPU yükü.
2. 2B katmanlı simge: konseptin 4 parçası arka planı silinip üst üste geçişli gösterilir. Daha ucuz ve konsepte birebir, ama 3B değil. Bilal 1'i seçti.
3. TRELLIS (Kaggle) ile resimden 3B: resmin GitHub'a push edilmesini gerektirir (commit istenmiyor), hesap İsa'da, düz cisimleri levhaya çevirme eğilimi var. Elendi.

## Tasarım
**Model (Python, Blender'sız):**
- Konseptin 1. parçası kırpılır, arka plan (granit, ip) silinir; madalyonun silueti (daire + alev çerçeve + üstteki asma halkası) maske olur.
- Yükseklik haritası: parlaklıktan (kabartma üstten ışıklı olduğu için açık = yüksek) ve gerekirse derinlik modelinden çıkarılır, 104 pt'ye uygun olacak kadar yumuşatılır.
- Ön yüz kabartma, arka yüz düz, kenar kalınlığı ile kapalı bir mesh; hedef ~4–8 bin üçgen, 512 px doku.
- **Işıma maskesi** konseptin kendisinden çıkarılır: 3. parça (mavi) ile 1. parça (sönük) arasındaki fark, ışığın tam nerede çıktığını verir.
- Çıktı: `unity/Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon.glb` + ışıma maskesi dokusu.

**Unity (`RobotOnu.cs`, `TilsimHudKur` / `TilsimGuncelle`):**
- Oktahedron kafes ve kristal kaldırılır, yerine madalyon modeli gelir (aynı HUD kamerası ve katman).
- Işıma rengi `Tilsim01`'e göre **kesintisiz** geçer: 0–0,25 sönük (ışıma yok), ~0,35 soluk mavi, ~0,6 yoğun mavi/mor, ≥0,85 kızıl-turuncu.
- Parçacıklar (HUD katmanında, toplam <50): ~0,3'ten ince duman, ~0,55'ten mavi kıvılcım, ~0,85'ten alev ve kor. Mevcut `resimler/efekt/` dokuları (duman, kor, kül) kullanılır.
- Titreme, dönüş hızlanması ve nabız aynı formüllerle kalır; madalyon tam dönmez, hafif sallanır (yüzü hep okunur).

**Önizleme:** Unity'ye girmeden önce model, ışıma geçişi ve efektler tarayıcıda kaydırıcılı bir sayfada gösterilir.

## Kurucuya bırakılanlar
Yükseklik haritasında derinlik modelinin gerekip gerekmediği, kesin üçgen sayısı, parçacık ayarları, renk duraklarının tam değerleri (konseptten örneklenecek).

## Açık soru (Bilal'e)
Unity'de oyun içi deneme nerede yapılacak: bu Mac'e Unity 6000.3.26f1 kurulacak mı, yoksa İsa Windows bilgisayarında mı deneyecek?

## Son kararlar (2026-12-14, önizleme üzerinden Bilal'in onayı)

Önizlemede üç tur geri bildirimle tasarım değişti; yukarıdaki bölümlerle çelişen yerde bu bölüm geçerlidir.

- **Yüzey boyanmaz.** Madalyon her aşamada gümüş metal kalır; yüzey ışıması çok hafif (en çok 0,18).
- **Renk arkadan yükselen ateşten gelir.** Damla/parçacık alevler denendi, beğenilmedi. Yerine ısı haritası (`isi.png`: siluetin üstüne uzun, altına kısa) + yukarı akan fbm türbülanslı shader ateşi: keskin alev dili, sıcak çekirdek (mavi: buz beyazı, kızıl: sarı-beyaz). Arkada hafif hale, metale vuran renkli ışık.
- **Sakin hâl (t < 0,2):** ateş yok; nefes alan mavi hale + kenarda yanıp sönen parıltılar. Ateş 0,20'den belirir, 0,38'de tam görünür.
- **Duman kaldırıldı.** Kıvılcım ≥ 0,55, kor ≥ 0,85 (kenar noktalarından kopar).
- **Titreme yok.** Madalyon hareketsiz (ürperme, kalp atışı, eski titreme denendi; hareketsiz seçildi).
- **Sadeleştirme:** yan hayaletler (4) madalyonun kendi duman kıvrımlarıyla örtüldü, iç boşluk canavar merkezinden ×1,3 yakınlaştırılıp ortalandı; dış alev çerçevesi aynen.
- **Unity:** `TilsimMadalyon.cs` + `ARaki/TilsimEfekt` shader; varlıklar bağlı değilse eski kristal tılsım yedek olarak çizilir. Deneme notu: `docs/tilsim-madalyon-isa.md`.
