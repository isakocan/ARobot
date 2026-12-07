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
