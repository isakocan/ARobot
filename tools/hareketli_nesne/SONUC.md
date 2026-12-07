# Hareketli 3B nesne, sabit küp kadar sabit durur mu? (oda_15fps, 7 Ara 2026)

Video: `cikti/karsilastirma.mp4` (72 sn). Solda AR görünümü, sağda ölçüm, altta kayma grafiği.
Sayılar: `cikti/olcum.json`, kare kare `cikti/olcum_kare.csv`. Robot hareket ettirilmedi, yalnız kayıt kullanıldı.

## Kısa sonuç

**Evet, yürüyen nesne küp kadar sabit duruyor.** Zemine göre kayması küple aynı düzeyde. Aynı karede ikisi aynı yöne kayıyor (yön kosinüsü medyanı 0,96), yani kayma nesneden değil pozdan geliyor.

**Ama ikisi de şu durumlarda kayıyor:**
1. **ArUco uzun boşluktan sonra geri gelince tek karede sıçrama oluyor.** 865. karede 30 sn'lik kör bölgeden çıkılıyor. Yaratık 20 px, küp 23 px kayıyor; poz 3,4 cm düzeltiliyor.
2. **Robot yavaş ilerlerken poz geride kalıyor, sonra sıçrıyor.** 192. karede 14 px kayma var; poz 9,5 cm ve 3,9° düzeltiliyor. Sebebi: küp hattı motor komutunu yanlış kare numarasıyla okuyor (aşağıda). Hat robotu her karede "duruyor" sanıyor ve 0,8 cm'den küçük gerçek VO adımlarını atıyor.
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

## Çözüm önerileri (karar değil)

- **Kare eşlemesi:** komut, `t_ms` ile eşlenebilir. Böylece duruş kilidi yalnız gerçekten dururken çalışır ve yavaş ilerlemede poz geride kalmaz (192. karedeki türden sıçramalar).
- **ArUco geri dönüşü:** uzun boşluktan sonraki düzeltme tek karede değil, ~0,2–0,5 sn'ye yayılabilir (`make_ar_cube_test.py`'deki görsel ofset eritme gibi) ya da robot dönerken uygulanabilir. Bu da kaymadır ama sıçrama gibi görünmez.
- **Örtme:** sabit 10 cm pay yerine uzaklıkla büyüyen bir pay, ya da bu testteki "eşyanın zemine bastığı satır" kontrolü, MiDaS'ın uzak eşyayı yakına çekmesini yakalayabilir. Gölge, gövdeyle aynı örtme kararına bağlanabilir.
- **Doğru gizlenmeyi sınamak için:** küçük bir eşyanın (kutu, sandalye) arkasında boş zemin bırakılan kısa yeni bir kayıt gerekir. Bu kayıtta öyle bir yer yok.

## Çalıştırma

```bash
V=/Users/isakocan/.gemini/antigravity/brain/2bab201a-dc5a-42c6-ab6f-660cfeff91e9/scratch/venv/bin/python
$V tools/hareketli_nesne/on_isle.py      # ~30 sn: poz + MiDaS ham derinlik -> cikti/on_isle.npz (git dışı)
$V tools/hareketli_nesne/olc_ve_ciz.py   # ~60 sn: video + ölçüm
```

MiDaS modeli (`midas.tflite`) aynı Gemini klasöründe; başka yerdeyse `MIDAS_TFLITE` ortam değişkeniyle verilir.
