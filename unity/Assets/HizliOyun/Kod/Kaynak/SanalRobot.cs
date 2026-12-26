using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Masaüstündeki robot: poz 15 Hz ve 160 ms eski, komut 100 ms gecikmeli, motor rampası 320 ms.
    /// pist_dene.py'deki Robot sınıfının karşılığı. Orta tip yedi gerçek kayıttan ölçülen dönüştür.
    /// </summary>
    public sealed class SanalRobot : ISurusKaynagi
    {
        public enum Tip { Iyi, Orta, Kotu }
        const float Adim = 1f / 60f, PozGecikme = 0.16f, KomutGecikme = 0.10f, Rampa = 0.32f, DonusRampa = 0.08f, PozAralik = 1f / 15f;

        readonly float _k, _e, _gurultu;
        readonly System.Random _r;
        readonly Queue<(double t, float l, float r)> _komut = new Queue<(double, float, float)>();
        readonly Queue<(double t, float x, float z, float yaw)> _gecmis = new Queue<(double, float, float, float)>();
        (double t, float x, float z, float yaw) _eski;
        double _t, _sonPoz;
        float _artik, _x, _z, _yaw, _l, _rr, _w, _hl, _hr, _istekSol, _istekSag;

        public SanalRobot(Tip tip, float gurultu = 1f, int tohum = 7)
        {
            (_k, _e) = tip == Tip.Iyi ? (2.08f, 0f) : tip == Tip.Orta ? (3.49f, 0.25f) : (8.3f, 0.42f);
            _gurultu = gurultu;
            _r = new System.Random(tohum);
        }

        public bool Hazir => true;
        public string Durum => "Sanal robot";
        public bool KonumVar => true;
        /// <summary>Denemede işaretler görünmez olur: yeni konum gelmez.</summary>
        public bool IsaretYok { get => _isaretYok; set { _isaretYok = value; _korBas = _t; } }
        bool _isaretYok; double _korBas;
        public float KonumYasi => _isaretYok ? (float)(_t - _korBas) : 0f;
        public Vector2 Konum { get; private set; }
        public float YawDerece { get; private set; }
        public float Hiz => (_l + _rr) * 0.5f;
        /// <summary>Sanal odanın içi. Boşsa duvar yok.</summary>
        public Rect? Oda;
        public bool OnKapali { get { float a = _yaw; return Oda.HasValue && !Oda.Value.Contains(new Vector2(_x + Mathf.Sin(a) * 0.35f, _z + Mathf.Cos(a) * 0.35f)); } }
        public List<IsaretYeri> Isaretler { get; } = new List<IsaretYeri>();
        public void KesifBasla() { }
        public int PozNo { get; private set; }
        public Vector2 GercekKonum => new Vector2(_x, _z);

        public void Yerlestir(Vector2 yer, float yawDerece)
        {
            _x = yer.x; _z = yer.y; _yaw = yawDerece * Mathf.Deg2Rad;
            _l = _rr = _w = _hl = _hr = _istekSol = _istekSag = 0f;
            _komut.Clear(); _gecmis.Clear();
            _eski = (_t, _x, _z, _yaw);
            PozVer();
        }

        public void Teker(float solMs, float sagMs) { _istekSol = solMs; _istekSag = sagMs; }
        public void ElleTeker(float solMs, float sagMs) => Teker(solMs, sagMs);
        public string IsaretIpucu => "İşaret aranıyor";
        public void Durdur() => Teker(0f, 0f);

        public void Guncelle(float dt)
        {
            _artik = Mathf.Min(_artik + dt, 0.25f);
            while (_artik >= Adim * 0.999f) { _artik -= Adim; Ilerle(); }
        }

        void Ilerle()
        {
            _komut.Enqueue((_t, _istekSol, _istekSag));
            while (_komut.Count > 0 && _komut.Peek().t <= _t - KomutGecikme) { var k = _komut.Dequeue(); _hl = k.l; _hr = k.r; }
            float m = Ayarlar.TekerEnCok / Rampa * Adim;
            _l = Mathf.MoveTowards(_l, _hl, m);
            _rr = Mathf.MoveTowards(_rr, _hr, m);
            float d = _l - _rr, hedef = Mathf.Sign(d) * _k * Mathf.Max(0f, Mathf.Abs(d) - _e);
            _w += (hedef - _w) * Adim / DonusRampa;
            float v = (_l + _rr) * 0.5f;
            _yaw += _w * Adim;
            _x += v * Mathf.Sin(_yaw) * Adim;
            _z += v * Mathf.Cos(_yaw) * Adim;
            if (Oda.HasValue) { var o = Oda.Value; _x = Mathf.Clamp(_x, o.xMin + 0.15f, o.xMax - 0.15f); _z = Mathf.Clamp(_z, o.yMin + 0.15f, o.yMax - 0.15f); }
            _t += Adim;
            _gecmis.Enqueue((_t, _x, _z, _yaw));
            if (!_isaretYok && _t - _sonPoz >= PozAralik - 1e-4) PozVer();
        }

        void PozVer()
        {
            _sonPoz = _t;
            while (_gecmis.Count > 0 && _gecmis.Peek().t <= _t - PozGecikme) _eski = _gecmis.Dequeue();
            Konum = new Vector2(_eski.x + Gurultu(0.015f), _eski.z + Gurultu(0.015f));
            YawDerece = _eski.yaw * Mathf.Rad2Deg + Gurultu(0.8f);
            PozNo++;
        }

        float Gurultu(float sapma)
        {
            double u = 1.0 - _r.NextDouble(), v = _r.NextDouble();
            return (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * v)) * sapma * _gurultu;
        }
    }
}
