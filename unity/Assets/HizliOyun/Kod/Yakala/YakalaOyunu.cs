using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum AvDurumu { Cikiyor, Var, Yakalandi, Gidiyor, Bitti }
    public enum AvKisilik { Uysal, Cevik, Kalkanli, Ejder }

    /// <summary>Pistin çevresinde yaşayan bir yaratık. Gerçek dünya konumu (x, z) ile tutulur.</summary>
    public sealed class Av
    {
        public int Id;
        public AvTuru Tur;
        public AvDurumu Durum;
        public Vector2 Yer, HedefYer;
        public float Y, Yas, DurumYasi, Omur, SersemSure, Faz;
        public bool Kalkanli, Mukemmel;
        /// <summary>Kaç isabet daha istiyor.</summary>
        public int Can = 1;
        /// <summary>Üstüne top geliyor (kalan bekleme), yana kaçıyor (kalan süre).</summary>
        public float TopGeliyor, Kacis;
        /// <summary>Daralan nişan halkası: 1 en büyük, 0 en küçük.</summary>
        public float Halka => 1f - Mathf.Repeat(Faz / Ayarlar.HalkaSure, 1f);
        /// <summary>Ejderin gidip gelme evresi, gövdesinin baktığı yön (derece), uçtuğu yayın ortası (robotun gidişine göre, derece) ve uzaklığı.</summary>
        public float EjderEvre, EjderYuz, EjderOrta, EjderUzak;
    }

    public sealed class AvTuru
    {
        public string Model, Ad;
        public int Para, Agirlik;
        public int Can;
        public bool Ucar;
        public AvKisilik Kisilik;

        static AvTuru T(string m, string ad, int para, int agirlik, int can, AvKisilik k, bool ucar = false) =>
            new AvTuru { Model = m, Ad = ad, Para = para, Agirlik = agirlik, Can = can, Kisilik = k, Ucar = ucar };

        public static readonly AvTuru[] Hepsi =
        {
            T("Cactus", "Kaktüs", 7, 5, 1, AvKisilik.Uysal),
            T("Mushroom", "Mantar", 7, 4, 1, AvKisilik.Uysal),
            T("Pig", "Domuzcuk", 7, 4, 1, AvKisilik.Uysal),
            T("Chicken", "Tavuk", 7, 4, 1, AvKisilik.Uysal),
            T("Crab", "Yengeç", 11, 4, 1, AvKisilik.Cevik),
            T("Alien", "Uzaylı", 11, 4, 1, AvKisilik.Cevik),
            T("GreenDemon", "Yeşil Cin", 11, 3, 1, AvKisilik.Cevik),
            T("Bee", "Arı", 11, 4, 1, AvKisilik.Cevik, true),
            T("Alien_Tall", "Uzun Uzaylı", 18, 2, 2, AvKisilik.Kalkanli),
            T("Cyclops", "Tekgöz", 18, 2, 2, AvKisilik.Kalkanli),
            T("Demon", "Kızıl Cin", 18, 2, 2, AvKisilik.Kalkanli),
            T("Yeti", "Yeti", 18, 2, 2, AvKisilik.Kalkanli),
        };
        public static readonly AvTuru Ejder = T("YellowDragon", "Altın Ejder", 45, 0, 2, AvKisilik.Ejder, true);
    }

    /// <summary>
    /// Safari: robot pistte kendisi gider (%70 hız), oyuncu sağda top atar, solda nitro basar. Nitro yalnız yaratık yakaladıkça dolar, basınca robot tam hıza çıkar
    /// (kullanıcı, 26 Ara gece: "otomatik sürülse biz sadece top atsak", "yakaladıkça nitro biriksin"). İşaret kaybolursa GAZ ve çubuk geri gelir, robot elle bir işarete çevrilir.
    /// Yaratıkların çoğu yol boyunca kenarda, kalanı her yanda çıkar. Oyuncu etrafına bakar, top baktığı yöne gider.
    /// Isınma turu (isinma=true) ekip için pistte tek tur atmaya devam eder.
    /// </summary>
    public sealed class YakalaOyunu
    {
        public readonly Pist Pist;
        public readonly OtoPilot Oto;
        public readonly bool Isinma;
        public readonly List<Av> Avlar = new List<Av>();
        public readonly List<AvTuru> Yakalananlar = new List<AvTuru>();

        readonly ISurusKaynagi _k;
        readonly IsaretBekcisi _bekci = new IsaretBekcisi();
        readonly System.Random _r = new System.Random();

        /// <summary>Derinlik kontrolü: verilen dünya (x, z) noktası açık mı?</summary>
        public Func<Vector2, bool> Acik;

        int _pozNo = -1, _tik = 4, _sonAvId = 1;
        public bool AgMisafir, GeriSayimBekle;
        public event Action GeriSayimAcildi;
        public void GeriSayimAc() { GeriSayimBekle = false; }

        public Av AgAvEkle(int id, int turIdx, Vector2 yer, float y, float omur)
        {
            var tur = turIdx < 0 ? AvTuru.Ejder : AvTuru.Hepsi[Mathf.Clamp(turIdx, 0, AvTuru.Hepsi.Length - 1)];
            var av = new Av { Id = id, Tur = tur, Yer = yer, HedefYer = yer, Y = y, Omur = omur, Can = tur.Can, Faz = (float)_r.NextDouble() * 6.28f };
            Avlar.Add(av);
            Oldu?.Invoke(Olay.YaratikCikti, av, turIdx < 0 ? 1 : 0);
            return av;
        }

        public void AgAvYakalandi(int id, bool benAldim, bool mukemmel)
        {
            var a = Avlar.Find(x => x.Id == id);
            if (a == null || a.Durum > AvDurumu.Var) return;
            a.TopGeliyor = 0f; a.Mukemmel |= mukemmel;
            if (benAldim)
            {
                float kat = (a.Mukemmel ? 1.20f : 1f) * SeriKat;
                int p = Mathf.RoundToInt(a.Tur.Para * kat);
                Depo = Mathf.Min(1f, Depo + Ayarlar.YakalaNitro);
                Para += p; Seri++; Yakalananlar.Add(a.Tur);
                Gec(a, AvDurumu.Yakalandi);
                Oldu?.Invoke(a.Mukemmel ? Olay.Mukemmel : Olay.Yakalandi, a, p);
            }
            else Gec(a, AvDurumu.Yakalandi);
        }

        public void AgAvSil(int id)
        {
            var a = Avlar.Find(x => x.Id == id);
            if (a != null && a.Durum <= AvDurumu.Var) Gec(a, AvDurumu.Gidiyor);
        }
        float _geri = Ayarlar.GeriSayim, _ara, _onKapali, _zaman, _sonPoz, _basS, _atisBekle, _bosSure, _ejderYon, _ejderBekle, _duraklaYas, _kalkisBekle;
        Vector2 _ejderOrta;
        bool _ejder, _ilk = true, _nitroBasili;
        int _yonu = 1;

        public float Kalan { get; private set; } = Ayarlar.YakalaSure;
        internal void DenemeBitir() { Kalan = 0.05f; }
        public bool Basladi { get; private set; }
        public bool Bitti { get; private set; }
        public int Para { get; private set; }
        public int Seri { get; private set; }
        public float SeriKat => 1f + 0.15f * Mathf.Min(Seri, 4);
        public int GeriSayi => Mathf.CeilToInt(_geri);
        public bool Cilgin => Basladi && Kalan < Ayarlar.CilginSure;
        public string Duraklama { get; private set; }
        public float TurOrani => Mathf.Clamp01((Oto.S - _basS) / Pist.Boy);
        public readonly SeritTutus Yan = new SeritTutus();
        public float Depo { get; private set; }
        public bool NitroAcik { get; private set; }
        /// <summary>Serbest oda sınırları (sanal robotta oda dışına doğmaması için).</summary>
        public Rect? OdaSiniri;
        /// <summary>Oyuncunun baktığı yön (dünya, derece): her kare uygulama yazar.</summary>
        public float BakisYaw;

        /// <summary>olay, yaratık (yoksa null), kazanılan para ya da sayı</summary>
        public event Action<Olay, Av, int> Oldu;

        public YakalaOyunu(Pist pist, ISurusKaynagi k, DonusTablosu t, bool isinma = false)
        {
            Pist = pist; _k = k; Isinma = isinma;
            Oto = new OtoPilot(pist, t);
            IlkYer();
            if (isinma) { Basladi = true; _geri = 0f; }
        }

        void IlkYer()
        {
            Oto.Basla(_k.Konum, _k.YawDerece); _basS = Oto.S; Yan.Sifirla(Oto.Yan); _yonu = Oto.Yonu;
            _ejderOrta = _k.Konum; _ejderYon = _k.YawDerece;
            Yanas = !Isinma && !Basladi && _k.KonumVar && !Yanasma.Yerinde(Pist, _k.Konum, _k.YawDerece) ? new Yanasma(Pist, _k, Oto.Tablo) : null;
        }

        /// <summary>Robot başlangıç çizgisine giriyor (GAZ basılıyken), yoksa null. Safari ancak girince kendiliğinden başlar.</summary>
        public Yanasma Yanas { get; private set; }

        void CizgiyeGir(bool isler, bool gaz, float cubuk, float dt)
        {
            Yanas.Izle(dt); _surdu = false;
            if (_k.Hazir && _bekci.Kor && gaz) { Yanas.Sifirla(); ElleSurus.Sur(_k, cubuk, Oto.Tablo); return; }
            if (!isler || !gaz || !_k.KonumVar) { Yanas.Birak(); _k.Durdur(); return; }
            Yanas.Sur(dt); if (!Yanas.Bitti) return;
            IlkYer(); Yanas = null; _geri = Ayarlar.GeriSayim; _tik = 4;
            GeriSayimAcildi?.Invoke();
        }

        /// <summary>İşaret uzun süredir görünmüyor: oyun ve süre durdu, robot elle bir işarete götürülür.</summary>
        public bool Kor => _k.Hazir && _bekci.Durdu;

        void PozAl()
        {
            if (_k.PozNo == _pozNo || !_k.KonumVar) return;
            _pozNo = _k.PozNo;
            if (_ilk) { _ilk = false; IlkYer(); }
            Oto.OnKapali = _k.OnKapali;
            float hiz = Isinma ? Ayarlar.HizYavas : NitroAcik ? Ayarlar.HizNitro : Ayarlar.HizNormal;
            Oto.Guncelle(_k.Konum, _k.YawDerece, _k.KonumYasi > Ayarlar.ZayifPozYasi ? Mathf.Min(hiz, Ayarlar.ZayifPozHiz) : hiz, Yan.Serit, _zaman - _sonPoz);
            Oto.Tablo.Izle(_zaman, _k.YawDerece, _surdu ? Oto.Donus : 0f);
            _sonPoz = _zaman;
            if (Oto.Yonu != _yonu) { _yonu = Oto.Yonu; Yan.Cevir(); }      // düz pistte geri dönünce sağ sol yer değişir
            Yan.Poz(Oto.Yan);
        }
        bool _surdu;

        /// <summary>GAZ basılıyken robot pisti izler. İşaret kayıpsa oyuncu çubukla elle sürer.</summary>
        void RobotuSur(bool sur, bool gaz, float cubuk)
        {
            _surdu = false;
            if (_k.Hazir && _bekci.Kor && gaz) { ElleSurus.Sur(_k, cubuk, Oto.Tablo); return; }
            if (!sur || !gaz) { _k.Durdur(); return; }
            _surdu = true;
            float sol = Oto.Sol, sag = Oto.Sag;
            if (_k.OnKapali) { float o = Mathf.Max(0f, (sol + sag) * 0.5f); sol -= o; sag -= o; }      // yalnız dönebilir
            _k.Teker(sol, sag);
        }

        void NitroGuncelle(bool gaz, bool nitro, float dt)
        {
            if (!nitro || Depo <= 0f) _nitroBasili = false;
            else if (!_nitroBasili && Depo >= Ayarlar.NitroEnAz && gaz) { _nitroBasili = true; Oldu?.Invoke(Olay.Nitro, null, 0); }
            NitroAcik = gaz && _nitroBasili;
            if (NitroAcik) Depo = Mathf.Max(0f, Depo - Ayarlar.NitroTuketim * dt);
        }

        public void Guncelle(float dt, bool gaz, float cubuk = 0f, bool nitro = false)
        {
            _zaman += dt;
            _k.Guncelle(dt); _bekci.Guncelle(_k, dt);
            _onKapali = _k.OnKapali && !Oto.YerindeDonuyor && Yanas == null ? _onKapali + dt : 0f;
            Duraklama = Bitti ? null : !_k.Hazir ? "Robot bağlantısı zayıf" : _bekci.Yazi(_k) ?? (_onKapali > Ayarlar.OnKapaliSure ? (Isinma ? "Önün kapalı, yana dön" : "Önün kapalı") : (!Basladi && GeriSayimBekle ? "Başlaması bekleniyor" : null));
            bool isler = Duraklama == null && !Bitti;
            if (Yanas != null) { if (_ilk && _k.KonumVar && _k.PozNo != _pozNo) PozAl(); if (Yanas != null) CizgiyeGir(isler, gaz, cubuk, dt); return; }
            if (!Isinma) { NitroGuncelle(isler && Basladi && gaz, nitro, dt); if (isler && Basladi && !Oto.UcDonusu) Yan.Kaydir(gaz ? cubuk : 0f, _k.Hiz, dt); }
            PozAl();
            if (isler) Yan.Guncelle(dt);
            // uzun bir duraklamadan sonra robot birden fırlamaz, kısa bir an bekler (safaride GAZ'a basan yok)
            if (Duraklama != null) _duraklaYas += dt; else { if (_duraklaYas > 1.5f) _kalkisBekle = 0.8f; _duraklaYas = 0f; _kalkisBekle -= dt; }
            RobotuSur(isler && Basladi && (Isinma || _kalkisBekle <= 0f), gaz, cubuk);
            if (Isinma) { if (isler && Oto.S - _basS >= Pist.Boy) Bitti = true; return; }
            _ejderOrta = Vector2.Lerp(_ejderOrta, _k.Konum, 1f - Mathf.Exp(-dt * 2.5f)); _ejderYon = Mathf.LerpAngle(_ejderYon, _k.YawDerece, 1f - Mathf.Exp(-dt * 1.2f));
            if (!isler) return;
            if (!Basladi)
            {
                if (GeriSayimBekle) return;
                if (GeriSayi < _tik) { _tik = GeriSayi; Oldu?.Invoke(Olay.Tik, null, _tik); }
                if ((_geri -= dt) <= 0f) { Basladi = true; Oldu?.Invoke(Olay.Basla, null, 0); if (!AgMisafir) Dogur(1f); }
                return;
            }

            _atisBekle = Mathf.Max(0f, _atisBekle - dt);
            bool once = Cilgin;
            int sn = Mathf.CeilToInt(Kalan);
            Kalan -= dt;
            if (!once && Cilgin) Oldu?.Invoke(Olay.SonTur, null, 0);
            if (Kalan > 0f && Kalan < 5f && Mathf.CeilToInt(Kalan) != sn) Oldu?.Invoke(Olay.Tik, null, Mathf.CeilToInt(Kalan));
            if (!AgMisafir) Dogur(dt);
            _bosSure = Avlar.Count == 0 ? _bosSure + dt : 0f;
            for (int i = Avlar.Count - 1; i >= 0; i--) Yasat(Avlar[i], dt);
            Avlar.RemoveAll(a => a.Durum == AvDurumu.Bitti);
            if (Kalan <= 0f)
            {
                Kalan = 0f; Bitti = true; _k.Durdur();
                Oldu?.Invoke(Olay.Bitis, null, Para);
            }
        }

        /// <summary>Top atılabilir mi (iki atış arası kısa bekleme).</summary>
        public bool AtisHazir => Basladi && !Bitti && _atisBekle <= 0f;
        /// <summary>Atıştan sonra yeni topun dolması, 0..1.</summary>
        public float AtisDoluluk => 1f - Mathf.Clamp01(_atisBekle / Ayarlar.AtisAra);

        /// <summary>
        /// Top elden çıktı. Halka küçükken atılan mükemmeldir. Halka en büyükken atılırsa çevik yaratıklar ve ejder yana kaçar (false: top boşa gider).
        /// Hedefsiz atışta av null.
        /// </summary>
        public bool At(Av a, out bool mukemmel)
        {
            mukemmel = false; _atisBekle = Ayarlar.AtisAra;
            Oldu?.Invoke(Olay.Atis, null, 0);
            if (a == null) return true;
            float h = a.Halka;
            if (h > Ayarlar.HalkaKacis && a.SersemSure <= 0f && (a.Tur.Kisilik == AvKisilik.Cevik || a.Tur.Kisilik == AvKisilik.Ejder)) { Kac(a); return false; }
            mukemmel = h < Ayarlar.HalkaMukemmel;
            a.TopGeliyor = 0.8f;      // top gelene kadar yerinde bekler
            return true;
        }

        void Kac(Av a)
        {
            a.Kacis = 0.45f;
            if (a.Tur.Kisilik == AvKisilik.Ejder) return;      // ejder yayında hızlanır
            Vector2 d = a.Yer - _k.Konum; float yan = _r.NextDouble() < 0.5 ? -1f : 1f;
            var h = a.Yer + new Vector2(-d.y, d.x).normalized * (0.36f * yan);
            if (!YerAcik(h)) h = a.Yer - new Vector2(-d.y, d.x).normalized * (0.36f * yan);
            if (YerAcik(h)) a.HedefYer = h;
        }

        /// <summary>Top yaratığa değdi. İri olanlar ve ejder iki isabet ister.</summary>
        public void Isabet(Av a, bool mukemmel)
        {
            if (Bitti || a.Durum != AvDurumu.Var) return;
            a.TopGeliyor = 0f;
            a.Mukemmel |= mukemmel;
            if (--a.Can > 0)
            {
                a.SersemSure = 1.2f; a.Yas = Mathf.Min(a.Yas, a.Omur - 5f);      // ikinci atışa vakit kalsın
                Oldu?.Invoke(Olay.Carpisma, a, a.Can);
                return;
            }
            float kat = (a.Mukemmel ? 1.20f : 1f) * SeriKat;
            int p = Mathf.RoundToInt(a.Tur.Para * kat);
            if (AgMisafir) return;      // misafirde kararı ev sahibi verir
            Depo = Mathf.Min(1f, Depo + Ayarlar.YakalaNitro);
            Para += p; Seri++; Yakalananlar.Add(a.Tur);
            Gec(a, AvDurumu.Yakalandi);
            Oldu?.Invoke(a.Mukemmel ? Olay.Mukemmel : Olay.Yakalandi, a, p);
        }

        public bool AgVurIsle(int id, bool mukemmel, out int kazanilan)
        {
            kazanilan = 0;
            var a = Avlar.Find(x => x.Id == id);
            if (Bitti || a == null || a.Durum != AvDurumu.Var) return false;
            a.Mukemmel |= mukemmel;
            if (--a.Can > 0) { a.SersemSure = 1.2f; return false; }
            kazanilan = Mathf.RoundToInt(a.Tur.Para * (a.Mukemmel ? 1.20f : 1f));
            Gec(a, AvDurumu.Yakalandi);
            return true;
        }

        Vector2 OdaIcinde(Vector2 h)
        {
            if (!OdaSiniri.HasValue) return h;
            var o = OdaSiniri.Value;
            return new Vector2(Mathf.Clamp(h.x, o.xMin + 0.3f, o.xMax - 0.3f), Mathf.Clamp(h.y, o.yMin + 0.3f, o.yMax - 0.3f));
        }

        Vector2 Yon2(float aciDerece, float uzak) { float a = (_k.YawDerece + aciDerece) * Mathf.Deg2Rad; return _k.Konum + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * uzak; }
        float AciOnden(Vector2 p) { var v = p - _k.Konum; return Mathf.DeltaAngle(_k.YawDerece, Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg); }
        /// <summary>Yaratık gezerken ve kaçarken de açık zeminde kalır, robota çok sokulmaz.</summary>
        bool YerAcik(Vector2 h) => Vector2.Distance(h, _k.Konum) > 0.7f && (OdaIcinde(h) - h).sqrMagnitude < 1e-6f && (Acik == null || Acik(h));

        /// <summary>Başka yaratığın üstüne binmeyen açık bir yer.</summary>
        /// <param name="yolda">önce ilerideki yolun kenarında, olmazsa yolun üstünde aranır. Değilse çevrenin her yanında</param>
        bool YerBul(bool yolda, out Vector2 yer)
        {
            yer = default;
            for (int dene = 0; dene < 48; dene++)
            {
                bool ustunde = false;
                if (yolda && dene < 36)
                {
                    ustunde = dene >= 24;
                    yer = Pist.Yer(Oto.S + R(1.1f, 2.4f), ustunde ? R(-0.16f, 0.16f) : R(Ayarlar.AvYanYer, Ayarlar.AvYanYer + 0.28f) * (_r.Next(2) * 2 - 1));
                }
                else yer = Yon2(R(-180f, 180f), dene % 3 < 2 ? R(1f, 2.2f) : R(0.75f, 1.2f));
                if (!ustunde && Pist.YolaUzak(yer) < 0.08f || !Ayri(yer)) continue;
                if (YerAcik(yer)) return true;
            }
            if (_bosSure < 1.5f) return false;
            // çevre hiç taranmamış ya da dolu: robotun gideceği yol nasıl olsa açık
            yer = Pist.Yer(Oto.S + 1.5f, R(-0.15f, 0.15f));
            return true;
        }

        bool Ayri(Vector2 yer)
        {
            float aci = AciOnden(yer);
            foreach (var a in Avlar) if (a.Tur.Kisilik != AvKisilik.Ejder && (Vector2.Distance(a.Yer, yer) < 0.35f || Mathf.Abs(Mathf.DeltaAngle(AciOnden(a.Yer), aci)) < 12f)) return false;
            return true;
        }

        /// <summary>Yolun üstündeki yaratık araba gelirken kenara kaçar, içinden geçilmez.</summary>
        void YoldanCekil(Av a)
        {
            if (a.Tur.Ucar || a.Kacis > 0f || _k.Hiz < 0.08f) return;
            Vector2 araba = Pist.Yer(Oto.S + Ayarlar.ArabaIleri, Yan.D); if (Vector2.Distance(araba, a.Yer) > 0.75f || Pist.YolaUzak(a.Yer) > 0.04f) return;
            float s = Oto.S, en = float.MaxValue;
            for (float x = 0f; x < 1.6f; x += 0.05f) { float u = (Pist.Yer(Oto.S + x, 0f) - a.Yer).sqrMagnitude; if (u < en) { en = u; s = Oto.S + x; } }
            Vector2 sagda = Pist.Yer(s, Ayarlar.AvYanYer), solda = Pist.Yer(s, -Ayarlar.AvYanYer);
            bool sag = Vector2.Distance(sagda, a.Yer) < Vector2.Distance(solda, a.Yer);
            if (Acik != null && !Acik(sag ? sagda : solda) && Acik(sag ? solda : sagda)) sag = !sag;
            a.HedefYer = sag ? sagda : solda; a.Kacis = 0.5f;
        }

        float R(float a, float b) => Mathf.Lerp(a, b, (float)_r.NextDouble());

        void Dogur(float dt)
        {
            _ara -= dt * (NitroAcik ? Ayarlar.HizNitro / Ayarlar.HizNormal : 1f);      // nitroda yol hızlı akar, yaratıklar da o kadar sık çıkar
            if (!_ejder && Kalan < Ayarlar.YakalaSure - 32f && EjderYeri(out float orta, out float uzak))
            {
                _ejder = true;
                var ej = new Av
                {
                    Id = _sonAvId++,
                    Tur = AvTuru.Ejder,
                    EjderEvre = -Mathf.PI * 0.5f, EjderOrta = orta, EjderUzak = uzak,
                    Y = 0.44f,
                    Omur = Ayarlar.EjderOmur,
                    Can = AvTuru.Ejder.Can,
                };
                EjderUc(ej);
                Avlar.Add(ej);
                Oldu?.Invoke(Olay.YaratikCikti, ej, 1);
                return;
            }
            int var = 0;
            foreach (var a in Avlar) if (a.Durum <= AvDurumu.Var) var++;
            int enCok = Cilgin ? 5 : 3;
            if (_ara > 0f || var >= enCok) return;
            _ara = Cilgin ? 1.2f : var < 2 ? 1.35f : 2.3f;

            int top = 0; foreach (var t in AvTuru.Hepsi) top += t.Agirlik;
            int z = _r.Next(top);
            foreach (var t in AvTuru.Hepsi)
            {
                if ((z -= t.Agirlik) < 0)
                {
                    // çoğu gidilen yolun kenarında, kalanı her yanda. İlk yaratık ve önde kimse yokken çıkan hep yol boyunda
                    bool onde = false;
                    foreach (var a in Avlar) if (a.Durum <= AvDurumu.Var) onde |= Mathf.Abs(AciOnden(a.Yer)) < 45f;
                    if (!Ekle(t, !onde || _r.NextDouble() < 0.5)) _ara = 0.25f;
                    return;
                }
            }
        }

        bool Ekle(AvTuru t, bool yolda)
        {
            if (!YerBul(yolda, out var sec)) return false;
            var av = new Av
            {
                Id = _sonAvId++,
                Tur = t,
                Yer = sec,
                HedefYer = sec,
                Y = t.Ucar ? R(0.24f, 0.18f + 0.19f * Vector2.Distance(sec, _k.Konum)) : 0f,      // uçan da ekranın üstünden taşmaz
                Omur = Ayarlar.AvOmur,
                Can = t.Can,
                Kalkanli = false,
                Faz = (float)_r.NextDouble() * 6.28f,
            };
            Avlar.Add(av);
            Oldu?.Invoke(Olay.YaratikCikti, av, 0);
            return true;
        }

        const float EjderYay = 55f;
        /// <summary>Ejderin uçacağı yay baştan sona açık olmalı, duvarın içinden geçmez. Önce bakılan yan denenir. Yer yoksa biraz sonra yeniden bakılır.</summary>
        bool EjderYeri(out float orta, out float uzak)
        {
            orta = uzak = 0f;
            if ((_ejderAra -= 1) > 0) return false;
            _ejderAra = 20; _ejderBekle += 20f;
            foreach (float u in new[] { 1.65f, 1.3f, 1f })
                foreach (float d in new[] { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 180f })
                {
                    bool acik = true;
                    for (float a = -EjderYay; a <= EjderYay && acik; a += 11f) acik = YerAcik(Yon2(Mathf.DeltaAngle(_k.YawDerece, BakisYaw + d + a), u));
                    if (acik) { orta = Mathf.DeltaAngle(_ejderYon, BakisYaw + d); uzak = u; return true; }
                }
            if (_ejderBekle < 300f) return false;
            orta = 0f; uzak = 1.1f; return true;      // dar yerde yakından uçar
        }
        int _ejderAra;

        /// <summary>Ejder geniş bir yayda bir yandan öbürüne uçar, oyuncu bakışıyla izler. Dönüşlerde oyuncuya bakar.</summary>
        void EjderUc(Av a)
        {
            float aci = _ejderYon + a.EjderOrta + Mathf.Sin(a.EjderEvre) * EjderYay, r = aci * Mathf.Deg2Rad;      // robotla birlikte ilerler, dönüşlerde yumuşak döner
            a.Yer = a.HedefYer = _ejderOrta + new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * a.EjderUzak;
            a.EjderYuz = aci + 180f - 90f * Mathf.Cos(a.EjderEvre);
        }

        static void Gec(Av a, AvDurumu d) { a.Durum = d; a.DurumYasi = 0f; }

        void Yasat(Av a, float dt)
        {
            a.Yas += dt; a.DurumYasi += dt; a.Faz += dt;
            if (a.SersemSure > 0f) a.SersemSure = Mathf.Max(0f, a.SersemSure - dt);
            a.TopGeliyor = Mathf.Max(0f, a.TopGeliyor - dt); a.Kacis = Mathf.Max(0f, a.Kacis - dt);
            bool bekle = a.TopGeliyor > 0f;

            switch (a.Durum)
            {
                case AvDurumu.Cikiyor:
                    if (a.DurumYasi > 0.38f) Gec(a, AvDurumu.Var);
                    break;
                case AvDurumu.Var:
                    if (a.Tur.Kisilik == AvKisilik.Ejder)
                    {
                        a.EjderEvre += (a.Kacis > 0f ? 1.8f : bekle || a.SersemSure > 0f ? 0.25f : 0.6f) * dt;
                        EjderUc(a);
                    }
                    else if (a.Kacis > 0f) a.Yer = Vector2.MoveTowards(a.Yer, a.HedefYer, 1.3f * dt);
                    else if (a.SersemSure <= 0f && !bekle)
                    {
                        float mes = Vector2.Distance(a.Yer, _k.Konum);
                        // Kalkanlı yaratığa 1,2 m yaklaşınca kalkanı kırılır ve sersemler
                        if (a.Kalkanli && mes < 1.20f)
                        {
                            a.Kalkanli = false;
                            a.SersemSure = 2.4f;
                            Oldu?.Invoke(Olay.KalkanKirildi, a, 1);
                        }
                        if (a.Tur.Kisilik == AvKisilik.Cevik && Vector2.Distance(a.Yer, a.HedefYer) < 0.08f && _r.NextDouble() < dt * 0.6f)
                        {
                            float ang = R(0f, 6.28f), dist = R(0.28f, 0.58f);
                            var h = a.Yer + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * dist;
                            if (YerAcik(h)) a.HedefYer = h;
                        }
                        float adim = a.Tur.Kisilik == AvKisilik.Cevik ? 0.28f : 0.14f;
                        a.Yer = Vector2.MoveTowards(a.Yer, a.HedefYer, adim * dt);
                    }
                    if (a.Tur.Kisilik != AvKisilik.Ejder)
                    {
                        YoldanCekil(a);
                        // geride kalan yaratık sessizce gider, yerine öndekiler çıkar
                        if (!bekle && Vector2.Distance(a.Yer, _k.Konum) > 2.7f && Mathf.Abs(Mathf.DeltaAngle(BakisYaw, _k.YawDerece + AciOnden(a.Yer))) > 50f) { Gec(a, AvDurumu.Gidiyor); break; }
                    }
                    if (!bekle && a.Yas > a.Omur)
                    {
                        if (Seri > 0 && a.Tur.Kisilik == AvKisilik.Ejder) Seri = 0;
                        Gec(a, AvDurumu.Gidiyor);
                        Oldu?.Invoke(Olay.Kacti, a, 0);
                    }
                    break;
                case AvDurumu.Yakalandi:
                    if (a.DurumYasi > 0.40f) Gec(a, AvDurumu.Bitti);
                    break;
                case AvDurumu.Gidiyor:
                    if (a.DurumYasi > 0.35f) Gec(a, AvDurumu.Bitti);
                    break;
            }
        }
    }
}
