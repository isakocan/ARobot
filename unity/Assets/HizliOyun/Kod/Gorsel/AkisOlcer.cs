using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Kameranın akıcılığı: kareler arası hız ve dönüş sıçraması, 1/60 sn'ye çevrilmiş. Takılan kare (25 ms üstü) sayılmaz.</summary>
    public sealed class AkisOlcer
    {
        readonly List<float> _hiz = new List<float>(), _donus = new List<float>();
        Vector2 _yer; float _yaw, _v, _w; int _n;

        public void Ekle(Vector2 yer, float yaw, float dt)
        {
            if (dt <= 0f || dt > 0.025f) { _n = 0; _yer = yer; _yaw = yaw; return; }
            float v = (yer - _yer).magnitude / dt, w = Mathf.DeltaAngle(_yaw, yaw) / dt, o = 1f / (60f * dt);
            if (_n >= 2) { _hiz.Add(Mathf.Abs(v - _v) * 1000f * o); _donus.Add(Mathf.Abs(w - _w) * o); }
            _yer = yer; _yaw = yaw; _v = v; _w = w; _n++;
        }

        public string Yaz()
        {
            if (_hiz.Count < 10) return "akicilik: olculemedi";
            _hiz.Sort(); _donus.Sort();
            float H(List<float> l) { float t = 0f; foreach (float x in l) t += x; return t / l.Count; }
            return string.Format(CultureInfo.InvariantCulture, "akicilik: hiz sicramasi {0:0} / {1:0} mm/sn, donus sicramasi {2:0.00} / {3:0.00} der/sn, {4} kare",
                H(_hiz), _hiz[(int)(_hiz.Count * 0.95f)], H(_donus), _donus[(int)(_donus.Count * 0.95f)], _hiz.Count);
        }
    }
}
