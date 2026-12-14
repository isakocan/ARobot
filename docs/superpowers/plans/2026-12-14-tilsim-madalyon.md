# Yeni Tılsım Madalyonu Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Sol üstteki Tılsım simgesini konseptteki gümüş hayalet madalyonunun sade 3B modeline çevirmek; yakınlığa göre sönük → soluk mavi → mavi/mor → kızıl ışıma ve duman/kıvılcım/alev efektleri eklemek.

**Architecture:** Python (Mac) konsept görselinden siluet, yükseklik, normal ve ışıma haritaları çıkarıp kabartma GLB üretir; tarayıcı önizlemesiyle Bilal onaylar. Unity'de saf bir `TilsimGorunum` sınıfı yakınlıktan renk/efekt değerlerini hesaplar, `RobotOnu` HUD kamerası eski oktahedron yerine madalyonu ve parçacıkları çizer. Unity denemesini İsa Windows'ta yapar.

**Tech Stack:** Python 3.11 (numpy, opencv-python-headless, pillow, trimesh, pytest), three.js (önizleme, CDN), Unity 6000.3.26f1 URP + glTFast 6.21.

**Spec:** `docs/superpowers/specs/2026-12-14-tilsim-madalyon-design.md`

## Global Constraints
- **Hiçbir şey commit edilmez** (Bilal istedi). Görevlerde commit adımı yok.
- Girdi: `tools/gorsel_pilot/resimler/tilsim/konsept_4asama.jpg` (2000×2000, 4 çeyrek: sol üst sönük, sağ üst soluk mavi, sol alt mavi/mor, sağ alt kızıl; her çeyreğin altında etiket yazısı var).
- Python ortamı: `tools/gorsel_pilot/.venv` (gitignore'da), `/opt/homebrew/bin/python3.11` ile kurulur. Komutlar `tools/gorsel_pilot` içinden.
- Ekranda 104×104 pt (`StillhouseArayuz.cs:1871`), kaynak 192×192 RenderTexture, HUD katmanı 28 (`RobotOnu.TilsimHudKatman`).
- Model: en büyük boyut 0,19 Unity birimi, ~4–9 bin üçgen, dokular 512 px.
- Renk geçişi kesintisiz: ≤0,20 ışıma yok · 0,35 soluk mavi · 0,60 mavi/mor · ≥0,85 kızıl.
- Efekt eşikleri: duman ≥0,30 · kıvılcım ≥0,55 · alev/kor ≥0,85. Toplam parçacık < 50.
- Madalyon tam dönmez, hafif sallanır. Ses, titreşim ve `TurOyunu.Sensorler` mantığı değişmez. Ofisteki `tilsim.glb` değişmez.
- Bu Mac'te Unity yok: Unity görevleri derlenmeden yazılır, İsa'nın deneme listesiyle teslim edilir.

## Review Focus
1. Siluet maskesine granit arka plan ya da etiket yazısı karışması → maske kenara değmemeli, etiket bandı maskede olmamalı (Task 1 testi).
2. 104 pt'de sönük aşamada madalyonun karanlık arka planda kaybolması → HUD ışığı sönükte de metal kenarları seçtirmeli (Task 5 İsa listesi, madde 2).
3. `Tilsim01` 0–1 dışına çıkarsa (ör. 1,15 hedefi lerp öncesi) renk/oran fonksiyonları taşmamalı → girdiler sıkıştırılır (Task 4 testi).
4. Robot bozulunca (`Tilsim01 = 0`) parçacıklar anında kesilmeli, havada asılı kalmamalı (Task 5 İsa listesi, madde 4).
5. glTFast'in kendi malzemesi ışıma haritasını yok sayarsa madalyon hiç ışımaz → malzeme kodla URP Lit'e değiştirilir (Task 5).

---

### Task 1: Ortam, çeyrek kesme ve siluet maskesi

**Files:**
- Create: `tools/gorsel_pilot/tilsim/tilsim_hazirla.py`
- Test: `tools/gorsel_pilot/tilsim/test_tilsim.py`

**Interfaces:**
- Produces: `ceyrek(img: np.ndarray, i: int) -> np.ndarray` (i: 0 sönük, 1 soluk mavi, 2 mavi/mor, 3 kızıl; etiket bandı kesilmiş, madalyonu ortalayan kare BGR) · `siluet(rgb: np.ndarray) -> np.ndarray[bool]` · `KONSEPT: Path`

- [ ] **Step 1: Ortamı kur**
Run: `cd tools/gorsel_pilot && /opt/homebrew/bin/python3.11 -m venv .venv && .venv/bin/pip install numpy opencv-python-headless pillow trimesh pytest`
Expected: kurulum hatasız biter.

- [ ] **Step 2: Testleri yaz**
```python
def test_ceyrekler_ayni_boyutta_kare():
    img = cv2.imread(str(KONSEPT))
    c = [ceyrek(img, i) for i in range(4)]
    assert all(x.shape == c[0].shape for x in c) and c[0].shape[0] == c[0].shape[1]

def test_siluet_ortayi_kapsar_kenara_degmez():
    m = siluet(ceyrek(cv2.imread(str(KONSEPT)), 0))
    h, w = m.shape
    assert m[h // 2, w // 2]
    assert not m[0, :].any() and not m[-1, :].any() and not m[:, 0].any() and not m[:, -1].any()
    assert 0.25 < m.mean() < 0.70
```

- [ ] **Step 3: Testlerin düştüğünü gör**
Run: `.venv/bin/python -m pytest tilsim/test_tilsim.py -v` → FAIL (ImportError).

- [ ] **Step 4: Uygula**
`ceyrek`: 1000×1000 çeyreği al, alttaki etiket bandını at, madalyonu ortalayan sabit bir kare kırp (dört çeyrekte aynı kutu; kutuyu sönük çeyrekte ölç, hata ayıklama için `tilsim/cikti/ceyrek0.png` yaz). `siluet`: OpenCV GrabCut, dikdörtgen başlangıç; en büyük bağlı bileşen, delikler doldurulur. Üstteki örgü ip maskeden çıkar, ip boncukları ve alev çerçevenin tepesi kalabilir.

- [ ] **Step 5: Testlerin geçtiğini gör** → PASS. `tilsim/cikti/siluet.png`'ye bakıp granit karışmadığını gözle doğrula.

### Task 2: Yükseklik, normal ve ışıma haritaları + renk durakları

**Files:**
- Modify: `tools/gorsel_pilot/tilsim/tilsim_hazirla.py`
- Test: `tools/gorsel_pilot/tilsim/test_tilsim.py`

**Interfaces:**
- Consumes: Task 1'in `ceyrek`, `siluet`.
- Produces: `yukseklik(rgb, maske, boyut: int) -> np.ndarray[float32]` (0–1, maske dışı 0) · `normal_haritasi(yuk: np.ndarray, guc: float) -> np.ndarray[uint8 RGB]` · `isima(sonuk, parlak, maske) -> np.ndarray[float32]` (0–1) · `renk_duraklari(ceyrekler) -> dict` (`{"soluk_mavi":[r,g,b], "mavi_mor":[...], "kizil":[...]}`, 0–1) · `hazirla(cikti: Path) -> None` (512 px `albedo.png`, `normal.png`, `isima.png`, `maske.png`, `yukseklik.npy` ve `renkler.json` yazar).

- [ ] **Step 1: Testleri yaz** (ortak fixture: `c = [ceyrek(img, i) for i in range(4)]`, `m = siluet(c[0])`, `y = yukseklik(c[0], m, 128)`; Task 3 testleri de bunu kullanır)
```python
def test_yukseklik_maske_disinda_sifir_icinde_aralikta(): # boyut=128
    assert y[~m].max() == 0 and 0.0 <= y.min() and y.max() <= 1.0 and y[m].std() > 0.05

def test_isima_mavi_ceyrekte_hayalet_bolgesinde_yuksek():
    i = isima(c[0], c[2], m)
    assert i[m].mean() > i[~m].mean() and i.max() > 0.5

def test_renk_duraklari_ton_sirasi():
    r = renk_duraklari(c)
    assert r["soluk_mavi"][2] > r["soluk_mavi"][0]        # mavi baskın
    assert r["mavi_mor"][2] > r["mavi_mor"][1]
    assert r["kizil"][0] > r["kizil"][2]                   # kırmızı baskın
```

- [ ] **Step 2: Düştüğünü gör** → FAIL.

- [ ] **Step 3: Uygula**
`yukseklik`: gri ton → bulanıklaştır (σ≈1,5 px, 512 ölçeğinde) → maske içinde 0–1'e normalle → siluet kenarından 6 px içeri yumuşak düşüş. `isima`: `parlak` ile `sonuk` arasındaki HSV doygunluk+parlaklık farkı, maske içi, 0–1 normal, hafif bulanık. `renk_duraklari`: her parlak çeyrekte ışıma maskesinin en üst %10'luk piksellerinin medyan rengi. `albedo`: sönük çeyrek, maske dışı saydam. `normal_haritasi`: Sobel eğimlerinden tanjant uzayı normal.

- [ ] **Step 4: Geçtiğini gör** → PASS. `tilsim/cikti/` içindeki PNG'lere gözle bak.

### Task 3: Kabartma mesh ve GLB

**Files:**
- Create: `tools/gorsel_pilot/tilsim/tilsim_mesh.py`
- Test: `tools/gorsel_pilot/tilsim/test_tilsim.py`
- Output: `unity/Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon.glb`, aynı klasöre `tilsim_madalyon_albedo.png`, `tilsim_madalyon_normal.png`, `tilsim_madalyon_isima.png`

**Interfaces:**
- Consumes: Task 2'nin `yukseklik.npy`, `maske.png`, `albedo.png`, `normal.png`, `isima.png`.
- Produces: `kabartma(yuk: np.ndarray, maske: np.ndarray, izgara: int = 64, cap: float = 0.19, kabartma_m: float = 0.012, kalinlik: float = 0.008) -> trimesh.Trimesh` (UV'li, ön yüz +Z'ye bakar, merkez orijinde) · `glb_yaz(mesh, albedo_png: Path, hedef: Path) -> None` · komut: `.venv/bin/python tilsim/tilsim_mesh.py` tüm çıktıları üretir.

- [ ] **Step 1: Testleri yaz**
```python
def test_kabartma_boyut_ve_ucgen():
    mesh = kabartma(y, m)
    assert 4000 <= len(mesh.faces) <= 9000
    assert abs(max(mesh.extents[:2]) - 0.19) < 1e-3 and mesh.extents[2] <= 0.021
    assert mesh.visual.uv.min() >= 0 and mesh.visual.uv.max() <= 1

def test_glb_geri_okunur(tmp_path):
    glb_yaz(kabartma(y, m), ALBEDO, tmp_path / "t.glb")
    assert len(trimesh.load(tmp_path / "t.glb", force="mesh").faces) > 0
```

- [ ] **Step 2: Düştüğünü gör** → FAIL.

- [ ] **Step 3: Uygula**
64×64 ızgara; üç köşesi maskede olan hücrelerden ön yüz (z = kalinlik/2 + yuk·kabartma_m), aynı ızgaradan düz arka yüz (−kalinlik/2), siluet kenarı boyunca yan duvar. UV ızgaradan. `glb_yaz` albedoyu base color dokusu olarak gömer; normal ve ışıma PNG'leri ayrıca Unity klasörüne kopyalanır.

- [ ] **Step 4: Geçtiğini gör** → PASS; komutu çalıştır, Unity klasöründe 4 dosya oluştuğunu `ls` ile doğrula.

### Task 4: Tarayıcı önizlemesi ve Bilal onayı

**Files:**
- Create: `tools/gorsel_pilot/tilsim/onizleme.html`

**Interfaces:**
- Consumes: Task 3'ün GLB ve PNG'leri, Task 2'nin `renkler.json`.

- [ ] **Step 1: Uygula**
three.js (CDN modülü): koyu zemin, 192×192 ve büyütülmüş iki görünüm yan yana; GLB + normal + ışıma (emissiveMap); kaydırıcı `t` 0–1. Renk/şiddet ve efekt oranları Global Constraints'teki duraklarla, `renkler.json` renkleriyle. Titreme ve sallanma `RobotOnu.TilsimGuncelle`'deki formüllerle. Basit `Points` parçacıkları: duman (gri-mavi, yavaş yükselen), kıvılcım (mavi, kısa ömürlü), alev/kor (turuncu, yükselen).

- [ ] **Step 2: Doğrula**
Run: `cd tools/gorsel_pilot && .venv/bin/python -m http.server 8771` (arka planda), yerleşik tarayıcıda `http://localhost:8771/tilsim/onizleme.html`. Konsol hatası yok; t = 0 / 0,4 / 0,7 / 1'de ekran görüntüsü al, dört konsept çeyreğine benzediğini gözle kontrol et.

- [ ] **Step 3: Dur, Bilal'e göster.** Görünüm onaylanana kadar Unity görevlerine geçme; istenen değişiklikleri Task 1–4'te yap.

> **Durum (2026-12-14):** Task 1–4 bitti, önizleme onaylandı. Önizleme sırasında tasarım değişti (bkz. spec "Son kararlar"): yüzey boyanmaz, shader ateşi, sakin mavi parıltı, titreme yok, hayaletsiz ortalanmış canavar. Task 5 bu kararlarla uygulandı; ayrıntı ve deneme listesi `docs/tilsim-madalyon-isa.md`. Aşağıdaki Task 5 metni ilk plandır, uygulanan hâli değil.

### Task 5: Unity — `TilsimGorunum`, HUD madalyonu ve efektler

**Files:**
- Create: `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/TilsimGorunum.cs`
- Create: `unity/Assets/_Project/Tests/PlayMode/TilsimGorunumTests.cs`
- Modify: `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/StillhouseGorsel.cs:11-24` (`StillhouseVarliklar` alanları)
- Modify: `unity/Assets/Editor/StillhouseSahneKurucu.cs:254-257` (bağlama, normal haritası içe aktarma ayarı)
- Modify: `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/RobotOnu.cs:33-212` (`TilsimHudKur`, `TilsimGuncelle`)
- Create: `tools/gorsel_pilot/tilsim/ISA_DENEME.md`

**Interfaces:**
- Consumes: Task 3'ün dosyaları, Task 2'nin `renkler.json` değerleri (sabit olarak kopyalanır).
- Produces: `public static class TilsimGorunum { static Color IsimaRengi(float t); static float IsimaSiddeti(float t); static Vector3 EfektOranlari(float t); }` (x duman, y kıvılcım, z alev/kor; her biri 0–1) · `StillhouseVarliklar.tilsimHudModel (GameObject)`, `tilsimNormal`, `tilsimIsima (Texture2D)`.

- [ ] **Step 1: PlayMode testlerini yaz**
```csharp
[Test] public void Sonukte_isima_yok() => Assert.AreEqual(0f, TilsimGorunum.IsimaSiddeti(0.15f));
[Test] public void Siddet_artarak_gider() { Assert.Less(TilsimGorunum.IsimaSiddeti(0.35f), TilsimGorunum.IsimaSiddeti(0.6f)); Assert.Less(TilsimGorunum.IsimaSiddeti(0.6f), TilsimGorunum.IsimaSiddeti(1f)); }
[Test] public void Kritikte_kizil() { var c = TilsimGorunum.IsimaRengi(0.9f); Assert.Greater(c.r, c.b); }
[Test] public void Soluk_mavide_mavi() { var c = TilsimGorunum.IsimaRengi(0.35f); Assert.Greater(c.b, c.r); }
[Test] public void Efekt_esikleri() { Assert.AreEqual(Vector3.zero, TilsimGorunum.EfektOranlari(0.29f)); Assert.Greater(TilsimGorunum.EfektOranlari(0.4f).x, 0f); Assert.AreEqual(0f, TilsimGorunum.EfektOranlari(0.5f).y); Assert.Greater(TilsimGorunum.EfektOranlari(0.9f).z, 0f); }
[Test] public void Aralik_disi_sikistirilir() { Assert.AreEqual(TilsimGorunum.IsimaSiddeti(1f), TilsimGorunum.IsimaSiddeti(1.4f)); Assert.AreEqual(Vector3.zero, TilsimGorunum.EfektOranlari(-0.2f)); }
```

- [ ] **Step 2: `TilsimGorunum` uygula**
Girdi `Mathf.Clamp01`. Renk: ≤0,35 soluk mavi, 0,35→0,60 soluk mavi→mavi/mor, 0,60→0,85 mavi/mor→kızıl, ≥0,85 kızıl (`renkler.json` değerleri; yedek: (0.62,0.85,0.95), (0.42,0.36,1.0), (1.0,0.30,0.08)). Şiddet: ≤0,20 → 0, 0,35 → 0,6, 0,60 → 1,2, 1 → 2,0, aralarda doğrusal (önizlemede ayarlandı). Efekt oranları: her biri kendi eşiğinden 1'e doğrusal.

- [ ] **Step 3: Varlık bağlama**
`StillhouseVarliklar`'a üç alan; `StillhouseSahneKurucu` bunları `Model("Esyalar/tilsim_madalyon")` ve `Doku(...)` ile doldurur, `tilsim_madalyon_normal.png`'nin `TextureImporter.textureType`'ını `NormalMap` yapar.

- [ ] **Step 4: `RobotOnu` HUD**
`TilsimHudKur`: kafes, kristal ve cam kaldırılır; `V.tilsimHudModel` örneklenir (yoksa eski kafes yedek kalır), tüm renderer'lar katman 28, malzeme kodla URP Lit (`_BaseMap` GLB dokusu, `_Metallic` 0.85, `_Smoothness` 0.6, `_BumpMap` normal, `_EmissionMap` ışıma, `_EMISSION` açık). Üç küçük `ParticleSystem` (URP Particles/Unlit, katman 28, `maxParticles` 16, dokular `StillhouseGorsel.Yuvarlak` / `Kivilcim`). HUD ışığı sönükte de kenarları seçtirecek kadar kalır.
`TilsimGuncelle`: titreme (`titX/titY`) ve nabız formülleri aynen; kafes dönüşü yerine sallanma: Z ekseni `sin(_tilsimSalinim)·(2° + t·10°)`, Y ekseni `sin(zaman·0,7)·8°`. Her karede `_EmissionColor = IsimaRengi(t)·IsimaSiddeti(t)`, parçacık `emission.rateOverTime` = oran × (duman 6, kıvılcım 10, alev 14). `aktif` false ya da `t == 0` iken üretim durur ve mevcut parçacıklar `Clear()` edilir.

- [ ] **Step 5: İsa için deneme listesi yaz (`ISA_DENEME.md`)**
1) Sahne kurucuyu çalıştır, `[StillhouseSahneKurucu] model yok` uyarısı çıkmamalı. 2) Sönükte madalyon karanlıkta seçiliyor mu? 3) Bölgeye yaklaş: mavi → mor → kızıl geçişi ve duman/kıvılcım/alev sırası. 4) Robot bozulunca efektler hemen kesiliyor mu? 5) Telefonda kare hızı eskisinden düşük mü? 6) PlayMode `TilsimGorunumTests` yeşil mi?

- [ ] **Step 6: Bilal'e teslim**
Değişen dosyaların listesi ve önce/sonra kod özeti (Genel Kurallar: kod değişikliği gösterimi). Commit yok.
