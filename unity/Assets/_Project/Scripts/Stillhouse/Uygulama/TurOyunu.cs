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
    }

    /// <summary>
    /// Bir Stillhouse turu: Kapı'dan çık, Tılsım/termometre/telsizle bölgeyi sez, tür aletini bırak, uzaklaşıp izle,
    /// deftere işaretle, teşhis koy (yakalama işinde yakala), batarya bitmeden Kapı'ya dön. Yaratık sese, ışığa,
    /// hareketsizliğe kendi huyuyla tepki verir, saldırır, robot hasar alır. Kulede saklanılır. Taşma'dan sonra
    /// yaratıklar uyanıktır, kuleleri kırar ve turda bir kez kendine özel uyanık olayını yapar.
    /// </summary>
    public sealed class TurOyunu : MonoBehaviour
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

        // Sensörler ve ekran etkileri (arayüz okur)
        public float Tilsim01 { get; private set; }
        public float Sicaklik { get; private set; } = 21.5f;
        public float TelsizSeviye { get; private set; }
        public float Sinyal01 { get; private set; } = 1f;
        public float Parazit01 { get; private set; }
        public float Buz01 { get; private set; }
        public float Kamasma01 { get; private set; }
        public float Karanlik01 { get; private set; }
        public float Statik01 { get; private set; }
        public float Sarsinti { get; private set; }
        public float Hiz01 { get; private set; }
        public bool Hareket { get; private set; }
        public bool Saklaniyor { get; private set; }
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
        public bool YakalamaBasili { get; set; }
        public float KapiYonu { get; private set; }              // ekrana göre Kapı'nın açısı (bozukken ok)

        public readonly List<YerAleti> Yerdekiler = new List<YerAleti>();
        public YaratikAktor Aktor { get; private set; }
        readonly List<YaratikAktor> _kopyalar = new List<YaratikAktor>();

        // İç durum
        Kule _bolgeKulesi;
        Vector2 _bolge;
        float _ilgi, _bekleme, _hareketsiz, _sonCizirti, _sonGorunme, _sicakSaat, _foto, _tasmaZamani = -1f, _uyanikZamani = -1f;
        bool _tasmaOldu, _uyanikOldu, _kuleKirildi, _sonIsKalibre, _kopyaYakin, _yakalamaBasiliOnceki, _cagriBekliyor;
        float _cagriSaat, _kapatBekle, _itmeUyari, _gecikmeSaat, _olayBitis, _sesYon;
        string _olay = "";
        int _egitimAdim;
        Vector2 _sonJoy;
        readonly Queue<(float t, Vector2 j)> _gecikme = new Queue<(float, Vector2)>();
        readonly List<string> _olaylar = new List<string>();
        int _portalSayisi, _portalGideri, _fotoSayisi;
        bool _yakalandi, _yakalamaDenendi;
        System.Random _rng = new System.Random();
        Transform _efektKok;
        StillhouseVarliklar V => StillhouseGorsel.V;

        public float Kalan01 => Robot != null ? Robot.Batarya : 0f;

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
            _rng = new System.Random();
            var adaylar = Kuleler.FindAll(k => !k.Kapi);
            if (adaylar.Count > 0)
            {
                _bolgeKulesi = adaylar[_rng.Next(adaylar.Count)];
                _bolge = _bolgeKulesi.Konum + _bolgeKulesi.Normal * 0.9f;
            }
            else if (Ev != null && SimulasyonEv.DuvarIsaretleri.Length > 1)
            {
                // Simülasyon Ev'de kuleler henüz ArUco ile keşfedilmediyse bile yaratık evin gerçek odalarından birindedir!
                var m = SimulasyonEv.DuvarIsaretleri[1 + _rng.Next(SimulasyonEv.DuvarIsaretleri.Length - 1)];
                var n = new Vector2(Mathf.Sin(m.AciRad), Mathf.Cos(m.AciRad));
                _bolgeKulesi = Kuleler.Count > 0 ? Kuleler[0] : new Kule { Ad = m.Ad, Konum = new Vector2(m.X, m.Z), Normal = n };
                _bolge = new Vector2(m.X, m.Z) + n * 0.95f;
            }
            else
            {
                _bolgeKulesi = Kuleler.Count > 0 ? Kuleler[0] : new Kule { Ad = "Salon", Konum = new Vector2(0f, 2f), Normal = Vector2.up };
                _bolge = _bolgeKulesi.Konum + _bolgeKulesi.Normal * 0.9f;
            }
            Cekirdek.Ayarla(ayar.Asama, ayar.Zorluk, ayar.Egitim ? YaratikId.Karakoncolos : ayar.Sabit, 1.4f);
            Cekirdek.YeniTurBaslat(_bolge);
            UyanikTur = ayar.Asama >= OyunAsamasi.Tasma && Ilerleme.V.TasmaOldu;
            if (UyanikTur) Cekirdek.Uyandir();
            Robot.MaksBataryaSaniye = Ilerleme.Var("batarya") ? 660f : 480f;
            Robot.SessizDisli = Ilerleme.Var("sessiz");
            Robot.GucluFar = Ilerleme.Var("far");
            Robot.ZirhliTampon = Ilerleme.Var("tampon");
            Robot.VitesAyarla(Vites.Normal);
            Robot.FarAcik = false;
            if (Derinlik != null) Derinlik.FenerAcik = true;   // fener = karanlık katmanı; far = ışık konisi
            for (int i = 0; i < 3; i++) Slotlar[i] = ayar.Yukleme[i];
            SeciliYakalama = -1;
            _efektKok = new GameObject("TurEfektleri").transform;
            _efektKok.SetParent(transform, false);
            Aktor = ayar.KuleKurulum ? null : YaratikAktor.Yap(this, Yaratik.Id, false);
            foreach (var k in Kuleler)
            {
                k.Kirik = false;
                k.Kalibre = k.Kapi || !ayar.KuleKurulum;
                if (k.Gorsel != null) { k.Gorsel.Kirik = false; k.Gorsel.Parlama = ayar.KuleKurulum && !k.Kapi ? 0.45f : 0f; }
            }
            _tasmaZamani = !ayar.KuleKurulum && ayar.Asama >= OyunAsamasi.Tasma && !Ilerleme.V.TasmaOldu ? 50f + (float)_rng.NextDouble() * 30f : -1f;
            _uyanikZamani = !ayar.KuleKurulum && UyanikTur ? 70f + (float)_rng.NextDouble() * 90f : -1f;
            _egitimAdim = ayar.Egitim && !ayar.KuleKurulum ? 0 : -1;
            Aktif = true;
            Bitti = false;
            Rapor = null;
            TurSuresi = 0f;
            _ilgi = 0f;
            _bekleme = 6f;
            GorevAyarla(ayar.KuleKurulum ? "Evdeki pirinç sinyal kulelerini bulup haritaya bağla." :
                    ayar.Egitim ? "Ev sessiz görünüyor. Sol çubukla yavaşça içeri doğru ilerle." :
                    ayar.SonIs ? "Ana kuleye ulaşıp sinyali yeniden dengele." :
                    ayar.YakalamaIsi ? "İçerideki varlığı izle, türünü doğrula ve muhafaza altına al." : "İçeride bir şey var. İzlerini topla, türünü deftere işle.");
            Debug.Log($"[Tur] başladı: {(ayar.KuleKurulum ? "Kule Kurulumu" : Yaratik.Ad)}, bölge {_bolgeKulesi.Ad}, aşama {ayar.Asama}, uyanık {UyanikTur}");
        }

        public void Temizle()
        {
            foreach (var y in Yerdekiler) if (y.Kok != null) Destroy(y.Kok);
            Yerdekiler.Clear();
            if (Aktor != null) Aktor.Yok();
            foreach (var k in _kopyalar) k.Yok();
            _kopyalar.Clear();
            Aktor = null;
            if (_efektKok != null) Destroy(_efektKok.gameObject);
            _olaylar.Clear();
            _portalSayisi = _portalGideri = _fotoSayisi = 0;
            _yakalandi = _yakalamaDenendi = _tasmaOldu = _uyanikOldu = _kuleKirildi = _sonIsKalibre = false;
            _olay = "";
            Saklaniyor = false;
            Parazit01 = Buz01 = Kamasma01 = Karanlik01 = Statik01 = 0f;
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

        // ------------------------------------------------------------ oyuncu eylemleri
        public void Sur(Vector2 joy)
        {
            if (!Aktif) { Kaynak?.Sur(0f, 0f, 0f); return; }
            // Elektrik yanıltması: komut gecikmesi
            float gec = Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.4f && Yaratik.IkincilEnerjiVarMi(Enerji.Elektrik) && Yaratik.Id == YaratikId.Changeling ? 0.35f : 0f;
            if (Cekirdek.Yakalama.Durum == YakalamaDurumu.Aktif || Cekirdek.Yakalama.Durum == YakalamaDurumu.KapatmaPenceresi)
                gec = Mathf.Max(gec, _yakalamaGecikme);
            _gecikme.Enqueue((Time.time, joy));
            while (_gecikme.Count > 0 && Time.time - _gecikme.Peek().t >= gec) _sonJoy = _gecikme.Dequeue().j;
            var j = _sonJoy;
            float maks = Robot.HedefHizMsn(true);
            if (Saklaniyor || TamirIlerleme > 0f || (Cekirdek.Yakalama.SeciliAlet == YakalamaAleti.Gramofon && YakalamaBasili)) j = Vector2.zero;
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
            Robot.FarAcik = !Robot.FarAcik;
            Ses?.FarDegisti(Robot.FarAcik);
            if (Link != null) Link.State.Led = Robot.FarAcik;
            // Wisp fara yakalanınca kaçar
            if (Robot.FarAcik && Yaratik.Id == YaratikId.Wisp && Aktor.Gorunur && Aktor.Mesafe < 2f)
            {
                Aktor.Kac(15f);
                Bildir("Soluk ışık bir anda kayboldu.");
            }
            if (Robot.FarAcik && Yaratik.Id == YaratikId.Ifrit) _ilgi += 0.15f;
        }

        public void TelsizDegistir()
        {
            Robot.TelsizAcik = !Robot.TelsizAcik;
            Bildir(Robot.TelsizAcik ? "Telsiz açık." : "Telsiz kapalı. Uyarıları duyamazsın.");
            if (Yaratik.Id == YaratikId.Dullahan && Robot.TelsizAcik) _ilgi += 0.25f;
        }

        public void SlotKullan(int i)
        {
            if (i < 0 || i >= 3 || !Slotlar[i].Dolu || !Aktif) return;
            var s = Slotlar[i];
            if (s.Yakalama)
            {
                if (SeciliYakalama == i) { SeciliYakalama = -1; Bildir("Alet kancadan indirildi."); return; }
                SeciliYakalama = i;
                Cekirdek.Yakalama.AletHazirla((YakalamaAleti)s.Alet);
                Bildir(YakalamaAdi((YakalamaAleti)s.Alet) + " kancada. ALETLER tuşunu basılı tut.");
                Ses?.CemberSecildi();
                return;
            }
            AletBirak(i);
        }

        void AletBirak(int i)
        {
            var tur = (TurAleti)Slotlar[i].Alet;
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            var ileri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            Vector2 hedef = Kaynak.Konum + ileri * 0.72f;
            var p3 = new Vector3(hedef.x, 0f, hedef.y);
            bool uygun = (Ev == null || Ev.AcikZeminMi(hedef)) && (Derinlik == null || Derinlik.EsyaBirakilabilirMi(p3));
            if (!uygun)
            {
                Bildir("Buraya koymak iyi olmaz. Önündeki açık zemine bırak.");
                Ses?.DonanimUyariCal();
                return;
            }
            var y = YerAleti.Yap(this, tur, p3, Kaynak.Yaw + 180f);
            Yerdekiler.Add(y);
            if (tur == TurAleti.Tuz) { Ses?.TuzDokuldu(); Slotlar[i].Kalan--; if (Slotlar[i].Kalan <= 0) Slotlar[i] = default; }
            else Slotlar[i] = default;
            Ses?.CemberSecildi();
            if (_egitimAdim == 2 && tur == TurAleti.Mum) EgitimIlerle();
            // Kobold yeni dökülen tuza dayanamaz
            if (tur == TurAleti.Tuz && Yaratik.Id == YaratikId.Kobold && Vector2.Distance(hedef, _bolge) < 1.6f) _ilgi += 0.3f;
        }

        public void FotografCek()
        {
            Ses?.FotografCekildi();
            Buzzer("EF_FOTO");
            _foto = 1f;
            Robot.FotografCek();
            if (Aktor != null && Aktor.Gorunur && Aktor.EkranIcinde && Aktor.Mesafe < 2.8f && !Aktor.Kopya)
            {
                _fotoSayisi++;
                bool kovalama = Yaratik.Id == YaratikId.Barghest && Aktor.Durum == YaratikAktor.Hal.Yaklasiyor;
                Bildir(kovalama ? "Kaçarken çekilen fotoğraf. Bu çok para eder." : "Fotoğraf kaydedildi.");
                Olay("Fotoğraf: " + Yaratik.Ad + (kovalama ? " (kovalarken)" : ""));
                if (kovalama) _fotoSayisi += 2;
            }
            else Bildir("Kadrajda bir şey yok.");
        }

        public void BaglamTusunaBas()
        {
            switch (BaglamTusu)
            {
                case "SAKLAN":
                    Saklaniyor = true;
                    // Saklanınca far otomatik söner ki karanlıkta ve sinyal gölgesinde güvende olduğun hemen belli olsun!
                    if (Robot.FarAcik)
                    {
                        Robot.FarAcik = false;
                        if (Link != null) Link.State.Led = false;
                        Ses?.FarDegisti(false);
                    }
                    if (YakinKule?.Gorsel != null) YakinKule.Gorsel.Saklaniyor = true;
                    Ses?.KuleyeSaklandi();
                    Bildir("Kule sinyaline sığındın. Farlar söndü, robot kıpırdamaz.");
                    Olay("Kulede saklanma: " + YakinKule?.Ad);
                    if (_egitimAdim == 5) EgitimIlerle();
                    // Gözü önünde saklanmak işe yaramayabilir
                    if (Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.0f && Aktor.Durum == YaratikAktor.Hal.Yaklasiyor && _rng.NextDouble() < 0.4)
                        Bildir("Seni saklanırken gördü!");
                    else if (Aktor != null && Aktor.Durum == YaratikAktor.Hal.Yaklasiyor) { Aktor.Kac(8f); _ilgi *= 0.3f; }
                    break;
                case "ÇIK":
                    Saklaniyor = false;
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
                Bildir("Aletini geri aldın.");
            }
            else if (!y.Bitti && y.Tur != TurAleti.Tuz)
            {
                if (bos < 0) { Bildir("Slotların dolu."); return; }
                Slotlar[bos] = Slot.Tur(y.Tur);
                Bildir(TurAdi(y.Tur) + " geri alındı.");
            }
            else Bildir("Kullanılmış alet geride kaldı.");
            Yerdekiler.Remove(y);
            Destroy(y.Kok);
        }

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
                YakinKule.Gorsel.Kirik = false;
                if (TurSuresi - YakinKule.KirilmaZamani < 35f) Ilerleme.V.HizliTamir++; else Ilerleme.V.YavasTamir++;
                Bildir("Kule tamir edildi. Sinyal yeniden güçlü.");
                Olay("Kule tamiri: " + YakinKule.Ad);
                Ses?.KuleyeSaklandi();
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
            int ucret = Ilerleme.PortalUcreti;
            if (Ilerleme.V.Para < ucret) { Bildir("Portal için yeterli para yok."); return -1; }
            Ilerleme.V.Para -= ucret;
            _portalGideri += ucret;
            _portalSayisi++;
            Robot.PortalAc(UyanikTur ? OyunAsamasi.Tasma : OyunAsamasi.Tespit);
            Ses?.PortalAcildi();
            Buzzer("EF_PORTAL");
            Olay("Portal açıldı" + (ucret > 0 ? $" (-{ucret})" : " (ücretsiz)"));
            return ucret;
        }

        public void PilYenile() { Robot.PilYenile(); Bildir("Yeni pil takıldı."); }

        public void Teshis(YaratikId? id)
        {
            Cekirdek.Defter.TeshisSec(id);
            if (id.HasValue) { Bildir("Teşhis kule sinyaliyle bildirildi: " + StillhouseKatalog.Getir(id.Value).Ad + "."); Olay("Teşhis: " + StillhouseKatalog.Getir(id.Value).Ad); }
        }

        public void DefterIsaret(Enerji e)
        {
            Cekirdek.Defter.IsaretCevir(e);
            if (_egitimAdim == 4 && Cekirdek.Defter.IsaretGetir(Enerji.Isi) == DefterIsareti.Var) EgitimIlerle();
        }

        // ------------------------------------------------------------ buzzer
        public void Buzzer(string efekt)
        {
            if (Link == null || !Link.IsConnected) return;
            int n = FirmwareData.Load()[efekt];
            if (n <= 0) return;
            Link.State.Effect = n;
            Link.State.EffectCount++;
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
            Hiz01 = Mathf.Clamp01(hiz / 0.45f);
            _hareketsiz = Hareket ? 0f : _hareketsiz + dt;

            bool bozukOnce = Robot.Bozuldu;
            Robot.Guncelle(dt, Hareket);
            if (!bozukOnce && Robot.Bozuldu) RobotBozuldu();

            KuleVeBaglam(p);
            if (!Ayar.KuleKurulum)
            {
                Sensorler(p, dt);
                AletleriGuncelle(p, dt);
                YaratikGuncelle(p, dt);
                YakalamaGuncelle(dt);
                OlaylariGuncelle(p, dt);
                Egitim(p);
            }
            else
            {
                Tilsim01 = 0f;
                TelsizSeviye = 0f;
            }
            EkranEtkileri(dt);

            // Kapı yönü (bozukken ok)
            var kapi = Kuleler.Find(k => k.Kapi);
            if (kapi != null)
            {
                var d = kapi.Onu - p;
                KapiYonu = Mathf.DeltaAngle(Kaynak.Yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
            }
            Ses?.CevreSiddetiGuncelle(Tilsim01, Parazit01, Hiz01, false, 0f);
        }

        void RobotBozuldu()
        {
            Ilerleme.V.Bozulma++;
            Robot.FarAcik = false;
            if (Link != null) Link.State.Led = false;
            Olay(Robot.Batarya <= 0f ? "Batarya bitti, robot bozuldu" : "Robot ağır hasar aldı ve bozuldu");
            Bildir("Robot bozuldu. Kapı'ya geri sür.", 8f);
            Ses?.DonanimUyariCal();
            Buzzer("EF_KOPTU");
            if (Aktor != null) Aktor.Kac(999f);
            Saklaniyor = false;
        }

        public bool TumKulelerKalibre
        {
            get
            {
                int toplam = 0, kal = 0;
                foreach (var k in Kuleler) { if (k.Kapi) continue; toplam++; if (k.Kalibre) kal++; }
                return toplam == 0 || kal >= toplam;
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
                        if (k.Gorsel != null)
                        {
                            k.Gorsel.Parlama = 0f;
                            SinyalIsini.Baslat(k.Gorsel.transform);
                        }
                        Ses?.KuleyeSaklandi();
                        Buzzer("EF_ZIL");
                        Bildir($"{k.Ad} bağlantısı kuruldu — ev haritasına işlendi.", 4f);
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

            YakinKule = enKisa < 0.78f ? enYakin : null;
            float sinyalMenzil = Ilerleme.Var("anten") ? 4.2f : 3.2f;
            float kuleSinyal = Mathf.Clamp01(1.25f - saglamKisa / sinyalMenzil);
            Sinyal01 = Mathf.Min(Kaynak.Sinyal, Mathf.Max(0.12f, kuleSinyal));

            YakinAlet = null;
            float aKisa = 0.5f;
            foreach (var y in Yerdekiler)
            {
                float d = Vector2.Distance(p, new Vector2(y.Konum.x, y.Konum.z));
                if (d < aKisa) { aKisa = d; YakinAlet = y; }
            }

            string tus = "";
            if (Ayar != null && Ayar.KuleKurulum)
            {
                if (YakinKule != null && YakinKule.Kapi && TumKulelerKalibre) tus = "EVİ KAYDET";
            }
            else if (Saklaniyor) tus = "ÇIK";
            else if (YakinKule != null && YakinKule.Kapi) tus = "KAPI";
            else if (YakinKule != null && YakinKule.Kirik) tus = "TAMİR";
            else if (YakinKule != null && Ayar.SonIs && !_sonIsKalibre) tus = "KALİBRE";
            else if (YakinAlet != null) tus = "AL";
            else if (YakinKule != null && !Robot.Bozuldu) tus = "SAKLAN";
            BaglamTusu = tus;
            if (Saklaniyor && Hareket) Saklaniyor = false;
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
            // Şirket yapımı Tılsım: başta hata payı yüksektir (yanlış alarm verebilir), evde durdukça kendini kalibre eder.
            // Yaratık türüne göre yanılma payı değişir; bu yüzden oyuncu tek başına Tılsım'a güvenmek yerine aletlerle bölgeyi doğrular!
            float d = Vector2.Distance(p, _bolge);
            float yakin = Mathf.Clamp01(1f - (d - 0.35f) / 2.4f);
            float kalibrasyon = Mathf.Clamp01(TurSuresi / 75f);
            float turHata = (Yaratik.Id == YaratikId.Changeling || Yaratik.Id == YaratikId.Gremlin || Yaratik.Id == YaratikId.Kobold)
                ? 0.56f
                : (Yaratik.Tip == VarlikTipi.Ruhsal ? 0.22f : 0.36f);
            float yalanciDalga = Mathf.PerlinNoise(Time.time * 0.24f + 9.7f, p.x * 0.45f + p.y * 0.45f);
            float hataPayi = (1f - kalibrasyon * 0.80f) * turHata * Mathf.Clamp01((yalanciDalga - 0.25f) * 1.45f);
            float gercekEtki = yakin * (Yaratik.Tip == VarlikTipi.Ruhsal ? 1f : 0.82f);
            float hedef = Mathf.Clamp01(Mathf.Max(gercekEtki, hataPayi));
            if (Aktor != null && Aktor.Gorunur) hedef = Mathf.Max(hedef, Mathf.Clamp01(1.15f - Aktor.Mesafe / 2.2f));
            if (Robot.Bozuldu) hedef = 0f;
            Tilsim01 = Mathf.Lerp(Tilsim01, hedef, 1f - Mathf.Exp(-2.4f * dt));

            // Odada boş bekleyip Tılsım'ın kalibre olmasını beklemek risklidir: yaratık zamanla hırslanır!
            if (_hareketsiz > 6f && !Saklaniyor && !Robot.Bozuldu)
                _ilgi = Mathf.Clamp(_ilgi + 0.018f * IlgiCarpani * dt, 0f, 1.3f);

            // Doğrudan ev içinden gelen yaratık sesleri (Telsiz kaldırıldı — karanlıkta doğrudan duyulur!)
            float tehlike = Aktor != null ? Mathf.Clamp01(1.4f - Aktor.GercekMesafe / 2.6f) * Mathf.Clamp01(_ilgi + 0.32f) : 0f;
            if (Yaratik.Id == YaratikId.Karakoncolos && Aktor != null && Aktor.GercekMesafe < 1.5f) tehlike = 0f; // çok yakında her şey susar
            TelsizSeviye = !Robot.Bozuldu ? tehlike : 0f;
            _sonCizirti -= dt;
            if (!Robot.Bozuldu && _sonCizirti <= 0f)
            {
                bool cal = tehlike > 0.28f && _rng.NextDouble() < tehlike * 0.55f;
                if (cal)
                {
                    _sonCizirti = 4.5f + (float)_rng.NextDouble() * 4.5f;
                    if (Yaratik.Id == YaratikId.Kikimora && _rng.NextDouble() < 0.5)
                        Ses?.YaratikSesiCal(_rng.NextDouble() < 0.5 ? YaratikId.Dullahan : YaratikId.Barghest, 0.35f + tehlike * 0.3f);
                    else
                        Ses?.YaratikSesiCal(Yaratik.Id, 0.30f + tehlike * 0.42f);
                    Buzzer(Yaratik.Id == YaratikId.Dullahan ? "EF_NAL" : Yaratik.Id == YaratikId.Kikimora ? "EF_TIK" : "EF_TELSIZ");
                }
                else _sonCizirti = 1.4f;
            }
        }

        // ------------------------------------------------------------ aletler
        void AletleriGuncelle(Vector2 p, float dt)
        {
            for (int i = Yerdekiler.Count - 1; i >= 0; i--)
            {
                var y = Yerdekiler[i];
                var a2 = new Vector2(y.Konum.x, y.Konum.z);
                float d = Vector2.Distance(p, a2);
                y.Guncelle(dt, Robot.FarAcik && d < 2.2f);
                // Uzakta bırakılan alet kaybolur: "yaratık almış götürmüş"
                if (d > 3.2f) { y.Uzakta += dt; if (y.Uzakta > 25f && !y.Calinti) { Bildir("Bir şey bıraktığın aleti alıp götürdü. Aletleri yerde bırakma."); Destroy(y.Kok); Yerdekiler.RemoveAt(i); continue; } }
                else y.Uzakta = 0f;

                if (y.Calinti || y.Bitti) continue;
                // Mum kendiliğinden erir
                if (y.Tur == TurAleti.Mum && y.Omur <= 0f && !y.Sondu)
                {
                    y.Sondur();
                    Bildir("Mum eriyip söndü.");
                    Ses?.MumSondu();
                    if (Yaratik.Id == YaratikId.Ifrit && Vector2.Distance(a2, _bolge) < 1.6f)
                    {
                        _ilgi = 1.2f; _bekleme = 0f;
                        Olay("Ifrit mumun sönmesine öfkelendi");
                    }
                    continue;
                }
                if (_olay == "Zemheri" && (y.Tur == TurAleti.Mum || y.Tur == TurAleti.Diyapazon))
                {
                    if (y.Tur == TurAleti.Mum) y.Sondur(); else y.Bitti = true;
                    continue;
                }
                y.SonrakiDeneme -= dt;
                if (y.SonrakiDeneme > 0f) continue;
                // Gerilim ve durgunluk: tepki hemen gelmez, sessiz bir bekleyişin ardından aniden gelir
                y.SonrakiDeneme = 8.5f + (float)_rng.NextDouble() * 6.5f;
                if (d > 3.5f) continue;
                if (d < 0.95f) continue;
                if (y.Tur == TurAleti.Mum && y.Sondu) continue;
                var sonuc = Cekirdek.TurAletiDene(y.Tur, a2, p);
                if (sonuc.Tip == TepkiTipi.RobotCokYakin)
                {
                    continue;
                }
                // Eğitimde uzaklaşıp bekleyince ilk tepki mutlaka gelir
                if (Ayar.Egitim && _egitimAdim == 3 && sonuc.Tip == TepkiTipi.TepkiYok && Yaratik.EnerjiVarMi(sonuc.Enerji) && Vector2.Distance(a2, _bolge) < 1.6f)
                    sonuc.Tip = TepkiTipi.GercekTepki;
                if (sonuc.Tip == TepkiTipi.TepkiYok) { y.Denemeler.Add("tepki yok"); continue; }
                bool gercek = sonuc.Tip == TepkiTipi.GercekTepki;
                y.Denemeler.Add(gercek ? "gerçek tepki" : "sahte tepki");
                _ilgi += 0.08f;
                TepkiGoster(y, gercek, sonuc.Guc);
                if (_egitimAdim == 3) EgitimIlerle();
            }
        }

        void TepkiGoster(YerAleti y, bool gercek, float guc)
        {
            var id = Yaratik.Id;
            string yazi;
            switch (y.Tur)
            {
                case TurAleti.Mum:
                    if (!gercek) { y.Titret(1.2f); yazi = "Mum bir an titredi."; break; }
                    if (Yaratik.Isi == IsiYonu.Sicak) { y.Harla(guc); yazi = id == YaratikId.Lampad ? "Mum hafifçe harladı." : "Mumun alevi yükselip harladı."; }
                    else { y.Sondur(); Ses?.MumSondu(); yazi = id == YaratikId.Karakoncolos ? "Mum donarak söndü." : "Mum söndü."; }
                    break;
                case TurAleti.Tuz:
                    if (!gercek) { y.TuzIzi(null, 0.4f); yazi = "Tuz biraz dağılmış."; break; }
                    y.TuzIzi(id, guc);
                    yazi = id switch
                    {
                        YaratikId.Karakoncolos => "Tuzun üstünde kırağı oluştu.",
                        YaratikId.Kobold => "Tuzda minik ayak izleri var.",
                        YaratikId.Gremlin => "Tuzda tırnak izleri kaldı.",
                        YaratikId.Ifrit => "Tuz isle karardı.",
                        YaratikId.Barghest => "Tuzda iri pençe izleri çıktı.",
                        _ => "Tuzdaki iz belirip kayboldu."
                    };
                    if (id == YaratikId.Kobold && _rng.NextDouble() < 0.5) { y.Tasi(new Vector3((float)_rng.NextDouble() - 0.5f, 0, (float)_rng.NextDouble() - 0.5f) * 1.2f); yazi += " Tuz yerinden taşınmış."; }
                    if (id == YaratikId.Kobold) { _ilgi += 0.2f; }
                    break;
                case TurAleti.Diyapazon:
                    Ses?.DiyapazonCal();
                    if (!gercek) { y.Cinla(0.6f, false); yazi = "Diyapazon kısa bir an çınladı."; break; }
                    y.Cinla(1.6f, id == YaratikId.Karakoncolos);
                    yazi = id switch
                    {
                        YaratikId.Karakoncolos => "Diyapazon buz tuttu, çınlaması boğuldu.",
                        YaratikId.Kobold => "Diyapazon kıkırtı gibi kesik kesik titredi.",
                        YaratikId.Gremlin => "Diyapazon metalik tıkırdadı.",
                        YaratikId.Lampad => "Diyapazon uzak bir ezgiyle aynı notada çınladı.",
                        YaratikId.Dullahan => "Diyapazon nal ritmiyle vuruş vuruş çınladı.",
                        _ => "Diyapazon düzenli tık tık titredi."
                    };
                    _ilgi += 0.1f;   // çınlama da sestir
                    break;
                case TurAleti.Prizma:
                    Ses?.PrizmaYansidi();
                    if (!gercek) { y.Bant(new Color(1f, 1f, 1f, 0.5f), 0.4f); yazi = "Prizmada solgun bir parıltı."; break; }
                    Color c = id switch
                    {
                        YaratikId.Kobold => new Color(1f, 1f, 0.85f),
                        YaratikId.Ifrit => new Color(1f, 0.5f, 0.12f),
                        YaratikId.Changeling => Color.HSVToRGB(Mathf.Repeat(Time.time * 0.3f, 1f), 0.8f, 1f),
                        YaratikId.Lampad => new Color(1f, 0.82f, 0.3f),
                        YaratikId.Kikimora => new Color(0.15f, 0.1f, 0.25f),
                        _ => new Color(0.5f, 0.7f, 1f)
                    };
                    y.Bant(c, id == YaratikId.Wisp ? 0.35f : guc);
                    yazi = id switch
                    {
                        YaratikId.Kobold => "Prizmada kısa bir kıvılcım parladı.",
                        YaratikId.Ifrit => "Prizmada belirgin turuncu bir bant çıktı.",
                        YaratikId.Changeling => "Prizmanın renkleri yerinden kaydı.",
                        YaratikId.Lampad => "Prizmada parlak, altın renkli bir bant çıktı.",
                        YaratikId.Kikimora => "Prizmada koyu bir gölge bandı çıktı.",
                        _ => "Prizmada soluk mavi, zayıf bir bant çıktı."
                    };
                    break;
                default:
                    if (!gercek) { y.Ampul(0.6f, false); yazi = "Ampul bir kez titredi."; break; }
                    bool patla = id == YaratikId.Gremlin && _rng.NextDouble() < 0.7;
                    y.Ampul(guc, patla);
                    if (patla) { Ses?.AmpulPatladi(); y.Bitti = true; }
                    yazi = id switch
                    {
                        YaratikId.Gremlin => patla ? "Ampul şiddetle titreyip patladı." : "Ampul şiddetle titredi.",
                        YaratikId.Barghest => "Uzaktan bir hırlama geldi, ampul titredi.",
                        YaratikId.Changeling => "Ampul sönük sönük yandı.",
                        YaratikId.Dullahan => "Ampul titreyip söndü.",
                        YaratikId.Kikimora => "Ampul kısa kısa yanıp söndü.",
                        _ => "Ampul kendiliğinden yandı."
                    };
                    if (id == YaratikId.Barghest) Ses?.YaratikSesiCal(YaratikId.Barghest, 0.45f);
                    break;
            }
            // Metinle ipucu verilmez: oyuncu mumu, tuz izini, çınlamayı ya da ampulü kendisi görüp duyar (gerilim ve belirsizlik!)
            Buzzer("EF_ZIL");
        }

        // ------------------------------------------------------------ yaratık
        float IlgiCarpani => (UyanikTur ? 1.4f : 1f) * (Ayar.Egitim ? 0.5f : 1f) * (0.8f + 0.1f * Ayar.Zorluk);

        void YaratikGuncelle(Vector2 p, float dt)
        {
            if (Aktor == null) return;
            var id = Yaratik.Id;
            float dBolge = Vector2.Distance(p, _bolge);
            bool bolgede = dBolge < Cekirdek.BolgeYaricapi;
            float ses = Robot.MotorSesYaricapi(Hareket, UyanikTur && id == YaratikId.Dullahan);
            float kazanc = 0f;
            if (bolgede) kazanc += 0.02f;
            float sesDuy = id == YaratikId.Gremlin || id == YaratikId.Dullahan ? 2f : id == YaratikId.Barghest ? 1.2f : 0.7f;
            if (Hareket && Aktor.GercekMesafe < ses + 0.8f) kazanc += 0.045f * sesDuy;
            if (id == YaratikId.Kikimora) kazanc += !Hareket && bolgede ? 0.06f : Hareket ? -0.03f : 0f;
            if (id == YaratikId.Gremlin && _hareketsiz > 3f) kazanc -= 0.05f;
            if (id == YaratikId.Kobold && Robot.FarAcik) kazanc -= 0.03f;
            if (id == YaratikId.Lampad && !Robot.FarAcik && !Hareket && bolgede) kazanc += 0.04f;
            if (id == YaratikId.Dullahan && Robot.TelsizAcik && bolgede) kazanc += 0.015f;
            if (!bolgede) kazanc -= 0.025f;
            if (Saklaniyor) kazanc -= 0.12f;
            if (Robot.Bozuldu || _sonIsKalibre) kazanc = -1f;
            _ilgi = Mathf.Clamp(_ilgi + kazanc * IlgiCarpani * dt, 0f, 1.3f);

            // Karakoncolos: kıpırdamayan robotun kamerasında soğuk nefesi buğu yapar
            if (id == YaratikId.Karakoncolos && bolgede && _hareketsiz > 8f) Buz01 = Mathf.Max(Buz01, Mathf.Clamp01((_hareketsiz - 8f) / 4f) * 0.6f);

            _bekleme -= dt;
            if (Aktor.Durum == YaratikAktor.Hal.Gizli && _bekleme <= 0f && !Robot.Bozuldu && !_sonIsKalibre && !_yakalandi)
            {
                bool saldir = _ilgi > 0.6f;
                bool gorun = bolgede && TurSuresi - _sonGorunme > 22f && _rng.NextDouble() < 0.02f;
                if (saldir || gorun)
                {
                    if (Aktor.Belir(p, Kaynak.Yaw, _bolge, saldir))
                    {
                        _sonGorunme = TurSuresi;
                        if (saldir) Ses?.YaratikSesiCal(id, 0.8f);
                        if (id == YaratikId.Changeling && saldir) KopyaKoy(p);
                    }
                    else _bekleme = 1.5f;
                }
            }
            Aktor.Guncelle(dt, p, Kaynak.Yaw, Hareket, Robot.FarAcik, Saklaniyor);
            foreach (var k in _kopyalar) k.Guncelle(dt, p, Kaynak.Yaw, Hareket, Robot.FarAcik, Saklaniyor);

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

            // Saldırı
            if (Aktor.Durum == YaratikAktor.Hal.Yaklasiyor && Aktor.Mesafe < 0.32f)
            {
                if (Saklaniyor && _rng.NextDouble() < 0.6) { Aktor.Kac(8f); _ilgi = 0.2f; return; }
                Saldiri();
            }
        }

        void KopyaKoy(Vector2 p)
        {
            int n = UyanikTur && _olay == "Kalabalik" ? 3 : 1;
            for (int i = 0; i < n; i++)
            {
                var k = YaratikAktor.Yap(this, YaratikId.Changeling, true);
                if (k.Belir(p, Kaynak.Yaw + (i - n / 2) * 35f, _bolge, true)) _kopyalar.Add(k); else k.Yok();
            }
            Aktor.GizliTakip(p, Kaynak.Yaw);
            _kopyaYakin = false;
        }

        void Saldiri()
        {
            Robot.HasarAl(1);
            Ses?.HasarCal();
            Ses?.YaratikSesiCal(Yaratik.Id, 1f);
            Buzzer("EF_HASAR");
            Parazit01 = 1f;
            Sarsinti = 1f;
            Olay("Saldırı: " + Yaratik.Ad);
            if (!Robot.Bozuldu) Bildir(Yaratik.Id == YaratikId.Gremlin ? "Bir şey robotun üstüne atladı!" : "Robot darbe aldı!");
            if (Yaratik.Id == YaratikId.Gremlin && Robot.FarAcik && _rng.NextDouble() < 0.6) { Robot.FarAcik = false; if (Link != null) Link.State.Led = false; }
            Aktor.Kac(10f);
            _ilgi = 0.25f;
            _bekleme = 9f;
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
        }

        // ------------------------------------------------------------ yakalama
        void YakalamaGuncelle(float dt)
        {
            var y = Cekirdek.Yakalama;
            _yakalamaGecikme = 0f;
            if (SeciliYakalama < 0 || _yakalandi) { _yakalamaBasiliOnceki = YakalamaBasili; return; }
            bool birakti = _yakalamaBasiliOnceki && !YakalamaBasili;
            _yakalamaBasiliOnceki = YakalamaBasili;
            float mesafe = Aktor != null && Aktor.Gorunur && !Aktor.Kopya ? Aktor.Mesafe : 9f;
            if (Yaratik.Id == YaratikId.Changeling && _kopyalar.Count > 0 && Aktor.Durum == YaratikAktor.Hal.Gizli) mesafe = 9f;
            var once = y.Durum;
            if (YakalamaBasili && once == YakalamaDurumu.Hazir) _yakalamaDenendi = true;
            var etki = Cekirdek.YakalamaGuncelle(new YakalamaGirdisi
            {
                DeltaZaman = dt,
                YaratikMesafesi = mesafe,
                RobotHareketEdiyor = Hareket,
                FarAcik = Robot.FarAcik,
                TelsizAcik = Robot.TelsizAcik,
                KullanBasili = YakalamaBasili,
                KapatTetiklendi = birakti,
            });
            if (etki.FariZorlaAc) { Robot.FarAcik = true; if (Link != null) Link.State.Led = true; Bildir("Far kendi kendine yandı! Hemen kapat."); }
            Parazit01 = Mathf.Max(Parazit01, etki.KameraParazit * (y.Durum == YakalamaDurumu.Aktif ? 0.6f : 0f));
            _yakalamaGecikme = etki.KontrolGecikmesi;
            if (Mathf.Abs(etki.ItmeCekmeKuvveti) > 0.1f && y.Durum == YakalamaDurumu.Aktif)
            {
                Sarsinti = Mathf.Max(Sarsinti, 0.35f);
                _itmeUyari -= dt;
                if (_itmeUyari <= 0f) { _itmeUyari = 4f; Bildir(etki.ItmeCekmeKuvveti < 0 ? "Seni kendine çekiyor! Geri sür." : "Robotu itiyor! Dengede tut."); }
            }
            // Karakoncolos: telsizden adınla seslenir, o an kıpırdarsan kaçar
            if (Yaratik.Id == YaratikId.Karakoncolos && y.Durum == YakalamaDurumu.Aktif)
            {
                _cagriSaat -= dt;
                if (!_cagriBekliyor && _cagriSaat <= 0f) { _cagriBekliyor = true; _cagriSaat = 1.6f; Buzzer("EF_CAGRI"); Ses?.YaratikSesiCal(YaratikId.Karakoncolos, 1f); Bildir("Telsizden biri adınla seslendi..."); }
                else if (_cagriBekliyor)
                {
                    if (Hareket) { _cagriBekliyor = false; YakalamaBitti(false, "Kıpırdadın. Karakoncolos termostan kaçtı."); return; }
                    if (_cagriSaat <= 0f) { _cagriBekliyor = false; _cagriSaat = 6f; }
                }
            }
            if (y.Durum != once)
            {
                if (y.Durum == YakalamaDurumu.KapatmaPenceresi) { Bildir("Şimdi bırak ve kapat!", 2f); Ses?.CemberSecildi(); }
                else if (y.Durum == YakalamaDurumu.Yakalandi) YakalamaBitti(true, Yaratik.Ad + " yakalandı. Kapı'dan teslim et.");
                else if (y.Durum == YakalamaDurumu.Basarisiz) YakalamaBitti(false, y.SonMesaj == "Yanlis yakalama aleti" ? "Alet çalışmadı, robot hasar aldı." : "Yaratık kaçtı. Tekrar dene.");
            }
        }

        void YakalamaBitti(bool basari, string mesaj)
        {
            Bildir(mesaj, 4f);
            if (basari)
            {
                _yakalandi = true;
                Ses?.YakalamaBasariliCal();
                Buzzer("EF_YAKALANDI");
                Aktor?.Yakalandi();
                Olay("Yakalandı: " + Yaratik.Ad);
                if (UyanikTur) Ilerleme.V.UyanikYakalanan++;
                Slotlar[SeciliYakalama] = default;
                SeciliYakalama = -1;
            }
            else
            {
                Ses?.YakalamaBasarisizCal();
                Olay("Yakalama başarısız");
                var alet = Cekirdek.Yakalama.SeciliAlet;
                Invoke(nameof(YenidenHazirla), 2f);
                if (Aktor != null && Aktor.Gorunur && Yaratik.YakalamaAleti == alet) { _ilgi = 1f; }
            }
        }

        void YenidenHazirla()
        {
            if (SeciliYakalama >= 0 && Slotlar[SeciliYakalama].Dolu) Cekirdek.Yakalama.AletHazirla((YakalamaAleti)Slotlar[SeciliYakalama].Alet);
        }

        public float YakalamaDolum => Cekirdek.Yakalama.Dolum;
        public float YakalamaTehlike => Cekirdek.Yakalama.Tehlike;
        public YakalamaDurumu YakalamaDurum => Cekirdek.Yakalama.Durum;

        // ------------------------------------------------------------ Taşma ve uyanık olaylar
        void OlaylariGuncelle(Vector2 p, float dt)
        {
            if (_tasmaZamani > 0f && !_tasmaOldu && TurSuresi > _tasmaZamani)
            {
                _tasmaOldu = true;
                Ilerleme.V.TasmaOldu = true;
                Ilerleme.Kaydet();
                UyanikTur = true;
                Cekirdek.Uyandir();
                foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = 1f;
                Ses?.TasmaUyariCal();
                Buzzer("EF_TASMA");
                Parazit01 = 1f;
                Sarsinti = 1f;
                Olay("Kuleler aşırı yüklendi");
                Bildir("Kuleler çıldırmış gibi uğulduyor...", 6f);
                _ilgi = 0.9f;
                _bekleme = 4f;
                _uyanikZamani = TurSuresi + 40f;
            }
            if (_tasmaOldu) foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = Mathf.MoveTowards(k.Gorsel.Parlama, Ayar.SonIs && !_sonIsKalibre ? 0.35f : 0f, dt * 0.15f);
            if (Ayar.SonIs && !_sonIsKalibre) foreach (var k in Kuleler) if (k.Gorsel != null) k.Gorsel.Parlama = Mathf.Max(k.Gorsel.Parlama, 0.3f);

            if (UyanikTur && !_uyanikOldu && _uyanikZamani > 0f && TurSuresi > _uyanikZamani && !Robot.Bozuldu && !_sonIsKalibre)
            {
                _uyanikOldu = true;
                UyanikOlayBaslat(p);
            }
            if (_olay != "" && TurSuresi > _olayBitis) UyanikOlayBitir();
            switch (_olay)
            {
                case "KorUcus":
                    Statik01 = 1f;
                    if (Hareket && Aktor != null && Aktor.Durum != YaratikAktor.Hal.Yaklasiyor) Aktor.ArkadanGel(p, Kaynak.Yaw);
                    break;
                case "GozKamastirma":
                    if (Aktor != null)
                    {
                        var d = Aktor.Konum2 - p;
                        float aci = Mathf.Abs(Mathf.DeltaAngle(Kaynak.Yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg));
                        Kamasma01 = Mathf.Clamp01(1f - aci / 50f);
                    }
                    break;
                case "Kabus":
                    if (_hareketsiz > 5f) { Karanlik01 = Mathf.MoveTowards(Karanlik01, 0.9f, dt * 0.5f); Robot.EkTuket(dt * 1.5f); }
                    else if (Hareket) { Karanlik01 = Mathf.MoveTowards(Karanlik01, 0f, dt); if (Karanlik01 <= 0.01f && _hareketsiz < 0.1f && TurSuresi > _olayBitis - 18f) UyanikOlayBitir(); }
                    break;
                case "Emis":
                    Robot.EkTuket(dt * 6f);
                    Parazit01 = Mathf.Max(Parazit01, 0.25f);
                    if (Robot.FarAcik) { UyanikOlayBitir(); Bildir("Bir şey robottan koptu."); Aktor?.Kac(15f); }
                    break;
                case "Uluma":
                    _ilgi = 1.2f;
                    break;
                case "KesikBas":
                    if (Aktor != null && Vector2.Distance(p, Aktor.BasKonum) < 1.0f && (Robot.AktifVites == Vites.Hizli && Hareket || Robot.TelsizAcik && TelsizSeviye > 0.2f))
                    { Aktor.ArkadanGel(p, Kaynak.Yaw); _ilgi = 1.2f; }
                    break;
                case "AlevDuvari":
                    if (Aktor != null && Vector2.Distance(p, Aktor.DuvarKonum) < 0.25f && Hareket && Robot.FarAcik && TurSuresi - _sesYon > 2f)
                    { _sesYon = TurSuresi; Robot.HasarAl(1); Ses?.HasarCal(); Parazit01 = 1f; Bildir("Alevlerin içinden geçtin!"); }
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
                        if (SeciliYakalama == dolu) SeciliYakalama = -1;
                        float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                        var yer = new Vector3(p.x + Mathf.Cos(a) * 1.1f, 0f, p.y + Mathf.Sin(a) * 1.1f);
                        var y = YerAleti.Calintiyap(this, s, yer);
                        Yerdekiler.Add(y);
                        Ses?.YaratikSesiCal(YaratikId.Kobold, 1f);
                        Bildir("Bir şey kıkırdayarak " + s.Ad + " aletini kaptı!");
                    }
                    break;
                case "KorUcus": Bildir("Görüntü kesildi! Dur."); Ses?.DonanimUyariCal(); break;
                case "AlevDuvari": Aktor?.AlevDuvari(p, Kaynak.Yaw); Bildir("Önüne bir alev duvarı çekildi. Farı kapatınca zayıf yeri görünür."); break;
                case "Uluma": Buzzer("EF_ULUMA"); Ses?.YaratikSesiCal(YaratikId.Barghest, 1f); Bildir("Uzun bir uluma... Yerini biliyor."); _bekleme = 0f; break;
                case "Kalabalik": KopyaKoy(p); Bildir("Etrafında birden çok gölge belirdi."); break;
                case "GozKamastirma": Aktor?.Belir(p, Kaynak.Yaw, _bolge, false); Bildir("Bir meşale parladı. Ona bakma."); break;
                case "KesikBas": Aktor?.BasBirak(p, Kaynak.Yaw); Bildir("Yerde bir şey var. Yavaş geç, telsizi kapat."); break;
                case "Kabus": break;
                case "Emis": Buzzer("EF_EMIS"); Bildir("Pil hızla düşüyor!"); break;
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

        /// <summary>Kayıtlı odada "Oto-Tur İzleme" modu için 3B yaratığı kameranın önünde belirgin biçimde sergiler.</summary>
        public void OtoYaratikGoster()
        {
            if (Aktor == null || Kaynak == null) return;
            var p = Kaynak.Konum;
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            var hedef = p + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 1.9f;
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
            if (Robot.Bozuldu) parazitHedef = Mathf.Max(parazitHedef, 0.55f);
            if (Aktor != null && Aktor.Gorunur && Aktor.Mesafe < 1.5f && (Yaratik.Id == YaratikId.Barghest || Yaratik.Id == YaratikId.Gremlin)) parazitHedef = Mathf.Max(parazitHedef, 0.3f);
            parazitHedef = Mathf.Max(parazitHedef, Robot.Hasar * 0.08f);
            Parazit01 = Mathf.MoveTowards(Parazit01, parazitHedef, dt * 0.8f);
            Sarsinti = Mathf.MoveTowards(Sarsinti, 0f, dt * 2f);
            if (_olay != "Zemheri") Buz01 = Mathf.MoveTowards(Buz01, 0f, dt * 0.15f);
            if (_olay != "Kabus") Karanlik01 = Mathf.MoveTowards(Karanlik01, 0f, dt);
            _foto = Mathf.MoveTowards(_foto, 0f, dt * 4f);
            if (Sinyal01 < 0.25f && TurSuresi - _sesYon > 12f) { _sesYon = TurSuresi; Bildir("Sinyal zayıf. En yakın kuleye git."); }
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
                5 => "Telsizde ses yükselirse en yakın sinyal kulesinin gölgesine sığın.",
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
            Bitti = true;
            Kaynak?.Durdur();
            if (Link != null) Link.State.Led = false;
            var v = Ilerleme.V;
            var teshis = Cekirdek.Defter.SeciliTeshis;
            bool dogru = teshis.HasValue && teshis.Value == Yaratik.Id;
            int kazanc = 0, tp = 0;
            if (dogru) { kazanc += Ayar.Egitim ? 40 : 60; tp += 40; } else tp += 15;
            if (_yakalandi) { kazanc += 90; tp += 40; v.HaftalikYakalama++; }
            kazanc += _fotoSayisi * (Ilerleme.Var("lens") ? 30 : 15);
            tp += _fotoSayisi * 3;
            if (Ayar.SonIs && _sonIsKalibre) { kazanc += 200; tp += 60; v.SonIsYapildi = true; }
            int gider = _portalGideri;
            int sigorta = Robot.Bozuldu ? Ilerleme.SigortaPrimi : 0;
            gider += sigorta;
            int net = kazanc - sigorta;
            v.Para = Mathf.Max(0, v.Para + net);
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
                Yakalama = !Ayar.YakalamaIsi ? 0 : _yakalandi ? 1 : _yakalamaDenendi ? 3 : 2,
                Bozuldu = Robot.Bozuldu,
                Foto = _fotoSayisi,
                Portal = _portalSayisi,
                Kazanc = kazanc,
                Gider = gider,
                Net = kazanc - gider,
                Tp = tp,
                SirketNotu = Epostalar.SirketNotu(Ayar.Asama, dogru),
            };
            for (int i = 0; i < 5; i++) r.Isaretler[i] = (int)Cekirdek.Defter.IsaretGetir((Enerji)i);
            foreach (var y in Yerdekiler)
            {
                int yokSay = 0;
                foreach (var d in y.Denemeler)
                {
                    if (d == "tepki yok") yokSay++;
                    else r.Denemeler.Add(TurAdi(y.Tur) + ": " + d);
                }
                if (yokSay > 0) r.Denemeler.Add($"{TurAdi(y.Tur)}: {yokSay} ölçümde iz yok");
            }
            foreach (var t in Cekirdek.Tepkiler.TurKaydi)
                if (t.Tip == TepkiTipi.SahteTepki) r.Olaylar.Add("Yanıltma: " + TurAdi(t.Alet) + " boşuna tepki verdi");
            r.Olaylar.AddRange(_olaylar);
            if (Yaratik.Id == YaratikId.Changeling) r.Olaylar.Add("Not: Changeling'in en güçlü görünen enerjisi baskın değildir");
            v.Raporlar.Insert(0, r);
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
            Temizle();
        }

        public Transform EfektKok => _efektKok;
        public System.Random Rng => _rng;
        public Vector2 BolgeMerkezi => _bolge;
    }
}
