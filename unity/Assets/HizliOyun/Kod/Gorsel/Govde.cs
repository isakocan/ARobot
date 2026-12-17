using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotun üstünden bakarken ekranın altında görünen küçük araba. Kameraya bağlıdır, yolu kapatmaz.</summary>
    public sealed class Govde : MonoBehaviour
    {
        Transform _ic, _solTeker, _sagTeker;
        float _yatma, _yatmaHiz, _burun, _burunHiz, _hiz, _zipla, _ziplaHiz, _don, _yon, _yonHiz;
        public YaratikModeli Surucu { get; private set; }

        public static Govde Kur(Varliklar v, Camera kam, Takili k)
        {
            var g = new GameObject("Govde").AddComponent<Govde>();
            g.transform.SetParent(kam.transform, false);
            g._ic = new GameObject("Ic").transform;
            g._ic.SetParent(g.transform, false);
            var m = v.Kur(v.araclar[k.araba], v.aracDokusu, g._ic);
            g.Surucu = YaratikModeli.Kur(v, k.surucu, g._ic, 1f);
            g.Surucu.transform.localPosition = k.araba == 4 ? new Vector3(0f, 0.5f, -0.35f) : k.araba == 2 ? new Vector3(0f, 1.15f, -0.45f) : new Vector3(0f, 0.55f, -0.72f);
            Sapka.Tak(v, g.Surucu, k.sapka, 1f);
            foreach (var t in m.GetComponentsInChildren<Transform>())
            {
                if (t.name == "wheel-front-left") g._solTeker = t;
                if (t.name == "wheel-front-right") g._sagTeker = t;
            }
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0012f);
            g.Yerlestir(Ayarlar.GovdeOlcek, Ayarlar.GovdeYer);
            return g;
        }

        public void Yerlestir(float olcek, Vector3 yer)
        {
            _ic.localScale = Vector3.one * olcek;
            transform.localPosition = yer;
            transform.localRotation = Quaternion.Euler(-ARaki.Stillhouse.CanliOnKamera.Egim, 0f, 0f);   // gövde yere paralel
        }

        public void Sars(float guc) => _ziplaHiz += guc;

        /// <param name="yon">robotun burnu ile bakış arasındaki açı, derece</param>
        /// <param name="takla">kalan çarpma süresi</param>
        public void Guncelle(float cubuk, float yon, float hiz, bool nitro, float takla, float dt)
        {
            if (dt <= 0f) return;
            float ivme = Mathf.Clamp((hiz - _hiz) / dt, -1f, 1f);
            _hiz = Mathf.Lerp(_hiz, hiz, 1f - Mathf.Exp(-dt / 0.12f));
            _yatma = Mathf.SmoothDamp(_yatma, cubuk, ref _yatmaHiz, 0.08f, float.MaxValue, dt);
            _burun = Mathf.SmoothDamp(_burun, -ivme * 3f - (nitro ? 4f : 0f), ref _burunHiz, 0.12f, float.MaxValue, dt);
            _ziplaHiz += (-_zipla * 500f - _ziplaHiz * 10f) * dt; _zipla += _ziplaHiz * dt;
            float u = takla > 0f ? 1f - takla / Ayarlar.EngelSure : 0f;
            _don = u * u * (3f - 2f * u) * 360f;
            _yon = Mathf.SmoothDamp(_yon, Mathf.Clamp(yon * Ayarlar.GovdeDonusPay, -Ayarlar.GovdeDonusEnCok, Ayarlar.GovdeDonusEnCok), ref _yonHiz, 0.10f, float.MaxValue, dt);
            _ic.localPosition = new Vector3(_yatma * 0.006f, Mathf.Clamp(_zipla, -0.01f, 0.03f), nitro ? 0.008f : 0f);
            _ic.localRotation = Quaternion.Euler(_burun, _yatma * 9f + _yon + _don, -_yatma * 7f);
            var teker = Quaternion.Euler(0f, _yatma * Ayarlar.OnTeker, 0f);
            if (_solTeker != null) _solTeker.localRotation = teker;
            if (_sagTeker != null) _sagTeker.localRotation = teker;
        }
    }
}
