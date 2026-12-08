# Örtme simülasyonu (three.js + MiDaS)

## Neden simülasyon
Gerçek kayıtta iki hata iç içe geçiyor: MiDaS'ın derinlik hatası ve robotun konum kayması. Ayrıca hangi pikselin gerçekte örtülmesi gerektiğini elle işaretlemek gerekiyor. Simülasyonda konum tam biliniyor ve doğru örtme z-tampondan bedava geliyor. Böylece yalnız MiDaS ile örtme kuralının hatası ölçülüyor.

Simülasyon iyimserdir. Dokular sade, balıkgözü dikişi ve hareket bulanıklığı yok, konum kayması yok. Görüntüye yalnız Theta benzeri bulanıklık, gürültü ve JPEG 70 eklendi. Burada başarısız olan kural gerçekte de başarısız olur. Burada başarılı olan kural gerçek kayıtta ayrıca denenmeli.

## Çalıştırma
```
python3 tools/sim_ortme/sunucu.py        # http://localhost:8766/?senaryo=donbak
```
"Kaydet ve analiz et" her kareyi sunucuya yazar, sonra `analiz.py` MiDaS'ı çalıştırır. Yarıda kalan kayıt `&bas=<kare>` ile sürdürülür. Çıktılar `cikti/<senaryo>/` altında (git'e girmez), seçilenler `sonuc/` altında.

## Dön-bak senaryosu (2026-12-07)
Robot kasaya bakıyor, yaratık kasanın arkasına giriyor, kuyruğu sağ kenardan dışarıda. Robot yana gidip başka açıdan bakıyor, sonra aynı yere dönüp aynı yöne tekrar bakıyor.

Video: `sonuc/donbak_karsilastirma.mp4` (üst: gerçek örtme, MiDaS derinliği, gerçek derinlik, alt: üç kural). İki bakış yan yana: `sonuc/donbak_bakislar.png`.

Yaratığın ekranda kalan kısmı, aşama ortalaması:

| Aşama | Gerçek | Hat kuralı | Sıralama, piksel | Sıralama, bütün |
|---|---|---|---|---|
| 1. bakış | %61 | %22 | %47 | %59 |
| Yandan bakış | %4 | %4 | %3 | %0 |
| Geri dönüş | %12 | %18 | %36 | %31 |
| 2. bakış (aynı yer) | %18 | %3 | %11 | %0 |

1. bakışın ortalamasına yaratığın açık zeminde yürüdüğü kareler de giriyor. 2. bakışta yaratık hep kasanın arkasında, gerçekte kuyruğu (%18) görünüyor.

Küplerde yanlış gizleme (gerçekte hiç gizli değiller):

| Kural | Küp 1 (sandık önünde) | Küp 2 (açık alanda) |
|---|---|---|
| Hat kuralı | 250 / 253 kare | 190 / 257 kare |
| Sıralama, piksel | 19 / 253 | 5 / 257 |
| Sıralama, bütün | 8 / 253 | 5 / 257 |

Gözlemler:
- MiDaS sırayı doğru veriyor: kasa zeminin önünde, yaratığın durduğu yer kasanın arkasında. Metre değeri tutmuyor (kasayı 0,4 kat yakın görüyor), ama sıralama kuralı için bu sorun değil.
- Hat kuralı ölçek hatası yüzünden küpleri neredeyse sürekli gizliyor.
- Sıralama, piksel: aynı yere tekrar bakınca kuyruk görünür kalıyor (%11, gerçek %18). Kullanıcının istediği "eşyanın arkasında, birazı görünsün" davranışına en yakın kural bu.
- Sıralama, bütün: çoğu gizliyse yaratığın tamamını siliyor. Bu yüzden 2. bakışta kuyruk da kayboluyor (%0). Açık alandaki titremeyi azaltıyor ama kısmi görünmeyi yok ediyor.
- Geri dönüşte iki sıralama kuralı da yaratığı fazla gösteriyor (%31–36, gerçek %12).

Öneri (karar değil): bütün kipi yalnız gövdenin neredeyse tamamı gizliyken (ör. %90 üstü) devreye girsin, aradaki durumlarda piksel kipi kullanılsın. Bu, kuyruğun görünmesini korurken açık zemindeki anlık gizlemeleri de bastırabilir. Denenmedi.

## Yol 1 denemesi (2026-12-08)
Araştırma raporunun Yol 1'i (`docs/ortme-arastirmasi.md`) MiDaS ile denendi, kod `yol1.py`:
1. MiDaS çıktısı 5×5, parlaklık kılavuzlu ve derinlik kapılı JBU ile görüntü kenarlarına oturtulur.
2. Sıralama kuralının cetveli ve payıyla (%10) yumuşak örtme olasılığı hesaplanır.
3. Önceki karenin olasılığı kamera pozuyla bu kareye taşınır, EMA (α = 0,35) ile harmanlanır.
4. Çift eşikli histerezis: örtülmek için 0,60 üstü, görünmek için 0,40 altı.

Telefonda bu adımların shader maliyeti ~1,7 ms (`tools/telefon_olcum/SONUC.md`).

Dön-bak senaryosunda yaratığın görünen kısmı ve yersiz titreme (gerçekte değişmeyen pikselde kuralın görünür/gizli durumunu değiştirmesi):

| Aşama | Gerçek | Piksel | Bütün | Yol 1 | Titreme: piksel | bütün | Yol 1 |
|---|---|---|---|---|---|---|---|
| 1. bakış | %61 | %47 | %59 | %44 | %12,7 | %1,1 | %4,6 |
| Yandan bakış | %4 | %3 | %0 | %3 | %0,4 | %0,0 | %0,2 |
| Geri dönüş | %12 | %36 | %31 | %36 | %3,5 | %6,0 | %3,5 |
| 2. bakış | %18 | %11 | %0 | %10 | %0,8 | %0,0 | %0,1 |
| Toplam titreme | | | | | %4,9 | %1,0 | %2,0 |

Poz gürültüsüyle Yol 1'in toplam titremesi: 0,5 cm ve 0,2° ile %3,0, 1 cm ve 0,5° ile %3,4. Poz birleştirici dururken pozu kilitlediği için duran bakışlarda gerçek durum gürültüsüze yakın.

Gözlemler:
- Yol 1, bütün kipinin kararlılığına yaklaşıyor (%2,0 ve %1,0) ama kuyruğu silmiyor (2. bakışta %10 görünür, bütün kipinde %0).
- Doğruluk piksel kuralıyla aynı düzeyde. Geri dönüşte üç sıralama kuralı da yaratığı fazla gösteriyor (%36, gerçek %12). Bu MiDaS ve cetvelin sınırı, zamanda süzme bunu düzeltmiyor.
- İlk denemede iki hata çıktı ve düzeltildi. (a) Derinliğe dayalı "yeni açılan alan" testi (%15) uzak bölgede MiDaS'ın kareden kareye oynaması yüzünden geçmişi her karede siliyordu. Parlaklık testi ve gevşek derinlik eşiği (%40) ile çözüldü. (b) Önceki karede o noktada sanal nesne yoksa geçmiş olasılık 0 taşınıyordu, yeni beliren yaratık pikselleri 3 kare görünür kalıyordu. Bu noktalarda geçmiş kullanılmıyor.
