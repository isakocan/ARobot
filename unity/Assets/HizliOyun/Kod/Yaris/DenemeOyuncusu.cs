using UnityEngine;

namespace HizliOyun
{
    /// <summary>Denemede insan yerine oynar. "gaz": yalnız GAZ. "orta": geç görür, arada yanılır. "iyi": altına gider, engelden kaçar, nitroyu düz yolda basar.</summary>
    public sealed class DenemeOyuncusu
    {
        public enum Tip { Gaz, Orta, Iyi }
        readonly Tip _tip;
        readonly System.Random _r = new System.Random(5);
        float _cubuk, _bekle;
        bool _nitro;

        public DenemeOyuncusu(Tip tip) { _tip = tip; }

        public Girdi Karar(YarisOyunu y, float dt)
        {
            var g = new Girdi { Gaz = y.Durum != YarisDurumu.GeriSayim || (_tip == Tip.Iyi && y.GeriSayi <= 1 && _bekle > 0.6f) };
            if (y.Durum == YarisDurumu.GeriSayim) { _bekle = y.GeriSayi <= 1 ? _bekle + dt : 0f; return g; }
            if (_tip == Tip.Gaz) return g;

            _bekle -= dt;
            if (_bekle <= 0f)
            {
                _bekle = _tip == Tip.Iyi ? 0.12f : 0.45f;
                _cubuk = (Hedef(y) - y.Serit) / 0.08f;
                if (_tip == Tip.Orta && _r.NextDouble() < 0.25) _cubuk = (float)_r.NextDouble() * 2f - 1f;
                int i = y.Pist.Sar(Mathf.FloorToInt(y.Oyuncu.S / y.Pist.Adim));
                bool duz = y.Pist.EnDar(i, 0.6f) > 0.6f;
                _nitro = _tip == Tip.Iyi ? (_nitro ? y.Depo > 0f && duz : duz && y.Depo > 0.45f) : y.Depo > 0.9f || (_nitro && y.Depo > 0f);
            }
            g.Cubuk = Mathf.Clamp(_cubuk, -1f, 1f);
            g.Nitro = _nitro;
            return g;
        }

        static float Hedef(YarisOyunu y)
        {
            float s = y.Oyuncu.S, en = 1.1f, hedef = 0f;
            int n = y.Pist.Sar(Mathf.FloorToInt(s / y.Pist.Adim));
            if (y.Pist.Yaricap[n] < Ayarlar.KivilcimYaricap) hedef = y.Pist.Yon[n] * 0.6f * Ayarlar.SeritEnCok;     // boş virajda içe yat
            for (int i = 0; i < y.Altinlar.Length; i++)
            {
                float f = Mathf.Repeat(y.Altinlar[i].s - s, y.Pist.Boy);
                if (f < en && y.AltinVar(i)) { en = f; hedef = y.Altinlar[i].d; }
            }
            foreach (var (u, d) in y.Seritler)
            {
                float f = Mathf.Repeat(u - s, y.Pist.Boy);
                if (f < 0.8f && f < en) { en = f; hedef = d; }
            }
            if (y.HalkaKapilar != null)
                foreach (var (u, d) in y.HalkaKapilar)
                {
                    float f = Mathf.Repeat(u - s, y.Pist.Boy);
                    if (f < 0.9f && f < en) { en = f; hedef = d; }
                }
            for (int i = 0; i < y.Engeller.Length; i++)
            {
                float u = y.Engeller[i].s, d = y.EngelD(i);
                float f = Mathf.Repeat(u - s + 0.1f, y.Pist.Boy);
                if (f < 0.95f && Mathf.Abs(d - hedef) < 0.15f) hedef = d > 0.01f ? -0.03f : d < -0.01f ? 0.03f : hedef >= 0f ? 0.16f : -0.16f;
            }
            return hedef;
        }
    }
}
