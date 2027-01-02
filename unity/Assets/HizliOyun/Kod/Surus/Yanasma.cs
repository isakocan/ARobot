using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Yarıştan önce robotu başlangıç çizgisine tam ortadan ve düz sokar. GAZ basılıyken çalışır, yönü oyun verir, yalnız ölçülen konumu kullanır.
    /// 27 Ara kaydında robot pistin ortasından 44 cm yandayken geri sayım başlıyordu, araba yarışa pistin dışından giriyordu.
    /// Uzaktaysa pistin üstünden kısa taraftan gelir, yakındaysa çizginin biraz arkasına geçer, düzelir ve çizgiye girer.
    /// </summary>
    public sealed class Yanasma
    {
        enum Asama { Yol, Nokta, Cevir, Gir }
        const float Arkada = 0.55f;
        readonly ISurusKaynagi _k; readonly Pist _p; readonly YonSurus _s;
        readonly Vector2 _o, _t, _n; readonly float _yaw0;
        Asama _a; int _yon; float _kapali, _yolda;
        public bool Bitti { get; private set; }
        /// <summary>Önü kapalı olduğu için bekliyor.</summary>
        public bool Kapali => _kapali > 1f;
        public float Yon => _s.Yon;
        public bool YonVar => _s.YonVar;

        public Yanasma(Pist p, ISurusKaynagi k, DonusTablosu tablo)
        {
            _p = p; _k = k; _s = new YonSurus(k, tablo); _o = p.Orta[0]; _t = p.TegetS(0f); _n = new Vector2(_t.y, -_t.x); _yaw0 = p.YawS(0f);
            Sec();
        }

        static (float x, float y) Yerel(Pist p, Vector2 q) { var t = p.TegetS(0f); var f = q - p.Orta[0]; return (Vector2.Dot(f, t), Vector2.Dot(f, new Vector2(t.y, -t.x))); }

        /// <summary>Robot başlangıç çizgisinde, pistin içinde ve düz mü.</summary>
        public static bool Yerinde(Pist p, Vector2 konum, float yaw, float yan = Ayarlar.BaslaYan, float enAci = Ayarlar.BaslaAci)
        {
            var (x, y) = Yerel(p, konum);
            return x > -0.18f && x < 0.40f && Mathf.Abs(y) < yan && Mathf.Abs(Mathf.DeltaAngle(p.YawS(0f), yaw)) < enAci;
        }

        /// <summary>Orta çizgide önce gidilecek yer: robot yandaysa çizginin hemen yanına, gerideyse kendi hizasına, hiç dolanmadan.</summary>
        Vector2 Arka;
        void ArkaSec() { var (x, y) = Yerel(_p, _k.Konum); Arka = _o + _t * Mathf.Clamp(x + 0.25f * Mathf.Abs(y), -Arkada, 0.04f); }

        void Sec()
        {
            var (x, y) = Yerel(_p, _k.Konum); float aci = Mathf.Abs(Mathf.DeltaAngle(_yaw0, _k.YawDerece));
            if (x < -0.15f && x > -1.1f && Mathf.Abs(y) < Mathf.Min(0.30f, -x * 0.5f) && aci < 60f) { _a = Asama.Gir; return; }
            if (_p.Duz != null || Mathf.Abs(x) < 0.95f && Mathf.Abs(y) < 0.75f) { _a = Asama.Nokta; ArkaSec(); return; }
            _yolda = 0f; _a = Asama.Yol; float s = _p.EnYakin(_k.Konum) * _p.Adim; _yon = s < _p.Boy * 0.55f ? -1 : 1;
        }

        public void Izle(float dt) => _s.Izle(dt);
        /// <summary>GAZ bırakıldı ya da oyun durdu.</summary>
        public void Birak() { _s.Birak(); _kapali = 0f; }
        public void Sifirla() { _s.Sifirla(); Sec(); }

        /// <summary>GAZ basılıyken her karede.</summary>
        public void Sur(float dt)
        {
            var q = _k.Konum; var (x, y) = Yerel(_p, q); float yaw = _k.YawDerece;
            _kapali = _k.OnKapali ? _kapali + dt : 0f;
            if (Yerinde(_p, q, yaw, 0.08f, 7f)) { Bitti = true; _k.Durdur(); return; }
            if (_kapali > 2.5f && _a != Asama.Yol && _p.Duz == null) { _kapali = 0f; _yon = -_yon; _a = Asama.Yol; }      // önü açılmıyor: pistin öbür tarafından dener
            switch (_a)
            {
                case Asama.Yol:
                {
                    _yolda += dt; if (_yolda > 1.5f && Mathf.Abs(x) < 0.9f && Mathf.Abs(y) < 0.6f) { Sec(); if (_a == Asama.Yol) { _a = Asama.Nokta; ArkaSec(); } return; }
                    int i = _p.EnYakin(q); var h = _p.Orta[_p.Sar(i + _yon * Mathf.RoundToInt(0.38f / _p.Adim))] - q;
                    _s.YonVer(Mathf.Atan2(h.x, h.y) * Mathf.Rad2Deg, dt, Ayarlar.KesifHiz * 0.88f); return;
                }
                case Asama.Nokta:
                {
                    var h = Arka - q; if (h.magnitude < 0.07f) { _a = Asama.Cevir; return; }
                    _s.YonVer(Mathf.Atan2(h.x, h.y) * Mathf.Rad2Deg, dt, h.magnitude > 0.35f ? 0.27f : 0.19f); return;
                }
                case Asama.Cevir:
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, _yaw0)) < 6f) { if (Yerinde(_p, q, yaw, 0.13f, 7f)) { Bitti = true; _k.Durdur(); } else _a = Asama.Gir; return; }
                    _s.YonVer(_yaw0, dt, 0f); return;
                default:
                    if (x > -0.07f)
                    {
                        _a = Asama.Nokta; Arka = _o - _t * Arkada; return;      // çizgiye eğri geldi: geri dönüp yeniden girer
                    }
                    _s.YonVer(_yaw0 + Mathf.Atan2(-y, 0.26f) * Mathf.Rad2Deg, dt, x < -0.35f ? 0.25f : 0.19f); return;
            }
        }

        /// <summary>Robottan başlangıç çizgisine kalan yol, yerdeki oklar için.</summary>
        public void Rota(List<Vector2> l)
        {
            l.Clear(); var q = _k.Konum; l.Add(q);
            if (_a == Asama.Yol) for (int i = _p.EnYakin(q), n = 0; n < 60; n++) { i = _p.Sar(i + _yon * 3); var (x, y) = Yerel(_p, _p.Orta[i]); if (Mathf.Abs(x) < 0.6f && Mathf.Abs(y) < 0.4f) break; l.Add(_p.Orta[i]); }
            if (_a <= Asama.Nokta) l.Add(Arka);
            l.Add(_o + _t * Ayarlar.ArabaIleri);
        }
    }
}
