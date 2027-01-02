using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HizliOyun
{
    /// <summary>Yoldaki rampa, tepesindeki yıldız ve üstünden geçen herkesin uçuşu. Robot yerde aynı hızla gider, yalnız çizilen araba havalanır.</summary>
    public sealed class RampaGorsel
    {
        const float YarimEn = 0.262f, Boy = YarisOyunu.RampaBoy, Yuk = YarisOyunu.RampaYuk;
        static readonly float Egim = -Mathf.Atan2(Yuk, Boy) * Mathf.Rad2Deg;
        readonly YarisOyunu _y; readonly Pist _p; readonly Transform _rampa, _yildiz, _hale; readonly List<Material> _mat = new List<Material>(); readonly Material[] _ok = new Material[3]; readonly Material _dudak, _haleMat, _yildizMat; readonly float[] _uc, _once; Color _renk = new Color(1f, 0.86f, 0.10f);
        /// <summary>Oyuncu havadayken 0'dan 1'e çıkıp iner (direksiyon başındaki burun için).</summary>
        public float Kavis { get; private set; }

        public RampaGorsel(Varliklar v, YarisOyunu y, Pist p, Transform ust)
        {
            _y = y; _p = p; _uc = new float[y.Herkes.Length]; _once = new float[_uc.Length]; for (int i = 0; i < _uc.Length; i++) { _uc[i] = -1f; _once[i] = y.Herkes[i].S; }
            _rampa = new GameObject("Rampa").transform; _rampa.SetParent(ust, false); var q = p.Yer(y.Rampa, 0f); _rampa.SetPositionAndRotation(new Vector3(q.x, 0.0035f, q.y), Quaternion.Euler(0f, p.YawS(y.Rampa + Boy * 0.5f), 0f));
            Material M(Color c, float yansi, float isik) { var m = DunyaOrtak.Boya(c, yansi, isik); _mat.Add(m); return m; }
            const float w = YarimEn; var n = new List<Vector3>(); var u = new List<int>(); void Dort(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int i = n.Count; n.Add(a); n.Add(b); n.Add(c); n.Add(d); u.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            Vector3 A = new Vector3(-w, 0, 0), B = new Vector3(w, 0, 0), C = new Vector3(w, Yuk, Boy), D = new Vector3(-w, Yuk, Boy), E = new Vector3(w, 0, Boy), F = new Vector3(-w, 0, Boy); Dort(A, D, C, B); Dort(E, C, D, F); int n0 = n.Count; n.AddRange(new[] { A, F, D, B, C, E }); u.AddRange(new[] { n0, n0 + 1, n0 + 2, n0 + 3, n0 + 4, n0 + 5 });
            var ag = new Mesh { vertices = n.ToArray(), triangles = u.ToArray() }; ag.RecalculateNormals(); var ya = new Yapi(); var kup = DunyaOrtak.Kup; ya.Ekle(ag, M(new Color(0.09f, 0.10f, 0.14f), 0.35f, 0f), Vector3.zero, Vector3.one);
            var yuz = Matrix4x4.TRS(Vector3.up * 0.0015f, Quaternion.Euler(Egim, 0f, 0f), Vector3.one); void P(Material m, Vector3 yer, Vector3 olcek, float don = 0f) => ya.Ekle(kup, m, yuz * Matrix4x4.TRS(yer, Quaternion.Euler(0f, don, 0f), olcek));
            for (int i = 0; i < 6; i++) P(M(Color.Lerp(new Color(0.07f, 0.08f, 0.13f), new Color(0.34f, 0.40f, 0.56f), i / 5f), 0.10f, 0.15f), new Vector3(0f, -0.0010f, Boy * 1.036f * (i + 0.5f) / 6f), new Vector3(w * 2f, 0.002f, Boy * 1.036f / 6f));
            _dudak = M(_renk, 0f, 1.1f); P(_dudak, new Vector3(0f, 0.001f, Boy * 1.036f - 0.007f), new Vector3(w * 2f, 0.010f, 0.016f)); var beyaz = M(Color.white, 0f, 1.2f);
            for (int i = 0; i < 3; i++) { _ok[i] = M(_renk, 0f, 1f); for (int k = -1; k <= 1; k += 2) P(_ok[i], new Vector3(k * 0.062f, 0f, 0.065f + i * 0.085f), new Vector3(0.155f, 0.003f, 0.024f), k * 32f); }
            for (int k = -1; k <= 1; k += 2) P(beyaz, new Vector3(k * (w - 0.006f), 0.001f, Boy * 0.51f), new Vector3(0.010f, 0.006f, Boy * 1.02f));
            ya.Bitir("Govde", _rampa); Bicim.Golge(v, _rampa, w * 2.5f, Boy * 1.6f).localPosition = new Vector3(0f, 0.002f, Boy * 0.55f);

            _yildizMat = Bicim.Toon(v, Ayarlar.Altin); _yildizMat.SetFloat("_KonturKalinlik", 0.0022f); _yildizMat.SetFloat("_Parlama", 0.15f); _yildiz = new GameObject("Yildiz").transform; _yildiz.SetParent(ust, false);
            Bicim.Nesne("Ag", _yildiz, DunyaOrtak.Yildiz(), _yildizMat).transform.localScale = Vector3.one * 0.115f; var h = Bicim.Nesne("Hale", _yildiz, Bicim.Kare(), DunyaOrtak.Isilti(new Color(1f, 0.85f, 0.3f), 0.55f)).transform; h.localScale = Vector3.one * 0.26f; h.localPosition = Vector3.up * -0.205f;
            _haleMat = DunyaOrtak.Isilti(Color.white, 0f, 2999); _hale = Bicim.Nesne("YildizHale", ust, Bicim.Kare(), _haleMat).transform; _hale.localScale = Vector3.zero;
        }

        /// <summary>Rampanın okları ve dudağı o dünyanın rengini alır.</summary>
        public void Renk(Color c) { _renk = c; _dudak.SetColor("_Renk", c); }

        /// <summary>Verilen arabanın rampadaki yüksekliği, burun ve takla açısı.</summary>
        void Hal(int k, float s, float dt, out float yuk, out float burun, out float takla, out bool indi)
        {
            yuk = burun = takla = 0f; indi = false; float x = Mathf.Repeat(s - _y.Rampa, _p.Boy); if (x < Boy) { yuk = Yuk * x / Boy; burun = Egim; }
            float once = _once[k]; _once[k] = s; if (_uc[k] >= 0f) _uc[k] += dt / YarisOyunu.UcusSure;
            if (s > once && s - once < 0.5f && Mathf.FloorToInt((s - _y.Rampa - Boy) / _p.Boy) > Mathf.FloorToInt((once - _y.Rampa - Boy) / _p.Boy)) _uc[k] = 0f;
            float t = _uc[k]; if (t < 0f) return; if (t >= 1f) { _uc[k] = -1f; indi = true; return; }
            Ucus(t, k % 2 == 0 ? 1f : -1f, out yuk, out burun, out takla);
        }
        static void Ucus(float t, float yon, out float yuk, out float burun, out float takla) { yuk = YarisOyunu.UcusYuk(t); burun = Mathf.Lerp(-13f, 9f, t); float d = Mathf.Clamp01((t - 0.08f) / 0.80f); takla = -360f * d * d * (3f - 2f * d) * yon; }

        /// <summary>Arabalar çizilmeden önce çağrılır.</summary>
        public void Guncelle(Govde govde, Araba[] arabalar, Camera kam, Func<float, float> gorunur, Efekt efekt, float dt)
        {
            float akan = _y.Duraklama == null ? dt : 0f;
            for (int k = 0; k < arabalar.Length; k++)
            {
                Hal(k, _y.Herkes[k].S, akan, out float yuk, out float burun, out float takla, out bool indi); arabalar[k].Ucus(yuk, burun, takla); var yer = arabalar[k].transform.position;
                if (indi && Vector3.Distance(yer, kam.transform.position) < 1.6f) efekt.Parca.Sac(Parcaciklar.Daire, 16, new Vector3(yer.x, 0.012f, yer.z), Vector3.up * 0.25f, 0.55f, new Color(1f, 0.8f, 0.35f), 0.013f, 0.55f, 1.6f);
            }
            float s = _y.Oyuncu.S, x = Mathf.Repeat(s - _y.Rampa, _p.Boy), t = _y.UcusT, y = 0f, b = 0f, r = 0f; if (t >= 0f) Ucus(t, 1f, out y, out b, out r); else if (x < Boy) { y = Yuk * x / Boy; b = Egim; }
            Kavis = t >= 0f ? Mathf.Sin(t * Mathf.PI) : Mathf.MoveTowards(Kavis, 0f, dt * 6f); govde.Rampada(y, b, r); govde.IzKes(t >= 0f || Mathf.Repeat(x + 0.28f, _p.Boy) < Boy + 0.56f);

            for (int i = 0; i < 3; i++) { float par = 0.45f + 0.75f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin((Time.time * 1.5f - i / 3f) * Mathf.PI * 2f), 2f); _ok[i].SetColor("_Renk", new Color(_renk.r * par, _renk.g * par, _renk.b * par)); }
            float gor = gorunur != null ? gorunur(_y.Rampa + Boy) : 1f, onde = kam.transform.InverseTransformPoint(_rampa.TransformPoint(new Vector3(0f, 0.03f, Boy))).z, sil = Mathf.Max(1f - gor, Mathf.InverseLerp(0.36f, 0.16f, onde)); bool var = sil < 0.99f;
            if (_rampa.gameObject.activeSelf != var) _rampa.gameObject.SetActive(var); if (var) foreach (var m in _mat) m.SetFloat("_Sil", sil);
            YildizCiz(govde, gor, efekt, dt);
        }

        void YildizCiz(Govde govde, float gor, Efekt efekt, float dt)
        {
            int tur = 0; while (tur < _y.TurSayisi && !_y.YildizVar(tur)) tur++; float f = tur < _y.TurSayisi ? _y.YildizS(tur) - _y.Oyuncu.S : 99f; bool var = f < 3.2f && f > -0.3f && gor > 0.05f; if (_yildiz.gameObject.activeSelf != var) _yildiz.gameObject.SetActive(var);
            if (var)
            {
                var p = _p.Yer(_y.YildizS(tur), 0f); _yildiz.position = Vector3.Lerp(new Vector3(p.x, 0.215f + 0.010f * Mathf.Sin(Time.time * 3f), p.y), govde.Ic.position + Vector3.up * 0.03f, Mathf.InverseLerp(0.30f, 0.02f, f));      // son 30 santimde arabaya uçar
                _yildiz.rotation = Quaternion.Euler(0f, _p.YawS(_y.YildizS(tur)) + 180f + 45f * Mathf.Sin(Time.time * 2.4f), 0f); _yildiz.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.InverseLerp(3.2f, 2.8f, f) * gor);
            }
            float guc = Mathf.Clamp01(_y.Yildiz / 0.6f); var c = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f, 1f), 0.65f, 1f); c.a = 0.75f * guc; _haleMat.SetColor("_Renk", c); _hale.position = govde.transform.position + Vector3.up * 0.007f; _hale.localScale = Vector3.one * (0.42f * guc);
            if (guc > 0f && Random.value < dt * 26f) efekt.Parca.Sac(Parcaciklar.YildizBicim, 1, govde.transform.position + Random.insideUnitSphere * 0.09f + Vector3.up * 0.07f, -govde.transform.forward * 0.3f + Vector3.up * 0.15f, 0.12f, Color.HSVToRGB(Random.value, 0.5f, 1f), 0.024f, 0.6f, 0.2f);
        }

        public void Sil() { foreach (var m in _mat) UnityEngine.Object.Destroy(m); UnityEngine.Object.Destroy(_haleMat); UnityEngine.Object.Destroy(_yildizMat); }
    }
}
