using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum AvDurumu { Cikiyor, Var, Yakalandi, Gidiyor, Bitti }
    public enum AvKisilik { Uysal, Cevik, Kalkanli, Ejder }

    /// <summary>Pistsiz 360° odada yaşayan bir yaratık. Gerçek dünya konumu (x, z) ile tutulur.</summary>
    public sealed class Av
    {
        public AvTuru Tur;
        public AvDurumu Durum;
        public Vector2 Yer, HedefYer;
        public float Y, Yas, DurumYasi, Omur, Yakalama01, SersemSure, Faz;
        public bool Kalkanli, KalkanBonus, Mukemmel, Kementte;
        public float EjderAci;
        public Vector2 EjderMerkez;
    }

    public sealed class AvTuru
    {
        public string Model, Ad;
        public int Para, Agirlik;
        public float TutmaSure;
        public bool Ucar;
        public AvKisilik Kisilik;

        static AvTuru T(string m, string ad, int para, int agirlik, float tutma, AvKisilik k, bool ucar = false) =>
            new AvTuru { Model = m, Ad = ad, Para = para, Agirlik = agirlik, TutmaSure = tutma, Kisilik = k, Ucar = ucar };

        public static readonly AvTuru[] Hepsi =
        {
            T("Cactus", "Kaktüs", 7, 5, 0.95f, AvKisilik.Uysal),
            T("Mushroom", "Mantar", 7, 4, 0.95f, AvKisilik.Uysal),
            T("Pig", "Domuzcuk", 7, 4, 0.95f, AvKisilik.Uysal),
            T("Chicken", "Tavuk", 7, 4, 0.95f, AvKisilik.Uysal),
            T("Crab", "Yengeç", 11, 4, 1.25f, AvKisilik.Cevik),
            T("Alien", "Uzaylı", 11, 4, 1.25f, AvKisilik.Cevik),
            T("GreenDemon", "Yeşil Cin", 11, 3, 1.25f, AvKisilik.Cevik),
            T("Bee", "Arı", 11, 4, 1.20f, AvKisilik.Cevik, true),
            T("Alien_Tall", "Uzun Uzaylı", 18, 2, 2.05f, AvKisilik.Kalkanli),
            T("Cyclops", "Tekgöz", 18, 2, 2.05f, AvKisilik.Kalkanli),
            T("Demon", "Kızıl Cin", 18, 2, 2.05f, AvKisilik.Kalkanli),
            T("Yeti", "Yeti", 18, 2, 2.05f, AvKisilik.Kalkanli),
        };
        public static readonly AvTuru Ejder = T("YellowDragon", "Altın Ejder", 45, 0, 1.55f, AvKisilik.Ejder, true);
    }

    /// <summary>
    /// 360° Kristal Safari: pistsiz, yarıştan bağımsız yakalama oyunu.
    /// Robot yalnız GAZ basılıyken bakış yönüne doğru yavaşça yürür, dururken de 360° avlanılabilir.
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
        readonly DonusTablosu _tablo;
        readonly System.Random _r = new System.Random();

        /// <summary>Derinlik kontrolü: verilen dünya (x, z) noktası açık mı?</summary>
        public Func<Vector2, bool> Acik;
        /// <summary>Bilinen ArUco Kristal Portallarından doğma yeri ister (yoksa false).</summary>
        public delegate bool PortalSecici(out Vector2 yer);
        public PortalSecici PortalIste;

        int _pozNo = -1, _tik = 4;
        float _geri = Ayarlar.GeriSayim, _ara, _onKapali, _zaman, _sonPoz, _basS, _sonarBekle, _kementBekle;
        bool _ejder, _ilk = true;

        public float Kalan { get; private set; } = Ayarlar.YakalaSure;
        public float Depo { get; private set; } = 0.65f;
        public bool NitroAcik { get; private set; }
        public bool Basladi { get; private set; }
        bool _nitroBasili;
        public bool Bitti { get; private set; }
        public int Para { get; private set; }
        public int Seri { get; private set; }
        public float SeriKat => 1f + 0.15f * Mathf.Min(Seri, 4);
        public int GeriSayi => Mathf.CeilToInt(_geri);
        public bool Cilgin => Basladi && Kalan < Ayarlar.CilginSure;
        public string Duraklama { get; private set; }
        public float TurOrani => Pist != null ? Mathf.Clamp01((Oto.S - _basS) / Pist.Boy) : 0f;
        public float SonarDoluluk => 1f - Mathf.Clamp01(_sonarBekle / Ayarlar.SonarBekleme);
        public Av KementHedef { get; private set; }
        public float KementMerkez01 { get; private set; }
        /// <summary>Serbest oda sınırları (sanal robotta oda dışına doğmaması için).</summary>
        public Rect? OdaSiniri;

        /// <summary>olay, yaratık (yoksa null), kazanılan para ya da sayı</summary>
        public event Action<Olay, Av, int> Oldu;

        public YakalaOyunu(Pist pist, ISurusKaynagi k, DonusTablosu t, bool isinma = false)
        {
            Pist = pist; _k = k; _tablo = t; Isinma = isinma;
            if (pist != null)
            {
                Oto = new OtoPilot(pist, t);
                Oto.Basla(k.Konum); _basS = Oto.S;
                if (isinma) { Basladi = true; _geri = 0f; }
            }
        }

        public void Guncelle(float dt, bool gaz, float bakisYaw, float cubuk = 0f, bool nitro = false)
        {
            _zaman += dt;
            _k.Guncelle(dt);
            _onKapali = _k.OnKapali && (Oto == null || !Oto.YerindeDonuyor) ? _onKapali + dt : 0f;
            Duraklama = !_k.Hazir ? "Robot bağlantısı zayıf" : (Isinma && !_k.KonumVar) ? "İşaret aranıyor" : _onKapali > Ayarlar.OnKapaliSure ? "Önün kapalı, yana dön" : null;

            if (Isinma)
            {
                if (_k.PozNo != _pozNo && _k.KonumVar)
                {
                    _pozNo = _k.PozNo;
                    if (_ilk) { _ilk = false; Oto.Basla(_k.Konum); _basS = Oto.S; }
                    Oto.Guncelle(_k.Konum, _k.YawDerece, _k.KonumYasi > Ayarlar.ZayifPozYasi ? Ayarlar.ZayifPozHiz : Ayarlar.HizYavas, 0f, _zaman - _sonPoz);
                    _sonPoz = _zaman;
                }
                bool islerI = Duraklama == null && !Bitti;
                if (!islerI || !gaz || !Basladi) _k.Durdur();
                else
                {
                    float sol = Oto.Sol, sag = Oto.Sag;
                    if (_k.OnKapali) { float o = Mathf.Max(0f, (sol + sag) * 0.5f); sol -= o; sag -= o; }
                    _k.Teker(sol, sag);
                }
                if (islerI && Oto.S - _basS >= Pist.Boy) Bitti = true;
                return;
            }

            // Nitro: Safari'de de full güç (0.37 -> 0.44 m/sn)
            if (!nitro || Depo <= 0f) _nitroBasili = false;
            else if (!_nitroBasili && Depo >= Ayarlar.NitroEnAz && gaz && Basladi) { _nitroBasili = true; Oldu?.Invoke(Olay.Nitro, null, 0); }
            if (gaz && _nitroBasili && Basladi) Depo = Mathf.Max(0f, Depo - Ayarlar.NitroTuketim * dt);
            NitroAcik = gaz && Basladi && _nitroBasili;
            float surusHiz = NitroAcik ? Ayarlar.HizNitro : Ayarlar.HizNormal;

            // Pist varsa pist üstünde full güç sür, yoksa serbest sür
            bool isler = _k.Hazir && !Bitti;
            if (Pist != null && Oto != null)
            {
                if (_k.PozNo != _pozNo && _k.KonumVar)
                {
                    _pozNo = _k.PozNo;
                    if (_ilk) { _ilk = false; Oto.Basla(_k.Konum); _basS = Oto.S; }
                    Oto.Guncelle(_k.Konum, _k.YawDerece, _k.KonumYasi > Ayarlar.ZayifPozYasi ? Ayarlar.ZayifPozHiz : surusHiz, Mathf.Clamp(cubuk * 0.16f, -Ayarlar.SeritEnCok, Ayarlar.SeritEnCok), _zaman - _sonPoz);
                    _sonPoz = _zaman;
                }
                if (!isler || !gaz || !Basladi || !_k.KonumVar) _k.Durdur();
                else
                {
                    float sol = Oto.Sol, sag = Oto.Sag;
                    if (_k.OnKapali) { float o = Mathf.Max(0f, (sol + sag) * 0.5f); sol -= o; sag -= o; }
                    _k.Teker(sol, sag);
                }
            }
            else
            {
                if (!isler || !gaz || !Basladi) _k.Durdur();
                else
                {
                    float hedefYaw = bakisYaw + cubuk * 50f;
                    float fark = Mathf.DeltaAngle(_k.YawDerece, hedefYaw);
                    float w = Mathf.Clamp(fark * 0.045f, -1.0f, 1.0f);
                    float v = _k.OnKapali ? 0f : surusHiz * Mathf.Clamp01(1f - Mathf.Abs(fark) / 100f);
                    float d = Mathf.Abs(w) < 0.05f ? 0f : _tablo.Fark(w);
                    float sol = v + d * 0.5f, sag = v - d * 0.5f;
                    float f = Mathf.Max(0f, Mathf.Max(sol, sag) - Ayarlar.TekerEnCok);
                    sol -= f; sag -= f;
                    if (_k.KonumVar) _k.Teker(sol, sag);
                    else _k.ElleTeker(sol * 0.6f, sag * 0.6f);
                }
            }

            if (!isler) return;
            if (!Basladi)
            {
                if (GeriSayi < _tik) { _tik = GeriSayi; Oldu?.Invoke(Olay.Tik, null, _tik); }
                if ((_geri -= dt) <= 0f) { Basladi = true; Oldu?.Invoke(Olay.Basla, null, 0); Dogur(1f); }
                return;
            }

            _sonarBekle = Mathf.Max(0f, _sonarBekle - dt);
            _kementBekle = Mathf.Max(0f, _kementBekle - dt);
            bool once = Cilgin;
            Kalan -= dt;
            if (!once && Cilgin) Oldu?.Invoke(Olay.SonTur, null, 0);
            Dogur(dt);
            for (int i = Avlar.Count - 1; i >= 0; i--) Yasat(Avlar[i], dt);
            Avlar.RemoveAll(a => a.Durum == AvDurumu.Bitti);
            if (Kalan <= 0f)
            {
                Kalan = 0f; Bitti = true; KementHedef = null; _k.Durdur();
                Oldu?.Invoke(Olay.Bitis, null, Para);
            }
        }

        /// <summary>Kement enerjisini her kare günceller: yaratığa dokunup basılı tutma veya nişangâh + KEMENT düğmesi.</summary>
        public void KementGuncelle(Av secili, float aciDerece, bool basili, float dt)
        {
            if (!Basladi || Bitti || _kementBekle > 0f) { KementHedef = null; return; }
            if (basili && secili != null && secili.Durum == AvDurumu.Var && aciDerece <= Ayarlar.KementTutmaAci)
            {
                KementHedef = secili;
                secili.Kementte = true;
                KementMerkez01 = Mathf.Clamp01(1f - aciDerece / Ayarlar.KementTutmaAci);
                float hiz = (1f + KementMerkez01 * 0.30f) / Mathf.Max(0.4f, secili.Tur.TutmaSure);
                if (secili.SersemSure > 0f) hiz *= 1.35f;
                if (secili.Kalkanli) hiz *= 0.70f;
                secili.Yakalama01 += hiz * dt;
                // Kalkanı aşırı yükleyip kır
                if (secili.Kalkanli && secili.Yakalama01 >= 0.45f)
                {
                    secili.Kalkanli = false;
                    secili.SersemSure = 1.6f;
                    Oldu?.Invoke(Olay.KalkanKirildi, secili, 0);
                }
                if (secili.Yakalama01 >= 1f)
                {
                    secili.Yakalama01 = 1f;
                    secili.Mukemmel = KementMerkez01 > 0.52f;
                    float kat = (secili.Mukemmel ? 1.20f : 1f) * (secili.KalkanBonus ? 1.35f : 1f) * SeriKat;
                    int p = Mathf.RoundToInt(secili.Tur.Para * kat);
                    Para += p; Seri++; Depo = Mathf.Min(1f, Depo + 0.25f); Yakalananlar.Add(secili.Tur);
                    KementHedef = null;
                    _kementBekle = 0.45f;
                    Gec(secili, AvDurumu.Yakalandi);
                    Oldu?.Invoke(secili.Mukemmel ? Olay.Mukemmel : Olay.Yakalandi, secili, p);
                }
            }
            else
            {
                KementHedef = null;
                KementMerkez01 = 0f;
            }
        }

        /// <summary>Sonar / Işık dalgası: menzildeki kalkanları kırar, yaratıkları sersemletip 1,5x ödül açar.</summary>
        public bool SonarAt()
        {
            if (!Basladi || Bitti || _sonarBekle > 0f) return false;
            _sonarBekle = Ayarlar.SonarBekleme;
            Oldu?.Invoke(Olay.Sonar, null, 0);
            int kirilan = 0;
            foreach (var a in Avlar)
            {
                if (a.Durum != AvDurumu.Var) continue;
                float u = Vector2.Distance(a.Yer, _k.Konum);
                if (u > Ayarlar.SonarMenzil) continue;
                a.SersemSure = 2.6f;
                if (a.Kalkanli)
                {
                    a.Kalkanli = false;
                    a.KalkanBonus = true;
                    kirilan++;
                    Oldu?.Invoke(Olay.KalkanKirildi, a, 1);
                }
            }
            return true;
        }

        float R(float a, float b) => Mathf.Lerp(a, b, (float)_r.NextDouble());

        void Dogur(float dt)
        {
            _ara -= dt;
            if (!_ejder && Kalan < Ayarlar.YakalaSure - 32f)
            {
                _ejder = true;
                var ej = new Av
                {
                    Tur = AvTuru.Ejder,
                    EjderMerkez = _k.Konum,
                    EjderAci = _k.YawDerece * Mathf.Deg2Rad,
                    Y = 0.48f,
                    Omur = Ayarlar.EjderOmur,
                };
                ej.Yer = ej.HedefYer = ej.EjderMerkez + new Vector2(Mathf.Sin(ej.EjderAci), Mathf.Cos(ej.EjderAci)) * 1.45f;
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
                    Ekle(t);
                    return;
                }
            }
        }

        void Ekle(AvTuru t)
        {
            bool portal = false;
            Vector2 sec = _k.Konum;
            if (PortalIste != null && _r.NextDouble() < 0.42 && PortalIste(out var py))
            {
                sec = py;
                portal = true;
            }
            if (!portal)
            {
                bool bulundu = false;
                if (Pist != null && Oto != null)
                {
                    // Pistli Safari: yaratıklar pistin önünde ve yanlarında çıkar
                    for (int dene = 0; dene < 12; dene++)
                    {
                        float s = Oto.S + R(0.90f, 2.35f);
                        float d = R(-0.62f, 0.62f);
                        var cand = Pist.Yer(s, d);
                        bool bos = true;
                        foreach (var a in Avlar) bos &= Vector2.Distance(a.Yer, cand) > 0.42f;
                        if (!bos) continue;
                        if (dene < 10 && Acik != null && !Acik(cand)) continue;
                        sec = cand; bulundu = true; break;
                    }
                }
                else
                {
                    for (int dene = 0; dene < 14; dene++)
                    {
                        float aci = R(0f, Mathf.PI * 2f);
                        float r = R(0.95f, 2.25f);
                        var cand = _k.Konum + new Vector2(Mathf.Sin(aci), Mathf.Cos(aci)) * r;
                        if (OdaSiniri.HasValue)
                        {
                            var o = OdaSiniri.Value;
                            cand.x = Mathf.Clamp(cand.x, o.xMin + 0.35f, o.xMax - 0.35f);
                            cand.y = Mathf.Clamp(cand.y, o.yMin + 0.35f, o.yMax - 0.35f);
                        }
                        if (Vector2.Distance(cand, _k.Konum) < 0.85f) continue;
                        bool bos = true;
                        foreach (var a in Avlar) bos &= Vector2.Distance(a.Yer, cand) > 0.42f;
                        if (!bos) continue;
                        if (dene < 12 && Acik != null && !Acik(cand)) continue;
                        sec = cand; bulundu = true; break;
                    }
                }
                if (!bulundu) return;
            }

            var av = new Av
            {
                Tur = t,
                Yer = sec,
                HedefYer = sec,
                Y = t.Ucar ? R(0.28f, 0.55f) : 0f,
                Omur = Ayarlar.AvOmur,
                Kalkanli = false,
                Faz = (float)_r.NextDouble() * 6.28f,
            };
            Avlar.Add(av);
            Oldu?.Invoke(Olay.YaratikCikti, av, 0);
        }

        static void Gec(Av a, AvDurumu d) { a.Durum = d; a.DurumYasi = 0f; }

        void Yasat(Av a, float dt)
        {
            a.Yas += dt; a.DurumYasi += dt; a.Faz += dt;
            if (a.SersemSure > 0f) a.SersemSure = Mathf.Max(0f, a.SersemSure - dt);
            bool kementte = a.Kementte;
            a.Kementte = false;

            if (!kementte && a.Durum == AvDurumu.Var && a.Yakalama01 > 0f)
                a.Yakalama01 = Mathf.Max(0f, a.Yakalama01 - Ayarlar.KementAzalma * dt);

            switch (a.Durum)
            {
                case AvDurumu.Cikiyor:
                    if (a.DurumYasi > 0.38f) Gec(a, AvDurumu.Var);
                    break;
                case AvDurumu.Var:
                    if (a.Tur.Kisilik == AvKisilik.Ejder)
                    {
                        float hiz = kementte ? 0.32f : 0.62f;
                        a.EjderAci += hiz * dt;
                        a.EjderMerkez = Vector2.Lerp(a.EjderMerkez, _k.Konum, dt * 0.4f);
                        a.Yer = a.HedefYer = a.EjderMerkez + new Vector2(Mathf.Sin(a.EjderAci), Mathf.Cos(a.EjderAci)) * 1.45f;
                    }
                    else if (a.SersemSure <= 0f)
                    {
                        float mes = Vector2.Distance(a.Yer, _k.Konum);
                        // Kalkanlı yaratığa 1,2 m yaklaşınca kalkanı kırılır ve sersemler
                        if (a.Kalkanli && mes < 1.20f)
                        {
                            a.Kalkanli = false;
                            a.KalkanBonus = true;
                            a.SersemSure = 2.4f;
                            Oldu?.Invoke(Olay.KalkanKirildi, a, 1);
                        }
                        if (a.Tur.Kisilik == AvKisilik.Cevik && Vector2.Distance(a.Yer, a.HedefYer) < 0.08f && _r.NextDouble() < dt * (kementte ? 1.4f : 0.6f))
                        {
                            float ang = R(0f, 6.28f), dist = R(0.28f, 0.58f);
                            var h = a.Yer + new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * dist;
                            if (OdaSiniri.HasValue)
                            {
                                var o = OdaSiniri.Value;
                                h.x = Mathf.Clamp(h.x, o.xMin + 0.3f, o.xMax - 0.3f);
                                h.y = Mathf.Clamp(h.y, o.yMin + 0.3f, o.yMax - 0.3f);
                            }
                            if (Vector2.Distance(h, _k.Konum) > 0.7f) a.HedefYer = h;
                        }
                        float adim = a.Tur.Kisilik == AvKisilik.Cevik ? (kementte ? 0.38f : 0.28f) : 0.14f;
                        a.Yer = Vector2.MoveTowards(a.Yer, a.HedefYer, adim * dt);
                    }
                    if (!kementte && a.Yas > a.Omur)
                    {
                        if (Seri > 0 && a.Tur.Kisilik == AvKisilik.Ejder) Seri = 0;
                        Gec(a, AvDurumu.Gidiyor);
                        Oldu?.Invoke(Olay.Kacti, a, 0);
                    }
                    break;
                case AvDurumu.Yakalandi:
                    if (a.DurumYasi > 0.65f) Gec(a, AvDurumu.Bitti);
                    break;
                case AvDurumu.Gidiyor:
                    if (a.DurumYasi > 0.35f) Gec(a, AvDurumu.Bitti);
                    break;
            }
        }
    }
}
