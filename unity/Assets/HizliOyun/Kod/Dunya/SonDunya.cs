using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace HizliOyun
{
    /// <summary>
    /// Son turda kapıdan geçince gelen dünya: gece şehri, uzay, deniz ya da lav. Değişim geçilen yerden halka halka yayılır.
    /// Binalar ve yol kenarı tek ağdır, yerleri kapıya yaklaşırken parça parça hesaplanır, geçiş anında takılma olmaz.
    /// </summary>
    public sealed class SonDunya
    {
        static readonly int GecisAdi = Shader.PropertyToID("_DunyaGecis"), YasAdi = Shader.PropertyToID("_DunyaYas"), YolTuruAdi = Shader.PropertyToID("_DunyaYolTuru");
        const float KapiOnu = 2.6f;
        sealed class Sus { public Transform t; public Vector2 q; public float boy, taban, sal, don, yas; public bool yuksel, duman; }
        public readonly DunyaTuru Tur; public readonly Color Renk1, Renk2;
        readonly Varliklar _v; readonly Pist _p; readonly Cayir _c; readonly PistAgi _ag; readonly Func<List<IsaretYeri>> _isaret; readonly Transform _kok; readonly GameObject _zemin; readonly Transform _perde; readonly Material _perdeMat; readonly Renderer _perdeCizim;
        readonly List<Sus> _sus = new List<Sus>(); readonly List<UnityEngine.Object> _sil = new List<UnityEngine.Object>(); readonly List<(Renderer r, Material m)> _kemer = new List<(Renderer, Material)>();
        IEnumerator _kur; bool _kuruldu, _cimKapali; float _r; Vector2 _yer;
        /// <summary>Kapıdan geçeli kaç saniye oldu, eksi: henüz geçilmedi.</summary>
        public float Yas { get; private set; } = -1f;
        public bool Gecti(Vector2 q) => Yas >= 0f && (_r > 50f || Vector2.Distance(q, _yer) < _r);

        public static void Sifirla() { Shader.SetGlobalVector(GecisAdi, Vector4.zero); Shader.SetGlobalFloat(YasAdi, -1f); Shader.SetGlobalFloat(YolTuruAdi, 0f); }

        public SonDunya(Varliklar v, DunyaTuru tur, Pist p, Cayir c, PistAgi ag, Func<List<IsaretYeri>> isaret, Transform ust)
        {
            _v = v; Tur = tur; _p = p; _c = c; _ag = ag; _isaret = isaret; _kok = new GameObject("SonDunya").transform; _kok.SetParent(ust, false); Sifirla();
            Renk1 = tur == DunyaTuru.Lav ? new Color(1f, 0.42f, 0.08f) : tur == DunyaTuru.Uzay ? new Color(0.62f, 0.30f, 1f) : tur == DunyaTuru.Deniz ? new Color(0.10f, 0.75f, 0.90f) : new Color(1f, 0.20f, 0.72f);
            Renk2 = tur == DunyaTuru.Lav ? new Color(1f, 0.78f, 0.20f) : tur == DunyaTuru.Uzay ? new Color(0.20f, 0.85f, 1f) : tur == DunyaTuru.Deniz ? new Color(0.75f, 1f, 0.95f) : new Color(0.10f, 0.85f, 1f);
            var zm = Al(new Material(v.dunyaZemin) { renderQueue = 2971 }); if (tur != DunyaTuru.Sehir) zm.EnableKeyword(tur == DunyaTuru.Lav ? "LAV" : tur == DunyaTuru.Uzay ? "UZAY" : "DENIZ");
            var orta = Vector2.zero; foreach (var o in p.Orta) orta += o / p.N;
            _zemin = Bicim.Nesne("Zemin", _kok, Bicim.Kare(), zm); _zemin.transform.position = new Vector3(orta.x, 0.0012f, orta.y); _zemin.transform.localScale = new Vector3(Cimen.N * Cimen.Hucre, 1f, Cimen.N * Cimen.Hucre); _zemin.SetActive(false);
            // kapıdaki ışık perdesi: sıradaki dünyanın rengi
            _perdeMat = Al(new Material(v.dunyaGecit)); _perdeMat.SetColor("_Renk", Renk1); _perdeMat.SetColor("_Renk2", Renk2); _perdeMat.SetFloat("_Guc", 0f);
            var pr = Bicim.Nesne("Gecit", _kok, DunyaOrtak.Dik, _perdeMat); _perde = pr.transform; _perdeCizim = pr.GetComponent<Renderer>(); _perdeCizim.enabled = false; _perde.SetPositionAndRotation(ag.Kemer.position + Vector3.up * 0.004f, ag.Kemer.rotation); _perde.localScale = new Vector3(0.72f, 0.285f, 1f);
        }

        T Al<T>(T o) where T : UnityEngine.Object { _sil.Add(o); return o; }

        /// <summary>Kapıdan geçildi: dünya bu noktadan yayılır.</summary>
        public void Basla(Vector2 yer)
        {
            if (Yas >= 0f) return; Kur(999f); Yas = 0f; _yer = yer; _zemin.SetActive(true); Shader.SetGlobalFloat(YolTuruAdi, Tur == DunyaTuru.Uzay ? 1f : Tur == DunyaTuru.Sehir ? 2f : 0f);
            var isik = Al(DunyaOrtak.Boya(Renk1, 0f, 1.2f)); foreach (var f in _ag.Kemer.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh.name.StartsWith("Cylinder", StringComparison.Ordinal)) { var r = f.GetComponent<Renderer>(); _kemer.Add((r, r.sharedMaterial)); r.sharedMaterial = isik; }
        }

        void Kur(float ms)
        {
            if (_kuruldu) return; _kur ??= Kurucu(); float bas = Time.realtimeSinceStartup;
            do if (!_kur.MoveNext()) { _kuruldu = true; return; } while ((Time.realtimeSinceStartup - bas) * 1000f < ms);
        }

        /// <param name="yol">oyuncunun yarış yolundaki yeri</param>
        /// <param name="kapi">son turun başladığı yer</param>
        public void Guncelle(float yol, float kapi, Vector3 kamera, Efekt efekt, float dt)
        {
            if (Yas < 0f && yol > kapi - KapiOnu) Kur(2f);
            if (Yas >= 0f)
            {
                Yas += dt; _r = Yas > 4f ? 99f : 0.10f + 1.15f * Yas + 0.75f * Yas * Yas; Shader.SetGlobalVector(GecisAdi, new Vector4(_yer.x, _yer.y, _r, 1f)); Shader.SetGlobalFloat(YasAdi, Yas);
                if (Yas > 4.2f && !_cimKapali) { _cimKapali = true; _c.CimKapat(); }
            }
            var k = _perde.position - kamera; k.y = 0f; float u = k.magnitude, guc = Yas >= 0f ? Mathf.Clamp01(1f - Yas / 0.35f) * 0.6f : Mathf.InverseLerp(kapi - KapiOnu, kapi - 1.4f, yol) * Mathf.InverseLerp(0.42f, 0.75f, u); if (_ag.KesitGorunur != null) guc *= _ag.KesitGorunur(0f);
            _perdeMat.SetFloat("_Guc", guc); _perdeCizim.enabled = guc > 0.01f && u > 0.40f;
            if (Yas < 0f) return;
            foreach (var s in _sus)
            {
                if (!Gecti(s.q)) continue;
                s.yas += dt; float g = _c.Gor(s.q), b = DunyaOrtak.Tasan(s.yas / (s.yuksel ? 0.75f : 0.6f)) * Mathf.Max(0.001f, g), xz = s.yuksel ? Mathf.Clamp01(s.yas / 0.18f) * (g > 0.02f ? 1f : 0.001f) : b; bool var = g > 0.02f;
                if (s.t.gameObject.activeSelf != var) s.t.gameObject.SetActive(var); if (!var) continue;
                s.t.localScale = new Vector3(xz, b, xz) * s.boy;
                if (s.sal > 0f || s.don != 0f) s.t.SetPositionAndRotation(new Vector3(s.q.x, s.taban + s.sal * Mathf.Sin(Time.time * 1.7f + s.q.x * 5f + s.q.y * 3f), s.q.y), Quaternion.Euler(s.sal * 260f * Mathf.Sin(Time.time * 1.3f + s.q.y * 4f), s.q.x * 200f + Time.time * s.don, 0f));
                if (s.duman && s.yas > 0.7f && Random.value < dt * 5f) efekt.Parca.Sac(Parcaciklar.Daire, 1, new Vector3(s.q.x, 0.10f * s.boy, s.q.y), Vector3.up * 0.32f, 0.12f, Random.value < 0.5f ? new Color(1f, 0.5f, 0.1f) : new Color(1f, 0.8f, 0.25f), 0.016f, 1.1f, 0.25f);
            }
        }

        bool IsaretYakin(Vector2 q, float r) { foreach (var i in _isaret()) if (Vector2.Distance(new Vector2(i.x, i.z), q) < r) return true; return false; }

        // ---------------------------------------------------------------- yerleşim
        sealed class Ag
        {
            readonly List<Vector3> _y = new List<Vector3>(), _n = new List<Vector3>(); readonly List<Color> _c = new List<Color>(); readonly List<Vector4> _p = new List<Vector4>(), _m = new List<Vector4>(); readonly List<int> _u = new List<int>();
            /// <param name="tur">0 pencereli bina, 1 düz renk (saydamlık kanalı kendi ışığı)</param>
            public void Ekle(Mesh ag, Vector3 orta, Vector3 boy, Color renk, Vector2 mer, float no = 0f, float tur = 1f)
            {
                int b = _y.Count; var v = ag.vertices; var n = ag.normals; for (int i = 0; i < v.Length; i++) { var k = Vector3.Scale(v[i], boy); _y.Add(orta + k); _n.Add(n[i]); _c.Add(renk); _p.Add(new Vector4(k.x, k.y, k.z, no)); _m.Add(new Vector4(mer.x, mer.y, boy.y, tur)); }
                foreach (int i in ag.triangles) _u.Add(b + i);
            }
            public Mesh Bitir(Vector2 orta)
            {
                var m = new Mesh { name = "SonDunya", indexFormat = _y.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(_y); m.SetNormals(_n); m.SetColors(_c); m.SetUVs(0, _p); m.SetUVs(1, _m); m.SetTriangles(_u, 0);
                m.bounds = new Bounds(new Vector3(orta.x, 0f, orta.y), new Vector3(14f, 3f, 14f)); return m;      // parçalar gölgelendiricide yükselir
            }
        }

        Transform Nesne(string ad) { var t = new GameObject(ad).transform; t.SetParent(_kok, false); t.localScale = Vector3.zero; t.gameObject.SetActive(false); return t; }
        void SusEkle(Transform t, Vector2 q, float boy, bool yuksel, float taban = 0f, float sal = 0f, float don = 0f, bool duman = false) { t.position = new Vector3(q.x, taban, q.y); _sus.Add(new Sus { t = t, q = q, boy = boy, yuksel = yuksel, taban = taban, sal = sal, don = don, duman = duman }); }

        IEnumerator Kurucu()
        {
            var l = new List<Vector2>(_c.Ekili); for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); }
            var kutu = new List<(Vector2 q, float en, float der)>(); bool Sigar(Vector2 q, float en, float der, float ara) { foreach (var k in kutu) if (Mathf.Abs(k.q.x - q.x) < (k.en + en) * 0.5f + ara && Mathf.Abs(k.q.y - q.y) < (k.der + der) * 0.5f + ara) return false; kutu.Add((q, en, der)); return true; }
            var ag = new Ag(); bool sehir = Tur == DunyaTuru.Sehir; var kup = DunyaOrtak.Kup; int is_ = 0;
            if (sehir)
            {
                Color[] neon = { Renk1, Renk2, new Color(1f, 0.75f, 0.15f), new Color(0.55f, 0.35f, 1f) };
                for (int gec = 0; gec < 3; gec++)
                    foreach (var q0 in l)
                    {
                        if (gec > 0 && Random.value > 0.42f) continue; if (++is_ % 16 == 0) yield return null;
                        var q = q0 + Random.insideUnitCircle * 0.05f; float d = _c.UzTam(q), en = gec == 0 ? Random.Range(0.12f, 0.17f) : gec == 1 ? Random.Range(0.085f, 0.125f) : Random.Range(0.055f, 0.085f), der = en * Random.Range(0.75f, 1.3f), r = Mathf.Max(en, der) * 0.62f; if (d - r < (gec == 0 ? 0.60f : 0.522f)) continue;
                        if (IsaretYakin(q, 0.30f) || !_c.Acik(q, r + 0.01f) || !Sigar(q, en, der, gec == 0 ? 0.050f : 0.032f)) continue;
                        float boy = _c.Ic(q) ? Random.Range(0.045f, 0.115f) : Mathf.Lerp(0.085f, 0.56f, Mathf.InverseLerp(0.60f, 1.12f, d)) * Random.Range(0.55f, 1.1f) * (gec == 0 ? 1.1f : gec == 1 ? 0.85f : 0.6f); var renk = neon[Random.Range(0, 4)]; float no = Random.Range(0, 97);
                        void Kat(float a, float b, float ke, float kd) => ag.Ekle(kup, new Vector3(q.x, (a + b) * 0.5f, q.y), new Vector3(ke, b - a, kd), renk, q, no, 0f);
                        bool kat = boy > 0.16f && Random.value < 0.65f; Kat(0f, kat ? boy * 0.68f : boy, en, der); if (kat) Kat(boy * 0.68f, boy, en * 0.66f, der * 0.66f);
                        if (boy > 0.26f && Random.value < 0.6f) ag.Ekle(kup, new Vector3(q.x, boy + 0.022f, q.y), new Vector3(0.0035f, 0.044f, 0.0035f), new Color(1f, 0.15f, 0.1f, 0.75f), q);
                    }
            }
            else
            {
                bool lav = Tur == DunyaTuru.Lav, uzay = Tur == DunyaTuru.Uzay; var tas = Al(Bicim.Toon(_v, lav ? new Color(0.20f, 0.14f, 0.15f) : new Color(0.50f, 0.44f, 0.62f))); tas.SetFloat("_KonturKalinlik", 0.0016f);
                var koni = Bicim.Dondur(new[] { new Vector2(0.001f, 0.075f), new Vector2(0.030f, 0.098f), new Vector2(0.040f, 0.100f), new Vector2(0.062f, 0.060f), new Vector2(0.125f, 0f) }, 11); var kaya = new[] { DunyaOrtak.Kaya(1, 0.9f), DunyaOrtak.Kaya(2, 1.1f), DunyaOrtak.Kaya(3, 0.8f) }; var halka = Bicim.Dondur(new[] { new Vector2(0.62f, -0.004f), new Vector2(1.0f, -0.004f), new Vector2(1.0f, 0.004f), new Vector2(0.62f, 0.004f) }, 40); var govde = DunyaOrtak.Yelkenli(out var yelken);
                Material agiz = Al(DunyaOrtak.Isilti(new Color(1f, 0.55f, 0.12f), 1f)), kor = Al(DunyaOrtak.Isilti(new Color(1f, 0.35f, 0.05f), 0.55f, 2978)); int say = 0, cok = lav ? 11 : uzay ? 17 : 7; yield return null;
                foreach (var q in l)
                {
                    if (++is_ % 16 == 0) yield return null;
                    float d = _c.UzTam(q); bool ic = _c.Ic(q); if (d < (uzay ? 0.56f : 0.60f) || IsaretYakin(q, 0.40f) || !_c.Acik(q, 0.14f) || !Sigar(q, 0.30f, 0.30f, 0.10f)) continue; var t = Nesne("Sus"); float boy = Random.Range(0.8f, 1.25f);
                    if (lav)
                    {
                        Bicim.Nesne("Yanardag", t, koni, tas); var g = Bicim.Nesne("Agiz", t, Bicim.Kare(), agiz).transform; g.localPosition = new Vector3(0f, 0.096f, 0f); g.localScale = Vector3.one * 0.13f;
                        var h = Bicim.Nesne("Hale", t, Bicim.Kare(), kor).transform; h.localPosition = new Vector3(0f, 0.004f, 0f); h.localScale = Vector3.one * 0.46f; SusEkle(t, q, boy * (ic ? 0.8f : 1.25f), true, duman: true);
                    }
                    else if (uzay)
                    {
                        bool gez = say % 6 == 2; float r = gez ? Random.Range(0.10f, 0.15f) : Random.Range(0.05f, 0.11f); Bicim.Nesne("Tas", t, gez ? DunyaOrtak.Top : kaya[say % 3], gez ? Al(DunyaOrtak.Boya(Color.HSVToRGB(Random.Range(0.45f, 0.95f), 0.72f, 0.95f), 0.25f, 0.15f)) : tas).transform.localScale = Vector3.one * r;
                        if (gez) { var h = Bicim.Nesne("Halka", t, halka, Al(DunyaOrtak.Boya(new Color(1f, 0.85f, 0.55f), 0.1f, 0.25f))).transform; h.localScale = Vector3.one * r; h.localRotation = Quaternion.Euler(18f, 0f, 14f); }
                        SusEkle(t, q, 1f, false, ic ? Random.Range(0.05f, 0.10f) : Random.Range(0.10f, 0.42f), 0.018f, gez ? 14f : Random.Range(-40f, 40f));
                    }
                    else
                    {
                        Bicim.Nesne("Govde", t, govde, Al(Bicim.Toon(_v, say % 2 == 0 ? new Color(0.85f, 0.25f, 0.18f) : new Color(0.55f, 0.34f, 0.18f)))).transform.localScale = Vector3.one * 0.20f; Bicim.Nesne("Yelken", t, yelken, Al(Bicim.Toon(_v, say % 3 == 0 ? new Color(1f, 0.80f, 0.30f) : Color.white))).transform.localScale = Vector3.one * 0.20f;
                        SusEkle(t, q, ic ? 0.72f : 1.15f, false, -0.010f, 0.007f, 9f);
                    }
                    if (++say >= cok) break;
                }
            }
            yield return null;
            // yol kenarı dizisi: yanından akıp geçtikçe hız hissedilir
            {
                bool lav = Tur == DunyaTuru.Lav, deniz = Tur == DunyaTuru.Deniz; var ince = lav ? Bicim.Dondur(new[] { new Vector2(0.001f, 0f), new Vector2(0.014f, 0f), new Vector2(0.010f, 0.040f), new Vector2(0.001f, 0.068f) }, 5) : Bicim.Dondur(new[] { new Vector2(0.001f, 0f), new Vector2(0.022f, 0.004f), new Vector2(0.018f, 0.022f), new Vector2(0.007f, 0.050f), new Vector2(0.001f, 0.052f) }, 12);
                Color R(Color c, float isik) => new Color(c.r, c.g, c.b, isik / 1.6f); Color k1 = deniz ? R(new Color(0.95f, 0.22f, 0.14f), 0.1f) : lav ? R(new Color(0.95f, 0.25f, 0.05f), 0.22f) : R(Renk1, 1.3f), k2 = deniz ? R(Color.white, 0.1f) : lav ? R(new Color(0.95f, 0.45f, 0.06f), 0.22f) : R(Renk2, 1.3f), direk = R(new Color(0.10f, 0.11f, 0.14f), 0f);
                int adet = Mathf.RoundToInt(_p.Boy / 0.46f); var hy = new List<Vector3>(); var hc = new List<Color>(); var hu = new List<Vector2>(); var hm = new List<Vector4>(); var hi = new List<int>();
                for (int i = 0; i < adet; i++)
                    for (int y = -1; y <= 1; y += 2)
                    {
                        var q = _p.Yer(i * _p.Boy / adet, y * 0.415f); if (_c.UzTam(q) < 0.395f || !_c.Acik(q, 0.02f)) continue; var renk = i % 2 == 0 ? k1 : k2; Vector3 V(float yy) => new Vector3(q.x, yy, q.y);
                        if (sehir) { ag.Ekle(kup, V(0.022f), new Vector3(0.011f, 0.044f, 0.011f), direk, q); ag.Ekle(kup, V(0.049f), Vector3.one * 0.012f, renk, q); }
                        else if (Tur == DunyaTuru.Uzay) ag.Ekle(DunyaOrtak.Top, V(0.050f), Vector3.one * 0.030f, renk, q);
                        else ag.Ekle(ince, V(0f), Vector3.one, renk, q);
                        if (deniz) continue; int b = hy.Count; var hr = i % 2 == 0 ? Renk1 : Renk2; hr.a = 0.42f;
                        for (int k = 0; k < 4; k++) { float ux = k % 2 * 2 - 1, uy = k / 2 * 2 - 1; hy.Add(new Vector3(q.x + ux * 0.12f, 0.004f, q.y + uy * 0.12f)); hc.Add(hr); hu.Add(new Vector2(ux, uy)); hm.Add(new Vector4(q.x, q.y, 0f, 0f)); } hi.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
                    }
                yield return null;
                var orta = Vector2.zero; foreach (var o in _p.Orta) orta += o / _p.N; var mat = Al(new Material(_v.dunyaBina)); var hepsi = Al(ag.Bitir(orta)); var g = Bicim.Nesne("Binalar", _kok, hepsi, mat); g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                if (sehir) Bicim.Nesne("BinaYansima", _kok, hepsi, Al(DunyaOrtak.Ayna(mat))).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;      // ıslak yolda baş aşağı görüntü
                if (hy.Count > 0) { var hg = Al(new Mesh { name = "Haleler" }); hg.SetVertices(hy); hg.SetColors(hc); hg.SetUVs(0, hu); hg.SetUVs(1, hm); hg.SetTriangles(hi, 0); hg.bounds = hepsi.bounds; Bicim.Nesne("Haleler", _kok, hg, Al(new Material(_v.dunyaHale))); }
            }
        }

        public void Sil() { foreach (var (r, m) in _kemer) if (r != null) r.sharedMaterial = m; foreach (var o in _sil) UnityEngine.Object.Destroy(o); Sifirla(); }
    }
}
