using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Sahnedeki modeller, sesler ve shader'lar (sahne kurucusu doldurur, derlemeye böyle girerler).</summary>
    [System.Serializable]
    public sealed class StillhouseVarliklar
    {
        public GameObject[] yaratikModelleri = new GameObject[10];   // YaratikId sırasıyla
        public AudioClip[] yaratikSesleri = new AudioClip[10];
        public Texture2D[] yaratikPortreleri = new Texture2D[10];    // 3B modellerden üretilen şeffaf önizlemeler
        public GameObject[] turAletiModelleri = new GameObject[5];   // TurAleti sırasıyla
        public GameObject[] yakalamaModelleri = new GameObject[5];   // YakalamaAleti sırasıyla
        public GameObject robotModel;
        public GameObject kapiModel, kuleModel;
        public GameObject[] ofisModelleri;                            // bitki, kupa, posta_kutusu, saat, tilsim, termometre
        public GameObject ofisMasa, ofisBilgisayar, ofisDolap, ofisStand, ofisKitap, ofisKatalog, ofisBelge, ofisPosterModel, ofisFloresan, ofisSandalye;
        public Texture2D poster;
        public Texture2D crtCerceve, acikDefter, personelKarti;
        public Texture2D[] ikonlar;                                   // ad sırası: StillhouseArayuz.IkonAdlari
        public Font baslikFont, govdeFont, monoFont;
        public Shader hayalet, golge, efekt, kutu, lit, yama;
        public TextAsset sahaKitabi;
        // Sol üst HUD Tılsım madalyonu (tools/gorsel_pilot/tilsim/pirinc üretir. Bağlı değilse eski kristal tılsım çizilir)
        public GameObject tilsimHudModel;
        public Material tilsimMalzeme;
        public Shader tilsimEfekt;
    }

    /// <summary>Kodla üretilen AR görselleri: malzemeler, dokular, kuleler, alet efektleri.</summary>
    public static class StillhouseGorsel
    {
        public static StillhouseVarliklar V;

        static Texture2D _yuvarlak, _halka, _kivilcim, _alevDili;
        static readonly Dictionary<int, Texture2D> _izler = new Dictionary<int, Texture2D>();

        public static Material Hayalet(Color renk, Color kenar, float fener = 1f, float alfa = 1f)
        {
            var m = new Material(V.hayalet);
            m.SetColor("_BaseColor", renk);
            m.SetColor("_ShadeColor", renk * 0.45f);
            m.SetColor("_RimColor", kenar);
            m.SetFloat("_RimStrength", 0.6f);
            m.SetFloat("_FenerEtkisi", fener);
            m.SetFloat("_GovdeAlfa", alfa);
            return m;
        }

        public static Material Efekt(Color renk, bool ekle, Texture doku = null, float titreme = 0f, bool onde = false)
        {
            var m = new Material(V.efekt);
            m.SetColor("_BaseColor", renk);
            m.SetFloat("_Ekle", ekle ? 1f : 0f);
            m.SetFloat("_Titreme", titreme);
            if (doku != null) m.SetTexture("_BaseMap", doku);
            if (onde) m.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            return m;
        }

        public static Texture2D Yuvarlak
        {
            get
            {
                if (_yuvarlak != null) return _yuvarlak;
                _yuvarlak = Doku(64, (x, y) => { float d = Mathf.Clamp01(1f - new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f); return new Color(1, 1, 1, d * d); });
                return _yuvarlak;
            }
        }

        public static Texture2D Halka
        {
            get
            {
                if (_halka != null) return _halka;
                _halka = Doku(64, (x, y) => { float r = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f; float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.8f) * 8f); return new Color(1, 1, 1, a); });
                return _halka;
            }
        }

        public static Texture2D Kivilcim
        {
            get
            {
                if (_kivilcim != null) return _kivilcim;
                _kivilcim = Doku(64, (x, y) =>
                {
                    float dx = Mathf.Abs(x - 0.5f), dy = Mathf.Abs(y - 0.5f);
                    float a = Mathf.Clamp01(1f - Mathf.Min(dx * 14f + dy * 2.2f, dy * 14f + dx * 2.2f)) + Mathf.Clamp01(1f - new Vector2(dx, dy).magnitude * 6f);
                    return new Color(1, 1, 1, Mathf.Clamp01(a));
                });
                return _kivilcim;
            }
        }

        /// <summary>Alt ucu geniş, yukarı incelen yumuşak alev dili.</summary>
        public static Texture2D AlevDili
        {
            get
            {
                if (_alevDili != null) return _alevDili;
                _alevDili = Doku(128, (x, y) =>
                {
                    float merkez = 0.5f + 0.07f * Mathf.Sin(y * 6.5f) * y;
                    float yari = 0.40f * Mathf.Pow(Mathf.Clamp01(1f - y), 0.75f) * Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(y / 0.18f)) + 0.012f;
                    float d = Mathf.Abs(x - merkez) / yari;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.2f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(y / 0.10f)) * Mathf.Clamp01((1f - y) * 3f);
                    float ic = Mathf.Clamp01(1.25f - d * 1.6f) * Mathf.Clamp01(1.15f - y * 1.3f);
                    return new Color(1f, Mathf.Lerp(0.72f, 1f, ic), Mathf.Lerp(0.45f, 1f, ic * ic), a);
                });
                return _alevDili;
            }
        }

        static Texture2D Doku(int n, System.Func<float, float, Color> f)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = f((x + 0.5f) / n, (y + 0.5f) / n);
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        /// <summary>Yere dökülen sıkı beyaz-krem tuz tepeciği (1-A) + yaratık geçince üstüne basılan belirgin izler.</summary>
        public static Texture2D TuzIzi(YaratikId? kim)
        {
            int k = kim.HasValue ? (int)kim.Value : 99;
            if (_izler.TryGetValue(k, out var t)) return t;
            const int n = 256;
            var px = new Color[n * n];

            // 1) Ortada yoğun, organik kenarlı küçük tuz tepeciği (toz gibi dağılmaz, halıda net okunur)
            var tuzRng = new System.Random(777);
            for (int y = 0; y < n; y++)
            {
                float dy = (y + 0.5f) / n * 2f - 1f;
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float wob = 0.08f * Mathf.Sin(ang * 3f + 0.5f) + 0.05f * Mathf.Cos(ang * 5f - 1f);
                    float re = r / (0.48f + wob);
                    if (re >= 1.05f) continue;
                    float tepe = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Clamp01((re - 0.52f) / 0.48f)), 1.35f);
                    float kristal = ((float)tuzRng.NextDouble() - 0.5f) * 0.14f;
                    float a = Mathf.Clamp01(tepe * 0.96f + (tepe > 0.15f ? kristal : 0f));
                    // Hafif 3B kabartı gölgelemesi: orta tepe parlak krem-beyaz, kenar hafif koyu
                    float ton = Mathf.Clamp01(0.78f + 0.20f * Mathf.Clamp01(1f - re * 0.9f) - 0.10f * dy);
                    px[y * n + x] = new Color(ton * 0.96f, ton * 0.95f, ton * 0.91f, a);
                }
            }
            // Tepeciğin hemen çevresinde sadece az sayıda (~45) küçük tuz kristali
            void TuzNokta(float cx, float cy, float r, float a)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - r) * n));
                int x1 = Mathf.Min(n - 1, Mathf.CeilToInt((cx + r) * n));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - r) * n));
                int y1 = Mathf.Min(n - 1, Mathf.CeilToInt((cy + r) * n));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = new Vector2((x + 0.5f) / n - cx, (y + 0.5f) / n - cy).magnitude;
                        if (d < r)
                        {
                            float w = a * Mathf.SmoothStep(1f, 0f, d / r);
                            int idx = y * n + x;
                            float yeniA = Mathf.Clamp01(px[idx].a + w * (1f - px[idx].a * 0.5f));
                            px[idx] = new Color(0.92f, 0.91f, 0.87f, yeniA);
                        }
                    }
            }
            for (int i = 0; i < 45; i++)
            {
                float ang = (float)tuzRng.NextDouble() * Mathf.PI * 2f;
                float dist = 0.24f + (float)tuzRng.NextDouble() * 0.12f;
                float r = 0.005f + (float)tuzRng.NextDouble() * 0.008f;
                TuzNokta(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist, r, 0.72f);
            }

            // 2) Yaratık izi varsa beyaz tuz yığınının ÜSTÜNE işlenir (iz net ve doğal görünür!)
            if (kim.HasValue)
            {
                var rng = new System.Random(k * 31 + 7);
                void IzBoya(float cx, float cy, float r, Color col, float guc)
                {
                    int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - r) * n));
                    int x1 = Mathf.Min(n - 1, Mathf.CeilToInt((cx + r) * n));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt((cy - r) * n));
                    int y1 = Mathf.Min(n - 1, Mathf.CeilToInt((cy + r) * n));
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float d = new Vector2((x + 0.5f) / n - cx, (y + 0.5f) / n - cy).magnitude;
                            if (d < r)
                            {
                                float w = guc * (1f - d / r);
                                int idx = y * n + x;
                                var eski = px[idx];
                                Color kar = Color.Lerp(eski, col, w);
                                kar.a = Mathf.Max(eski.a, w * 0.92f);
                                px[idx] = kar;
                            }
                        }
                }
                switch (kim.Value)
                {
                    case YaratikId.Karakoncolos:   // buzlu mavi kırağı kristalleri
                        var buz = new Color(0.52f, 0.82f, 1f);
                        for (int i = 0; i < 65; i++) IzBoya(0.2f + (float)rng.NextDouble() * 0.6f, 0.2f + (float)rng.NextDouble() * 0.6f, 0.025f + (float)rng.NextDouble() * 0.045f, buz, 0.88f);
                        break;
                    case YaratikId.Kobold:         // minik çift ayak izleri
                        var koyu = new Color(0.10f, 0.08f, 0.07f);
                        for (int i = 0; i < 6; i++) { float yy = 0.22f + i * 0.11f; float xx = 0.42f + (i % 2) * 0.14f; IzBoya(xx, yy, 0.036f, koyu, 0.95f); IzBoya(xx + 0.02f, yy + 0.04f, 0.022f, koyu, 0.95f); }
                        break;
                    case YaratikId.Gremlin:        // 4 paralel pençe/tırnak çiziği
                        var ciz = new Color(0.11f, 0.09f, 0.08f);
                        for (int c = 0; c < 4; c++) for (int s = 0; s < 22; s++) IzBoya(0.30f + c * 0.11f + s * 0.006f, 0.24f + s * 0.022f, 0.015f, ciz, 0.95f);
                        break;
                    case YaratikId.Ifrit:          // yanık siyah is halkası
                        var isR = new Color(0.05f, 0.04f, 0.035f);
                        IzBoya(0.5f, 0.5f, 0.32f, isR, 0.88f);
                        for (int i = 0; i < 12; i++) IzBoya(0.5f + ((float)rng.NextDouble() - 0.5f) * 0.45f, 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.45f, 0.09f, isR, 0.72f);
                        break;
                    case YaratikId.Barghest:       // iri pençe izi (taban + 4 parmak)
                        var pence = new Color(0.08f, 0.06f, 0.05f);
                        IzBoya(0.5f, 0.44f, 0.11f, pence, 0.96f);
                        for (int i = 0; i < 4; i++) IzBoya(0.34f + i * 0.105f, 0.62f + (i == 1 || i == 2 ? 0.045f : 0f), 0.048f, pence, 0.96f);
                        break;
                    default:                       // silik yarım iz
                        var silik = new Color(0.32f, 0.34f, 0.40f);
                        for (int i = 0; i < 5; i++) IzBoya(0.32f + i * 0.09f, 0.34f + i * 0.08f, 0.045f, silik, 0.65f);
                        break;
                }
            }

            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px);
            t.Apply();
            _izler[k] = t;
            return t;
        }

        /// <summary>Yerde yatay duran dörtgen (tuz izi, gölge, portal ışığı).</summary>
        public static Renderer YerDortgeni(Transform ebeveyn, string ad, float boyut, Material m, float yukseklik = 0.003f)
        {
            var g = Ilkel.Yap(PrimitiveType.Quad, ad, ebeveyn);
            g.transform.localPosition = new Vector3(0f, yukseklik, 0f);
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.transform.localScale = new Vector3(boyut, boyut, 1f);
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            return r;
        }

        /// <summary>Kameraya dönen parıltı (alev, lamba).</summary>
        public static Transform Parilti(Transform ebeveyn, string ad, Vector3 yer, float boyut, Material m)
        {
            var g = Ilkel.Yap(PrimitiveType.Quad, ad, ebeveyn);
            g.transform.localPosition = yer;
            g.transform.localScale = Vector3.one * boyut;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.AddComponent<KameraYuzu>();
            return g.transform;
        }

        public static Transform Parca(PrimitiveType tur, Transform ebeveyn, string ad, Vector3 yer, Vector3 olcek, Material m)
        {
            var g = Ilkel.Yap(tur, ad, ebeveyn);
            g.transform.localPosition = yer;
            g.transform.localScale = olcek;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        /// <summary>
        /// Model kökü: model ilk çocuk, ModelGorunum boyunu ölçer, zemine oturtur, gölge ve derinlik örtmesi ekler.
        /// Efektler köke sonradan eklenir (hayalet malzemesine çevrilmez, örtmeye yine katılır).
        /// </summary>
        public static GameObject ModelKoku(string ad, GameObject model, float boy, float havada, AudioClip ses, float saydam, string yuru, Transform ebeveyn)
        {
            var kok = new GameObject(ad);
            kok.transform.SetParent(ebeveyn, false);
            if (model != null) Object.Instantiate(model, kok.transform, false);
            else Parca(PrimitiveType.Cube, kok.transform, "yedek", new Vector3(0, boy * 0.5f, 0), new Vector3(boy * 0.5f, boy, boy * 0.5f), Hayalet(new Color(0.4f, 0.4f, 0.45f), new Color(0.7f, 0.8f, 1f)));
            var g = kok.AddComponent<ModelGorunum>();
            g.Ayarla(boy, havada, ses, saydam, yuru);
            return kok;
        }
    }

    /// <summary>Dörtgen her karede kameraya döner (parıltılar).</summary>
    public sealed class KameraYuzu : MonoBehaviour
    {
        /// <summary>Ekranda saat yönünün tersine eğim (derece).</summary>
        public float Yatis;

        void LateUpdate()
        {
            var k = Camera.main;
            if (k == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - k.transform.position, Vector3.up);
            if (Yatis != 0f) transform.Rotate(0f, 0f, Yatis, Space.Self);
        }
    }

    /// <summary>
    /// Sinyal Kulesi ya da Kapı: duvardaki işaretin dibinde duran küçük anten direği. Kapı daha büyük, ortasında
    /// portal ışığı var. Kırık kule kıvılcımlıdır, lambası kırmızı titrer.
    /// </summary>
    public sealed class KuleGorseli : MonoBehaviour
    {
        public static System.Func<float> PozGuvenKaynagi;
        /// <summary>İşaretin kaç saniyedir görülmediği (0 = şu an görülüyor). Boşsa işaret hep görülüyor sayılır.</summary>
        public static System.Func<int, float> IsaretYasiKaynagi;

        Material _lamba, _portal, _kivilcim;
        Transform _modelKok, _parilti, _kivilcimT;
        Renderer _pariltiR, _portalR, _kivilcimR;
        DerinlikliARObjesi _ob;
        Camera _kam;
        float _tabanBoy = 0.42f, _boy = 0.42f, _arucoY = -1f;
        float _gorunurluk = 1f;
        bool _ortulu = true;
        /// <summary>Modelin tepe yüksekliği (m).</summary>
        public float Tepe => _boy;
        public int IsaretId { get; set; } = -1;
        public bool Kapi { get; private set; }
        public bool Kirik { get; set; }
        public float Parlama { get; set; }       // Taşma anında 1'e çıkar
        public bool Saklaniyor { get; set; }
        /// <summary>Bağlanma anında 1 yazılır, kendi söner: tabandan tepeye bir halka tırmanır, lamba parlar.</summary>
        public float BaglantiNabzi { get; set; }
        /// <summary>Kapı dönüşü çağırıyor (0–1): eşikteki ışık nefes alır gibi büyür.</summary>
        public float Cagri { get; set; }
        Transform _tirman;
        Renderer _tirmanR;
        Material _tirmanMat;
        float _cagri;

        public static KuleGorseli Yap(Transform ebeveyn, string ad, bool kapi)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(ebeveyn, false);
            var k = go.AddComponent<KuleGorseli>();
            k.Kapi = kapi;
            k.Kur();
            return k;
        }

        void Kur()
        {
            var V = StillhouseGorsel.V;
            _lamba = StillhouseGorsel.Efekt(new Color(1f, 0.72f, 0.3f, 1f), true, StillhouseGorsel.Yuvarlak);
            var t = transform;
            var model = Kapi ? V?.kapiModel : V?.kuleModel;
            if (model != null)
            {
                // Model doğrudan yerden (y = 0) başlar, boyu işaretin üst kenarını geçecek kadardır (YukseklikAyarla).
                // Kapı duvara yaslanır, kule duvarın dibinde kendi tabanının üstünde durur.
                _tabanBoy = _boy = Kapi ? 0.48f : 0.44f;
                var kok = StillhouseGorsel.ModelKoku(Kapi ? "KapiModel" : "KuleModel", model, _tabanBoy, 0f, null, 1f, null, t);
                _modelKok = kok.transform;
                if (kok.TryGetComponent<ModelGorunum>(out var mg)) mg.Derinliksiz = true;
                if (Kapi)
                {
                    // Kapının altından zemine sızan hafif soğuk ışık
                    _portal = StillhouseGorsel.Efekt(new Color(0.26f, 0.62f, 0.88f, 0.2f), true, StillhouseGorsel.Yuvarlak, 0.15f);
                    _portalR = StillhouseGorsel.YerDortgeni(t, "esikIsigi", 1f, _portal, 0.006f);
                    _portalR.transform.localPosition = new Vector3(0f, 0.006f, 0.10f);
                    _portalR.transform.localScale = new Vector3(0.62f, 0.34f, 1f);
                }
                _parilti = StillhouseGorsel.Parilti(t, "lamba", Vector3.zero, 0.05f, _lamba);
                _pariltiR = _parilti.GetComponent<Renderer>();
                Olcekle();
            }
            else
            {
                var celik = StillhouseGorsel.Hayalet(new Color(0.16f, 0.18f, 0.21f), new Color(0.55f, 0.6f, 0.7f), 0.8f);
                var pirinc = StillhouseGorsel.Hayalet(new Color(0.72f, 0.56f, 0.3f), new Color(1f, 0.85f, 0.5f), 0.8f);
                if (!Kapi)
                {
                    StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "taban", new Vector3(0, 0.006f, 0), new Vector3(0.12f, 0.006f, 0.12f), celik);
                    StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "direk", new Vector3(0, 0.15f, 0), new Vector3(0.018f, 0.145f, 0.018f), celik);
                    for (int i = 0; i < 3; i++)
                        StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "halka" + i, new Vector3(0, 0.12f + i * 0.06f, 0), new Vector3(0.06f - i * 0.012f, 0.004f, 0.06f - i * 0.012f), pirinc);
                    StillhouseGorsel.Parca(PrimitiveType.Sphere, t, "tepe", new Vector3(0, 0.3f, 0), Vector3.one * 0.022f, pirinc);
                    _parilti = StillhouseGorsel.Parilti(t, "lamba", new Vector3(0, 0.3f, 0), 0.09f, _lamba);
                }
                else
                {
                    StillhouseGorsel.Parca(PrimitiveType.Cube, t, "esik", new Vector3(0, 0.008f, 0), new Vector3(0.36f, 0.016f, 0.08f), celik);
                    StillhouseGorsel.Parca(PrimitiveType.Cube, t, "solDirek", new Vector3(-0.16f, 0.2f, 0), new Vector3(0.035f, 0.4f, 0.05f), celik);
                    StillhouseGorsel.Parca(PrimitiveType.Cube, t, "sagDirek", new Vector3(0.16f, 0.2f, 0), new Vector3(0.035f, 0.4f, 0.05f), celik);
                    StillhouseGorsel.Parca(PrimitiveType.Cube, t, "kemer", new Vector3(0, 0.41f, 0), new Vector3(0.38f, 0.035f, 0.06f), pirinc);
                    StillhouseGorsel.Parca(PrimitiveType.Cube, t, "levha", new Vector3(0, 0.45f, 0), new Vector3(0.16f, 0.04f, 0.01f), pirinc);
                    _portal = StillhouseGorsel.Efekt(new Color(0.45f, 0.75f, 1f, 0.55f), true, StillhouseGorsel.Yuvarlak, 0.3f);
                    var p = Ilkel.Yap(PrimitiveType.Quad, "portal", t);
                    p.transform.localPosition = new Vector3(0, 0.2f, 0);
                    p.transform.localScale = new Vector3(0.29f, 0.38f, 1f);
                    p.GetComponent<Renderer>().sharedMaterial = _portal;
                    _parilti = StillhouseGorsel.Parilti(t, "lamba", new Vector3(0, 0.47f, 0.02f), 0.1f, _lamba);
                }
            }
            _kivilcim = StillhouseGorsel.Efekt(new Color(1f, 0.55f, 0.25f, 1f), true, StillhouseGorsel.Kivilcim, 1f);
            _kivilcimT = StillhouseGorsel.Parilti(t, "kivilcim", new Vector3(0.02f, 0.18f, 0.02f), 0f, _kivilcim);
            _kivilcimR = _kivilcimT != null ? _kivilcimT.GetComponent<Renderer>() : null;
            _tirmanMat = StillhouseGorsel.Efekt(new Color(0.34f, 0.90f, 0.96f, 0f), true, StillhouseGorsel.Halka);
            _tirman = StillhouseGorsel.YerDortgeni(t, "baglantiHalkasi", 1f, _tirmanMat, 0.02f).transform;
            _tirmanR = _tirman.GetComponent<Renderer>();
            _tirmanR.enabled = false;
        }

        /// <summary>İşaretin merkez yüksekliğine göre modelin boyunu seçer. Model hep yerden başlar ve işareti geçer.</summary>
        public void YukseklikAyarla(float arucoMerkezY)
        {
            // İşaret yüksekliği ölçümü milimetrik oynar: 1,5 cm'den küçük fark boyu değiştirmez
            if (_arucoY >= 0f && Mathf.Abs(arucoMerkezY - _arucoY) < 0.015f) return;
            _arucoY = Mathf.Clamp(arucoMerkezY, 0.09f, 0.90f);
            _boy = Kapi ? Mathf.Clamp(_arucoY + 0.20f, 0.46f, 0.80f) : Mathf.Clamp(_arucoY + 0.16f, 0.42f, 0.66f);
            Olcekle();
        }

        void Olcekle()
        {
            float o = _boy / _tabanBoy;
            if (_modelKok != null)
            {
                _modelKok.localScale = Vector3.one * o;
                // Kapı derinliği boyunun 0,17'si, kulenin tabanı 0,67'si kadar: arkaları duvara değecek kadar öne alınır
                _modelKok.localPosition = new Vector3(0f, 0f, Kapi ? 0.085f * _boy + 0.004f : 0.34f * _boy + 0.01f);
            }
            if (_parilti != null)
                _parilti.localPosition = Kapi ? new Vector3(0f, 0.50f * _boy, 0.17f * _boy + 0.015f) : LambaYeri * _boy + new Vector3(0f, 0f, 0.34f * _boy + 0.01f);
        }

        // Kule modelinin cam ampulü (model boyuna göre, kule merkezinden)
        static readonly Vector3 LambaYeri = new Vector3(-0.12f, 0.25f, 0.14f);

        /// <summary>
        /// Kule ve Kapı yalnız işaretleri açıkça görülürken çizilir (karar, kullanıcı). Kamera 360° gördüğü için bakış yönü
        /// fark etmez: 14 Ara turunda önü açık işaretler 2,5 m'ye kadar karelerin %90'ında okundu, 0,8 sn'den uzun
        /// okunmama yalnız %1-3. Daha uzun süre görülmüyorsa arada eşya var ya da çok uzak demektir.
        /// </summary>
        bool OrtuluMu(float uzak)
        {
            if (IsaretId < 0 || IsaretYasiKaynagi == null) return false;
            float yas = IsaretYasiKaynagi(IsaretId);
            // Dibindeyken (saklanırken) işaret kameranın tepesinde kalıp okunamayabilir
            float sinir = uzak < 0.45f ? 6f : 0.8f;
            if (yas < sinir * 0.5f) _ortulu = false;
            else if (yas > sinir) _ortulu = true;
            return _ortulu;
        }

        void Update()
        {
            if (_kam == null) _kam = Camera.main;
            if (_ob == null && _modelKok != null && _modelKok.Find("TemasGolgesi") != null)
            {
                // Model ve gölgesi kurulduktan sonra eklenir ki hepsi birlikte belirip kaybolsun
                _ob = gameObject.AddComponent<DerinlikliARObjesi>();
                _ob.DuvarSabiti = true;
                _ob.EsyayaGirinceErisin = false;
            }
            float hedefAlfa = 1f;
            if (_kam != null)
            {
                Vector3 d = transform.position - _kam.transform.position;
                float uzak = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                hedefAlfa = OrtuluMu(uzak) ? 0f : Mathf.Clamp01((3.6f - uzak) / 0.8f);
                // Konum uzun süredir bilinmiyorsa kule yanlış yerde durmasın
                if (PozGuvenKaynagi != null) hedefAlfa *= Mathf.InverseLerp(0.05f, 0.25f, PozGuvenKaynagi());
            }
            _gorunurluk = Mathf.MoveTowards(_gorunurluk, hedefAlfa, Time.unscaledDeltaTime * 3.8f);
            if (_ob != null)
            {
                _ob.SenaryoAlfa = _gorunurluk;
                if (DerinlikGorunurlukSistemi.Aktif == null) _ob.GorunurlukUygula(1f);
            }

            bool efektAcik = _gorunurluk > 0.05f;
            if (_pariltiR != null) _pariltiR.enabled = efektAcik;
            if (_portalR != null) _portalR.enabled = efektAcik;
            if (_kivilcimR != null) _kivilcimR.enabled = efektAcik;

            float z = Time.time;
            Color lamba = Kirik ? new Color(1f, 0.2f, 0.12f)
                : Saklaniyor ? new Color(0.30f, 0.88f, 0.96f)
                : Kapi ? new Color(0.55f, 0.82f, 1f) : new Color(1f, 0.74f, 0.32f);
            float yanma = Kirik ? (Mathf.PerlinNoise(z * 9f, 0.3f) > 0.45f ? 1f : 0.15f) : 0.75f + 0.25f * Mathf.Sin(z * 2.2f);
            if (Saklaniyor) yanma = 1.15f + 0.18f * Mathf.Sin(z * 2.6f);
            lamba = Color.Lerp(lamba, new Color(1f, 0.15f, 0.1f), Parlama);
            BaglantiNabzi = Mathf.MoveTowards(BaglantiNabzi, 0f, Time.deltaTime / 1.3f);
            _cagri = Mathf.MoveTowards(_cagri, Cagri, Time.deltaTime / 0.8f);
            float tk = 1f - BaglantiNabzi;
            bool tirman = efektAcik && BaglantiNabzi > 0.01f && tk < 0.72f;
            if (_tirmanR.enabled != tirman) _tirmanR.enabled = tirman;
            if (tirman)
            {
                float y = Mathf.SmoothStep(0f, 1f, tk / 0.66f);
                float orta = Kapi ? 0.085f * _boy : 0.34f * _boy;
                _tirman.localPosition = new Vector3(0f, Mathf.Lerp(0.02f, _boy * 0.92f, y), orta);
                _tirman.localScale = new Vector3(1f, 1f, 1f) * (_boy * Mathf.Lerp(1.15f, 0.45f, y));
                _tirmanMat.SetColor("_BaseColor", new Color(0.34f, 0.90f, 0.96f, 0.85f * Mathf.Sin(Mathf.Clamp01(tk / 0.72f) * Mathf.PI) * _gorunurluk));
            }
            yanma += BaglantiNabzi * BaglantiNabzi * 1.8f;
            _lamba.SetColor("_BaseColor", lamba * (yanma + Parlama * 2f) * _gorunurluk);
            if (_parilti != null) _parilti.localScale = Vector3.one * (Kapi ? 0.06f : 0.05f) * (1f + Parlama * 1.4f + BaglantiNabzi * 1.5f);
            if (_portal != null) _portal.SetColor("_BaseColor", Color.Lerp(new Color(0.45f, 0.75f, 1f), new Color(1f, 0.3f, 0.2f), Parlama) * (0.45f + 0.15f * Mathf.Sin(z * 1.7f) + _cagri * (0.45f + 0.40f * Mathf.Sin(z * 2.6f))) * _gorunurluk);
            if (_kivilcimT != null)
            {
                bool cak = efektAcik && Kirik && Mathf.PerlinNoise(z * 6f, 1.7f) > 0.62f;
                _kivilcimT.localScale = Vector3.one * (cak ? 0.045f : 0f);
                _kivilcimT.localPosition = new Vector3(Mathf.Sin(z * 13f) * 0.05f, _boy * 0.45f + Mathf.Sin(z * 7f) * 0.06f, _boy * 0.5f);
            }
        }
    }

    /// <summary>
    /// Seçenek 2 — Kuleye bağlanma anında tepeden dışa doğru yumuşakça genişleyen 3 camgöbeği frekans dalgası
    /// ve kule tepesinden robota süzülen yumuşak yarı saydam ışık nabzı.
    /// </summary>
    public sealed class SinyalIsini : MonoBehaviour
    {
        const float Sure = 2.6f;
        const int DalgaSayisi = 3;

        static Texture2D _halkaDoku;
        Transform _hedef;
        Transform[] _dalgalar;
        Material[] _dalgaMat;
        Transform _nabiz;
        Material _nabizMat;
        float _t;

        static Texture2D HalkaDoku()
        {
            if (_halkaDoku != null) return _halkaDoku;
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float m = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(m, m)) / m;
                    // Yumuşak gaussian halka (sert çizgi yok!)
                    float h = Mathf.Exp(-Mathf.Pow((r - 0.76f) / 0.11f, 2f));
                    float ic = Mathf.Exp(-Mathf.Pow(r / 0.35f, 2f)) * 0.16f;
                    float a = Mathf.Clamp01(h + ic);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply();
            return _halkaDoku = t;
        }

        public static void Baslat(Transform hedef)
        {
            if (hedef == null) return;
            var go = new GameObject("SinyalIsini");
            var s = go.AddComponent<SinyalIsini>();
            s.Kur(hedef);
        }

        void Kur(Transform hedef)
        {
            _hedef = hedef;
            _dalgalar = new Transform[DalgaSayisi];
            _dalgaMat = new Material[DalgaSayisi];
            var doku = HalkaDoku();
            for (int i = 0; i < DalgaSayisi; i++)
            {
                _dalgaMat[i] = StillhouseGorsel.Efekt(new Color(0.32f, 0.90f, 0.96f, 0f), true, doku, 0.08f, true);
                _dalgalar[i] = StillhouseGorsel.Parilti(transform, "dalga" + i, Vector3.zero, 0.12f, _dalgaMat[i]);
            }
            _nabizMat = StillhouseGorsel.Efekt(new Color(0.55f, 0.94f, 1f, 0f), true, StillhouseGorsel.Yuvarlak, 0.12f, true);
            _nabiz = StillhouseGorsel.Parilti(transform, "nabiz", Vector3.zero, 0.14f, _nabizMat);
        }

        void Update()
        {
            _t += Time.deltaTime;
            var kam = Camera.main;
            if (_t >= Sure || _hedef == null || kam == null) { Destroy(gameObject); return; }

            float genel = Mathf.Sin(Mathf.Clamp01(_t / Sure) * Mathf.PI);
            Vector3 kuleTepe = _hedef.position + _hedef.forward * 0.12f + Vector3.up * (_hedef.TryGetComponent<KuleGorseli>(out var kg) ? kg.Tepe : 0.45f);
            Vector3 robotOn = kam.transform.position + kam.transform.forward * 0.28f + Vector3.down * 0.10f;
            // Kulenin dibindeyken halkalar görüşü kaplamasın: boyları uzaklıkla birlikte küçülür
            float olcek = Mathf.Clamp(Vector3.Distance(kam.transform.position, kuleTepe) / 2.4f, 0.26f, 1f);

            // 3 eşmerkezli yumuşak camgöbeği frekans dalgası
            for (int i = 0; i < DalgaSayisi; i++)
            {
                float faz = ((_t * 0.85f) + (float)i / DalgaSayisi) % 1f;
                float a = Mathf.Sin(faz * Mathf.PI) * (1f - faz * 0.35f) * 0.58f * genel;
                _dalgaMat[i].SetColor("_BaseColor", new Color(0.34f, 0.90f, 0.96f, a));
                _dalgalar[i].position = kuleTepe;
                _dalgalar[i].localScale = Vector3.one * ((0.20f + faz * 0.92f) * olcek);
            }

            // Kule tepesinden robota yumuşakça süzülen yarı saydam sinyal nabzı
            float u = (_t * 0.95f) % 1f;
            _nabiz.position = Vector3.Lerp(kuleTepe, robotOn, u);
            float na = Mathf.Sin(u * Mathf.PI) * 0.42f * genel;
            _nabizMat.SetColor("_BaseColor", new Color(0.58f, 0.95f, 1f, na));
            _nabiz.localScale = Vector3.one * ((0.12f + 0.14f * Mathf.Sin(u * Mathf.PI)) * olcek);
        }
    }
}
