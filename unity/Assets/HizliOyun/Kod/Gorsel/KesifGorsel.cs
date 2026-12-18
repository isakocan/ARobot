using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Keşif turunun görüntüsü: yerden kalkan kapı, robotun arkasında beliren mavi yol, kapıyı gösteren ok ve kısa yönerge.</summary>
    public sealed class KesifGorsel : MonoBehaviour
    {
        Kesif _k;
        Varliklar _v;
        Camera _kam;
        Transform _kapi;
        float _kapiYas, _alfa = 1f;
        Mesh _ag; Material _mat;
        int _cizilen;
        readonly List<Vector3> _n = new List<Vector3>(); readonly List<Color32> _c = new List<Color32>(); readonly List<int> _u = new List<int>();
        RectTransform _ok; Text _yonerge; GameObject _hap;
        public Kumanda Kumanda { get; private set; }

        public static KesifGorsel Kur(Kesif k, Varliklar v, Camera kam)
        {
            var g = new GameObject("Kesif").AddComponent<KesifGorsel>();
            g._k = k; g._v = v; g._kam = kam;
            g._mat = new Material(v.pist); g._mat.SetFloat("_Serbest", 1f); g._mat.SetFloat("_Dalga", 0.6f);
            g._ag = new Mesh { name = "KesifYolu", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, bounds = new Bounds(Vector3.zero, Vector3.one * 200f) };
            Bicim.Nesne("Yol", g.transform, g._ag, g._mat);
            g.Kumanda = Kumanda.Kur(v, true, false, false);
            var ust = new Vector2(0.5f, 1f);
            var h = Parca.Resim(g.Kumanda.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(560, 64));
            g._hap = h.gameObject;
            g._yonerge = Parca.Yazi(h.transform, v.kucukYazi, 30, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(560, 64), 0);
            g._ok = Parca.Resim(g.Kumanda.Oyun, Parca.Ok, Ayarlar.Altin, ust, new Vector2(0, -112), new Vector2(96, 96)).rectTransform;
            g._ok.pivot = Parca.Orta; g._ok.anchoredPosition = new Vector2(0, -158);
            g._secDugme = Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BURADAN BAŞLA", Ayarlar.AnaDugme, ust, new Vector2(0, -130), new Vector2(380, 84), k.BuradanBasla);
            g._secDugme.gameObject.SetActive(false);
            var solUst = new Vector2(0f, 1f);
            Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BAŞTAN", Ayarlar.KoyuDugme, solUst, new Vector2(140, -60), new Vector2(210, 68), () => g.BastanBas?.Invoke());
            Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "ÇIK", Ayarlar.KoyuDugme, solUst, new Vector2(400, -60), new Vector2(130, 68), () => g.CikBas?.Invoke());
            return g;
        }

        RectTransform _secDugme;
        /// <summary>Üst köşedeki BAŞTAN ve ÇIK düğmeleri.</summary>
        public Action BastanBas, CikBas;

        public void Sil() { Kumanda.Sil(); Destroy(gameObject); }

        /// <summary>Yeni deneme: kapı ve yol baştan.</summary>
        public void Sifirla() { if (_kapi != null) Destroy(_kapi.gameObject); _kapi = null; _kapiYas = 0f; _cizilen = 0; _ag.Clear(); _n.Clear(); _c.Clear(); _u.Clear(); _alfa = 1f; }

        public void Guncelle(Girdi g, float dt)
        {
            if (_k.KapiVar && _kapi == null) { _kapi = PistAgi.KemerKur(_k.KapiYer, _k.KapiYaw, _v, transform); _kapiYas = 0f; }
            if (_kapi != null && _k.Durum == KesifDurumu.Kapi)
            {
                var hedef = new Vector3(_k.KapiYer.x, 0f, _k.KapiYer.y);
                float p = _k.SecimBekliyor ? 1f - Mathf.Exp(-dt * 8f) : 1f;
                _kapi.SetPositionAndRotation(Vector3.Lerp(_kapi.position, hedef, p), Quaternion.Slerp(_kapi.rotation, Quaternion.Euler(0f, _k.KapiYaw, 0f), p));
            }
            if (_secDugme != null) _secDugme.gameObject.SetActive(_k.SecimBekliyor && _k.Duraklama == null);
            if (_kapi != null)
            {
                _kapiYas += dt;
                float u = Mathf.Clamp01(_kapiYas / 0.5f) - 1f;
                _kapi.localScale = new Vector3(1f, Mathf.Max(0.001f, 1f + 2.7f * u * u * u + 1.7f * u * u), 1f);     // hafif taşıp oturur
                _kapi.gameObject.SetActive(_k.Durum != KesifDurumu.Hazir);
            }
            if (_k.Durum == KesifDurumu.Hazir || _k.Durum == KesifDurumu.Red) _alfa = Mathf.MoveTowards(_alfa, 0f, dt / 0.4f);
            _mat.SetFloat("_Alfa", _alfa);
            Yol();

            bool surus = _k.Durum == KesifDurumu.Surus, don = _k.KapiyaDon;
            _hap.SetActive(_k.Durum <= KesifDurumu.Surus && _k.Duraklama == null);
            Parca.Yaz(_yonerge, _k.SecimBekliyor ? "Robotu başlamak istediğin yere sür" : don ? "Kapıya dön" : surus && _k.Boy > 1f ? $"Geniş bir tur at, {_k.Boy.ToString("0.0", Hud.Tr)} m" : "Odada bir tur at, kapıya dön");
            _ok.gameObject.SetActive(don);
            if (don)
            {
                var f = _k.KapiYer - new Vector2(_kam.transform.position.x, _kam.transform.position.z);
                float a = Mathf.DeltaAngle(_kam.transform.eulerAngles.y, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
                _ok.localRotation = Quaternion.Euler(0f, 0f, -a);
            }
            Kumanda.Guncelle(g, 0f, _k.Duraklama, surus, dt);
        }

        /// <summary>Geçilen yol robotun 25 cm gerisinde başlar, her yeni noktada bir kesit uzar.</summary>
        void Yol()
        {
            int son = _k.Yol.Count - 5;
            bool yeni = false;
            Color32 mavi = new Color(Ayarlar.Yol.r, Ayarlar.Yol.g, Ayarlar.Yol.b, 0.84f), acik = new Color(1f, 1f, 1f, 0.9f);
            for (; _cizilen < son; _cizilen++, yeni = true)
            {
                int i = _cizilen;
                var t = (_k.Yol[i + 3] - _k.Yol[Mathf.Max(0, i - 3)]).normalized;
                var d = new Vector2(t.y, -t.x);
                foreach (var (o, renk) in new[] { (-Ayarlar.PistYarim, acik), (-Ayarlar.PistYarim + 0.02f, acik), (-Ayarlar.PistYarim + 0.02f, mavi), (Ayarlar.PistYarim - 0.02f, mavi), (Ayarlar.PistYarim - 0.02f, acik), (Ayarlar.PistYarim, acik) })
                {
                    var q = _k.Yol[i] + d * o;
                    _n.Add(new Vector3(q.x, 0.002f, q.y)); _c.Add(renk);
                }
                if (i == 0) continue;
                int a = (i - 1) * 6, b = i * 6;
                for (int k = 0; k < 6; k += 2) { _u.Add(a + k); _u.Add(b + k); _u.Add(a + k + 1); _u.Add(a + k + 1); _u.Add(b + k); _u.Add(b + k + 1); }
            }
            if (!yeni) return;
            _ag.SetVertices(_n); _ag.SetColors(_c); _ag.SetUVs(0, new Vector2[_n.Count]);
            var yol = new Vector2[_n.Count];
            for (int i = 0; i < yol.Length; i++) yol[i] = new Vector2(i / 6 * Ayarlar.PistAdim, 0f);
            _ag.SetUVs(1, yol);
            _ag.SetTriangles(_u, 0, false);
        }
    }
}
