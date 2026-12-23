# 2. Altı geliştirme: kodu yazıldı, görünüşü ayarlanacak

Kullanıcının sözü: "oyunumuz yavan, wiki'ye uygun ve renk katan böyle geliştirmelerden daha yapmak lazım, ama denge önemli". Altısı da kullanıcıya anlatıldı, itiraz gelmedi. Kod projede, C# ve çeviri denetimi temiz. **Ekranda hiç görülmedi.** Senin işin görüntüye bakıp aşağıdaki tarife göre ayarlamak.

Her birinde: önce "iyi hâli" ile karşılaştır, tutmuyorsa "kötüyse" satırındaki değeri değiştir. Üç turda olmazsa "kapatma yolu" ile kapat.

---

## 2.1 Evin gecesi

**Ne:** İş dosyasında yazan ev hâli artık gözle de görülür. Fırtınada şimşek odayı bir an gösterir, gök sonra gürler. Sokakta geçen arabanın farı pencere biçiminde duvarda kayar. Tren geçerken görüntü ve kol çok hafif titrer. Cereyanda mumun alevi ve havadaki toz yana yatar. Gevşek döşeme yalnız ses kalır, çünkü sis varlığın belirmesiyle karışır.

**Sınır:** Işık yalnız karanlığı kaldırır, kameranın kendi görüntüsünü asla aşmaz. Varlık ortadayken yeni ışık başlamaz.

**Kod:** `U/EvGecesi.cs` (zamanlama ve güçler), `Shaders/ARakiOrtam.hlsl` `ARakiEvIsigi` (biçim), `SimulasyonEv.EvIsigi` (simülasyonun lambaları), `TurNesneleri.cs` mum alevi.

**Nerede görülür:** `11d_simsek`, `11e_araba_1`, `11e_araba_2`. Gerçek odada: kayıt tekrarı `-ortam Sokak` ve `-ortam Firtina` (2 saniyede bir çekildiği için şimşeği kaçırabilir, o zaman araba yeter). Cereyan: `-ortam Cereyan`.

**İyi hâli:** Şimşekte oda yarım saniye yumuşak ve mavimsi görünür, beyaz patlama yok, arayüz etkilenmez. Araba ışığı duvarda yumuşak kenarlı, ortası kayıtlı bir pencere gibi durur, zemine inmez. Alev yana yatık ama fitilden kopmuyor.

**Kötüyse:**
- Şimşek fazla → `SimsekCak`'taki güç 0,42 + 0,18 yerine 0,30 + 0,12. Az → en çok 0,55 + 0,10.
- Araba yama gibi → `smoothstep(0.65, 1.0, abs(d))` yerine `0.35, 1.0` ve `EvIsigiGuncelle`'deki 0,30 → 0,22.
- Simülasyonda araba ışığı hiç görünmüyor → nesne başına ışık sınırına takılmıştır, simülasyondakini bırak, gerçek oda yeter.
- Alev fitilden kopuyor → `Yatis` işaretini ve kaydırma yönünü birlikte ters çevir.

**Kapatma yolu:** `TurHissi.EvHaliGuncelle` switch'inde `SimsekCak()` → `EvSesiCal("sart_gok", 0.60f)`, `ArabaGec()` → `EvSesiCal("sart_araba", 0.42f)`.

---

## 2.2 Ofis panosu

**Ne:** Ofisin arka duvarında mantar pano. Doğru teşhis edilen her varlığın karakalem çizimi iğnelenir, yakalanıp teslim edilenin köşesine pirinç mühür gelir. Boş kâğıtlar kaç tür kaldığını sessizce söyler. Tıklanmaz, açıklama yazısı ve kırmızı ip yok.

**Kod:** `OfisSahnesi.PanoKur`, `PanoGuncelle`. Çizimler `Resources/Gorsel/kroki_0..9.jpg` (sıra `YaratikId`, üreten `tools/gorsel_uret/kroki.py`).

**Nerede görülür:** `04_ofis_3b` (dört örnek çizim asılı: Karakoncolos, Ifrit, Barghest, Dullahan, Ifrit mühürlü).

**İyi hâli:** Pano poster, saat ve belgeyle çakışmıyor, monitörün üstünde duruyor. Çizimler seçiliyor ama dikkat çalmıyor.

**Kötüyse:** Kartlar parlak → `_panoCizim` rengi 0,90 → 0,78. Monitör altını kapatıyor → panoyu en çok 2 cm yukarı al (saatin altı 1,625 m). Mühür seçilmiyor → 0,042 → 0,052. Çizimler ters ya da simsiyahsa içe aktarma ayarına bak (`unity/Assets/Editor/GorselIceAktarma.cs`).

---

## 2.3 Kitaba yapışan fotoğraf

**Ne:** Oyuncu bir türü doğru yazıp robotu eve getirdiğinde, o turun en iyi karesi Saha Kitabı'nda o türün sayfasına bantlanır. Kitap zamanla onun kitabı olur. İlerleme sıfırlanınca kitap da boşalır.

**Kod:** `FotoArsivi.KitabaYapistir / KitapFotosu`, `KitapIkiSayfaCiz`.

**Nerede görülür:** `15_kitap_fotografi` (fotoğraf ve el yazısı birlikte).

**İyi hâli:** Fotoğraf yakalama aracının adının altında, ona değmiyor. Sağında el yazısı en çok üç satıra sığıyor. Telefon düzeninde de öyle.

**Kötüyse:** Fotoğraf boyu 176 → 150. El yazısı taşıyorsa boyu 30 → 26.

---

## 2.4 Kadraj ücreti

**Ne:** Varlık 1,35 m'den yakın ve görüntünün ortasındaysa kare +10 SK eder, makro lensle +15. Cesaretin karşılığı, ceza yok. Baskıda "İYİ KADRAJ" yazar, tehlike anında "TEHLİKE ANI" kalır.

**Kod:** `TurOyunu.IyiKadraj`, `Ilerleme.KadrajUcreti`. Görünecek bir şey yok, `11b_foto_baskisi`'ndaki yazıya bak (varlık 1,9 m'de belirdiği için orada "KANIT KARE" normaldir).

---

## 2.5 Ofis her gün biraz başka

**Ne:** Sandalye, kupa ve bitki her iş günü çok az farklı durur. Taşma'dan sonra poster hafif yamuktur. Hiçbir yerde söylenmez.

**Kod:** `OfisSahnesi.GunlukDuzen`. **Nerede görülür:** `04_ofis_3b` ile `04b_ofis_baska_gun` yan yana.

**İyi hâli:** Kupa masada, sandalye kimsenin önünü kapatmıyor, hiçbir şey birbirine girmiyor, poster yamuk ama duvarda.

---

## 2.6 Saha kaseti

**Ne:** Robot, varlık ortadayken kendi küçük kasetine kayıt yapar. Rapor fişinin altında turun en önemli en çok üç anı, 3 saniyelik, sessiz, siyah beyaz, kumlu klipler olarak döner. Dokununca büyür. Diske yazılmaz, yalnız az önce biten turda vardır.

**Kod:** `U/SahaKaseti.cs` (kayıt ve seçim), `Resources/KasetKaydi.shader` (görünüş), `RaporEkrani` (çizim), `StillhouseUygulama.KasetDongusu`.

**Nerede görülür:** `14b_rapor_kaset`. Günlükte `[Kaset] ... kare başına X ms`.

**İyi hâli:** Küçük pencereler siyah beyaz, hafif kumlu, içindeki seçiliyor, görüntü düz duruyor, fişin kâğıt havasını bozmuyor. Kare başına PC'de 4 ms, telefonda 8 ms altı.

**Kötüyse:**
- Baş aşağı → shader'ın başında `i.uv.y` yerine `1.0 - i.uv.y`.
- Simsiyah ya da oda yerine düz renk → `KareAl` kare sonu dışında çağrılıyordur, fotoğraf çekimindeki sırayla karşılaştır (`FotoKareYakalaSonra`).
- Oyun takılıyor → `Aralik` 0,2 → 0,33 ve 256×144 → 192×108.
- Başlık var, klip yok → an geldiğinde 8 kareden az kayıt vardı, `KasetYazsin` koşuluna bak.

**Kapatma yolu:** `KasetKur` içinde `Kaset = null`.

---

## Bilerek yapılmayanlar

- **Her yaratıkta odanın susması:** Karakoncolos'un ayırt edici huyudur, öbürlerine verilirse teşhis bozulur.
- **Bir an görünüp kaybolan siluet:** Changeling ve Barghest'in huylarıyla karışır, bölgeyi de bedava ele verir.
- **Ani bağırarak korkutma, sürekli titreme, ekranı kaplayan efekt:** Ucuz durur, 15 karelik görüntüde mide bulandırır.
- **Kitabın iki katmanı, kule arızası kesintisi, karartılmış belge, masadaki not:** Kullanıcı daha önce eledi.
