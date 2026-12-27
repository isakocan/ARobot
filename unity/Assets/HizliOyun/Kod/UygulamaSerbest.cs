using UnityEngine;

namespace HizliOyun
{
    /// <summary>Serbest sürüş: pist gerekmez, robot odada istenen yere sürülür, geçtiği yer parka döner (kullanıcı, 27 Ara).</summary>
    public sealed partial class Uygulama
    {
        SerbestOyun _serbest;
        SerbestEkrani _serbestEkran;
        Park _park;
        HavaiFisek _fisek;
        int _serbestPara, _serbestTema; float _serbestBitis; bool _serbestSurdu;

        void SerbestTemizle()
        {
            if (_serbest != null && _serbestPara > 0 && _kisi != null) { _kisi.para += _serbestPara; _kayit.KisileriYaz(); }      // hangi yoldan çıkılırsa çıkılsın para kalır
            _serbestPara = 0; _serbest = null;
            if (_serbestEkran != null) { _serbestEkran.Kumanda.Sil(); _serbestEkran = null; }
            if (_park != null) { Destroy(_park.gameObject); _park = null; }
            _fisek?.Sil();
        }

        void SerbestBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            if (_nesneler != null) _nesneler.gameObject.SetActive(false);
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(false);
            Ac(Ekran.Serbest);
            Ayarlar.ArkaAyarla(false);
            _bakis.Sifirla();
            _serbest = new SerbestOyun(_kaynak, _donus) { Zemin = SerbestZemin };
            _serbest.NitroBasladi += () => { _efekt.Ver(Olay.Nitro); _govde?.VurguEzil(0.14f); _govde?.SurucuTepki("Dance", 0.85f); };
            _serbestTema = _coklu != null && _coklu.Aktif ? _coklu.Tema : _serbestTema;
            bool temaSec = _coklu == null || !_coklu.Aktif || _coklu.EvSahibi;
            _serbestEkran = SerbestEkrani.Kur(varliklar, SerbestBitir, temaSec ? () => SerbestTemaDegis((_serbestTema + 1) % 5) : (System.Action)null, _serbestTema);
            _serbestEkran.Kumanda.MerkezleBas = () => _bakis.Merkezle();
            _serbestEkran.Kumanda.AyarKur(-30f, OyunAyarIste);
            _govde = Govde.Kur(varliklar, kamera, _kisi.takili);
            _efekt.Korna = _kisi.takili.korna;
            _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes);
            _serbestPara = 0; _serbestBitis = 0f; _serbestSurdu = false; _kor = false;
            if (_coklu != null && _coklu.Aktif) CokluGezginKur(_serbestEkran.Kumanda.Tuval);
        }

        /// <summary>1 açık, -1 dolu, 0 bilinmiyor.</summary>
        int SerbestZemin(Vector2 q)
        {
            if (_sanal != null) { var o = _sanal.Oda; return !o.HasValue || q.x > o.Value.xMin + 0.12f && q.x < o.Value.xMax - 0.12f && q.y > o.Value.yMin + 0.12f && q.y < o.Value.yMax - 0.12f ? 1 : -1; }
            return derinlik.Harita.HucreDurumu(q.x, q.y);
        }

        void SerbestTemaDegis(int tema)
        {
            _serbestTema = ((tema % 5) + 5) % 5;
            _park?.TemaAyarla(_serbestTema, _robot == null ? kamera : null);
            _serbestEkran?.TemaGoster(_serbestTema);
            if (_coklu != null && _coklu.EvSahibi) _coklu.TemaSec(_serbestTema);
        }

        void ParkKur()
        {
            _park = Park.Kur(varliklar, _efekt, kamera, _govde, _goz.Konum, SerbestZemin, _robot != null ? q => derinlik.Harita.KesinEngel(q.x, q.y) : (System.Func<Vector2, bool>)null, _kisi.takili.surucu, _kisi.takili.top);
            _park.Isaretler = () => _kaynak.Isaretler;
            _park.AgMisafir = _coklu != null && _coklu.Misafir;
            _park.TemaAyarla(_serbestTema, _robot == null ? kamera : null);
            _park.OyuncakCikti += (id, tur, yer, yaw) => { if (_coklu != null && _coklu.EvSahibi) _coklu.OyuncakGonder(id, tur, yer, yaw); };
            _park.ParkOlayi += (id, tur, x, z, vx, vz) => { if (_coklu != null && _coklu.Aktif) _coklu.ParkOlayGonder(id, tur, x, z, vx, vz); };
            _park.TopHareket += (id, yer, hiz, y, yh, gol) => { if (_coklu != null && _coklu.Aktif) _coklu.TopDurumGonder(id, yer.x, yer.y, hiz.x, hiz.y, y, yh, gol); };
            _park.Kazandi = (para, yer, yazi, fisek) =>
            {
                if (_serbest == null || _serbest.Bitti) return;
                _serbestPara += para; _serbest.Doldur(0.10f);
                if (yazi != null) _serbestEkran.Ucan("+" + para, kamera.WorldToScreenPoint(yer), Ayarlar.Altin);
                if (string.IsNullOrEmpty(yazi)) return;
                _serbestEkran.Kumanda.Mesaj(yazi, 1.1f, Ayarlar.Altin, 0.72f); _govde?.SurucuTepki("Dance", 1f);
                _efekt.Ses.Cal("powerUp7", 0.5f, 1.05f, 0.04f); Titresim.Cal(Titresim.Yakalandi);
                if (fisek > 0) _fisek.At(fisek);
            };
            _park.DostKatildi = n =>
            {
                _serbestEkran.DostGeldi(n); _govde?.SurucuTepki("Jump", 0.7f);
                if (n < Park.SuruTam) { _serbestEkran.Kumanda.Mesaj("ARKADAŞIN OLDU!", 1f, Color.white, 0.55f); return; }
                _serbestPara += 200; _serbestEkran.Kumanda.Mesaj("SÜRÜ TAMAM! +200", 2f, Ayarlar.Altin, 0.72f);
                _efekt.Ses.Cal("zafer_fanfar", 0.8f); _efekt.Ses.Cal("seyirci_cosku", 0.45f); Titresim.Cal(Titresim.Bitis); _fisek.At(9, 0.28f);
            };
        }

        void SerbestBitir()
        {
            if (_serbest == null || _serbest.Bitti) return;
            _serbest.Bitti = true; _kaynak.Durdur(); _serbestEkran.Finalde(); _serbestEkran.Kumanda.OyunGoster(false);
            _serbestEkran.Kumanda.Mesaj("+" + _serbestPara + " PARA", 3f, Ayarlar.Altin); _park?.HepsiSevin(4f);
            _efekt.Ses.Cal("jingles_PIZZA07", 0.8f); Titresim.Cal(Titresim.Bitis); _bakis.Merkezle(); _fisek.At(7, 0.24f);
        }

        void SerbestGuncelle(float dt)
        {
            _serbest.Guncelle(dt, _girdi);
            _serbestSurdu |= _serbest.Suruyor && _kaynak.Hiz > 0.05f;
            if (_serbest.Bitti && (_serbestBitis += dt) > 2.8f && !_karartma.Suruyor)
            {
                if (_coklu != null && _coklu.Aktif) { if (_coklu.EvSahibi) _coklu.OdayaDon(); else Gec(OdaGoster); }
                else Gec(AnaGoster);
                return;
            }
            if (_park == null || _serbest.Bitti || _serbest.Kor) return;
            foreach (var p in _serbestEkran.Kumanda.Dokunus)
            {
                var r = kamera.ScreenPointToRay(p);
                if (r.direction.y < -0.02f && _park.Dokun(r.origin - r.direction * (r.origin.y / r.direction.y))) _serbestEkran.IpucuBitti();
            }
            if (_girdi.KornaBasti) _park.HepsiSevin(1.2f);
        }

        void SerbestCiz(float dt)
        {
            if (_serbest == null || _govde == null) return;
            if (_park == null && _kaynak.KonumVar && _pozVar && !_serbest.Kor) ParkKur();
            if (_park != null)
            {
                bool acik = !_serbest.Kor;
                if (_park.gameObject.activeSelf != acik) _park.gameObject.SetActive(acik);
                if (acik)
                {
                    var g = _govde.transform; float a = _goz.Yaw * Mathf.Deg2Rad;
                    _park.Guncelle(new ParkDurum { Araba = new Vector2(g.position.x, g.position.z), Robot = _goz.Konum, On = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), Yaw = _goz.Yaw, Hiz = _kaynak.Hiz, Kamera = kamera.transform.position }, dt);
                }
            }
            float cubuk = _serbest.Suruyor ? _girdi.Cubuk : 0f;
            _govde.Guncelle(cubuk, cubuk * Ayarlar.GovdeCubukBurun, _kaynak.Hiz, _serbest.NitroAcik, 0f, dt);
            _efekt.Ses.Motor(!_oyunAyar && !_serbest.Bitti, Mathf.Clamp01(_kaynak.Hiz / Ayarlar.HizNormal), _serbest.NitroAcik, 0f);
            _tozAra -= dt;
            if (_tozAra <= 0f && _kaynak.Hiz > 0.08f && _govde.Ucus <= 0.01f && !_serbest.Kor)
            {
                _tozAra = _serbest.NitroAcik ? 0.022f : 0.045f; var t = _govde.transform;
                foreach (int yan in new[] { -1, 1 }) { var teker = t.position - t.forward * 0.09f + t.right * (yan * 0.06f); teker.y = 0.015f; _efekt.Iz(teker, t.right * yan, _kisi.takili.iz, _serbest.NitroAcik, 1f); }
            }
            _serbestEkran.Guncelle(_serbest, _girdi, _serbestPara, _serbestSurdu, dt);
            _serbestEkran.Kumanda.BakisGoster(_bakis.EkYaw);
            if (_coklu != null && _coklu.Aktif) CokluGezginCiz(dt);
        }
    }
}
