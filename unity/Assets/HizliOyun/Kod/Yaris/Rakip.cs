using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistte yarışan herkes: yeri (S, D) ile bilinir.</summary>
    public class Yarisci
    {
        public string Ad;
        public float S, D;
        public float BitisSuresi = -1f;      // yarış saati, bitirmediyse −1
        public bool Bitirdi => BitisSuresi >= 0f;
    }

    /// <summary>Yapay rakip: oyuncuyla aynı hız sınırına ve gerçek robotun o anki verimine uyar.</summary>
    public sealed class Rakip : Yarisci
    {
        readonly float _kisilik, _faz;
        float _hedefD, _itme;
        public float Hiz { get; private set; }

        public Rakip(string ad, float kisilik, float faz, float s, float d)
        {
            Ad = ad; _kisilik = kisilik; _faz = faz; S = s; D = _hedefD = d;
        }

        public void It(float d) => _itme = d;

        public void Guncelle(YarisOyunu y, float dt)
        {
            float fark = S - y.Oyuncu.S, uzak = Mathf.Clamp01((Mathf.Abs(fark) - Ayarlar.DengeUzak) / Ayarlar.DengeGecis);
            float denge = y.Toplam - S < Ayarlar.DengeSonYol ? 1f : 1f - Mathf.Sign(fark) * uzak * Ayarlar.DengeCarpan;
            // robot takılıp geride kalan oyuncudan kopup gitmez, hep yetişilecek uzaklıkta bekler (25 Ara kaydında rakipler 5-19 sn öndeydi)
            denge -= Mathf.Clamp((fark - Ayarlar.DengeUzak - Ayarlar.DengeGecis) * Ayarlar.DengeBekle, 0f, 0.5f);
            float carpan = Ad == "Turbo" ? Ayarlar.TurboCarpan : Ad == "Fıstık" ? Ayarlar.FistikCarpan : _kisilik;
            float sinir = y.Pist.Duz != null && y.Pist.Duz.Parca(S) % 2 == 1 ? Ayarlar.DuzUcRakip : y.Pist.HizSiniri(S, Ayarlar.HizNormal);
            Hiz = sinir * y.Verim * carpan * denge * (1f + 0.05f * Mathf.Sin(y.Saat * 0.37f + _faz));
            S += Hiz * dt;

            _hedefD = 0.15f * Mathf.Sin(y.Saat * 0.45f + _faz * 2f);
            if (y.Pist.Duz != null) _hedefD = 0.10f + _hedefD * 0.45f;      // düz pistte sağdan gider, karşıdan gelenle iç içe geçmez
            foreach (var e in y.Engeller)
            {
                float ileri = Mathf.Repeat(e.s - S, y.Pist.Boy);
                if (ileri < 0.6f && Mathf.Abs(e.d - _hedefD) < 0.15f) _hedefD = e.d > 0.01f ? e.d - 0.2f : e.d < -0.01f ? e.d + 0.2f : _hedefD >= 0f ? 0.17f : -0.17f;
            }
            // önündeki ya da yanındaki arabayla üst üste binmez
            Ac(y.Oyuncu);
            foreach (var r in y.Rakipler) { if (r == this) break; Ac(r); }
            _itme = Mathf.MoveTowards(_itme, 0f, 0.12f * dt);
            D = Mathf.MoveTowards(D, Mathf.Clamp(_hedefD + _itme, -0.2f, 0.2f), 0.22f * dt);
        }

        void Ac(Yarisci o)
        {
            float f = o.S - S;
            if (f > -0.2f && f < 0.35f && Mathf.Abs(o.D - _hedefD) < 0.16f)
            {
                float yan = D >= o.D ? 1f : -1f;
                if (Mathf.Abs(o.D + yan * 0.16f) > 0.2f) yan = -yan;
                _hedefD = o.D + yan * 0.16f;
            }
        }
    }
}
