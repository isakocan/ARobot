using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Saha eğitiminin küçük adımları, sırasıyla.</summary>
    public enum EgitimAdimi { Far, Sur, Bak, Kule, Bolge, Mum, Izle, Foto, Isi, Portal, Diyapazon, Ses, Topla, Bekle, Teshis, Saklan, Cik, Yakala, Don }

    /// <summary>Ekranda o an parlatılacak yer.</summary>
    public enum EgitimVurgu { Yok, Joystick, Bakis, Far, Kullan, Defter, Foto, Baglam, Tilsim }

    /// <summary>
    /// SAHA EĞİTİMİ (simülasyon evinde, ~4 dk): robotu sürmekten yakalayıp teslim etmeye kadar bir işin tamamı, her adımda tek
    /// şey öğretilerek oynatılır. Varlık hep Karakoncolos'tur, robot hasar almaz, gerçek para kesilmez. Yazı oyuncunun elindeki
    /// kumandaya göre değişir, yol zeminde ışıkla gösterilir.
    /// </summary>
    public sealed partial class TurOyunu
    {
        public static readonly string[] EgitimBolumleri = { "SÜRÜŞ", "KULELER", "KANIT", "TEŞHİS", "YAKALAMA" };
        static readonly int[] AdimBolumu = { 0, 0, 0, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 3, 3, 4, 4, 4, 4 };
        const YaratikId EgitimVarligi = YaratikId.Karakoncolos;
        const int EgitimIlkKule = 1, EgitimBolgeKulesi = 2;

        public bool EgitimAktif => Aktif && Ayar != null && Ayar.SahaEgitimi;
        public EgitimAdimi EgitimAdim => _egAdim;
        public int EgitimBolumu => AdimBolumu[(int)_egAdim];
        /// <summary>İçinde bulunulan bölümün ne kadarı bitti (0–1).</summary>
        public float EgitimBolumOrani
        {
            get
            {
                int b = EgitimBolumu, n = 0;
                foreach (int x in AdimBolumu) if (x == b) n++;
                return ((int)_egAdim - Array.IndexOf(AdimBolumu, b)) / (float)n;
            }
        }
        /// <summary>Defterde bu adımda yapılacak iş bitti, kapatılabilir.</summary>
        public bool EgitimDefteriBitti => EgitimAktif && ((EgitimEnerjisi.HasValue && Cekirdek.Defter.IsaretGetir(EgitimEnerjisi.Value) == DefterIsareti.Var)
            || (_egAdim == EgitimAdimi.Teshis && Cekirdek.Defter.SeciliTeshis == EgitimVarligi));
        public EgitimVurgu Vurgu { get; private set; }
        /// <summary>Oyuncunun elindeki: 0 kumanda, 1 dokunmatik, 2 klavye (arayüz yazar).</summary>
        public int EgitimGirdi { get; set; } = 2;
        public bool DefterAcik { get; set; }
        /// <summary>Defterde bu adımda işaretlenecek enerji.</summary>
        public Enerji? EgitimEnerjisi => _egAdim == EgitimAdimi.Isi ? Enerji.Isi : _egAdim == EgitimAdimi.Ses ? Enerji.Ses : (Enerji?)null;
        /// <summary>Robotun gideceği yer ve oraya giden yol (deneme sürücüsü de bunu izler).</summary>
        public Vector2? EgitimHedefi { get; private set; }
        public IReadOnlyList<Vector2> YolNoktalari => _yolNoktalar;

        EgitimAdimi _egAdim;
        float _egSure, _egSayac, _egBelir;
        bool _egBakti;
        int _egMetinAnahtari = -1;

        static Vector2 IsaretYonu(int i) => new Vector2(Mathf.Sin(SimulasyonEv.DuvarIsaretleri[i].AciRad), Mathf.Cos(SimulasyonEv.DuvarIsaretleri[i].AciRad));
        static Vector2 IsaretOnu(int i, float uzak) => new Vector2(SimulasyonEv.DuvarIsaretleri[i].X, SimulasyonEv.DuvarIsaretleri[i].Z) + IsaretYonu(i) * uzak;

        void EgitimSifirla()
        {
            _egAdim = EgitimAdimi.Far;
            _egSure = _egSayac = _egBelir = 0f;
            _egBakti = false;
            _egMetinAnahtari = -1;
            EgitimHedefi = null;
            DefterAcik = false;
            Vurgu = EgitimVurgu.Yok;
        }

        void EgitimBolgesiKur()
        {
            _dinamikBolge = false;
            var m = SimulasyonEv.DuvarIsaretleri[EgitimBolgeKulesi];
            _bolgeKulesi = Kuleler.Find(x => x.Ad == m.Ad) ?? new Kule { Ad = m.Ad, Konum = new Vector2(m.X, m.Z), Normal = IsaretYonu(EgitimBolgeKulesi) };
            _bolge = IsaretOnu(EgitimBolgeKulesi, 1.15f);
        }

        void EgitimGec(EgitimAdimi adim)
        {
            _egAdim = adim;
            _egSure = _egSayac = _egBelir = 0f;
            _egBakti = false;
            Ses?.AdimTamam();
            Titresim?.Invoke(0.05f, 0.30f, 0.06f);
            if (adim == EgitimAdimi.Mum) YuvaSec(Slot.Tur(TurAleti.Mum), true);
            else if (adim == EgitimAdimi.Diyapazon) YuvaSec(Slot.Tur(TurAleti.Diyapazon), false);
            else if (adim == EgitimAdimi.Yakala)
            {
                YuvaSec(Slot.Yak(YakalamaAleti.Termos), false);
                if (!Robot.FarAcik) { Robot.FarAcik = true; Ses?.FarDegisti(true); }   // saklanırken sönen far geri yanar
            }
        }

        int YuvadaAra(Slot s) => Array.FindIndex(Slotlar, q => q.Dolu && q.Yakalama == s.Yakalama && q.Alet == s.Alet);

        /// <summary>Adımın gerektirdiği alet seçili yuvaya gelir. Oyuncu onu kaybettiyse (ver) yenisi konur.</summary>
        void YuvaSec(Slot s, bool ver)
        {
            int i = YuvadaAra(s);
            if (i < 0 && ver)
            {
                i = Mathf.Max(0, Array.FindIndex(Slotlar, q => !q.Dolu));
                Slotlar[i] = s;
            }
            if (i >= 0) _istenenSlot = i;
        }

        static string G(int girdi, string kumanda, string dokunma, string klavye) => girdi == 0 ? kumanda : girdi == 1 ? dokunma : klavye;

        /// <summary>Adımın ekrandaki tek ya da iki kısa cümlesi. alt: adımın içindeki durum.</summary>
        string EgitimMetni(int alt)
        {
            string T(string pad, string dokun, string tus) => G(EgitimGirdi, pad, dokun, tus);
            string B(params string[] c) => Dil.Birlestir(c);
            string kapiyiAc = T("A ile Kapı'yı aç.", "KAPI tuşuna dokun.", "Boşluk ile Kapı'yı aç.");
            string defteriAc = T("View tuşuyla defteri aç.", "DEFTER'e dokun.", "Tab ile defteri aç.");
            switch (_egAdim)
            {
                case EgitimAdimi.Far: return B("Ev karanlık.", T("X ile farı yak.", "FAR tuşuna dokun.", "F ile farı yak."));
                case EgitimAdimi.Sur: return B("Robot içerideki gözün.", T("RT ile ilerle, LT ile geri gel, sol çubukla dön.", "Soldaki çubukla sür.", "W A S D tuşlarıyla sür."));
                case EgitimAdimi.Bak:
                    return alt == 0 ? B("Kamera her yönü görür.", T("Sağ çubukla etrafına bak.", "Ekranın ortasını kaydırıp etrafına bak.", "Q ve E ile ya da fareyle sürükleyip etrafına bak."))
                                    : B(T("B ile önüne dön.", "ORTAYA DÖN'e dokun.", "R ile önüne dön."));
                case EgitimAdimi.Kule: return B("Duvardaki pirinç kuleler robotun sinyalini taşır.", "Yerdeki ışıkları izle, ilk kuleye yaklaş.");
                case EgitimAdimi.Bolge: return B("Sol üstteki Tılsım varlığa yaklaştıkça parlar.", "Işıkları izle, en parlak olduğu köşeyi bul.");
                case EgitimAdimi.Mum: return B("Varlık bu köşede dolaşıyor.", T("A ile önüne mum bırak.", "KULLAN ile önüne mum bırak.", "Boşluk ile önüne mum bırak."));
                case EgitimAdimi.Izle:
                    return alt == 0 ? B("Dibinde durursan kendini göstermez.", "Biraz geri çekil.")
                         : alt == 2 ? B("Çok uzaklaştın.", "Mumu görebileceğin kadar yaklaş.")
                         : B("Şimdi gözün mumda olsun.");
                case EgitimAdimi.Foto:
                    return alt == 1 ? B("Güzel kare.", "Şirket her net fotoğraf için öder.")
                         : alt == 2 ? B("Varlık kadrajda değil, ona dön.")
                         : B("İşte orada!", T("Y ile fotoğrafını çek.", "FOTO ile fotoğrafını çek.", "C ile fotoğrafını çek."));
                case EgitimAdimi.Isi:
                    return alt == 0 ? B("Mum buz gibi söndü, enerjilerinden biri Isı.", defteriAc)
                         : alt == 1 ? B("Isı satırını DOĞRULANDI yap.")
                         : B("Uymayan dört tür elendi.", "Defteri kapat.");
                case EgitimAdimi.Portal:
                    return alt == 0 ? B("Altı şüpheli kaldı, yeni alet gerek.", "Mavi ışıkları izle, Kapı'ya dön.")
                         : alt == 1 ? B("Kapı'nın yanı güvenlidir.", kapiyiAc)
                         : B("Portal parayla açılır, pili de yeniler.", "DİYAPAZON ve TERMOS'u seç, sonra portalı aç.");
                case EgitimAdimi.Diyapazon:
                    return alt == 0 ? B("Varlığın köşesine geri dön.")
                         : alt == 1 ? B(T("A ile diyapazonu önüne bırak.", "KULLAN ile diyapazonu önüne bırak.", "Boşluk ile diyapazonu önüne bırak."))
                         : alt == 2 ? B("Dibinde durursan kendini göstermez.", "Biraz geri çekil.")
                         : alt == 3 ? B("Çok uzaklaştın.", "Diyapazonu duyabileceğin kadar yaklaş.")
                         : B("Şimdi sessizce dinle.");
                case EgitimAdimi.Ses:
                    return alt == 0 ? B("Diyapazon kendi kendine çınladı, enerjilerinden biri de Ses.", defteriAc)
                         : alt == 1 ? B("Ses satırını DOĞRULANDI yap.")
                         : B("Üç şüpheli kaldı.", "Defteri kapat.");
                case EgitimAdimi.Topla:
                    return alt == 0 ? B("İçeride kalan eşyanın parası hesabından kesilir.", "Diyapazonun yanına git.")
                         : B(T("A ile diyapazonu geri al.", "AL ile diyapazonu geri al.", "Boşluk ile diyapazonu geri al."));
                case EgitimAdimi.Bekle:
                    return alt == 0 ? B("Varlığın köşesine yaklaş.")
                         : B("Kalan üç türü huyları ayırır.", "Hiç kıpırdama, camı ve evin sesini izle.");
                case EgitimAdimi.Teshis:
                    return alt == 0 ? B("Ev sustu, camı buğu bastı.", defteriAc)
                         : alt == 1 ? B("KİTAP sayfalarında kalan üç türün huyunu oku.", "Buğu bırakanı bul ve adına dokunup teşhis et.")
                         : alt == 2 ? B("Doğru.", $"Doğru teşhis iş sonunda {Ilerleme.TeshisUcreti} SK eder, defteri kapat.")
                         : alt == 3 ? B("Dullahan nal sesiyle gelir, camı buğulamaz.", "Tekrar düşün.")
                         : alt == 4 ? B("Lampad sıcaktır, mumu söndürmez, harlatır.", "Tekrar düşün.")
                         : B("O tür bulduğun kanıtlara uymuyor.", "Tekrar düşün.");
                case EgitimAdimi.Saklan:
                    return alt == 0 ? B("Kızdı, üstüne geliyor!", "Işıkları izle, kulenin dibine gir.")
                         : B(T("A ile kulenin sinyaline saklan.", "SAKLAN'a dokun.", "Boşluk ile kulenin sinyaline saklan."));
                case EgitimAdimi.Cik:
                    return alt == 0 ? B("Kule sinyali robotu örter.", "Varlık burada seni bulamaz.")
                         : B("Uzaklaştı.", T("A ile saklandığın yerden çık.", "ÇIK'a dokun.", "Boşluk ile saklandığın yerden çık."));
                case EgitimAdimi.Yakala:
                    return alt == 4 ? B("Termos elinden fırladı.", "Yanına git ve geri al.")
                         : alt == 3 ? B("Termos doldu, şimdi bırak!")
                         : alt == 2 ? B("Bırakma.", "Adınla seslenirse sakın kıpırdama.")
                         : alt == 0 ? B("Soğuk varlığı Termos tutar.", T("LB ve RB ile Termos'u seç.", "Termos'un yuvasına dokun.", "1, 2, 3 ile Termos'u seç."))
                         : B("Soğuk varlığı Termos tutar.", T("Yaklaş ve A'ya basılı tut.", "Yaklaş ve BASILI TUT tuşunu bırakma.", "Yaklaş ve Boşluk'a basılı tut."));
                default:
                    return alt == 0 ? B("Yakaladın! Robot içeride kalırsa hepsi gider.", "Mavi ışıkları izle, Kapı'ya dön.")
                         : alt == 1 ? B(kapiyiAc)
                         : B("İŞİ BİTİR'e bas.", "Varlık ve film ancak teslim edilince para eder.");
            }
        }

        void SahaEgitimiGuncelle(Vector2 p, float dt)
        {
            _egSure += dt;
            var bas = _egAdim;
            int alt = 0;
            Vector2? hedef = null;
            var vurgu = EgitimVurgu.Yok;
            float dBolge = Vector2.Distance(p, _bolge);
            bool kapida = YakinKule != null && YakinKule.Kapi;
            float ilgi = 0.15f;
            if (Aktor != null) Aktor.Kalici = false;

            switch (_egAdim)
            {
                case EgitimAdimi.Far:
                    vurgu = EgitimVurgu.Far;
                    if (!Robot.FarAcik) break;
                    Bildir("Far pil yer. Kimi varlığı kızdırır, kimini kaçırır.", 5f);
                    EgitimGec(EgitimAdimi.Sur);
                    break;
                case EgitimAdimi.Sur:
                    vurgu = EgitimVurgu.Joystick;
                    _egSayac += Mathf.Abs(Kaynak.Hiz) * dt;
                    if (_egSayac > 0.8f) EgitimGec(EgitimAdimi.Bak);
                    break;
                case EgitimAdimi.Bak:
                {
                    float bakis = Kaynak is SimulasyonKaynagi s ? Mathf.Abs(s.BakisYaw) : 0f;
                    if (bakis > 35f) _egBakti = true;
                    alt = _egBakti ? 1 : 0;
                    vurgu = EgitimVurgu.Bakis;
                    if ((_egBakti && bakis < 10f) || _egSure > 30f) EgitimGec(EgitimAdimi.Kule);
                    break;
                }
                case EgitimAdimi.Kule:
                {
                    var m = SimulasyonEv.DuvarIsaretleri[EgitimIlkKule];
                    hedef = IsaretOnu(EgitimIlkKule, 0.95f);
                    if (Vector2.Distance(p, new Vector2(m.X, m.Z)) < 1.65f && Kuleler.Exists(k => k.Ad == m.Ad))
                    {
                        Bildir("Kule bağlandı. Kulelerden uzaklaştıkça sinyal zayıflar.", 5f);
                        EgitimGec(EgitimAdimi.Bolge);
                    }
                    break;
                }
                case EgitimAdimi.Bolge:
                    hedef = _bolge;
                    vurgu = EgitimVurgu.Tilsim;
                    if (dBolge < 1.15f) EgitimGec(EgitimAdimi.Mum);
                    break;
                case EgitimAdimi.Mum:
                    vurgu = EgitimVurgu.Kullan;
                    if (YerdeAra(TurAleti.Mum) != null) EgitimGec(EgitimAdimi.Izle);
                    else if (YuvadaAra(Slot.Tur(TurAleti.Mum)) < 0) YuvaSec(Slot.Tur(TurAleti.Mum), true);
                    break;
                case EgitimAdimi.Izle:
                {
                    var mum = YerdeAra(TurAleti.Mum);
                    if (mum == null) { EgitimGec(EgitimAdimi.Mum); break; }
                    float d = Vector2.Distance(p, new Vector2(mum.Konum.x, mum.Konum.z));
                    alt = d < 0.90f ? 0 : d > 2.2f ? 2 : 1;
                    if (alt == 0) vurgu = EgitimVurgu.Joystick;
                    if (!mum.Sondu && !mum.GercekTepkiAldi) break;
                    alt = 1;
                    _egSayac += dt;
                    if (_egSayac > 1.3f) EgitimGec(EgitimAdimi.Foto);
                    break;
                }
                case EgitimAdimi.Foto:
                    ilgi = 0.5f;   // toparlanmış hayalet, gözleri yanar
                    EgitimBelirt(false, dt);
                    vurgu = EgitimVurgu.Foto;
                    if (_fotoSayisi > 0)
                    {
                        alt = 1;
                        vurgu = EgitimVurgu.Yok;
                        _egSayac += dt;
                    }
                    else if (Aktor.Gorunur && !Aktor.EkranIcinde) alt = 2;
                    if (_egSayac <= 2.8f && _egSure <= 26f) break;
                    Aktor.Kac(999f);
                    EgitimGec(EgitimAdimi.Isi);
                    break;
                case EgitimAdimi.Isi:
                case EgitimAdimi.Ses:
                {
                    bool isaretli = Cekirdek.Defter.IsaretGetir(EgitimEnerjisi.Value) == DefterIsareti.Var;
                    alt = isaretli ? 2 : DefterAcik ? 1 : 0;
                    if (!DefterAcik) vurgu = EgitimVurgu.Defter;
                    if (isaretli && !DefterAcik) EgitimGec(_egAdim == EgitimAdimi.Isi ? EgitimAdimi.Portal : EgitimAdimi.Topla);
                    break;
                }
                case EgitimAdimi.Portal:
                    alt = KapiAcik ? 2 : kapida ? 1 : 0;
                    hedef = IsaretOnu(0, 0.50f);
                    if (alt == 1) vurgu = EgitimVurgu.Baglam;
                    if (_portalSayisi > 0 && !KapiAcik && YuvadaAra(Slot.Tur(TurAleti.Diyapazon)) >= 0 && YuvadaAra(Slot.Yak(YakalamaAleti.Termos)) >= 0)
                        EgitimGec(EgitimAdimi.Diyapazon);
                    break;
                case EgitimAdimi.Diyapazon:
                {
                    var dy = YerdeAra(TurAleti.Diyapazon);
                    if (dy == null)
                    {
                        if (YuvadaAra(Slot.Tur(TurAleti.Diyapazon)) < 0) YuvaSec(Slot.Tur(TurAleti.Diyapazon), true);
                        alt = dBolge > 1.2f ? 0 : 1;
                        if (alt == 0) hedef = _bolge; else vurgu = EgitimVurgu.Kullan;
                        break;
                    }
                    float d = Vector2.Distance(p, new Vector2(dy.Konum.x, dy.Konum.z));
                    alt = d < 0.90f ? 2 : d > 2.2f ? 3 : 4;
                    if (alt == 2) vurgu = EgitimVurgu.Joystick;
                    if (!dy.Denemeler.Contains("gerçek tepki")) break;
                    alt = 4;
                    _egSayac += dt;
                    if (_egSayac > 2.6f) EgitimGec(EgitimAdimi.Ses);
                    break;
                }
                case EgitimAdimi.Topla:
                {
                    var dy = YerdeAra(TurAleti.Diyapazon);
                    if (dy == null) { EgitimGec(EgitimAdimi.Bekle); break; }
                    alt = BaglamTusu == "AL" ? 1 : 0;
                    if (alt == 1) vurgu = EgitimVurgu.Baglam;
                    break;
                }
                case EgitimAdimi.Bekle:
                    alt = dBolge > 1.6f ? 0 : 1;
                    if (alt == 0) hedef = _bolge;
                    if (Buz01 > 0.30f) _egSayac += dt;
                    if (_egSayac > 2.6f) EgitimGec(EgitimAdimi.Teshis);
                    break;
                case EgitimAdimi.Teshis:
                {
                    var t = Cekirdek.Defter.SeciliTeshis;
                    alt = !t.HasValue ? (DefterAcik ? 1 : 0) : t == EgitimVarligi ? 2 : t == YaratikId.Dullahan ? 3 : t == YaratikId.Lampad ? 4 : 5;
                    if (!DefterAcik) vurgu = EgitimVurgu.Defter;
                    if (t == EgitimVarligi && !DefterAcik) EgitimGec(EgitimAdimi.Saklan);
                    break;
                }
                case EgitimAdimi.Saklan:
                    ilgi = 0.95f;
                    EgitimBelirt(true, dt);
                    alt = BaglamTusu == "SAKLAN" ? 1 : 0;
                    if (alt == 1) vurgu = EgitimVurgu.Baglam; else hedef = IsaretOnu(EgitimBolgeKulesi, 0.50f);
                    if (Saklaniyor) EgitimGec(EgitimAdimi.Cik);
                    break;
                case EgitimAdimi.Cik:
                    alt = _egSure < 3.2f ? 0 : 1;
                    if (alt == 1) vurgu = EgitimVurgu.Baglam;
                    if (!Saklaniyor) EgitimGec(EgitimAdimi.Yakala);
                    break;
                case EgitimAdimi.Yakala:
                {
                    if (_yakalandi) { EgitimGec(EgitimAdimi.Don); break; }
                    ilgi = 0.6f;
                    bool yerde = Yerdekiler.Exists(y => y.Dustu);
                    if (YuvadaAra(Slot.Yak(YakalamaAleti.Termos)) >= 0) EgitimBelirt(false, dt);
                    else if (!yerde) YuvaSec(Slot.Yak(YakalamaAleti.Termos), true);
                    alt = yerde ? 4 : YakalamaDurum == YakalamaDurumu.KapatmaPenceresi ? 3 : YakalamaDurum == YakalamaDurumu.Aktif ? 2 : SeciliYakalama < 0 ? 0 : 1;
                    vurgu = alt == 4 ? (BaglamTusu == "AL" ? EgitimVurgu.Baglam : EgitimVurgu.Yok) : alt == 3 ? EgitimVurgu.Yok : EgitimVurgu.Kullan;
                    break;
                }
                case EgitimAdimi.Don:
                    alt = KapiAcik ? 2 : kapida ? 1 : 0;
                    hedef = IsaretOnu(0, 0.50f);
                    if (alt == 1) vurgu = EgitimVurgu.Baglam;
                    break;
            }
            _ilgi = ilgi;
            Vurgu = vurgu;
            EgitimHedefi = hedef.HasValue && Vector2.Distance(p, hedef.Value) > 0.45f && !KapiAcik ? hedef : null;

            if (_egAdim != bas) return;   // yeni adımın metni bir sonraki karede, kendi durumuyla yazılır
            int anahtar = (((int)_egAdim * 8 + alt) * 4 + EgitimGirdi) * 2 + (Dil.Ingilizce ? 1 : 0);
            if (_egMetinAnahtari == anahtar) return;
            _egMetinAnahtari = anahtar;
            GorevAyarla(EgitimMetni(alt));
        }

        YerAleti YerdeAra(TurAleti a) => Yerdekiler.Find(y => !y.Dustu && !y.Calinti && y.Tur == a);

        /// <summary>Varlık bu adımda görünür kalır, kaybolduysa kısa süre sonra yeniden belirir.</summary>
        void EgitimBelirt(bool saldir, float dt)
        {
            if (Aktor == null) return;
            Aktor.Kalici = Aktor.Durum == YaratikAktor.Hal.Geziyor;
            if (Aktor.Durum != YaratikAktor.Hal.Gizli) { _egBelir = saldir ? 5f : 2.2f; return; }
            _egBelir -= dt;
            if (_egBelir > 0f) return;
            _egBelir = 0.6f;
            if (!EgitimYerineKoy(saldir)) return;
            SesYonu(Aktor.Konum2, out float pan, out bool arkada);
            Ses?.YaratikBelirdi(saldir, pan, arkada);
            Ses?.YaratikSesiCal(Yaratik.Id, saldir ? 0.9f : 0.55f, pan, arkada);
        }

        static readonly float[] EgitimAcilari = { 0f, 14f, -14f, 28f, -28f, 42f, -42f, 65f, -65f, 100f, -100f, 140f, -140f, 180f };
        static readonly float[] EgitimUzakliklari = { 1.35f, 1.15f, 1.55f, 0.95f };

        bool EgitimYerineKoy(bool saldir)
        {
            var p = Kaynak.Konum;
            if (Aktor.Belir(p, Kaynak.Yaw, _bolge, saldir)) return true;
            // Derinlik haritası daha dolmadıysa yer evin planından seçilir: eğitim beklemez
            foreach (float a in EgitimAcilari)
                foreach (float u in EgitimUzakliklari)
                {
                    float r = (Kaynak.Yaw + a) * Mathf.Deg2Rad;
                    var c = p + new Vector2(Mathf.Sin(r), Mathf.Cos(r)) * u;
                    if (!EvdeDuzAcik(p, c)) continue;
                    Aktor.EgitimdeBelir(c, p, saldir);
                    return true;
                }
            return false;
        }

        /// <summary>Eğitimde tuş yalnız işe yaradığı adımda çıkar: oyuncu yanlış yere sapmaz.</summary>
        string EgitimBaglami(string tus) => tus switch
        {
            "KAPI" => _egAdim == EgitimAdimi.Portal || _egAdim == EgitimAdimi.Don ? tus : "",
            "SAKLAN" => _egAdim == EgitimAdimi.Saklan ? tus : "",
            "AL" => _egAdim == EgitimAdimi.Topla || (YakinAlet != null && YakinAlet.Dustu) ? tus : "",
            _ => tus,
        };

        /// <summary>Eğitim sonunda gösterilen örnek hesap: aynı iş gerçekte ne getirir, robot dönmeseydi ne kalırdı.</summary>
        public List<(string ad, int tutar)> EgitimHesabi(out int net, out int donmeseydi)
        {
            int portal = Ilerleme.PortalUcreti * Mathf.Max(1, _portalSayisi), mum = Ilerleme.TurFiyati(TurAleti.Mum);
            var l = new List<(string, int)> { ("Teşhis ücreti", Ilerleme.TeshisUcreti), ("Varlık teslimi", Ilerleme.TeslimUcreti) };
            if (_fotoGeliri > 0) l.Add(($"Fotoğraf ({_fotoSayisi})", _fotoGeliri));
            if (portal > 0) l.Add(($"Portal ({Mathf.Max(1, _portalSayisi)})", -portal));
            l.Add((TurAdi(TurAleti.Mum), -mum));
            net = 0;
            foreach (var (_, t) in l) net += t;
            donmeseydi = Ilerleme.TeshisUcreti - portal - mum - Ilerleme.SigortaPrimi - Ilerleme.TurFiyati(TurAleti.Diyapazon) - Ilerleme.YakalamaFiyati(YakalamaAleti.Termos);
            return l;
        }

        // ------------------------------------------------------------ simülasyon evinde yol: 20 cm ızgara, sonra düz görüşle kısaltma
        const float IzgAdim = 0.20f, IzgX0 = -4.30f, IzgZ0 = 0.15f;
        const int IzgEn = 44, IzgBoy = 37;
        readonly int[] _izgOnce = new int[IzgEn * IzgBoy];
        readonly Queue<int> _izgSira = new Queue<int>();
        readonly List<Vector2> _izgYol = new List<Vector2>();
        static readonly (int x, int z)[] IzgKomsu = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

        static Vector2 IzgYer(int i) => new Vector2(IzgX0 + i % IzgEn * IzgAdim, IzgZ0 + i / IzgEn * IzgAdim);

        int IzgEnYakin(Vector2 c)
        {
            int cx = Mathf.RoundToInt((c.x - IzgX0) / IzgAdim), cz = Mathf.RoundToInt((c.y - IzgZ0) / IzgAdim), en = -1;
            float k = 99f;
            for (int dz = -3; dz <= 3; dz++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= IzgEn || z >= IzgBoy) continue;
                    int i = z * IzgEn + x;
                    float d = (IzgYer(i) - c).sqrMagnitude;
                    if (d < k && Ev.AcikZeminMi(IzgYer(i))) { k = d; en = i; }
                }
            return en;
        }

        bool EvdeDuzAcik(Vector2 a, Vector2 b)
        {
            float uz = Vector2.Distance(a, b);
            for (float t = 0.10f; t < uz; t += 0.07f) if (!Ev.AcikZeminMi(Vector2.Lerp(a, b, t / uz))) return false;
            return Ev.AcikZeminMi(b);
        }

        bool EvdeYolBul(Vector2 bas, Vector2 son, List<Vector2> cikis)
        {
            cikis.Clear();
            if (EvdeDuzAcik(bas, son)) { cikis.Add(bas); cikis.Add(son); return true; }
            int a = IzgEnYakin(bas), b = IzgEnYakin(son);
            if (a < 0 || b < 0) return false;
            // Hedeften robota doğru aranır: önceki hücre zinciri robottan hedefe okunur
            for (int i = 0; i < _izgOnce.Length; i++) _izgOnce[i] = -1;
            _izgSira.Clear();
            _izgSira.Enqueue(b);
            _izgOnce[b] = b;
            while (_izgSira.Count > 0 && _izgOnce[a] < 0)
            {
                int u = _izgSira.Dequeue(), ux = u % IzgEn, uz = u / IzgEn;
                foreach (var (dx, dz) in IzgKomsu)
                {
                    int x = ux + dx, z = uz + dz;
                    if (x < 0 || z < 0 || x >= IzgEn || z >= IzgBoy) continue;
                    int v = z * IzgEn + x;
                    if (_izgOnce[v] >= 0 || !Ev.AcikZeminMi(IzgYer(v))) continue;
                    _izgOnce[v] = u;
                    _izgSira.Enqueue(v);
                }
            }
            if (_izgOnce[a] < 0) return false;
            _izgYol.Clear();
            _izgYol.Add(bas);
            for (int i = a; ; i = _izgOnce[i]) { _izgYol.Add(IzgYer(i)); if (i == b) break; }
            _izgYol.Add(son);
            int n = 0;
            cikis.Add(_izgYol[0]);
            while (n < _izgYol.Count - 1)
            {
                int j = _izgYol.Count - 1;
                while (j > n + 1 && !EvdeDuzAcik(_izgYol[n], _izgYol[j])) j--;
                cikis.Add(_izgYol[j]);
                n = j;
            }
            return true;
        }
    }
}
