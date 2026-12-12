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
        public Shader hayalet, golge, efekt, kutu, lit;
        public TextAsset sahaKitabi;
    }

    /// <summary>Kodla üretilen AR görselleri: malzemeler, dokular, kuleler, alet efektleri.</summary>
    public static class StillhouseGorsel
    {
        public static StillhouseVarliklar V;

        static Texture2D _yuvarlak, _halka, _kivilcim;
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

        /// <summary>Tuzdaki iz: yaratığa göre kırağı, minik ayak, tırnak, is, iri pençe, belirsiz leke.</summary>
        public static Texture2D TuzIzi(YaratikId? kim)
        {
            int k = kim.HasValue ? (int)kim.Value : 99;
            if (_izler.TryGetValue(k, out var t)) return t;
            var rng = new System.Random(k * 31 + 7);
            const int n = 128;
            var px = new Color[n * n];
            void Nokta(float cx, float cy, float r, float a)
            {
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = new Vector2(x / (float)n - cx, y / (float)n - cy).magnitude;
                        if (d < r) px[y * n + x].a = Mathf.Max(px[y * n + x].a, a * (1f - d / r));
                    }
            }
            Color renk = Color.white;
            switch (kim)
            {
                case YaratikId.Karakoncolos:   // kırağı: açık mavi buz kristalleri
                    renk = new Color(0.8f, 0.92f, 1f);
                    for (int i = 0; i < 70; i++) Nokta((float)rng.NextDouble() * 0.8f + 0.1f, (float)rng.NextDouble() * 0.8f + 0.1f, 0.02f + (float)rng.NextDouble() * 0.05f, 0.9f);
                    break;
                case YaratikId.Kobold:         // minik ayak izleri, çift çift
                    renk = new Color(0.12f, 0.1f, 0.09f);
                    for (int i = 0; i < 6; i++) { float y = 0.15f + i * 0.13f; float x = 0.45f + (i % 2) * 0.12f; Nokta(x, y, 0.035f, 0.85f); Nokta(x + 0.02f, y + 0.04f, 0.018f, 0.85f); }
                    break;
                case YaratikId.Gremlin:        // tırnak izleri: ince çizgiler
                    renk = new Color(0.15f, 0.13f, 0.12f);
                    for (int c = 0; c < 4; c++) for (int s = 0; s < 22; s++) Nokta(0.3f + c * 0.12f + s * 0.008f, 0.25f + s * 0.022f, 0.012f, 0.9f);
                    break;
                case YaratikId.Ifrit:          // isle kararma
                    renk = new Color(0.05f, 0.04f, 0.035f);
                    Nokta(0.5f, 0.5f, 0.42f, 0.85f);
                    for (int i = 0; i < 12; i++) Nokta(0.5f + ((float)rng.NextDouble() - 0.5f) * 0.6f, 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.6f, 0.12f, 0.6f);
                    break;
                case YaratikId.Barghest:       // iri pençe: büyük taban + 4 parmak
                    renk = new Color(0.1f, 0.08f, 0.07f);
                    Nokta(0.5f, 0.42f, 0.14f, 0.9f);
                    for (int i = 0; i < 4; i++) Nokta(0.32f + i * 0.12f, 0.66f + (i == 1 || i == 2 ? 0.05f : 0f), 0.06f, 0.9f);
                    break;
                case YaratikId.Changeling:     // silik, yarım kalmış iz
                    renk = new Color(0.4f, 0.42f, 0.5f);
                    for (int i = 0; i < 5; i++) Nokta(0.3f + i * 0.1f, 0.3f + i * 0.09f, 0.05f, 0.35f);
                    break;
                default:                       // dökülen tuz yığını (iz yok)
                    renk = new Color(0.95f, 0.95f, 0.92f);
                    Nokta(0.5f, 0.5f, 0.35f, 0.95f);
                    for (int i = 0; i < 40; i++) Nokta(0.5f + ((float)rng.NextDouble() - 0.5f) * 0.8f, 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.8f, 0.02f, 0.9f);
                    break;
            }
            for (int i = 0; i < px.Length; i++) px[i] = new Color(renk.r, renk.g, renk.b, px[i].a);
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
        void LateUpdate()
        {
            var k = Camera.main;
            if (k != null) transform.rotation = Quaternion.LookRotation(transform.position - k.transform.position, Vector3.up);
        }
    }

    /// <summary>
    /// Sinyal Kulesi ya da Kapı: duvardaki işaretin dibinde duran küçük anten direği. Kapı daha büyük, ortasında
    /// portal ışığı var. Kırık kule kıvılcımlıdır, lambası kırmızı titrer.
    /// </summary>
    public sealed class KuleGorseli : MonoBehaviour
    {
        Material _lamba, _portal, _kivilcim;
        Transform _parilti, _portalYuz, _kivilcimT;
        public bool Kapi { get; private set; }
        public bool Kirik { get; set; }
        public float Parlama { get; set; }       // Taşma anında 1'e çıkar
        public bool Saklaniyor { get; set; }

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
                // ArUco kâğıdını tamamen örtecek boyut ve zemin hizası
                float boy = Kapi ? 0.76f : 0.62f;
                StillhouseGorsel.ModelKoku(Kapi ? "KapiModel" : "KuleModel", model, boy, 0f, null, 1f, null, t);
                if (Kapi)
                {
                    // Kapının dairesel orta açıklığında canlı mavi-kehribar portal parıltısı
                    _portal = StillhouseGorsel.Efekt(new Color(0.32f, 0.78f, 1f, 0.82f), true, StillhouseGorsel.Yuvarlak, 0.35f);
                    var p = Ilkel.Yap(PrimitiveType.Quad, "portal", t);
                    p.transform.localPosition = new Vector3(0f, boy * 0.44f, 0.045f);
                    p.transform.localScale = new Vector3(boy * 0.46f, boy * 0.46f, 1f);
                    p.GetComponent<Renderer>().sharedMaterial = _portal;
                    _portalYuz = p.transform;

                    var halkaMat = StillhouseGorsel.Efekt(new Color(0.95f, 0.78f, 0.38f, 0.68f), true, StillhouseGorsel.Halka, 0.25f);
                    var h = Ilkel.Yap(PrimitiveType.Quad, "portalHalka", t);
                    h.transform.localPosition = new Vector3(0f, boy * 0.44f, 0.052f);
                    h.transform.localScale = new Vector3(boy * 0.42f, boy * 0.42f, 1f);
                    h.GetComponent<Renderer>().sharedMaterial = halkaMat;
                }
                _parilti = StillhouseGorsel.Parilti(t, "lamba", new Vector3(0, boy + 0.03f, 0.03f), Kapi ? 0.14f : 0.12f, _lamba);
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
                    _portalYuz = p.transform;
                    _parilti = StillhouseGorsel.Parilti(t, "lamba", new Vector3(0, 0.47f, 0.02f), 0.1f, _lamba);
                }
            }
            _kivilcim = StillhouseGorsel.Efekt(new Color(1f, 0.55f, 0.25f, 1f), true, StillhouseGorsel.Kivilcim, 1f);
            _kivilcimT = StillhouseGorsel.Parilti(t, "kivilcim", new Vector3(0.03f, 0.2f, 0.02f), 0f, _kivilcim);
        }

        void Update()
        {
            float z = Time.time;
            Color lamba = Kirik ? new Color(1f, 0.2f, 0.12f) : Kapi ? new Color(0.55f, 0.82f, 1f) : new Color(1f, 0.74f, 0.32f);
            float yanma = Kirik ? (Mathf.PerlinNoise(z * 9f, 0.3f) > 0.45f ? 1f : 0.15f) : 0.75f + 0.25f * Mathf.Sin(z * 2.2f);
            if (Saklaniyor) yanma = 1.3f;
            lamba = Color.Lerp(lamba, new Color(1f, 0.15f, 0.1f), Parlama);
            _lamba.SetColor("_BaseColor", lamba * (yanma + Parlama * 2f));
            if (_parilti != null) _parilti.localScale = Vector3.one * (Kapi ? 0.1f : 0.09f) * (1f + Parlama * 1.5f);
            if (_portal != null) _portal.SetColor("_BaseColor", Color.Lerp(new Color(0.45f, 0.75f, 1f), new Color(1f, 0.3f, 0.2f), Parlama) * (0.45f + 0.15f * Mathf.Sin(z * 1.7f)));
            if (_kivilcimT != null)
            {
                bool cak = Kirik && Mathf.PerlinNoise(z * 6f, 1.7f) > 0.62f;
                _kivilcimT.localScale = Vector3.one * (cak ? 0.08f : 0f);
                _kivilcimT.localPosition = new Vector3(Mathf.Sin(z * 13f) * 0.03f, 0.18f + Mathf.Sin(z * 7f) * 0.05f, 0.02f);
            }
        }
    }

    /// <summary>
    /// Bir Kapı veya Sinyal Kulesi ilk kez tanındığında robottan kuleye 2,8 sn boyunca akan sinyal dalgası animasyonu.
    /// </summary>
    public sealed class SinyalIsini : MonoBehaviour
    {
        const float Sure = 2.8f;
        const int NoktaSayisi = 9;

        Transform _hedef;
        Transform[] _noktalar;
        Material _mat;
        float _t;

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
            _mat = StillhouseGorsel.Efekt(new Color(0.42f, 0.88f, 1f, 0.9f), true, StillhouseGorsel.Yuvarlak, 0.15f, true);
            _noktalar = new Transform[NoktaSayisi];
            for (int i = 0; i < NoktaSayisi; i++)
                _noktalar[i] = StillhouseGorsel.Parilti(transform, "s" + i, Vector3.zero, 0.08f, _mat);
        }

        void Update()
        {
            _t += Time.deltaTime;
            var kam = Camera.main;
            if (_t >= Sure || _hedef == null || kam == null) { Destroy(gameObject); return; }

            float oran = _t / Sure;
            float alfa = Mathf.Sin(Mathf.Clamp01(oran) * Mathf.PI);
            _mat.SetColor("_BaseColor", Color.Lerp(new Color(0.96f, 0.76f, 0.34f, alfa), new Color(0.35f, 0.85f, 1f, alfa), oran));

            Vector3 bas = kam.transform.position + kam.transform.forward * 0.25f + Vector3.down * 0.08f;
            Vector3 bit = _hedef.position + Vector3.up * 0.34f;
            for (int i = 0; i < NoktaSayisi; i++)
            {
                float u = ((_t * 1.45f) + (float)i / NoktaSayisi) % 1f;
                Vector3 p = Vector3.Lerp(bas, bit, u);
                p.y += Mathf.Sin(u * Mathf.PI) * 0.12f;
                _noktalar[i].position = p;
                float b = (0.045f + 0.055f * Mathf.Sin(u * Mathf.PI)) * (0.6f + 0.4f * alfa);
                _noktalar[i].localScale = Vector3.one * b;
            }
        }
    }
}
