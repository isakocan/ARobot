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
        readonly float _serit;
        float _hedefD;
        public float Hiz { get; private set; }
        /// <summary>Top yedi ya da engele çarptı: kalan süre boyunca döner ve durur.</summary>
        public float Takla;
        int _engelNo = -1; bool _dalgin; readonly System.Random _sans;

        public Rakip(string ad, float kisilik, float faz, float s, float d)
        {
            Ad = ad; _kisilik = kisilik; _faz = faz; S = s; D = _hedefD = d; _serit = Mathf.Sign(d); _sans = new System.Random(System.Environment.TickCount ^ ad.GetHashCode());
        }

        public void Guncelle(YarisOyunu y, float dt)
        {
            if (Takla > 0f) { Takla = Mathf.Max(0f, Takla - dt); Hiz = 0f; return; }
            float fark = S - y.Oyuncu.S, uzak = Mathf.Clamp01((Mathf.Abs(fark) - Ayarlar.DengeUzak) / Ayarlar.DengeGecis);
            float denge = y.Toplam - S < Ayarlar.DengeSonYol ? 1f : 1f - Mathf.Sign(fark) * uzak * Ayarlar.DengeCarpan;
            // robot takılıp geride kalan oyuncudan kopup gitmez, hep yetişilecek uzaklıkta bekler (25 Ara kaydında rakipler 5-19 sn öndeydi)
            denge -= Mathf.Clamp((fark - Ayarlar.DengeUzak - Ayarlar.DengeGecis) * Ayarlar.DengeBekle, 0f, 0.5f);
            float carpan = Ad == "Turbo" ? Ayarlar.TurboCarpan : Ad == "Fıstık" ? Ayarlar.FistikCarpan : _kisilik;
            float sinir = y.Pist.Duz != null && y.Pist.Duz.Parca(S) % 2 == 1 ? Ayarlar.DuzUcRakip : y.Pist.HizSiniri(S, Ayarlar.HizNormal);
            Hiz = sinir * y.Verim * carpan * denge * (1f + 0.05f * Mathf.Sin(y.Saat * 0.37f + _faz));
            S += Hiz * dt;

            // herkes kendi çizgisinde gider, kimse kimseyi itmez ve kimse kaçmaz: üst üste gelen araba saydamlaşıp içinden geçer (kullanıcı, 26 Ara)
            float salin = 0.06f * Mathf.Sin(y.Saat * 0.45f);
            _hedefD = y.Pist.Duz != null ? 0.10f + _serit * 0.05f : _serit * 0.09f + salin;      // düz pistte sağdan gider, karşıdan gelenle iç içe geçmez
            for (int i = 0; i < y.Engeller.Length; i++)
            {
                float ileri = Mathf.Repeat(y.Engeller[i].s - S, y.Pist.Boy), ed = y.EngelD(i);
                if (ileri > 0.6f) { if (_engelNo == i) _engelNo = -1; continue; }
                if (_engelNo != i) { _engelNo = i; _dalgin = _sans.NextDouble() < Ayarlar.RakipDalgin; }      // rakip de insan gibi arada engele dalar
                if (_dalgin) { _hedefD = ed; if (ileri < 0.07f && Mathf.Abs(ed - D) < 0.10f) { _dalgin = false; Takla = Ayarlar.EngelSure; y.RakipKaydi(i); return; } }
                else if (Mathf.Abs(ed - _hedefD) < 0.15f) _hedefD = ed > 0.01f ? ed - 0.2f : ed < -0.01f ? ed + 0.2f : _hedefD >= 0f ? 0.17f : -0.17f;
            }
            D = Mathf.MoveTowards(D, Mathf.Clamp(_hedefD, -0.17f, 0.17f), 0.22f * dt);
        }
    }
}
