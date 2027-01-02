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
        /// <summary>Düz pistte gidiş +1, dönüş −1. Halka pistte hep +1.</summary>
        public int Yonu { get; private set; } = 1;
        /// <summary>Düz pistin ucunda yerinde dönüş sürüyor.</summary>
        public bool UcDonusu { get; private set; }
        /// <summary>Uçtaki dönüşün ne kadarı bitti, 0..1.</summary>
        public float UcOran { get; private set; }
        /// <summary>Derinlik freni açık. Düz pistin ucunda duvara dayanmadan dönmek için.</summary>
        public bool OnKapali;
        int _tur;
        float _x, _donS0, _donS1;

        /// <summary>Robotun bulunduğu yeri ilk turda sayar, çizginin hemen gerisi eksi olur.</summary>
        public void Basla(Vector2 konum, float yawDerece)
        {
            if (Pist.Duz != null) { DuzBasla(konum, yawDerece); return; }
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
            if (Pist.Duz != null) { DuzSur(konum, yawDerece, hiz, serit); return; }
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

            // Çizgiden uzaksa daha ileriye bakar: dik dönüp çizgiyi kesmek yerine yatık açıyla yumuşakça katılır
            float ileri = Ayarlar.IleriTaban + Ayarlar.IleriHiz * hiz + Mathf.Clamp((Mathf.Abs(Yan - serit) - 0.08f) * 1.4f, 0f, 0.55f);
            int h = Pist.Sar(_i + (int)(ileri / Ayarlar.PistAdim));
            var hedef = Pist.Orta[h] + Pist.Normal[h] * serit - konum;
            float a = Mathf.DeltaAngle(yawDerece, Mathf.Atan2(hedef.x, hedef.y) * Mathf.Rad2Deg);
            float v = Pist.VirajHizi(Pist.EnDar(_i, Ayarlar.VirajBakis), hiz), w;
            YerindeDonuyor = Mathf.Abs(a) > (YerindeDonuyor ? Ayarlar.YerindeBirak : Ayarlar.YerindeAci);
            if (YerindeDonuyor) { v = 0f; w = Yerinde(a); }
            else w = Mathf.Clamp(2f * Mathf.Max(v, Ayarlar.DonusEnAzHiz) * Mathf.Sin(a * Mathf.Deg2Rad) / ileri, -Ayarlar.DonusEnCok, Ayarlar.DonusEnCok);
            Ver(v, w);
        }

        /// <summary>Yerinde dönüş hedefe yaklaştıkça yavaşlar, görüntü gecikmesi yüzünden aşıp geri dönmez.</summary>
        static float Yerinde(float a) => Mathf.Sign(a) * Mathf.Clamp(Mathf.Abs(a) * Mathf.Deg2Rad * 1.3f, 0.55f, Ayarlar.YerindeDonus);

        /// <summary>Son istenen dönüş, rad/sn (sağa artı).</summary>
        public float Donus { get; private set; }

        void Ver(float v, float w)
        {
            Donus = w;
            float d = Tablo.Fark(w), sol = v + d * 0.5f, sag = v - d * 0.5f, f = Mathf.Max(0f, Mathf.Max(sol, sag) - Ayarlar.TekerEnCok);
            Sol = sol - f; Sag = sag - f;
        }

        // ================================================================ düz pist
        static float Aci(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;

        void DuzBasla(Vector2 konum, float yawDerece)
        {
            var p = Pist.Duz; Sol = Sag = 0f; UcDonusu = YerindeDonuyor = false;
            _x = p.EnYakin(konum, 0f, 999f);
            Yonu = Mathf.Abs(Mathf.DeltaAngle(yawDerece, Aci(p.Yon(_x)))) <= 90f ? 1 : -1;
            _tur = Yonu > 0 ? 0 : -1;      // geri bakıyorsa önce A ucunda dönüp çizgiye gelecek
            DuzYer(konum);
        }

        void DuzYer(Vector2 konum)
        {
            var t = Pist.Duz.Yon(_x) * Yonu;
            Yan = Vector2.Dot(konum - Pist.Duz.Yer(_x), new Vector2(t.y, -t.x));
            S = _tur * Pist.Boy + Pist.Duz.ArabaS(_x, Yonu) - Ayarlar.ArabaIleri;
        }

        void DuzSur(Vector2 konum, float yawDerece, float hiz, float serit)
        {
            var p = Pist.Duz;
            if (UcDonusu)
            {
                float kalan = Mathf.Repeat(Aci(p.Yon(_x) * -Yonu) - yawDerece, 360f);      // hep sağa döner
                if (kalan > 270f) kalan -= 360f;
                UcOran = Mathf.Clamp01(1f - kalan / 180f);
                S = Mathf.Max(S, Mathf.Lerp(_donS0, _donS1, 1f - kalan / 180f));
                Yan = Mathf.MoveTowards(Yan, 0f, 0.02f);
                if (kalan > Ayarlar.DuzDonusBitis) { YerindeDonuyor = true; Ver(0f, Ayarlar.DuzUcDonus); return; }
                UcDonusu = false; Yonu = -Yonu; if (Yonu > 0) _tur++;
            }
            _x = p.EnYakin(konum, _x, 0.6f);
            DuzYer(konum);
            float uca = Yonu > 0 ? p.Uzun - _x : _x;
            if (uca < Ayarlar.DuzUcErken + 0.2f * hiz || (OnKapali && uca < Ayarlar.DuzUcFren))
            {
                UcDonusu = YerindeDonuyor = true; UcOran = 0f;
                _donS0 = S; _donS1 = (Yonu > 0 ? _tur : _tur + 1) * Pist.Boy + p.ArabaS(_x, -Yonu) - Ayarlar.ArabaIleri;
                Ver(0f, Ayarlar.DuzUcDonus);
                return;
            }
            if (uca < Ayarlar.DuzUcYavas) hiz = Mathf.Min(hiz, Ayarlar.DuzUcHiz);
            float ileri = Ayarlar.IleriTaban + Ayarlar.IleriHiz * hiz, x = _x + Yonu * ileri;
            var t = p.Yon(x) * Yonu;
            var hedef = p.Yer(x) + new Vector2(t.y, -t.x) * serit - konum;
            float a = Mathf.DeltaAngle(yawDerece, Aci(hedef)), v = Pist.VirajHizi(p.EnDar(_x, Yonu, Ayarlar.VirajBakis), hiz), w;
            YerindeDonuyor = Mathf.Abs(a) > (YerindeDonuyor ? Ayarlar.YerindeBirak : Ayarlar.YerindeAci);
            if (YerindeDonuyor) { v = 0f; w = Yerinde(a); }
            else w = Mathf.Clamp(2f * Mathf.Max(v, Ayarlar.DonusEnAzHiz) * Mathf.Sin(a * Mathf.Deg2Rad) / ileri, -Ayarlar.DonusEnCok, Ayarlar.DonusEnCok);
            Ver(v, w);
        }
    }
}
