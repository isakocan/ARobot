using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public struct Girdi { public float Cubuk; public bool Gaz, Nitro, AtBasti, KornaBasti; public Vector2 BakisDelta; }

    public enum YarisDurumu { Donus, GeriSayim, Yaris, Bitti }

    public enum Olay { Tik, Basla, Roket, Altin, Nitro, HizSeridi, KivilcimDoldu, SuperKivilcim, KivilcimNitro, RuzgarNitro, HalkaKapi, KuleSarj, Engel, Carpisma, Gecti, Gecildi, Tur, SonTur, Bitis,
        Dugme, Isaret, PistHazir, YaratikCikti, Atis, Yakalandi, Mukemmel, Kacti, Sonar, KalkanKirildi, Odul, Kutu, GucGeldi, TopAtildi, RakipVuruldu, RakipKaydi, KalkanKorudu, YagmurAltin }

    /// <summary>
    /// Yarışın bütün kuralları. Ekran bilmez, zamanı dışarıdan alır, bu yüzden denemede hızlandırılabilir.
    /// Robota komutu yalnız <see cref="RobotuSur"/> verir: GAZ basılı değilse, koniye çarpıldıysa, duraklatıldıysa ya da geri sayımda teker hep sıfırdır.
    /// </summary>
    public sealed partial class YarisOyunu
    {
        public readonly Pist Pist;
        public readonly OtoPilot Oto;
        public readonly int TurSayisi;
        public readonly float Toplam;
        public readonly Yarisci Oyuncu = new Yarisci { Ad = "Sen" };
        public readonly Rakip[] Rakipler;
        public readonly Hayalet[] Hayaletler;
        public readonly Yarisci[] Herkes;                        // oyuncu dışındakiler: önce rakipler, sonra hayaletler
        public readonly Kosu Kayit = new Kosu();
        public readonly (float s, float d)[] Altinlar, Engeller, Seritler, HalkaKapilar;

        readonly ISurusKaynagi _kaynak;
        readonly int[] _altinTur, _seritTur, _halkaTur;
        readonly bool[] _ondeydi;
        float _geri = Ayarlar.GeriSayim, _bedava, _bagisik, _kivilcimAra, _onKapali, _sonPozZamani, _zaman, _verimS;
        int _pozNo = -1, _tik = 4;
        bool _oncekiGaz, _kivilcimBildi, _superBildi, _roket, _nitroBasili;

        public event Action<Olay, float> Oldu;

        public static int TurHesapla(Pist pist) => Mathf.Clamp(Mathf.RoundToInt(Ayarlar.YarisHedef / pist.TahminiTur(Ayarlar.HizNormal)), Ayarlar.TurEnAz, Ayarlar.TurEnCok);

        /// <param name="tohum">pistin üstündekilerin dizilişi. Oyun her yarışta yeni bir sayı verir, 0 pistin kendi dizilişidir</param>
        public YarisOyunu(Pist pist, ISurusKaynagi kaynak, DonusTablosu tablo, List<(Kosu kosu, string ad)> kosular = null, int tohum = 0)
        {
            Pist = pist; _kaynak = kaynak;
            Oto = new OtoPilot(pist, tablo);
            Oto.Basla(kaynak.Konum, kaynak.YawDerece);
            TurSayisi = TurHesapla(pist);
            Toplam = pist.Boy * TurSayisi;
            (Altinlar, Engeller, Seritler, HalkaKapilar) = Diz(pist, tohum); SurprizDiz(tohum);
            _altinTur = Dolu(Altinlar.Length); _seritTur = Dolu(Seritler.Length); _halkaTur = Dolu(HalkaKapilar.Length);
            Oyuncu.S = Oto.S + Ayarlar.ArabaIleri;
            float b = Oyuncu.S + Ayarlar.RakipIleri;
            Rakipler = new[] { new Rakip("Turbo", Ayarlar.TurboKisilik, 0.6f, b, -Ayarlar.RakipYan), new Rakip("Fıstık", Ayarlar.FistikKisilik, 2.9f, b - 0.04f, Ayarlar.RakipYan) };
            Hayaletler = new Hayalet[kosular?.Count ?? 0];
            for (int i = 0; i < Hayaletler.Length; i++) Hayaletler[i] = new Hayalet(kosular[i].kosu, kosular[i].ad);
            Herkes = new Yarisci[Rakipler.Length + Hayaletler.Length];
            Rakipler.CopyTo(Herkes, 0); Hayaletler.CopyTo(Herkes, Rakipler.Length);
            _ondeydi = new bool[Herkes.Length];
            IlkYer();
        }

        bool _ilkPoz = true;
        int _yonu = 1;
        readonly float[] _parcaVar = { 1f, 0f, 0f, 0f };

        /// <summary>Düz pistte gidiş ve dönüş aynı yerde: yalnız gidilen kolun üstündekiler görünür, 0..1. Halka pistte hep 1.</summary>
        public float ParcaVar(float s) => Pist.Duz == null ? 1f : _parcaVar[Pist.Duz.Parca(s)];

        void ParcaGuncelle(float dt)
        {
            if (Pist.Duz == null) return;
            int p = Pist.Duz.Parca(Oyuncu.S);
            for (int i = 0; i < 4; i++) _parcaVar[i] = Mathf.MoveTowards(_parcaVar[i], i == p || i == (p + 1) % 4 && (p == 1 || p == 3 || Pist.Duz.UcaYakin(Oyuncu.S)) ? 1f : 0f, dt * 4f);
        }

        void IlkYer()
        {
            Oto.Basla(_kaynak.Konum, _kaynak.YawDerece); _verimS = Oto.S; Yan.Sifirla(Oto.Yan); Oyuncu.D = Yan.D; _yonu = Oto.Yonu;
            Durum = Yanasma.Yerinde(Pist, _kaynak.Konum, _kaynak.YawDerece) ? YarisDurumu.GeriSayim : YarisDurumu.Donus;
            Yanas = Durum == YarisDurumu.Donus ? new Yanasma(Pist, _kaynak, Oto.Tablo) : null;
            Yerles();
        }

        /// <summary>Robot başlangıç çizgisine giriyor, yoksa null.</summary>
        public Yanasma Yanas { get; private set; }

        /// <summary>Robotun durduğu yere göre başlangıç dizilişi.</summary>
        void Yerles()
        {
            Oyuncu.S = (Durum == YarisDurumu.Donus ? 0f : Oto.S) + Ayarlar.ArabaIleri;
            Rakipler[0].S = Oyuncu.S + Ayarlar.RakipIleri; Rakipler[1].S = Rakipler[0].S - 0.04f;
            Sira = 1; for (int i = 0; i < _ondeydi.Length; i++) { _ondeydi[i] = Herkes[i].S > Oyuncu.S; if (_ondeydi[i]) Sira++; }
        }

        static int[] Dolu(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = -1; return a; }

        public YarisDurumu Durum { get; private set; } = YarisDurumu.GeriSayim;
        public bool Tamamladi => Oyuncu.Bitirdi && Oyuncu.S >= Toplam;
        public string Duraklama { get; private set; }            // null: oyun sürüyor
        public float Saat { get; private set; }                  // BAŞLA'dan beri, duraklamalar hariç
        public int GeriSayi => Mathf.CeilToInt(_geri);
        public int Altin { get; private set; }
        public int ToplananAltin { get; private set; }
        /// <summary>0..1: toplanan altının verdiği ek hız. Çarpınca sıfırlanır.</summary>
        public float AltinHizi { get; private set; }
        public int CarpmaSayisi { get; private set; }
        public float Depo { get; private set; }
        /// <summary>Hızlandırıcı ya da nitro sürüyor (görüntü, ses ve titreşim için).</summary>
        public bool NitroAcik => Guc > 0;
        /// <summary>Üst üste binen takviye sayısı: hızlandırıcı 1, nitro 1, ikisi birden 2. Her biri gerçek robotu %15 hızlandırır.</summary>
        public int Guc { get; private set; }
        float _serit;
        /// <summary>Hızlandırıcının mavi ışığı, 0..1. Etki sürdükçe 1, son yarım saniyede söner.</summary>
        public float SeritIsik => Mathf.Clamp01(_serit / 0.5f);
        public float Takla { get; private set; }                 // kalan süre, 0 ise yok
        public float Kivilcim { get; private set; }              // 0..1 (0.52 = kademe 1, 1.0 = süper)
        public float Ruzgar { get; private set; }                // 0..1 rüzgâr tüneli dolumu
        public float Verim { get; private set; } = Ayarlar.VerimIlk;
        public float Cubuk { get; private set; }
        public readonly SeritTutus Yan = new SeritTutus();
        public float Serit => Yan.Serit;                         // robotun tutacağı yan yer, çubuk kaydırır
        public float OyuncuHizi { get; private set; }
        public int Sira { get; private set; } = 1;
        public int Tur => Mathf.Clamp(Mathf.FloorToInt(Oyuncu.S / Pist.Boy) + 1, 1, TurSayisi);
        public readonly List<float> TurSureleri = new List<float>();
        float _turBas;

        // ---- pistin üstündekiler: her yarışta yeni diziliş (kullanıcı, 27 Ara: "yarış pisti hep aynı"). Hayaletler çarpmaz, kendi yarışındaki yolu izler ----
        static ((float, float)[], (float, float)[], (float, float)[], (float, float)[]) Diz(Pist p, int tohum)
        {
            var r = new System.Random(unchecked((int)Convert.ToUInt32(p.Id, 16) ^ tohum * 7919));
            float Oyna(float en) => ((float)r.NextDouble() * 2f - 1f) * en;
            if (p.Duz != null) return DizDuz(p, r);
            var altin = new List<(float, float)>(); var engel = new List<(float s, float d)>(); var serit = new List<(float, float)>(); var halka = new List<(float, float)>();
            int n = Mathf.Max(1, Mathf.FloorToInt(p.Boy / Ayarlar.AltinDiziAralik));
            var dizi = new (float bas, int yan)[n];
            int onceki = 0;
            for (int i = 0; i < n; i++)
            {
                // Paralar ortada değil, hep sağda ya da solda dizilir
                int yan = i == 0 ? (r.Next(2) == 0 ? -1 : 1) : r.Next(4) == 0 ? onceki : -onceki;      // çoğunlukla yan değiştirir
                onceki = yan;
                dizi[i] = (Mathf.Min(p.Boy * (i + 0.45f + Oyna(0.22f)) / n, p.Boy - Ayarlar.AltinAralik * Ayarlar.AltinDizi), yan);
                for (int k = 0; k < Ayarlar.AltinDizi; k++) altin.Add((dizi[i].bas + k * Ayarlar.AltinAralik, yan * Ayarlar.SeritYan));
            }
            int m = Mathf.Max(1, Mathf.FloorToInt(p.Boy / Ayarlar.EngelAralik));
            bool ortada = false;      // en az bir engel orta şeritte durur, yoksa yalnız GAZ'a basan hiç çarpmaz
            for (int i = 0; i < m; i++)
            {
                float s = Mathf.Lerp(Ayarlar.EngelBasBosluk, p.Boy, (i + 0.55f + Oyna(0.2f)) / m);
                int dolu = 0; float yakin = float.MaxValue;
                foreach (var (bas, yan) in dizi)
                {
                    float u = Mathf.Abs(bas + Ayarlar.AltinAralik * (Ayarlar.AltinDizi - 1) * 0.5f - s);
                    if (u < yakin) { yakin = u; dolu = yan; }
                }
                int e; do e = r.Next(3) - 1; while (e == dolu);
                if (!ortada && dolu != 0) e = 0;
                ortada |= e == 0;
                engel.Add((s, e * Ayarlar.SeritYan));
            }
            // hız şeritleri: düz yerlerden rastgele ikisi, engelden uzak
            var agirlik = new float[p.N / 6 + 1];
            for (int i = 0; i < agirlik.Length; i++) agirlik[i] = 0.75f + 0.5f * (float)r.NextDouble();
            for (int k = 0; k < 2; k++)
            {
                float iyiS = -1f, iyiR = -1f;
                for (int i = 0; i < p.N; i++)
                {
                    float s = i * p.Adim, en = Mathf.Min(p.EnDar(p.Sar(i - 4), 0.9f), 1.6f) * agirlik[i / 6];
                    if (s < 0.9f || s > p.Boy - 0.5f || en <= iyiR) continue;
                    bool bos = true;
                    foreach (var e in engel) bos &= Mathf.Abs(e.s - s) > 0.45f;
                    foreach (var (u, _) in serit) bos &= Mathf.Min(Mathf.Abs(u - s), p.Boy - Mathf.Abs(u - s)) > p.Boy * 0.3f;
                    if (bos) { iyiR = en; iyiS = s; }
                }
                if (iyiS >= 0f) serit.Add((iyiS, (r.Next(3) - 1) * Ayarlar.SeritYan));
            }
            // Hava enerji halka kapıları kullanıcı isteğiyle kaldırıldı
            return (altin.ToArray(), engel.ToArray(), serit.ToArray(), halka.ToArray());
        }

        /// <summary>Düz pist: gidişte ve dönüşte ayrı altın, engel ve hız şeridi. Dönüş alanında altınlar arabanın çizdiği yayın üstündedir.</summary>
        static ((float, float)[], (float, float)[], (float, float)[], (float, float)[]) DizDuz(Pist p, System.Random r)
        {
            var altin = new List<(float, float)>(); var engel = new List<(float, float)>(); var serit = new List<(float, float)>();
            int yan = r.Next(2) == 0 ? -1 : 1;
            foreach (bool gidis in new[] { true, false })
            {
                var (bas, son) = p.Duz.KolAralik(gidis);
                bas += gidis ? 0.75f : 0.35f; son -= 0.35f;      // kapıdan ve dönüşten hemen sonra engel olmaz
                float dizi = Ayarlar.AltinAralik * (Ayarlar.AltinDizi - 1);
                int n = Mathf.Max(1, Mathf.FloorToInt((son - bas) / Ayarlar.AltinDiziAralik));
                for (int i = 0; i < n; i++)
                {
                    // her bölümde önce altın, sonra öteki yanda engel, uzunsa sonunda hız şeridi
                    float b = Mathf.Lerp(bas, son, i / (float)n), e = Mathf.Lerp(bas, son, (i + 1f) / n), yer = e - b;
                    int adet = Mathf.Min(Ayarlar.AltinDizi, Mathf.FloorToInt(yer * 0.6f / Ayarlar.AltinAralik) + 1);
                    for (int k = 0; k < adet; k++) altin.Add((b + k * Ayarlar.AltinAralik, yan * Ayarlar.SeritYan));
                    float dolu = (adet - 1) * Ayarlar.AltinAralik;
                    if (yer > 0.9f) engel.Add((b + Mathf.Max(dolu * (0.35f + 0.3f * (float)r.NextDouble()), 0.35f), (r.Next(2) == 0 ? 0 : -yan) * Ayarlar.SeritYan));
                    if (yer - dolu > 0.75f) serit.Add((b + dolu + 0.5f, (r.Next(3) - 1) * Ayarlar.SeritYan));
                    yan = -yan;
                }
                float uc = son + 0.35f;
                for (int k = 1; k <= 4; k++) altin.Add((uc + p.Duz.UcBoy * k / 5f, 0f));
            }
            return (altin.ToArray(), engel.ToArray(), serit.ToArray(), new (float, float)[0]);
        }

        /// <summary>s'deki nesnenin, verilen yolun hemen önündeki kopyası kaçıncı turda.</summary>
        int KopyaTur(float s, float yol) => Mathf.CeilToInt((yol - s) / Pist.Boy);

        /// <summary>i numaralı altın şu an görünmeli mi (arkada kalan 30 cm dâhil).</summary>
        public bool AltinVar(int i)
        {
            int k = KopyaTur(Altinlar[i].s, Oyuncu.S - 0.3f);
            return _altinTur[i] < k && k * Pist.Boy + Altinlar[i].s < Toplam;
        }

        public void KuleSarjVer(int kuleId)
        {
            if (Durum != YarisDurumu.Yaris) return;
            Depo = Mathf.Min(1f, Depo + Ayarlar.KuleSarjNitro);
            Altin++;
            ToplananAltin++;
            AltinHizi = Mathf.Clamp01((float)Altin / Ayarlar.AltinDolu);
            Oldu?.Invoke(Olay.KuleSarj, kuleId);
        }

        public void Guncelle(float dt, Girdi g)
        {
            _zaman += dt;
            _kaynak.Guncelle(dt);
            Duraklat(dt);
            Cubuk = Durum <= YarisDurumu.GeriSayim ? 0f : Mathf.Clamp(g.Cubuk, -1f, 1f);
            bool isler = Duraklama == null;

            if (isler && Durum == YarisDurumu.GeriSayim) Say(dt, g);
            _oncekiGaz = g.Gaz;
            if (isler && Durum == YarisDurumu.Yaris) NitroVeKivilcim(dt, g);
            if (isler && g.Gaz && Durum == YarisDurumu.Yaris && Takla <= 0f && !Oto.UcDonusu) Yan.Kaydir(Cubuk, OyuncuHizi, dt);
            PozAl();
            if (isler) { Yan.Guncelle(dt); Oyuncu.D = Yan.D; }
            ParcaGuncelle(dt);
            RobotuSur(g, isler, dt);
            if (!isler) return;

            if (Durum > YarisDurumu.GeriSayim)
            {
                Saat += dt;
                VerimOlc(dt, g.Gaz);
                Takla = Mathf.Max(0f, Takla - dt); _bagisik -= dt;
                foreach (var r in Rakipler)
                {
                    if (r.Bitirdi && r.S > Toplam + 0.8f) continue;       // bitiren biraz ileride durur
                    r.Guncelle(this, dt);
                    if (!r.Bitirdi && r.S >= Toplam) r.BitisSuresi = Saat;
                }
            }
            if (Durum > YarisDurumu.GeriSayim) foreach (var h in Hayaletler) h.Guncelle(Saat);
            if (Durum == YarisDurumu.Yaris) { GucGuncelle(dt); Topla(); Carpis(dt); Kaydet(false); SiraVeTur(); }
        }

        void Kaydet(bool son)
        {
            var k = Kayit;
            if (!son && k.t.Count > 0 && Saat - k.t[k.t.Count - 1] < Ayarlar.KayitAralik) return;
            k.t.Add(Saat); k.s.Add(son ? Toplam : Oyuncu.S); k.d.Add(Oyuncu.D);
            k.b.Add((NitroAcik ? 1 : 0) | (Takla > 0f ? 2 : 0) | (Kivilcim > 0.05f ? 4 : 0));
            if (!son) return;
            k.kural = Ayarlar.KuralSurumu; k.pist = Pist.Id; k.turSayisi = TurSayisi; k.altin = ToplananAltin; k.sure = Saat; k.turSuresi = TurSureleri;
        }

        void Say(float dt, Girdi g)
        {
            if (g.Gaz && !_oncekiGaz) _roket = _geri <= Ayarlar.RoketPencere;
            if (GeriSayi < _tik) { _tik = GeriSayi; Oldu?.Invoke(Olay.Tik, _tik); }
            _geri -= dt;
            if (_geri > 0f) return;
            Durum = YarisDurumu.Yaris;
            Oldu?.Invoke(Olay.Basla, 0f);
            if (_roket && g.Gaz) { _bedava = Ayarlar.RoketSure; Oldu?.Invoke(Olay.Roket, 0f); }
        }

        void Duraklat(float dt)
        {
            _bekci.Guncelle(_kaynak, dt);
            _onKapali = _kaynak.OnKapali && !Oto.YerindeDonuyor && Durum != YarisDurumu.Donus ? _onKapali + dt : 0f;
            Duraklama = !_kaynak.Hazir ? "Robot bağlantısı zayıf" : _bekci.Yazi(_kaynak) ?? (_onKapali > Ayarlar.OnKapaliSure ? "Önün kapalı" : null);
        }

        void NitroVeKivilcim(float dt, Girdi g)
        {
            int i = Pist.Sar(Mathf.FloorToInt(Oyuncu.S / Pist.Adim));
            bool viraj = Pist.Yaricap[i] < Ayarlar.KivilcimYaricap;
            _kivilcimAra = viraj ? 0f : _kivilcimAra + dt;
            if (viraj && g.Gaz && Takla <= 0f && Cubuk * Pist.Yon[i] >= Ayarlar.KivilcimCubuk)
                Kivilcim = Mathf.Min(1f, Kivilcim + dt / Ayarlar.KivilcimSuperDolma);
            float kademe1 = Ayarlar.KivilcimDolma / Ayarlar.KivilcimSuperDolma;
            if (Kivilcim >= kademe1 && !_kivilcimBildi) { _kivilcimBildi = true; Oldu?.Invoke(Olay.KivilcimDoldu, 0f); }
            if (Kivilcim >= 1f && !_superBildi) { _superBildi = true; Oldu?.Invoke(Olay.SuperKivilcim, 0f); }
            if (_kivilcimAra > Ayarlar.KivilcimAra)
            {
                if (_superBildi) { _bedava = Mathf.Max(_bedava, Ayarlar.KivilcimSuperNitro); Oldu?.Invoke(Olay.KivilcimNitro, 2f); }
                else if (_kivilcimBildi) { _bedava = Mathf.Max(_bedava, Ayarlar.KivilcimNitro); Oldu?.Invoke(Olay.KivilcimNitro, 1f); }
                Kivilcim = 0f; _kivilcimBildi = _superBildi = false;
            }

            // Rüzgâr tüneli kullanıcı isteğiyle kaldırıldı
            Ruzgar = 0f;

            if (!g.Nitro || Depo <= 0f) _nitroBasili = false;
            else if (!_nitroBasili && Depo >= Ayarlar.NitroEnAz && g.Gaz) { _nitroBasili = true; Oldu?.Invoke(Olay.Nitro, 0f); }
            bool bedava = _bedava > 0f;
            if (g.Gaz && bedava) { _bedava -= dt; _serit = Mathf.Min(_serit - dt, _bedava); }
            if (g.Gaz && _nitroBasili) Depo = Mathf.Max(0f, Depo - Ayarlar.NitroTuketim * dt);
            Guc = g.Gaz && Takla <= 0f ? (bedava ? 1 : 0) + (_nitroBasili ? 1 : 0) : 0;
        }

        float IstenenHiz()
        {
            float h = Durum == YarisDurumu.Bitti ? Ayarlar.BitisHiz : Mathf.Min(Ayarlar.HizNitro, Ayarlar.HizNormal + Ayarlar.HizTakviye * Guc + Ayarlar.AltinHiz * AltinHizi);
            return _kaynak.KonumYasi > Ayarlar.ZayifPozYasi ? Mathf.Min(h, Ayarlar.ZayifPozHiz) : h;
        }

        void PozAl()
        {
            if (_kaynak.PozNo == _pozNo || !_kaynak.KonumVar) return;
            _pozNo = _kaynak.PozNo;
            if (_ilkPoz) { _ilkPoz = false; IlkYer(); }      // yarış kurulurken konum henüz bilinmiyor olabilir
            if (Durum == YarisDurumu.Donus) { _sonPozZamani = _zaman; return; }      // çizgiye girene kadar yönü Yanasma verir
            Oto.OnKapali = _kaynak.OnKapali;
            Oto.Guncelle(_kaynak.Konum, _kaynak.YawDerece, IstenenHiz(), Serit, _zaman - _sonPozZamani);
            Oto.Tablo.Izle(_zaman, _kaynak.YawDerece, _surdu ? Oto.Donus : 0f);
            if (Oto.Yonu != _yonu) { _yonu = Oto.Yonu; Yan.Cevir(); }      // düz pistte geri dönünce sağ sol yer değişir
            _sonPozZamani = _zaman;
            Oyuncu.S = Oto.S + Ayarlar.ArabaIleri;
            Yan.Poz(Oto.Yan);
        }

        void CizgiyeGirdi()
        {
            Durum = YarisDurumu.GeriSayim; Yanas = null;
            Oto.Basla(_kaynak.Konum, _kaynak.YawDerece); Yerles(); _verimS = Oto.S; Yan.Sifirla(Oto.Yan); Oyuncu.D = Yan.D; _yonu = Oto.Yonu;
        }

        readonly IsaretBekcisi _bekci = new IsaretBekcisi(); bool _surdu;
        /// <summary>İşaret uzun süredir görünmüyor: oyun durdu, robot elle bir işarete götürülür.</summary>
        public bool Kor => _kaynak.Hazir && _bekci.Durdu;
        void RobotuSur(Girdi g, bool isler, float dt)
        {
            Yanas?.Izle(dt);
            bool sur = isler && g.Gaz && Takla <= 0f && (Durum == YarisDurumu.Yaris || (Durum == YarisDurumu.Bitti && Oto.S < Toplam));
            if (_kaynak.Hazir && _bekci.Kor && g.Gaz) { Yanas?.Sifirla(); ElleSurus.Sur(_kaynak, g.Cubuk, Oto.Tablo); return; }      // işaret kayıpsa elle çevirip bulsun
            if (Yanas != null)
            {
                if (!isler || !g.Gaz || !_kaynak.KonumVar) { Yanas.Birak(); _kaynak.Durdur(); }
                else { Yanas.Sur(dt); if (Yanas.Bitti) CizgiyeGirdi(); }
                _surdu = false; return;
            }
            _surdu = sur;
            if (!sur) { _kaynak.Durdur(); return; }
            float sol = Oto.Sol, sag = Oto.Sag;
            if (_kaynak.OnKapali) { float o = Mathf.Max(0f, (sol + sag) * 0.5f); sol -= o; sag -= o; }    // yalnız dönebilir
            _kaynak.Teker(sol, sag);
        }

        /// <summary>Gerçek hızın izin verilen hıza oranı. Robot yavaşsa rakipler de yavaşlar.</summary>
        float _takviyeYas = 9f;
        void VerimOlc(float dt, bool gaz)
        {
            float ds = Oto.S - _verimS; _verimS = Oto.S;
            float a = 1f - Mathf.Exp(-dt / 0.5f);
            OyuncuHizi = Mathf.Lerp(OyuncuHizi, ds / Mathf.Max(dt, 1e-4f), a);
            if (!gaz || Takla > 0f || Saat < 1.5f || Durum != YarisDurumu.Yaris || Oto.UcDonusu) return;
            // rakiplerin temposu yalnız takviyesiz sürüşten ölçülür: oyuncu hızlanırken rakip yavaşlamaz, fark robotun gerçek hızından gelir
            _takviyeYas = Guc > 0 ? 0f : _takviyeYas + dt;
            if (_takviyeYas < 1f) return;
            float oran = OyuncuHizi / Mathf.Max(0.05f, Pist.HizSiniri(Oto.S, IstenenHiz()));
            Verim = Mathf.Clamp(Mathf.Lerp(Verim, oran, 1f - Mathf.Exp(-dt / Ayarlar.VerimSure)), Ayarlar.VerimEnAz, Ayarlar.VerimEnCok);
        }

        void Topla()
        {
            for (int i = 0; i < Altinlar.Length; i++)
            {
                var (s, d) = Altinlar[i];
                int k = Mathf.RoundToInt((Oyuncu.S - s) / Pist.Boy);
                float f = k * Pist.Boy + s - Oyuncu.S;
                if (_altinTur[i] >= k || f < -Ayarlar.AltinYari || f > (MiknatisAcik ? 0.24f : Ayarlar.AltinYari) || !MiknatisAcik && Mathf.Abs(d - Oyuncu.D) > Ayarlar.AltinYana) continue;      // mıknatıs bütün şeritlerden çeker
                _altinTur[i] = k;
                AltinAl(Ayarlar.NitroAltin);
                Oldu?.Invoke(Olay.Altin, i);
            }
            for (int i = 0; i < Seritler.Length; i++)
            {
                var (s, d) = Seritler[i];
                int k = Mathf.RoundToInt((Oyuncu.S - s) / Pist.Boy);
                if (_seritTur[i] >= k || Mathf.Abs(k * Pist.Boy + s - Oyuncu.S) > Ayarlar.SeritBoy * 0.5f || Mathf.Abs(d - Oyuncu.D) > Ayarlar.SeritEn * 0.6f) continue;
                _seritTur[i] = k;
                _bedava = Mathf.Max(_bedava, Ayarlar.SeritNitro); _serit = Ayarlar.SeritNitro;
                Oldu?.Invoke(Olay.HizSeridi, i);
            }
            for (int i = 0; i < HalkaKapilar.Length; i++)
            {
                var (s, d) = HalkaKapilar[i];
                int k = Mathf.RoundToInt((Oyuncu.S - s) / Pist.Boy);
                if (_halkaTur[i] >= k || Mathf.Abs(k * Pist.Boy + s - Oyuncu.S) > Ayarlar.HalkaKapiBoyuna || Mathf.Abs(d - Oyuncu.D) > Ayarlar.HalkaKapiYana) continue;
                _halkaTur[i] = k;
                Altin += Ayarlar.HalkaKapiAltin;
                ToplananAltin += Ayarlar.HalkaKapiAltin;
                AltinHizi = Mathf.Min(1f, AltinHizi + (float)Ayarlar.HalkaKapiAltin / Ayarlar.AltinDolu);
                Depo = Mathf.Min(1f, Depo + Ayarlar.NitroAltin * Ayarlar.HalkaKapiAltin);
                _bedava = Mathf.Max(_bedava, Ayarlar.HalkaKapiNitro);
                Oldu?.Invoke(Olay.HalkaKapi, i);
            }
        }

        void Carpis(float dt)
        {
            if (_bagisik <= 0f)
                for (int i = 0; i < Engeller.Length; i++)
                {
                    float s = Engeller[i].s, d = EngelD(i);
                    float f = Mathf.Repeat(Oyuncu.S - s + Pist.Boy * 0.5f, Pist.Boy) - Pist.Boy * 0.5f;
                    if (Mathf.Abs(f) > Ayarlar.EngelBoyuna || Mathf.Abs(d - Oyuncu.D) > Ayarlar.EngelYana) continue;
                    if (KalkanAcik) { GucTur = GucTuru.Yok; GucKalan = 0f; _bagisik = 1f; Oldu?.Invoke(Olay.KalkanKorudu, i); break; }      // kalkan bir çarpmayı karşılar, robot durmaz
                    Takla = Ayarlar.EngelSure; _bagisik = Ayarlar.EngelSure + Ayarlar.EngelBagisik; _bedava = _serit = 0f;
                    CarpmaSayisi++; AltinHizi = 0f;
                    int dusen = Mathf.Min(Ayarlar.EngelAltin, Altin);
                    Altin -= dusen;
                    Oldu?.Invoke(Olay.Engel, i);
                    break;
                }
        }

        void SiraVeTur()
        {
            int sira = 1;
            for (int i = 0; i < Herkes.Length; i++)
            {
                bool onde = Herkes[i].S > Oyuncu.S + (_ondeydi[i] ? -0.05f : 0.05f);
                if (onde != _ondeydi[i]) { _ondeydi[i] = onde; Oldu?.Invoke(onde ? Olay.Gecildi : Olay.Gecti, i); }
                if (onde) sira++;
            }
            Sira = sira;
            while (TurSureleri.Count < TurSayisi && Oyuncu.S >= (TurSureleri.Count + 1) * Pist.Boy)
            {
                TurSureleri.Add(Saat - _turBas); _turBas = Saat;
                if (TurSureleri.Count < TurSayisi) Oldu?.Invoke(TurSureleri.Count == TurSayisi - 1 ? Olay.SonTur : Olay.Tur, TurSureleri.Count + 1);
            }
            if (Oyuncu.S < Toplam && Saat < Ayarlar.YarisUst) return;
            Oyuncu.BitisSuresi = Saat;
            if (Oyuncu.S >= Toplam) Kaydet(true);
            Durum = YarisDurumu.Bitti;
            Guc = 0; Takla = _serit = 0f;
            Oldu?.Invoke(Olay.Bitis, Sira);
        }

        /// <summary>En yakın hayaletle, hayalet yoksa en yakın rakiple fark, saniye. Artı: o önde.</summary>
        public (string ad, float sn) YakinFark()
        {
            Hayalet en = null;
            foreach (var h in Hayaletler) if (en == null || Mathf.Abs(h.S - Oyuncu.S) < Mathf.Abs(en.S - Oyuncu.S)) en = h;
            if (en != null) return (en.Ad, Saat - en.AnBul(Oyuncu.S));
            Yarisci y = null; float f = float.MaxValue;
            foreach (var r in Rakipler) { float m = Mathf.Abs(r.S - Oyuncu.S); if (m < f) { f = m; y = r; } }
            return (y.Ad, (y.S - Oyuncu.S) / Mathf.Max(0.15f, Pist.Boy / (Pist.TahminiTur(Ayarlar.HizNormal))));
        }

        /// <summary>Bitmemiş rakibin tahmini bitiş süresi.</summary>
        public float TahminiBitis(Yarisci r) => r.Bitirdi ? r.BitisSuresi : Saat + (Toplam - r.S) / Mathf.Max(0.1f, r.S / Mathf.Max(1f, Saat));
    }
}
