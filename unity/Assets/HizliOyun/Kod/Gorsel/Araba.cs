using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Çizilen araba: yatma, burun, dönen tekerler, takla ve kasadaki sürücü.</summary>
    public sealed class Araba : MonoBehaviour
    {
        Transform _ic, _govde, _golge;
        Transform[] _egzoz;
        Renderer[] _cizim;
        Material _hayalet, _egzozMat;
        bool _hayaletMi;
        static Mesh _egzozMesh;
        readonly List<(Transform t, bool on, Quaternion bas)> _teker = new List<(Transform, bool, Quaternion)>();
        float _yatma, _yatmaHiz, _burun, _burunHiz, _hiz, _teker360, _yay, _yayHiz, _uzama;
        Vector3 _surucuBazYer;
        public YaratikModeli Surucu { get; private set; }
        public Material Malzeme { get; private set; }

        public static Araba Kur(Varliklar v, Takili k, bool surucuVar = true)
        {
            var a = new GameObject("Araba").AddComponent<Araba>();
            a._ic = new GameObject("Ic").transform;
            a._ic.SetParent(a.transform, false);
            var g = Arac.Kur(v, k.araba, a._ic);
            g.transform.localScale = Vector3.one * Ayarlar.ArabaOlcek;
            a.Malzeme = g.GetComponentInChildren<Renderer>().sharedMaterial;
            foreach (var t in g.GetComponentsInChildren<Transform>())
            {
                if (t.name == "body") a._govde = t;
                else if (t.name.StartsWith("wheel-")) a._teker.Add((t, t.name.Contains("front"), t.localRotation));
            }
            a.Surucu = YaratikModeli.Kur(v, k.surucu, a._govde, Ayarlar.SurucuBoy / Ayarlar.ArabaOlcek);
            Sapka.Tak(v, a.Surucu, k.sapka, Ayarlar.SurucuBoy / Ayarlar.ArabaOlcek);
            if (!surucuVar) a.Surucu.gameObject.SetActive(false);
            a._surucuBazYer = Arac.Koltuk(k.araba) - a._govde.localPosition;
            a.Surucu.transform.localPosition = a._surucuBazYer;
            a._cizim = a._ic.GetComponentsInChildren<Renderer>();
            a._golge = Bicim.Golge(v, a.transform, 0.19f, 0.30f);
            if (k.neon != "")
            {
                a._neon = k.neon; a._neonMat = new Material(v.parcacik) { renderQueue = 2996 };
                a._neonMat.SetTexture("_BaseMap", Arac.IsikDokusu()); a._neonMat.SetColor("_Renk", Color.clear);
                a._neonIsik = Bicim.Nesne("Neon", a._ic, Bicim.Kare(), a._neonMat).transform;
                a._neonIsik.localPosition = new Vector3(0f, 0.006f, 0f); a._neonIsik.localScale = new Vector3(0.30f, 1f, 0.42f);
                a.NeonCiz(1f);
            }

            // Rakip arabalar için çift arka egzoz parıltı konisi
            if (_egzozMesh == null)
                _egzozMesh = Bicim.Dondur(new[] { new Vector2(0.001f, 0.85f), new Vector2(0.24f, 0.0f) }, 10);
            a._egzozMat = new Material(v.parcacik) { renderQueue = 3003 };
            a._egzozMat.SetColor("_Renk", new Color(1f, 0.62f, 0.16f, 0.65f));
            a._egzoz = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var eg = Bicim.Nesne("RakipEgzoz_" + i, g.transform, _egzozMesh, a._egzozMat).transform;
                eg.localPosition = new Vector3(i == 0 ? -0.50f : 0.50f, 0.34f, -1.60f);
                eg.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                a._egzoz[i] = eg;
            }
            return a;
        }

        string _neon = ""; Material _neonMat; Transform _neonIsik;
        void NeonCiz(float guc) { if (_neonMat == null) return; var c = Arac.Neon(_neon); c.a = (_hayaletMi ? 0.45f : 0.85f) * guc; _neonMat.SetColor("_Renk", c); }

        /// <summary>Menüdeki duran araba: egzoz alevi çizilmez.</summary>
        public void EgzozYok() { foreach (var e in _egzoz) e.gameObject.SetActive(false); }

        /// <summary>Bütün araba yarı saydam ve tek renk olur.</summary>
        public void HayaletYap(Varliklar v)
        {
            _hayaletMi = true;
            _hayalet = new Material(v.hayalet);
            _hayalet.SetColor("_Renk", Ayarlar.HayaletRengi);
            foreach (var r in _cizim)
            {
                var d = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < d.Length; i++) d[i] = _hayalet;
                r.sharedMaterials = d;
            }
            if (_egzoz != null) foreach (var e in _egzoz) if (e != null) e.gameObject.SetActive(false);
            _golge.localScale *= 0.8f;
        }

        Material[] _dolu, _gecis; bool _gecisAcik; float _icinden;
        /// <summary>Rakip araba oyuncunun içinden geçerken kendi renkleriyle yarı saydam olur, çarpışma yok (kullanıcı, 26 Ara: "GTA'daki gibi").</summary>
        public void GecisKur(Varliklar v)
        {
            _dolu = new Material[_cizim.Length]; _gecis = new Material[_cizim.Length];
            for (int i = 0; i < _cizim.Length; i++)
            {
                _dolu[i] = _cizim[i].sharedMaterial;
                _gecis[i] = new Material(v.hayalet); _gecis[i].SetColor("_Renk", _dolu[i].GetColor("_Renk")); _gecis[i].SetTexture("_BaseMap", _dolu[i].GetTexture("_BaseMap"));
            }
        }

        /// <param name="u">0: ayrı, 1: tam üst üste</param>
        public void Icinden(float u, float dt)
        {
            _icinden = Mathf.MoveTowards(_icinden, u, dt * 6f);
            if (_gecis == null) return;
            bool acik = _icinden > 0.02f;
            if (acik != _gecisAcik) { _gecisAcik = acik; for (int i = 0; i < _cizim.Length; i++) _cizim[i].sharedMaterial = acik ? _gecis[i] : _dolu[i]; }
        }

        public void GolgeYok() => _golge.gameObject.SetActive(false);

        /// <summary>0 görünür, 1 yok.</summary>
        public void Saydam(float u)
        {
            _ic.gameObject.SetActive(u < 0.99f); NeonCiz(1f - u);
            if (_hayalet != null) { _hayalet.SetFloat("_Guc", Ayarlar.HayaletGuc * (1f - u) * (1f - 0.45f * _icinden)); _golge.gameObject.SetActive(u < 0.5f); return; }
            if (_gecisAcik) foreach (var m in _gecis) m.SetFloat("_Guc", (1f - u) * Mathf.Lerp(0.9f, 0.38f, _icinden));
            else foreach (var r in _cizim) r.sharedMaterial.SetFloat("_Cozulme", u);
            _golge.gameObject.SetActive(u < 0.5f);
        }

        /// <param name="yan">−1..1, sağa artı</param>
        /// <param name="takla">kalan takla süresi</param>
        public void Guncelle(Vector2 yer, float yaw, float yan, float hiz, bool nitro, float takla, float dt)
        {
            float u = takla > 0f ? 1f - takla / Ayarlar.EngelSure : 0f, done = u * u * (3f - 2f * u) * 360f;
            float zipla = Mathf.Sin(u * Mathf.PI) * Ayarlar.TaklaZipla;
            transform.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, yaw, 0f));
            if (dt <= 0f) return;
            float ivme = Mathf.Clamp((hiz - _hiz) / dt, -1.5f, 1.5f);
            _hiz = Mathf.Lerp(_hiz, hiz, 1f - Mathf.Exp(-dt / 0.12f));
            _yatma = Mathf.SmoothDamp(_yatma, -yan * Ayarlar.Yatma, ref _yatmaHiz, Ayarlar.YatmaSure, float.MaxValue, dt);
            _burun = Mathf.SmoothDamp(_burun, Mathf.Clamp(-ivme * Ayarlar.BurunAci * 2f, -Ayarlar.BurunAci, Ayarlar.BurunAci) - (nitro ? Ayarlar.BurunAci : 0f), ref _burunHiz, 0.12f, float.MaxValue, dt);
            _uzama = Mathf.MoveTowards(_uzama, nitro ? 0.08f : 0f, dt * 0.5f);
            // takladan inince iki kez yaylanır
            if (u > 0.94f) _yayHiz = -0.35f;
            _yayHiz += (-_yay * 520f - _yayHiz * 9f) * dt; _yay += _yayHiz * dt;

            _ic.localPosition = new Vector3(0f, zipla + Mathf.Max(-0.012f, _yay), 0f);
            _ic.localRotation = Quaternion.Euler(0f, done, 0f);
            _ic.localScale = new Vector3(1f - _uzama * 0.4f, 1f, 1f + _uzama);
            _govde.localRotation = Quaternion.Euler(_burun, 0f, _yatma);
            _teker360 = Mathf.Repeat(_teker360 + hiz * dt / (0.3f * Ayarlar.ArabaOlcek) * Mathf.Rad2Deg, 360f);
            foreach (var (t, on, bas) in _teker) t.localRotation = bas * Quaternion.Euler(0f, on ? yan * Ayarlar.OnTeker : 0f, 0f) * Quaternion.Euler(_teker360, 0f, 0f);
            if (Surucu != null && Surucu.gameObject.activeSelf)
            {
                float faz = transform.GetInstanceID() * 0.37f;
                float zip = Mathf.Abs(Mathf.Sin(Time.time * (nitro ? 10.5f : 6.5f) + faz)) * (hiz > 0.05f ? 0.075f : 0.025f);
                Surucu.transform.localPosition = _surucuBazYer + Vector3.up * zip;
                Surucu.transform.localRotation = Quaternion.Euler(0f, yan * 14f, Mathf.Sin(Time.time * 4f + faz) * 6f);
            }
            if (!_hayaletMi && _egzoz != null && _egzozMat != null)
            {
                float tit = 0.5f + 0.5f * Mathf.Sin(Time.time * 36f + transform.GetInstanceID());
                float uz = nitro ? Mathf.Lerp(1.35f, 1.95f, tit) : hiz > 0.08f ? Mathf.Lerp(0.55f, 0.95f, tit) : 0.20f;
                Color ec = nitro ? Ayarlar.Nitro : Color.Lerp(Ayarlar.Kivilcim, Ayarlar.Altin, tit * 0.5f);
                ec.a = nitro ? 0.82f : hiz > 0.08f ? 0.62f : 0.25f;
                _egzozMat.SetColor("_Renk", ec);
                for (int i = 0; i < _egzoz.Length; i++) _egzoz[i].localScale = new Vector3(0.85f, uz, 0.85f);
            }
        }
    }
}
