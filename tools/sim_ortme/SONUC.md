# Örtme simülasyonu (three.js + MiDaS)

## Neden simülasyon
Gerçek kayıtta iki hata iç içe geçiyor: MiDaS'ın derinlik hatası ve robotun konum kayması. Ayrıca hangi pikselin gerçekte örtülmesi gerektiğini elle işaretlemek gerekiyor. Simülasyonda konum tam biliniyor ve doğru örtme z-tampondan bedava geliyor. Böylece yalnız MiDaS ile örtme kuralının hatası ölçülüyor.

Simülasyon iyimserdir. Dokular sade, balıkgözü dikişi ve hareket bulanıklığı yok, konum kayması yok. Görüntüye yalnız Theta benzeri bulanıklık, gürültü ve JPEG 70 eklendi. Burada başarısız olan kural gerçekte de başarısız olur. Burada başarılı olan kural gerçek kayıtta ayrıca denenmeli.

## Çalıştırma
```
python3 tools/sim_ortme/sunucu.py        # http://localhost:8766/?senaryo=donbak
```
Açık zemin kuralı: `<venv>/bin/python tools/sim_ortme/acik_sim.py acik` (sim, `donbak` ve `esya` da olur), `acik_gercek.py` (gerçek kayıt oda_15fps).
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

## Haritalı örtme denemesi (2026-12-09)
Kod `harita.py`. MiDaS'tan zemin üstü bir yükseklik haritası (4 cm hücre) kurulur, örtme haritadan okunur.

Eşyanın yeri MiDaS değerinden alınmıyor, çünkü cetvelle metreye çevrilmiş MiDaS zeminde doğru ama dik yüzeylerde çok yanlış (kasayı 0,4 kat yakın görüyor). Bunun yerine görüntüde eşyanın zemine değdiği satır bulunur. Kamera yüksekliği ve eğimi bilindiği için o satırın uzaklığı geometriden gelir. MiDaS yalnız "bu piksel zemin mi" sorusunu yanıtlar.

Karar şöyle verilir. Sanal pikselin ışını haritada yürütülür, sanal nesneden önce bir eşyanın altından geçerse gizlidir. Işın eşyanın kenarına 4 cm'den yakınsa ya da haritanın görmediği bir yerden geçiyorsa karar Yol 1'e bırakılır.

| Aşama | Gerçek | Yol 1 | Harita + Yol 1 |
|---|---|---|---|
| 1. bakış | %61 | %44 | %44 |
| Yandan bakış | %4 | %3 | %3 |
| Geri dönüş | %12 | %36 | %10 |
| 2. bakış | %18 | %10 | %10 |
| Toplam yersiz titreme | | %2,0 | %1,7 |

- Yaratığın gizlenmesi gerekirken görünür kaldığı kare sayısı 9'dan 0'a indi. Açık alandaki küpün yanlış gizlendiği kare 6'dan 0'a indi. Diğer sayılar Yol 1 ile aynı.
- Düzelen hata geri dönüşteki ~10 kare: yaratık ekranın kenarında ve kasanın arkasında. Kenarda MiDaS kasayı kaçırıyor, harita ise kasayı önceki bakışlardan hatırlıyor (`sonuc/donbak_harita_geri_donus.png`).
- Poz gürültüsüyle (0,5 cm ve 0,2° ya da 1 cm ve 0,5°) geri dönüş %11–12 görünür kalıyor, titreme %3,3 (Yol 1 %3,0–3,4).
- Kuyruk gibi ince kısımları harita tek başına veremiyor. Kuyruğun görünen kısmı ~13 cm, kasa kenarının hemen yanından geçiyor. Hücre 4 cm ve ayak birkaç cm kayık. Bu yüzden eşya kenarında karar canlı görüntüde kalıyor.
- 1. bakıştaki fazla gizleme (%44, gerçek %61) bu bölümde çözülmedi, sonraki bölümde ayaktan derinlikle %58'e çıktı.

Yolda bulunup düzeltilen sorunlar:
- Zemin ayrımı yalnız oranla (MiDaS uzaklığı / zemin uzaklığı) yapılınca farklı aydınlanmış zemin "engel" sanılıyordu. Sütun boyunca derinlik eğimi testi eklendi (zeminde eğim zemin geometrisine uyar, dik yüzeyde düzdür).
- 2,5 m'den uzak zemin hatalı, oradan 1,3 m yüksekliğinde hayalet engel çıkıyordu. Harita 2,5 m ile sınırlandı.
- Dönerken kenarda kalan bir kare tek başına kalıcı hücre yazıyordu. Hücre ancak birkaç kare onaylayınca dolu sayılıyor.
- Ayak ortalama %10 yakın bulunuyor (MiDaS eşyayı zemine doğru bulanıklaştırıyor). Uzaklık 1,1 ile çarpılıyor.

Sınırlar: altı boş ve hareketli eşyalar için sonraki bölüme bakın. Telefonda maliyeti ölçülmedi (bir yükseklik dokusunda ışın yürütme, shader'da ucuz olması beklenir).

## Ayaktan derinlik, kanepe ve kedi (2026-12-09)
Önceki bölümün iki açık sorunu ele alındı: 1. bakıştaki fazla gizleme, altı boş ve hareketli eşyalar.

**1. bakıştaki fazla gizleme.** Yanlış gizlenen piksellerin %85'inin arkasında kasa değil araba vardı. MiDaS arabanın dik yüzünü gerçekte olduğunun ~0,55 katı yakın görüyor, yaratık arabanın önünden geçerken gizleniyor. Araba görüntünün kenarında, harita yalnız orta %60'ı işlediği için onu görmüyordu.
Çözüm `harita.ayak_duzelt` (stixel): her sütunda eşyanın zemine değdiği satır (ayak) bulunur, ayakla tepesi arasındaki piksellere ayağın uzaklığındaki dik düzlemin derinliği yazılır. Ayak zemin geometrisinden geldiği için MiDaS'ın dik yüzey hatası kalkar. Yalnız uzağa itilir (MiDaS dik yüzeyi hep yakın görüyor, ayak bazen yanlış yakın çıkıyor). Bu düzeltilmiş derinlik Yol 1'in girdisi oldu. 1. bakışta görünen %44'ten %58'e çıktı (gerçek %61), bu aşamanın titremesi %4,6'dan %0,6'ya indi.

**Kanepe ve kedi senaryosu (`esya`).** Robot kanepeye bakıyor (altı 10 cm boş). Yaratık kanepenin arkasından geçiyor, sonra kanepenin 20 cm önünde duruyor. Kedi (bacaklı, gerçek, hareketli) yaratığın önüne gelip duruyor. Robot başka yana bakarken kedi gidiyor, robot geri bakıyor.
Masa denenmedi: kamera 17 cm yüksekte olduğu için masanın altını hep görür, masa tablası yerdeki yaratığı hiçbir açıdan gizleyemez. Tehlikeli olan altı alçak boş eşya (kanepe, yatak, araba) ve bacaklı canlılar.

Bulgular:
- Altı boş eşyada zemin geometrisi yalnız üst sınır verir. Kamera alttaki boşluktan arkadaki zemini görür, ayak gerçekte olduğundan uzak çıkar (kanepe 1,2 m'de, ayak 1,6–2,3 m). Kedi de bacaklı olduğu için aynı durumda.
- MiDaS bu ayrımı yapamıyor: ayağın hemen üstündeki değer zemine değen kasada 0,47–0,75, kanepede 0,67 kat. Kamera alçak olduğu için 1,5 m'den uzak her şey ufka yakın birkaç satıra sıkışıyor, orada zemin geometrisi de zayıf.
- Kısmi çare `ayak_yay`: yan yana sütunlar aynı eşyaysa (satırları örtüşüyor, MiDaS değerleri yakın) bacak sütunlarındaki doğru ayak komşulara yayılır. Küçük katkı verdi (kedi aşamasında %19,7'den %19,1'e).
- Harita kediyi uzakta sandığı için, kedi yaratığı gerçekten gizlerken "görünür" deyip canlı kuralı bozuyordu. Harita yalnız gizleme yönünde karar verecek şekilde değiştirildi (`yalniz_gizle`). Donbak'taki faydası (geri dönüşte unutulan kasayı hatırlamak) aynen kaldı.
- Robot hiç kımıldamayınca kameranın dibindeki, görüntüye girmeyen ~25 cm zemin haritada "bilinmiyor" kalıyor ve harita hiç karar vermiyordu. Işın yürütme 0,3 m'den başlıyor (`t0`).
- Hareketli eşya için üst üste 3 karede boş görülen dolu hücre hemen boşaltılıyor (`temizle_n`). Bu sahnede etkisi küçük, çünkü harita artık yalnız gizliyor.

Yaratık piksellerinin yanlış sınıflanan payı (kare ortalaması, gürültüsüz poz):

| Senaryo | Eski (Yol 1 + harita) | Yeni (ayaktan derinlik + yalnız gizleyen harita) |
|---|---|---|
| Donbak toplam | %8,5 | %4,3 |
| Donbak 1. bakış | %18,3 | %4,0 |
| Eşya toplam | %21,1 | %12,5 |
| Eşya kedi aşaması | %23,9 | %19,1 |
| Eşya geri bakış (kedi yok) | %45,2 | %6,3 |

1 cm ve 0,5° poz gürültüsüyle donbak %4,2, eşya %12,9. Yersiz titreme donbak'ta %1,7'den %1,2'ye indi, eşya sahnesinde %0,5'ten %3,1'e çıktı (ayak satırı kareden kareye oynuyor).

Kalan: kedi aşamasındaki %19 hatanın çoğu, kedi ekrana girince MiDaS'ın tüm ölçeğinin kayması ve kanepenin ayağının bulunamaması. Altı boş eşyanın gerçek uzaklığı için öneriler (karar değil): robot hareket ederken ayağın dünyada kayması (gerçek ayak sabit kalır, boşluktan görülen ayak robotla birlikte kayar), eşyaya yapıştırılmış ArUco işaretinden yüz düzlemi, oyunda yaratığın alçak eşya arkasına girmemesi.


## Açık zemin kuralı (2026-12-09)
Piksel düzeyinde doğru örtme bu kamera ve MiDaS ile mümkün görünmediği için hedef değişti: en iyi görüneni değil, en sağlam çalışanı bulmak. Kod `acik_zemin.py`, ölçüm `acik_sim.py` (sim) ve `acik_gercek.py` (gerçek kayıt).

**MiDaS'ın sağlam verdiği şey.** Yalnız yakın zemin. Simde zemin 0–1 m'de 1,00 kat, 1–2 m'de 0,94–1,02 kat, 2–3 m'de 0,56–1,10 kat doğru. Dik yüzeyler her uzaklıkta yanlış: duvar 2,5–8 kat uzak, kasa 0,4–0,5 kat, kanepe 0,6 kat, araba 0,8 kat yakın. Gerçek kayıtta 1,9 m'deki forklift MiDaS'ta arkasındaki duvardan hiç ayrılmıyor. Kamera 17 cm'de olduğu için 1,5 m'den uzak her şey ufka yakın birkaç satıra sıkışıyor.

**Kural.** Karar piksel piksel değil, nesnenin tamamı için verilir ve geçiş yumuşaktır (0,4 sn).
- Harita sürekli güncellenir: zemin boş, eşyanın zemine değdiği yer dolu. Nesnenin 15 noktasından kameraya ışın çekilir, %60'ı eşya arkasında kalırsa solar, %30'un altına inince belirir (3 kare tutma).
- Canlı bütün kipi (ayaktan derinlikli sıralama) da bakar. İkisinden biri gizli diyorsa nesne solar. Harita robot kımıldamadan kanepeyi bilemiyor (alttan zemin görünüyor), canlı kip de bunu kapatıyor.
- Yaratık haritadaki eşyaya yaklaştıkça solar, içine girip kaybolur (son 20 cm).
- Robottan 1,6 m'den uzaklaşan nesne solar, 2 m'de yok olur.
Harita ayarı değişti: boş kanıtı 0,15 (0,3 iken kanepe alttan görünen zemin yüzünden siliniyordu), ayak çarpanı 1,0 (1,1 kasayı 10–15 cm geri itiyordu), görüntünün %90'ı işleniyor.

**Sim, `acik` senaryosu.** Yaratık kanepeden çıkıp açık zeminden kasaya giriyor. Robot kanepeyle kasanın arasından geçip arkaya dönüyor, yere bırakılan iki eşya o noktadan kanepe ve kasanın arkasında kalıyor. Bırakılan eşyalarda hiç yanlış kare yok (uzaklık sınırı olmadan 151 ve 312 kare). Yaratıkta yanlışların hemen hepsi eşyaya girip çıkarken solmanın birkaç kare erken ya da geç olması. Oyunda giriş ve çıkışı oyun yönettiği için bu kısım sorun değil.

**Gerçek kayıt (oda_15fps, 72 sn).** Yaratık hep açık zeminde dolaşıyor, iki küp açık zeminde duruyor. 1,6 m içindeki 1088 nesne karesinde hiç yanlış solma yok. Yanlışların hepsi 2 m'nin ötesinde çıktı: forkliftin arkasına girme testi (yaratık 2,0–2,9 m'de, harita forklifti bilmiyor) ve canlı kipin 2,15 m'deki küpü 1,3 sn gizlemesi. Uzaklık solmasıyla ikisi de anlamsızlaşıyor. Gerçek kayıtta 1,6 m içinde bir eşyanın arkasına geçme örneği yok, o durum yalnız simde ölçüldü.

1,6 m içindeki karelerde yanlış kare (birleşik kural):

| Senaryo | Nesne | Kare | Yanlış |
|---|---|---|---|
| Sim `acik` | yaratık | 305 | 36 (30'u eşyaya girişte geç solma) |
| Sim `acik` | bırakılan eşya | 172 | 0 |
| Sim `donbak` | yaratık | 33 | 0 |
| Sim `esya` | yaratık | 177 | 13 |
| Gerçek kayıt | yaratık + iki küp | 1088 | 0 |

Videolar: `sonuc/acik_zemin_sim.mp4` (gerçek z-tampon, birleşik kural, yalnız harita, kuşbakışı), `sonuc/acik_zemin_gercek.mp4`.

Oyun için çıkan öneriler (karar değil): yaratık yalnız açık zeminde dolaşır ve eşyaya ya da duvara girip çıkarken solar. Eşya yalnız açık zemine bırakılır (harita boş, yakında ayak yok). Robot 2 m'den uzaklaşınca bırakılan eşya kaybolur ("yaratık almış"). Sinyal kulesi ArUco açıkça görünürken konur.
