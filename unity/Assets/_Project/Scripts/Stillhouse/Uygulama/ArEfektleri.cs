using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Odadaki küçük ışık ve sis taneleri: varlığın belirdiği ve geçtiği yerde zemine yayılan sis, ayağının altındaki
    /// soluk ışık, kancaya emilen kıvılcımlar ve far hüzmesinde süzülen toz. Hepsi tek ağ ve tek çizimdir, telefonu yormaz.
    /// Sis yalnız varlığın gerçekten yürüdüğü açık zeminde doğar, mobilyanın üstüne ya da duvara düşmez.
    /// </summary>
    public sealed class ArEfektleri : MonoBehaviour
    {
        public enum Bicim { Sis, Nokta, Halka }

        const int TozN = 24, IsikN = 4, TaneN = 148, Toplam = TozN + IsikN + TaneN;

        struct Tane
        {
            public float Yas, Omur, Boy0, Boy1, Alfa, Aci, Donus;
            public Vector3 Yer, Hiz, Orta;
            public Vector4 Renk;
            public Bicim Bicim;
            public bool Yerde, Emilir;
        }

        /// <summary>Kıvılcımların emildiği yer (robotun ön kancası), her kare yazılır.</summary>
        public Vector3 Kanca;
        /// <summary>Cereyan (m/sn): toz bu yöne süzülür.</summary>
        public Vector3 Esinti;
        /// <summary>Far hüzmesinin gücü (0 = sönük): toz yalnız ışıkta görünür.</summary>
        public float Far01;

        readonly Tane[] _tane = new Tane[TaneN];
        readonly Vector3[] _toz = new Vector3[TozN];
        readonly Vector4[] _tozHiz = new Vector4[TozN];
        readonly (Vector2 yer, Vector3 renk, float alfa, float boy)[] _isik = new (Vector2, Vector3, float, float)[IsikN];
        readonly Vector3[] _kose = new Vector3[Toplam * 4];
        readonly Color32[] _renk = new Color32[Toplam * 4];
        readonly Vector2[] _uv = new Vector2[Toplam * 4];
        int _sira;
        bool _tozKuruldu, _uvKirli = true;
        Mesh _ag;
        Material _mat;
        MeshRenderer _cizer;
        static Texture2D _atlas;

        public static ArEfektleri Yap(Transform ebeveyn)
        {
            var go = new GameObject("ArEfektleri");
            go.transform.SetParent(ebeveyn, false);
            var e = go.AddComponent<ArEfektleri>();
            e._ag = new Mesh { name = "ArEfektleri" };
            e._ag.MarkDynamic();
            var uc = new int[Toplam * 6];
            for (int i = 0; i < Toplam; i++)
            {
                int b = i * 4, u = i * 6;
                uc[u] = b; uc[u + 1] = b + 2; uc[u + 2] = b + 1; uc[u + 3] = b; uc[u + 4] = b + 3; uc[u + 5] = b + 2;
                e.UvYaz(i, i < TozN || i < TozN + IsikN ? Bicim.Nokta : Bicim.Sis, 0);
            }
            e._ag.vertices = e._kose;
            e._ag.uv = e._uv;
            e._ag.colors32 = e._renk;
            e._ag.triangles = uc;
            e._ag.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            go.AddComponent<MeshFilter>().sharedMesh = e._ag;
            e._cizer = go.AddComponent<MeshRenderer>();
            e._cizer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            e._cizer.receiveShadows = false;
            e._mat = new Material(StillhouseGorsel.V.tilsimEfekt) { renderQueue = 3012 };
            e._mat.SetFloat("_Mod", 1f);
            e._mat.SetFloat("_Gorunur", 1f);
            e._mat.SetVector("_Renk", Vector4.one);
            e._mat.SetTexture("_BaseMap", Atlas());
            e._cizer.sharedMaterial = e._mat;
            return e;
        }

        /// <summary>2×2 doku: iki farklı sis öbeği, yumuşak ışık noktası, ince halka.</summary>
        static Texture2D Atlas()
        {
            if (_atlas != null) return _atlas;
            const int n = 256, y2 = n / 2;
            _atlas = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ArEfektAtlas" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int h = (x >= y2 ? 1 : 0) + (y >= y2 ? 2 : 0);
                    float u = (x % y2 + 0.5f) / y2, v = (y % y2 + 0.5f) / y2;
                    float r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f, a;
                    if (h < 2)
                    {
                        // Kenarı yırtık, içi bulutlu öbek: düz yuvarlak leke gibi durmaz
                        float s = h * 31.7f;
                        float g = 0.55f * Mathf.PerlinNoise(u * 3.1f + s, v * 3.1f) + 0.30f * Mathf.PerlinNoise(u * 7.3f + s, v * 7.3f + 5f) + 0.15f * Mathf.PerlinNoise(u * 15f, v * 15f + s);
                        a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - r) * 1.5f)) * Mathf.Clamp01((g - 0.22f) * 1.9f);
                    }
                    else if (h == 2) a = Mathf.Pow(Mathf.Clamp01(1f - r), 2f) * 0.75f + Mathf.Exp(-r * r * 60f) * 0.6f;
                    else a = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.07f, 2f)) + 0.12f * Mathf.Clamp01(1f - r);
                    px[y * n + x] = new Color(1f, 1f, 1f, r < 1f ? Mathf.Clamp01(a) : 0f);
                }
            _atlas.SetPixels(px);
            _atlas.Apply(true);
            return _atlas;
        }

        void UvYaz(int i, Bicim b, int tur)
        {
            int h = b == Bicim.Nokta ? 2 : b == Bicim.Halka ? 3 : tur & 1;
            float x = (h & 1) * 0.5f, y = (h >> 1) * 0.5f;
            const float p = 0.004f;
            int k = i * 4;
            _uv[k] = new Vector2(x + p, y + p); _uv[k + 1] = new Vector2(x + 0.5f - p, y + p);
            _uv[k + 2] = new Vector2(x + 0.5f - p, y + 0.5f - p); _uv[k + 3] = new Vector2(x + p, y + 0.5f - p);
            _uvKirli = true;
        }

        static Vector4 Dogrusal(Color c) { var l = c.linear; return new Vector4(l.r, l.g, l.b, 1f); }

        ref Tane Yeni(Bicim b)
        {
            _sira = (_sira + 1) % TaneN;
            UvYaz(TozN + IsikN + _sira, b, _sira);
            ref var t = ref _tane[_sira];
            t = default;
            t.Bicim = b;
            return ref t;
        }

        /// <summary>Zemine yayılan tek bir sis öbeği.</summary>
        public void Sis(Vector2 yer, Vector2 hiz, float boy0, float boy1, float omur, float alfa, Color renk)
        {
            ref var t = ref Yeni(Bicim.Sis);
            t.Yerde = true;
            t.Yer = new Vector3(yer.x, 0.011f + (_sira % 8) * 0.0007f, yer.y);
            t.Hiz = new Vector3(hiz.x, 0f, hiz.y);
            t.Boy0 = boy0; t.Boy1 = boy1; t.Omur = omur; t.Alfa = alfa;
            t.Aci = Random.Range(0f, 6.28f);
            t.Donus = Random.Range(-0.35f, 0.35f);
            t.Renk = Dogrusal(renk);
        }

        /// <summary>Zeminden kalkıp dağılan ya da yere yayılan sis halkası (belirme ve kaybolma).</summary>
        public void SisPatlamasi(Vector2 yer, int adet, float yaricap, Color renk, float alfa)
        {
            float bas = Random.Range(0f, 6.28f);
            for (int i = 0; i < adet; i++)
            {
                float a = bas + i * 6.283f / adet + Random.Range(-0.2f, 0.2f);
                var yon = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Sis(yer + yon * yaricap * 0.25f, yon * yaricap * Random.Range(0.55f, 0.95f), yaricap * 0.55f, yaricap * 1.15f, Random.Range(0.95f, 1.45f), alfa, renk);
            }
            for (int i = 0; i < 3; i++)
            {
                ref var t = ref Yeni(Bicim.Sis);
                t.Yer = new Vector3(yer.x + Random.Range(-0.06f, 0.06f), Random.Range(0.05f, 0.12f), yer.y + Random.Range(-0.06f, 0.06f));
                t.Hiz = new Vector3(0f, Random.Range(0.07f, 0.14f), 0f);
                t.Boy0 = yaricap * 0.40f; t.Boy1 = yaricap * 0.95f; t.Omur = Random.Range(0.8f, 1.2f); t.Alfa = alfa * 0.6f;
                t.Aci = Random.Range(0f, 6.28f);
                t.Donus = Random.Range(-0.6f, 0.6f);
                t.Renk = Dogrusal(renk);
            }
        }

        /// <summary>Varlıktan kancaya kavisle emilen kıvılcım.</summary>
        public void Emilen(Vector3 bas, float omur, float boy, float alfa, Color renk, float gecikme = 0f)
        {
            ref var t = ref Yeni(Bicim.Nokta);
            t.Emilir = true;
            t.Yer = bas;
            t.Orta = Vector3.Lerp(bas, Kanca, 0.45f) + Random.insideUnitSphere * 0.16f + Vector3.up * 0.07f;
            t.Omur = omur; t.Yas = -gecikme;
            t.Boy0 = boy; t.Boy1 = boy * 0.45f; t.Alfa = alfa;
            t.Renk = Dogrusal(renk);
        }

        /// <summary>Havada yukarı/yana saçılan kıvılcım, kor, elektrik, portal ya da onarım tanesi.</summary>
        public void Kivilcim(Vector3 yer, Vector3 hiz, float boy0, float boy1, float omur, float alfa, Color renk, float gecikme = 0f)
        {
            ref var t = ref Yeni(Bicim.Nokta);
            t.Yer = yer;
            t.Hiz = hiz;
            t.Omur = omur; t.Yas = -gecikme;
            t.Boy0 = boy0; t.Boy1 = boy1; t.Alfa = alfa;
            t.Renk = Dogrusal(renk);
        }

        /// <summary>Havada ya da zeminde büyüyüp sönen halka.</summary>
        public void HalkaAc(Vector3 yer, float boy0, float boy1, float omur, float alfa, Color renk, bool yerde, float gecikme = 0f)
        {
            ref var t = ref Yeni(Bicim.Halka);
            t.Yerde = yerde;
            t.Yer = yer;
            t.Boy0 = boy0; t.Boy1 = boy1; t.Omur = omur; t.Alfa = alfa; t.Yas = -gecikme;
            t.Renk = Dogrusal(renk);
        }

        /// <summary>Varlığın altındaki zemin ışığı. Alfa 0 ise çizilmez.</summary>
        public void ZeminIsigi(int i, Vector2 yer, Color renk, float alfa, float boy)
        {
            if (i < 0 || i >= IsikN) return;
            var l = renk.linear;
            _isik[i] = (yer, new Vector3(l.r, l.g, l.b), alfa, boy);
        }

        public void IsiklariSil() { for (int i = 0; i < IsikN; i++) _isik[i] = default; }

        void LateUpdate()
        {
            var kam = Camera.main;
            if (kam == null) { _cizer.enabled = false; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            var kt = kam.transform;
            Vector3 sag = kt.right, yukari = kt.up;
            bool varMi = TozCiz(kam, kt, sag, yukari, dt);

            for (int i = 0; i < IsikN; i++)
            {
                var q = _isik[i];
                if (q.alfa < 0.004f) { Bos(TozN + i); continue; }
                varMi = true;
                Dortgen(TozN + i, new Vector3(q.yer.x, 0.010f, q.yer.y), Vector3.right, Vector3.forward, q.boy * 0.5f, 0f, new Vector4(q.renk.x, q.renk.y, q.renk.z, 1f), q.alfa);
            }
            for (int i = 0; i < TaneN; i++)
            {
                ref var t = ref _tane[i];
                int s = TozN + IsikN + i;
                if (t.Omur <= 0f) { Bos(s); continue; }
                t.Yas += dt;
                if (t.Yas >= t.Omur) { t.Omur = 0f; Bos(s); continue; }
                if (t.Yas < 0f) { Bos(s); varMi = true; continue; }
                varMi = true;
                float k = t.Yas / t.Omur;
                Vector3 yer;
                float a;
                if (t.Emilir)
                {
                    // Önce varlıktan kopar, sonra hızlanarak kancaya çekilir
                    float e = k * k * (2f - k);
                    yer = Vector3.Lerp(Vector3.Lerp(t.Yer, t.Orta, e), Vector3.Lerp(t.Orta, Kanca, e), e);
                    a = Mathf.Clamp01(k / 0.12f) * (1f - Mathf.Clamp01((k - 0.88f) / 0.12f));
                }
                else
                {
                    // Sürtünmeyle yavaşlayarak açılır
                    float s01 = 1f - (1f - k) * (1f - k);
                    yer = t.Yer + t.Hiz * (t.Omur * 0.5f * s01);
                    a = t.Bicim == Bicim.Halka ? (1f - k) * Mathf.Clamp01(k / 0.08f) : Mathf.Clamp01(k / 0.18f) * (1f - k) * (1f - k * 0.3f);
                }
                float boy = Mathf.Lerp(t.Boy0, t.Boy1, 1f - (1f - k) * (1f - k)) * 0.5f;
                float aci = t.Aci + t.Donus * t.Yas;
                if (t.Yerde) Dortgen(s, yer, Vector3.right, Vector3.forward, boy, aci, t.Renk, a * t.Alfa);
                else Dortgen(s, yer, sag, yukari, boy, aci, t.Renk, a * t.Alfa);
            }
            _cizer.enabled = varMi;
            if (!varMi) return;
            _ag.vertices = _kose;
            _ag.colors32 = _renk;
            if (_uvKirli) { _ag.uv = _uv; _uvKirli = false; }
        }

        // Toz kutusu kamerayla gelir, taneler odada asılı kalır: ilerledikçe yanından akıp geçer
        static readonly Vector3 KutuYari = new Vector3(0.95f, 0.42f, 0.85f), KutuMerkez = new Vector3(0f, -0.02f, 1.15f);

        bool TozCiz(Camera kam, Transform kt, Vector3 sag, Vector3 yukari, float dt)
        {
            if (!_tozKuruldu)
            {
                _tozKuruldu = true;
                for (int i = 0; i < TozN; i++)
                {
                    _toz[i] = kt.TransformPoint(KutuMerkez + Vector3.Scale(KutuYari, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f))));
                    _tozHiz[i] = new Vector4(Random.Range(-0.018f, 0.018f), Random.Range(-0.010f, 0.012f), Random.Range(-0.018f, 0.018f), Random.Range(0.0026f, 0.0056f));
                }
            }
            if (Far01 < 0.02f) { for (int i = 0; i < TozN; i++) Bos(i); return false; }
            float yt = Mathf.Tan(kam.fieldOfView * 0.5f * Mathf.Deg2Rad), xt = yt * kam.aspect, z = Time.time;
            for (int i = 0; i < TozN; i++)
            {
                var h = _tozHiz[i];
                _toz[i] += (new Vector3(h.x + 0.008f * Mathf.Sin(z * 0.7f + i), h.y, h.z + 0.008f * Mathf.Cos(z * 0.6f + i * 2f)) + Esinti) * dt;
                var l = kt.InverseTransformPoint(_toz[i]) - KutuMerkez;
                bool tasti = false;
                for (int e = 0; e < 3; e++)
                {
                    float y = KutuYari[e];
                    if (Mathf.Abs(l[e]) <= y) continue;
                    l[e] = Mathf.Repeat(l[e] + y, 2f * y) - y;
                    tasti = true;
                }
                if (tasti) _toz[i] = kt.TransformPoint(l + KutuMerkez);
                float kenar = Mathf.Clamp01((1f - Mathf.Abs(l.x / KutuYari.x)) * 4f) * Mathf.Clamp01((1f - Mathf.Abs(l.y / KutuYari.y)) * 4f) * Mathf.Clamp01((1f - Mathf.Abs(l.z / KutuYari.z)) * 3f);
                var g = l + KutuMerkez;
                float ux = g.x / (g.z * xt) / 0.62f, uy = (g.y / (g.z * yt) + 0.12f) / 0.75f;
                float huzme = Mathf.Exp(-(ux * ux + uy * uy) * 1.6f);
                float a = Far01 * kenar * huzme * (0.55f + 0.45f * Mathf.Sin(z * (0.9f + i * 0.13f) + i * 1.7f)) * 0.62f;
                if (a < 0.01f) { Bos(i); continue; }
                Dortgen(i, _toz[i], sag, yukari, h.w, 0f, TozRengi, a);
            }
            return true;
        }
        static readonly Vector4 TozRengi = new Vector4(1f, 0.90f, 0.72f, 1f);

        void Bos(int i)
        {
            int b = i * 4;
            _kose[b] = _kose[b + 1] = _kose[b + 2] = _kose[b + 3] = Vector3.zero;
            _renk[b] = _renk[b + 1] = _renk[b + 2] = _renk[b + 3] = default;
        }

        void Dortgen(int i, Vector3 yer, Vector3 x, Vector3 y, float yari, float aci, Vector4 renk, float alfa)
        {
            int b = i * 4;
            float c = Mathf.Cos(aci) * yari, s = Mathf.Sin(aci) * yari;
            Vector3 u = x * c + y * s, v = y * c - x * s;
            _kose[b] = yer - u - v; _kose[b + 1] = yer + u - v; _kose[b + 2] = yer + u + v; _kose[b + 3] = yer - u + v;
            var k = (Color32)new Color(Mathf.Clamp01(renk.x), Mathf.Clamp01(renk.y), Mathf.Clamp01(renk.z), Mathf.Clamp01(alfa));
            _renk[b] = _renk[b + 1] = _renk[b + 2] = _renk[b + 3] = k;
        }

        void OnDestroy()
        {
            if (_ag != null) Destroy(_ag);
            if (_mat != null) Destroy(_mat);
        }
    }
}
