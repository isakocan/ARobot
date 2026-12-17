using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum AvDurumu { Cikiyor, Var, Topta, Yakalandi, Gidiyor, Bitti }

    /// <summary>Pistte beliren bir yaratık. Yeri (S, D) ve yüksekliği ile bilinir.</summary>
    public sealed class Av
    {
        public AvTuru Tur;
        public AvDurumu Durum;
        public float S, D, Y, Yas, DurumYasi, Faz, Omur, HedefS, HedefD;
        public int Can, Kacis;
        public bool Iyi, Mukemmel;       // havadaki topun sonucu
        public float TopSure;
        /// <summary>Halkanın büyüklüğü: 1'den 0'a iner, başa döner.</summary>
        public float Halka => 1f - Mathf.Repeat(Faz, 1f);
    }

    public sealed class AvTuru
    {
        public string Model, Ad; public int Para, Agirlik, Can = 1; public bool Ucar;
        static AvTuru T(string m, string ad, int para, int agirlik, int can = 1, bool ucar = false) => new AvTuru { Model = m, Ad = ad, Para = para, Agirlik = agirlik, Can = can, Ucar = ucar };
        public static readonly AvTuru[] Hepsi =
        {
            T("Cactus", "Kaktüs", 20, 5), T("Crab", "Yengeç", 20, 5), T("Alien", "Uzaylı", 20, 5), T("GreenDemon", "Yeşil Cin", 20, 5), T("Yeti", "Yeti", 20, 5),
            T("Mushroom", "Mantar", 20, 3), T("Pig", "Domuzcuk", 20, 3), T("Chicken", "Tavuk", 20, 3), T("Bee", "Arı", 35, 3, 1, true),
            T("Alien_Tall", "Uzun Uzaylı", 40, 2, 2), T("Cyclops", "Tekgöz", 40, 2, 2), T("Demon", "Kızıl Cin", 40, 2, 2),
        };
        public static readonly AvTuru Ejder = T("YellowDragon", "Altın Ejder", 150, 0, 1, true);
    }

    /// <summary>
    /// Yakalama oyununun kuralları. Robot pistte yavaşça gezer, yalnız GAZ basılıyken. Ekran bilmez.
    /// Isınma turu da budur: yaratık ve süre yoktur, bir turda biter.
    /// </summary>
    public sealed class YakalaOyunu
    {
        public readonly Pist Pist;
        public readonly OtoPilot Oto;
        public readonly bool Isinma;
        public readonly List<Av> Avlar = new List<Av>();
        public readonly List<AvTuru> Yakalananlar = new List<AvTuru>();
        readonly ISurusKaynagi _k;
        readonly System.Random _r = new System.Random();
        /// <summary>Uçan yaratık için: orası açık mı (derinlik). Boşsa hep açık.</summary>
        public Func<Vector2, bool> Acik;

        int _pozNo = -1, _tik = 4;
        float _geri = Ayarlar.GeriSayim, _ara, _atisAra, _onKapali, _zaman, _sonPoz, _basS;
        bool _ejder, _ilk = true;

        public float Kalan { get; private set; } = Ayarlar.YakalaSure;
        public bool Basladi { get; private set; }
        public bool Bitti { get; private set; }
        public int Para { get; private set; }
        public int Seri { get; private set; }
        public float SeriKat => 1f + 0.5f * Mathf.Min(Seri, 4);
        public int GeriSayi => Mathf.CeilToInt(_geri);
        public bool Cilgin => Basladi && Kalan < Ayarlar.CilginSure;
        public string Duraklama { get; private set; }
        public float TurOrani => Mathf.Clamp01((Oto.S - _basS) / Pist.Boy);
        /// <summary>olay, yaratık (yoksa null), kazanılan para ya da sayı</summary>
        public event Action<Olay, Av, int> Oldu;

        public YakalaOyunu(Pist pist, ISurusKaynagi k, DonusTablosu t, bool isinma = false)
        {
            Pist = pist; _k = k; Isinma = isinma;
            Oto = new OtoPilot(pist, t);
            Oto.Basla(k.Konum); _basS = Oto.S;
            if (isinma) { Basladi = true; _geri = 0f; }
        }

        public void Guncelle(float dt, bool gaz)
        {
            _zaman += dt;
            _k.Guncelle(dt);
            _onKapali = _k.OnKapali && !Oto.YerindeDonuyor ? _onKapali + dt : 0f;
            Duraklama = !_k.Hazir ? "Robot bağlantısı zayıf" : !_k.KonumVar ? "İşaret aranıyor" : _onKapali > Ayarlar.OnKapaliSure ? "Önün kapalı" : null;
            if (_k.PozNo != _pozNo && _k.KonumVar)
            {
                _pozNo = _k.PozNo;
                if (_ilk) { _ilk = false; Oto.Basla(_k.Konum); _basS = Oto.S; }
                Oto.Guncelle(_k.Konum, _k.YawDerece, _k.KonumYasi > Ayarlar.ZayifPozYasi ? Ayarlar.ZayifPozHiz : Ayarlar.HizYavas, 0f, _zaman - _sonPoz);
                _sonPoz = _zaman;
            }
            bool isler = Duraklama == null && !Bitti;
            if (!isler || !gaz || !Basladi) _k.Durdur();
            else
            {
                float sol = Oto.Sol, sag = Oto.Sag;
                if (_k.OnKapali) { float o = Mathf.Max(0f, (sol + sag) * 0.5f); sol -= o; sag -= o; }
                _k.Teker(sol, sag);
            }
            if (!isler) return;
            if (Isinma) { if (Oto.S - _basS >= Pist.Boy) Bitti = true; return; }
            if (!Basladi)
            {
                if (GeriSayi < _tik) { _tik = GeriSayi; Oldu?.Invoke(Olay.Tik, null, _tik); }
                if ((_geri -= dt) <= 0f) { Basladi = true; Oldu?.Invoke(Olay.Basla, null, 0); }
                return;
            }
            bool once = Cilgin;
            Kalan -= dt; _atisAra -= dt;
            if (!once && Cilgin) Oldu?.Invoke(Olay.SonTur, null, 0);
            Dogur(dt);
            foreach (var a in Avlar) Yasat(a, dt);
            Avlar.RemoveAll(a => a.Durum == AvDurumu.Bitti);
            if (Kalan <= 0f) { Kalan = 0f; Bitti = true; _k.Durdur(); Oldu?.Invoke(Olay.Bitis, null, Para); }
        }

        float R(float a, float b) => Mathf.Lerp(a, b, (float)_r.NextDouble());

        void Dogur(float dt)
        {
            _ara -= dt;
            if (!_ejder && Kalan < Ayarlar.YakalaSure - 45f) { _ejder = true; Ekle(AvTuru.Ejder, Ayarlar.EjderOmur); return; }
            int var = 0;
            foreach (var a in Avlar) if (a.Durum <= AvDurumu.Var) var++;
            if (_ara > 0f || var >= (Cilgin ? 6 : 4)) return;
            _ara = Cilgin ? 0.4f : var < 2 ? 0.35f : 0.8f;
            int top = 0; foreach (var t in AvTuru.Hepsi) top += t.Agirlik;
            int z = _r.Next(top);
            foreach (var t in AvTuru.Hepsi) if ((z -= t.Agirlik) < 0) { Ekle(t, Ayarlar.AvOmur); return; }
        }

        void Ekle(AvTuru t, float omur)
        {
            for (int dene = 0; dene < 12; dene++)
            {
                float s = Oto.S + R(0.8f, t.Ucar ? 1.8f : 2.4f), d = R(-1f, 1f) * (t.Ucar ? Ayarlar.UcanYan : Ayarlar.YuruyenYan);
                if (dene < 11)
                {
                    bool bos = true;
                    foreach (var a in Avlar) bos &= Mathf.Abs(a.S - s) > 0.32f || Mathf.Abs(a.D - d) > 0.32f;
                    if (!bos || (Acik != null && !Acik(Pist.Yer(s, d)))) continue;
                }
                else if (t.Ucar) d = Mathf.Clamp(d, -0.24f, 0.24f);
                var av = new Av { Tur = t, S = s, D = d, HedefS = s, HedefD = d, Y = t.Ucar ? R(0.25f, 0.45f) : 0f, Omur = omur, Can = t.Can, Faz = (float)_r.NextDouble() * 0.3f };
                Avlar.Add(av);
                Oldu?.Invoke(Olay.YaratikCikti, av, 0);
                return;
            }
        }

        static void Gec(Av a, AvDurumu d) { a.Durum = d; a.DurumYasi = 0f; }

        void Yasat(Av a, float dt)
        {
            a.Yas += dt; a.DurumYasi += dt;
            a.S = Mathf.MoveTowards(a.S, a.HedefS, dt * 1.8f); a.D = Mathf.MoveTowards(a.D, a.HedefD, dt * 0.35f);
            float yan = a.Tur.Ucar ? Ayarlar.UcanYan : Ayarlar.YuruyenYan;
            switch (a.Durum)
            {
                case AvDurumu.Cikiyor: if (a.DurumYasi > 0.35f) Gec(a, AvDurumu.Var); break;
                case AvDurumu.Var:
                    a.Faz += dt / Ayarlar.HalkaSure;
                    if (a.S == a.HedefS && _r.NextDouble() < dt * 0.25) a.HedefD = Mathf.Clamp(a.D + R(-0.12f, 0.12f), -yan, yan);
                    if (a.S == a.HedefS && a.S - Oto.S < 0.45f)
                    {
                        if (++a.Kacis >= 3) { Gec(a, AvDurumu.Gidiyor); Oldu?.Invoke(Olay.Kacti, a, 0); }
                        else { a.HedefS = a.S + 0.9f; a.HedefD = Mathf.Clamp(a.D, -Ayarlar.YuruyenYan, Ayarlar.YuruyenYan); }
                    }
                    else if (a.Yas > a.Omur) Gec(a, AvDurumu.Gidiyor);
                    break;
                case AvDurumu.Topta:
                    if (a.DurumYasi < a.TopSure) break;
                    if (!a.Iyi) { Seri = 0; a.HedefS = a.S + 0.6f; a.Faz = 0f; Gec(a, AvDurumu.Var); Oldu?.Invoke(Olay.Kacti, a, 0); }
                    else if (--a.Can > 0) { a.Faz = 0f; Gec(a, AvDurumu.Var); Oldu?.Invoke(Olay.Carpisma, a, a.Can); }
                    else
                    {
                        int p = Mathf.RoundToInt(a.Tur.Para * (a.Mukemmel ? 2f : 1f) * SeriKat);
                        Para += p; Seri++; Yakalananlar.Add(a.Tur);
                        Gec(a, AvDurumu.Yakalandi);
                        Oldu?.Invoke(a.Mukemmel ? Olay.Mukemmel : Olay.Yakalandi, a, p);
                    }
                    break;
                case AvDurumu.Yakalandi: if (a.DurumYasi > 0.7f) Gec(a, AvDurumu.Bitti); break;
                case AvDurumu.Gidiyor: if (a.DurumYasi > 0.3f) Gec(a, AvDurumu.Bitti); break;
            }
        }

        /// <summary>Yaratığa top atar. Sonuç dokunulan andaki halkaya göredir.</summary>
        public bool At(Av a, float uzaklik)
        {
            if (!Basladi || Bitti || Duraklama != null || _atisAra > 0f || a.Durum > AvDurumu.Var) return false;
            _atisAra = Ayarlar.AtisAra;
            float h = a.Halka;
            a.Mukemmel = h < 0.50f; a.Iyi = h < 0.75f;
            a.TopSure = Mathf.Lerp(0.35f, 0.6f, Mathf.InverseLerp(0.5f, 2.4f, uzaklik));
            Gec(a, AvDurumu.Topta);
            Oldu?.Invoke(Olay.Atis, a, 0);
            return true;
        }
    }
}
