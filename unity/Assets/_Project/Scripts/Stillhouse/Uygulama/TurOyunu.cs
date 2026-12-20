using System;
using System.Collections.Generic;
using ARaki.AR;
using ARaki.Robot;
using UnityEngine;

namespace ARaki.Stillhouse
{
    public sealed class TurAyari
    {
        public OyunAsamasi Asama = OyunAsamasi.Tespit;
        public int Zorluk = 1;
        public YaratikId? Sabit;
        public bool Egitim;
        public bool KuleKurulum;
        public bool YakalamaIsi;
        public bool SonIs;
        public bool SahaEgitimi;
        /// <summary>İşin dosyası: evin o geceki hâli, varlığın ruh hali, müşterinin ricası. Eğitimde ve kurulumda boştur.</summary>
        public IsDosyasi Dosya;
        public Slot[] Yukleme = new Slot[3];
    }

    /// <summary>Robotun taşıdığı eşya (3 slot): tür aleti ya da yakalama aleti. Tuz birkaç kez dökülür.</summary>
    [Serializable]
    public struct Slot
    {
        public bool Dolu;
        public bool Yakalama;
        public int Alet;      // TurAleti ya da YakalamaAleti
        public int Kalan;     // tuz: kalan dökme
        public float Omur;    // yarısı yanmış mum geri alınınca kalan süresi (0 = yeni)

        public static Slot Tur(TurAleti a) => new Slot { Dolu = true, Alet = (int)a, Kalan = a == TurAleti.Tuz ? (Ilerleme.Var("tuz_kese") ? 5 : 3) : 1 };
        public static Slot Yak(YakalamaAleti a) => new Slot { Dolu = true, Yakalama = true, Alet = (int)a, Kalan = 1 };
        public string Ad => !Dolu ? "" : Yakalama ? TurOyunu.YakalamaAdi((YakalamaAleti)Alet) : TurOyunu.TurAdi((TurAleti)Alet);
    }

    public sealed class Kule
    {
        public string Ad;
        public Vector2 Konum;
        public Vector2 Normal;     // duvardan odaya doğru
        public bool Kapi;
        public bool Kalibre;
        public bool Kirik;
        public float KirilmaZamani;
        public KuleGorseli Gorsel;
        public Vector2 Onu => Konum + Normal * 0.35f;

        /// <summary>
        /// Kulenin çizimi haritadaki yerine robotun gösterilen konumuyla aynı hızda yaklaşır: harita ince ayarı ekranda
        /// titreme gibi görünmez. Büyük düzeltmede (25 cm) beklemeden yerine geçer.
        /// </summary>
        public void GorselYerlestir(float dt, bool hareket)
        {
            if (Gorsel == null) return;
            var t = Gorsel.transform;
            var yer = new Vector3(Konum.x, 0f, Konum.y);
            var yon = Quaternion.LookRotation(new Vector3(Normal.x, 0f, Normal.y));
            if (t.position == yer && t.rotation == yon) return;
            float k = 1f - Mathf.Exp(-(hareket ? 10f : 3.3f) * dt);
            bool atla = dt <= 0f || (t.position - yer).sqrMagnitude > 0.0625f;
            t.SetPositionAndRotation(atla ? yer : Vector3.Lerp(t.position, yer, k), atla ? yon : Quaternion.Slerp(t.rotation, yon, k));
        }
    }

    /// <summary>
    /// Bir Stillhouse turu: Kapı'dan çık, Tılsım/termometre/telsizle bölgeyi sez, tür aletini bırak, uzaklaşıp izle,
    /// deftere işaretle, teşhis koy (yakalama işinde yakala), batarya bitmeden Kapı'ya dön. Yaratık sese, ışığa,
    /// hareketsizliğe kendi huyuyla tepki verir, saldırır, robot hasar alır. Kulede saklanılır. Taşma'dan sonra
    /// yaratıklar uyanıktır, kuleleri kırar ve turda bir kez kendine özel uyanık olayını yapar.
    /// </summary>
    public sealed partial class TurOyunu : MonoBehaviour
    {
        // ------------------------------------------------------------ bağlantılar (uygulama kurar)
        public IOyunKaynagi Kaynak;
        public SimulasyonEv Ev;
        public DerinlikGorunurlukSistemi Derinlik;
        public StillhouseSesKontrol Ses;
        public RealRobotLink Link;
        public StillhouseOyunYonetici Cekirdek;
        public List<Kule> Kuleler = new List<Kule>();

        public TurAyari Ayar { get; private set; }
        public bool Aktif { get; private set; }
        public bool Bitti { get; private set; }
        public KayitliRapor Rapor { get; private set; }
        public RobotDurumu Robot => Cekirdek.Robot;
        public YaratikVerisi Yaratik => Cekirdek.AktifYaratik;
        public Slot[] Slotlar = new Slot[3];
        /// <summary>Robotun bu turda gerçekten geçtiği yol ağı.</summary>
        public readonly GecilenYol Yol = new GecilenYol();

        // Sensörler ve ekran etkileri (arayüz okur)
        public float Tilsim01 { get; private set; }
        public float Sicaklik { get; private set; } = 21.5f;
        public float TelsizSeviye { get; private set; }
        public float Sinyal01 { get; private set; } = 1f;
        public float Parazit01 { get; private set; }
        public float Buz01 { get; private set; }
        public float Kamasma01 { get; private set; }
        public float Karanlik01 { get; private set; }
        /// <summary>Dullahan'ı plağa kaydederken soğuğu ve paraziti görüntüyü neredeyse tamamen karartır (oyun-wiki.md).</summary>
        public float KayitKarartma01 { get; private set; }
        public float Statik01 { get; private set; }
        public float Sarsinti { get; private set; }
        public float ArkaTehlike01 { get; private set; }
        public float ArkaTehlikeYon { get; private set; }
        public float FarTitreme01 { get; private set; }
        public float Hiz01 { get; private set; }
        public bool Hareket { get; private set; }
        public bool Saklaniyor { get; private set; }
        public bool KapiGuvenli => YakinKule != null && YakinKule.Kapi && !Robot.Bozuldu;
        public bool Guvende => Saklaniyor || KapiGuvenli;
        public bool KapiAcik { get; set; }
        public event Action HaptikGuclu;
        public float TamirIlerleme { get; private set; }
        public Kule YakinKule { get; private set; }
        public YerAleti YakinAlet { get; private set; }
        public string BaglamTusu { get; private set; } = "";
        public string Gorev { get; private set; } = "";
        public float GorevDegisimZamani { get; private set; } = -20f;
        public string Bildirim { get; private set; } = "";
        public float BildirimZamani { get; private set; } = -10f;
        public bool UyanikTur { get; private set; }
        public float TurSuresi { get; private set; }
        public int SeciliYakalama { get; private set; } = -1;   // hazırlanan yakalama aleti slotu
        /// <summary>Alet elden fırlayınca tuş bırakılana kadar sayılmaz: sıradaki alet yanlışlıkla çalışmasın.</summary>
        public bool YakalamaBasili
        {
            get => _yakBasili;
            set { if (!value) _birakBekle = false; _yakBasili = value && !_birakBekle; }
        }
        bool _yakBasili, _birakBekle;
        public float YakalamaSoguma { get; private set; }
        /// <summary>Robot bozulalı kaç saniye oldu (0 = sağlam). Uygulama kısa çöküşten sonra turu bitirir.</summary>
        public float BozulmaSuresi => _bozulduIslendi ? Mathf.Max(0.001f, TurSuresi - _bozulmaZamani) : 0f;
        /// <summary>Yerden alınan yakalama aletinin yuvası: arayüz o yuvayı seçer (tek okuma).</summary>
        public int IstenenSlot { get { int i = _istenenSlot; _istenenSlot = -1; return i; } }
        int _istenenSlot = -1;
        float _bozulmaZamani;

        public sealed class FotoKaydi
        {
            public Texture2D Doku;
            public string Baslik;
            public string Detay;
            public int Odul;
            public bool Tehlike;
            public bool Gecerli;
            public float Zaman;
        }

        public readonly List<YerAleti> Yerdekiler = new List<YerAleti>();
        public readonly List<FotoKaydi> Fotograflar = new List<FotoKaydi>();
        public event Action<FotoKaydi> FotoCekildi;
        public int FotoSayisi => _fotoSayisi;
        public int FotoGeliri => _fotoGeliri;
        public YaratikAktor Aktor { get; private set; }
        readonly List<YaratikAktor> _kopyalar = new List<YaratikAktor>();

        // İç durum
        public const int MaksFoto = 3;
        Kule _bolgeKulesi;
        Vector2 _bolge;
        bool _dinamikBolge;
        int _kesfedilenKuleSayisi;
        int _beklenenKuleSayisi;
        float _sonKesif;
        static readonly Vector2 BolgeYok = new Vector2(999f, 999f);
        /// <summary>Yaratık gözden kaybolunca en az bu kadar saniye pusuya dönmez (16 Ara turunda 0,1 sn sonra dibinde belirip vurmuştu).</summary>
        const float PusuArasi = 5f;
        float _gizliGecen = 99f;
        float _ilgi, _bekleme, _hareketsiz, _sonCizirti, _sonGorunme, _foto, _tasmaZamani = -1f, _uyanikZamani = -1f;
        float _nefesArasi, _gorunmeSayaci, _hasarKorumasi, _farAcikSure, _sonFarAcmaZamani = -10f, _sonFotoZamani = -10f, _yakalamaItme;
        bool _tasmaOldu, _uyanikOldu, _kuleKirildi, _sonIsKalibre, _kopyaYakin, _yakalamaBasiliOnceki, _cagriBekliyor;
        bool _saklanmaGoruldu, _pilUyari20, _pilUyari10, _changelingDondu, _bosYakalamaUyarildi, _bozulduIslendi;
        float _cagriSaat, _cagriLutfu, _itmeUyari, _olayBitis, _sonAlevHasar = -10f, _sonSinyalUyari = -10f, _sonFrenSes = -10f, _gicirtiSayaci = 18f, _kopyaOmur, _kesikBasSure;
        string _olay = "";
        bool _frenAbone;
        bool _ilkKuleBulundu;        // yaratık, sesleri ve olaylar ilk Sinyal Kulesi bulunmadan başlamaz
        int _egitimAdim;
        bool _tekKuleUyarildi;
        Vector2 _sonJoy, _sonHamJoy;
        readonly Queue<(float t, Vector2 j)> _gecikme = new Queue<(float, Vector2)>();
        readonly List<string> _olaylar = new List<string>();
        int _portalSayisi, _portalGideri, _portalAvans, _kapiTamirGideri, _kapiTamirAvans, _fotoSayisi, _fotoGeliri;
        int _sonSimBolgeIdx = -1;
        string _sonKuleBolgeAd = "";
        YaratikId? _sonYaratik;
        bool _yakalandi, _yakalamaDenendi;
        System.Random _rng = new System.Random();
        Transform _efektKok;
        StillhouseVarliklar V => StillhouseGorsel.V;

        public float Kalan01 => Robot != null ? Robot.Batarya : 0f;
        public float Ilgi01 => Mathf.Clamp01(_ilgi);

        // ------------------------------------------------------------ adlar
        public static string TurAdi(TurAleti a) => a switch
        {
            TurAleti.Tuz => "TUZ", TurAleti.Diyapazon => "DİYAPAZON", TurAleti.Mum => "MUM", TurAleti.Prizma => "PRİZMA", _ => "AMPUL"
        };
        public static string YakalamaAdi(YakalamaAleti a) => a switch
        {
            YakalamaAleti.CamFanus => "CAM FANUS", YakalamaAleti.Gramofon => "GRAMOFON", YakalamaAleti.Termos => "TERMOS", YakalamaAleti.Ayna => "AYNA", _ => "LEYDEN"
        };
        public static string EnerjiAdi(Enerji e) => e switch
        {
            Enerji.Madde => "Madde", Enerji.Ses => "Ses", Enerji.Isi => "Isı", Enerji.Isik => "Işık", _ => "Elektrik"
        };
        public static string TurIpucu(TurAleti a) => a switch
        {
            TurAleti.Tuz => "Yere dök · iz bırakan Madde",
            TurAleti.Diyapazon => "Yere koy · çınlarsa Ses",
            TurAleti.Mum => "Yere koy · harlar ya da söner: Isı",
            TurAleti.Prizma => "Yere koy, fara tut · bant: Işık",
            _ => "Yere koy · titrer, yanar: Elektrik"
        };
        public static string YakalamaIpucu(YakalamaAleti a) => a switch
        {
            YakalamaAleti.CamFanus => "Kancaya tak · çok yaklaş, kapat",
            YakalamaAleti.Gramofon => "Kancaya tak · kıpırdama, kaydet",
            YakalamaAleti.Termos => "Kancaya tak · çek, zamanında kapat",
            YakalamaAleti.Ayna => "Kancaya tak · yansımaya hapset",
            _ => "Kancaya tak · doldur, patlatma"
        };

        // ------------------------------------------------------------ tur başlatma
        public void Baslat(TurAyari ayar)
        {
            Ayar = ayar;
            Temizle();
            _rng = new System.Random(Guid.NewGuid().GetHashCode());
            EgitimSifirla();
            _tekKuleUyarildi = false;
            if (ayar.SahaEgitimi) EgitimBolgesiKur();
            else if (Ev != null && SimulasyonEv.DuvarIsaretleri.Length > 1)
            {
                // 6 ArUco'lu Simülasyon Ev: tüm 5 oda kulesi arasından gerçek rastgele seçim (aynı oda üst üste gelmez!)
                int nKule = SimulasyonEv.DuvarIsaretleri.Length - 1;
                int idx = 1 + _rng.Next(nKule);
                if (nKule > 1 && idx == _sonSimBolgeIdx)
                    idx = 1 + ((idx - 1 + 1 + _rng.Next(nKule - 1)) % nKule);
                _sonSimBolgeIdx = idx;
                var m = SimulasyonEv.DuvarIsaretleri[idx];
                var n = new Vector2(Mathf.Sin(m.AciRad), Mathf.Cos(m.AciRad));
                _bolgeKulesi = Kuleler.Find(x => x.Ad == m.Ad) ?? new Kule { Ad = m.Ad, Konum = new Vector2(m.X, m.Z), Normal = n };
                _bolge = new Vector2(m.X, m.Z) + n * 1.05f;
            }
            else
            {
                var adaylar = Kuleler.FindAll(k => !k.Kapi);
                if (adaylar.Count > 0)
                {
                    _dinamikBolge = false;
                    var havuz = adaylar.Count > 1 ? adaylar.FindAll(k => k.Ad != _sonKuleBolgeAd) : adaylar;
                    if (havuz.Count == 0) havuz = adaylar;
                    _bolgeKulesi = havuz[_rng.Next(havuz.Count)];
                    _sonKuleBolgeAd = _bolgeKulesi.Ad;
                    _bolge = _bolgeKulesi.Konum + _bolgeKulesi.Normal * 0.95f;
                }
                else
                {
                    // Anlık SLAM turu: önce evdeki kuleler gezilir, tarama bitince tüm keşfedilen kuleler arasından rastgele biri seçilir
                    _dinamikBolge = true;
                    _kesfedilenKuleSayisi = 0;
                    _sonKesif = 0f;
                    _beklenenKuleSayisi = Mathf.Clamp(PlayerPrefs.GetInt("stillhouse_kule_sayisi", 4), 4, 7);
                    _bolgeKulesi = new Kule { Ad = "henüz belli değil", Konum = BolgeYok, Normal = Vector2.up };
                    _bolge = BolgeYok;
                }
            }
            UyanikTur = ayar.Asama >= OyunAsamasi.Tasma && Ilerleme.V.TasmaOldu;
            Cekirdek.Ayarla(ayar.Asama, ayar.Zorluk, ayar.SahaEgitimi ? EgitimVarligi : ayar.Sabit, 1.75f, ayar.Egitim, Ilerleme.Var("kapak"), UyanikTur, SartAleti);
            Cekirdek.YeniTurBaslat(_bolge, null, ayar.Egitim || ayar.SahaEgitimi || ayar.Sabit.HasValue ? null : _sonYaratik);
            if (ayar.SahaEgitimi) Cekirdek.Yakalama.KurtulmaKapat();
            if (!ayar.KuleKurulum && !ayar.Egitim && !ayar.SahaEgitimi) _sonYaratik = Cekirdek.AktifYaratik.Id;
            Robot.MaksBataryaSaniye = Ilerleme.Var("batarya") ? 330f : 240f;   // far açık normal sürüşte ~4 dakika
            Robot.SessizDisli = Ilerleme.Var("sessiz");
            Robot.GucluFar = Ilerleme.Var("far");
            Robot.ZirhliTampon = Ilerleme.Var("tampon");
            Robot.VitesAyarla(ayar.SahaEgitimi ? Vites.Hizli : Vites.Normal);
            Robot.FarAcik = false;
            if (Derinlik != null) Derinlik.FenerAcik = true;   // fener = karanlık katmanı; far = ışık konisi
            for (int i = 0; i < 3; i++) Slotlar[i] = ayar.Yukleme[i];
            SeciliYakalama = -1;
            _efektKok = new GameObject("TurEfektleri").transform;
            _efektKok.SetParent(transform, false);
            HisKur();
            Aktor = ayar.KuleKurulum ? null : YaratikAktor.Yap(this, Yaratik.Id, false);
            foreach (var k in Kuleler)
            {
                k.Kirik = false;
                k.Kalibre = k.Kapi || !ayar.KuleKurulum;
                if (k.Gorsel != null) { k.Gorsel.Kirik = false; k.Gorsel.Parlama = ayar.KuleKurulum && !k.Kapi ? 0.45f : 0f; }
            }
            // İlk Taşma genel bir olaydır (tür ipucu vermez), 2 dk civarı veya doğru yakalama başlangıcında patlar;
            // Türü ele veren uyanık olaylar ise YALNIZ doğru yakalama aletiyle kilide girince tetiklenir!
            _tasmaZamani = !ayar.KuleKurulum && !ayar.SahaEgitimi && ayar.Asama >= OyunAsamasi.Tasma && !Ilerleme.V.TasmaOldu ? 125f + (float)_rng.NextDouble() * 30f : -1f;
            _uyanikZamani = -1f;
            _egitimAdim = (ayar.Egitim && !ayar.KuleKurulum && !ayar.SahaEgitimi) ? 0 : -1;
            Aktif = true;
            Bitti = false;
            Rapor = null;
            TurSuresi = 0f;
            Yol.Sifirla();
            _ilgi = 0f;
            _bekleme = 8f;
            _gizliGecen = 99f;
            // İlk dakikalar sakin gözlem ve kanıt toplama evresi: yaratık görünür ama hemen saldırmaz
            int zBas = Mathf.Clamp(ayar.Zorluk, 1, 3);
            float ilkSakin = ayar.Egitim ? 100f : zBas <= 1 ? 65f : zBas == 2 ? 52f : 38f;
            _nefesArasi = (UyanikTur ? ilkSakin * 0.78f : ilkSakin) / RuhCarpani;
            _sonGorunme = -30f;
            _gorunmeSayaci = 8f + (float)_rng.NextDouble() * 4f;
            _ilkKuleBulundu = ayar.SahaEgitimi;
            _hasarKorumasi = 0f;
            _farAcikSure = 0f;
            _sonFarAcmaZamani = -10f;
            _sonFotoZamani = -10f;
            _yakalamaItme = 0f;
            _kapiTamirGideri = _kapiTamirAvans = 0;
            ArkaTehlike01 = ArkaTehlikeYon = 0f;
            _gicirtiSayaci = 18f + (float)_rng.NextDouble() * 14f;
            _saklanmaGoruldu = _pilUyari20 = _pilUyari10 = _changelingDondu = _bosYakalamaUyarildi = _bozulduIslendi = _cagriBekliyor = false;
            YakalamaSoguma = 0f;
            _sonAlevHasar = _sonSinyalUyari = _sonFrenSes = -10f;
            _hareketsiz = _cagriLutfu = _kesikBasSure = 0f;
            _sonJoy = _sonHamJoy = Vector2.zero;
            _gecikme.Clear();
            CancelInvoke(nameof(YenidenHazirla));
            if (Derinlik != null && !_frenAbone) { Derinlik.CarpismaFreniDegisti += FrenDegisti; _frenAbone = true; }
            GorevAyarla(ayar.KuleKurulum ? "Evdeki pirinç sinyal kulelerini bulup haritaya bağla." :
                    ayar.SahaEgitimi ? "" :
                    _dinamikBolge && !ayar.Egitim ? "Odayı gezerek sinyal kulelerini tara. Tüm kuleler görülünce tarama tamamlanır." :
                    ayar.Egitim ? "Ev sessiz görünüyor. Sol çubukla yavaşça içeri doğru ilerle." :
                    ayar.SonIs ? "Ana kuleye ulaşıp sinyali yeniden dengele." :
                    ayar.YakalamaIsi ? "İçerideki varlığı izle, türünü doğrula ve muhafaza altına al." : "İçeride bir şey var. İzlerini topla, türünü deftere işle.");
            Debug.Log($"[Tur] başladı: {(ayar.KuleKurulum ? "Kule Kurulumu" : Yaratik.Ad)}, bölge {_bolgeKulesi.Ad}, aşama {ayar.Asama}, uyanık {UyanikTur}");
        }

        public void Temizle()
        {
            CancelInvoke(nameof(YenidenHazirla));
            foreach (var y in Yerdekiler) if (y.Kok != null) Destroy(y.Kok);
            Yerdekiler.Clear();
            if (Aktor != null) Aktor.Yok();
            foreach (var k in _kopyalar) k.Yok();
            _kopyalar.Clear();
            Aktor = null;
            if (_efektKok != null) Destroy(_efektKok.gameObject);
            foreach (var f in Fotograflar) if (f.Doku != null) Destroy(f.Doku);
            Fotograflar.Clear();
            _olaylar.Clear();
            _istenenSlot = -1;
            _portalSayisi = _portalGideri = _portalAvans = _kapiTamirGideri = _kapiTamirAvans = _fotoSayisi = _fotoGeliri = 0;
            _yakalandi = _yakalamaDenendi = _tasmaOldu = _uyanikOldu = _kuleKirildi = _sonIsKalibre = false;
            _olay = "";
            Saklaniyor = false;
            KapiAcik = false;
            TamirIlerleme = 0f;
            Sarsinti = 0f;
            SeciliYakalama = -1;
            YakalamaBasili = _yakalamaBasiliOnceki = false;
            _saklanmaGoruldu = _cagriBekliyor = _bozulduIslendi = false;
            YakalamaSoguma = 0f;
            _yakalamaItme = _hareketsiz = _cagriLutfu = _kesikBasSure = 0f;
            _sonAlevHasar = _sonSinyalUyari = _sonFrenSes = -10f;
            _sonJoy = _sonHamJoy = Vector2.zero;
            _gecikme.Clear();
            Cekirdek?.Yakalama?.Sifirla();
            Parazit01 = Buz01 = Kamasma01 = Karanlik01 = KayitKarartma01 = Statik01 = FarTitreme01 = 0f;
            Ses?.EylemDongusuAyarla(0);
            HisTemizle();
            if (Derinlik != null && _frenAbone) { Derinlik.CarpismaFreniDegisti -= FrenDegisti; _frenAbone = false; }
        }

        void OnDestroy()
        {
            if (Derinlik != null && _frenAbone) { Derinlik.CarpismaFreniDegisti -= FrenDegisti; _frenAbone = false; }
        }

        void FrenDegisti(bool aktif, float mesafe)
        {
            if (!aktif || !Aktif || TurSuresi - _sonFrenSes < 1.2f) return;
            _sonFrenSes = TurSuresi;
            Ses?.FrenUyarisiCal();
            Sarsinti = Mathf.Max(Sarsinti, 0.16f);
        }

        void SesYonu(Vector2 hedef, out float pan, out bool arkada)
        {
            pan = 0f;
            arkada = false;
            if (Kaynak == null) return;
            var fark = hedef - Kaynak.Konum;
            if (fark.sqrMagnitude < 0.04f) return;
            float kamYaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : Kaynak.Yaw;
            float hedefYaw = Mathf.Atan2(fark.x, fark.y) * Mathf.Rad2Deg;
            float rel = Mathf.DeltaAngle(kamYaw, hedefYaw) * Mathf.Deg2Rad;
            pan = Mathf.Clamp(Mathf.Sin(rel) * 0.85f, -0.85f, 0.85f);
            arkada = Mathf.Cos(rel) < -0.15f;
        }

        float NefesSuresi()
        {
            int z = Ayar != null ? Mathf.Clamp(Ayar.Zorluk, 1, 3) : 2;
            float baz = (z <= 1 ? 30f : z == 2 ? 24f : 17f) * (UyanikTur ? 0.85f : 1f);
            // Tek canı kalan oyuncuya gizli adil nefes payı (ucuz ölüm değil, gerilimli kaçış)
            if (Robot != null && !Robot.Bozuldu && Robot.Hasar >= Robot.EfektifMaksHasar - 1) baz += 5f;
            // Barghest göründüğü anda saldırır: buna karşılık iki gelişi arasında daha uzun soluk verir
            if (Yaratik.Id == YaratikId.Barghest) baz *= 1.6f;
            return baz;
        }

        /// <summary>Simülasyon evinin sis rengi, yoğunluğu ve gerilim düzeyi (ambiyans).</summary>
        public void OrtamRuhHali(out Color sisRenk, out float sisYogunluk, out float tehlike01)
        {
            float tekCan = (Robot != null && !Robot.Bozuldu && Robot.Hasar >= Robot.EfektifMaksHasar - 1) ? 0.32f : 0f;
            tehlike01 = Mathf.Clamp01(Mathf.Max(TelsizSeviye, Mathf.Max(tekCan, _ilgi * 0.65f)));
            sisRenk = UyanikTur ? new Color(0.030f, 0.040f, 0.036f, 1f) : new Color(0.026f, 0.034f, 0.044f, 1f);
            if (Buz01 > 0.1f) sisRenk = Color.Lerp(sisRenk, new Color(0.06f, 0.12f, 0.18f, 1f), Buz01 * 0.7f);
            if (_olay == "AlevDuvari")
                sisRenk = Color.Lerp(sisRenk, new Color(0.12f, 0.045f, 0.025f, 1f), 0.45f);
            sisYogunluk = (UyanikTur ? 0.25f : 0.20f) + tehlike01 * 0.11f;
        }

        public void GorevAyarla(string s)
        {
            if (Gorev == s) return;
            Gorev = s;
            GorevDegisimZamani = Time.unscaledTime;
        }

        public void Bildir(string s, float sure = 3.5f)
        {
            Bildirim = s;
            BildirimZamani = Time.time + sure;
        }

        void Olay(string s) => _olaylar.Add(s);
        /// <summary>Bu turun olay satırları (rapor ve tur günlüğü).</summary>
        public IReadOnlyList<string> OlayKaydi => _olaylar;

        // ------------------------------------------------------------ oyuncu eylemleri
        /// <summary>
        /// Bu kare sürüş kumandadan mı geliyor (arayüz her kare yazar). Kumandada vites yok:
        /// tetik tam basılınca robotun en yüksek hızı, vites (ses ve pil) tetiğe göre kendiliğinden seçilir.
        /// </summary>
        public bool KumandaSurus { get; set; }

        public void Sur(Vector2 joy)
        {
            _sonHamJoy = joy;
            if (!Aktif || Robot.Bozuldu) { Kaynak?.Sur(0f, 0f, 0f); return; }
            // Elektrik yanıltması: komut gecikmesi
            float gec = Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.4f && Yaratik.IkincilEnerjiVarMi(Enerji.Elektrik) && Yaratik.Id == YaratikId.Changeling ? 0.35f : 0f;
            if (Cekirdek.Yakalama.Durum == YakalamaDurumu.Aktif || Cekirdek.Yakalama.Durum == YakalamaDurumu.KapatmaPenceresi)
                gec = Mathf.Max(gec, _yakalamaGecikme);
            _gecikme.Enqueue((Time.time, joy));
            while (_gecikme.Count > 0 && Time.time - _gecikme.Peek().t >= gec) _sonJoy = _gecikme.Dequeue().j;
            var j = _sonJoy;
            float maks = Robot.HedefHizMsn(true);
            if (KumandaSurus)
            {
                maks = Robot.EnYuksekHizMsn();
                if (joy.sqrMagnitude > 0.0001f) Robot.VitesiHizaGoreAyarla(Mathf.Max(Mathf.Abs(joy.y), Mathf.Abs(joy.x)));
            }
            if (_komutKis > 0f || Saklaniyor || TamirIlerleme > 0f || (Cekirdek.Yakalama.SeciliAlet == YakalamaAleti.Gramofon && YakalamaBasili)) j = Vector2.zero;
            else if (Mathf.Abs(_yakalamaItme) > 0.01f && !_cagriBekliyor)
            {
                // Madde ikincil enerjisi: motora fiziksel sürüş sapması (negatif çeker +ileri, pozitif iter -geri)
                // Karakoncolos "Kıpırdama!" çağrısı sırasında çekme bastırılır ki oyuncunun suçu olmadan iptal olmasın
                float dalga = 1f + 0.18f * Mathf.Sin(Time.time * 7f);
                j.y = Mathf.Clamp(j.y - _yakalamaItme * 0.38f * dalga, -1f, 1f);
                if (Yaratik != null && (Yaratik.Id == YaratikId.Gremlin || Yaratik.Id == YaratikId.Changeling))
                    j.x = Mathf.Clamp(j.x + Mathf.Sin(Time.time * 5.2f) * 0.16f, -1f, 1f);
            }
            if (_olay == "Zemheri") maks *= 0.5f;
            if (_olay == "Kabus") maks *= 0.6f;
            Kaynak.Sur(Mathf.Clamp(j.y, -1f, 1f), Mathf.Clamp(j.x, -1f, 1f), maks);
        }
        float _yakalamaGecikme;

        public void VitesDegistir()
        {
            Robot.SonrakiVites();
            Ses?.VitesDegisti();
            Buzzer("EF_VITES");
        }

        public void FarDegistir()
        {
            if (Robot.Bozuldu) return;
            if (Saklaniyor) { Bildir("Kulede saklanırken far açılamaz.", 2.2f); return; }
            Robot.FarAcik = !Robot.FarAcik;
            Ses?.FarDegisti(Robot.FarAcik);
            LedAyarla();
            if (Robot.FarAcik)
            {
                _sonFarAcmaZamani = TurSuresi;
                _farAcikSure = 0f;
                // Wisp fara yakalanınca kaçar
                if (Yaratik.Id == YaratikId.Wisp && Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 2.2f)
                {
                    Aktor.Kac(14f);
                    Bildir("Soluk ışık bir anda kayboldu.");
                }
                if (Yaratik.Id == YaratikId.Ifrit) _ilgi += 0.14f;
            }
            else
            {
                // Kobold kısa kısa yanıp sönen fara meraklanır (oyun-wiki.md)
                if (Yaratik.Id == YaratikId.Kobold && TurSuresi - _sonFarAcmaZamani <= 1.4f && Kaynak != null && Vector2.Distance(Kaynak.Konum, _bolge) < 3.0f)
                {
                    _ilgi = Mathf.Clamp(_ilgi + 0.18f, 0f, 1.3f);
                    Aktor?.Meraklan(2.6f);
                    Ses?.YaratikSesiCal(YaratikId.Kobold, 0.55f);
                }
                _farAcikSure = 0f;
            }
        }

        // Robotun gerçek LED'i oyun anlarına katılır: flaş patlar, varlık belirince ışık bir an gidip gelir
        readonly Queue<(bool yanik, float sure)> _ledSira = new Queue<(bool, float)>();
        float _ledBitis;

        void LedYaz(bool yanik) { if (Link != null) Link.State.Led = yanik; }

        /// <summary>LED'i farın gerçek durumuna getirir, sıradaki kırpmalar silinir.</summary>
        void LedAyarla()
        {
            _ledSira.Clear();
            _ledBitis = 0f;
            LedYaz(Robot != null && Robot.FarAcik && !Robot.Bozuldu);
        }

        /// <summary>Kısa ışık oyunu. Süreler 80 ms altına inmez (röle), bitince far eski hâline döner.</summary>
        void LedOynat(params (bool yanik, float sure)[] adimlar)
        {
            if (Link == null || _ledSira.Count > 0 || _ledBitis > 0f) return;
            foreach (var a in adimlar) _ledSira.Enqueue(a);
            _ledBitis = 0.001f;
        }

        void LedGuncelle(float dt)
        {
            if (_ledBitis <= 0f) return;
            _ledBitis -= dt;
            if (_ledBitis > 0f) return;
            if (_ledSira.Count == 0) { LedAyarla(); return; }
            var a = _ledSira.Dequeue();
            LedYaz(a.yanik);
            _ledBitis = Mathf.Max(0.08f, a.sure);
        }

        public void TelsizDegistir()
        {
            Robot.TelsizAcik = !Robot.TelsizAcik;
        }

        public void YakalamaSifirla()
        {
            CancelInvoke(nameof(YenidenHazirla));
            SeciliYakalama = -1;
            YakalamaBasili = false;
            _yakalamaBasiliOnceki = false;
            _cagriBekliyor = false;
            Cekirdek?.Yakalama?.Sifirla();
        }

        public void SlotlariGuncelle(Slot[] yeni)
        {
            YakalamaSifirla();
            for (int i = 0; i < 3; i++) Slotlar[i] = yeni != null && i < yeni.Length ? yeni[i] : default;
        }

        public void SlotKullan(int i)
        {
            if (i < 0 || i >= 3 || !Slotlar[i].Dolu || !Aktif || Robot.Bozuldu) return;
            var s = Slotlar[i];
            if (s.Yakalama)
            {
                if (SeciliYakalama == i) { YakalamaSifirla(); return; }
                CancelInvoke(nameof(YenidenHazirla));
                _cagriBekliyor = false;
                SeciliYakalama = i;
                Cekirdek.Yakalama.AletHizi = Ilerleme.AletHizi((YakalamaAleti)s.Alet);
                Cekirdek.Yakalama.AletHazirla((YakalamaAleti)s.Alet);
                Bildir(YakalamaAdi((YakalamaAleti)s.Alet) + " kancada. Varlık göründüğünde basılı tut.");
                Ses?.CemberSecildi();
                return;
            }
            AletBirak(i);
        }

        /// <summary>Kulenin haritadaki yeri ince ayar görünce yanına konmuş eşyalar da onunla gider: oda içinde yerleri oynamaz.</summary>
        public void KuleKaydi(Kule k, Vector2 fark)
        {
            if (fark.sqrMagnitude < 1e-8f || fark.sqrMagnitude > 1f) return;
            foreach (var y in Yerdekiler) if (y.BagliKule == k.Ad) y.HaritaylaTasi(fark);
        }

        bool KuleyeCokYakin(Vector3 p3)
        {
            var q = new Vector2(p3.x, p3.z);
            foreach (var k in Kuleler)
            {
                if (Vector2.Distance(q, k.Konum) < 0.45f) return true;
            }
            return false;
        }

        /// <summary>Eşyanın konacağı yer: robotun önündeki açık zemin.</summary>
        public bool KoymaYeri(out Vector3 p3)
        {
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            var ileri = new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr));
            var robot = new Vector3(Kaynak.Konum.x, 0f, Kaynak.Konum.y);
            p3 = robot + ileri * 0.72f;
            if (Ev != null)
            {
                if (!Ev.AcikZeminMi(new Vector2(p3.x, p3.z))) return false;
                return !KuleyeCokYakin(p3);
            }
            if (Derinlik != null && !Derinlik.AcikYerBul(robot, ileri, out p3)) return false;
            return !KuleyeCokYakin(p3);
        }

        void AletBirak(int i)
        {
            var tur = (TurAleti)Slotlar[i].Alet;
            bool uygun = KoymaYeri(out var p3);
            var hedef = new Vector2(p3.x, p3.z);
            if (!uygun)
            {
                Bildir(KuleyeCokYakin(p3)
                    ? "Kulenin dibine eşya konamaz, biraz açıl."
                    : "Buraya koymak iyi olmaz. Önündeki açık zemine bırak.");
                Ses?.DonanimUyariCal();
                return;
            }
            var y = YerAleti.Yap(this, tur, p3, Kaynak.Yaw + 180f);
            if (tur == TurAleti.Mum && Slotlar[i].Omur > 0f) y.Omur = Slotlar[i].Omur;
            AletBirakHissi(p3);
            _kullanilan[(int)tur]++;
            float kuleUzak = 2.6f;
            foreach (var k in Kuleler)
            {
                float kd = Vector2.Distance(hedef, k.Konum);
                if (kd < kuleUzak) { kuleUzak = kd; y.BagliKule = k.Ad; }
            }
            Yerdekiler.Add(y);
            if (tur == TurAleti.Tuz) { Ses?.TuzDokuldu(); Slotlar[i].Kalan--; if (Slotlar[i].Kalan <= 0) Slotlar[i] = default; }
            else { Ses?.AletBirakildi(); Slotlar[i] = default; }
            if (_egitimAdim == 2 && tur == TurAleti.Mum) EgitimIlerle();
            // Kobold yeni dökülen tuza meraklanır (ama anında saldırmaz)
            if (tur == TurAleti.Tuz && Yaratik.Id == YaratikId.Kobold && Vector2.Distance(hedef, _bolge) < 1.6f)
            {
                _ilgi = Mathf.Clamp(_ilgi + 0.12f, 0f, 1.3f);
                _gorunmeSayaci = Mathf.Min(_gorunmeSayaci, 5f);
            }
        }

        /// <summary>Varlık yakında ve görüntünün ortasında mı.</summary>
        bool IyiKadraj()
        {
            var k = Camera.main;
            if (Aktor == null || k == null || Aktor.Mesafe > 1.35f) return false;
            var v = k.WorldToViewportPoint(new Vector3(Aktor.Konum2.x, 0.15f, Aktor.Konum2.y));
            return v.z > 0f && v.x > 0.30f && v.x < 0.70f;
        }

        public void FotografCek()
        {
            if (TurSuresi - _sonFotoZamani < 3.5f) { Bildir("Kamera flaşı doluyor...", 1.5f); return; }
            _sonFotoZamani = TurSuresi;
            Ses?.FotografCekildi();
            Buzzer("EF_FOTO");
            _foto = 1f;
            // Flaş gerçektir: robotun LED'i odada patlar, çekilen karede o ışık görünür
            if (Robot.FarAcik) LedOynat((false, 0.09f)); else LedOynat((true, 0.45f));
            Robot.FotografCek();
            if (_fotoSayisi >= MaksFoto) { Bildir($"Film doldu ({MaksFoto}/{MaksFoto})."); return; }
            string konumNot = YakinKule != null ? YakinKule.Ad + " yakını" : "Saha içi";
            int dk = Mathf.FloorToInt(TurSuresi / 60f);
            int sn = Mathf.FloorToInt(TurSuresi % 60f);
            if (Aktor != null && Aktor.Gorunur && Aktor.EkranIcinde && Aktor.Mesafe < 2.2f && !Aktor.Kopya)
            {
                _fotoSayisi++;
                bool tehlikeFoto = Aktor.Tehlikeli, iyi = IyiKadraj();
                int odul = Ilerleme.FotoUcreti(tehlikeFoto) + (iyi ? Ilerleme.KadrajUcreti : 0);
                _fotoGeliri += odul;
                var fk = new FotoKaydi
                {
                    Baslik = tehlikeFoto ? $"TEHLİKE ANI · +{odul} SK" : iyi ? $"İYİ KADRAJ · +{odul} SK" : $"KANIT KARE #{_fotoSayisi} · +{odul} SK",
                    Detay = $"{dk:00}:{sn:00} · {konumNot}",
                    Odul = odul,
                    Tehlike = tehlikeFoto,
                    Gecerli = true,
                    Zaman = TurSuresi,
                };
                if (Fotograflar.Count >= MaksFoto)
                {
                    int bosIdx = Fotograflar.FindIndex(x => !x.Gecerli);
                    if (bosIdx >= 0) { if (Fotograflar[bosIdx].Doku != null) Destroy(Fotograflar[bosIdx].Doku); Fotograflar.RemoveAt(bosIdx); }
                }
                if (Fotograflar.Count < MaksFoto) Fotograflar.Add(fk);
                FotoCekildi?.Invoke(fk);   // baskısı ekrana kayarak gelir, ayrıca bildirim yazılmaz
                Kaset?.An(1, "FOTOĞRAF", TurSuresi);
                Olay($"Fotoğraf: {Yaratik.Ad}{(tehlikeFoto ? " (tehlike anı)" : "")}");
            }
            else
            {
                var fk = new FotoKaydi
                {
                    Baslik = "KADRAJDA VARLIK YOK",
                    Detay = $"{dk:00}:{sn:00} · {konumNot}",
                    Odul = 0,
                    Gecerli = false,
                    Zaman = TurSuresi,
                };
                if (Fotograflar.Count >= MaksFoto)
                {
                    int bosIdx = Fotograflar.FindIndex(x => !x.Gecerli);
                    if (bosIdx >= 0) { if (Fotograflar[bosIdx].Doku != null) Destroy(Fotograflar[bosIdx].Doku); Fotograflar.RemoveAt(bosIdx); }
                }
                if (Fotograflar.Count < MaksFoto)
                {
                    Fotograflar.Add(fk);
                    FotoCekildi?.Invoke(fk);
                }
                else Bildir("Kadrajda bir şey yok.");
            }
        }

        public void BaglamTusunaBas()
        {
            switch (BaglamTusu)
            {
                case "SAKLAN":
                    Saklaniyor = true;
                    _saklanmaGoruldu = false;
                    _sonJoy = Vector2.zero;
                    _gecikme.Clear();
                    Kaynak?.Sur(0f, 0f, 0f);
                    // Saklanınca far otomatik söner ki karanlıkta ve sinyal gölgesinde güvende olduğun hemen belli olsun!
                    if (Robot.FarAcik)
                    {
                        Robot.FarAcik = false;
                        LedAyarla();
                        Ses?.FarDegisti(false);
                    }
                    if (YakinKule?.Gorsel != null) YakinKule.Gorsel.Saklaniyor = true;
                    Ses?.KuleyeSaklandi();
                    Buzzer("EF_KAYIT_BASLA");
                    Olay("Kulede saklanma: " + YakinKule?.Ad);
                    if (_egitimAdim == 5) EgitimIlerle();
                    // Yaratığın tam gözü önünde (< 1.1 m) saklanmak işe yaramaz, mesafe açıp saklanmak kesin korur
                    if (Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.1f && Aktor.Tehlikeli && !Ayar.SahaEgitimi)
                    {
                        _saklanmaGoruldu = true;
                        Bildir("Seni saklanırken gördü! Hemen uzaklaş!");
                    }
                    else
                    {
                        Bildir("Kule sinyaline sığındın. Farlar söndü, robot güvende.");
                        if (Aktor != null && Aktor.Tehlikeli)
                        {
                            KorumaDalgaHissi(YakinKule);
                            Aktor.Kac(10f);
                            _ilgi = 0.24f;
                            _nefesArasi = Mathf.Max(_nefesArasi, NefesSuresi());
                            // Yaratık daha önce zayıfladıysa kovalamaca sonrası tekrar görünmesi çok uzamasın
                            if (Cekirdek?.Yakalama != null && Cekirdek.Yakalama.Zayifladi)
                                _gorunmeSayaci = Mathf.Min(_gorunmeSayaci, 7f);
                        }
                    }
                    break;
                case "ÇIK":
                    Saklaniyor = false;
                    _saklanmaGoruldu = false;
                    if (YakinKule?.Gorsel != null) YakinKule.Gorsel.Saklaniyor = false;
                    break;
                case "AL":
                    if (YakinAlet != null) AletiAl(YakinAlet);
                    break;
            }
        }

        void AletiAl(YerAleti y)
        {
            int bos = Array.FindIndex(Slotlar, s => !s.Dolu);
            if (y.Calinti)
            {
                if (bos < 0) { Bildir("Slotların dolu."); return; }
                Slotlar[bos] = y.CalintiSlot;
                _istenenSlot = bos;
                if (y.Dustu && y.CalintiSlot.Yakalama) SlotKullan(bos);   // düşen alet doğrudan kancaya döner
                else Bildir("Aletini geri aldın.");
            }
            else if (!y.Bitti && y.Tur != TurAleti.Tuz)
            {
                if (bos < 0) { Bildir("Slotların dolu."); return; }
                Slotlar[bos] = Slot.Tur(y.Tur);
                if (y.Tur == TurAleti.Mum) Slotlar[bos].Omur = y.Omur;
                Bildir(TurAdi(y.Tur) + " geri alındı.");
            }
            else if (YakinAlet != null)
            {
                Bildir(TurAdi(y.Tur) + " tükenmiş, atıldı.");
            }
            Ses?.AletAlindi();
            Yerdekiler.Remove(y);
            Destroy(y.Kok);
        }

        /// <summary>Kapı'da robotun hasarını onarır (portal açılınca veya eğitim/Taşma'da ücretsiz).</summary>
        public bool KapiGovdeTamirEt(bool ucretsiz = false)
        {
            if (Robot == null || Robot.Bozuldu || Robot.Hasar <= 0) return false;
            bool bedava = ucretsiz || Ayar == null || Ayar.SahaEgitimi || Ayar.Egitim;
            int ucret = bedava ? 0 : Ilerleme.KapiTamirUcreti(Robot.Hasar);
            if (ucret > 0)
            {
                int odenen = Mathf.Clamp(Ilerleme.V.Para, 0, ucret);
                int avans = ucret - odenen;
                Ilerleme.V.Para -= odenen;
                _kapiTamirAvans += avans;
                _kapiTamirGideri += ucret;
            }
            Robot.TamirEt();
            CamCatlak01 = 0f;
            Parazit01 = 0f;
            TamirHissi();
            Ses?.PortalAcildi();
            Buzzer("EF_BAGLANDI");
            Olay("Kapı'da gövde onarıldı" + (ucret > 0 ? $" (-{ucret} SK)" : " (ücretsiz)"));
            if (!ucretsiz) Bildir("Gövde onarıldı, sistemler temiz.");
            return true;
        }

        /// <summary>
        /// Yakalama tutmayınca alet kancadan fırlar ve robotun önüne düşer. Oyuncu AL ile geri alabilir (bırakılsa da para kesilmez).
        /// </summary>
        void AletDusur()
        {
            if (SeciliYakalama < 0 || SeciliYakalama >= 3 || !Slotlar[SeciliYakalama].Dolu) return;
            var s = Slotlar[SeciliYakalama];
            Slotlar[SeciliYakalama] = default;
            SeciliYakalama = -1;
            YakalamaBasili = _yakalamaBasiliOnceki = false;
            _birakBekle = true;
            var robot = new Vector3(Kaynak.Konum.x, 0f, Kaynak.Konum.y);
            Vector3 Yon(float a) { float r = (Kaynak.Yaw + a) * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); }
            var yer = robot + Yon(0f) * 0.45f;
            var harita = Derinlik != null ? Derinlik.Harita : null;
            foreach (float a in DusmeAcilari)
            {
                var aday = robot + Yon(a) * 0.66f;
                if (Ev != null ? !Ev.AcikZeminMi(new Vector2(aday.x, aday.z)) : harita != null && (harita.KesinEngel(aday.x, aday.z) || !harita.YolAcikMi(robot, aday))) continue;
                yer = aday;
                break;
            }
            Yerdekiler.Add(YerAleti.Dusen(this, s, robot + Yon(0f) * 0.34f + Vector3.up * 0.13f, yer));
            Ses?.AletBirakildi();
        }
        static readonly float[] DusmeAcilari = { 12f, -12f, 30f, -30f, 50f, -50f };

        /// <summary>TAMİR / KALİBRE basılı tutuluyor (arayüz her karede çağırır).</summary>
        public void TamirEt(bool basili, float dt)
        {
            if (!basili || YakinKule == null || (!YakinKule.Kirik && !(Ayar.SonIs && !YakinKule.Kapi && !_sonIsKalibre))) { TamirIlerleme = 0f; return; }
            TamirIlerleme += dt / (Ayar.SonIs && !YakinKule.Kirik ? 6f : 4f);
            if (TamirIlerleme < 1f) return;
            TamirIlerleme = 0f;
            if (YakinKule.Kirik)
            {
                YakinKule.Kirik = false;
                if (YakinKule.Gorsel != null) YakinKule.Gorsel.Kirik = false;
                if (TurSuresi - YakinKule.KirilmaZamani < 35f) Ilerleme.V.HizliTamir++; else Ilerleme.V.YavasTamir++;
                Bildir("Kule tamir edildi. Sinyal yeniden güçlü.");
                Olay("Kule tamiri: " + YakinKule.Ad);
                Ses?.KuleyeSaklandi();
                Buzzer("EF_BAGLANDI");
            }
            else
            {
                _sonIsKalibre = true;
                Olay("Ana kule kalibre edildi");
                Bildir("Kalibrasyon tamam. Kulelerin uğultusu kesildi. Kapı'ya dön.", 6f);
                foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = 0f;
                if (Aktor != null) Aktor.Kac(999f);
                Buzzer("EF_PORTAL");
            }
        }

        public int PortalAc()
        {
            int ucret = Ayar.SahaEgitimi ? 0 : Ilerleme.PortalUcreti;
            int odenen = Mathf.Clamp(Ilerleme.V.Para, 0, ucret);
            int avans = ucret - odenen;
            Ilerleme.V.Para -= odenen;
            _portalAvans += avans;
            _portalGideri += ucret;
            _portalSayisi++;
            Robot.PortalAc(UyanikTur ? OyunAsamasi.Tasma : OyunAsamasi.Tespit, ucret);
            Ses?.PortalAcildi();
            PortalHissi();
            Buzzer("EF_PORTAL");
            Olay("Portal açıldı" + (ucret == 0 ? " (ücretsiz)" : avans > 0 ? $" (-{ucret} SK · şirket avansı)" : $" (-{ucret} SK)"));
            if (avans > 0) Bildir($"Portal açıldı ({avans} SK avans, tur sonunda kesilir).");
            return ucret;
        }

        public void PilYenile() { Robot.PilYenile(); _pilUyari20 = _pilUyari10 = false; Bildir("Yeni pil takıldı."); }

        public void Teshis(YaratikId? id)
        {
            if (EgitimAktif && _egAdim != EgitimAdimi.Teshis) return;
            Cekirdek.Defter.TeshisSec(id);
            if (id.HasValue)
            {
                Bildir("Teşhis kule sinyaliyle bildirildi: " + StillhouseKatalog.Getir(id.Value).Ad + ".");
                Olay("Teşhis: " + StillhouseKatalog.Getir(id.Value).Ad);
                Buzzer("EF_ZIL");
                if (!EgitimAktif) TelsizIste("teshis", 2.4f);
            }
        }

        public void DefterIsaret(Enerji e)
        {
            // Eğitimde yalnız o adımın enerjisi işaretlenir, bulunan kanıt yanlışlıkla silinmez
            if (EgitimAktif && (EgitimEnerjisi != e || Cekirdek.Defter.IsaretGetir(e) == DefterIsareti.Var)) return;
            Cekirdek.Defter.IsaretCevir(e);
            if (_egitimAdim == 4 && Cekirdek.Defter.IsaretGetir(Enerji.Isi) == DefterIsareti.Var) EgitimIlerle();
        }

        // ------------------------------------------------------------ buzzer
        BuzzerSynth _simBuzzer;

        public void Buzzer(string efekt)
        {
            int n = FirmwareData.Load()[efekt];
            if (n <= 0) return;
            if (Link != null && Link.IsConnected)
            {
                Link.State.Effect = n;
                Link.State.EffectCount++;
                return;
            }
            // Simülasyon / robotsuz modda gerçek Arduino buzzer'ının birebir notalarını çal
            if (_simBuzzer == null)
            {
                var go = new GameObject("SimBuzzer");
                go.transform.SetParent(transform, false);
                _simBuzzer = go.AddComponent<BuzzerSynth>();
                _simBuzzer.SetReverseBeep(false);
                _simBuzzer.SetEngineSound(false);
            }
            _simBuzzer.PlayEffect(n);
        }

        // ------------------------------------------------------------ her kare
        void Update()
        {
            if (!Aktif || Kaynak == null) return;
            float dt = Time.deltaTime;
            TurSuresi += dt;
            Kaynak.Guncelle(dt);
            var p = Kaynak.Konum;
            float hiz = Mathf.Abs(Kaynak.Hiz);
            Hareket = hiz > 0.03f;
            if (Kaynak.Hazir) Yol.Ekle(p);
            Hiz01 = Mathf.Clamp01(hiz / 0.45f);
            _hareketsiz = Hareket ? 0f : _hareketsiz + dt;
            _farAcikSure = Robot.FarAcik ? _farAcikSure + dt : 0f;
            if (_hasarKorumasi > 0f) _hasarKorumasi = Mathf.Max(0f, _hasarKorumasi - dt);
            if (_nefesArasi > 0f) _nefesArasi = Mathf.Max(0f, _nefesArasi - dt);

            LedGuncelle(dt);
            Robot.Guncelle(dt, Hareket);
            if (!Robot.Bozuldu)
            {
                if (!_pilUyari20 && Robot.Batarya <= 0.20f)
                {
                    _pilUyari20 = true;
                    Ses?.BataryaDusukCal();
                    Bildir("Batarya %20. Kapı'ya dönmeyi planla" + KapiTarifi() + ".", 5f);
                }
                else if (!_pilUyari10 && Robot.Batarya <= 0.10f)
                {
                    _pilUyari10 = true;
                    Ses?.BataryaDusukCal();
                    Buzzer("EF_ALARM");
                    Bildir("Batarya kritik (%10)! Hemen Kapı'ya dön" + KapiTarifi() + ".", 6f);
                }
            }

            foreach (var k in Kuleler) k.GorselYerlestir(dt, Hareket);
            KuleVeBaglam(p);
            IlkKuleKontrol(p);
            if (!Ayar.KuleKurulum)
            {
                Sensorler(p, dt);
                AletleriGuncelle(p, dt);
                BolgeYedek(p);
                YaratikGuncelle(p, dt);
                YakalamaGuncelle(dt);
                OlaylariGuncelle(p, dt);
                if (Ayar.SahaEgitimi)
                {
                    SahaEgitimiGuncelle(p, dt);
                    YolGoster(EgitimHedefi, _egAdim == EgitimAdimi.Portal || _egAdim == EgitimAdimi.Don ? YolIsiklari.KapiRengi : YolIsiklari.KuleRengi, dt);
                }
                else
                {
                    Egitim(p);
                    DonusYolu(p, dt);
                }
            }
            else
            {
                Tilsim01 = 0f;
                TelsizSeviye = 0f;
            }
            // Tüm hasar ve batarya tüketimlerinden sonra bozulma kontrolü (darbe/olay ölümü asla kaçmaz!)
            if ((Ilerleme.Olumsuz || Ayar.SahaEgitimi) && Robot.Batarya < 0.30f) Robot.PilYenile();
            if (!_bozulduIslendi && Robot.Bozuldu)
            {
                _bozulduIslendi = true;
                RobotBozuldu();
            }
            // Gerçek robot / Kayıtlı Oda modunda sanal fener durumunu robot farına senkronize et
            if (Derinlik != null)
            {
                Derinlik.FenerAcik = Robot.FarAcik && !Robot.Bozuldu && !Saklaniyor;
                // Güçlü far: hüzme belirgin biçimde geniş ve uzun. Görüntüye parlaklık eklenmez, titreme hüzmeyi söndürüp yakar
                bool g = Robot.GucluFar;
                float titre = 1f - FarTitreme01 * (0.20f + 0.70f * Mathf.PerlinNoise(Time.time * 17f, 5.3f));
                Derinlik.FarAyarla(g ? 1.70f : 1.38f, titre, g ? 1.75f : 1.25f);
            }
            EkranEtkileri(dt);
            HisGuncelle(p, dt);

            // Karakoncolos yaklaşınca oda tamamen sessizleşir (vakum korku hissi, oyun-wiki.md)
            float ortamBastir = 0f;
            if (!Ayar.KuleKurulum && Yaratik != null && Yaratik.Id == YaratikId.Karakoncolos && Aktor != null && !Robot.Bozuldu)
                ortamBastir = Mathf.Clamp01(Mathf.InverseLerp(2.35f, 1.25f, Aktor.GercekMesafe)) * 0.95f;
            float saldiriTehlike = (!Ayar.KuleKurulum && Aktor != null && Aktor.Tehlikeli && !Robot.Bozuldu)
                ? Mathf.InverseLerp(2.8f, 0.75f, Aktor.Mesafe) : 0f;
            float tekCan = (!Robot.Bozuldu && Robot.Hasar >= Robot.EfektifMaksHasar - 1) ? 0.48f : 0f;
            float tehlikeSes = Mathf.Clamp01(Mathf.Max(TelsizSeviye, Mathf.Max(saldiriTehlike, tekCan)));
            Ses?.CevreSiddetiGuncelle(Tilsim01, Parazit01, Kaynak.Robotlu ? 0f : Hiz01, false, 0f, ortamBastir, tehlikeSes);

            // Sessiz keşifte uzaktan arada bir eski ev ahşap gıcırtısı (gerilimi diri tutar)
            if (!Ayar.KuleKurulum && !KapiAcik && !Robot.Bozuldu && ortamBastir < 0.35f)
            {
                _gicirtiSayaci -= dt;
                if (_gicirtiSayaci <= 0f)
                {
                    _gicirtiSayaci = 24f + (float)_rng.NextDouble() * 18f;
                    if (saldiriTehlike < 0.2f)
                        Ses?.EvGicirtisiCal(((float)_rng.NextDouble() - 0.5f) * 1.4f);
                }
            }

            // Aktif yakalama veya kule tamiri için canlı döngü sesi
            if (TamirIlerleme > 0.01f)
                Ses?.EylemDongusuAyarla(3, 0.85f, TamirIlerleme);
            else if (SeciliYakalama >= 0 && YakalamaBasili && (YakalamaDurum == YakalamaDurumu.Aktif || YakalamaDurum == YakalamaDurumu.KapatmaPenceresi))
            {
                int donguTur = Cekirdek.Yakalama.SeciliAlet == YakalamaAleti.Gramofon ? 1 : 2;
                Ses?.EylemDongusuAyarla(donguTur, Cekirdek.Yakalama.Doluyor ? 0.92f : 0.35f, Mathf.Clamp01(YakalamaDolum + YakalamaTehlike * 0.25f));
            }
            else
                Ses?.EylemDongusuAyarla(0);
        }

        static readonly string[] Yonler = { "önünde", "sağ önünde", "sağında", "sağ arkanda", "arkanda", "sol arkanda", "solunda", "sol önünde" };

        /// <summary>Pil uyarısında Kapı'nın robota göre yönü ve uzaklığı: ", Kapı sol arkanda, 4 metre".</summary>
        string KapiTarifi()
        {
            var kapi = Kuleler.Find(k => k.Kapi);
            if (kapi == null || Kaynak == null) return "";
            var d = kapi.Konum - Kaynak.Konum;
            if (d.magnitude < 1f) return "";
            float aci = Mathf.DeltaAngle(Kaynak.Yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
            return $" ({Yonler[Mathf.RoundToInt(Mathf.Repeat(aci, 360f) / 45f) % 8]}, yaklaşık {Mathf.Max(1, Mathf.RoundToInt(d.magnitude))} m)";
        }

        void RobotBozuldu()
        {
            Robot.FarAcik = false;
            LedAyarla();
            UyanikOlayBitir();
            YakalamaSifirla();
            Olay(Robot.Batarya <= 0f ? "Batarya bitti, robot bozuldu" : "Robot ağır hasar aldı ve bozuldu");
            Kaynak?.Durdur();
            _bozulmaZamani = TurSuresi;
            Bildir(Robot.Batarya <= 0f ? "Pil bitti. Robotla bağlantı koptu." : "Robot bozuldu. Bağlantı koptu.", 6f);
            Ses?.DonanimUyariCal();
            Buzzer("EF_KOPTU");
            TelsizIste("kayip", 1.6f);
            if (Aktor != null) Aktor.Kac(999f);
            KopyalariTemizle();
            Saklaniyor = false;
        }

        public bool TumKulelerKalibre
        {
            get
            {
                int toplam = 0, kal = 0;
                foreach (var k in Kuleler) { if (k.Kapi) continue; toplam++; if (k.Kalibre) kal++; }
                return toplam > 0 && kal >= toplam;
            }
        }

        void KuleVeBaglam(Vector2 p)
        {
            Kule enYakin = null;
            float enKisa = 99f, saglamKisa = 99f;
            int toplamKule = 0, kalibreKule = 0;
            foreach (var k in Kuleler)
            {
                float d = Vector2.Distance(p, k.Onu);
                if (d < enKisa) { enKisa = d; enYakin = k; }
                if (!k.Kirik) saglamKisa = Mathf.Min(saglamKisa, Vector2.Distance(p, k.Konum));
                if (!k.Kapi)
                {
                    toplamKule++;
                    if (Ayar != null && Ayar.KuleKurulum && !k.Kalibre && Vector2.Distance(p, k.Konum) < 1.55f)
                    {
                        k.Kalibre = true;
                        if (k.Gorsel != null) k.Gorsel.Parlama = 0f;
                        KuleBaglandi(k);
                    }
                    if (k.Kalibre) kalibreKule++;
                }
            }
            if (Ayar != null && Ayar.KuleKurulum && toplamKule > 0)
            {
                GorevAyarla(kalibreKule >= toplamKule
                    ? "Tüm sinyal kuleleri bağlandı. Kapı'ya dönüp ev haritasını kaydet."
                    : $"Kule bağlantısı ({kalibreKule}/{toplamKule}) · Evdeki diğer kuleyi bul.");
            }

            // Kapı yalnız dibine girince açılır; kule saklanma alanı kaçışta adil olacak şekilde biraz daha geniştir.
            // Tuş bir kez çıkınca sınırda yanıp sönmesin diye 6 cm pay vardır, saklanırken pay daha geniştir.
            float yakinSinir = enYakin == null ? 0f : enYakin.Kapi ? 0.36f : (enYakin.Kirik || (Ayar != null && Ayar.SonIs && !_sonIsKalibre)) ? 0.75f : 0.48f;
            if (enYakin != null && YakinKule == enYakin) yakinSinir += Saklaniyor ? 0.55f : 0.06f;
            YakinKule = enKisa < yakinSinir ? enYakin : null;
            if (KapiGuvenli && Aktor != null && Aktor.Tehlikeli)
            {
                // Kapı'dayken otomatik saklanılır: yaklaşan varlık geri püskürtülür
                KorumaDalgaHissi(YakinKule);
                Aktor.Kac(10f);
                _ilgi = 0.20f;
                _nefesArasi = Mathf.Max(_nefesArasi, NefesSuresi());
            }
            // 2 m içine kadar kule sinyali tam (1.0), 2 m'den uzaklaştıkça doğrusal düşer
            float dususMesafe = Ilerleme.Var("anten") ? 2.6f : 1.8f;
            float kuleSinyal = Mathf.Clamp01(1f - Mathf.Max(0f, saglamKisa - 2.0f) / dususMesafe);
            Sinyal01 = Mathf.Min(Kaynak.Sinyal, Mathf.Max(0.10f, kuleSinyal));

            YakinAlet = null;
            float aKisa = 0.32f;
            foreach (var y in Yerdekiler)
            {
                float d = Vector2.Distance(p, new Vector2(y.Konum.x, y.Konum.z));
                // Düşen yakalama aleti telaşla aranır: biraz daha uzaktan alınır
                float pay = y.Dustu ? d - 0.16f : d;
                if (pay < aKisa) { aKisa = pay; YakinAlet = y; }
            }

            string tus = "";
            if (Ayar != null && Ayar.KuleKurulum)
            {
                if (YakinKule != null && YakinKule.Kapi && TumKulelerKalibre) tus = "EVİ KAYDET";
            }
            else if (Saklaniyor) tus = "ÇIK";
            // Kapı'dayken otomatik olarak sığınak koruması çalışır, tuş her zaman KAPI olarak kalır
            else if (YakinKule != null && YakinKule.Kapi) tus = "KAPI";
            else if (YakinKule != null && YakinKule.Kirik) tus = "TAMİR";
            else if (YakinKule != null && Ayar.SonIs && !_sonIsKalibre) tus = "KALİBRE";
            else if (YakinAlet != null) tus = "AL";
            else if (YakinKule != null && !Robot.Bozuldu) tus = "SAKLAN";
            BaglamTusu = EgitimAktif ? EgitimBaglami(tus) : tus;
        }

        public void KuleKurulumBitir()
        {
            Aktif = false;
            Kaynak?.Durdur();
            if (Link != null) Link.State.Led = false;
            Ilerleme.V.OdaKuruldu = true;
            Ilerleme.Kaydet();
            Ses?.RaporDamgaCal();
            Buzzer("EF_PORTAL");
            Temizle();
            foreach (var k in Kuleler) if (k.Gorsel != null) { k.Gorsel.Parlama = 0f; k.Gorsel.Saklaniyor = false; }
        }

        void Sensorler(Vector2 p, float dt)
        {
            // Şirket yapımı Tılsım: başta hata payı yüksektir (kısa yanlış alarmlar verebilir), evde durdukça kendini kalibre eder.
            // Kapı çevresinde (< 1.00 m) ve Eğitim'de yanlış alarm bastırılır ki oyuncu doğru odaya yönelsin.
            float d = Vector2.Distance(p, _bolge);
            float yakin = Mathf.Clamp01(1f - (d - 0.35f) / 2.45f);
            var kapi = Kuleler.Find(k => k.Kapi);
            bool kapiYakin = kapi != null && Vector2.Distance(p, kapi.Konum) < 1.00f;
            float kalibrasyon = Mathf.Clamp01(TurSuresi / 60f);
            float turHata = (Ayar.Egitim || Ayar.SahaEgitimi || kapiYakin) ? 0f
                : Yaratik.Id == YaratikId.Gremlin ? 0.62f
                : (Yaratik.Id == YaratikId.Changeling || Yaratik.Id == YaratikId.Kobold) ? 0.46f
                : (Yaratik.Tip == VarlikTipi.Ruhsal ? 0.20f : 0.32f);
            // Yanlış alarm kısa süreli dalga şeklinde gelir: oyuncu durup 2-3 sn izlerse gerçeğiyle ayırt eder
            float yalanciDalga = Mathf.PerlinNoise(Time.time * 0.36f + 9.7f, p.x * 0.45f + p.y * 0.45f);
            float hataPayi = (1f - kalibrasyon * 0.85f) * turHata * Mathf.Clamp01((yalanciDalga - 0.56f) * 2.4f);
            if (_dinamikBolge) { yakin = 0f; hataPayi = 0f; }   // kule taraması bitene kadar tılsım sakin kalır
            float gercekEtki = yakin * (Yaratik.Tip == VarlikTipi.Ruhsal ? 1f : 0.84f);
            float hedef = Mathf.Clamp01(Mathf.Max(gercekEtki, hataPayi));
            if (Aktor != null && Aktor.Gorunur) hedef = Mathf.Max(hedef, Mathf.Clamp01(1.15f - Aktor.Mesafe / 2.3f));
            if (Robot.Bozuldu) hedef = 0f;
            Tilsim01 = Mathf.Lerp(Tilsim01, hedef, 1f - Mathf.Exp(-2.8f * dt));

            // Odada boş bekleyip Tılsım'ın kalibre olmasını beklemek risklidir: yaratık yavaşça hırslanır
            if (_hareketsiz > 8f && !Saklaniyor && !KapiAcik && !Robot.Bozuldu)
                _ilgi = Mathf.Clamp(_ilgi + 0.007f * IlgiCarpani * dt, 0f, 1.3f);

            // Doğrudan ev içinden gelen yaratık sesleri: yaratık ilgi duymadan (ilk geçişte) kendini bedava ele vermez
            float ilgiSes = Mathf.InverseLerp(0.18f, 0.95f, _ilgi);
            float tehlike = Aktor != null ? Mathf.Clamp01(1.45f - Aktor.GercekMesafe / 2.8f) * ilgiSes : 0f;
            if (Yaratik.Id == YaratikId.Karakoncolos && Aktor != null && Aktor.GercekMesafe < 1.45f) tehlike = 0f; // çok yakında her şey susar
            TelsizSeviye = !Robot.Bozuldu ? tehlike : 0f;
            _sonCizirti -= dt;
            if (!Robot.Bozuldu && _sonCizirti <= 0f)
            {
                bool cal = tehlike > 0.26f && _rng.NextDouble() < tehlike * 0.62f;
                if (cal)
                {
                    _sonCizirti = 4.5f + (float)_rng.NextDouble() * 4.0f;
                    var sesKaynak = Aktor != null && Aktor.Gorunur ? Aktor.Konum2 : _bolge;
                    SesYonu(sesKaynak, out float pan, out bool arkada);
                    if (Yaratik.Id == YaratikId.Kikimora && _rng.NextDouble() < 0.5)
                        Ses?.YaratikSesiCal(_rng.NextDouble() < 0.5 ? YaratikId.Dullahan : YaratikId.Barghest, 0.38f + tehlike * 0.32f, pan, arkada);
                    else
                        Ses?.YaratikSesiCal(Yaratik.Id, 0.34f + tehlike * 0.44f, pan, arkada);
                    Buzzer("EF_TELSIZ");
                }
                else _sonCizirti = 1.6f;
            }
        }

        // ------------------------------------------------------------ aletler
        void AletleriGuncelle(Vector2 p, float dt)
        {
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            var robotIleri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            float prizmaMenzil = Robot.GucluFar ? 2.4f : 1.95f;

            for (int i = Yerdekiler.Count - 1; i >= 0; i--)
            {
                var y = Yerdekiler[i];
                var a2 = new Vector2(y.Konum.x, y.Konum.z);
                float d = Vector2.Distance(p, a2);
                Vector2 yon = d > 0.05f ? (a2 - p) / d : robotIleri;
                bool farPrizmada = Robot.FarAcik && d < prizmaMenzil && Vector2.Dot(robotIleri, yon) > 0.42f;
                y.Guncelle(dt, farPrizmada);
                y.Uzakta = 0f;

                if (y.Calinti || y.Bitti) continue;
                if (y.Tur == TurAleti.Tuz && y.GercekTepkiAldi) continue;
                // Mum kendiliğinden erir
                if (Ayar.SahaEgitimi && y.Tur == TurAleti.Mum) y.Omur = Mathf.Max(y.Omur, 20f);
                if (y.Tur == TurAleti.Mum && y.Omur <= 0f && !y.Sondu)
                {
                    y.Sondur(false);
                    Bildir("Mum eriyip söndü.");
                    Ses?.MumSondu();
                    if (Yaratik.Id == YaratikId.Ifrit && Vector2.Distance(a2, _bolge) < 1.8f)
                    {
                        _ilgi = 1.15f; _bekleme = 0f; _nefesArasi = 0f;
                        Olay("Ifrit mumun sönmesine öfkelendi");
                    }
                    continue;
                }
                if (_olay == "Zemheri" && (y.Tur == TurAleti.Mum || y.Tur == TurAleti.Diyapazon))
                {
                    if (y.Tur == TurAleti.Mum) y.Sondur(true); else y.Bitti = true;
                    continue;
                }
                if (y.Tur == TurAleti.Mum && y.Sondu) continue;

                // Robot alete çok yakınsa ya da Prizma'da far kapalıysa sayaç boşa yanmasın: geri çekilince gerilimli bekleyiş başlar
                if (d < 0.88f)
                {
                    y.YakinSure += dt;
                    y.SonrakiDeneme = Mathf.Max(y.SonrakiDeneme, Ayar.Egitim ? 3.0f : 4.2f);
                    if (y.YakinSure > 3.5f && !y.YakinUyarildi)
                    {
                        y.YakinUyarildi = true;
                        Bildir("Alete çok yakınsın, biraz geri çekilip izle.");
                    }
                    continue;
                }
                y.YakinSure = 0f;

                // Gümüş Diyapazon'un çınlaması daha uzaktan izlenir
                if (d > (y.Tur == TurAleti.Diyapazon && Ilerleme.Var("diyapazon_gumus") ? 3.3f : 2.25f)) continue;

                if (y.Tur == TurAleti.Prizma && !farPrizmada)
                {
                    y.FarsizSure += dt;
                    y.SonrakiDeneme = Mathf.Max(y.SonrakiDeneme, Ayar.Egitim ? 3.0f : 3.8f);
                    if (y.FarsizSure > 4.0f && !y.FarUyarildi)
                    {
                        y.FarUyarildi = true;
                        Bildir("Prizma karanlıkta yansıtmaz, farı ona tut.");
                    }
                    continue;
                }
                y.FarsizSure = 0f;

                bool egitimAleti = Ayar.SahaEgitimi && (y.Tur == TurAleti.Mum || y.Tur == TurAleti.Diyapazon);
                if (egitimAleti) y.SonrakiDeneme = Mathf.Min(y.SonrakiDeneme, 2.2f);
                y.SonrakiDeneme -= dt;
                if (y.SonrakiDeneme > 0f) continue;

                // Akıcı inceleme temposu: alet 5-8 sn bekleyip tutarlı tepki verir
                float zorlukEk = 0.6f * Mathf.Clamp((Ayar != null ? Ayar.Zorluk : 2) - 1, 0, 2);
                y.SonrakiDeneme = Ayar.Egitim
                    ? 3.8f + (float)_rng.NextDouble() * 2.0f
                    : (5.0f + zorlukEk) + (float)_rng.NextDouble() * 2.6f;

                var sonuc = Cekirdek.TurAletiDene(y.Tur, a2, p);
                if (sonuc.Tip == TepkiTipi.RobotCokYakin) continue;

                // Saha eğitiminde ve ilk işte uzaklaşıp bekleyince ilk tepki mutlaka gelir
                if (egitimAleti && sonuc.Tip != TepkiTipi.GercekTepki) sonuc.Tip = TepkiTipi.GercekTepki;
                if (Ayar.Egitim && _egitimAdim == 3 && sonuc.Tip == TepkiTipi.TepkiYok && Yaratik.EnerjiVarMi(sonuc.Enerji) && Vector2.Distance(a2, _bolge) < 1.8f)
                    sonuc.Tip = TepkiTipi.GercekTepki;
                if (sonuc.Tip == TepkiTipi.TepkiYok) { y.Denemeler.Add("tepki yok"); continue; }
                bool gercek = sonuc.Tip == TepkiTipi.GercekTepki;
                y.Denemeler.Add(gercek ? "gerçek tepki" : "sahte tepki");
                if (gercek && y.Tur == TurAleti.Tuz) y.GercekTepkiAldi = true;
                _ilgi = Mathf.Clamp(_ilgi + 0.032f, 0f, 1.3f);
                TepkiGoster(y, gercek, sonuc.Guc);
                if (_egitimAdim == 3) EgitimIlerle();
            }
        }

        void TepkiGoster(YerAleti y, bool gercek, float guc)
        {
            var id = Yaratik.Id;
            SesYonu(new Vector2(y.Konum.x, y.Konum.z), out float pan, out bool arkada);
            switch (y.Tur)
            {
                case TurAleti.Mum:
                    if (!gercek) { y.Titret(1.4f); break; }
                    if (Yaratik.Isi == IsiYonu.Sicak) { y.Harla(guc); Ses?.MumHarladi(pan, arkada); }
                    else { y.Sondur(true); Ses?.MumSondu(pan, arkada); }
                    break;
                case TurAleti.Tuz:
                    if (!gercek) { y.TuzIzi(null, 0.4f); Ses?.TuzIziCal(pan, arkada); break; }
                    y.TuzIzi(id, guc);
                    Ses?.TuzIziCal(pan, arkada);
                    if (id == YaratikId.Kobold && !y.Tasindi && _rng.NextDouble() < 0.65)
                    {
                        for (int den = 0; den < 8; den++)
                        {
                            var fark = new Vector3((float)_rng.NextDouble() - 0.5f, 0f, (float)_rng.NextDouble() - 0.5f) * 1.0f;
                            var aday = new Vector2(y.Konum.x + fark.x, y.Konum.z + fark.z);
                            if (Ev != null ? Ev.AcikZeminMi(aday) : Derinlik == null || Derinlik.EsyaBirakilabilirMi(new Vector3(aday.x, 0f, aday.y))) { y.Tasindi = true; y.Tasi(fark); break; }
                        }
                    }
                    if (id == YaratikId.Kobold) _ilgi = Mathf.Clamp(_ilgi + 0.07f, 0f, 1.3f);
                    break;
                case TurAleti.Diyapazon:
                    if (!gercek)
                    {
                        Ses?.DiyapazonCal(0.95f, 0.45f, pan, arkada);
                        y.Cinla(1.1f, false, false);
                        break;
                    }
                    float perde = id switch
                    {
                        YaratikId.Karakoncolos => 0.72f,
                        YaratikId.Kobold => 1.28f,
                        YaratikId.Gremlin => 1.18f,
                        YaratikId.Lampad => 1.06f,
                        YaratikId.Dullahan => 0.84f,
                        _ => 1.14f,
                    };
                    Ses?.DiyapazonCal(perde, 0.88f, pan, arkada);
                    y.Cinla(Ilerleme.Var("diyapazon_gumus") ? 4.6f : 3.0f, id == YaratikId.Karakoncolos, true);
                    _ilgi = Mathf.Clamp(_ilgi + 0.04f, 0f, 1.3f);   // çınlama da sestir
                    break;
                case TurAleti.Prizma:
                    Ses?.PrizmaYansidi(gercek ? 0.85f : 0.40f, pan, arkada);
                    if (!gercek) { y.Bant(new Color(1f, 1f, 1f, 0.55f), 0.42f); break; }
                    Color c = id switch
                    {
                        YaratikId.Kobold => new Color(1f, 1f, 0.85f),
                        YaratikId.Ifrit => new Color(1f, 0.5f, 0.12f),
                        YaratikId.Changeling => Color.HSVToRGB(Mathf.Repeat(Time.time * 0.3f, 1f), 0.8f, 1f),
                        YaratikId.Lampad => new Color(1f, 0.82f, 0.3f),
                        YaratikId.Kikimora => new Color(0.18f, 0.12f, 0.32f),
                        _ => new Color(0.5f, 0.7f, 1f)
                    };
                    y.Bant(c, id == YaratikId.Wisp ? 0.38f : guc);
                    break;
                default:
                    if (!gercek) { y.Ampul(0.28f, false); Ses?.AmpulTitredi(0.24f, pan, arkada); break; }
                    bool patla = id == YaratikId.Gremlin && _rng.NextDouble() < 0.7;
                    y.Ampul(guc, patla);
                    if (patla) { Ses?.AmpulPatladi(pan, arkada); y.Bitti = true; }
                    else Ses?.AmpulTitredi(0.62f, pan, arkada);
                    if (id == YaratikId.Barghest) Ses?.YaratikSesiCal(YaratikId.Barghest, 0.48f, pan, arkada);
                    break;
            }
            TepkiHissi(y, gercek, id);
            // Metin ya da buzzer ipucu verilmez: oyuncu mumu, tuz izini, çınlamayı ya da ampulü kendisi görüp duyar (kaçırırsa kaçırır!)
        }

        // ------------------------------------------------------------ yaratık
        float IlgiCarpani
        {
            get
            {
                int z = Ayar != null ? Mathf.Clamp(Ayar.Zorluk, 1, 3) : 2;
                float zc = z <= 1 ? 0.70f : z == 2 ? 0.86f : 1.08f;
                return (UyanikTur ? 1.20f : 1f) * (Ayar != null && Ayar.Egitim ? 0.52f : 1f) * RuhCarpani * zc;
            }
        }

        /// <summary>
        /// Tur keşifle başlar: oyuncu ilk Sinyal Kulesi'ne varana kadar yaratık yoktur, ses çıkarmaz, ilgi birikmez.
        /// Kule bulununca sakin gözlem süresi o andan başlar.
        /// </summary>
        void IlkKuleKontrol(Vector2 p)
        {
            if (_ilkKuleBulundu || Ayar == null || Ayar.KuleKurulum) return;
            foreach (var k in Kuleler)
            {
                if (k.Kapi || Vector2.Distance(p, k.Konum) > 1.9f) continue;
                _ilkKuleBulundu = true;
                _bekleme = Mathf.Max(_bekleme, 10f);
                _gorunmeSayaci = 10f + (float)_rng.NextDouble() * 6f;
                _ilgi = 0f;
                // Geç bulunan ilk kulede yaratık hemen üstüne gelmesin
                _nefesArasi = Mathf.Max(_nefesArasi, 30f);
                if (_tasmaZamani > 0f) _tasmaZamani = Mathf.Max(_tasmaZamani, TurSuresi + 45f);
                Olay("İlk kuleye ulaşıldı: " + k.Ad);
                return;
            }
        }

        /// <summary>Yalnız davranış denemesi: ilk kule bulunmuş sayılır, yaratık hemen gelebilir.</summary>
        public void DenemeKuleBulundu() { _ilkKuleBulundu = true; _dinamikBolge = false; }

        /// <summary>
        /// Arkadan çıkma yalnız sinsi türlere (Kikimora, Changeling) özgüdür. Diğer türler önce ön geniş açıyı,
        /// sonra yanları, en son çare olarak uzak arkayı dener. Seçilen yönde açık zemin yoksa sıradaki yön kullanılır.
        /// </summary>
        public bool HerYerdenBelir(Vector2 p, bool saldir)
        {
            bool sinsi = Yaratik.Id == YaratikId.Kikimora || Yaratik.Id == YaratikId.Changeling;
            bool arkadan = sinsi && _rng.NextDouble() < 0.45;
            // Kobold yeni dökülmüş tuzun yakınında ortaya çıkar
            var tuz = saldir ? null : Aktor.MerakliTuz(_bolge, 2.2f);
            var merkez = tuz != null ? new Vector2(tuz.Konum.x, tuz.Konum.z) : _bolge;
            if (arkadan && Aktor.Belir(p, Kaynak.Yaw, merkez, saldir, 180f, 120f)) return true;
            if (Aktor.Belir(p, Kaynak.Yaw, merkez, saldir, 0f, 110f)) return true;
            float yan = _rng.NextDouble() < 0.5 ? 1f : -1f;
            if (Aktor.Belir(p, Kaynak.Yaw, merkez, saldir, yan * 95f, 90f)) return true;
            if (Aktor.Belir(p, Kaynak.Yaw, merkez, saldir, -yan * 95f, 90f)) return true;
            return Aktor.Belir(p, Kaynak.Yaw, merkez, saldir, 180f, 120f);
        }

        float _barghestSayac;

        void YaratikGuncelle(Vector2 p, float dt)
        {
            if (Aktor == null) return;
            if (!_ilkKuleBulundu || _dinamikBolge)
            {
                _ilgi = 0f;
                Aktor.Guncelle(dt, p, Kaynak.Yaw, Hareket, Robot.FarAcik, true, _farAcikSure);
                return;
            }
            var id = Yaratik.Id;
            float dBolge = Vector2.Distance(p, _bolge);
            bool bolgede = dBolge < Cekirdek.BolgeYaricapi;
            float ses = Robot.MotorSesYaricapi(Hareket, UyanikTur && id == YaratikId.Dullahan);
            float kazanc = 0f;
            if (bolgede) kazanc += 0.011f;
            float sesDuy = id == YaratikId.Gremlin ? 1.75f : id == YaratikId.Dullahan ? (Robot.AktifVites == Vites.Yavas ? 0.55f : Robot.AktifVites == Vites.Hizli ? 2.4f : 1.65f) : id == YaratikId.Barghest ? 1.25f : 0.7f;
            if (Hareket && Aktor.GercekMesafe < ses + 0.85f) kazanc += 0.014f * sesDuy;
            if (id == YaratikId.Kikimora) kazanc += !Hareket && bolgede ? 0.022f : Hareket ? -0.02f : 0f;
            if (id == YaratikId.Gremlin && _hareketsiz > 3f) kazanc -= 0.035f;
            if (id == YaratikId.Kobold && Robot.FarAcik && _farAcikSure > 1.4f) kazanc -= 0.025f;
            if (id == YaratikId.Lampad && !Robot.FarAcik && !Hareket && bolgede) kazanc += 0.016f;
            if (!bolgede) kazanc -= 0.022f;
            if (Guvende && !_saklanmaGoruldu) kazanc -= 0.12f;
            if (KapiAcik || Robot.Bozuldu || _sonIsKalibre) kazanc = -1f;
            // İlk sakin gözlem evresinde yaratık gözüküp ürkütür ama öfke tavanına fırlamaz
            float ilgiTavan = _nefesArasi > 12f ? 0.68f : 1.3f;
            _ilgi = Mathf.Clamp(_ilgi + kazanc * IlgiCarpani * dt, 0f, ilgiTavan);
            // Robot bölgesinde durdukça her tür merak edip bir kez görünür. Huyu (fardan, hareketsizlikten hoşlanmamak)
            // yalnız kızmasını yavaşlatır, görünmesini engellemez.
            if (bolgede && !Guvende && !KapiAcik && !Robot.Bozuldu && !_sonIsKalibre) _ilgi = Mathf.MoveTowards(_ilgi, Mathf.Max(_ilgi, 0.12f), 0.02f * dt + Mathf.Max(0f, -kazanc * IlgiCarpani * dt));

            // Karakoncolos: kıpırdamayan robotun kamerasında soğuk nefesi buğu yapar
            float buguBas = Ayar.SahaEgitimi ? (_egAdim == EgitimAdimi.Bekle ? 2.5f : 999f) : 7.5f;
            if (id == YaratikId.Karakoncolos && bolgede && _hareketsiz > buguBas) Buz01 = Mathf.Max(Buz01, Mathf.Clamp01((_hareketsiz - buguBas) / 4f) * 0.6f);

            _bekleme -= dt;
            _gizliGecen = Aktor.Durum == YaratikAktor.Hal.Gizli ? _gizliGecen + dt : 0f;
            if (bolgede && _ilgi >= 0.05f && Aktor.Durum == YaratikAktor.Hal.Gizli && _kopyalar.Count == 0) _gorunmeSayaci -= dt;
            if (!Ayar.SahaEgitimi && Aktor.Durum == YaratikAktor.Hal.Gizli && _kopyalar.Count == 0 && _bekleme <= 0f && !Robot.Bozuldu && !_sonIsKalibre && !_yakalandi && !KapiAcik)
            {
                bool saldir = _ilgi >= 0.85f && _nefesArasi <= 0f && _gizliGecen >= PusuArasi;
                bool gorun = bolgede && _ilgi >= 0.08f && _gorunmeSayaci <= 0f && (TurSuresi - _sonGorunme > 13f);
                // Barghest saklanarak dolaşmaz: sakin dönemde hiç görünmez, görününce de üstüne yürür (oyun-wiki.md)
                if (id == YaratikId.Barghest && !Ayar.Egitim && _nefesArasi > 0f) gorun = false;
                if (saldir || gorun)
                {
                    if (HerYerdenBelir(p, saldir))
                    {
                        _sonGorunme = TurSuresi;
                        _gorunmeSayaci = (12f + (float)_rng.NextDouble() * 6f) / RuhCarpani;
                        // Kimi zaman oyalanmaz, odanın bir ucundan ötekine geçip gider
                        if (!saldir && _rng.NextDouble() < 0.34) Aktor.GecipGit(p, Kaynak.Yaw);
                        SesYonu(Aktor.Konum2, out float panY, out bool arkY);
                        Ses?.YaratikBelirdi(saldir, panY, arkY);
                        if (saldir) Ses?.YaratikSesiCal(id, 0.90f, panY, arkY);
                        else Ses?.YaratikSesiCal(id, 0.52f, panY, arkY);
                        if (id == YaratikId.Changeling && saldir) KopyaKoy(p);
                    }
                    else _bekleme = 1.5f;
                }
            }
            bool yakalamaAktif = (Cekirdek.Yakalama.Durum == YakalamaDurumu.Aktif || Cekirdek.Yakalama.Durum == YakalamaDurumu.KapatmaPenceresi) && Cekirdek.Yakalama.Doluyor;
            Aktor.YakalamaDirenci = yakalamaAktif;
            // Barghest: kendini belli ettikten kısa süre sonra doğrudan robotun üstüne yürür
            bool avlaniyor = id == YaratikId.Barghest && Aktor.Durum == YaratikAktor.Hal.Geziyor && Aktor.Gorunur && !yakalamaAktif && !Ayar.Egitim && !Ayar.SahaEgitimi && !Guvende;
            _barghestSayac = avlaniyor ? _barghestSayac + dt : 0f;
            if (_barghestSayac > 1.3f)
            {
                _barghestSayac = 0f;
                _ilgi = Mathf.Max(_ilgi, 0.6f);
                Aktor.Kiskirt();
                SesYonu(Aktor.Konum2, out float panB, out bool arkB);
                Ses?.YaratikSesiCal(id, 0.95f, panB, arkB);
            }
            // Gezinen yaratığın dibine girilince huyuna göre ya üstüne yürür ya da kaçar
            if (Aktor.Durum == YaratikAktor.Hal.Geziyor && Aktor.Gorunur && !yakalamaAktif && !Ayar.SahaEgitimi && Aktor.Mesafe < 0.75f && !Guvende)
            {
                if (Aktor.KacakHuylu) { if (Aktor.Mesafe < (Aktor.TuzBasinda ? 0.42f : 0.60f)) Aktor.Kac(9f); }
                else if (_ilgi > 0.30f && TurSuresi > 25f)
                {
                    Aktor.Kiskirt();
                    Ses?.YaratikSesiCal(id, 0.9f);
                }
            }
            Aktor.Guncelle(dt, p, Kaynak.Yaw, Hareket, Robot.FarAcik, Guvende && !_saklanmaGoruldu, _farAcikSure);
            if (_kopyalar.Count > 0)
            {
                _kopyaOmur -= dt;
                if (_kopyaOmur <= 0f) foreach (var k in _kopyalar) k.Kac(4f);
            }
            foreach (var k in _kopyalar) k.Guncelle(dt, p, Kaynak.Yaw, Hareket, Robot.FarAcik, Guvende && !_saklanmaGoruldu, _farAcikSure);

            // Changeling: kopyaya yaklaşan robota gerçeği arkadan saldırır
            for (int i = _kopyalar.Count - 1; i >= 0; i--)
            {
                var k = _kopyalar[i];
                if (k.Durum == YaratikAktor.Hal.Gizli && k.Sondu) { k.Yok(); _kopyalar.RemoveAt(i); continue; }
                if (k.Gorunur && k.Mesafe < 0.6f && !_kopyaYakin)
                {
                    _kopyaYakin = true;
                    k.Kac(5f);
                    Aktor.ArkadanGel(p, Kaynak.Yaw);
                }
            }

            // Saldırı: yaratık gelir, gerilir ve vurur. Hasarı yalnız isabet eden vuruş verir, geri çekilen robotu ıskalar
            if (Aktor.VurusBasladi)
            {
                SesYonu(Aktor.Konum2, out float panV, out bool arkV);
                Ses?.YaratikSesiCal(id, 1f, panV, arkV);
                if (_saklanmaGoruldu)
                {
                    Saklaniyor = false;
                    _saklanmaGoruldu = false;
                    if (YakinKule?.Gorsel != null) YakinKule.Gorsel.Saklaniyor = false;
                }
            }
            var vurus = Aktor.VurusSonucu;
            if (vurus == YaratikAktor.Vurus.Isabet) Saldiri();
            else if (vurus == YaratikAktor.Vurus.Iska) { Sarsinti = Mathf.Max(Sarsinti, 0.22f); Olay("Saldırıdan kaçıldı"); }
        }

        void KopyalariTemizle()
        {
            foreach (var k in _kopyalar) k.Yok();
            _kopyalar.Clear();
            _kopyaOmur = 0f;
        }

        void KopyaKoy(Vector2 p)
        {
            KopyalariTemizle();
            int n = UyanikTur && _olay == "Kalabalik" ? 3 : 1;
            for (int i = 0; i < n; i++)
            {
                var k = YaratikAktor.Yap(this, YaratikId.Changeling, true);
                if (k.Belir(p, Kaynak.Yaw + (i - n / 2) * 35f, _bolge, true)) _kopyalar.Add(k); else k.Yok();
            }
            Aktor.GizliTakip(p, Kaynak.Yaw);
            _bekleme = 14f;
            _nefesArasi = Mathf.Max(_nefesArasi, 12f);
            _kopyaOmur = 11f;
            _kopyaYakin = false;
        }

        void Saldiri()
        {
            var id = Yaratik.Id;
            if (Ayar.SahaEgitimi || Ilerleme.Olumsuz || _hasarKorumasi > 0f || Guvende) { Aktor.GeriCekil(1.6f, false); return; }
            Sarsinti = 1f;
            Parazit01 = 1f;
            HaptikGuclu?.Invoke();
            DarbeHissi(id != YaratikId.Wisp);
            Ses?.YaratikSesiCal(id, 1f);
            if (id == YaratikId.Wisp)
            {
                // Wisp gövdeye değil pile dokunur
                Robot.EkTuket(25f);
                Ses?.BataryaDusukCal();
                Buzzer("EF_EMIS");
                Olay("Wisp pile dokundu");
                Bildir("Soğuk bir ışık değdi, pil bir anda düştü!");
            }
            else
            {
                Robot.HasarAl(1);
                Ses?.HasarCal();
                Buzzer("EF_HASAR");
                Olay("Saldırı: " + Yaratik.Ad);
                if (!Robot.Bozuldu) Bildir(id == YaratikId.Gremlin ? "Bir şey robotun üstüne atladı!" : "Robot darbe aldı!");
                if (id == YaratikId.Gremlin && Robot.FarAcik && _rng.NextDouble() < 0.6) { Robot.FarAcik = false; if (Link != null) Link.State.Led = false; }
            }
            // Art arda darbe yok: uzun koruma payı. İnatçı türler zor turlarda geri çekilip bir kez daha kovalar
            _hasarKorumasi = 7.5f;
            bool sonCan = Robot.Hasar >= Robot.EfektifMaksHasar - 1;
            bool tekrar = !Aktor.VurKacHuylu && !sonCan && (UyanikTur || Ayar.Zorluk >= 3) && _rng.NextDouble() < 0.35;
            Aktor.GeriCekil(tekrar ? 3.2f : 1.2f, tekrar, 11f);
            _ilgi = 0.22f;
            _bekleme = 12f;
            // Saldırı sonrası nefes arası: zorluğa ve kalan cana göre dengeli gerilim-rahatlama ritmi
            _nefesArasi = NefesSuresi();
            if (UyanikTur && !_kuleKirildi && _rng.NextDouble() < 0.5) KuleKir();
        }

        void KuleKir()
        {
            var adaylar = Kuleler.FindAll(k => !k.Kapi && !k.Kirik);
            if (adaylar.Count == 0) return;
            var k = adaylar[_rng.Next(adaylar.Count)];
            k.Kirik = true;
            k.KirilmaZamani = TurSuresi;
            if (k.Gorsel != null) k.Gorsel.Kirik = true;
            _kuleKirildi = true;
            Olay("Kule saldırıya uğradı: " + k.Ad);
            Bildir("Bir Sinyal Kulesi hasar gördü. Yanına gidip tamir et.", 5f);
            Ses?.DonanimUyariCal();
            Buzzer("EF_ALARM");
        }

        // ------------------------------------------------------------ yakalama
        void YakalamaGuncelle(float dt)
        {
            var y = Cekirdek.Yakalama;
            _yakalamaGecikme = 0f;
            _yakalamaItme = 0f;
            _kapiTamirGideri = _kapiTamirAvans = 0;
            ArkaTehlike01 = ArkaTehlikeYon = 0f;
            if (YakalamaSoguma > 0f)
            {
                YakalamaSoguma = Mathf.Max(0f, YakalamaSoguma - dt);
                if (YakalamaSoguma <= 0f)
                {
                    YenidenHazirla();
                }
                _yakalamaBasiliOnceki = YakalamaBasili;
                return;
            }
            if (!YakalamaBasili) _bosYakalamaUyarildi = false;
            if (SeciliYakalama < 0 || _yakalandi) { _yakalamaBasiliOnceki = YakalamaBasili; return; }
            bool birakti = _yakalamaBasiliOnceki && !YakalamaBasili;
            _yakalamaBasiliOnceki = YakalamaBasili;
            float mesafe = Aktor != null && Aktor.Gorunur && !Aktor.Kopya ? Aktor.Mesafe : 9f;
            if (Yaratik.Id == YaratikId.Changeling && _kopyalar.Count > 0 && Aktor.Durum == YaratikAktor.Hal.Gizli) mesafe = 9f;
            var once = y.Durum;
            if (YakalamaBasili && once == YakalamaDurumu.Hazir && mesafe > 1.95f)
            {
                if (!_bosYakalamaUyarildi)
                {
                    _bosYakalamaUyarildi = true;
                    Bildir("Yakında görünen bir varlık yok. Biraz yaklaşıp BASILI TUT.");
                    Ses?.DonanimUyariCal();
                }
                return;
            }
            if (YakalamaBasili && once == YakalamaDurumu.Hazir) _yakalamaDenendi = true;
            // Gramofon tutarken hafif fren kaymasını hareket sayma
            bool hareketYak = y.SeciliAlet == YakalamaAleti.Gramofon && YakalamaBasili
                ? (Kaynak != null && Mathf.Abs(Kaynak.Hiz) > 0.08f)
                : Hareket;
            var etki = Cekirdek.YakalamaGuncelle(new YakalamaGirdisi
            {
                DeltaZaman = dt,
                YaratikMesafesi = mesafe,
                RobotHareketEdiyor = hareketYak,
                FarAcik = Robot.FarAcik,
                TelsizAcik = Robot.TelsizAcik,
                KullanBasili = YakalamaBasili,
                KapatTetiklendi = birakti,
            });
            if (etki.Kurtuldu)
            {
                Olay("Varlık kilitten kurtuldu");
                // İlk Taşma görevindeysek veya uyanık turdaysak kurtulma kovalamacası uyanık olayı ateşler!
                if (_tasmaZamani > 0f && !_tasmaOldu) _tasmaZamani = Mathf.Min(_tasmaZamani, TurSuresi + 4f);
                ElindenKacti("Kilitten kurtuldu!", true);
                return;
            }
            if (etki.FariZorlaAc) { Robot.FarAcik = true; if (Link != null) Link.State.Led = true; Bildir("Far kendi kendine yandı! Hemen kapat."); }
            Parazit01 = Mathf.Max(Parazit01, etki.KameraParazit * (y.Durum == YakalamaDurumu.Aktif ? 0.6f : 0f));
            _yakalamaGecikme = etki.KontrolGecikmesi;
            if (!Ayar.SahaEgitimi && Mathf.Abs(etki.ItmeCekmeKuvveti) > 0.1f && (y.Durum == YakalamaDurumu.Aktif || y.Durum == YakalamaDurumu.KapatmaPenceresi))
            {
                _yakalamaItme = etki.ItmeCekmeKuvveti;
                Sarsinti = Mathf.Max(Sarsinti, 0.28f);
                _itmeUyari -= dt;
                if (_itmeUyari <= 0f) { _itmeUyari = 4f; Bildir(etki.ItmeCekmeKuvveti < 0 ? "Seni kendine çekiyor! Geri sür." : "Robotu itiyor! İleri diren."); }
            }
            // Changeling: aynada kendi gerçek yüzünü görünce bir an donar (oyun-wiki.md)
            if (Yaratik.Id == YaratikId.Changeling && y.SeciliAlet == YakalamaAleti.Ayna && y.Durum == YakalamaDurumu.Aktif && y.Doluyor && !_changelingDondu)
            {
                _changelingDondu = true;
                Aktor?.Don(1.6f);
                Ses?.AynaParladi();
                Bildir("Aynada kendi yüzünü gördü, bir an dondu!");
            }
            // Karakoncolos: karanlıktan adınla seslenir, o an bilerek kıpırdarsan kaçar (oyun-wiki.md)
            if (Yaratik.Id == YaratikId.Karakoncolos && y.Durum == YakalamaDurumu.Aktif && !y.YanlisAlet)
            {
                _cagriSaat -= dt;
                if (!_cagriBekliyor && _cagriSaat <= 0f)
                {
                    _cagriBekliyor = true;
                    _cagriLutfu = Ayar.SahaEgitimi ? 1.1f : 0.65f; // tepki payı
                    _cagriSaat = 1.9f;
                    Buzzer("EF_CAGRI");
                    Ses?.YaratikSesiCal(YaratikId.Karakoncolos, 1f);
                    Bildir("Karanlıktan biri adınla seslendi... Kıpırdama!");
                }
                else if (_cagriBekliyor)
                {
                    _cagriLutfu -= dt;
                    if (_cagriLutfu <= 0f && _sonHamJoy.sqrMagnitude > 0.04f)
                    {
                        _cagriBekliyor = false;
                        y.BasarisizYap("Karakoncolos kacti");
                        ElindenKacti("Kıpırdadın, termostan kaçtı!", true);
                        return;
                    }
                    if (_cagriSaat <= 0f) { _cagriBekliyor = false; _cagriSaat = 6f; }
                }
            }
            else _cagriBekliyor = false;
            if (y.Durum != once)
            {
                if (y.Durum == YakalamaDurumu.Aktif)
                {
                    _changelingDondu = false;
                    _cagriSaat = 2.6f;
                    Buzzer("EF_KAYIT_BASLA");
                    if (y.SeciliAlet == YakalamaAleti.Ayna) Ses?.AynaParladi();
                    // İlk Taşma görevindeysek doğru yakalama aletiyle kilide girince kule taşması da tetiklenebilir
                    if (_tasmaZamani > 0f && !_tasmaOldu && y.SeciliAlet == Yaratik.YakalamaAleti)
                        _tasmaZamani = Mathf.Min(_tasmaZamani, TurSuresi + 3f);
                }
                else if (y.Durum == YakalamaDurumu.KapatmaPenceresi) { Bildir("Şimdi bırak ve kapat!", 2.5f); Ses?.KapatmaPenceresiCal(); Buzzer("EF_ZIL"); HaptikGuclu?.Invoke(); }
                else if (y.Durum == YakalamaDurumu.Yakalandi)
                {
                    if (y.SeciliAlet == YakalamaAleti.CamFanus) Ses?.FanusKapandi();
                    else if (y.SeciliAlet == YakalamaAleti.Termos) Ses?.TermosKapandi();
                    else if (y.SeciliAlet == YakalamaAleti.Ayna) Ses?.AynaParladi();
                    YakalamaBitti(Yaratik.Ad + " yakalandı. Kapı'dan teslim et.");
                }
                else if (y.Durum == YakalamaDurumu.Basarisiz)
                {
                    bool yanlis = y.YanlisAlet;
                    if (y.SeciliAlet == YakalamaAleti.LeydenSisesi && y.TasmaylaBitti) { Parazit01 = 1f; Ses?.AmpulPatladi(); }
                    ElindenKacti(yanlis ? "Bu alet onu tutmadı!"
                        : y.SeciliAlet == YakalamaAleti.LeydenSisesi ? "Şişe aşırı yüklendi!" : "Geç kaldın, alet dayanmadı!", !yanlis);
                }
            }
        }

        void YakalamaBitti(string mesaj)
        {
            _cagriBekliyor = false;
            Bildir(mesaj, 4f);
            CancelInvoke(nameof(YenidenHazirla));
            _yakalandi = true;
            Ses?.YakalamaBasariliCal();
            Buzzer("EF_YAKALANDI");
            YutulmaHissi();
            Aktor?.Yakalandi();
            KopyalariTemizle();
            Olay("Yakalandı: " + Yaratik.Ad);
            if (!Ayar.SahaEgitimi) TelsizIste("yakalandi", 2.2f);
            if (UyanikTur) Ilerleme.V.UyanikYakalanan++;
            if (SeciliYakalama >= 0 && SeciliYakalama < 3) Slotlar[SeciliYakalama] = default;
            SeciliYakalama = -1;
            if (!Ayar.SahaEgitimi) GorevAyarla("Varlık muhafazada. Pil bitmeden Kapı'ya dön ve teslim et.");
        }

        /// <summary>
        /// Yakalama tutmadı: alet elden fırlayıp öne düşer, varlık önce geri çekilir. Kovalayan türler sonra üstüne gelir,
        /// ürkek türler gözden kaybolup bir süre sonra döner. Robot burada hasar almaz, hasarı yalnız vuruş verir.
        /// </summary>
        void ElindenKacti(string mesaj, bool dogruAlet)
        {
            _cagriBekliyor = false;
            CancelInvoke(nameof(YenidenHazirla));
            YakalamaSoguma = 0.8f;
            Sarsinti = Mathf.Max(Sarsinti, 0.85f);
            Parazit01 = Mathf.Max(Parazit01, 0.6f);
            HaptikGuclu?.Invoke();
            Ses?.YakalamaBasarisizCal();
            Ses?.YaratikSesiCal(Yaratik.Id, 1f);
            Buzzer("EF_ALARM");
            AletDusur();
            Bildir(mesaj + " Alet elinden fırladı.", 4f);
            if (Aktor == null) return;
            bool kovala = !Aktor.KacakHuylu || (Ayar.Zorluk >= 4 && _rng.NextDouble() < 0.35);
            _hasarKorumasi = Mathf.Max(_hasarKorumasi, 2f);
            Aktor.GeriCekil(kovala ? (dogruAlet ? 2.4f : 3.2f) : 1.3f, kovala, 8f);
            _ilgi = kovala ? 1f : 0.5f;
            _nefesArasi = 0f;
            _bekleme = 5f;
            _gorunmeSayaci = 7f;
            _sonGorunme = TurSuresi - 8f;
            // Doğru yakalama aletiyle temas edip kaçırdıysa uyanık olay devreye girer (teşhisi asla bozmaz!)
            if (dogruAlet && UyanikTur && !_uyanikOldu) _uyanikZamani = Mathf.Min(_uyanikZamani > 0f ? _uyanikZamani : 999f, TurSuresi + 5f);
        }

        void YenidenHazirla()
        {
            if (SeciliYakalama >= 0 && SeciliYakalama < 3 && Slotlar[SeciliYakalama].Dolu && Slotlar[SeciliYakalama].Yakalama
                && Cekirdek.Yakalama.Durum == YakalamaDurumu.Basarisiz)
                Cekirdek.Yakalama.AletHazirla((YakalamaAleti)Slotlar[SeciliYakalama].Alet);
        }

        public float YakalamaDolum => Cekirdek.Yakalama.Dolum;
        public float YakalamaTehlike => Cekirdek.Yakalama.Tehlike;
        public YakalamaDurumu YakalamaDurum => Cekirdek.Yakalama.Durum;
        public bool YakalamaDoluyor => Cekirdek.Yakalama.Doluyor;
        public bool YakalamaZayifladi => Cekirdek != null && Cekirdek.Yakalama != null && Cekirdek.Yakalama.Zayifladi;

        public string YakalamaIpucuCanli
        {
            get
            {
                if (SeciliYakalama < 0 || Cekirdek == null) return "";
                var y = Cekirdek.Yakalama;
                float mesafe = Aktor != null && Aktor.Gorunur && !Aktor.Kopya ? Aktor.Mesafe : 9f;
                if (y.Durum == YakalamaDurumu.KapatmaPenceresi)
                    return "ŞİMDİ BIRAK VE KAPAT!";
                if (y.Durum == YakalamaDurumu.Yakalandi)
                    return "YAKALANDI — KAPI'YA DÖN";
                if (y.Durum == YakalamaDurumu.Basarisiz)
                    return "";
                if (y.Durum == YakalamaDurumu.Aktif)
                {
                    if (y.Doluyor) return "KİLİTLENDİ — BASILI TUT!";
                    if (!YakalamaBasili) return "BASILI TUTMAYA DEVAM ET";
                    // Yalnız genel fiziksel durum söylenir; yaratığa özel zayıflıklar Saha Kitabı'ndan öğrenilir (spoiler yok!)
                    float menzil = y.SeciliAlet switch
                    {
                        YakalamaAleti.CamFanus => 1.25f,
                        YakalamaAleti.Gramofon => 1.85f,
                        YakalamaAleti.Termos => 1.65f,
                        _ => 1.75f,
                    };
                    if (mesafe > menzil) return "MESAFE UZAK — BİRAZ YAKLAŞ";
                    if (y.SeciliAlet == YakalamaAleti.Gramofon && Hareket) return "KAYIT İÇİN ROBOTU DURDUR";
                    return "ÇEKİM TUTMUYOR — BIRAK YA DA KONUMUNU DEĞİŞTİR";
                }
                if (y.Zayifladi)
                    return mesafe <= 1.95f ? "ZAYIFLADI — BASILI TUT VE BİTİR!" : "VARLIK ZAYIFLADI — YAKLAŞIP BİTİR";
                if (mesafe <= 1.95f) return "VARLIK ÖNÜNDE — BASILI TUT";
                return "VARLIK BELİRİNCE YAKLAŞ VE BASILI TUT";
            }
        }

        // ------------------------------------------------------------ Taşma ve uyanık olaylar
        void OlaylariGuncelle(Vector2 p, float dt)
        {
            if (_tasmaZamani > 0f && !_tasmaOldu && _ilkKuleBulundu && TurSuresi > _tasmaZamani)
            {
                _tasmaOldu = true;
                Ilerleme.V.TasmaOldu = true;
                Ilerleme.Kaydet();
                UyanikTur = true;
                Cekirdek.Uyandir();
                if (SeciliYakalama >= 0 && SeciliYakalama < 3 && Slotlar[SeciliYakalama].Dolu && Slotlar[SeciliYakalama].Yakalama)
                    Cekirdek.Yakalama.AletHazirla((YakalamaAleti)Slotlar[SeciliYakalama].Alet);
                foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = 1f;
                Ses?.TasmaUyariCal();
                Buzzer("EF_TASMA");
                Parazit01 = 1f;
                Sarsinti = 1f;
                Olay("Kuleler aşırı yüklendi");
                Bildir("Sinyal kuleleri aşırı yüklendi! Mühürler çatlıyor — içerideki varlık uyandı!", 6.5f);
                // Bir anda tam öfkeye fırlayıp ucuz darbe vurmaz; gerilimi belirgin yükseltir
                _ilgi = Mathf.Max(_ilgi, 0.56f);
                _bekleme = 6f;
                // Yaratığa özel uyanık olay yalnız doğru yakalama aletiyle kilide girince/kurtulunca başlar (teşhisi ele vermez!)
            }
            if (_tasmaOldu) foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = Mathf.MoveTowards(k.Gorsel.Parlama, Ayar.SonIs && !_sonIsKalibre ? 0.35f : 0f, dt * 0.15f);
            if (Ayar.SonIs && !_sonIsKalibre) foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = Mathf.Max(k.Gorsel.Parlama, 0.3f);

            if (UyanikTur && !_uyanikOldu && _uyanikZamani > 0f && TurSuresi > _uyanikZamani && !Robot.Bozuldu && !_sonIsKalibre && !_yakalandi && !KapiAcik)
            {
                _uyanikOldu = true;
                UyanikOlayBaslat(p);
            }
            if (_olay != "" && TurSuresi > _olayBitis) UyanikOlayBitir();
            switch (_olay)
            {
                case "KorUcus":
                    Statik01 = 1f;
                    if (Hareket && Aktor != null && !Aktor.Tehlikeli) Aktor.ArkadanGel(p, Kaynak.Yaw);
                    break;
                case "GozKamastirma":
                    if (Aktor != null && Aktor.Gorunur)
                    {
                        var d = Aktor.Konum2 - p;
                        float aci = Mathf.Abs(Mathf.DeltaAngle(Kaynak.Yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg));
                        Kamasma01 = Mathf.Clamp01(1f - aci / 50f);
                    }
                    else Kamasma01 = Mathf.MoveTowards(Kamasma01, 0f, dt * 2f);
                    break;
                case "Kabus":
                    if (_hareketsiz > 5f) { Karanlik01 = Mathf.MoveTowards(Karanlik01, 0.9f, dt * 0.5f); Robot.EkTuket(dt * 0.8f); }
                    else { Karanlik01 = Mathf.MoveTowards(Karanlik01, 0f, dt); if (Hareket && Karanlik01 <= 0.01f && _hareketsiz < 0.1f && TurSuresi > _olayBitis - 18f) UyanikOlayBitir(); }
                    break;
                case "Emis":
                    Robot.EkTuket(dt * 3f);
                    Parazit01 = Mathf.Max(Parazit01, 0.25f);
                    if (Robot.FarAcik) { UyanikOlayBitir(); Bildir("Far ışığı onu ürküttü, bir şey robottan koptu."); Aktor?.Kac(15f); }
                    break;
                case "Uluma":
                    _ilgi = 1.2f;
                    break;
                case "KesikBas":
                    _kesikBasSure -= dt;
                    if (_kesikBasSure <= 0f && Aktor != null && !Aktor.Tehlikeli && Vector2.Distance(p, Aktor.BasKonum) < 1.1f && Hareket && Robot.AktifVites != Vites.Yavas)
                    { Aktor.ArkadanGel(p, Kaynak.Yaw); _ilgi = 1.2f; }
                    break;
                case "AlevDuvari":
                    if (!Ilerleme.Olumsuz && Aktor != null && Aktor.AlevDuvariCarptiMi(p, Robot.FarAcik) && Hareket && _hasarKorumasi <= 0f && TurSuresi - _sonAlevHasar > 2f)
                    { _sonAlevHasar = TurSuresi; _hasarKorumasi = 2.0f; Robot.HasarAl(1); Ses?.HasarCal(); Parazit01 = 1f; Bildir("Alevlerin içinden geçtin!"); }
                    break;
            }
        }

        void UyanikOlayBaslat(Vector2 p)
        {
            var id = Yaratik.Id;
            _olay = id switch
            {
                YaratikId.Karakoncolos => "Zemheri", YaratikId.Kobold => "Hirsizlik", YaratikId.Gremlin => "KorUcus",
                YaratikId.Ifrit => "AlevDuvari", YaratikId.Barghest => "Uluma", YaratikId.Changeling => "Kalabalik",
                YaratikId.Lampad => "GozKamastirma", YaratikId.Dullahan => "KesikBas", YaratikId.Kikimora => "Kabus", _ => "Emis"
            };
            _olayBitis = TurSuresi + (_olay == "KorUcus" ? 4.5f : _olay == "Zemheri" ? 7f : _olay == "Kabus" ? 25f : _olay == "Hirsizlik" ? 0.1f : 12f);
            Olay("Uyanık olay: " + _olay);
            switch (_olay)
            {
                case "Zemheri": Buz01 = 1f; Ses?.SogukUyariCal(); Bildir("Bir anda ayaz çöktü. Robot ağırlaştı."); break;
                case "Hirsizlik":
                    int dolu = Array.FindIndex(Slotlar, s => s.Dolu);
                    if (dolu >= 0)
                    {
                        var s = Slotlar[dolu];
                        Slotlar[dolu] = default;
                        if (SeciliYakalama == dolu) YakalamaSifirla();
                        var yer = new Vector3(p.x, 0f, p.y);
                        for (int den = 0; den < 16; den++)
                        {
                            float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                            var aday = new Vector2(p.x + Mathf.Cos(a) * 1.05f, p.y + Mathf.Sin(a) * 1.05f);
                            var aday3 = new Vector3(aday.x, 0f, aday.y);
                            if ((Ev == null || Ev.AcikZeminMi(aday)) && (Derinlik == null || Derinlik.EsyaBirakilabilirMi(aday3)))
                            { yer = aday3; break; }
                        }
                        var y = YerAleti.Calintiyap(this, s, yer);
                        Yerdekiler.Add(y);
                        Ses?.YaratikSesiCal(YaratikId.Kobold, 1f);
                        Bildir("Bir şey kıkırdayarak " + s.Ad + " aletini kaptı!");
                    }
                    break;
                case "KorUcus": Bildir("Görüntü kesildi! Dur."); Ses?.DonanimUyariCal(); break;
                case "AlevDuvari": Aktor?.AlevDuvari(p, Kaynak.Yaw); Bildir("Önüne bir alev duvarı çekildi. Farı kapatınca zayıf yeri görünür."); break;
                case "Uluma": Buzzer("EF_ULUMA"); Ses?.YaratikSesiCal(YaratikId.Barghest, 1f); Bildir("Uzun bir uluma... Yerini biliyor."); _bekleme = 0f; _nefesArasi = 0f; break;
                case "Kalabalik": KopyaKoy(p); Bildir("Etrafında birden çok gölge belirdi."); break;
                case "GozKamastirma": Aktor?.Belir(p, Kaynak.Yaw, _bolge, false); Bildir("Bir meşale parladı. Ona bakma."); break;
                case "KesikBas": _kesikBasSure = 1.6f; Aktor?.BasBirak(p, Kaynak.Yaw); Bildir("Önünde yerde bir şey var. Yavaş viteste sessizce geç."); break;
                case "Kabus": Ses?.YaratikSesiCal(YaratikId.Kikimora, 0.85f); Bildir("Hava ağırlaştı... Durursan karanlık çöker, hareket et!"); break;
                case "Emis":
                    if (Robot.FarAcik) { Robot.FarAcik = false; if (Link != null) Link.State.Led = false; }
                    Buzzer("EF_EMIS");
                    Bildir("Far söndü, pil hızla düşüyor! Farı hemen yak!");
                    break;
            }
        }

        void UyanikOlayBitir()
        {
            if (_olay == "") return;
            if (_olay == "Zemheri") Buz01 = 0.3f;
            if (_olay == "AlevDuvari" || _olay == "KesikBas") Aktor?.OlayTemizle();
            _olay = "";
            Statik01 = 0f;
            Kamasma01 = 0f;
        }

        public string AktifOlay => _olay;
        /// <summary>Geliştirici denemesi: bu türün uyanık olayını hemen başlatır.</summary>
        public void DenemeOlay() { UyanikOlayBitir(); UyanikOlayBaslat(Kaynak.Konum); }
        /// <summary>Geliştirici denemesi: ilk sakin dönemi ve görünme beklemesini atlar.</summary>
        public void DenemeSakinligiBitir() { _nefesArasi = 0f; _gorunmeSayaci = 0f; _bekleme = 0f; _sonGorunme = -99f; _ilgi = Mathf.Max(_ilgi, 0.3f); }

        /// <summary>Geliştirici denemesi: can gitmeden darbe hissini (cam çatlağı, sarsıntı, titreşim) gösterir.</summary>
        public void DenemeDarbe() => DarbeHissi(true);

        /// <summary>Kayıtlı odada "Oto-Tur İzleme" modu için 3B yaratığı kameranın önünde belirgin biçimde sergiler.</summary>
        public void OtoYaratikGoster()
        {
            if (Aktor == null || Kaynak == null) return;
            var p = Kaynak.Konum;
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            var hedef = p + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 1.9f;
            Aktor.AcikSergile = true;
            Aktor.Belir(p, Kaynak.Yaw, hedef, false);
            Bildir(Yaratik.Ad + " koridorda belirdi.");
            Ses?.YaratikSesiCal(Yaratik.Id, 0.85f);
        }

        // ------------------------------------------------------------ ekran ve eğitim
        void EkranEtkileri(float dt)
        {
            float parazitHedef = 0f;
            if (Sinyal01 < 0.35f) parazitHedef = (0.35f - Sinyal01) * 2f;
            if (YakinKule != null && YakinKule.Kirik) parazitHedef = Mathf.Max(parazitHedef, 0.45f);
            if (Robot.Bozuldu) { parazitHedef = 1f; Statik01 = Mathf.MoveTowards(Statik01, 0.9f, dt * 0.45f); }
            if (Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.5f && (Yaratik.Id == YaratikId.Barghest || Yaratik.Id == YaratikId.Gremlin)) parazitHedef = Mathf.Max(parazitHedef, 0.3f);
            parazitHedef = Mathf.Max(parazitHedef, Robot.Hasar * 0.08f);
            Parazit01 = Mathf.MoveTowards(Parazit01, parazitHedef, dt * 0.8f);
            Sarsinti = Mathf.MoveTowards(Sarsinti, 0f, dt * 2f);
            // Kontrollü far titremesi (10 Ara kararı): normal sürüşte 0, yalnız elektrikli yaratık yakında / saldırı / düşük pilde titrer
            float titremeHedef = 0f;
            if (Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 2.2f && Yaratik.EnerjiVarMi(Enerji.Elektrik))
                titremeHedef = Mathf.Max(titremeHedef, Mathf.Clamp01(1.1f - Aktor.Mesafe / 2.2f) * 0.85f);
            if (Sarsinti > 0.15f) titremeHedef = Mathf.Max(titremeHedef, Sarsinti * 0.9f);
            if (!Robot.Bozuldu && Robot.Batarya < 0.18f)
                titremeHedef = Mathf.Max(titremeHedef, Mathf.InverseLerp(0.18f, 0.03f, Robot.Batarya) * 0.65f);
            FarTitreme01 = Mathf.MoveTowards(FarTitreme01, titremeHedef, dt * 2.4f);
            if (_olay != "Zemheri") Buz01 = Mathf.MoveTowards(Buz01, 0f, dt * 0.15f);
            if (_olay != "Kabus") Karanlik01 = Mathf.MoveTowards(Karanlik01, 0f, dt);
            bool plakKaydi = Yaratik.Id == YaratikId.Dullahan && !_yakalandi && SeciliYakalama >= 0 && Cekirdek.Yakalama.SeciliAlet == YakalamaAleti.Gramofon
                && (YakalamaDurum == YakalamaDurumu.KapatmaPenceresi || (YakalamaDurum == YakalamaDurumu.Aktif && YakalamaDoluyor));
            KayitKarartma01 = Mathf.MoveTowards(KayitKarartma01, plakKaydi ? Mathf.Lerp(0.55f, 0.95f, Mathf.Clamp01(YakalamaDolum * 1.6f)) : 0f, dt * (plakKaydi ? 1.1f : 1.4f));
            _foto = Mathf.MoveTowards(_foto, 0f, dt * 4f);
            if (Sinyal01 < 0.25f && TurSuresi - _sonSinyalUyari > 12f) { _sonSinyalUyari = TurSuresi; Bildir("Sinyal zayıf. En yakın kuleye git."); }
        }

        public float FotoFlas => _foto;

        void Egitim(Vector2 p)
        {
            if (_egitimAdim < 0) return;
            var kapi = Kuleler.Find(k => k.Kapi);
            switch (_egitimAdim)
            {
                case 0: if (kapi != null && Vector2.Distance(p, kapi.Onu) > 0.6f) EgitimIlerle(); break;
                case 1: if (Tilsim01 > 0.35f) EgitimIlerle(); break;
                case 5: if (TurSuresi > _egitimSaat + 45f) EgitimIlerle(); break;
            }
        }
        float _egitimSaat;

        void EgitimIlerle()
        {
            _egitimAdim++;
            _egitimSaat = TurSuresi;
            GorevAyarla(_egitimAdim switch
            {
                1 => "Tılsım hareketlenene kadar odaların derinliğine doğru ilerle.",
                2 => "Hava ağırlaştı. Yanındaki mumu zemine bırakabilirsin.",
                3 => "Biraz geri çekil ve sessizce izle. Yakında durursan kendini göstermez.",
                4 => "Gördüğünü unutmadan Defter'e not düşebilirsin.",
                5 => "Karanlıktan ses yükselir ya da tehlike yaklaşırsa en yakın sinyal kulesine sığın.",
                _ => "Emin olduğunda teşhisini Defter'de işaretle ve Kapı'ya dön.",
            });
            if (_egitimAdim >= 6) _egitimAdim = -1;
            Ses?.EpostaGeldi();
        }

        // ------------------------------------------------------------ tur sonu
        public KayitliRapor Bitir()
        {
            if (!Aktif) return Rapor;
            Aktif = false;
            KuleSayisiniSakla();
            Bitti = true;
            Kaynak?.Durdur();
            if (Link != null) Link.State.Led = false;
            Buzzer("EF_KAPANIS");
            if (!Robot.Bozuldu && !Ayar.KuleKurulum) TelsizSoyle("bitti");
            var v = Ilerleme.V;
            var teshis = Cekirdek.Defter.SeciliTeshis;
            bool dogru = teshis.HasValue && teshis.Value == Yaratik.Id;
            // Robot dönemediyse yakalanan varlık da teslim edilemez
            bool teslim = _yakalandi && !Robot.Bozuldu;
            if (_yakalandi && !teslim) Olay("Yakalanan varlık robotla birlikte kayboldu");
            // Öğreticide kayıp ve onarımı şirket karşılar: yeni operatör korkmadan dener
            bool ogretici = Ayar.Egitim || Ayar.SahaEgitimi;
            var hesap = new List<string>();
            int kazanc = 0, gider = 0, tp = 0;
            void Gelir(string ad, int tutar) { if (tutar > 0) { kazanc += tutar; hesap.Add(ad + "|" + tutar); } }
            void Kesinti(string ad, int tutar) { if (tutar > 0) { gider += tutar; hesap.Add(ad + "|-" + tutar); } }
            if (dogru) { Gelir("Teşhis ücreti", ogretici ? Ilerleme.EgitimUcreti : Ilerleme.TeshisUcreti); tp += Ayar.Egitim ? 60 : 35; }
            else tp += Ayar.Egitim ? 15 : (Robot.Bozuldu ? 0 : 5);
            // Akıllı ve temiz tespit ödülü: hasar almadan doğru teşhis
            if (dogru && !ogretici && Robot.Hasar == 0 && !Robot.Bozuldu) { Gelir("Temiz tespit", Ilerleme.TemizUcreti); tp += 8; }
            if (teslim) { Gelir("Varlık teslimi", Ilerleme.TeslimUcreti); tp += 25; v.HaftalikYakalama++; }
            if (_fotoGeliri > 0)
            {
                // Film robotun içindedir: robot dönmezse kareler şirkete ulaşmaz, ücreti de ödenmez
                if (Robot.Bozuldu) Olay("Film robotla içeride kaldı, kareler için ücret ödenmedi");
                else { Gelir($"Fotoğraf ({_fotoSayisi})", _fotoGeliri); tp += _fotoSayisi * 3; }
            }
            if (Ayar.SonIs && _sonIsKalibre) { Gelir("Ana kule kalibrasyonu", Ilerleme.SonIsUcreti); tp += 45; v.SonIsYapildi = true; }
            // Müşterinin ricası yalnız robot eve sağ salim döndüyse sayılır
            bool ricaOldu = !ogretici && RicaTuttuMu();
            if (ricaOldu) { Gelir("Müşterinin ricası", Ayar.Dosya.RicaUcreti); tp += 6; }
            Kesinti($"Portal ({_portalSayisi})", _portalGideri);
            Kesinti("Kapı onarımı", _kapiTamirGideri);
            if (Robot.Bozuldu && !ogretici)
            {
                // Pahalı robotu kaybetmek daha pahalıdır: takılı parçalar oyuncuda kalır ama sigorta payını büyütür
                Kesinti(Ilerleme.DenemeSuresi ? "Sigorta primi (yarısı şirketten)" : "Sigorta primi", Ilerleme.SigortaPrimi);
                int donanim = Ilerleme.DonanimSigortasi(out int parca);
                Kesinti($"Takılı donanım farkı ({parca})", donanim);
            }
            if (Robot.Bozuldu) { v.Bozulma++; v.PrimBasamagi = Mathf.Min(3, v.PrimBasamagi + 1); }
            else
            {
                v.PrimBasamagi = Mathf.Max(0, v.PrimBasamagi - 1);
                if (!ogretici) Kesinti($"Gövde onarımı ({Robot.Hasar} darbe)", Ilerleme.OnarimUcreti(Robot.Hasar));
            }
            // Malzeme geri götürme ve sarf/kayıp kesintisi kaldırıldı: yerdeki veya kullanılan aletlerden ücret kesilmez
            // Portal ve Kapı onarımının peşin ödenen bölümü hesaptan o an düşmüştü, burada yalnız avans kesilir
            v.Para = Mathf.Max(Ilerleme.EnDusukBakiye, v.Para + kazanc - (gider - _portalGideri - _kapiTamirGideri + _portalAvans + _kapiTamirAvans));
            v.TP += tp;
            v.ToplamFoto += _fotoSayisi;
            if (Ayar.YakalamaIsi && dogru && !_yakalandi) v.Merhamet++;
            if (UyanikTur && Ayar.YakalamaIsi && !_yakalandi) v.UyanikKacilan++;
            if (Ayar.Egitim) v.EgitimBitti = true;
            var r = new KayitliRapor
            {
                IsNo = v.IsNo,
                Adres = Ilerleme.Adres(v.IsNo),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                Asama = (int)Ayar.Asama,
                GercekTur = (int)Yaratik.Id,
                Teshis = teshis.HasValue ? (int)teshis.Value : -1,
                Dogru = dogru,
                YakalamaIsi = Ayar.YakalamaIsi,
                Yakalama = teslim ? 1 : _yakalandi ? 4 : !Ayar.YakalamaIsi ? 0 : _yakalamaDenendi ? 3 : 2,
                Bozuldu = Robot.Bozuldu,
                Foto = _fotoSayisi,
                Portal = _portalSayisi,
                Kazanc = kazanc,
                Gider = gider,
                Net = kazanc - gider,
                Tp = tp,
                SirketNotu = Epostalar.SirketNotu(Ayar.Asama, dogru, Robot.Bozuldu, teshis.HasValue),
            };
            r.SarfGideri = 0;
            r.Hesap = hesap;
            if (Ayar.Dosya != null && Ayar.Dosya.Rica != Rica.Yok && !ogretici) { r.Rica = (int)Ayar.Dosya.Rica; r.RicaOldu = ricaOldu; }
            r.Esya = ogretici || Robot.Bozuldu ? -1 : Esyalar.TurdaBulunan(v, _rng);
            if (r.Esya >= 0) v.Esyalar.Add(r.Esya);
            FotoArsivi.Sakla(r, Fotograflar);
            if (dogru && !ogretici && !Robot.Bozuldu) FotoArsivi.KitabaYapistir((int)Yaratik.Id, Fotograflar);
            for (int i = 0; i < 5; i++) r.Isaretler[i] = (int)Cekirdek.Defter.IsaretGetir((Enerji)i);
            // Tüm ölçüm kayıtlarını (geri alınan aletler dâhil) çekirdek kaydından özetle
            var yokSayilar = new int[5];
            foreach (var t in Cekirdek.Tepkiler.TurKaydi)
            {
                if (t.Tip == TepkiTipi.TepkiYok) yokSayilar[(int)t.Alet]++;
                else if (t.Tip == TepkiTipi.GercekTepki) r.Denemeler.Add(TurAdi(t.Alet) + ": gerçek tepki");
                else if (t.Tip == TepkiTipi.SahteTepki) r.Denemeler.Add(TurAdi(t.Alet) + ": sahte tepki");
            }
            for (int ai = 0; ai < 5; ai++)
                if (yokSayilar[ai] > 0) r.Denemeler.Add($"{TurAdi((TurAleti)ai)}: {yokSayilar[ai]} ölçümde iz yok");
            foreach (var t in Cekirdek.Tepkiler.TurKaydi)
                if (t.Tip == TepkiTipi.SahteTepki) r.Olaylar.Add("Yanıltma: " + TurAdi(t.Alet) + " boşuna tepki verdi");
            r.Olaylar.AddRange(_olaylar);
            if (Yaratik.Id == YaratikId.Changeling) r.Olaylar.Add("Not: Changeling sahte kopyasıyla şaşırtır, gölgesi olan gerçektir");
            v.Raporlar.Insert(0, r);
            FotoArsivi.EskileriSil(v.Raporlar);
            v.IsNo++;
            Ilerleme.Kaydet();
            Rapor = r;
            Temizle();
            foreach (var k in Kuleler) if (k.Gorsel != null) { k.Gorsel.Parlama = 0f; k.Gorsel.Saklaniyor = false; }
            return r;
        }

        public void Iptal()
        {
            Aktif = false;
            Kaynak?.Durdur();
            if (Link != null) Link.State.Led = false;
            Temizle();
        }

        /// <summary>
        /// Canlı turda önce odadaki kuleler gezilir. Beklenen kule sayısı tamamlanıp kısa bir ek tarama penceresi
        /// geçince ya da yeni kule bulunmayalı 28 sn olunca keşfedilen tüm kulelerden rastgele biri seçilir.
        /// </summary>
        public void YeniKuleKesfedildi(Kule k)
        {
            if (!Aktif || k == null || k.Kapi) return;
            _kesfedilenKuleSayisi++;
            _sonKesif = TurSuresi;
            if (_dinamikBolge)
            {
                Bildir($"{k.Ad} tarandı ({_kesfedilenKuleSayisi} kule). Diğer kuleleri de gez.", 2.6f);
                if (_kesfedilenKuleSayisi >= 7)
                    BolgeRastgeleSec(Kaynak != null ? Kaynak.Konum : Vector2.zero);
            }
        }

        void BolgeSec(Kule k)
        {
            _dinamikBolge = false;
            _ilkKuleBulundu = true;
            _bolgeKulesi = k;
            _sonKuleBolgeAd = k.Ad;
            _bolge = k.Konum + k.Normal * 0.95f;
            _ilgi = 0f;
            _bekleme = Mathf.Max(_bekleme, 8f);
            _gorunmeSayaci = 10f + (float)_rng.NextDouble() * 5f;
            _nefesArasi = Mathf.Max(_nefesArasi, 35f);
            Cekirdek?.BolgeGuncelle(_bolge);
            Debug.Log("[Tur] bölge kesinleşti: " + k.Ad);
        }

        /// <summary>Tüm kuleler gezildikten (veya yeni keşif durduktan) sonra keşfedilen tüm kulelerden rastgele biri seçilir.</summary>
        void BolgeYedek(Vector2 p)
        {
            if (!_dinamikBolge || _kesfedilenKuleSayisi == 0) return;
            float sessizSure = TurSuresi - _sonKesif;
            if (_kesfedilenKuleSayisi == 1)
            {
                if (sessizSure >= 25f && !_tekKuleUyarildi)
                {
                    _tekKuleUyarildi = true;
                    Bildir("Sadece 1 kule tarandı. Diğer kuleleri bulmak için odayı gez.", 4f);
                }
                if (sessizSure < 60f) return;
            }
            else
            {
                bool tumuGezildi = _kesfedilenKuleSayisi >= _beklenenKuleSayisi && sessizSure >= 6f;
                bool yeniYok = sessizSure >= 18f;
                if (!tumuGezildi && !yeniYok) return;
            }
            BolgeRastgeleSec(p);
        }

        void BolgeRastgeleSec(Vector2 p)
        {
            var aday = Kuleler.FindAll(k => !k.Kapi);
            if (aday.Count == 0) return;
            if (aday.Count >= 2 && !string.IsNullOrEmpty(_sonKuleBolgeAd))
            {
                var tekrarsiz = aday.FindAll(k => k.Ad != _sonKuleBolgeAd);
                if (tekrarsiz.Count > 0) aday = tekrarsiz;
            }
            BolgeSec(aday[_rng.Next(aday.Count)]);
            Bildir("Sinyal ağı tamamlandı. Tılsım artık içerideki varlığı sezebiliyor.", 4.5f);
            TelsizIste("ag", 4.8f);
            if (Ayar != null && !Ayar.KuleKurulum && !Ayar.Egitim)
                GorevAyarla(Ayar.SonIs ? "Ana kuleye ulaşıp sinyali yeniden dengele." :
                    Ayar.YakalamaIsi ? "İçerideki varlığı izle, türünü doğrula ve muhafaza altına al." :
                    "İçeride bir şey var. İzlerini topla, türünü deftere işle.");
        }

        /// <summary>Bu evde kaç kule bulunduğu sonraki tura ipucu olarak saklanır (artar da azalır da).</summary>
        void KuleSayisiniSakla()
        {
            int n = Kuleler.FindAll(k => !k.Kapi).Count;
            if (n < 2 || TurSuresi < 25f) return;
            PlayerPrefs.SetInt("stillhouse_kule_sayisi", Mathf.Clamp(n, 2, 7));
        }

        public Transform EfektKok => _efektKok;
        public System.Random Rng => _rng;
        public Vector2 BolgeMerkezi => _bolge;
    }
}
