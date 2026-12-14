# Yeni Tılsım madalyonu: Unity'ye ekleme ve deneme (İsa için)

Sol üstteki eski kristal-pirinç tılsımın yerine konseptten üretilmiş gümüş bir madalyon geldi.
Kod ve dosyalar hazır. Bilal'in Mac'inde Unity olmadığı için **Unity'de hiç açılıp denenmedi**. Bu notla sen deneyeceksin.

## Nasıl görünüyor

- **Sakin (yaratık yok):** madalyon gümüş, hareketsiz. Etrafında yavaşça nefes alan mavi bir ışık ve kenarda yanıp sönen küçük mavi parıltılar var. Ateş yok.
- **Yaklaştıkça:** madalyonun arkasından ateş yükselir. Renk soluk mavi → mavi/mor → kızıl. Mor aşamada kıvılcımlar, kızılda korlar kopar.
- **Madalyon hiç titremez, dönmez.** Yalnız ışık ve ateş kıpırdar (Bilal böyle seçti).
- Ortadaki büyük canavar ortalandı ve büyütüldü, yan hayaletler çıkarıldı (küçük ekranda okunsun diye).

Hedef görünüm (tarayıcı önizlemesinden): `tools/gorsel_pilot/tilsim/cikti/onizleme_4asama_sade.png`
Konsept: `tools/gorsel_pilot/resimler/tilsim/konsept_4asama.jpg`

Önizlemeyi kendin de açabilirsin (Python 3 yeter, kaydırıcıyla yakınlığı değiştirirsin):

```
cd tools/gorsel_pilot
python -m http.server 8771
```

Tarayıcıda `http://localhost:8771/tilsim/onizleme.html`. Unity'deki görüntü buna benzemeli.

## Neler eklendi / değişti

| Dosya | Ne |
|---|---|
| `unity/Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon.glb` | Madalyon modeli (7032 üçgen, 19 cm boy) |
| `.../Esyalar/tilsim_madalyon_albedo.png`, `_normal.png`, `_isima.png` | Madalyonun dokuları |
| `.../Esyalar/tilsim_madalyon_hale.png`, `_isi.png`, `_kenar.json` | Hale, ateşin ısı haritası, kenar noktaları |
| `unity/Assets/_Project/Shaders/StillhouseTilsimEfekt.shader` | **Yeni shader** `ARaki/TilsimEfekt`: ateş + hale + parçacıklar |
| `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/TilsimMadalyon.cs` | **Yeni**: madalyonu kurar ve her kare günceller; `TilsimGorunum` = renk/eşik hesapları |
| `.../Uygulama/RobotOnu.cs` | `TilsimHudKur` yeni madalyonu kurar; varlıklar yoksa eski kristale döner |
| `.../Uygulama/StillhouseGorsel.cs` | `StillhouseVarliklar`'a 6 yeni alan (`tilsim...`) |
| `.../Uygulama/StillhouseArayuz.cs` | Yeni madalyon varken eski yuvarlak çelik yuva ve aura çizilmez |
| `unity/Assets/Editor/StillhouseSahneKurucu.cs` | Yeni alanları bağlar, `tilsim_madalyon.mat` malzemesini oluşturur |
| `unity/Assets/_Project/Tests/PlayMode/TilsimTests.cs` | 8 test |

`RobotOnu.cs` içindeki asıl değişiklik:

Önce (kristal kafes her zaman kuruluyordu):
```csharp
_hudMadalyon.localPosition = Vector3.zero;

var lit = V != null && V.lit != null ? V.lit : Shader.Find("Universal Render Pipeline/Lit");
// ... kristal çekirdek, pirinç kafes, cam ...
```

Sonra:
```csharp
_hudMadalyon.localPosition = Vector3.zero;

if (TilsimMadalyon.Hazir(V))
{
    _tilsim = TilsimMadalyon.Kur(_hudMadalyon, TilsimHudKatman, V);
    kamGo.transform.localPosition = new Vector3(0f, 0f, -0.42f);   // ateşin tepesi de kadraja girsin
}
else
{
    Debug.LogWarning("[RobotOnu] Tılsım madalyonu varlıkları bağlı değil ...");
    EskiTilsimGeometrisi(V);   // eski kristal kod olduğu gibi buraya taşındı
}
```

`TilsimGuncelle` de yeni madalyon varsa yalnız `_tilsim.Guncelle(tilsim01, aktif)` çağırır (titreme/dönme yok).

## Adım adım deneme

1. **Dalı çek, Unity'yi aç.** İçe aktarmanın bitmesini bekle (GLB'yi glTFast alır). Console'da kırmızı derleme hatası olmamalı.
   - Hata varsa büyük ihtimalle `TilsimMadalyon.cs` ya da shader'dadır (bu kod hiç derlenmedi). Hatayı Bilal'e at.
   - Yeni dosyaların `.meta` dosyaları commit'te yok (Unity'siz üretildi). Unity onları şimdi oluşturur; denemeden sonra bunları commit'le ki GUID'ler sabitlensin.
2. **Menüden `ARaki > Sahne > Stillhouse`'u çalıştır.** Bu yeni alanları bağlar ve `Esyalar/tilsim_madalyon.mat` dosyasını oluşturur.
   - Console'da `[StillhouseSahneKurucu] ... yok: tilsim...` uyarısı çıkmamalı.
   - Bu adımı atlarsan oyun bozulmaz: eski kristal tılsım çizilir, Console'da `[RobotOnu] Tılsım madalyonu varlıkları bağlı değil` uyarısı görürsün.
3. **Testler:** `Window > General > Test Runner > PlayMode > TilsimTests`. 8 testin hepsi geçmeli.
4. **Oyunda bak (Play):** sol üst köşe. Kontrol listesi:
   - [ ] Madalyonun **ön yüzü** görünüyor (düz gri arka yüz değil) ve **ayna değil**: canavarın kafası önizlemedeki gibi sol üst tarafta.
   - [ ] Sakinken: ateş yok, mavi hale nefes alıyor, kenarda küçük parıltılar var.
   - [ ] Yaratığa yaklaşınca ateş arkadan yükseliyor: mavi → mor → kızıl. Ateşin dilleri madalyonun **kenarıyla hizalı** (kaymış değil).
   - [ ] Mor aşamada kıvılcım, kızılda kor kopuyor.
   - [ ] Madalyon hiç titremiyor/dönmüyor.
   - [ ] Robot bozulunca / tılsım kapanınca (`aktif = false`) parçacıklar havada asılı kalmıyor.
   - [ ] Küçük boyutta (PC 104 pt, telefonda 125 pt) madalyon karanlık oda görüntüsü üstünde seçilebiliyor.
5. **Telefon derlemesi (Android):** aynı listeye bir de şunu ekle: shader **pembe/mor kare** görünmüyor. Pembe çıkıyorsa shader telefonda derlenmemiştir.

## Sorun çıkarsa

| Ne görüyorsun | Muhtemel neden | Ne yap |
|---|---|---|
| Madalyonun düz arka yüzü görünüyor | İçe aktarıcı eksenleri beklenenden farklı çevirdi | `TilsimMadalyon.Insa` sonunda `transform.localRotation` satırında 180° koşulunu tersine çevir |
| Madalyon ayna gibi (canavar ters tarafta) ya da ateş/hale kenarla hizasız | Aynı sebep, X ekseni | `Insa` içindeki `xIsaret` işaretini tersine çevir |
| Madalyon çok karanlık | HUD'da yansıyacak ortam az | `tilsim_madalyon.mat` → Metallic'i düşür (0,6 → 0,3) ya da `RobotOnu`'daki `HudAnaIsik` gücünü artır |
| Ateş hiç yok / pembe kare | Shader derlenmedi ya da bağlanmadı | Console'a bak; `StillhouseVarliklar.tilsimEfekt` boş mu kontrol et |
| Ateş kare bir çerçeve gibi | Isı haritası sRGB okunuyor | `tilsim_madalyon_isi.png` içe aktarma: sRGB kapalı, Wrap Clamp olmalı (sahne kurucusu ayarlar) |
| Renkler soluk ya da fazla | Unity ışık birimi önizlemeden farklı | `TilsimMadalyon.cs` başındaki `RenkliIsikGucu`, `TilsimGorunum.HaleSiddeti` / `YuzeyIsima` |
| Ateş çok kısa ya da uzun | | Shader'da `f = h * (0.55 + 1.0 * _Guc) ...` satırındaki `1.0` |

Bütün eşikler (ateş ne zaman başlar, renk ne zaman döner) `TilsimGorunum` sınıfında, önizlemeyle aynı sayılarla.

## Model nasıl yeniden üretilir

Unity tarafında elle düzenleme yok; her şey konsept resminden Python ile üretilir:

```
cd tools/gorsel_pilot
python3.11 -m venv .venv
.venv/bin/pip install numpy opencv-python pillow trimesh scipy pytest
.venv/bin/python -m pytest tilsim/test_tilsim.py -q      # 33 test
.venv/bin/python tilsim/tilsim_mesh.py                   # GLB + dokular -> Unity Esyalar klasörüne yazar
```

Windows'ta `.venv/bin/python` yerine `.venv\Scripts\python`.

Tasarım ve kararlar: `docs/superpowers/specs/2026-12-14-tilsim-madalyon-design.md`
