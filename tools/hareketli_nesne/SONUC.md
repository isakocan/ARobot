# Hareketli 3B nesne, sabit küp kadar sabit durur mu? (oda_15fps, 7 Ara 2026)

Video: `cikti/karsilastirma.mp4` (72 sn). Solda AR görünümü, sağda ölçüm, altta kayma grafiği.
Sayılar: `cikti/olcum.json`, kare kare `cikti/olcum_kare.csv`. Robot hareket ettirilmedi, yalnız kayıt kullanıldı.

## Kısa sonuç

**Evet, yürüyen nesne küp kadar sabit duruyor.** Zemine göre kayması küple aynı düzeyde. Aynı karede ikisi aynı yöne kayıyor (yön kosinüsü medyanı 0,96), yani kayma nesneden değil pozdan geliyor.

**Ama ikisi de şu durumlarda kayıyor:**
1. **ArUco boşluktan sonra geri gelince sıçrama oluyor.** 865. karede 30 sn'lik kör bölgeden çıkılıyor. Yaratık 20 px, küp 23 px kayıyor; poz 3,4 cm düzeltiliyor. Hat düzeltmeyi zaten yayıyor: 15 kareden uzun boşluktan sonra her karede farkın %25'ini alıyor (~0,3 sn'de %75). Bu 20 px, birikmiş ~13 cm'lik farkın ilk karedeki çeyreği.
2. **Kısa boşlukta da aynısı oluyor.** 192. karede 14 px; poz 9,5 cm ve 3,9° düzeltiliyor. 1,3 sn'lik ArUco boşluğunda ucuz VO hızlanan robotun yolunu eksik ölçüyor, ArUco gelince fark çekiliyor. Duruş kilidinin küçük adımları atması bunun yalnız ~1,5 cm'si (aşağıdaki kare eşleme testi).
3. **Hareket ederken yavaş yüzme oluyor.** Kare başına ~1 px, 1 sn'de birikince ~4 cm (medyan). Hızlı dönüşte (4–5°/kare) karede 3–8 px.

**Hattın derinlik ölçeğiyle eşya arkası gizlenme yanlış. Canlı panelin ölçeğiyle bu kayıttaki yanlışlar kayboluyor.** Yaratık 1,2–1,4 m'de arkadaki arabanın önünde yürürken hat gövdesinin alt kısmını siliyor (36 kare, 265–304). Sebep MiDaS'ın kendisi değil, ölçeğin nereden alındığı. Ayrıntısı aşağıda, "Derinlik ölçeği" bölümünde. Yaratık bu kayıtta gerçekten bir eşyanın arkasından hiç geçmedi, o yüzden doğru gizlenme hâlâ sınanmadı.

## Ölçümler

Yöntem: her karede nesnenin yere değdiği noktanın çevresindeki gerçek zemin dokusu (benekli mozaik) önceki kareden Lucas-Kanade ile izlenir. Böylece o zemin noktasının gerçekte nereye gittiği pozdan bağımsız bulunur. Çizilen temas noktasıyla aradaki fark kaymadır. Ölçüm gürültüsü (afin artığı) medyan **0,3 px**.

Kare başına kayma, piksel (medyan / p95). Ekran 640×380, 95° yatay görüş:

| Robot | Yaratık | Küp 1 | Küp 2 |
|---|---|---|---|
| Duruyor | **0,15 / 0,85** (145 kare) | 0,16 / 0,87 (70) | — (görünmedi) |
| Dönüyor | **1,03 / 3,0** (211) | 1,64 / 3,4 (96) | 1,15 / 4,9 (121) |
| İlerliyor | **0,92 / 2,9** (297) | 1,15 / 4,1 (8) | 0,98 / 2,9 (136) |

- **Kayma, cm** (yaratık, ~0,7 m uzakta): kare başına medyan 0,35 cm, p95 1,2 cm. 1 sn'de biriken kayma medyan **3,8 cm**, p95 10 cm (6,7 / 23 px). Küp 1'de 1 sn'de medyan 4,1 cm. Küpler 1,3–1,7 m'de ufka yakın durduğu için onların cm değerleri şişkin çıkıyor (1 px birkaç cm ediyor); piksel karşılaştırması daha güvenilir.
- **Titreme:** dururken ölçüm gürültüsünün altında, yani yok (iki nesnede de). Dönerken ve ilerlerken ~1 px/kare.
- **Aynı karede eşleşik karşılaştırma:** yaratık ile küp 2'nin birlikte ölçüldüğü 138 kare var. Yaratık 1,30 px, küp 0,85 px (medyan); p95 3,5 / 4,7 px. Yön kosinüsü 0,96.
- **Gölge:** nesneyle aynı dünya noktasına ve aynı poza bağlı; nesnenin altından ayrılmıyor, zemine göre nesneyle birlikte kayıyor. Yere basan ayakların %91'i (1321/1452) gölge elipsinin içinde, kalanlar elips kenarında. Hat ölçeğindeki yanlış gizlenme karelerinde gövde siliniyor ama gölge %99 görünür kalıyor.
- **Gizlenme (hat ölçeği):**
  - 0–1 m: 595 kare, hiç gizlenme yok.
  - 1–2 m: 130 karenin 32'sinde gövdenin %10'dan fazlası gizli. Görüntüde hepsinde yaratık eşyanın önünde, yani hepsi yanlış.
  - Örtme sınırı gerçek kenarlara medyan 3,5 px uzakta.
  - Önceki sürümdeki "zemin temas testi" (1342/1342 yanlış) kaldırıldı. Test hatalıydı: eşyanın 9 cm altındaki bandında durup eşyayı ~2 kat uzakta sanıyordu. Yanlışlık sonucu görüntüden doğrulandı (`cikti/ortme_285_hat_panel.png`).
- Yaratık: 25 cm boy, dört ayaklı, adım atarken yere basan ayak dünyada sabit (animasyondan kaynaklı ayak kayması tasarım gereği 0). Hız 0,10–0,40 m/sn arası 12 sn'lik döngüde değişiyor. 16,5 m yürüyor, dönüyor ve kıvrılıyor; MiDaS'tan çıkarılan doluluk haritasıyla eşyaların içine girmiyor. Kayıt süresinin %63'ünde kadrajda.

## Kullanılan hat

Küpün temiz oturduğu hat repo dışında, Gemini çalışma klasöründeydi (`make_two_videos.py`, `make_full_72s_demo.py`, `make_ar_cube_test.py`, `test_ucuz_vo.py`, `make_vertical_occlusion.py`). `hat.py`'ye sayılara dokunmadan kopyalandı:
- ucuz VO (üst şerit faz korelasyonu + BEV Lucas-Kanade)
- zamansal IPPE ArUco (M0, M2)
- mesafe ağırlıklı birleştirici
- MiDaS-V2 zemin ölçekli derinlik
- 2.4'teki `y > 9 cm` dikey örtme

`tools/yon_testi` konum hesabı kullanılmadı.

**Sisteme dokunuldu mu?** Varsayılan çalıştırmada hayır; `hat` varyantı küp hattıyla birebir aynı. Eklenenler yalnız şunlar:
- Ölçüm için `adim()` birkaç ara değer daha döndürüyor (VO adımı, kaynak).
- İsteğe bağlı `kazanc_dur` parametresi var; verilmezse etkisi yok.
- Denemeler ayrı varyant olarak duruyor (`zaman`, `goruntu`, `goruntu2`, `panel`).

Zemin dokusu izleme yalnız ölçüm cetveli. Sistemin VO'su da zemini izliyor ama robotun hareketini bulmak için (BEV). Cetvel ise çizilen nesnenin zemine göre kaymasını ölçüyor ve sisteme hiçbir şey geri vermiyor.

**Hatta bulunan hata (kopyada aynen korundu):** küp betikleri motor komutunu `pwm_by_kare.get(kareler.csv kare)` ile alıyor. `kareler.csv` 0–1074, `algilama.jsonl` ise Jetson sayacı 6787–7860 kullanıyor. Eşleşme hiç tutmuyor ve hat her karede "duruyor" (0, 0) görüyor. Küp doğrulaması da bu hâliyle yapılmıştı. Ölçümdeki duruyor/dönüyor/ilerliyor ayrımı için komut zamana göre doğru eşlendi.

## Kare eşleme testi (duruş bilgisi nereden gelmeli?)

"Duruyor" bilgisi hatta iki yerde kullanılıyor: (a) duruş kilidi, yani robot duruyorsa ve görüntü de kıpırdamıyorsa VO adımı atılır; (b) ArUco kazancı, yani "duruyor" kolunda karede %4 / %1,5, "hareket" kolunda %18–45. Aynı yaratık yolu ve aynı ölçümle dört varyant denendi (`on_isle.py <varyant>`, `VARYANT=<varyant> olc_ve_ciz.py`):

| Varyant | Hareketteki kayma (medyan / p95 px) | 1 sn birikmiş (medyan / p95 px) | 192. kare sıçraması |
|---|---|---|---|
| `hat`: hatalı eşleme, hep "duruyor" (küp hattı) | 1,0 / 3,0 | 6,7 / 23 | 9,5 cm |
| `zaman`: komut `t_ms` ile doğru eşlendi | 1,3 / 15 | 11 / 59 | 5,6 cm |
| `goruntu`: duruş görüntüden (5 karede VO hep küçük) | 1,3 / 16 | 11 / 59 | 5,0 cm |
| `goruntu2`: duruş görüntüden (5 karenin VO toplamı küçük), ArUco kazancı küp hattındaki gibi | 1,0 / 3,0 | 7,2 / 26 | 8,0 cm |

- Eşlemeyi düzeltmek kaymayı **artırıyor**. Robot "hareket ediyor" görününce ArUco kazancı karede %38–45'e çıkıyor ve ArUco'nun tek kare titremesi doğrudan nesneye geçiyor (5–40 px'lik onlarca kare).
- Küpün temiz oturmasının bir sebebi bu hata: hat hep "duruyor" sandığı için ArUco'yu hep yavaş çekiyordu.
- Görüntüden duruş anlamak komuta ve Wi-Fi gecikmesine gerek bırakmıyor ve sonucu bozmuyor. Ama 192. kare sıçramasını da çözmüyor; o sıçrama VO'nun boşlukta eksik ölçmesinden geliyor.

## Derinlik ölçeği (örtme neden yanlıştı)

MiDaS metre vermez, yalnız göreli derinlik verir. Metreye çevirmek için görüntüde uzaklığı geometriyle bilinen pikseller kullanılır. Bunlar zemin pikselleridir: kamera yüksekliği ve ışın açısından uzaklıkları kesin bulunur.

- **Hat (Gemini `make_vertical_occlusion`):** yalnız robota **0,24–0,84 m** uzaklıktaki zemini kullanıyor (`FLOOR_MASK`, satır 229–379). 1–3 m'deki her şey bu kısa aralıktan uzatılarak bulunuyor ve uzaklar yaklaştırılıyor.
- **Canlı panel (`tools/canli_panel/sunucu.py`, `zemin_kalibre`):** repoda zaten var. Zemini **0,25–2,2 m** arasında örnekliyor ve görünen ArUco'yu ek çapa olarak katıyor. Bu, `olcek_panel.py`'de MiDaS'a birebir uygulandı (`VARYANT=panel`). Poz, yaratık yolu ve örtme kuralı aynı.

| Gerçek uzaklık | Hat | Panel ölçeği |
|---|---|---|
| Zemin 1,10 m | 0,90 | 1,13 |
| Zemin 1,41 m | 1,05 | 1,44 |
| Zemin 1,87 m | 1,21 | 1,84 |
| Araba, kare 285 (taban ~2,6 m) | 1,23 | 2,74 |
| Karton kutu, kare 30 (taban 1,05 m) | 0,84 | 0,94 |
| Saksı, kare 30 (taban 1,26 m) | 1,14 | 1,42 |
| ArUco duvarı (IPPE 1,09 m, 93 kare) | +17 cm | **+54 cm** |

- Panel ölçeğiyle yanlış gizlenme 36 kareden **0**'a iniyor. Kayma ölçümleri değişmiyor (dururken 0,15 px, dönerken 1,0 px).
- **Kalan sorun:** büyük düz duvar panel ölçeğinde ~%50 uzak çıkıyor. ArUco çapası (ağırlık 28) bunu düzeltmeye yetmiyor. Burada sorun ölçek değil, modelin kendisi: MiDaS-V2 bu duvarı zeminle tutarsız veriyor. Böyle bir duvarın önündeki eşya, arkasındaki sanal nesneyi örtmeyebilir.
- `docs/1-konum-harita.md`'deki "RealSense'e göre 6,3 / 10 cm" sayısı ölçeği RealSense'in kendisinden alıyor (`compare_realsense_all.py`, `align_and_score`). Robotta RealSense yok, yani o sayı sahada ulaşılabilecek en iyi durum. Sahadaki hata ölçeğin nasıl kurulduğuna bağlı.

## Sıralama ile örtme (deneme, `ortme_sirali.py`)

Kural: bir piksel yalnız yaratıktan **açıkça öndeyse** örter. Ölçüt: pikselin MiDaS değerine denk düşen zemin uzaklığı, yaratığın uzaklığının %90'ından az olmalı. Arada kalınca yaratık görünür kalır. Zemin cetveli aynı karenin zemininden kuruluyor, uzatma yok. İki cetvel denendi:
- **Satır cetveli:** her satırın zemin değeri ayrı ayrı alınıyor. Ufka yakın satırlar eşyayla dolu olduğu için gürültülü çıktı.
- **Zemin doğrusu:** canlı paneldeki 0,25–2,2 m doğru. Daha kararlı; aşağıdakiler bu cetvelle.

İki gösterim kıyaslandı:
- **piksel:** yaratık piksel piksel örtülüyor.
- **bütün:** 3 kare üst üste gövdenin %50'sinden fazlası arkadaysa yaratık 0,33 sn'de tamamen kayboluyor. 3 kare üst üste %20'nin altına inince aynı hızla beliriyor.

**Saklanma testi** (`cikti/saklanma.mp4`): yaratık açık zeminden yürüyüp robotun durduğu sahnede forkliftin 1 m arkasına giriyor ve geri çıkıyor. Forklift tabanı ~1,9 m'de, yaratık en arkada 2,9 m'de. Robot 250–350. karelerde durduğu için forkliftin görüntüdeki sınırı elle okunup "gerçekte gizli" ölçütü olarak kullanıldı.

| | Açık zeminde (228–250, 1,8–2,1 m) | Forkliftin arkasında (87 kare) |
|---|---|---|
| Hat kuralı | **%93 gizli (yanlış)** | %100 gizli |
| Sıralama, piksel | %1 gizli | medyan %69 gizli, parçalar sızıyor |
| Sıralama, bütün | görünür | 69 karede tam gizli; ilk 14 karede (~1 sn) hâlâ görünür, sonra kayboluyor |

- Hattın kuralı 1,8 m'den ötesini zaten "arkada" sayıyor. Forklift testinde doğru görünmesi bu yüzden; açıkta da siliyor.
- Piksel kipinde yaratık forkliftin arkasındayken bacak ve gövde parçaları tabanın önünde görünüyor (`cikti/saklanma_0300.png`). Sebep: MiDaS 1,9 m'deki tabanı ~2,4 m görüyor, 2,9 m'deki yaratıkla farkı küçülüyor.
- Bütün kipi bu sızıntıyı gizliyor. Bedeli girişte ~1 sn gecikme; o arada yaratık tabanın önünde çiziliyor.

**Tüm kayıt** (`cikti/tum_kayit_sirali.mp4`, yaratık ve küpler hiçbir eşyanın arkasına geçmiyor):

| Gövdenin >%10 / >%50'si gizli olan kare sayısı | Yaratık (732) | Küp 1 (227) | Küp 2 (379) |
|---|---|---|---|
| Hat kuralı | 32 / 8 | 57 / 48 | **82 / 65** |
| Sıralama, %10 pay | **0 / 0** | 39 / 30 | 45 / 0 |
| Sıralama, %20 pay | 0 / 0 | 27 / 27 | 4 / 0 |
| Bütün kipi (yaratık) | 0 kare gizli | | |

- Hat kuralı açıktaki küpleri sık siliyor; yalnız beyaz kenarları kalıyor. Kullanıcının gördüğü "önü açıkken kutu gizleniyordu" sorunu bu.
- Sıralamada küp 1'in gizlendiği iki an var:
  - 675–693: küp gerçekten beyaz kovanın arkasında, doğru gizleme.
  - 555–570: küp karton kutunun dibinde, ~10 cm sınırda; doğru mu yanlış mı belli değil.
- Küp 2'de %10'dan fazla gizlenen 45 kare, %50'yi geçmeyen kenar kırpılmaları.

### 36–50 sn arası mavi küp (küp 1) kontrolü

Bu aralıkta ArUco hiç görünmüyor (32–57 sn); poz yalnız VO'dan. 57. sn'de ArUco geri gelince düzeltme ~13 cm oldu. Bağımsız bir gerçek poz yok (`oda_15fps_gt.tar.gz` aynı kayıt dosyaları).

| Ne zaman | Mavi küp | Sıralama + bütün |
|---|---|---|
| 36,5–37 sn | sağ kenarda, kolilerin dibinde; arada ~10 cm | görünür |
| 37,3–38 sn | kolinin/kovanın arkasında | gizli |
| 38–45 sn | kadraj dışında | — |
| 45–46 sn | kovanın arkasında | gizli |

- 40–50 sn'de görünen küp mor küp (küp 2). Robotun kendi yürüdüğü açık zeminin üstünde duruyor; görünmesi doğru.
- `cikti/mavi_kup_36_50sn.png`: kesikli turuncu çizgi mavi küpün çizildiği yer.
- Küp kolilerin dibindeyken aradaki fark ~10 cm; poz hatası (~13 cm) bu kadar. O anın doğru mu yanlış mı olduğu bu kayıtla ayrılamıyor.

Kullanıcı görüşü (7 Ara): saklanma videosunda en sağdaki (bütün + geçiş) daha iyi görünüyor.

## Çözüm önerileri (karar değil)

- **ArUco kazancı:** düşük kazanç (%4 / %1,5) bilinçli bir ayar olarak yazılabilir; şu an bir hatanın yan etkisi. Duruş kilidi görüntüden beslenebilir (`goruntu2`); komut gerekmez.
- **ArUco geri dönüşü:** uzun boşluktan sonraki %25/kare çekiş daha küçük bir orana indirilip daha uzun süreye (ör. ~1 sn) yayılabilir ya da robot dönerken uygulanabilir. Bu da kaymadır ama sıçrama gibi görünmez.
- **Örtme ölçeği:** hattın 0,24–0,84 m zemin ölçeği yerine canlı paneldeki 0,25–2,2 m + ArUco ölçeği kullanılabilir (bu kayıtta yanlış gizlenmeyi sıfırladı).
- **Örtme kuralı:** sıralama (%10 pay) + bütün kipi, açıkta yanlış gizleme yapmadı ve forklift arkasında yaratığı tutarlı sakladı. Girişteki ~1 sn gecikme için eşik (%50) ya da tutma (3 kare) düşürülebilir; ikisi de denenmedi.
- **Saklanma yeri:** MiDaS 2–3 m'de yakın/uzak farkını sıkıştırıyor. Yaratığın saklanacağı eşya yakınsa (≤1,5 m) ve arkasındaki boşluk büyükse kural daha güvenli çalışır. Bu sınanmadı.
- **Duvar sorunu için:** ArUco çapasının ağırlığı artırılabilir, ya da aynı ölçüm DAv2 Small ile tekrarlanabilir (telefonda 222 ms, MiDaS 22 ms). İkisi de denenmedi.
- Gölge, gövdeyle aynı örtme kararına bağlanabilir.
- **Doğru gizlenmeyi sınamak için:** arkasında boş zemin olan bir eşya gerekiyor. Kayıtta uygun an varsa yaratık oraya elle yerleştirilebilir; yoksa kısa yeni bir kayıt alınabilir.

## Çalıştırma

```bash
V=/Users/isakocan/.gemini/antigravity/brain/2bab201a-dc5a-42c6-ab6f-660cfeff91e9/scratch/venv/bin/python
$V tools/hareketli_nesne/on_isle.py      # ~30 sn: poz + MiDaS ham derinlik -> cikti/on_isle.npz (git dışı); varyant: on_isle.py goruntu2
$V tools/hareketli_nesne/olc_ve_ciz.py   # ~60 sn: video + ölçüm
$V tools/hareketli_nesne/olcek_panel.py && VARYANT=panel VIDEO=0 $V tools/hareketli_nesne/olc_ve_ciz.py   # panel ölçeği
$V tools/hareketli_nesne/ortme_sirali.py  # ~80 sn: sıralama ile örtme, saklanma.mp4 + tum_kayit_sirali.mp4 (PAY=0.10 CETVEL=dogru)
```

MiDaS modeli (`midas.tflite`) aynı Gemini klasöründe; başka yerdeyse `MIDAS_TFLITE` ortam değişkeniyle verilir.
