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

    /// <summary>Aynı Wi-Fi'daki başka bir cihazdan canlı yarışan oyuncu. Gelen paketler burada yumuşatılır.</summary>
    public sealed class AgYarisci : Yarisci
    {
        public int Id;
        public bool GercekRobot, Nitro, Yildiz, Koptu;
        public float Hiz, Takla, UcusT = -1f;
        float _hS, _hD, _hHiz, _sonPaket;
        bool _ilk = true;

        public AgYarisci(int id, string ad, bool gercekRobot, float s, float d)
        {
            Id = id; Ad = ad; GercekRobot = gercekRobot; S = _hS = s; D = _hD = d;
        }

        public void PaketAl(float s, float d, float hiz, bool nitro, bool yildiz, float takla, float ucusT, float zaman)
        {
            if (_ilk || Mathf.Abs(s - S) > 1.5f) { S = s; D = d; _ilk = false; }
            _hS = s; _hD = d; _hHiz = hiz; Nitro = nitro; Yildiz = yildiz; Takla = takla; UcusT = ucusT; _sonPaket = zaman; Koptu = false;
        }

        public void Yumusat(float dt, float zaman)
        {
            if (_sonPaket > 0f) Koptu = zaman - _sonPaket > 6f;
            float a = 1f - Mathf.Exp(-dt / 0.08f);
            Hiz = Mathf.Lerp(Hiz, Koptu ? 0f : _hHiz, a);
            if (Mathf.Abs(_hS - S) > 1.5f) S = _hS;
            else S = Mathf.Lerp(S + Hiz * dt, _hS, a);
            D = Mathf.Lerp(D, _hD, a);
            if (Takla > 0f) Takla = Mathf.Max(0f, Takla - dt);
        }
    }

    /// <summary>Yapay rakip. Halka pistte ikisi birlikte <see cref="YarisOyunu"/>.Duello ile yürür. Düz pistte kendi temposuyla gider: oyuncuyla aynı hız sınırına ve gerçek robotun o anki verimine uyar.</summary>
    public sealed class Rakip : Yarisci
    {
        readonly float _kisilik, _faz;
        readonly float _serit;
        float _hedefD;
        public float Hiz { get; internal set; }
        /// <summary>Engele çarptı: kalan süre boyunca döner ve durur.</summary>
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
    public sealed partial class YarisOyunu
    {
        // Rakip hep yakında (kullanıcı kayıtlarında rakipler 5-19 sn öndeydi, yarış yalnız geçiyordu). Kural 15 gerçek yarışta sınandı: düzgün süren çoğunlukla birinci biter, hiç nitro basmayan geçilir.
        static readonly float[] Onde = { 0.85f, 1.45f }, Arka = { -0.45f, -0.70f }, SonOn = { 0.35f, 0.15f }, SonHiz = { 0.88f, 0.84f };
        readonly float[] _rSay = new float[2], _rBek = new float[2], _rSoguk = new float[2]; readonly bool[] _rGeride = new bool[2];
        int _oySerit; float _vp, _vn = 0.28f;

        /// <summary>İki rakip oyuncunun birkaç araba önünde gider, nitroyla geçilir, bir süre arkadan gelir, sonra yine zorlar. Son dört metrede ikisi de kendi hızına kalır.</summary>
        void Duello(float dt)
        {
            float s = Oyuncu.S, kalan = Toplam - s, od = Oyuncu.D; const float Y = 0.19f;
            _vp += (Mathf.Clamp(OyuncuHizi, 0f, 0.6f) - _vp) * (1f - Mathf.Exp(-dt / 0.7f));
            if (!NitroAcik && _vp > 0.08f) _vn += (_vp - _vn) * (1f - Mathf.Exp(-dt / 1.2f));
            // yol üç şerit: oyuncunun olmadığı ikisi rakiplerin, kimse kimsenin içinden geçmez
            int o = _oySerit = od < -0.11f ? -1 : od > 0.11f ? 1 : Mathf.Abs(od) < 0.07f ? 0 : _oySerit;
            float b1 = (o == -1 ? 0 : -1) * Y, b2 = (o == 1 ? 0 : 1) * Y, d0 = Rakipler[0].D, d1 = Rakipler[1].D;
            bool duz = Mathf.Abs(d0 - b1) + Mathf.Abs(d1 - b2) <= Mathf.Abs(d0 - b2) + Mathf.Abs(d1 - b1) + 0.02f;
            for (int k = 0; k < 2; k++)
            {
                var r = Rakipler[k]; float f = r.S - s, hd = duz == (k == 0) ? b1 : b2;
                for (int i = 0; i < Engeller.Length; i++)
                {
                    float ed = EngelD(i); if (Mathf.Repeat(Engeller[i].s - r.S, Pist.Boy) > 0.6f || Mathf.Abs(ed - hd) > 0.15f) continue;
                    hd = ed > 0.01f ? ed - 0.2f : ed < -0.01f ? ed + 0.2f : hd >= 0f ? 0.17f : -0.17f;
                }
                r.D = Mathf.MoveTowards(r.D, hd, dt * (Mathf.Abs(f) < 0.6f ? 0.5f : 0.25f));
                if (r.Bitirdi && r.S > Toplam + 0.8f || Durum == YarisDurumu.Bitti && f < 0.2f) { r.Hiz = 0f; continue; }      // bitişte oyuncunun içine girmez
                float w; _rSoguk[k] -= dt;
                if (kalan > 4f)
                {
                    float hed;
                    if (!_rGeride[k])
                    {
                        hed = kalan < 8f ? SonOn[k] : Onde[k];
                        if (NitroAcik && f < 0.95f && _rSoguk[k] <= 0f && kalan > 8f) { _rGeride[k] = true; _rSay[k] = 0f; _rBek[k] = 2f + 2f * (float)_sans.NextDouble(); }
                    }
                    else
                    {
                        hed = Arka[k]; if (!NitroAcik) _rSay[k] += dt;
                        if (_rSay[k] > _rBek[k] + 3f * k || kalan < 8f) { _rGeride[k] = false; _rSoguk[k] = 9f; }
                    }
                    w = Mathf.Clamp(_vp + 0.55f * (hed - f), f > 0.5f ? 0f : 0.05f, hed > f + 0.25f ? 0.62f : 0.5f);
                }
                else w = _vn * SonHiz[k] * (_vp > 0.08f ? 1f : 0.2f);
                r.Hiz += Mathf.Clamp(w - r.Hiz, -0.3f * dt, 0.3f * dt); r.S += r.Hiz * dt;
            }
        }
    }
}
