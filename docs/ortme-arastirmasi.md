# Örtme araştırması (Gemini Deep Research, 2026-12-07)

Kaynak: "Tek Kameralı Mobil Robot AR Oyunu İçin Gerçek Zamanlı Örtme Araştırma Raporu" (Gemini, 41 sayfa PDF). Bu dosya raporun özetidir, PDF silinse de burada kalır. İçindekiler öneridir, karar değildir. Raporun kendisi de birçok süre değerini "kaynak dışı tahmin" diye işaretliyor, Exynos 2100 için ölçülmüş değer yok.

Düzeltme (2026-12-08): İstemde yanlışlıkla "telefonda DA-V2 Small, XFeat ve DINOv2 zaten çalışıyor" yazıldı. Gerçekte karar MiDaS-V2'dir (`1-konum-harita.md` 1.5). DA-V2 S21+ GPU'sunda açılmıyor, CPU'da 158 ms. Raporun "DA-V2 çıktısını paylaş, 0 ms ek ağ" önerisi bizim için "MiDaS çıktısını kullan" demektir. Son işlemlerin telefonda ölçülen süreleri `tools/telefon_olcum/SONUC.md` içinde (JBU + örtme ~1,7 ms).

## Sorunun kökü (rapora göre)
- Derinlik modelleri insan gözü yüksekliğinde çekilmiş verilerle eğitiliyor. 17 cm yükseklik eğitim dağılımının dışında, ölçek bu yüzden kayıyor.
- Zemin satırıyla kıyaslamak uzakta çok hassas: 1 piksel hata 1 m'de ~2 cm, 2 m'de ~8 cm, 3 m'de ~18 cm, 5 m'de ~50 cm. Robotun 1–2° yalpalaması zemin referansını onlarca santim oynatıyor. Piksel kuralının titremesi buradan geliyor.
- 95° kesit kenarlarda ~2,2 kat geriliyor. 70°'lik kesitte bu ~1,5 kata iniyor.

## Önerilen üç yol (raporun öncelik sırası)

### Yol 1: yeni model eklemeden (tahmini +4–8 ms GPU)
1. Telefonda zaten çalışan derinlik modelinin çıktısını örtmede de kullanmak (bizde MiDaS-V2, ek ağ maliyeti yok).
2. Zemin bastırma: kamera yüksekliği ve eğiminden bilinen zemin düzlemini (y < 5 cm) örtmeden çıkarmak (bizim 2.4 kuralına benzer).
3. Kenar oturtma: düşük çözünürlüklü derinliği 640×380 görüntünün parlaklık kenarlarına oturtmak. Seçenekler: derinlik kapılı Joint Bilateral Upsampling (5×5, ~1–2 ms) ya da Fast Guided Filter (~1,5–3 ms). Kılavuz olarak yalnız parlaklık (Y) kanalı, H.264 renk bloklaşması sızmasın diye. Yalnız derinliğin zaten sıçradığı kontur bandında uygulanır, düz yüzeylerdeki desen derinliği bölmesin diye. Sonra hafif Gauss ve dik sigmoid ile 2–4 piksellik hale temizlenir.
4. Zamanda kararlılık: önceki karenin örtme olasılığını kamera hareketiyle (XFeat pozu) yeni kareye taşımak (geri-yansıtma), sonra piksel başına EMA ve çift eşikli histerezis (örtülü olmak için > 0,60, tekrar görünmek için < 0,40). Parlaklık ya da derinlik çok farklıysa (yeni açılan alan) geçmiş atılır. Rapora göre bu, bütün kipinin titreşimsizliğini kuyruğu kaybetmeden verir.
5. Yumuşak örtme (smoothstep, mesafeyle büyüyen pay), temas gölgesi (blob shadow), 2,5–3 m ötesi için fener ve derinlik sisi.
6. Jetson'da arka balıkgözü görüntüsünde de ArUco aramak (ön lens duvara bakınca konum kaymasını azaltmak için).

İlk adım önerisi: simülasyonda MiDaS'ı DA-V2 Small ile değiştirip JBU + EMA/histerezis (alpha ~0,35) uygulamak ve eski kurallarla gerçek z-tampona karşı IoU ve kare arası titremeyi ölçmek.

### Yol 2: haritadan örtme (tekrar ziyaret tutarlılığı)
- 5 cm'lik 2,5B yükseklik haritası (8×8 m oda ~200 KB) ya da seyrek voksel (~0,4 MB). Yalnız ArUco taze görülmüşken ya da XFeat eşleşmesi güçlüyken güncellenir.
- Işınla boş alan temizleme ve yüzey zaman aşımı (30–120 sn), kaymadan doğan hayalet engeller kalmasın diye.
- Harita Unity'de görünmez bir derinlik geçişiyle çizilir ve canlı derinlikle güvene göre harmanlanır (Niantic "Occlusion Stabilization" ilkesi). İkisi çok ayrışırsa canlı derinlik kazanır.
- Uyarı: haritadan örtme konum kaymasını gizlemez. Yanlış yerdeki keskin örtme, hiç örtmemekten daha rahatsız edici.
- Yaratık yalnız haritada güvenilir görünen eşyaların arkasına saklanır (oyun tasarımı hilesi).

### Yol 3: daha yüksek çözünürlük ya da nesne silueti
- ZipDepth (MIT, 6,1M parametre): 384² girişte Poco X3 GPU'da 62,5 ms ölçülmüş, 256²–320×192'de 20–30 ms olabilir (tahmin).
- EdgeTAM (Apache-2.0): yalnız yaratığın kutusunda, 1–3 Hz, derinlikten türetilen nokta istemiyle eşya silueti çıkarmak. Ara karelerde akışla taşımak.

## Elenenler (lisans ya da hız)
- Sınıf bağımsız tüm sahne segmentasyonu (SegEvery) mobilde gerçek zamanlı değil. EdgeSAM ticari yasak, YOLO-seg ve FastSAM AGPL.
- Video derinlik modelleri (Video Depth Anything, FlashDepth) mobilde çok ağır. MoGe-2 her kare için yavaş (Pixel 8a'da ~520 ms), seyrek ölçek kalibrasyonu için düşünülebilir.
- Canlı 3B Gaussian Splatting mobilde eğitilemiyor.
- Balıkgözü/360° modelleri (DAC, UniDAC, PanDA, DA360) mobil için ağır. Pratik öneri: kesiti 70–80°'ye daraltmak ya da silindirik projeksiyon.

## Hazır kaynaklar (raporun verdiği, lisanslar ayrıca kontrol edilmeli)
- Derinlik: `DepthAnything/Depth-Anything-V2`, `fabio-sim/Depth-Anything-ONNX`, `fabiotosi92/ZipDepth`, `Unity-Technologies/sentis-samples`, `J-Britten/MIRAGE` (Unity 6 + DA-V2), `FeiGeChuanShu/ncnn-android-depth_anything`.
- Kenar: `atilimcetin/guided-filter`, `Sundrops/fast-guided-filter`, `XJINE/Unity_ImageFilters`.
- Akış: OpenCV DISOpticalFlow (Apache-2.0).
- Harita: `Ikhyeon-Cho/FastDEM` (2,5B), `keijiro/ComputeMarchingCubes`, arXiv 2611.18679 (derinlik sensörsüz paylaşımlı mobil AR).
- Oyun hileleri: `googlesamples/arcore-depth-lab` (AR Fog, yumuşak örtme), `niantic-lightship/ardk-samples`, `keijiro/ContactShadows`, `Delt06/unity-graphics` (blob gölge).
