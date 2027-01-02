using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Safari (robot pistte kendisi gider, yaratıklar yol boyunda ve her yanda, top bakılan yöne) ve ekip ısınma turu.</summary>
    public sealed partial class Uygulama
    {
        YakalaOyunu _yakala;
        YakalaEkrani _yakalaEkran;
        readonly List<AvGorsel> _av = new List<AvGorsel>();
        float _yakalaSon;
        Action _isinmaBitti;
        float _pariltiAra;
        Av _kilitliAv;
        readonly List<Top> _toplar = new List<Top>();
        float _atisTampon;

        OtoPilot YakalaOto => _yakala?.Oto;
        Kumanda YakalaKumandasi => _yakalaEkran != null ? _yakalaEkran.Kumanda : null;

        void YakalaTemizle()
        {
            if (_yakalaEkran != null) _yakalaEkran.Kumanda.Sil();
            foreach (var a in _av) if (a != null) Destroy(a.gameObject);
            _av.Clear(); _yakala = null; _yakalaEkran = null; _kilitliAv = null;
            foreach (var t in _toplar) if (t != null) Destroy(t.gameObject);
            _toplar.Clear(); _atisTampon = 0f;
            if (_giris != null) { Destroy(_giris.gameObject); _giris = null; }
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(true);
            if (_nesneler != null) _nesneler.gameObject.SetActive(true);
        }

        GirisGorsel _giris;
        /// <summary>Robot başlangıç çizgisine giriyorsa onu götüren, yoksa null.</summary>
        Yanasma Giren => _oyun != null ? _oyun.Yanas : _yakala?.Yanas;
        void GirisCiz(float dt)
        {
            if (_giris == null) return; var y = _kor ? null : Giren;
            if (_giris.gameObject.activeSelf != (y != null)) _giris.gameObject.SetActive(y != null);
            if (y != null) _giris.Guncelle(y, dt);
        }

        void YakalaBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            if (_nesneler != null) _nesneler.gameObject.SetActive(false);      // safaride altın ve engel yok
            Ac(Ekran.Yakala);
            Ayarlar.ArkaAyarla(true);
            _bakis.Sifirla();
            _bakis.SensorleriAc();
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus);
            _safariTema = _coklu != null && _coklu.Aktif ? _coklu.Tema : _kisi.yaris % 5;
            if (_coklu != null && _coklu.Aktif)
            {
                if (_coklu.Misafir) { _yakala.AgMisafir = true; _yakala.GeriSayimBekle = !_cokluGeriSayimHazir; }
                else if (_yakala.Yanas == null) _coklu.GeriSayimBaslat();
                else _yakala.GeriSayimAcildi += () => _coklu.GeriSayimBaslat();
            }
            if (_robot != null) _yakala.Acik = AvYeriAcik;
            else if (_sanal != null) _yakala.OdaSiniri = _sanal.Oda;
            _yakala.Oldu += AvOlayi;
            _yakalaEkran = YakalaEkrani.Kur(varliklar, false);
            _yakalaEkran.Kumanda.MerkezleBas = () => _bakis.Merkezle();
            _yakalaEkran.Kumanda.AyarKur(-110f, OyunAyarIste);
            _govde = Govde.Kur(varliklar, kamera, _kisi.takili, true);
            _efekt.Korna = _kisi.takili.korna;
            _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikKisik);
            _yakalaSon = 0f; _giris = GirisGorsel.Kur(varliklar, _pist); DunyaKur();
            if (_coklu != null && _coklu.Aktif && !_yakala.Isinma) CokluGezginKur(_yakalaEkran.Kumanda.Tuval);
        }

        /// <summary>Ekip için yavaş tek tur: robot pisti gezer, işaretler yeniden öğrenilir.</summary>
        void IsinmaBaslat(Action bitti)
        {
            _ekranlar.Kapat(); DunyaTemizle();
            Ac(Ekran.Yakala);
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(true);
            _bakis.Sifirla();
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus, true);
            _yakalaEkran = YakalaEkrani.Kur(varliklar, true);
            _govde = Govde.Kur(varliklar, kamera, new Takili());
            _isinmaBitti = bitti; _yakalaSon = 0f;
            _yakalaEkran.Kumanda.AyarKur(-30f, OyunAyarIste);
        }

        void AvOlayi(Olay o, Av a, int deger)
        {
            AvGorsel ag = null;
            if (o == Olay.YaratikCikti && a != null) { ag = AvGorsel.Kur(varliklar, a); _av.Add(ag); }
            else if (a != null) { for (int i = 0; i < _av.Count; i++) if (_av[i].Av == a) { ag = _av[i]; break; } }

            var k = _yakalaEkran.Kumanda;
            Vector3 yer = kamera.transform.position + kamera.transform.forward * 0.8f;
            if (a != null) yer = new Vector3(a.Yer.x, a.Y + (o == Olay.YaratikCikti ? 0.04f : 0.14f), a.Yer.y);
            _efekt.Ver(o, yer, o == Olay.Bitis ? 2f : (o == Olay.Yakalandi || o == Olay.Mukemmel) ? _yakala.Seri : deger);
            var e = kamera.WorldToScreenPoint(yer);
            switch (o)
            {
                case Olay.Tik:
                    k.Mesaj(deger.ToString(), 0.95f, Color.white, 1.5f);
                    if (!_yakala.Basladi && deger >= 1 && deger <= 3) _efekt.Anons(deger == 3 ? "uc" : deger == 2 ? "iki" : "bir", true);
                    break;
                case Olay.Basla:
                    k.Mesaj("BAŞLA!", 0.9f, Ayarlar.Altin);
                    _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes);
                    _efekt.Anons("av_basla", true); _cayir?.Basla(Duzlem(_govde.transform.position));
                    if (_son != null) DunyaDegis();
                    break;
                case Olay.SonTur:
                    k.Mesaj("SON 15 SANİYE!", 1.3f, Ayarlar.Altin, 0.7f);
                    _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes, 1.1f);
                    _efekt.Anons("son_15", true);
                    break;
                case Olay.YaratikCikti:
                    if (_coklu != null && _coklu.EvSahibi && a != null)
                        _coklu.AvEkleGonder(a.Id, a.Tur.Kisilik == AvKisilik.Ejder ? -1 : Array.IndexOf(AvTuru.Hepsi, a.Tur), a.Yer, a.Y, a.Omur);
                    if (a != null && a.Tur.Kisilik == AvKisilik.Ejder)
                    {
                        k.Mesaj("ALTIN EJDER SAHADA!", 1.4f, Ayarlar.Altin, 0.66f);
                        _efekt.Ses.Cal("ejder_uyari", 0.82f);
                        _efekt.Anons("ejder", true);
                        _robot?.Buzzer("EF_ZIL");
                    }
                    break;
                case Olay.KalkanKirildi:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Jump", 0.65f);
                    _yakalaEkran.Ucan(deger == 1 ? "KALKAN KIRILDI!" : "AŞIRI YÜK!", e, Ayarlar.Nitro);
                    _efekt.Anons("kalkan", false, 5.2f);
                    break;
                case Olay.Yakalandi:
                    if (_coklu != null && _coklu.EvSahibi && a != null) _coklu.AvYakalandiGonder(a.Id, _coklu.BenId, _kisi.ad, deger, false);
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Dance", 0.8f);
                    _yakalaEkran.Ucan("+" + deger, e, Ayarlar.Altin);
                    if (_yakala.Seri >= 3) _efekt.Anons("seri", false, 5.5f);
                    break;
                case Olay.Mukemmel:
                    if (_coklu != null && _coklu.EvSahibi && a != null) _coklu.AvYakalandiGonder(a.Id, _coklu.BenId, _kisi.ad, deger, true);
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Jump", 0.85f);
                    _yakalaEkran.Ucan("MÜKEMMEL +" + deger, e, Ayarlar.RakipRengi);
                    _efekt.Anons(_yakala.Seri >= 3 ? "seri" : "yakalandi", false, 5.2f);
                    break;
                case Olay.Atis: _govde?.SurucuTepki("Jump", 0.45f); break;
                case Olay.Nitro: _govde?.VurguEzil(0.14f); _govde?.SurucuTepki("Dance", 0.85f); break;
                case Olay.Carpisma:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _yakalaEkran.Ucan("BİR DAHA!", e, Color.white);
                    break;
                case Olay.Kacti:
                    if (_coklu != null && _coklu.EvSahibi && a != null) _coklu.AvGittiGonder(a.Id);
                    if (e.z > 0f && e.x > 0f && e.x < Screen.width) _yakalaEkran.Ucan("KAÇTI", e, Color.white);
                    break;
                case Olay.Bitis:
                    k.Mesaj("SÜRE DOLDU", 1.5f, Ayarlar.Altin, 0.8f);
                    _efekt.Anons("sure_doldu", true);
                    break;
            }
        }

        /// <summary>Yaratık açık zemine çıkar: ekrandaysa derinliğe, değilse tur boyunca biriken oda haritasına bakılır.</summary>
        bool AvYeriAcik(Vector2 q)
        {
            var y = new Vector3(q.x, 0f, q.y); var e = kamera.WorldToViewportPoint(y);
            if (derinlik.Harita.HucreDurumu(q.x, q.y) == -1) return false;
            if (e.z > 0f && e.x > 0f && e.x < 1f && e.y > 0f && e.y < 1f) return derinlik.CanliDerinlikAcikMi(y, 0.14f);
            return derinlik.Harita.HucreDurumu(q.x, q.y) == 1;
        }

        bool _avEkranda;      // ekranda av varken bakış öne dönmez
        /// <summary>Yaratığın bakışın ortasına göre yatay açısı.</summary>
        float AvAcisi(AvGorsel g) { var f = g.Merkez - kamera.transform.position; return Mathf.DeltaAngle(kamera.transform.eulerAngles.y, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg); }

        void YakalaGuncelle(float dt)
        {
            if (_yakala.Isinma)
            {
                _yakala.Guncelle(dt, _girdi.Gaz, _girdi.Cubuk);
                if (_yakala.Bitti && (_yakalaSon += dt) > 0.2f && !_karartma.Suruyor)
                {
                    var f = _isinmaBitti; _isinmaBitti = null; if (f != null) Gec(f);
                }
                return;
            }

            _yakala.BakisYaw = kamera.transform.eulerAngles.y;
            if (_robot != null) _robot.CevreTara = _kaynak.Hiz < 0.05f && !_yakala.Kor && !_yakala.Bitti;      // dururken yanlar ve arka da taranır
            _yakala.Guncelle(dt, _girdi.Gaz, _girdi.Cubuk, _girdi.Nitro);

            // 1) Top nereye bakılıyorsa oraya gider (kullanıcı, 26 Ara). Bakışın ortasına yakın yaratık hedef olur, halkası çıkar. Görünen yaratığa dokunmak ona atar
            Av secili = null;
            bool at = _girdi.AtBasti;
            foreach (var p in _yakalaEkran.Kumanda.Dokunus)
            {
                float enU = 1f;
                foreach (var g in _av)
                {
                    if (g.Av.Durum != AvDurumu.Var || (g.Merkez - kamera.transform.position).magnitude > Ayarlar.AtisMenzil) continue;
                    var sp = kamera.WorldToScreenPoint(g.Merkez);
                    if (sp.z < 0.1f) continue;
                    float r = Ayarlar.YaratikBoyu * 0.58f / sp.z * Screen.height * 0.5f / Mathf.Tan(kamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float u = Vector2.Distance(p, sp) / Mathf.Max(r * 1.5f, Screen.height * 0.08f);
                    if (u < enU) { enU = u; secili = g.Av; }
                }
            }
            at |= secili != null;
            _avEkranda = _toplar.Count > 0;
            Av orta = null; float enAci = 999f;
            foreach (var g in _av)
            {
                if (g.Av.Durum != AvDurumu.Var) continue;
                float aci = Mathf.Abs(AvAcisi(g));
                _avEkranda |= aci < 42f;
                if ((g.Merkez - kamera.transform.position).magnitude > Ayarlar.AtisMenzil || aci > (g.Av == _kilitliAv ? Ayarlar.NisanBirak : Ayarlar.NisanAci)) continue;
                if (g.Av == _kilitliAv) aci -= 6f;      // iki yaratık yan yanayken hedef gidip gelmez
                if (aci < enAci) { enAci = aci; orta = g.Av; }
            }
            if (secili == null) secili = orta;
            if (secili != _kilitliAv && secili != null)
            { _efekt.Ses.Cal("switch14", 0.28f, 1.38f, 0.04f); Titresim.Cal(Titresim.Kilit); }
            _kilitliAv = secili;
            // Biraz erken basılan atış unutulmaz, top dolunca çıkar
            _atisTampon = at ? 0.22f : Mathf.Max(0f, _atisTampon - dt);
            if (_atisTampon > 0f && _yakala.AtisHazir && !_karartma.Suruyor) { _atisTampon = 0f; TopAt(secili); }

            if (!_yakala.Bitti || (_yakalaSon += dt) < 1.8f || _karartma.Suruyor) return;
            YakalaSonucu();
        }

        void TopAt(Av hedef)
        {
            AvGorsel hg = null;
            foreach (var g in _av) if (g.Av == hedef) hg = g;
            if (hg == null) hedef = null;
            // araba ekrandaysa topu o atar, oyuncu başka yana bakıyorsa top ekranın altından çıkar
            var k0 = kamera.transform; var bas = k0.position + k0.forward * 0.28f - k0.up * 0.16f;
            if (_govde != null) { var ge = kamera.WorldToViewportPoint(_govde.TopUc); if (ge.z > 0f && ge.x > 0.02f && ge.x < 0.98f && ge.y > -0.1f) bas = _govde.TopUc; }
            Vector3 nokta;
            if (hg != null) nokta = hg.Merkez;
            else
            {
                // hedefsiz atış: bakılan yönde 1,4 m ileriye düşer
                var ileri = kamera.transform.forward; ileri.y = 0f;
                nokta = kamera.transform.position + ileri.normalized * 1.4f; nokta.y = Top.Yaricap;
            }
            bool tutar = _yakala.At(hedef, out bool mukemmel);
            if (!tutar) { _yakalaEkran.Ucan("ERKEN ATTIN", kamera.WorldToScreenPoint(nokta + Vector3.up * 0.12f), Color.white); _efekt.Ses.Cal3B("phaseJump2", nokta, 0.38f, 1.35f); }
            var top = Top.At(varliklar, bas, tutar ? hg : null, nokta, Mathf.Lerp(0.34f, 0.72f, Mathf.InverseLerp(0.5f, Ayarlar.AtisMenzil, Vector3.Distance(bas, nokta))), mukemmel, _kisi.takili.top);
            top.Carpti = (g, m) =>
            {
                _efekt.Ses.Cal3B("top_vur", g.Merkez, m ? 0.95f : 0.8f, m ? 1.08f : 1f, 0.05f);
                _efekt.Parca.Sac(Parcaciklar.YildizBicim, m ? 12 : 7, g.Merkez, Vector3.up * 0.25f, 0.55f, m ? Ayarlar.Altin : TopTuru.Bul(_kisi.takili.top).Iz, 0.026f, 0.35f, 0.8f);
                if (_coklu != null && _coklu.Misafir) _coklu.AvVurGonder(g.Av.Id, m);
                else _yakala?.Isabet(g.Av, m);
            };
            top.Sekti = (yer, guc) =>
            {
                _efekt.Ses.Cal3B("top_sek", yer, 0.25f + 0.45f * guc, 1f, 0.07f);
                if (guc > 0.35f) _efekt.Parca.Sac(Parcaciklar.Daire, 4, yer + Vector3.down * 0.03f, Vector3.up * 0.06f, 0.16f, new Color(1f, 1f, 1f, 0.5f), 0.022f, 0.28f, 0f);
            };
            _toplar.Add(top);
        }

        void YakalaCiz(float dt)
        {
            if (_yakala == null) return;
            AvGorsel kilitliGorsel = null;
            for (int i = _av.Count - 1; i >= 0; i--)
            {
                var g = _av[i];
                if (g.Av.Durum == AvDurumu.Bitti) { Destroy(g.gameObject); _av.RemoveAt(i); continue; }
                g.Guncelle(kamera, g.Av == _kilitliAv && !_yakala.Bitti, dt);
                if (g.Av == _kilitliAv && g.Av.Durum == AvDurumu.Var) kilitliGorsel = g;
            }
            for (int i = _toplar.Count - 1; i >= 0; i--)
                if (!_toplar[i].Guncelle(_av, dt)) { Destroy(_toplar[i].gameObject); _toplar.RemoveAt(i); }
            if ((_pariltiAra -= dt) <= 0f)
            {
                _pariltiAra = 0.13f;
                float ang = UnityEngine.Random.Range(0f, 6.283f), dist = UnityEngine.Random.Range(0.75f, 2.35f);
                Vector3 py = new Vector3(_goz.Konum.x + Mathf.Sin(ang) * dist, UnityEngine.Random.Range(0.16f, 0.85f), _goz.Konum.y + Mathf.Cos(ang) * dist);
                Color pRenk = UnityEngine.Random.value < 0.33f ? Ayarlar.Altin : UnityEngine.Random.value < 0.5f ? Ayarlar.Nitro : Ayarlar.Renk(0xC69CFF);
                _efekt.Parca.Sac(Parcaciklar.Daire, 1, py, Vector3.up * 0.07f + UnityEngine.Random.insideUnitSphere * 0.04f, 0.04f, pRenk, 0.022f, 1.8f, 0f);
            }
            _govde.Guncelle(_girdi.Gaz ? _girdi.Cubuk : 0f, 0f, _kaynak.Hiz, _yakala.NitroAcik, 0f, dt, 0f, _yakala.AtisDoluluk);
            _efekt.Ses.Motor(_yakala.Basladi && !_yakala.Bitti && !_oyunAyar, Mathf.Clamp01(_kaynak.Hiz / Ayarlar.HizNormal), _yakala.NitroAcik, 0f);
            if (_yakala.Isinma) _yakalaEkran.Kumanda.BakisGoster(_bakis.EkYaw);
            else _yakalaEkran.Pusula(_av, AvAcisi, _yakala.Basladi && !_yakala.Bitti && _yakala.Duraklama == null, dt);
            _yakalaEkran.Guncelle(_yakala, _girdi, kamera, kilitliGorsel, dt);
            if (_coklu != null && _coklu.Aktif && !_yakala.Isinma) CokluGezginCiz(dt);
        }

        void YakalaSonucu()
        {
            Ac(Ekran.Sonuc);
            _kisi.para += _yakala.Para; _kisi.yaris++;
            foreach (var t in _yakala.Yakalananlar) if (!_kisi.yakalanan.Contains(t.Model)) _kisi.yakalanan.Add(t.Model);
            bool coklu = _coklu != null && _coklu.Aktif;
            int sen;
            List<YakalaSkoru> skorlar;
            if (coklu)
            {
                _coklu.SkorGonder(_yakala.Para, _yakala.Yakalananlar.Count, true);
                skorlar = CokluSafariSkorlari(_yakala.Para, _yakala.Yakalananlar.Count, out sen);
            }
            else
            {
                sen = _kayit.YakalaEkle(_kisi.ad, _yakala.Para, _yakala.Yakalananlar.Count);
                skorlar = _kayit.YakalaSkorlari(20);
            }
            _kayit.KisileriYaz();
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikSes);
            var l = new List<AvTuru>(_yakala.Yakalananlar); int para = _yakala.Para;
            DunyaTemizle();
            Action devam = coklu
                ? (Action)(() => { if (_coklu.EvSahibi) _coklu.OdayaDon(); else Gec(OdaGoster); })
                : () => Gec(() => OdulGoster(YakalaBaslat));
            _ekranlar.YakalaSonuc(l, para, skorlar, sen, _ => _efekt.Ver(Olay.Altin, Vector3.down * 5f), devam);
        }
    }
}
