using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Serbest sürüşün kuralları: pist yok, robot GAZ basılıyken oyuncunun çevirdiği yöne gider, bırakınca durur. Süre ve kaybetme yok.
    /// Önünde eşya bilinen yerde kendiliğinden yavaşlar, nitro yalnız önü açıkken çalışır. Ekran bilmez.
    /// </summary>
    public sealed class SerbestOyun
    {
        readonly ISurusKaynagi _k;
        readonly DonusTablosu _tablo;
        readonly YonSurus _surus;
        readonly IsaretBekcisi _bekci = new IsaretBekcisi();
        float _onKapali;

        /// <summary>Verilen noktanın zemini: 1 açık, -1 dolu, 0 bilinmiyor.</summary>
        public Func<Vector2, int> Zemin = _ => 0;
        public float Depo { get; private set; } = 0.5f;
        public bool NitroAcik { get; private set; }
        public bool Suruyor { get; private set; }
        public bool Bitti;
        public string Duraklama { get; private set; }
        public bool Kor => _k.Hazir && _bekci.Durdu;
        public float Yon => _surus.Yon;
        public bool YonVar => _surus.YonVar;
        public event Action NitroBasladi;

        public SerbestOyun(ISurusKaynagi k, DonusTablosu tablo) { _k = k; _tablo = tablo; _surus = new YonSurus(k, tablo); }

        public void Doldur(float n) => Depo = Mathf.Min(1f, Depo + n);

        /// <summary>Gidilen yönde bilinen ilk engelin uzaklığı, yoksa 9.</summary>
        float OnAcik()
        {
            float a = _k.YawDerece * Mathf.Deg2Rad; var on = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); var yan = new Vector2(on.y, -on.x);
            for (float u = 0.35f; u < 1.2f; u += 0.08f)
            {
                int dolu = 0;
                for (int i = -1; i <= 1; i++) if (Zemin(_k.Konum + on * u + yan * (i * 0.10f)) < 0) dolu++;
                if (dolu >= 2) return u;
            }
            return 9f;
        }

        public void Guncelle(float dt, Girdi g)
        {
            _k.Guncelle(dt); _bekci.Guncelle(_k, dt); _surus.Izle(dt);
            _onKapali = _k.OnKapali ? _onKapali + dt : 0f;
            Duraklama = Bitti ? null : !_k.Hazir ? "Robot bağlantısı zayıf" : _bekci.Yazi(_k) ?? (_onKapali > Ayarlar.OnKapaliSure ? "Önün kapalı, yana dön" : null);
            bool onceki = NitroAcik; NitroAcik = false; Suruyor = false;
            if (_k.Hazir && _bekci.Kor && g.Gaz && !Bitti) { _surus.Sifirla(); ElleSurus.Sur(_k, g.Cubuk, _tablo); return; }
            if (!_k.Hazir || !_k.KonumVar || _bekci.Durdu || !g.Gaz || Bitti) { if (!_k.Hazir || !_k.KonumVar || _bekci.Durdu) _surus.Sifirla(); else _surus.Birak(); _k.Durdur(); Depo = Mathf.Min(1f, Depo + Ayarlar.SerbestDolma * dt); return; }
            Suruyor = true;
            float acik = OnAcik();
            NitroAcik = g.Nitro && acik > 1.1f && (onceki ? Depo > 0f : Depo >= Ayarlar.NitroEnAz);
            Depo = NitroAcik ? Mathf.Max(0f, Depo - Ayarlar.NitroTuketim * dt) : Mathf.Min(1f, Depo + Ayarlar.SerbestDolma * dt);
            if (NitroAcik && !onceki) NitroBasladi?.Invoke();
            float hiz = NitroAcik ? Ayarlar.SerbestNitro : Mathf.Lerp(Ayarlar.HizYavas, Ayarlar.SerbestHiz, Mathf.InverseLerp(0.55f, 0.95f, acik));
            _surus.Sur(g.Cubuk, dt, hiz, Ayarlar.KesifDarHiz);
        }
    }
}
