using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HizliOyun
{
    /// <summary>
    /// "Direksiyon başında" görüşü: oyuncu arabanın içinden bakar, eldivenler direksiyonu çevirir.
    /// Araba gidiş yönüne bağlıdır, etrafa bakınca baş döner. Görüntüyü yalnız robot oynatır.
    /// </summary>
    public sealed class Kokpit
    {
        const float En = 0.205f, Birim = En / 2.12f;      // arabanın eni (m), modelin kendi eni 2,12
        const int KaputKatman = 29;
        static readonly Vector3 GozYeri = new Vector3(0f, 1.46f, -0.44f);
        readonly Camera _kam; readonly Transform _kok, _icMekan, _dir; readonly Transform[] _kol = new Transform[2]; readonly List<Material> _mat = new List<Material>();
        float _aci, _aciHiz, _uc;

        public Kokpit(Varliklar v, Camera kam, int araba)
        {
            _kam = kam; _kok = new GameObject("Kokpit").transform; var kaput = new GameObject("Kaput").transform; kaput.SetParent(_kok, false); kaput.localScale = Vector3.one * (En / Arac.En); Arac.KurSpor(v, araba, kaput, _mat);
            _icMekan = new GameObject("IcMekan").transform; _icMekan.SetParent(_kok, false); _icMekan.localScale = Vector3.one * Birim;
            var ms = new (string ad, Material m)[] { ("boya", Boya(Arac.Renk(araba), 0.55f)), ("deri", Boya(new Color(0.085f, 0.088f, 0.10f), 0.16f)), ("jant", Boya(new Color(0.72f, 0.74f, 0.78f), 0.70f)), ("eldiven", Boya(new Color(0.94f, 0.95f, 0.99f), 0.05f, 0.05f)), ("cizgi", Boya(new Color(1f, 0.74f, 0.06f), 0.05f, 0.25f)), ("koyu", Boya(new Color(0.09f, 0.095f, 0.11f), 0.22f)) };
            void Al(string ad, Transform ust)
            {
                var g = Object.Instantiate(v.kokpit, ust); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * g.transform.localRotation;
                foreach (var r in g.GetComponentsInChildren<Renderer>())
                {
                    if (!r.name.StartsWith(ad, System.StringComparison.Ordinal)) { r.enabled = false; continue; }
                    var l = r.sharedMaterials; for (int i = 0; i < l.Length; i++) foreach (var (a, m) in ms) if (l[i] != null && l[i].name.ToLowerInvariant().StartsWith(a, System.StringComparison.Ordinal)) { l[i] = m; break; }
                    r.sharedMaterials = l; r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            _dir = new GameObject("Direksiyon").transform; _dir.SetParent(_icMekan, false); _dir.localPosition = new Vector3(0f, 0.915f, 0.20f); Al("direksiyon", _dir); Al("konsol", _icMekan);
            for (int i = 0; i < 2; i++) { _kol[i] = new GameObject("Kol").transform; _kol[i].SetParent(_icMekan, false); Al("kol", _kol[i]); }
            foreach (var t in _kok.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = KaputKatman;
        }

        Material Boya(Color c, float yansi, float isik = 0f) { var m = DunyaOrtak.Boya(c, yansi, isik); _mat.Add(m); return m; }

        /// <param name="yaw">arabanın gidiş yönü, bakış yönü değil</param>
        /// <param name="cubuk">direksiyondaki el, -1..1</param>
        /// <param name="kivrim">virajı kendi alan arabanın dönüşü, derece</param>
        /// <param name="ucus">rampada havadaysa 0..1, yerdeyse eksi</param>
        /// <param name="yanFark">hedef şerit ile robotun gerçek yanı arasındaki fark (m)</param>
        public void Guncelle(float yaw, float cubuk, float kivrim, float ucus, float dt, float yanFark = 0f)
        {
            _uc = ucus >= 0f ? Mathf.Sin(ucus * Mathf.PI) : Mathf.MoveTowards(_uc, 0f, dt * 6f);
            _aci = Mathf.SmoothDamp(_aci, Mathf.Clamp(cubuk * 52f + Mathf.Clamp(kivrim * 1.1f, -34f, 34f), -80f, 80f), ref _aciHiz, 0.07f, float.MaxValue, Mathf.Max(dt, 1e-4f));
            float yat = _aci / 80f; _kok.rotation = Quaternion.Euler(-5f * _uc, yaw + yat * 2.2f, -yat * 2.4f);
            Vector3 yanKay = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * Mathf.Clamp(yanFark * 0.45f, -0.055f, 0.055f);
            _kok.position = _kam.transform.position - _kok.rotation * (GozYeri * Birim) + yanKay; _dir.localRotation = Quaternion.Euler(30f, 0f, 0f) * Quaternion.Euler(0f, 0f, -_aci);
            for (int i = 0; i < 2; i++)
            {
                float yn = i == 0 ? 1f : -1f, a = yn * 56f * Mathf.Deg2Rad; var bilek = _dir.TransformPoint(new Vector3(Mathf.Sin(a) * 0.154f, Mathf.Cos(a) * 0.154f, -0.042f)); var dirsek = _icMekan.TransformPoint(new Vector3(yn * 0.42f, 0.52f, -0.62f));
                _kol[i].SetPositionAndRotation(bilek, Quaternion.LookRotation(dirsek - bilek, _kok.up));
            }
        }

        public void Sil()
        {
            if (_kok != null) Object.Destroy(_kok.gameObject); foreach (var m in _mat) Object.Destroy(m);
        }
    }
}
