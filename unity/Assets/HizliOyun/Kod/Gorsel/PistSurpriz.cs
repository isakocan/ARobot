using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Pistin engelleri: koni öbeği, benzin birikintisi, lastik yığını, yolu geçen yengeç. Bir de gökten atılan altınlar.
    /// Her engel kendi türüyle çizilir ve büyütülür. Eskiden boyu sırasına bakılarak seçiliyordu, bazı dizilişlerde benzin kocaman, koni incecik oluyordu.
    /// </summary>
    public sealed partial class PistNesneleri
    {
        sealed class Parcasi { public Transform T; public Vector3 Baz, Hiz, DonHiz; public Quaternion BazDon, Yat; public bool Uctu, Yerde; }
        sealed class EngelGorsel
        {
            public Transform Kok; public EngelTur Tur; public readonly List<Parcasi> Parcalar = new List<Parcasi>(); public readonly List<Transform> Golgeler = new List<Transform>();
            public YaratikModeli Yengec; public float Yas, Zip, ZipHiz; public bool Vuruldu;
        }
        EngelGorsel[] _engel;
        readonly Dictionary<YarisOyunu.EkAltin, (Transform t, Transform g)> _yagmur = new Dictionary<YarisOyunu.EkAltin, (Transform, Transform)>();
        readonly List<YarisOyunu.EkAltin> _yagmurSil = new List<YarisOyunu.EkAltin>();
        Mesh _altinAg, _altinIcAg; Material _altinIcMat; Varliklar _vv;
        static Mesh _kutuAg, _lastikAg; static Texture2D _kutuDoku, _benzinDoku;

        void SurprizKur(Varliklar v)
        {
            _vv = v; _engel = new EngelGorsel[_y.Engeller.Length];
            for (int i = 0; i < _engel.Length; i++) _engel[i] = EngelKur(v, i);
        }

        // ---------------------------------------------------------------- kurulum
        EngelGorsel EngelKur(Varliklar v, int i)
        {
            var e = new EngelGorsel { Tur = _y.Turler[i], Kok = new GameObject("Engel_" + _y.Turler[i]).transform };
            e.Kok.SetParent(transform, false);
            e.Kok.SetPositionAndRotation(Yer(_y.Pist, _y.Engeller[i], 0f), Quaternion.Euler(0f, _y.Pist.YawS(_y.Engeller[i].s), 0f));
            float dis = _y.Engeller[i].d >= 0f ? 1f : -1f;
            void Ekle(Transform t, float golge)
            {
                e.Parcalar.Add(new Parcasi { T = t, Baz = t.localPosition, BazDon = t.localRotation });
                if (golge <= 0f) return;
                var g = Bicim.Golge(v, e.Kok, golge, golge); g.localPosition = new Vector3(t.localPosition.x, 0.004f, t.localPosition.z); e.Golgeler.Add(g);
            }
            switch (e.Tur)
            {
                case EngelTur.Koni:
                    Ekle(KoniKur(v, e.Kok, 1.12f, new Vector3(0f, 0f, 0f), 0f), 0.13f);
                    Ekle(KoniKur(v, e.Kok, 0.72f, new Vector3(-0.066f, 0f, 0.052f), 25f), 0.085f);
                    Ekle(KoniKur(v, e.Kok, 0.72f, new Vector3(0.066f, 0f, 0.052f), -15f), 0.085f);
                    break;
                case EngelTur.Lastik:
                    var y1 = LastikKur(v, e.Kok, Color.white); y1.localPosition = new Vector3(-0.030f, 0.0175f, 0f); Ekle(y1, 0.15f);
                    var y2 = LastikKur(v, e.Kok, Ayarlar.Renk(0xFF4B3A)); y2.localPosition = new Vector3(-0.026f, 0.0525f, 0.003f); y2.localRotation = Quaternion.Euler(0f, 40f, 0f); Ekle(y2, 0f);
                    var y3 = LastikKur(v, e.Kok, Color.white); y3.localPosition = new Vector3(0.052f, 0.050f, 0.002f); y3.localRotation = Quaternion.Euler(0f, 0f, -72f); Ekle(y3, 0.10f);
                    break;
                case EngelTur.Yengec:
                    e.Yengec = YaratikModeli.Kur(v, "Crab", e.Kok, 0.105f);
                    foreach (var r in e.Yengec.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0018f);
                    e.Yengec.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    e.Golgeler.Add(Bicim.Golge(v, e.Kok, 0.13f, 0.11f));
                    break;
                default:
                    if (_benzinDoku == null) _benzinDoku = BenzinDokusu();
                    var b = Yerde(v, e.Kok, _benzinDoku, "Birikinti", 2).transform;
                    b.localPosition = new Vector3(0f, 0.005f, 0f); b.localRotation = Quaternion.Euler(0f, dis > 0f ? 0f : 180f, 0f); b.localScale = new Vector3(0.235f, 1f, 0.215f);
                    Ekle(BidonKur(v, e.Kok, new Vector3(dis * 0.062f, 0.021f, 0.058f), dis > 0f ? 62f : -62f), 0.10f);
                    break;
            }
            return e;
        }

        static Transform KoniKur(Varliklar v, Transform ust, float boy, Vector3 yer, float don)
        {
            const float h = 0.098f;
            var kok = new GameObject("Koni").transform; kok.SetParent(ust, false);
            kok.localPosition = yer; kok.localRotation = Quaternion.Euler(0f, don, 0f); kok.localScale = Vector3.one * boy;
            Vector2 C(float u, float fazla) => new Vector2(Mathf.Lerp(0.030f, 0.0075f, u) + fazla, Mathf.Lerp(0.011f, h, u));
            var turuncu = Bicim.Toon(v, Ayarlar.Renk(0xFF6414)); turuncu.SetFloat("_KonturKalinlik", 0.0016f);
            var beyaz = Bicim.Toon(v, Color.white); beyaz.SetFloat("_KonturKalinlik", 0f);
            var taban = PistAgi.Parca(kok, PrimitiveType.Cube, v, Color.white, null, Vector3.zero, Vector3.one);
            taban.GetComponent<MeshFilter>().sharedMesh = Bicim.YuvarlakKutu(0.28f); taban.transform.localPosition = new Vector3(0f, 0.0060f, 0f); taban.transform.localScale = new Vector3(0.082f, 0.012f, 0.082f); taban.GetComponent<Renderer>().sharedMaterial = turuncu;
            Bicim.Nesne("Govde", kok, Bicim.Dondur(new[] { new Vector2(0.034f, 0.011f), C(0f, 0f), C(0f, 0f), C(0.96f, 0f), C(0.96f, 0f), new Vector2(0.004f, h + 0.002f), new Vector2(0f, h + 0.002f) }, 28), turuncu);
            var alt = Bicim.Toon(v, Ayarlar.Renk(0x2A2E38)); alt.SetFloat("_KonturKalinlik", 0f);      // devrilince görünen içi boş alt yüz
            Bicim.Nesne("Alt", kok, Bicim.Dondur(new[] { new Vector2(0f, -0.0008f), new Vector2(0.027f, -0.0008f), new Vector2(0.027f, 0.001f) }, 24), alt);
            Bicim.Nesne("Serit1", kok, Bicim.Dondur(new[] { C(0.20f, 0.0008f), C(0.42f, 0.0008f) }, 28), beyaz);
            Bicim.Nesne("Serit2", kok, Bicim.Dondur(new[] { C(0.60f, 0.0008f), C(0.76f, 0.0008f) }, 28), beyaz);
            return kok;
        }

        static Transform LastikKur(Varliklar v, Transform ust, Color serit)
        {
            const float R = 0.043f, r = 0.0175f;
            if (_lastikAg == null)
            {
                var p = new Vector2[17];
                for (int k = 0; k < 17; k++) { float a = -k * Mathf.PI * 2f / 16f; float x = Mathf.Cos(a), y = Mathf.Sin(a); p[k] = new Vector2(R + r * Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.75f), r * Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 0.75f)); }
                System.Array.Reverse(p); _lastikAg = Bicim.Dondur(p, 28);
            }
            var kok = new GameObject("Lastik").transform; kok.SetParent(ust, false);
            var kara = Bicim.Toon(v, Ayarlar.Renk(0x3A3F4C)); kara.SetFloat("_KonturKalinlik", 0.0016f);
            Bicim.Nesne("Govde", kok, _lastikAg, kara);
            var renk = Bicim.Toon(v, serit); renk.SetFloat("_KonturKalinlik", 0f);
            float d = R + r + 0.0006f;
            Bicim.Nesne("Serit", kok, Bicim.Dondur(new[] { new Vector2(d, -0.0065f), new Vector2(d, 0.0065f) }, 28), renk);
            return kok;
        }

        static Transform BidonKur(Varliklar v, Transform ust, Vector3 yer, float don)
        {
            var kok = new GameObject("Bidon").transform; kok.SetParent(ust, false); kok.localPosition = yer; kok.localRotation = Quaternion.Euler(0f, don, 0f) * Quaternion.Euler(90f, 0f, 0f);
            GameObject K(string ad, Color renk, Vector3 q, Vector3 b, float yuv, float kontur)
            {
                var m = Bicim.Toon(v, renk); m.SetFloat("_KonturKalinlik", kontur);
                var g = Bicim.Nesne(ad, kok, Bicim.YuvarlakKutu(yuv), m); g.transform.localPosition = q; g.transform.localScale = b; return g;
            }
            var kirmizi = Ayarlar.Renk(0xE8322B);
            K("Govde", kirmizi, Vector3.zero, new Vector3(0.062f, 0.082f, 0.040f), 0.22f, 0.0016f);
            K("Etiket", Ayarlar.Altin, new Vector3(0f, -0.004f, 0f), new Vector3(0.040f, 0.034f, 0.0415f), 0.2f, 0f);
            K("Kulp", kirmizi, new Vector3(-0.008f, 0.047f, 0f), new Vector3(0.036f, 0.010f, 0.014f), 0.4f, 0.0012f);
            K("Agiz", Ayarlar.Renk(0x2B2F3C), new Vector3(0.022f, 0.050f, 0f), new Vector3(0.014f, 0.020f, 0.014f), 0.3f, 0.0010f);
            return kok;
        }

        /// <summary>Koyu, parlak, kenarında gökkuşağı film olan birikinti. Kenarı yumuşak, içinde iki ışık yansıması var.</summary>
        static Texture2D BenzinDokusu()
        {
            const int b = 256;
            var d = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            var top = new[] { new Vector3(-0.06f, -0.04f, 0.56f), new Vector3(0.34f, 0.20f, 0.34f), new Vector3(-0.40f, 0.26f, 0.28f), new Vector3(0.24f, -0.38f, 0.30f), new Vector3(-0.44f, -0.34f, 0.20f), new Vector3(0.52f, 0.46f, 0.20f) };
            var c = new Color[b * b];
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    var q = new Vector2((x + 0.5f) / b * 2f - 1f, (y + 0.5f) / b * 2f - 1f); float f = 0f;
                    foreach (var t in top) { float u = (q - new Vector2(t.x, t.y)).sqrMagnitude / (t.z * t.z); f += Mathf.Exp(-u * 1.6f); }
                    float ic = f - 0.42f;      // 0 kenar, içeri doğru artar
                    foreach (var dam in new[] { new Vector3(0.76f, -0.14f, 0.075f), new Vector3(-0.78f, 0.04f, 0.055f), new Vector3(0.02f, 0.74f, 0.06f) }) ic = Mathf.Max(ic, (dam.z - Vector2.Distance(q, new Vector2(dam.x, dam.y))) * 2.4f);
                    float dalga = q.x * 1.7f + 0.8f * Mathf.Sin(q.y * 3.1f + 0.6f) + 0.5f * Mathf.Sin(q.x * 4.3f - q.y * 2.2f);
                    var film = Color.HSVToRGB(Mathf.Repeat(ic * 1.15f + dalga * 0.22f + 0.52f, 1f), 0.62f, 1f);
                    float filmGuc = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.16f, ic)) * Mathf.Lerp(0.80f, 0.16f, Mathf.InverseLerp(0.16f, 0.75f, ic));
                    var r = Color.Lerp(Ayarlar.Renk(0x17131F), film, filmGuc);
                    float I(float px, float py, float ex, float ey) { var w = new Vector2(q.x - px, q.y - py); w = new Vector2(w.x * 0.82f + w.y * 0.57f, -w.x * 0.57f + w.y * 0.82f); return Mathf.Clamp01(1.6f - 1.6f * new Vector2(w.x / ex, w.y / ey).magnitude); }
                    r = Color.Lerp(r, Color.white, Mathf.Max(I(-0.24f, 0.16f, 0.20f, 0.055f), I(0.02f, 0.24f, 0.065f, 0.045f)) * 0.92f);
                    r.a = Mathf.Clamp01(ic * 26f) * 0.96f;
                    c[y * b + x] = r;
                }
            d.SetPixels(c); d.Apply();
            return d;
        }

        static float Cizgi(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)); }
        /// <summary>128'lik karede soru işaretine uzaklık (içerisi eksi).</summary>
        static float Soru(Vector2 p)
        {
            var o = new Vector2(64f, 80f); var f = p - o; float a = Mathf.Atan2(f.y, f.x) * Mathf.Rad2Deg;      // yay: soldan üstten sağ alta
            float yay = a >= -50f && a <= 180f || a < -170f ? Mathf.Abs(f.magnitude - 17f) : Mathf.Min(Vector2.Distance(p, o + new Vector2(-17f, 0f)), Vector2.Distance(p, o + new Vector2(10.9f, -13f)));
            float sap = Mathf.Min(Cizgi(p, o + new Vector2(10.9f, -13f), new Vector2(64f, 57f)), Cizgi(p, new Vector2(64f, 57f), new Vector2(64f, 49f)));
            return Mathf.Min(Mathf.Min(yay, sap) - 6.8f, Vector2.Distance(p, new Vector2(64f, 32f)) - 8f);
        }

        /// <summary>Serbest sürüşün sürpriz kutusu, üstünde soru işareti var.</summary>
        public static Transform KutuKur(Varliklar v, Transform ust, float boy)
        {
            if (_kutuAg == null) _kutuAg = Bicim.YuvarlakKutu(0.17f);
            if (_kutuDoku == null)
            {
                const int b = 256; _kutuDoku = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; var c = new Color[b * b];
                for (int y = 0; y < b; y++)
                    for (int x = 0; x < b; x++)
                    {
                        float px = (x + 0.5f) / 2f, py = (y + 0.5f) / 2f, u = (px + py) / 256f;
                        var r = Color.Lerp(Ayarlar.Renk(0x7A3CFF), Ayarlar.Renk(0xFF4FA3), Mathf.SmoothStep(0f, 1f, u));
                        float kx = Mathf.Max(0f, Mathf.Abs(px - 64f) - 34f), ky = Mathf.Max(0f, Mathf.Abs(py - 64f) - 34f), cerceve = Mathf.Abs(new Vector2(kx, ky).magnitude - 15f);
                        r = Color.Lerp(r, Ayarlar.Altin, Mathf.Clamp01(4.2f - cerceve));
                        float s = Soru(new Vector2(px, py));
                        r = Color.Lerp(r, Ayarlar.Renk(0x3B1470), Mathf.Clamp01(3.5f - Soru(new Vector2(px - 2.5f, py + 3f))) * 0.55f);
                        c[y * b + x] = Color.Lerp(r, Color.white, Mathf.Clamp01(1f - s));
                    }
                _kutuDoku.SetPixels(c); _kutuDoku.Apply();
            }
            var m = Bicim.Toon(v, Color.white); m.SetTexture("_BaseMap", _kutuDoku); m.SetFloat("_KonturKalinlik", 0.0016f); m.SetFloat("_Parlama", 0.10f);
            var t = Bicim.Nesne("SurprizKutusu", ust, _kutuAg, m).transform; t.localScale = Vector3.one * boy; return t;
        }

        // ---------------------------------------------------------------- çarpma
        /// <summary>Çarpılan engel tepki verir: koni ve lastik savrulur, bidon devrilir, yengeç zıplayıp kaçar.</summary>
        public void EngelVur(int i, Vector3 yon)
        {
            if (_engel == null || i < 0 || i >= _engel.Length) return;
            var e = _engel[i]; e.Vuruldu = true; e.Yas = 0f;
            if (e.Yengec != null) { e.ZipHiz = 1.5f; return; }
            var y = e.Kok.InverseTransformDirection(yon.sqrMagnitude > 0.01f ? yon.normalized : Vector3.right);
            foreach (var p in e.Parcalar)
            {
                p.Uctu = true; p.Yerde = false; var r = Random.insideUnitSphere;
                p.Hiz = y * Random.Range(0.65f, 1.15f) + new Vector3(r.x * 0.55f, Random.Range(1.0f, 1.55f), r.z * 0.4f);
                p.DonHiz = new Vector3(Random.Range(-560f, 560f), Random.Range(-260f, 260f), Random.Range(-560f, 560f));
            }
        }

        public Vector3 EngelYeri(int i) => _engel != null && i >= 0 && i < _engel.Length ? _engel[i].Kok.position : Vector3.zero;

        // ---------------------------------------------------------------- her kare
        void SurprizGuncelle(Vector3 kamera, float dt)
        {
            for (int i = 0; i < _engel.Length; i++)
            {
                var e = _engel[i]; var (s, d) = _y.Engeller[i]; e.Yas += dt;
                e.Kok.localScale = Vector3.one * Mathf.Max(0.001f, Var(s) * Uzak(e.Kok.position, kamera) * Yakin(e.Kok.position, kamera));
                if (e.Yengec != null)
                {
                    e.Kok.position = Yer(_y.Pist, (s, _y.EngelD(i)), 0f);
                    e.ZipHiz -= 5f * dt; e.Zip += e.ZipHiz * dt; if (e.Zip <= 0f) { e.Zip = 0f; e.ZipHiz = 0f; }
                    bool vur = e.Vuruldu && e.Yas < 1.1f; e.Vuruldu &= vur;
                    e.Yengec.Oynat(vur ? "HitRecieve" : _y.EngelYuruyor(i) ? "Walk" : "Jump");
                    e.Yengec.transform.localPosition = new Vector3(0f, e.Zip, 0f);
                    continue;
                }
                bool don = e.Vuruldu && e.Yas > 2f && Vector3.Distance(e.Kok.position, kamera) > 1.6f;      // geçilince eski yerine döner, sonraki turda yine durur
                foreach (var p in e.Parcalar)
                {
                    if (!p.Uctu) continue;
                    if (don) { p.Uctu = false; p.T.localPosition = p.Baz; p.T.localRotation = p.BazDon; continue; }
                    p.Hiz.y -= 4.8f * dt; var q = p.T.localPosition + p.Hiz * dt;
                    float dip = e.Tur == EngelTur.Koni ? 0.0385f * p.T.localScale.x : e.Tur == EngelTur.Lastik ? 0.0175f : 0.021f;
                    if (q.y < dip && p.Hiz.y < 0f)
                    {
                        q.y = dip; p.Hiz = new Vector3(p.Hiz.x * 0.6f, -p.Hiz.y * 0.38f, p.Hiz.z * 0.6f); if (p.Hiz.y < 0.12f) p.Hiz = Vector3.zero;
                        if (!p.Yerde)      // yere değince düzgün yatar: koni yan, lastik ve bidon düz. Eskiden rastgele açıda kalıyor, koninin altı düz turuncu görünüyordu
                        {
                            var eksen = p.T.localRotation * (e.Tur == EngelTur.Benzin ? Vector3.forward : Vector3.up); var hedef = eksen.y >= 0f ? Vector3.up : Vector3.down;
                            if (e.Tur == EngelTur.Koni) { hedef = new Vector3(eksen.x, 0f, eksen.z); hedef = (hedef.sqrMagnitude > 0.01f ? hedef.normalized : Vector3.right) * 0.94f + Vector3.down * 0.34f; }
                            p.Yerde = true; p.Yat = Quaternion.FromToRotation(eksen, hedef) * p.T.localRotation;
                        }
                    }
                    p.T.localPosition = q; p.T.localRotation = p.Yerde ? Quaternion.Slerp(p.T.localRotation, p.Yat, 1f - Mathf.Exp(-14f * dt)) : Quaternion.Euler(p.DonHiz * dt) * p.T.localRotation;
                }
                if (don) e.Vuruldu = false;
                foreach (var g in e.Golgeler) if (g.gameObject.activeSelf == e.Vuruldu) g.gameObject.SetActive(!e.Vuruldu);
            }
            YagmurCiz();
        }

        void YagmurCiz()
        {
            foreach (var a in _y.Yagmur)
            {
                if (!_yagmur.TryGetValue(a, out var g))
                {
                    var t = Bicim.Nesne("YagmurAltini", transform, _altinAg, _altinMat); Bicim.Nesne("ParlakIc", t.transform, _altinIcAg, _altinIcMat);
                    _yagmur[a] = g = (t.transform, Bicim.Golge(_vv, transform, 0.06f, 0.06f));
                }
                float u = a.Yas, y = Ayarlar.AltinYukseklik + _y.RampaYuksek(a.S); bool var = u > 0f;
                if (u < 0.36f) y += 0.9f * (1f - u / 0.36f * (u / 0.36f)); else if (u < 0.72f) y += 0.05f * Mathf.Sin((u - 0.36f) / 0.36f * Mathf.PI);
                g.t.gameObject.SetActive(var); g.g.gameObject.SetActive(var); if (!var) continue;
                g.t.position = Yer(_y.Pist, (a.S, a.D), y); g.t.rotation = Quaternion.Euler(0f, Time.time * 190f + a.S * 140f, 0f) * Quaternion.Euler(90f, 0f, 0f);
                g.g.position = Yer(_y.Pist, (a.S, a.D), 0.004f); g.g.localScale = new Vector3(0.06f, 1f, 0.06f) * Mathf.Clamp01(u / 0.36f);
            }
            _yagmurSil.Clear(); foreach (var a in _yagmur.Keys) if (a.Alindi || !_y.Yagmur.Contains(a)) _yagmurSil.Add(a);
            foreach (var a in _yagmurSil) { Destroy(_yagmur[a].t.gameObject); Destroy(_yagmur[a].g.gameObject); _yagmur.Remove(a); }
        }
        public Vector3 YagmurYeri(int i) => i >= 0 && i < _y.Yagmur.Count ? Yer(_y.Pist, (_y.Yagmur[i].S, _y.Yagmur[i].D), Ayarlar.AltinYukseklik) : Vector3.zero;

        /// <summary>Kameranın dibine giren engel küçülür, ekranı kaplamaz.</summary>
        static float Yakin(Vector3 a, Vector3 b) { a.y = b.y; return Mathf.InverseLerp(0.27f, 0.40f, Vector3.Distance(a, b)); }

        /// <summary>Yıldız parlarken yaklaşan altın yerinden kalkıp arabaya süzülür.</summary>
        Vector3 Cekilen(int i, Vector3 yer)
        {
            if (_y.Yildiz <= 0f) return yer;
            float f = Mathf.Repeat(_y.Altinlar[i].s - _y.Oyuncu.S + 0.1f, _y.Pist.Boy) - 0.1f; if (f > 0.62f) return yer;
            var q = _y.Pist.Yer(_y.Oyuncu.S + 0.06f, _y.Oyuncu.D); return Vector3.Lerp(yer, new Vector3(q.x, 0.08f, q.y), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.24f, f)) * 0.85f);
        }
    }
}
