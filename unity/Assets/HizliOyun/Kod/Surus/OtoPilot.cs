using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotu pistte tutar. Her yeni pozda bir kez çağrılır, teker hızlarını verir.
    /// Robotu kendisi başlatmaz: çağıran yalnız GAZ basılıyken uygular.</summary>
    public sealed class OtoPilot
    {
        public readonly Pist Pist;
        public readonly DonusTablosu Tablo;
        int _i, _toplam;
        float _kayip;

        public OtoPilot(Pist pist, DonusTablosu tablo) { Pist = pist; Tablo = tablo; }

        /// <summary>Başlangıçtan beri gidilen yol, metre.</summary>
        public float S { get; private set; }
        public float Yan { get; private set; }
        public float Sol { get; private set; }
        public float Sag { get; private set; }
        public bool YerindeDonuyor { get; private set; }

        /// <summary>Robotun bulunduğu yeri ilk turda sayar, çizginin hemen gerisi eksi olur.</summary>
        public void Basla(Vector2 konum)
        {
            _i = Pist.EnYakin(konum);
            _toplam = _i <= Pist.N / 2 ? _i : _i - Pist.N;
            _kayip = 0f; Sol = Sag = 0f;
            YerYaz(konum);
        }

        void YerYaz(Vector2 konum)
        {
            var f = konum - Pist.Orta[_i];
            S = _toplam * Pist.Adim + Mathf.Clamp(Vector2.Dot(f, Pist.Teget[_i]), -Pist.Adim, Pist.Adim);
            Yan = Vector2.Dot(f, Pist.Normal[_i]);
        }

        /// <param name="serit">robotun tutacağı yan konum, metre, sağa artı</param>
        /// <param name="dt">önceki pozdan bu yana geçen süre</param>
        public void Guncelle(Vector2 konum, float yawDerece, float hiz, float serit, float dt)
        {
            int n = Pist.N, yeni = _i; float e = float.MaxValue;
            for (int k = -4; k < 13; k++)
            {
                int j = Pist.Sar(_i + k); float m = (Pist.Orta[j] - konum).sqrMagnitude;
                if (m < e) { e = m; yeni = j; }
            }
            _kayip = e > Ayarlar.KayipYan * Ayarlar.KayipYan ? _kayip + dt : 0f;
            if (_kayip > Ayarlar.KayipSure) { yeni = Pist.EnYakin(konum); _kayip = 0f; }
            _toplam += Pist.Sar(yeni - _i + n / 2) - n / 2;      // en kısa yönden fark, tur sayısı bozulmaz
            _i = yeni;
            YerYaz(konum);

            float ileri = Ayarlar.IleriTaban + Ayarlar.IleriHiz * hiz;
            int h = Pist.Sar(_i + (int)(ileri / Ayarlar.PistAdim));
            var hedef = Pist.Orta[h] + Pist.Normal[h] * serit - konum;
            float a = Mathf.DeltaAngle(yawDerece, Mathf.Atan2(hedef.x, hedef.y) * Mathf.Rad2Deg);
            float v = Pist.VirajHizi(Pist.EnDar(_i, Ayarlar.VirajBakis), hiz), w;
            YerindeDonuyor = Mathf.Abs(a) > Ayarlar.YerindeAci;
            if (YerindeDonuyor) { v = 0f; w = Mathf.Sign(a) * Ayarlar.YerindeDonus; }
            else w = Mathf.Clamp(2f * Mathf.Max(v, Ayarlar.DonusEnAzHiz) * Mathf.Sin(a * Mathf.Deg2Rad) / ileri, -Ayarlar.DonusEnCok, Ayarlar.DonusEnCok);
            float d = Tablo.Fark(w), sol = v + d * 0.5f, sag = v - d * 0.5f, f = Mathf.Max(0f, Mathf.Max(sol, sag) - Ayarlar.TekerEnCok);
            Sol = sol - f; Sag = sag - f;
        }
    }
}
