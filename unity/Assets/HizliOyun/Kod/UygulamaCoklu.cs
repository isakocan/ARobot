using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Yerel ağ çok oyunculu akışı: Yarış, Safari ve Serbest modlarda ortak dünya, ortak yaratıklar/oyuncaklar, 360° oda görüntüsü ve canlı eşitleme.</summary>
    public sealed partial class Uygulama
    {
        CokluOyun _coklu;
        bool _cokluKatilModu, _cokluMisafirSanal, _cokluOnceRobot, _cokluKornaBekliyor, _cokluGeriSayimHazir;
        int _cokluTohum;
        DunyaTuru _cokluDunya;
        float _cokluGonderAra, _cokluSkorAra, _fotoAra;
        Vector2 _sonFotoYer = new Vector2(-99f, -99f);
        string _cokluNot = "";
        AgYarisci[] _agRakipler;
        Takili[] _agTakili;
        OdaKuresi _odaKuresi;
        readonly List<(Vector2 yer, float yaw, byte[] jpg)> _odaFotoOnbellek = new List<(Vector2, float, byte[])>();

        readonly List<AgGezgin> _agGezgin = new List<AgGezgin>();
        readonly List<Araba> _agGezginAraba = new List<Araba>();
        readonly List<(RectTransform kok, Text yazi)> _agGezginEtiket = new List<(RectTransform, Text)>();
        Canvas _agGezginTuval;

        bool CokluYarista => _coklu != null && _coklu.Yarista && _coklu.Mod == OdaModu.Yaris && _agRakipler != null && _agRakipler.Length > 0;

        void CokluHazirla()
        {
            _coklu = new CokluOyun(YerelAglarGenis);
            _odaKuresi = new OdaKuresi(varliklar);
            _coklu.ListeDegisti += () =>
            {
                if (_ekran == Ekran.Oda) OdaGoster();
                else if (_ekran == Ekran.Serbest)
                {
                    if (_coklu.Misafir && _park != null && _park.Tema != _coklu.Tema) { _serbestTema = _coklu.Tema; _park.TemaAyarla(_serbestTema, _robot == null ? kamera : null); }
                    if (_agGezginTuval != null) CokluGezginYenile();
                }
            };
            _coklu.OyunBasla += (mod, tohum, dunya, tur) => CokluOyunBaslat(mod, tohum, (DunyaTuru)dunya);
            _coklu.GeriSayimGeldi += () =>
            {
                _cokluGeriSayimHazir = true;
                _oyun?.GeriSayimAc();
                _yakala?.GeriSayimAc();
            };
            _coklu.KonumGeldi += (id, s, d, hiz, nitro, yildiz, takla, ucusT) =>
            {
                if (_oyun == null || !_oyun.Coklu) return;
                foreach (var y in _oyun.Herkes)
                {
                    if (y is AgYarisci ag && ag.Id == id)
                    {
                        ag.PaketAl(s, d, hiz, nitro, yildiz, takla, ucusT, Time.time);
                        break;
                    }
                }
            };
            _coklu.DunyaKonumGeldi += (id, x, z, yaw, hiz, nitro, korna) =>
            {
                foreach (var g in _agGezgin)
                    if (g.Id == id) { g.PaketAl(x, z, yaw, hiz, nitro, korna, Time.time); break; }
            };
            _coklu.BittiGeldi += (id, sure) =>
            {
                if (_oyun == null || !_oyun.Coklu) return;
                foreach (var y in _oyun.Herkes)
                {
                    if (y is AgYarisci ag && ag.Id == id) { ag.BitisSuresi = sure; break; }
                }
            };
            _coklu.SkorGeldi += (id, para, adet, bitti) =>
            {
                foreach (var g in _agGezgin)
                    if (g.Id == id) { g.SkorPara = para; g.SkorAdet = adet; g.Bitti |= bitti; break; }
            };
            _coklu.OdaFotoGeldi += (yer, yaw, jpg) =>
            {
                Debug.Log($"[HizliOyun] oda foto alindi: {jpg.Length} B");
                _odaKuresi?.KareEkle(yer, yaw, jpg);
                if (_oda != null && _odaKuresi != null && _odaKuresi.Var) _oda.gameObject.SetActive(false);
            };
            _coklu.AvEkleGeldi += (id, turId, yer, y, omur) => _yakala?.AgAvEkle(id, turId, yer, y, omur);
            _coklu.AvVurGeldi += (id, kim, mukemmel) =>
            {
                if (!_coklu.EvSahibi || _yakala == null) return;
                if (!_yakala.AgVurIsle(id, mukemmel, out int kaz)) return;
                var o = _coklu.Oyuncular.Find(x => x.id == kim);
                _coklu.AvYakalandiGonder(id, kim, o != null ? o.ad : "Misafir", kaz, mukemmel);
            };
            _coklu.AvYakalandiGeldi += (id, kim, kimAd, para, mukemmel) =>
            {
                if (_yakala == null) return;
                bool ben = kim == _coklu.BenId;
                _yakala.AgAvYakalandi(id, ben, mukemmel);
                if (!ben && _yakalaEkran != null) _yakalaEkran.Kumanda.Mesaj(kimAd.ToUpper(Hud.Tr) + " YAKALADI!", 0.9f, Ayarlar.Altin, 0.55f);
            };
            _coklu.AvGittiGeldi += id => _yakala?.AgAvSil(id);
            _coklu.OyuncakGeldi += (id, tur, yer, yaw) => _park?.AgOyuncakEkle(id, tur, yer, yaw);
            _coklu.ParkOlayGeldi += (id, tur, x, z, vx, vz, kim) =>
            {
                if (kim == _coklu.BenId) return;
                _park?.AgParkOlayAl(id, tur, x, z, vx, vz);
            };
            _coklu.TopDurumGeldi += (id, yer, hiz, y, yHiz, gol) => _park?.AgTopDurumAl(id, yer, hiz, y, yHiz, gol);
            _coklu.OdayaDonuldu += () =>
            {
                if (_ekran == Ekran.Yaris || _ekran == Ekran.Yakala || _ekran == Ekran.Serbest || _ekran == Ekran.Sonuc || _ekran == Ekran.Oda) Gec(OdaGoster);
            };
            _coklu.Kapandi += sebep =>
            {
                _cokluNot = sebep;
                _odaKuresi?.Temizle();
                if (_cokluMisafirSanal) { _cokluMisafirSanal = false; if (_cokluOnceRobot) KaynakKur(true); }
                if (_ekran == Ekran.Oda || _ekran == Ekran.Yaris || _ekran == Ekran.Yakala || _ekran == Ekran.Serbest || _ekran == Ekran.Sonuc) Gec(AnaGoster);
            };
        }

        void OdaFotoYakala(float dt, bool zorla = false, bool kesif = false)
        {
            if (_robot == null || _odaIsik == null || !_odaIsik.Canli) return;
            if (!zorla && (_fotoAra -= dt) > 0f) return;
            var yer = _robot.KareYer;
            float enAzMesafe = kesif ? 0.40f : 0.55f;
            if (!zorla && Vector2.Distance(yer, _sonFotoYer) < enAzMesafe) return;
            _fotoAra = kesif ? 0.25f : 0.6f;
            var jpg = _odaIsik.FotoJpg(84);
            if (jpg == null) return;
            _sonFotoYer = yer;
            bool degisti = false;
            for (int i = 0; i < _odaFotoOnbellek.Count; i++)
            {
                if (Vector2.Distance(_odaFotoOnbellek[i].yer, yer) < 0.35f)
                {
                    _odaFotoOnbellek[i] = (yer, _robot.KareYaw, jpg);
                    degisti = true;
                    break;
                }
            }
            if (!degisti)
            {
                if (_odaFotoOnbellek.Count >= 36) _odaFotoOnbellek.RemoveAt(0);
                _odaFotoOnbellek.Add((yer, _robot.KareYaw, jpg));
            }
            if (_coklu != null && _coklu.EvSahibi)
            {
                Debug.Log($"[HizliOyun] oda foto yollandi: {jpg.Length} B");
                _coklu.OdaFotoEkle(yer, _robot.KareYaw, jpg);
            }
        }

        void CokluGuncelle(float dt)
        {
            if (_coklu == null) return;
            _coklu.RobotSahibiAyarla(_robot != null && link.IsConnected && !_cokluMisafirSanal);
            if (_ekran == Ekran.Ana && !_coklu.Aktif) _coklu.OdaAraGuncelle(dt);
            _coklu.Guncelle(dt);
            if (_coklu.EvSahibi && _robot != null && _odaIsik != null && _odaIsik.Canli) OdaFotoYakala(dt);
            if (!_coklu.Aktif || !_coklu.Yarista) return;

            if (_oyun != null && _oyun.Coklu && (_ekran == Ekran.Yaris || _ekran == Ekran.Sonuc))
            {
                if ((_cokluGonderAra -= dt) <= 0f)
                {
                    _cokluGonderAra = 0.05f;
                    _coklu.KonumGonder(_oyun.Oyuncu.S, _oyun.Oyuncu.D, _oyun.OyuncuHizi, _oyun.NitroAcik, _oyun.Yildiz > 0f, _oyun.Takla, _oyun.UcusT);
                }
            }
            else if ((_ekran == Ekran.Yakala && _yakala != null && !_yakala.Isinma) || (_ekran == Ekran.Serbest && _serbest != null))
            {
                if ((_cokluGonderAra -= dt) <= 0f)
                {
                    _cokluGonderAra = 0.05f;
                    float x = _govde != null ? _govde.transform.position.x : _goz.Konum.x;
                    float z = _govde != null ? _govde.transform.position.z : _goz.Konum.y;
                    float yaw = _govde != null ? _govde.transform.eulerAngles.y : _goz.Yaw;
                    bool nitro = _yakala != null ? _yakala.NitroAcik : _serbest.NitroAcik;
                    _coklu.DunyaKonumGonder(x, z, yaw, _kaynak.Hiz, nitro, _cokluKornaBekliyor);
                    _cokluKornaBekliyor = false;
                }
                if (_ekran == Ekran.Yakala && _yakala != null && (_cokluSkorAra -= dt) <= 0f)
                {
                    _cokluSkorAra = 1.0f;
                    _coklu.SkorGonder(_yakala.Para, _yakala.Yakalananlar.Count, false);
                }
            }
        }

        void CokluMenuAc()
        {
            if (_kisi == null) _kisi = _kayit.Bul("Oyuncu");
            if (_coklu?.BulunanOda != null && _coklu.BulunanOda.Katilabilir) OdayaKatilBas();
            else Gec(() => OdaAcBas(_pist != null ? OdaModu.Yaris : OdaModu.Serbest));
        }

        void OdaAcBas(OdaModu mod = OdaModu.Yaris, List<IsaretYeri> ekstraIsaret = null)
        {
            if (_pist == null && mod != OdaModu.Serbest) return;
            _cokluKatilModu = false; _cokluNot = "";
            Vector2 orta = Vector2.zero, yarim = new Vector2(2.0f, 1.6f);
            if (_sanal != null && _sanal.Oda.HasValue) { orta = _sanal.Oda.Value.center; yarim = _sanal.Oda.Value.size * 0.5f; }
            else if (_kaynak != null && _kaynak.KonumVar) orta = _kaynak.Konum;
            var isr = new List<IsaretYeri>();
            if (_kaynak != null && _kaynak.Isaretler != null) isr.AddRange(_kaynak.Isaretler);
            if (ekstraIsaret != null)
                foreach (var e in ekstraIsaret)
                    if (!isr.Exists(x => x.id == e.id)) isr.Add(e);
            bool ok = _coklu.OdaAc(_kisi.ad, _kisi.takili, _pist, _robot != null && link.IsConnected, mod, orta, yarim, 0, isr);
            if (!ok) { _cokluNot = "Oda açılamadı"; return; }
            foreach (var f in _odaFotoOnbellek) _coklu.OdaFotoEkle(f.yer, f.yaw, f.jpg);
            OdaFotoYakala(0f, true);
            OdaGoster();
        }

        void OdayaKatilBas()
        {
            if (_coklu?.BulunanOda == null) return;
            _cokluKatilModu = true; _cokluNot = "";
            AdSec(false);
        }

        void MisafirSanalaGec()
        {
            if (_cokluMisafirSanal) return;
            _cokluMisafirSanal = true;
            TurKaydiKapat();
            _kaynak?.Durdur();
            if (_robot != null) { _robot.Kapat(); _robot = null; }
            arkaPlan.gameObject.SetActive(false); derinlik.gameObject.SetActive(false); uyum.gameObject.SetActive(false); link.gameObject.SetActive(false);
        }

        void OdayaKatilTamamla()
        {
            var oda = _coklu?.BulunanOda;
            _cokluKatilModu = false;
            if (oda == null) { _cokluNot = "Oda kapandı"; AnaGoster(); return; }
            _cokluOnceRobot = _robot != null;
            if (oda.robotlu) MisafirSanalaGec();
            _coklu.Katil(oda.ip, oda.tcpPort, oda.udpPort, _kisi.ad, _kisi.takili);
            OdaGoster();
        }

        void OdaGoster()
        {
            DunyaTemizle();
            Ac(Ekran.Oda);
            bool sahip = _coklu != null && _coklu.EvSahibi;
            var mod = _coklu != null ? _coklu.Mod : OdaModu.Yaris;
            int tema = _coklu != null ? _coklu.Tema : 0;
            bool pistVar = _coklu != null && _coklu.OdaPisti != null;
            var liste = _coklu != null ? new List<OdaOyuncu>(_coklu.Oyuncular) : new List<OdaOyuncu>();
            string alt = sahip
                ? (liste.Count < 2 ? "Oyuncu bekleniyor" : $"{liste.Count} / {CokluOyun.EnCokOyuncu}")
                : (liste.Count == 0 ? "Odaya bağlanılıyor" : $"{liste.Count} / {CokluOyun.EnCokOyuncu}");
            _ekranlar.Oda(sahip, mod, tema, pistVar, liste, alt,
                m => _coklu?.ModSec(m),
                t => _coklu?.TemaSec(t),
                () =>
                {
                    if (!sahip || liste.Count < 1) return;
                    int tohum = UnityEngine.Random.Range(1, 100000);
                    var dunya = (DunyaTuru)(_kisi.yaris % 4);
                    _coklu.OyunBaslat(tohum, dunya, _pist != null ? YarisOyunu.TurHesapla(_pist) : 3);
                },
                () => Gec(CokluCik));
        }

        void CokluOyunBaslat(OdaModu mod, int tohum, DunyaTuru dunya)
        {
            _cokluTohum = tohum; _cokluDunya = dunya; _cokluKornaBekliyor = false; _cokluSkorAra = 0f; _cokluGeriSayimHazir = false;
            if (_coklu.Misafir)
            {
                MisafirSanalaGec();
                if (mod != OdaModu.Serbest && _coklu.OdaPisti != null)
                {
                    var p = _coklu.OdaPisti;
                    SanalKur(p, default, default, p.Orta[0], p.YawS(0f));
                    PistKur(p, false);
                }
                else
                {
                    var p = _coklu.OdaPisti;
                    Vector2 orta = _coklu.OdaOrta, yarim = _coklu.OdaYarim;
                    if (p != null)
                    {
                        Vector2 a = p.Orta[0], b = a;
                        foreach (var q in p.Orta) { a = Vector2.Min(a, q); b = Vector2.Max(b, q); }
                        orta = (a + b) * 0.5f; yarim = (b - a) * 0.5f;
                    }
                    Vector2 kay = new Vector2((_coklu.BenId % 3 - 1) * 0.45f, -0.45f);
                    SanalKur(null, orta, yarim, orta + kay, 0f);
                }
                if (_sanal != null && _coklu.OdaIsaretler.Count > 0)
                {
                    _sanal.Isaretler.Clear();
                    _sanal.Isaretler.AddRange(_coklu.OdaIsaretler);
                }
                if (_oda != null && _odaKuresi != null && _odaKuresi.Var) _oda.gameObject.SetActive(false);
            }

            if (mod == OdaModu.Yaris)
            {
                var rList = new List<AgYarisci>(); var tList = new List<Takili>();
                float[] yanlar = { -0.15f, 0.15f, 0f }; int yi = 0;
                foreach (var o in _coklu.Oyuncular)
                {
                    if (o.id == _coklu.BenId) continue;
                    float d = yanlar[yi % yanlar.Length]; yi++;
                    rList.Add(new AgYarisci(o.id, o.ad, o.gercekRobot, Ayarlar.ArabaIleri, d));
                    tList.Add(o.takili != null ? o.takili.Kopya() : new Takili());
                }
                _agRakipler = rList.ToArray(); _agTakili = tList.ToArray();
                Gec(YarisBaslat);
            }
            else if (mod == OdaModu.Safari)
            {
                _agRakipler = null; _agTakili = null;
                CokluGezginListeHazirla();
                Gec(YakalaBaslat);
            }
            else
            {
                _agRakipler = null; _agTakili = null;
                CokluGezginListeHazirla();
                Gec(SerbestBaslat);
            }
        }

        void CokluGezginListeHazirla()
        {
            _agGezgin.Clear();
            if (_coklu == null) return;
            foreach (var o in _coklu.Oyuncular)
                if (o.id != _coklu.BenId) _agGezgin.Add(new AgGezgin(o.id, o.ad, o.gercekRobot, o.takili));
        }

        void CokluGezginKur(Canvas tuval)
        {
            CokluGezginTemizle();
            _agGezginTuval = tuval;
            CokluGezginListeHazirla();
            CokluGezginGorselKur();
        }

        void CokluGezginYenile()
        {
            if (_coklu == null || _agGezginTuval == null) return;
            bool degisti = false;
            foreach (var o in _coklu.Oyuncular)
            {
                if (o.id == _coklu.BenId) continue;
                if (!_agGezgin.Exists(g => g.Id == o.id)) { _agGezgin.Add(new AgGezgin(o.id, o.ad, o.gercekRobot, o.takili)); degisti = true; }
            }
            for (int i = _agGezgin.Count - 1; i >= 0; i--)
            {
                int id = _agGezgin[i].Id;
                if (!_coklu.Oyuncular.Exists(o => o.id == id)) { _agGezgin.RemoveAt(i); degisti = true; }
            }
            if (degisti) CokluGezginGorselKur();
        }

        void CokluGezginGorselKur()
        {
            foreach (var a in _agGezginAraba) if (a != null) Destroy(a.gameObject);
            foreach (var e in _agGezginEtiket) if (e.kok != null) Destroy(e.kok.gameObject);
            _agGezginAraba.Clear(); _agGezginEtiket.Clear();
            if (_agGezginTuval == null) return;
            var turuncu = new Color(0.91f, 0.36f, 0.08f, 0.94f);
            foreach (var g in _agGezgin)
            {
                var a = Araba.Kur(varliklar, g.Takili);
                a.GecisKur(varliklar);
                a.gameObject.SetActive(false);
                _agGezginAraba.Add(a);

                var boy = new Vector2(Mathf.Max(132f, 48f + g.Ad.Length * 18f), 46f);
                var r = Parca.Bos(_agGezginTuval.transform, "AgEtiket", Vector2.zero, Vector2.zero, boy);
                r.pivot = new Vector2(0.5f, 0f);
                r.SetSiblingIndex(0);
                Parca.Resim(r, Parca.Hap, turuncu, Parca.Orta, Vector2.zero, boy);
                var y = Parca.Yazi(r, varliklar.kucukYazi, 30, g.Ad, TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, boy, 0);
                r.gameObject.SetActive(false);
                _agGezginEtiket.Add((r, y));
            }
        }

        void CokluGezginTemizle()
        {
            foreach (var a in _agGezginAraba) if (a != null) Destroy(a.gameObject);
            foreach (var e in _agGezginEtiket) if (e.kok != null) Destroy(e.kok.gameObject);
            _agGezginAraba.Clear(); _agGezginEtiket.Clear();
            _agGezginTuval = null;
        }

        void CokluGezginCiz(float dt)
        {
            if (_agGezginTuval == null || _agGezgin.Count != _agGezginAraba.Count) return;
            for (int i = 0; i < _agGezgin.Count; i++)
            {
                var g = _agGezgin[i]; var a = _agGezginAraba[i]; var et = _agGezginEtiket[i];
                g.Yumusat(dt);
                bool hazir = !g.Ilk && !_kor;
                if (a.gameObject.activeSelf != hazir) a.gameObject.SetActive(hazir);
                if (!hazir) { if (et.kok.gameObject.activeSelf) et.kok.gameObject.SetActive(false); continue; }

                a.Guncelle(g.Yer, g.Yaw, 0f, g.Hiz, g.Nitro, 0f, dt);
                var t = a.transform;
                float u = Vector2.Distance(new Vector2(t.position.x, t.position.z), _goz.Konum);
                float boy = PistNesneleri.Uzak(t.position, kamera.transform.position);
                t.localScale = Vector3.one * Mathf.Max(0.001f, boy);
                float yakin = Mathf.InverseLerp(0.28f, 0.42f, u) * (g.Koptu(Time.time) ? 0.35f : 1f);
                if (_govde != null)
                {
                    var gf = _govde.transform.position - t.position; gf.y = 0f;
                    a.Icinden(Mathf.InverseLerp(0.36f, 0.22f, gf.magnitude), dt);
                }
                a.Saydam(1f - yakin);
                if (g.KornaTetik)
                {
                    g.KornaTetik = false;
                    _efekt.Ses.Cal3B("korna", t.position, 0.45f, 1.05f, 0.06f);
                    a.Surucu.Oynat("Jump");
                }
                else a.Surucu.Oynat(g.Hiz > 0.05f ? "Idle" : "Dance");
                if (boy > 0.5f && yakin > 0.6f && g.Hiz > 0.05f && g.Takili.iz != "duman" && UnityEngine.Random.value < dt * 14f)
                    _efekt.Iz(t.position - t.forward * 0.1f + Vector3.up * 0.02f, -t.forward, g.Takili.iz, g.Nitro, 0.8f);

                var sp = kamera.WorldToScreenPoint(t.position + Vector3.up * (a.Yuk + Ayarlar.EtiketYukseklik));
                bool goster = boy > 0.4f && yakin > 0.4f && sp.z > 0.25f && sp.x > 0f && sp.x < Screen.width && sp.y > 0f && sp.y < Screen.height;
                if (et.kok.gameObject.activeSelf != goster) et.kok.gameObject.SetActive(goster);
                if (goster)
                {
                    et.kok.position = new Vector3(sp.x, sp.y, 0f);
                    et.kok.localScale = Vector3.one * Mathf.Clamp(1.1f / sp.z, 0.8f, 1f);
                }
            }
        }

        List<YakalaSkoru> CokluSafariSkorlari(int benimPara, int benimAdet, out int benimSira)
        {
            var l = new List<(string ad, int para, int adet, bool ben)> { (_kisi.ad, benimPara, benimAdet, true) };
            foreach (var g in _agGezgin) l.Add((g.Ad, g.SkorPara, g.SkorAdet, false));
            l.Sort((a, b) => b.para.CompareTo(a.para));
            benimSira = l.FindIndex(x => x.ben);
            return l.ConvertAll(x => new YakalaSkoru { ad = x.ad, para = x.para, adet = x.adet });
        }

        void CokluCik()
        {
            _cokluKatilModu = false; _agRakipler = null; _agTakili = null;
            _odaKuresi?.Temizle();
            CokluGezginTemizle(); _agGezgin.Clear();
            _coklu?.Kapat();
            if (_cokluMisafirSanal)
            {
                _cokluMisafirSanal = false;
                if (_cokluOnceRobot) KaynakKur(true);
            }
            AnaGoster();
        }
    }
}
