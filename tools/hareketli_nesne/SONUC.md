# Hareketli 3B nesne, sabit küp kadar sabit durur mu? (oda_15fps, 7 Ara 2026)

Video: `cikti/karsilastirma.mp4` (72 sn). Solda AR görünümü, sağda ölçüm, altta kayma grafiği.
Sayılar: `cikti/olcum.json`, kare kare `cikti/olcum_kare.csv`. Robot hareket ettirilmedi, yalnız kayıt kullanıldı.

## Kısa sonuç

**Evet, yürüyen nesne küp kadar sabit duruyor.** Zemine göre kayması küple aynı düzeyde. Aynı karede ikisi aynı yöne kayıyor (yön kosinüsü medyanı 0,96), yani kayma nesneden değil pozdan geliyor.

**Ama ikisi de şu durumlarda kayıyor:**
1. **ArUco boşluktan sonra geri gelince sıçrama oluyor.** 865. karede 30 sn'lik kör bölgeden çıkılıyor. Yaratık 20 px, küp 23 px kayıyor; poz 3,4 cm düzeltiliyor. Hat düzeltmeyi zaten yayıyor: 15 kareden uzun boşluktan sonra her karede farkın %25'ini alıyor (~0,3 sn'de %75). Bu 20 px, birikmiş ~13 cm'lik farkın ilk karedeki çeyreği.
2. **Kısa boşlukta da aynısı oluyor.** 192. karede 14 px; poz 9,5 cm ve 3,9° düzeltiliyor. 1,3 sn'lik ArUco boşluğunda ucuz VO hızlanan robotun yolunu eksik ölçüyor, ArUco gelince fark çekiliyor. Duruş kilidinin küçük adımları atması bunun yalnız ~1,5 cm'si (aşağıdaki kare eşleme testi).
3. **Hareket ederken yavaş yüzme oluyor.** Kare başına ~1 px, 1 sn'de birikince ~4 cm (medyan). Hızlı dönüşte (4–5°/kare) karede 3–8 px.

**Eşya arkasından geçişte gizlenme doğru değil.** Bu kayıtta yaratık gerçekten bir eşyanın arkasından hiç geçmedi; bu odada ve bu sürüşte yakında arkasından geçilecek boş zemin yok. Doğru gizlenme bu yüzden sınanamadı. Görülen bütün gizlenmeler yanlış: yaratık 1,2–1,4 m'de forkliftin ve arkadaki robotların önündeyken gövdesi siliniyor. MiDaS bu eşyaları 1,05–1,2 m'de görüyor; gerçekte ~2 m'deler. 10 cm'lik pay bu hatayı karşılamıyor.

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
- **Gölge:** nesneyle aynı dünya noktasına ve aynı poza bağlı; nesnenin altından ayrılmıyor, zemine göre nesneyle birlikte kayıyor. Yere basan ayakların %91'i (1321/1452) gölge elipsinin içinde, kalanlar elips kenarında. Tek tutarsızlık yanlış gizlenme karelerinde: gövde siliniyor ama gölge %99 görünür kalıyor.
- **Gizlenme:**
  - 0–1 m: 595 kare, hiç gizlenme yok.
  - 1–2 m: 130 karenin 32'sinde gövdenin %10'dan fazlası gizli; hepsi yanlış. Zemin temas testinde 1342/1342 sütunda gizleyen eşya yaratığın arkasında. Bu testte gizleyen eşyanın en alt satırı düz zemin geometrisiyle uzaklığa çevriliyor, MiDaS ölçeği kullanılmıyor.
  - Örtme sınırı gerçek kenarlara medyan 3,5 px uzakta.
- Yaratık: 25 cm boy, dört ayaklı, adım atarken yere basan ayak dünyada sabit (animasyondan kaynaklı ayak kayması tasarım gereği 0). Hız 0,10–0,40 m/sn arası 12 sn'lik döngüde değişiyor. 16,5 m yürüyor, dönüyor ve kıvrılıyor; MiDaS'tan çıkarılan doluluk haritasıyla eşyaların içine girmiyor. Kayıt süresinin %63'ünde kadrajda.

## Kullanılan hat

Küpün temiz oturduğu hat repo dışında, Gemini çalışma klasöründeydi (`make_two_videos.py`, `make_full_72s_demo.py`, `make_ar_cube_test.py`, `test_ucuz_vo.py`, `make_vertical_occlusion.py`). `hat.py`'ye sayılara dokunmadan kopyalandı:
- ucuz VO (üst şerit faz korelasyonu + BEV Lucas-Kanade)
- zamansal IPPE ArUco (M0, M2)
- mesafe ağırlıklı birleştirici
- MiDaS-V2 zemin ölçekli derinlik
- 2.4'teki `y > 9 cm` dikey örtme

`tools/yon_testi` konum hesabı kullanılmadı.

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

## Çözüm önerileri (karar değil)

- **ArUco kazancı:** düşük kazanç (%4 / %1,5) bilinçli bir ayar olarak yazılabilir; şu an bir hatanın yan etkisi. Duruş kilidi görüntüden beslenebilir (`goruntu2`); komut gerekmez.
- **ArUco geri dönüşü:** uzun boşluktan sonraki %25/kare çekiş daha küçük bir orana indirilip daha uzun süreye (ör. ~1 sn) yayılabilir ya da robot dönerken uygulanabilir. Bu da kaymadır ama sıçrama gibi görünmez.
- **Örtme:** zemindeki dik bir eşyanın uzaklığı, eşyanın görüntüde zemine değdiği satırdan geometriyle kesin bulunur. MiDaS yalnız "burası eşya mı, zemin mi" kararında kullanılıp uzaklık bu satırdan alınabilir. Gölge, gövdeyle aynı örtme kararına bağlanabilir.
- **Doğru gizlenmeyi sınamak için:** arkasında boş zemin olan bir eşya gerekiyor. Kayıtta uygun an varsa yaratık oraya elle yerleştirilebilir; yoksa kısa yeni bir kayıt alınabilir.

## Çalıştırma

```bash
V=/Users/isakocan/.gemini/antigravity/brain/2bab201a-dc5a-42c6-ab6f-660cfeff91e9/scratch/venv/bin/python
$V tools/hareketli_nesne/on_isle.py      # ~30 sn: poz + MiDaS ham derinlik -> cikti/on_isle.npz (git dışı); varyant: on_isle.py goruntu2
$V tools/hareketli_nesne/olc_ve_ciz.py   # ~60 sn: video + ölçüm
```

MiDaS modeli (`midas.tflite`) aynı Gemini klasöründe; başka yerdeyse `MIDAS_TFLITE` ortam değişkeniyle verilir.
