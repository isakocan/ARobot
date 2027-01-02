using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Rakibin, hayaletin ve menünün arabası: yatma, burun, dönen tekerler, takla, rampadan uçuş ve koltuktaki sürücü.</summary>
    public sealed class Araba : MonoBehaviour
    {
        Transform _ic, _govde, _golge; Transform[] _alev; Material _alevMat, _hayalet;
        Renderer[] _cizim;
        readonly List<Renderer> _toon = new List<Renderer>(); readonly List<Material> _boya = new List<Material>();      // sürücü ve motosiklet çizgi film, arabalar parlak boya
        bool _hayaletMi;
        readonly List<(Transform t, bool on, Quaternion bas)> _teker = new List<(Transform, bool, Quaternion)>();
        float _yatma, _yatmaHiz, _burun, _burunHiz, _hiz, _teker360, _yay, _yayHiz, _uzama, _alevGuc, _ucBurun, _ucTakla;
        Vector3 _surucuBazYer;
        public YaratikModeli Surucu { get; private set; }
        /// <summary>Rampadaki yükseklik (m). Adı da onunla havalanır.</summary>
        public float Yuk { get; private set; }

        public static Araba Kur(Varliklar v, Takili k, bool surucuVar = true)
        {
            var a = new GameObject("Araba").AddComponent<Araba>();
            a._ic = new GameObject("Ic").transform;
            a._ic.SetParent(a.transform, false);
            var g = Arac.Kur(v, k.araba, a._ic, a._boya);
            g.transform.localScale = Vector3.one * Ayarlar.ArabaOlcek;
            foreach (var t in g.GetComponentsInChildren<Transform>())
            {
                if (t.name == "body") a._govde = t;
                else if (t.name.StartsWith("wheel-", System.StringComparison.Ordinal)) a._teker.Add((t, t.name.Contains("front"), t.localRotation));
            }
            float boy = Arac.SurucuBoy(k.araba) * Ayarlar.SurucuBoy / Ayarlar.ArabaOlcek;
            a.Surucu = YaratikModeli.Kur(v, k.surucu, a._govde, boy);
            Sapka.Tak(v, a.Surucu, k.sapka, boy);
            if (!surucuVar) a.Surucu.gameObject.SetActive(false);
            a._surucuBazYer = Arac.Koltuk(k.araba) - a._govde.localPosition;
            a.Surucu.transform.localPosition = a._surucuBazYer;
            a._cizim = a._ic.GetComponentsInChildren<Renderer>();
            foreach (var r in a._cizim) if (r.sharedMaterial.HasProperty("_KonturKalinlik")) a._toon.Add(r);
            a._golge = Bicim.Golge(v, a.transform, 0.19f, 0.30f);
            if (k.neon != "")
            {
                a._neon = k.neon; a._neonMat = new Material(v.parcacik) { renderQueue = 2996 };
                a._neonMat.SetTexture("_BaseMap", Arac.IsikDokusu()); a._neonMat.SetColor("_Renk", Color.clear);
                a._neonIsik = Bicim.Nesne("Neon", a._ic, Bicim.Kare(), a._neonMat).transform;
                a._neonIsik.localPosition = new Vector3(0f, 0.006f, 0f); a._neonIsik.localScale = new Vector3(0.30f, 1f, 0.42f);
                a.NeonCiz(1f);
            }
            a._alev = Arac.AlevKur(v, a._govde, k.araba, out a._alevMat); a.AlevKapat(true);
            return a;
        }

        string _neon = ""; Material _neonMat; Transform _neonIsik;
        void NeonCiz(float guc) { if (_neonMat == null) return; var c = Arac.Neon(_neon); c.a = (_hayaletMi ? 0.45f : 0.85f) * guc; _neonMat.SetColor("_Renk", c); }
        bool _alevKapali;
        /// <summary>Alev yalnız yarışan arabada çizilir. Menüdeki araba ve hayalet alevsizdir.</summary>
        void AlevKapat(bool kapat) { _alevKapali = kapat; foreach (var a in _alev) a.gameObject.SetActive(!kapat); }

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
            _golge.localScale *= 0.8f;
        }

        Material[] _dolu, _gecis; bool _gecisAcik; float _icinden;
        /// <summary>Rakip araba oyuncunun içinden geçerken kendi renkleriyle yarı saydam olur, çarpışma yok (kullanıcı, 26 Ara: "GTA'daki gibi").</summary>
        public void GecisKur(Varliklar v)
        {
            AlevKapat(false);
            _dolu = new Material[_toon.Count]; _gecis = new Material[_toon.Count];
            for (int i = 0; i < _toon.Count; i++)
            {
                _dolu[i] = _toon[i].sharedMaterial;
                _gecis[i] = new Material(v.hayalet); _gecis[i].SetColor("_Renk", _dolu[i].GetColor("_Renk")); _gecis[i].SetTexture("_BaseMap", _dolu[i].GetTexture("_BaseMap"));
            }
        }

        /// <param name="u">0: ayrı, 1: tam üst üste</param>
        public void Icinden(float u, float dt)
        {
            _icinden = Mathf.MoveTowards(_icinden, u, dt * 6f);
            if (_gecis == null) return;
            bool acik = _icinden > 0.02f;
            if (acik != _gecisAcik) { _gecisAcik = acik; for (int i = 0; i < _toon.Count; i++) _toon[i].sharedMaterial = acik ? _gecis[i] : _dolu[i]; }
        }

        public void GolgeYok() => _golge.gameObject.SetActive(false);
        /// <summary>Islak yolda baş aşağı görüntüsü çizilir.</summary>
        public void AynaAc() { if (!_hayaletMi) Arac.AynaKur(_ic, _boya); }

        /// <summary>0 görünür, 1 yok.</summary>
        float _sonSaydam, _aynaOnce;
        /// <summary>Dikiz aynası çizilirken yanından geçilip ekrandan silinen araba da görünür, sonra eski hâline döner.</summary>
        public void AynaIcin(bool ac, float u) { if (ac) { _aynaOnce = _sonSaydam; Saydam(u); } else Saydam(_aynaOnce); }
        public void Saydam(float u)
        {
            _sonSaydam = u;
            _ic.gameObject.SetActive(u < 0.99f); NeonCiz(1f - u); _golge.gameObject.SetActive(u < 0.5f && Yuk < 0.12f);
            if (_hayalet != null) { _hayalet.SetFloat("_Guc", Ayarlar.HayaletGuc * (1f - u) * (1f - 0.45f * _icinden)); return; }
            float sil = Mathf.Max(u, 0.55f * _icinden); foreach (var m in _boya) m.SetFloat("_Sil", sil);
            if (_gecisAcik) foreach (var m in _gecis) m.SetFloat("_Guc", (1f - u) * Mathf.Lerp(0.9f, 0.38f, _icinden));
            else foreach (var r in _toon) r.sharedMaterial.SetFloat("_Cozulme", u);
        }

        /// <summary>Rampadaki yükseklik, burun ve takla açısı. Bir sonraki <see cref="Guncelle"/> çizer.</summary>
        public void Ucus(float yuk, float burun, float takla) { Yuk = yuk; _ucBurun = burun; _ucTakla = takla; }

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
            Arac.Ucur(_ic, Yuk, _ucBurun, _ucTakla);
            _govde.localRotation = Quaternion.Euler(_burun, 0f, _yatma);
            _teker360 = Mathf.Repeat(_teker360 + hiz * dt / (0.3f * Ayarlar.ArabaOlcek) * Mathf.Rad2Deg, 360f);
            foreach (var (t, on, bas) in _teker) t.localRotation = bas * Quaternion.Euler(0f, on ? yan * Ayarlar.OnTeker : 0f, 0f) * Quaternion.Euler(_teker360, 0f, 0f);
            if (Surucu != null && Surucu.gameObject.activeSelf)
            {
                float faz = transform.GetInstanceID() * 0.37f;
                float zip = Mathf.Abs(Mathf.Sin(Time.time * (nitro ? 10.5f : 6.5f) + faz)) * (hiz > 0.05f ? 0.060f : 0.020f);
                Surucu.transform.localPosition = _surucuBazYer + Vector3.up * zip;
                Surucu.transform.localRotation = Quaternion.Euler(0f, yan * 14f, Mathf.Sin(Time.time * 4f + faz) * 6f);
            }
            if (_alevKapali) return;
            _alevGuc = Mathf.MoveTowards(_alevGuc, nitro || hiz > 0.42f ? 1f : hiz > 0.08f ? 0.16f : 0.05f, dt * 5f); Arac.AlevCiz(_alev, _alevMat, _alevGuc);
        }

        void OnDestroy()
        {
            foreach (var m in _boya) Destroy(m); Destroy(_alevMat); if (_neonMat != null) Destroy(_neonMat); if (_hayalet != null) Destroy(_hayalet);
            if (_gecis != null) foreach (var m in _gecis) Destroy(m);
        }
    }
}
