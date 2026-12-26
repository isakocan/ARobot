using System;
using System.Collections.Generic;
using ARaki.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>Ödül, garaj, ekip menüsü, dönüş ayarı ve gösteri ekranı.</summary>
    public sealed partial class Uygulama
    {
        // ================================================================ ödül ve garaj
        bool Rekortmen => _pist != null && _kisi != null && Kayitlar.Anahtar(_kayit.Rekortmen(_pist.Id, YarisOyunu.TurHesapla(_pist))) == Kayitlar.Anahtar(_kisi.ad);

        void OdulGoster(Action tekrar)
        {
            DunyaTemizle();
            if (_vitrin != null && _nesneler == null) NesneKur(_vitrin);
            Ac(Ekran.Odul);
            Ayarlar.ArkaAyarla(false);
            bool rekor = Rekortmen;
            var l = Esya.Hepsi.FindAll(e => e.Satilir && e.Fiyat <= OdulUst && !e.Acik(_kisi, rekor));
            for (int i = 0; i < l.Count; i++) { int j = UnityEngine.Random.Range(i, l.Count); (l[i], l[j]) = (l[j], l[i]); }
            if (l.Count > 3) l.RemoveRange(3, l.Count - 3);
            if (l.Count == 0) { _kisi.para += OdulPara; _kayit.KisileriYaz(); }
            _ekranlar.Odul(_kisi, l, OdulPara, e =>
            {
                _kisi.acik.Add(e.Anahtar); e.Tak(_kisi.takili); _kayit.KisileriYaz();
                _efekt.Ver(Olay.Odul);
                if (e.Yuva == "korna") _robot?.Buzzer(e.Id);
            }, () => Gec(tekrar), () => Gec(AnaGoster), () => Gec(() => GarajGoster(() => OdulSonrasi(tekrar))));
        }

        const int OdulPara = 100, OdulUst = 300;      // daha pahalılar ödülden çıkmaz, parayla alınır

        /// <summary>Garajdan dönünce yeni ödül verilmez.</summary>
        void OdulSonrasi(Action tekrar) { Ac(Ekran.Odul); _ekranlar.Secenek("HAZIR MISIN?", () => Gec(tekrar), () => Gec(AnaGoster)); }

        int _garajYuva;

        void GarajGoster(Action geri)
        {
            Ac(Ekran.Garaj);
            GarajCiz("", geri);
        }

        void GarajCiz(string not, Action geri) => _ekranlar.Garaj(_kisi, Rekortmen, _garajYuva, not, e => EsyaBas(e, geri), y => { _garajYuva = y; _bos = 0f; GarajCiz("", geri); }, () => Gec(geri));

        void EsyaBas(Esya e, Action geri)
        {
            string not;
            if (e.Acik(_kisi, Rekortmen)) { e.Tak(_kisi.takili); not = "Takıldı"; if (e.Yuva == "korna" && e.Id != "") _robot?.Buzzer(e.Id); }
            else if (!e.Satilir) not = e.Yuva == "surucu" ? "Önce yakalaman gerek" : "Pist rekoru sahibine";
            else if (_kisi.para < e.Fiyat) not = $"{e.Fiyat - _kisi.para} para eksik";
            else { _kisi.para -= e.Fiyat; _kisi.acik.Add(e.Anahtar); e.Tak(_kisi.takili); not = "Senin oldu"; _efekt.Ver(Olay.Odul); }
            _kayit.KisileriYaz();
            GarajCiz(not, geri);
        }

        // ================================================================ ekip ve ayar menüsü (iki sekme)
        float _kose; string _ekipNot = ""; bool _silSor, _pistSor, _kapatSor; int _ayarSekme;

        /// <summary>Ana ekranda sağ üst köşeye ya da gamepad'de Select ile Start'a birlikte 1,5 sn basılı tutunca açılır.</summary>
        void KoseBak(float dt)
        {
            var p = Pointer.current;
            bool basili = _ekran == Ekran.Ana && p != null && p.press.isPressed;
            if (basili) { var y = p.position.ReadValue(); float b = Screen.height / Ayarlar.EkranBoy * 120f; basili = y.x > Screen.width - b && y.y > Screen.height - b; }
            var g = Gamepad.current;
            if (_ekran == Ekran.Ana && g != null && g.selectButton.isPressed && g.startButton.isPressed) basili = true;
            _kose = basili ? _kose + dt : 0f;
            if (_kose > 1.5f) { _kose = 0f; _ekipNot = ""; Gec(EkipGoster); }
        }

        void EkipGoster()
        {
            DunyaTemizle(); Ac(Ekran.Ekip); _silSor = _pistSor = _kapatSor = false;
            EkipCiz();
        }

        static string KameraAdi(Ayarlar.KameraModu m) => m == Ayarlar.KameraModu.NetDogal ? "Doğal Net" : m == Ayarlar.KameraModu.CanliKontrast ? "Canlı" : "Ham";
        static string ZorlukAdi(Ayarlar.ZorlukModu z) => z == Ayarlar.ZorlukModu.Kolay ? "Kolay" : z == Ayarlar.ZorlukModu.Orta ? "Orta" : "Zor";

        bool _oyunAyar, _oyunAyarIste, _oyunAyarKapat;
        void OyunAyarIste() => _oyunAyarIste = true;

        /// <summary>Oyunun ortasında ayarlar. Açma ve kapama bir sonraki karede yapılır, aynı tuş basışı iki kez sayılmaz.</summary>
        void OyunAyarGuncelle(Kumanda k)
        {
            if (_oyunAyarKapat) { _oyunAyarKapat = _oyunAyar = false; _ekranlar.Kapat(); if (k != null) k.AyarAcik(false); }
            if (!_oyunAyarIste) return;
            _oyunAyarIste = false;
            if (_oyunAyar || !OyunEkrani || k == null || !k.AyarOlur || _karartma.Suruyor) return;
            _kaynak.Durdur(); _oyunAyar = true; k.AyarAcik(true);
            if (_ayarSekme > 1) _ayarSekme = 0;
            EkipCiz();
        }

        List<(string, bool, Action)> KontrolSatirlari()
        {
            var l = new List<(string, bool, Action)>
            {
                ("Jiroskop: " + (Ayarlar.Jiro == Ayarlar.JiroModu.Kapali ? "Kapalı" : "Açık"), true, () =>
                {
                    var next = Ayarlar.Jiro == Ayarlar.JiroModu.Kapali ? Ayarlar.JiroModu.YolaHizali : Ayarlar.JiroModu.Kapali;
                    Ayarlar.JiroModuSec(next);
                    if (next != Ayarlar.JiroModu.Kapali) _bakis.SensorleriAc();
                    EkipCiz();
                }),
                ("Jiroskop Hassasiyeti: " + Ayarlar.HassasiyetAdlari[Ayarlar.JiroHizIndex], true, () => { Ayarlar.JiroHizSec((Ayarlar.JiroHizIndex + 1) % Ayarlar.HassasiyetDegerleri.Length); EkipCiz(); }),
                ("Jiroskop Yönü: " + (Ayarlar.JiroTers ? "Ters" : "Normal"), true, () => { Ayarlar.JiroTersSec(!Ayarlar.JiroTers); EkipCiz(); }),
                ("Titreşim: " + (Ayarlar.TitresimAcik ? "Açık" : "Kapalı"), true, () => { Ayarlar.TitresimSec(!Ayarlar.TitresimAcik); Titresim.Cal(Titresim.Nitro); EkipCiz(); }),
                ("Dokunma Hızı: " + Ayarlar.HassasiyetAdlari[Ayarlar.DokunHizIndex], true, () => { Ayarlar.DokunHizSec((Ayarlar.DokunHizIndex + 1) % 3); EkipCiz(); }),
            };
            if (!_oyunAyar) l.Add(("Zorluk: " + ZorlukAdi(Ayarlar.Zorluk), true, () => { Ayarlar.ZorlukSec((Ayarlar.ZorlukModu)(((int)Ayarlar.Zorluk + 1) % 3)); EkipCiz(); }));
            return l;
        }

        List<(string, bool, Action)> SesSatirlari()
        {
            var l = new List<(string, bool, Action)>
            {
                ("Ses: " + (Ayarlar.SesDuzey == 0 ? "Kapalı" : Ayarlar.SesDuzey == 1 ? "Kısık" : "Normal"), true, () => { Ayarlar.SesSec((Ayarlar.SesDuzey + 1) % 3); EkipCiz(); }),
                ("Müzik: " + (Ayarlar.MuzikAcik ? "Açık" : "Kapalı"), true, () => { Ayarlar.MuzikSec(!Ayarlar.MuzikAcik); EkipCiz(); }),
                ("Spiker Seslendirmesi: " + (Ayarlar.SpikerAcik ? "Açık" : "Kapalı"), true, () => { Ayarlar.SpikerSec(!Ayarlar.SpikerAcik); EkipCiz(); }),
                ("Kamera Filtresi: " + KameraAdi(Ayarlar.Kamera), true, () => { Ayarlar.KameraModuSec((Ayarlar.KameraModu)(((int)Ayarlar.Kamera + 1) % 3)); EkipCiz(); }),
            };
            l.Add(("Kayıt (görüntü ve komutlar): " + (Ayarlar.KayitAcik ? "Açık" : "Kapalı"), true, () => { Ayarlar.KayitSec(!Ayarlar.KayitAcik); if (Ayarlar.KayitAcik) TurKaydiAc(); else TurKaydiKapat(); EkipCiz(); }));
            if (!_oyunAyar) l.Add(("Pist Teması: " + (Ayarlar.Gece ? "Gece Neon" : "Gündüz"), true, () => Gec(TemaDegis)));
            return l;
        }

        List<(string, bool, Action)> RobotSatirlari()
        {
            bool r = _robot != null, pist = _pist != null;
            return new List<(string, bool, Action)>
            {
                ("Robot: " + (r ? "Gerçek" : "Sanal"), true, () => Gec(() => { KaynakKur(!r); _ekipNot = ""; EkipGoster(); })),
                ("Robota bağlan", r, () => Gec(BaglanGoster)),
                (pist ? "Pisti yeniden çiz" : "Pisti çiz", true, () => Gec(() => KesifBaslat(false))),
                (_pistSor ? "Emin misin? Silmek için yeniden bas" : "Pisti ve işaretleri sıfırla", pist || r, () =>
                {
                    if (!_pistSor) _pistSor = true;
                    else { _kayit.PistSil(); PistSil(); if (_robot != null) _robot.KesifBasla(); _pistSor = false; _ekipNot = "Pist ve işaretler silindi. Yeni pist çizebilirsin."; }
                    EkipCiz();
                }),
                ("Isınma turu ve işaret denetimi", pist, () => Gec(() => IsinmaBaslat(IsinmaBitti))),
                ("Dönüş ayarı (40 sn, 1,5 m boş yer)", true, () => Gec(DonusAyariBaslat)),
                (_silSor ? "Emin misin? Silmek için yeniden bas" : "Skorları ve hayaletleri sil", true, () =>
                {
                    if (!_silSor) _silSor = true; else { _kayit.SkorlariSil(); _silSor = false; _ekipNot = "Skorlar silindi."; }
                    EkipCiz();
                }),
                (_kapatSor ? "Emin misin? Kapatmak için yeniden bas" : "Robotu kapat", RobotBagli, () =>
                {
                    if (!_kapatSor) _kapatSor = true; else { _kapatSor = false; RobotuKapat(); }
                    EkipCiz();
                }),
            };
        }

        void EkipCiz()
        {
            void Sekme(int s) { _ayarSekme = s; _silSor = _pistSor = _kapatSor = false; EkipCiz(); }
            var l = _ayarSekme == 0 ? KontrolSatirlari() : _ayarSekme == 1 ? SesSatirlari() : RobotSatirlari();
            if (_oyunAyar) _ekranlar.Ekip(null, _ayarSekme, 2, Sekme, l, "DEVAM ET", () => _oyunAyarKapat = true, OyundanCik);
            else _ekranlar.Ekip(EkipDurum, _ayarSekme, 3, Sekme, l, "KAPAT", () => Gec(AnaGoster), null);
        }

        /// <summary>Jetson'u düzgün kapatır. Şalter bundan önce kapatılırsa kart bozulabilir.</summary>
        void RobotuKapat()
        {
            if (!RobotBagli) { _ekipNot = "Robot bağlı değil."; return; }
            _ekipNot = "Robota kapan deniyor";
            StartCoroutine(_panel.Post(link.Host, "/api/guc", RobotPanelClient.Json("islem", "kapat"), (ok, hata) => _ekipNot = ok ? "Robot kapanıyor. 10 saniye sonra şalteri kapatabilirsin." : hata));
        }

        /// <summary>Oyunun ortasından ana ekrana. Robot durur, yarım kalan yarış kaydedilmez.</summary>
        void OyundanCik() { if (!_karartma.Suruyor) { _kaynak.Durdur(); Gec(AnaGoster); } }

        string EkipDurum() => (_robot == null ? "Sanal robot. Gerçek robot aranmıyor." : _robot.Durum + ". Pil 15,0 V altındaysa değiştir.")
            + "\n" + (_ekipNot != "" ? _ekipNot : _pist == null ? "Pist yok." : $"Pist {_pist.Boy.ToString("0.0", Hud.Tr)} m, {YarisOyunu.TurHesapla(_pist)} tur.");

        void TemaDegis()
        {
            bool g = !Ayarlar.Gece;
            PlayerPrefs.SetInt("hizli_gece", g ? 1 : 0); PlayerPrefs.Save();
            Ayarlar.TemaSec(g);
            if (_pist != null) PistKur(_pist, false);
            EkipGoster();
        }

        /// <summary>Kayıtlı işaret yerleriyle bu turda öğrenilenleri karşılaştırır.</summary>
        void IsinmaBitti()
        {
            var k = _kayit.PistOku(); float en = 0f; int n = 0, kotu = -1;
            if (k != null)
                foreach (var a in _kaynak.Isaretler)
                    foreach (var b in k.isaretler)
                        if (a.id == b.id) { float u = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z)); n++; if (u > en) { en = u; kotu = a.id; } }
            _ekipNot = en > Ayarlar.IsaretFark ? $"İşaret {kotu} {en * 100f:0} cm yerinden oynamış. Pisti yeniden çiz." : n > 0 ? $"Pist hazır. {n} işaret yerinde." : "Pist hazır.";
            Debug.Log("[HizliOyun] isinma: " + _ekipNot);
            EkipGoster();
        }

        // ================================================================ dönüş ayarı
        DonusAyari _ayar; YakalaEkrani _ayarEkran;

        void DonusAyariBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            Ac(Ekran.Ayar);
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }
            _ayar = new DonusAyari(_kaynak);
            _ayarEkran = YakalaEkrani.Kur(varliklar, true);
            _ayarEkran.Kumanda.AyarKur(-30f, OyunAyarIste);
        }

        void AyarGuncelle(float dt)
        {
            _ayar.Guncelle(dt, _girdi.Gaz);
            _ayarEkran.Goster(_girdi, _ayar.Duraklama, $"Dönüş ayarı, GAZ'ı basılı tut. %{Mathf.RoundToInt(_ayar.Oran * 100f)}", dt);
            if (!_ayar.Bitti || _karartma.Suruyor) return;
            if (_ayar.Olur) { _kayit.DonusYaz(_ayar.K, _ayar.E); _donus = _kayit.Donus(); if (_pist != null) _vitrin = new YarisOyunu(_pist, _kaynak, _donus); }
            _ekipNot = _ayar.Sonuc;
            Debug.Log("[HizliOyun] donus ayari: " + _ayar.Sonuc);
            Gec(EkipGoster);
        }

        void AyarTemizle() { if (_ayarEkran != null) _ayarEkran.Kumanda.Sil(); _ayarEkran = null; _ayar = null; }

        // ================================================================ gösteri
        readonly List<(Hayalet h, Araba a)> _gosteri = new List<(Hayalet, Araba)>();
        float _gosteriSaat, _gosteriAci;
        Vector3 _gosteriOrta; float _gosteriUzak;

        void GosteriBaslat()
        {
            var l = _kayit.Hayaletler(_pist.Id, YarisOyunu.TurHesapla(_pist));
            if (l.Count == 0) { Ac(Ekran.Ana); return; }
            _ekranlar.Kapat(); DunyaTemizle();
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }
            Ac(Ekran.Gosteri);
            foreach (var k in l)
            {
                var a = Araba.Kur(varliklar, k.takili);
                a.transform.localScale = Vector3.one * 1.5f;
                _gosteri.Add((new Hayalet(k, k.ad), a));
            }
            _gosteriSaat = 0f;
            Vector2 p = _pist.Orta[0], q = p;
            foreach (var o in _pist.Orta) { p = Vector2.Min(p, o); q = Vector2.Max(q, o); }
            _gosteriOrta = new Vector3((p.x + q.x) * 0.5f, 0f, (p.y + q.y) * 0.5f);
            _gosteriUzak = Mathf.Max(1.6f, (q - p).magnitude * 0.72f);
            if (_robot != null) arkaPlan.enabled = false;
            _ekranlar.Gosteri(_kayit.Skorlar(_pist.Id, YarisOyunu.TurHesapla(_pist), 3), _kayit.YakalaSkorlari(3), () => Gec(AnaGoster));
        }

        void GosteriTemizle()
        {
            if (_gosteri.Count == 0) return;
            foreach (var (_, a) in _gosteri) if (a != null) Destroy(a.gameObject);
            _gosteri.Clear();
            arkaPlan.enabled = true;
        }

        void GosteriCiz(float dt)
        {
            _gosteriSaat += dt; _gosteriAci += dt * 5f;
            float son = 0f;
            foreach (var (h, a) in _gosteri)
            {
                h.Guncelle(_gosteriSaat); son = Mathf.Max(son, h.Kayit.sure);
                a.Guncelle(_pist.Yer(h.S, h.D), _pist.YawS(h.S), 0f, h.Hiz, (h.Bit & 1) != 0, 0f, dt);
            }
            if (_gosteriSaat > son + 2f && !_karartma.Suruyor) { Gec(() => { GosteriTemizle(); GosteriBaslat(); }); _gosteriSaat = 0f; }
            var yon = Quaternion.Euler(0f, _gosteriAci, 0f);
            // pist ekranın sağında dursun: solda skor tablosu var
            var yer = _gosteriOrta + yon * new Vector3(-0.22f * _gosteriUzak, 0f, 0f);
            kamera.transform.position = yer + yon * new Vector3(0f, _gosteriUzak * 1.05f, -_gosteriUzak * 0.8f);
            kamera.transform.rotation = yon * Quaternion.Euler(52f, 0f, 0f);
            kamera.fieldOfView = 46f;
        }
    }

    /// <summary>
    /// Dönüş ayarı: sırayla sağa ve sola, giderken ve yerinde döner, her birinin dönüş hızını ölçer. Robot yalnız GAZ basılıyken hareket eder.
    /// w = k · max(0, D − e) eğrisinin k ve e değeri bulunur.
    /// </summary>
    public sealed class DonusAyari
    {
        static readonly (float v, float d)[] Adimlar = { (0.16f, 0.30f), (0.16f, 0.45f), (0.16f, 0.60f), (0f, 0.40f), (0f, 0.56f), (0f, 0.70f) };
        const float Sure = 1.6f, Olcu = 0.6f;
        readonly ISurusKaynagi _k;
        int _adim, _pozNo = -1, _n;
        float _t, _basYaw, _basT, _yaw, _sonT, _zaman, _kapali;
        bool _olcuyor;
        readonly float[] _w = new float[12];

        public bool Bitti { get; private set; }
        public bool Olur { get; private set; }
        public float K { get; private set; }
        public float E { get; private set; }
        public string Sonuc { get; private set; } = "";
        public string Duraklama { get; private set; }
        public float Oran => (_adim + _t / Sure) / 12f;

        public DonusAyari(ISurusKaynagi k) { _k = k; }

        public void Guncelle(float dt, bool gaz)
        {
            _k.Guncelle(dt); _zaman += dt;
            var (v, d) = Adimlar[Mathf.Min(_adim, 11) / 2]; float yon = _adim % 2 == 0 ? 1f : -1f;
            _kapali = _k.OnKapali && v > 0f ? _kapali + dt : 0f;
            Duraklama = !_k.Hazir ? "Robot bağlantısı zayıf" : !_k.KonumVar ? "İşaret aranıyor" : _kapali > Ayarlar.OnKapaliSure ? "Önün kapalı, robotu çevir" : null;
            if (Bitti || Duraklama != null || !gaz || (_k.OnKapali && v > 0f)) { _k.Durdur(); _t = 0f; _olcuyor = false; return; }      // yarım kalan adım baştan
            _k.Teker(v + yon * d * 0.5f, v - yon * d * 0.5f);
            _t += dt;
            if (_k.PozNo != _pozNo)
            {
                _pozNo = _k.PozNo; _yaw = _n++ == 0 ? _k.YawDerece : _yaw + Mathf.DeltaAngle(_yaw, _k.YawDerece); _sonT = _zaman;
                if (!_olcuyor && _t > Olcu) { _olcuyor = true; _basYaw = _yaw; _basT = _zaman; }
            }
            if (_t < Sure) return;
            _w[_adim] = _olcuyor && _sonT > _basT + 0.3f ? yon * (_yaw - _basYaw) * Mathf.Deg2Rad / (_sonT - _basT) : 0f;
            _t = 0f; _olcuyor = false;
            if (++_adim == 12) { _adim = 11; _k.Durdur(); Hesapla(); Bitti = true; }
        }

        void Hesapla()
        {
            float sx = 0, sy = 0, sxx = 0, sxy = 0, sag = 0, sol = 0; int n = 0;
            for (int i = 0; i < 12; i++)
            {
                if (i % 2 == 0) sag += _w[i]; else sol += _w[i];
                if (_w[i] < 0.12f) continue;        // hiç dönmediyse eğrinin düz kısmıdır
                float x = Adimlar[i / 2].d; n++; sx += x; sy += _w[i]; sxx += x * x; sxy += x * _w[i];
            }
            float p = n * sxx - sx * sx;
            if (n < 4 || p < 1e-4f) { Sonuc = "Dönüş ayarı olmadı, robot yeterince dönmedi. Eski değer kaldı."; return; }
            float k = (n * sxy - sx * sy) / p, e = k > 0.1f ? (k * sx - sy) / (n * k) : 0f;
            if (k < 1f) { Sonuc = "Dönüş ayarı olmadı, ölçüm tutarsız. Eski değer kaldı."; return; }
            K = Mathf.Clamp(k, 1.5f, 10f); E = Mathf.Clamp(e, 0f, 0.5f); Olur = true;
            float fark = Mathf.Abs(sag - sol) / Mathf.Max(0.1f, (sag + sol) * 0.5f);
            Sonuc = $"Dönüş ayarı tamam (k {K:0.00}, e {E:0.00})." + (fark > 0.30f ? $" Sağ ve sol %{fark * 100f:0} farklı, zemine ve lastiklere bak." : "");
        }
    }
}
