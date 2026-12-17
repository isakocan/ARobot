# 2. Altı geliştirme

Kullanıcının sözü: "oyunumuz yavan, wiki'ye uygun ve renk katan böyle geliştirmelerden daha yapmak lazım, ama denge önemli". Altısı da kullanıcıya anlatıldı, itiraz gelmedi. Tasarım kararları verildi, kod aşağıda hazır. Satır numaraları 17 Ara'ya ait, kaymış olabilir, işlev adıyla ara.

Yazım sırası: 2.1 → 2.5 (denemeler arkada koşarken), sonra 2.6. Her biri bitince `hizli_kontrol.sh` + commit. Derleme hepsi için bir kez (`3-son-derleme-ve-kurulum.md`).

---

## 2.1 Evin gecesi

**Ne:** İş dosyası "bu gece fırtına var", "araba farları duvarda gezinir", "arkadan tren geçer", "hep bir esinti dolaşır" diyor ama şimdilik yalnız sesi var. Artık gözle de görünecek. Şimşek odayı bir an gösterir, gök sonra gürler. Araba geçerken pencere biçimli bir ışık duvarda kayar. Tren geçerken görüntü ve kol çok hafif titrer. Cereyanda mumun alevi ve havadaki toz yana yatar. Döşeme yalnız ses kalır (sis, varlığın belirmesiyle karışır).

**Değişmez sınır:** Işık yalnız karanlığı kaldırır, hiçbir yerde kameranın kendi görüntüsünü aşmaz. Varlık ortadayken yeni ışık başlamaz (`EvHaliGuncelle` zaten `!Gergin` iken çalışır).

### a) `unity/Assets/_Project/Shaders/ARakiOrtam.hlsl`

`ARakiFenerMaske`'den sonra, `ARakiFenerIsik`'ten önce ekle:

```hlsl
// Evin gecesi (EvGecesi.cs): x şimşek, y geçen arabanın far gücü, z ekrandaki yatay yeri, w yarı genişliği.
// Yalnız karanlığı kaldırır: sonuç hiçbir yerde kameranın kendi görüntüsünü geçmez.
float4 _ARakiEvIsigi;
float ARakiEvIsigi(float2 suv)
{
    float ufuk = (_ARakiUfuk > 0.01) ? _ARakiUfuk : 0.55;
    // Far pencereden duvara vurur: hafif eğik, yumuşak kenarlı, ortasında pencere kayıtlarının gölgesi
    float d = (suv.x - _ARakiEvIsigi.z) / max(_ARakiEvIsigi.w, 0.02) + (suv.y - ufuk) * 0.8;
    float en = (1.0 - smoothstep(0.65, 1.0, abs(d))) * (1.0 - 0.70 * exp(-d * d * 90.0));
    float boy = smoothstep(ufuk - 0.05, ufuk + 0.06, suv.y) * (1.0 - smoothstep(ufuk + 0.34, ufuk + 0.50, suv.y));
    float kayit = (suv.y - ufuk - 0.22) * 22.0;
    boy *= 1.0 - 0.70 * exp(-kayit * kayit);
    return saturate(_ARakiEvIsigi.x + _ARakiEvIsigi.y * en * boy);
}
```

`ARakiFenerIsik`'in son satırını (`return lerp(ortam, ...)`) şununla değiştir:

```hlsl
    float3 isik = lerp(ortam, float3(1.0, 1.0, 1.0), ARakiFenerMaske(suv, z) * _ARakiFenerAcik);
    float3 ev = (_ARakiEvIsigi.x > 0.01) ? float3(0.86, 0.93, 1.00) : float3(1.00, 0.93, 0.80);   // şimşek soğuk, araba sıcak
    return lerp(isik, max(isik, ev), ARakiEvIsigi(suv));
```

`ARakiSis`'in dönüşüne çarpan ekle: `... * SIS_GUCU * (1.0 - 0.85 * saturate(_ARakiEvIsigi.x + 0.3 * _ARakiEvIsigi.y));`

`smoothstep`'in kenarlarını ters verme (küçükten büyüğe), telefonun derleyicisinde tanımsızdır.

### b) Yeni dosya `U/EvGecesi.cs`

```csharp
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Evin o geceki hâli gözle de görülür: fırtınada şimşek odayı bir an gösterir, sokaktan geçen arabanın farı duvarda
    /// kayar, uzaktan geçen tren robotu titretir, cereyan mumun alevini ve havadaki tozu yana yatırır. Yalnız karanlığı
    /// kaldırır, kamera görüntüsüne parlaklık eklemez. Varlık ortadayken başlamaz.
    /// </summary>
    public sealed partial class TurOyunu
    {
        static readonly int EvIsigiId = Shader.PropertyToID("_ARakiEvIsigi");

        /// <summary>Simülasyon evi aynı ışığı kendi lambalarıyla kurar: şimşek, araba farının yönü (dünya, derece) ve gücü.</summary>
        public float Simsek01 { get; private set; }
        public float ArabaYonu { get; private set; }
        public float Araba01 { get; private set; }

        float _simsekT = -1f, _simsekGuc, _gokBekle = -1f, _gokSes;
        float _arabaT = -1f, _arabaBas, _arabaYon;
        float _trenT = -1f;
        int _trenVurus;

        void EvGecesiSifirla()
        {
            _simsekT = _gokBekle = _arabaT = _trenT = -1f;
            Simsek01 = Araba01 = 0f;
            YerAleti.Esinti = Vector3.zero;
            Shader.SetGlobalVector(EvIsigiId, Vector4.zero);
        }

        /// <summary>Gerçek şimşek gibi: hızla çakar, bir an söner, ikinci kez daha zayıf çakıp yumuşakça kaybolur.</summary>
        static float SimsekEgrisi(float t)
        {
            if (t < 0f || t > 0.62f) return 0f;
            if (t < 0.03f) return t / 0.03f;
            if (t < 0.09f) return 1f;
            if (t < 0.15f) return Mathf.Lerp(1f, 0.25f, (t - 0.09f) / 0.06f);
            if (t < 0.20f) return Mathf.Lerp(0.25f, 0.85f, (t - 0.15f) / 0.05f);
            if (t < 0.26f) return 0.85f;
            float k = 1f - (t - 0.26f) / 0.36f;
            return 0.85f * k * k;
        }

        void SimsekCak()
        {
            _simsekT = 0f;
            _simsekGuc = 0.42f + (float)_rng.NextDouble() * 0.18f;
            _gokBekle = 0.5f + (float)_rng.NextDouble() * 1.1f;          // yakın gök hemen, uzak gök geç ve kısık gürler
            _gokSes = Mathf.Lerp(0.68f, 0.46f, (_gokBekle - 0.5f) / 1.1f);
        }

        void ArabaGec()
        {
            EvSesiCal("sart_araba", 0.42f);
            var k = Camera.main;
            _arabaBas = k != null ? k.transform.eulerAngles.y : Kaynak.Yaw;
            _arabaYon = _rng.NextDouble() < 0.5 ? -1f : 1f;
            _arabaT = 0f;
        }

        void TrenGec()
        {
            EvSesiCal("sart_tren", 0.50f);
            _trenT = 0f;
            _trenVurus = 0;
        }

        /// <summary>Geliştirici denemesi: iş dosyasını beklemeden şimşek, araba ya da tren.</summary>
        public void DenemeEvIsigi(OrtamSarti s)
        {
            if (s == OrtamSarti.Firtina) SimsekCak();
            else if (s == OrtamSarti.Sokak) ArabaGec();
            else if (s == OrtamSarti.Tren) TrenGec();
        }

        void EvIsigiGuncelle(float dt)
        {
            if (_simsekT >= 0f)
            {
                _simsekT += dt;
                Simsek01 = SimsekEgrisi(_simsekT) * _simsekGuc;
                if (_simsekT > 0.62f) { _simsekT = -1f; Simsek01 = 0f; }
            }
            if (_gokBekle > 0f && (_gokBekle -= dt) <= 0f) EvSesiCal("sart_gok", _gokSes);

            // Geçen araba: sesin en yakın olduğu 2,2. saniyenin iki yanında ışık duvarda bir uçtan öbürüne kayar
            float guc = 0f, x = 0.5f;
            if (_arabaT >= 0f)
            {
                _arabaT += dt;
                float t = (_arabaT - 1.1f) / 2.2f;
                if (t > 1f) _arabaT = -1f;
                else if (t > 0f)
                {
                    ArabaYonu = _arabaBas + _arabaYon * Mathf.Lerp(-58f, 58f, Mathf.SmoothStep(0f, 1f, t));
                    guc = 0.30f * Mathf.Sin(Mathf.PI * t);
                }
            }
            Araba01 = guc;
            var kam = Camera.main;
            if (guc > 0f && kam != null)
            {
                float fark = Mathf.DeltaAngle(kam.transform.eulerAngles.y, ArabaYonu);
                if (Mathf.Abs(fark) < 80f) x = 0.5f + 0.5f * Mathf.Tan(fark * Mathf.Deg2Rad) / (Mathf.Tan(kam.fieldOfView * 0.5f * Mathf.Deg2Rad) * kam.aspect);
                else guc = 0f;   // ışık arkadaki duvarda
            }

            if (_trenT >= 0f)
            {
                _trenT += dt;
                float d = (_trenT - 3.9f) / 1.5f;
                Sarsinti = Mathf.Max(Sarsinti, 0.10f * Mathf.Exp(-d * d));   // 0,15'i geçmez: üstü farı titretir
                if (_trenVurus < 3 && _trenT > 3.0f + _trenVurus * 0.9f) { _trenVurus++; Titresim?.Invoke(0.16f, 0.04f, 0.24f); }
                if (_trenT > 7f) _trenT = -1f;
            }

            bool cereyan = Ayar?.Dosya != null && Ayar.Dosya.Ortam == OrtamSarti.Cereyan;
            var esinti = cereyan ? new Vector3(0.16f, 0f, 0.05f) * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 0.35f, 2f)) : Vector3.zero;
            YerAleti.Esinti = esinti;
            if (_efekt != null) _efekt.Esinti = esinti;

            Shader.SetGlobalVector(EvIsigiId, new Vector4(Simsek01, guc, x, 0.16f));
        }
    }
}
```

### c) Bağlantılar

- `TurHissi.cs` `HisGuncelle`: `if (Ayar.KuleKurulum) return;` satırından **önce** `EvIsigiGuncelle(dt);`
- `TurHissi.cs` `HisTemizle` sonuna `EvGecesiSifirla();`
- `TurHissi.cs` `EvHaliGuncelle` switch'i: `Firtina` dalında `EvSesiCal("sart_gok", 0.60f)` yerine `SimsekCak()`, `Tren` dalında `TrenGec()`, `Sokak` dalında `ArabaGec()`. `_sartSaati` süreleri aynı kalır.
- `ArEfektleri.cs`: `public Vector3 Esinti;` alanı, `TozCiz` içinde `_toz[i] += (new Vector3(...) + Esinti) * dt;`
- `StillhouseGorsel.cs` `KameraYuzu`: `public float Yatis;` ve `LateUpdate`'in `if`'i içinde dönüşten sonra `if (Yatis != 0f) transform.Rotate(0f, 0f, Yatis, Space.Self);`
- `TurNesneleri.cs` `YerAleti`: `public static Vector3 Esinti;` ve `KameraYuzu _alevYuz;` alanları. Mum dalında `_alev.localPosition = FitilUcu();` satırından sonra:

```csharp
                // Cereyanda alev rüzgârın estiği yöne yatar, dibi fitilde kalır (ad çakışırsa cam ve yon'u değiştir)
                var cam = Camera.main;
                float yon = cam != null ? Mathf.Clamp(Vector3.Dot(cam.transform.right, Esinti) / 0.16f, -1f, 1f) : 0f;
                if (_alevYuz == null) _alevYuz = _alev.GetComponent<KameraYuzu>();
                if (_alevYuz != null) _alevYuz.Yatis = -14f * yon;
                if (cam != null) _alev.position += cam.transform.right * (yon * s * 1.48f * 0.5f * 0.242f);
```

- `SimulasyonEv.cs`: `FarGuncelle`'den sonra yeni işlev, `Light _arabaIsik;` alanı:

```csharp
        /// <summary>Şimşek odayı bir an aydınlatır, sokaktan geçen arabanın farı duvarda kayar. FarGuncelle'den sonra çağrılır.</summary>
        public void EvIsigi(float simsek01, float arabaYonu, float araba01)
        {
            if (_kam == null) return;
            if (simsek01 > 0.01f)
                foreach (var (l, baz) in _odaIsiklari)
                    if (l != null) l.intensity = Mathf.Max(l.intensity, baz * 2.6f * simsek01);
            if (_arabaIsik == null)
            {
                _arabaIsik = Isik("ArabaFari", Vector3.zero, new Color(1f, 0.93f, 0.80f), 0f, 9f);
                _arabaIsik.type = LightType.Spot;
                _arabaIsik.spotAngle = 36f;
                _arabaIsik.innerSpotAngle = 14f;
            }
            _arabaIsik.enabled = araba01 > 0.01f;
            if (!_arabaIsik.enabled) return;
            _arabaIsik.intensity = 28f * araba01;
            _arabaIsik.transform.SetPositionAndRotation(_kam.position + Vector3.up * 0.25f, Quaternion.Euler(-9f, arabaYonu, 0f));
        }
```

- `StillhouseUygulama.cs`, `_simEv.FarGuncelle(...)` satırının hemen altına `_simEv.EvIsigi(tur.Simsek01, tur.ArabaYonu, tur.Araba01);`

### d) Deneme

- `StillhouseUygulama.cs` `EkranGoruntuleri`, `11c_cam_catlagi` çekiminden sonra:

```csharp
            // 11d-11e) Evin gecesi: şimşeğin tepesini yakalamak için zaman bir an yavaşlatılır
            yield return new WaitForSecondsRealtime(6.5f);
            tur.DenemeEvIsigi(OrtamSarti.Firtina);
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Cek("11d_simsek", 1);
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(3f);
            tur.DenemeEvIsigi(OrtamSarti.Sokak);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Cek("11e_araba_1", 1);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Cek("11e_araba_2", 1);
```

- Gerçek odada görmek için: `IsDosyasi.cs` `Uret` içinde `var s = new List<string>();` satırından önce
  `if (Enum.TryParse(ARaki.AR.Ayar.Ortam("ORTAM"), out OrtamSarti zorla)) d.Ortam = zorla;   // yalnız deneme`
  ve `tekrar.ps1`'e `[string]$ortam=''` parametresi, ortam değişkenlerinin yazıldığı satıra `if($ortam){$env:AROBOT_ORTAM=$ortam}`. Sonra kayıt tekrarını `-ortam Firtina` ve `-ortam Sokak` ile birer kez koş (2 sn'de bir görüntü şimşeği kaçırabilir, o zaman yalnız araba yeter).

**İyi hâli:** Şimşekte oda yarım saniye yumuşak ve mavimsi görünür, beyaz patlama yok, arayüz etkilenmez. Araba ışığı duvarda yumuşak kenarlı bir pencere gibi durur, zemine inmez.
**Kötüyse:** Şimşek fazla → güç aralığını 0,30–0,42 yap. Az → en çok 0,65. Araba yama gibi → `smoothstep(0.65, 1.0` yerine `0.35, 1.0` ve güç 0,30 → 0,22. Simülasyonda araba ışığı hiç görünmüyorsa nesne başına ışık sınırına takılmıştır, simülasyondaki arabayı bırak, şimşek ve gerçek oda yeter.
**Kapatma yolu:** Switch'teki üç satırı eski ses çağrılarına çevir.

---

## 2.2 Ofis panosu

**Ne:** Ofisin arka duvarında mantar pano. Oyuncunun doğru teşhis ettiği her varlığın karakalem çizimi oraya iğnelenir, yakalayıp teslim ettiklerinin köşesine pirinç mühür gelir. Boş kâğıtlar kaç tür kaldığını sessizce söyler. Tıklanmaz, açıklama yazısı ve kırmızı ip yok. Çizimler hazır: `Resources/Gorsel/kroki_0..9.jpg` (sıra `YaratikId`).

`OfisSahnesi.cs`'e ekle, `Kur` içinde `EsyalariKur(v);`'dan sonra `PanoKur(v);` çağır:

```csharp
        // ------------------------------------------------------------ mantar pano: tanınan varlıkların karakalem çizimleri
        readonly Renderer[] _panoKart = new Renderer[10];
        readonly GameObject[] _panoMuhur = new GameObject[10];
        readonly Material[] _panoCizim = new Material[10];
        Material _panoBos;

        void PanoKur(StillhouseVarliklar v)
        {
            var lit = v.lit != null ? v.lit : Shader.Find("Universal Render Pipeline/Lit");
            Material Mat(Color c, float p, float m)
            {
                var mat = new Material(lit);
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Smoothness", p);
                mat.SetFloat("_Metallic", m);
                return mat;
            }
            KutuParca("PanoCerceve", new Vector3(0f, 1.385f, 0.985f), new Vector3(0.99f, 0.44f, 0.022f), Mat(new Color(0.10f, 0.11f, 0.11f), 0.25f, 0.3f));
            KutuParca("PanoMantar", new Vector3(0f, 1.385f, 0.978f), new Vector3(0.95f, 0.40f, 0.014f), Mat(new Color(0.27f, 0.20f, 0.14f), 0.03f, 0f));
            var igne = Mat(new Color(0.42f, 0.11f, 0.09f), 0.45f, 0f);
            var pirinc = Mat(new Color(0.62f, 0.47f, 0.22f), 0.55f, 0.9f);
            _panoBos = Mat(new Color(0.46f, 0.43f, 0.37f), 0.03f, 0f);
            var rng = new System.Random(5);
            for (int i = 0; i < 10; i++)
            {
                var yer = new Vector3((i % 5 - 2) * 0.182f, 1.385f + (i < 5 ? 0.0965f : -0.0965f), 0.9685f);
                float egim = ((float)rng.NextDouble() - 0.5f) * 5f;
                var q = Ilkel.Yap(PrimitiveType.Quad, "PanoKart" + i, transform);
                q.layer = Katman;
                q.transform.localPosition = yer;
                q.transform.localScale = new Vector3(0.136f, 0.181f, 1f);
                q.transform.localRotation = Quaternion.Euler(0f, 0f, egim);
                _panoKart[i] = q.GetComponent<Renderer>();
                _panoKart[i].sharedMaterial = _panoBos;
                var doku = Resources.Load<Texture2D>("Gorsel/kroki_" + i);
                if (doku != null)
                {
                    _panoCizim[i] = Mat(new Color(0.90f, 0.88f, 0.83f), 0.03f, 0f);
                    _panoCizim[i].SetTexture("_BaseMap", doku);
                }
                var g = Ilkel.Yap(PrimitiveType.Sphere, "PanoIgne" + i, transform);
                g.layer = Katman;
                g.transform.localPosition = yer + new Vector3(0f, 0.080f, -0.006f);
                g.transform.localScale = Vector3.one * 0.013f;
                g.GetComponent<Renderer>().sharedMaterial = igne;
                var m = Ilkel.Yap(PrimitiveType.Cylinder, "PanoMuhur" + i, transform);
                m.layer = Katman;
                m.transform.localPosition = yer + new Vector3(0.048f, -0.070f, -0.004f);
                m.transform.localScale = new Vector3(0.042f, 0.0022f, 0.042f);
                m.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                m.GetComponent<Renderer>().sharedMaterial = pirinc;
                _panoMuhur[i] = m;
                m.SetActive(false);
            }
            PanoGuncelle();
        }

        /// <summary>Ofise her gelişte: doğru teşhis edilen türün çizimi asılır, teslim edilenin köşesine pirinç mühür gelir.</summary>
        public void PanoGuncelle()
        {
            var rap = Ilerleme.V.Raporlar;
            for (int i = 0; i < 10; i++)
            {
                if (_panoKart[i] == null) continue;
                int t = i;
                bool tanindi = rap.Exists(r => r.Dogru && r.GercekTur == t), teslim = rap.Exists(r => r.Yakalama == 1 && r.GercekTur == t);
                _panoKart[i].sharedMaterial = tanindi && _panoCizim[i] != null ? _panoCizim[i] : _panoBos;
                _panoMuhur[i].SetActive(teslim);
            }
        }
```

`StillhouseUygulama.cs` `OfiseGec` içinde `ModAyarla`'dan sonra `_ofis?.PanoGuncelle();`

**Deneme:** `EkranGoruntuleri`'nde `// 4)` bölümündeki `OfiseGec();`'den **sonra** dört örnek rapor ekleyip `_ofis?.PanoGuncelle();` çağır, çekimden sonra sil: `foreach (int t in new[] { 0, 3, 4, 7 }) Ilerleme.V.Raporlar.Add(new KayitliRapor { GercekTur = t, Teshis = t, Dogru = true, Yakalama = t == 3 ? 1 : 0, Adres = "", Tarih = "", SirketNotu = "" });` ve sonrasında `Ilerleme.V.Raporlar.RemoveAll(r => r.Adres == "");`

**İyi hâli:** `04_ofis_3b`'de pano poster, saat ve belge ile çakışmıyor, monitörün üstünde duruyor, çizimler seçiliyor ama dikkat çalmıyor.
**Kötüyse:** Kartlar parlaksa `_panoCizim` rengini 0,78'e indir. Monitör altını kapatıyorsa panoyu en çok 2 cm yukarı al (saatin altı 1,625). Mühür seçilmiyorsa 0,042 → 0,052.

---

## 2.3 Kitaba yapışan fotoğraf

**Ne:** Oyuncu bir türü doğru yazıp robotu eve getirdiğinde, o turda çektiği en iyi kare Saha Kitabı'nda o türün sayfasına bantlanır. Kitap zamanla onun kitabı olur.

`FotoArsivi.cs`: önbellek anahtarı **tam yol** olsun (deneme kaydı ile gerçek kayıt aynı adı kullanacak). `Getir`'in okuma bölümünü `static Texture2D Oku(string ad)` işlevine taşı (`string yol = Path.Combine(Klasor, ad);`, `_dokular` sözlüğünde anahtar `yol`), `EskileriSil` de `yol` anahtarını kullansın. Sonra ekle:

```csharp
        static string KitapAdi(int tur) => "kitap_" + tur + ".jpg";

        /// <summary>Doğru teşhis edilen türün karesi Saha Kitabı'ndaki sayfasına yapıştırılır. Tür başına tek kare, yenisi eskisinin yerine geçer.</summary>
        public static void KitabaYapistir(int tur, List<TurOyunu.FotoKaydi> fotolar)
        {
            var f = fotolar.FindLast(x => x.Gecerli && x.Tehlike && x.Doku != null) ?? fotolar.FindLast(x => x.Gecerli && x.Doku != null);
            if (f == null) return;
            string yol = Path.Combine(Klasor, KitapAdi(tur));
            try
            {
                Directory.CreateDirectory(Klasor);
                File.WriteAllBytes(yol, f.Doku.EncodeToJPG(88));
            }
            catch (Exception e) { Debug.LogWarning("[Foto] kitaba yazılamadı: " + e.Message); return; }
            if (_dokular.TryGetValue(yol, out var eski) && eski != null) UnityEngine.Object.Destroy(eski);
            _dokular.Remove(yol);
        }

        public static Texture2D KitapFotosu(int tur) => Oku(KitapAdi(tur));

        /// <summary>İlerleme sıfırlanınca kitap da boşalır.</summary>
        public static void KitabiBosalt()
        {
            for (int t = 0; t < 10; t++)
            {
                string yol = Path.Combine(Klasor, KitapAdi(t));
                try { if (File.Exists(yol)) File.Delete(yol); } catch (Exception) { }
                if (_dokular.TryGetValue(yol, out var d) && d != null) UnityEngine.Object.Destroy(d);
                _dokular.Remove(yol);
            }
        }
```

- `TurOyunu.cs` `Bitir`, `FotoArsivi.Sakla(r, Fotograflar);` satırından sonra: `if (dogru && !ogretici && !Robot.Bozuldu) FotoArsivi.KitabaYapistir((int)Yaratik.Id, Fotograflar);`
- `StillhouseIlerleme.cs` `Sifirla` sonuna `FotoArsivi.KitabiBosalt();`
- `StillhouseArayuz.cs` `KitapIkiSayfaCiz`, "Yakalama Aracı" satırlarından sonra, el yazısı bloğundan önce:

```csharp
                // Oyuncunun kendi karesi sayfaya bantlanır
                var foto = FotoArsivi.KitapFotosu(_kitapSayfa);
                float bosluk = solSayfa.yMax - 20f - (y + 92f);
                bool fotoVar = foto != null && bosluk >= 110f;
                if (fotoVar)
                {
                    float fb = Mathf.Min(176f, bosluk - 18f), fe = fb * 1.5f;
                    if (fe > pw * 0.47f) { fe = pw * 0.47f; fb = fe / 1.5f; }
                    var kart = new Rect(px + 10f, y + 96f, fe + 16f, fb + 16f);
                    var esk = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-4f, kart.center * _s);
                    Kutu(new Rect(kart.x + 3f, kart.y + 5f, kart.width, kart.height), new Color(0f, 0f, 0f, 0.22f), 3f);
                    Kutu(kart, new Color(0.95f, 0.93f, 0.88f), 2f);
                    GUI.DrawTexture(new Rect(kart.x + 8f, kart.y + 8f, fe, fb), foto, ScaleMode.ScaleAndCrop, false);
                    Kutu(new Rect(kart.center.x - 38f, kart.y - 11f, 76f, 24f), new Color(0.80f, 0.72f, 0.52f, 0.62f), 1f);   // bant
                    GUI.matrix = esk;
                }
```

El yazısı bloğunda dikdörtgeni şöyle seç: `var er = fotoVar ? new Rect(px + pw * 0.53f, y + 112f, pw * 0.45f, 130f) : new Rect(px + pw * 0.30f, solSayfa.yMax - 148f, pw * 0.66f, 56f);` ve `Yaz(...)` çağrısının sonuna `, fotoVar` (sar) ekle.

**Deneme:** `EkranGoruntuleri`'nde `TuruBitir();`'den **önce** `FotoArsivi.KitabaYapistir(8, tur.Fotograflar);`, `14_rapor_fisi`'nden sonra:

```csharp
            OfiseGec();
            Ilerleme.V.Op7Yakinlik = 1;
            Ilerleme.V.Gelen.Add("op7_yok");
            OfisOgesiAc(Sekme.Kitap, true);
            _kitapSayfa = 8;
            yield return Cek("15_kitap_fotografi", 12);
```

**İyi hâli:** Fotoğraf yakalama aracının adının altında, ona değmiyor. Sağında el yazısı iki satıra sığıyor. **Kötüyse** boyu 176 → 150.

---

## 2.4 Kadraj ücreti

**Ne:** Varlık yakında (≤ 1,35 m) ve kadrajın ortasındaysa kare daha çok eder: +10 SK, makro lensle +15. Cesaretin karşılığı, ceza yok.

- `StillhouseIlerleme.cs`, `FotoUcreti`'nin altına: `/// <summary>Varlık yakında ve kadrajın ortasındaysa eklenen ücret.</summary>` ve `public static int KadrajUcreti => Var("lens") ? 15 : 10;`
- `TurOyunu.cs` `FotografCek`:

```csharp
                bool tehlikeFoto = Aktor.Tehlikeli, iyi = IyiKadraj();
                int odul = Ilerleme.FotoUcreti(tehlikeFoto) + (iyi ? Ilerleme.KadrajUcreti : 0);
                // Baslik: tehlikede "TEHLİKE ANI" kalır, değilse ve iyi ise:
                Baslik = tehlikeFoto ? $"TEHLİKE ANI · +{odul} SK" : iyi ? $"İYİ KADRAJ · +{odul} SK" : $"KANIT KARE #{_fotoSayisi} · +{odul} SK",
```

```csharp
        /// <summary>Varlık yakında ve görüntünün ortasında mı.</summary>
        bool IyiKadraj()
        {
            var k = Camera.main;
            if (Aktor == null || k == null || Aktor.Mesafe > 1.35f) return false;
            var v = k.WorldToViewportPoint(new Vector3(Aktor.Konum2.x, 0.15f, Aktor.Konum2.y));
            return v.z > 0f && v.x > 0.30f && v.x < 0.70f;
        }
```

- `dil_en.txt` (`TEHLİKE ANI` satırlarının altına): `= İYİ KADRAJ · +{0} SK` ve `> GOOD FRAMING · +{0} SK`
- `docs/oyun-wiki.md` ve `oyun_wiki.txt` / `oyun_wiki_en.txt` bölüm 3: "Yakından ve tam ortadan çekilen kareye merkez biraz daha öder."

---

## 2.5 Ofis her gün biraz başka

**Ne:** Sandalye, kupa ve bitki her iş günü çok az farklı durur. Taşma'dan sonra poster hafif yamuktur, kimse düzeltmez. Hiçbir yerde söylenmez.

`OfisSahnesi.cs`:

```csharp
        readonly Dictionary<string, (Vector3 yer, float yaw)> _ilkYer = new Dictionary<string, (Vector3, float)>();

        /// <summary>Her iş günü oda biraz başka durur, biri oturup kalkmış gibi. Aynı gün hep aynıdır.</summary>
        public void GunlukDuzen(int isNo, bool tasma)
        {
            var rng = new System.Random(isNo * 7919 + 17);
            float Sapma() => (float)rng.NextDouble() * 2f - 1f;
            void Oynat(string ad, float yaw, float kayma)
            {
                var t = transform.Find(ad);
                if (t == null) return;
                if (!_ilkYer.TryGetValue(ad, out var o)) _ilkYer[ad] = o = (t.localPosition, t.localEulerAngles.y);
                t.localPosition = o.yer + new Vector3(Sapma() * kayma, 0f, Sapma() * kayma);
                t.localRotation = Quaternion.Euler(0f, o.yaw + Sapma() * yaw, 0f);
            }
            Oynat("Sandalye", 22f, 0.05f);
            Oynat("Kupa", 40f, 0.035f);
            Oynat("Bitki", 40f, 0f);
            foreach (var ad in new[] { "PosterCerceve", "PosterYuz" })
            {
                var t = transform.Find(ad);
                if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, tasma ? 2.2f : 0f);
            }
        }
```

`OfiseGec` içinde `PanoGuncelle`'nin yanına `_ofis?.GunlukDuzen(Ilerleme.V.IsNo, Ilerleme.V.TasmaOldu);`

**İyi hâli:** İki farklı iş numarasıyla çekilen ofis görüntülerinde kupa masada, sandalye kimsenin önünü kapatmıyor, hiçbir şey masaya girmiyor.

---

## 2.6 Saha kaseti (en büyük, en son)

**Ne:** Robot, varlık ortadayken kendi küçük kasetine kayıt yapar. Rapor fişinin altında turun en önemli en çok üç anı, 3 saniyelik, sessiz, siyah beyaz, kumlu klipler olarak döner. Oyuncu ne yaşadığını bir kez daha görür, arkadaşına gösterir. Diske yazılmaz.

### a) `Resources/KasetKaydi.shader`

```hlsl
Shader "Hidden/ARaki/KasetKaydi"
{
    Properties { _MainTex ("", 2D) = "black" {} _No ("", Float) = 0 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _No;
            struct v2f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.p = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            float R(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233)) + _No * 3.17) * 43758.5453); }
            half4 frag(v2f i) : SV_Target
            {
                // Eski kaset: satırlar hafif kayar, bir bant yukarı çıkarken daha çok kayar
                float satir = floor(i.uv.y * 144.0);
                float bant = 1.0 - smoothstep(0.0, 0.06, abs(i.uv.y - frac(_No * 0.137)));
                float kay = (R(float2(satir, 1.0)) - 0.5) * 0.006 + bant * (R(float2(satir, 2.0)) - 0.5) * 0.05;
                float2 uv = float2(i.uv.x + kay, i.uv.y), e = float2(_MainTex_TexelSize.x * 1.5, 0.0);
                float3 c = (tex2D(_MainTex, uv).rgb + tex2D(_MainTex, uv + e).rgb + tex2D(_MainTex, uv - e).rgb) / 3.0;
                float l = dot(c, float3(0.299, 0.587, 0.114));
                #ifndef UNITY_COLORSPACE_GAMMA
                l = LinearToGammaSpaceExact(l);
                #endif
                l = saturate(l * 1.35 + 0.05);
                l += (R(floor(i.uv * float2(256.0, 144.0))) - 0.5) * 0.13 + bant * 0.06;
                l *= 0.90 + 0.10 * step(0.25, frac(satir * 0.5));
                float2 k = i.uv - 0.5;
                l *= 1.0 - dot(k, k) * 0.9;
                float3 o = saturate(l * float3(0.90, 1.0, 0.93));
                #ifndef UNITY_COLORSPACE_GAMMA
                o = GammaToLinearSpace(o);
                #endif
                return half4(o, 1.0);
            }
            ENDHLSL
        }
    }
}
```

### b) Yeni dosya `U/SahaKaseti.cs`

Kareler tek dokuda durur: 15 sütun × 4 satır. 15 kare dönen halkanındır, 45 kare üç klibin. Klip alınınca halkanın kare numaraları klibe geçer, halka boş (ya da düşen klibin) numaralarını alır. Hiç kopyalama yoktur.

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Robotun kaseti: varlık ortadayken saniyede beş küçük kare döner kayda yazılır, önemli bir an olunca öncesi ve
    /// sonrasıyla 3 saniyelik klip ayrılır. Raporda en çok üç klip döner. Diske yazılmaz.
    /// </summary>
    public sealed class SahaKaseti
    {
        public const int En = 256, Boy = 144;
        const int Kare = 15, KlipSayisi = 3, Satir = KlipSayisi + 1;
        const float Aralik = 0.2f, Sonrasi = 1f;

        public sealed class Klip
        {
            public int Oncelik, Adet;
            public string Ad;
            public float Zaman;
            internal int[] Kareler;
        }

        public readonly List<Klip> Klipler = new List<Klip>();
        public Texture Doku => _atlas;

        readonly Stack<int[]> _bos = new Stack<int[]>();
        int[] _halka;
        int _yaz, _dolu, _no;
        float _saat, _bekle = -1f, _bosta;
        int _istek;
        string _istekAd;
        float _istekZaman;
        double _msToplam;
        RenderTexture _atlas;
        Material _mat;

        public SahaKaseti()
        {
            for (int s = 0; s < Satir; s++)
            {
                var a = new int[Kare];
                for (int i = 0; i < Kare; i++) a[i] = s * Kare + i;
                _bos.Push(a);
            }
            _halka = _bos.Pop();
        }

        /// <summary>Önemli an: bir saniye daha kaydedilir, sonra klip olur. Bekleyen daha önemli an varsa dokunmaz.</summary>
        public void An(int oncelik, string ad, float zaman)
        {
            if (_bekle > 0f && _istek >= oncelik) return;
            if (_bekle <= 0f) _bekle = Sonrasi;
            _istek = oncelik;
            _istekAd = ad;
            _istekZaman = zaman;
        }

        /// <summary>Kare sonunda çağrılır. kaydet: varlık ortada.</summary>
        public void Guncelle(Camera kam, bool kaydet, float dt)
        {
            if (!kaydet && _bekle <= 0f)
            {
                _bosta += dt;
                if (_bosta > 1f) _dolu = 0;   // uzun aradan sonra eski kare yeni klibe karışmaz
                return;
            }
            _bosta = 0f;
            _saat += dt;
            if (_saat >= Aralik) { _saat = 0f; KareAl(kam); }
            if (_bekle > 0f && (_bekle -= dt) <= 0f) KlipYap();
        }

        void KareAl(Camera kam)
        {
            if (kam == null) return;
            if (_atlas == null)
            {
                _atlas = new RenderTexture(En * Kare, Boy * Satir, 0, RenderTextureFormat.ARGB32) { name = "SahaKaseti", useMipMap = false, filterMode = FilterMode.Bilinear };
                _atlas.Create();
                _mat = new Material(Resources.Load<Shader>("KasetKaydi"));
            }
            var ham = RenderTexture.GetTemporary(En, Boy, 16, RenderTextureFormat.ARGB32);
            var kaset = RenderTexture.GetTemporary(En, Boy, 0, RenderTextureFormat.ARGB32);
            var eski = kam.targetTexture;
            double bas = Time.realtimeSinceStartupAsDouble;
            try
            {
                kam.targetTexture = ham;
                kam.Render();
                _mat.SetFloat("_No", ++_no);
                Graphics.Blit(ham, kaset, _mat);
                int s = _halka[_yaz];
                Graphics.CopyTexture(kaset, 0, 0, 0, 0, En, Boy, _atlas, 0, 0, s % Kare * En, s / Kare * Boy);
                _yaz = (_yaz + 1) % Kare;
                _dolu = Mathf.Min(Kare, _dolu + 1);
            }
            catch (Exception e) { Debug.LogWarning("[Kaset] kare alınamadı: " + e.Message); }
            finally
            {
                kam.targetTexture = eski;
                _msToplam += (Time.realtimeSinceStartupAsDouble - bas) * 1000.0;
                RenderTexture.ReleaseTemporary(ham);
                RenderTexture.ReleaseTemporary(kaset);
            }
        }

        void KlipYap()
        {
            if (_dolu < 8) return;
            int[] yeni;
            if (_bos.Count > 0) yeni = _bos.Pop();
            else
            {
                Klip dusen = Klipler[0];
                foreach (var k in Klipler) if (k.Oncelik < dusen.Oncelik || (k.Oncelik == dusen.Oncelik && k.Zaman < dusen.Zaman)) dusen = k;
                if (dusen.Oncelik > _istek) return;
                yeni = dusen.Kareler;
                Klipler.Remove(dusen);
            }
            var sira = new int[Kare];   // en eskiden en yeniye, arkasında yazılmamışlar
            for (int i = 0; i < Kare; i++) sira[i] = _halka[(_yaz + Kare - _dolu + i) % Kare];
            Klipler.Add(new Klip { Oncelik = _istek, Ad = _istekAd, Zaman = _istekZaman, Adet = _dolu, Kareler = sira });
            Klipler.Sort((a, b) => a.Zaman.CompareTo(b.Zaman));
            Debug.Log($"[Kaset] {_istekAd}, {_dolu} kare, kare başına {_msToplam / Mathf.Max(1, _no):0.0} ms");
            _halka = yeni;
            _yaz = _dolu = 0;
        }

        /// <summary>Klibin o anda gösterilecek karesinin dokudaki yeri.</summary>
        public static Rect KareUv(Klip k, float zaman)
        {
            int s = k.Kareler[Mathf.FloorToInt(Mathf.Max(0f, zaman) / Aralik) % k.Adet];
            return new Rect((s % Kare) / (float)Kare, (s / Kare) / (float)Satir, 1f / Kare, 1f / Satir);
        }

        public void Birak()
        {
            Klipler.Clear();
            if (_atlas != null) { _atlas.Release(); UnityEngine.Object.Destroy(_atlas); _atlas = null; }
            if (_mat != null) { UnityEngine.Object.Destroy(_mat); _mat = null; }
        }
    }
}
```

### c) Bağlantılar

- `TurOyunu.cs`: `public SahaKaseti Kaset { get; private set; }`, `Baslat` içinde `Kaset?.Birak(); Kaset = ayar.SahaEgitimi || ayar.KuleKurulum ? null : new SahaKaseti();`
- `public bool KasetYazsin => Aktif && !Bitti && ((Aktor != null && Aktor.Gorunur && !Aktor.Kopya) || YakalamaDurum == YakalamaDurumu.Aktif || Tilsim01 > 0.75f);`
- Anlar (hepsi `Kaset?.An(öncelik, ad, TurSuresi)`): yakalama `YutulmaHissi();` yanında `4, "YAKALANDI"`. Darbe `DarbeHissi(id != YaratikId.Wisp);` yanında `3, "DARBE"`. Varlık turda ilk kez görünüp `EkranIcinde` olunca (tek seferlik `bool _ilkTemas`, `Baslat`'ta sıfırlanır, `EvIsigiGuncelle` içinde bakılabilir) `2, "İLK TEMAS"`. Geçerli fotoğraf `1, "FOTOĞRAF"`.
- `StillhouseUygulama.cs`: bir kez başlatılan döngü (`FotoCekildi` aboneliğinin yanında `StartCoroutine(KasetDongusu());`):

```csharp
        IEnumerator KasetDongusu()
        {
            var son = new WaitForEndOfFrame();
            while (true)
            {
                yield return son;
                if (_ekran == Ekran.Tur && kamera != null && tur != null && tur.Aktif) tur.Kaset?.Guncelle(kamera, tur.KasetYazsin, Time.deltaTime);
            }
        }
```

- `StillhouseArayuz.cs` `RaporEkrani`: fotoğrafların altına "SAHA KASETİ" başlığı ve yan yana en çok üç pencere. Yalnız az önce biten turda: `var kaset = bitti && ReferenceEquals(r, tur.Rapor) ? tur.Kaset : null; int klipN = kaset?.Doku != null ? kaset.Klipler.Count : 0;`
  - Pencere eni `kw = (ic.width - 14f - 28f) / 3f`, boyu `kh = kw * 9f / 16f`, altında 32 yüksekliğinde yazı: `$"{klip.Ad} · {dk:00}:{sn:00}"`. `icerik` hesabına `klipN > 0 ? 62f + kh + 44f : 0f` ekle.
  - Çizim: `Kutu(çerçeve, new Color(0.09f, 0.09f, 0.08f), 4f)` ve `GUI.DrawTextureWithTexCoords(pencere, kaset.Doku, SahaKaseti.KareUv(klip, Time.unscaledTime - _raporBaslangic), false);`
  - Dokununca büyür: `_buyukFoto` ile aynı desen, ayrı `int _buyukKlip = -1` (aynı yerde `-1`'e çekilir, `StillhouseGezinme.cs:41`'deki bağlam toplamına da katılır).
- `dil_en.txt`: başlık `SAHA KASETİ` / `FIELD TAPE`. Saatli yazılar kalıpla: `DARBE · {0}` / `IMPACT · {0}`, `İLK TEMAS · {0}` / `FIRST CONTACT · {0}`, `YAKALANDI · {0}` / `CAPTURED · {0}`, `FOTOĞRAF · {0}` / `PHOTO · {0}`. Eksik kalanı `dil_kontrol.py` söyler.

**Deneme:** `14_rapor_fisi`'nden sonra `_raporKaydir = 99999f; yield return Cek("14b_rapor_kaset", 20);`. `tur` denemesinde fotoğraf ve `DenemeDarbe` zaten var, `DenemeDarbe` içine de `An(3, ...)` konur.

**İyi hâli:** Üç küçük pencere siyah beyaz, hafif kumlu, hareket seçiliyor, görüntü düz (baş aşağı değil), fişin kâğıt havasını bozmuyor. Kayıt anında oyun takılmıyor: `[Kaset]` satırında kare başına PC'de 4 ms, telefonda 8 ms altı.
**Kötüyse:** Baş aşağıysa shader'da `uv.y` yerine `1 - uv.y`. Simsiyahsa `kam.Render()` kare sonu dışında çağrılıyordur. Takılıyorsa saniyede 5 yerine 3 kare (`Aralik = 0.33f`) ve 192×108.
**Kapatma yolu:** `Baslat`'ta `Kaset = null`. Üç denemede düzelmezse kapat, "Çözülemeyenler"e yaz.

---

## Bilerek yapılmayanlar

- **Her yaratıkta odanın susması:** Karakoncolos'un ayırt edici huyudur, öbürlerine verilirse teşhis bozulur.
- **Bir an görünüp kaybolan siluet:** Changeling ve Barghest'in huylarıyla karışır, bölgeyi de bedava ele verir.
- **Ani bağırarak korkutma, sürekli titreme, ekranı kaplayan efekt:** Ucuz durur, 15 karelik görüntüde mide bulandırır.
- **Kitabın iki katmanı, kule arızası kesintisi, karartılmış belge, masadaki not:** Kullanıcı daha önce eledi.
