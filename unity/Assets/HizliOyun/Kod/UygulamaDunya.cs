using System;
using ARaki.AR;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Yarışın ve safarinin dünyası: çayır, viraj tabelaları, rampa, son turun dünyası ve küçük gezegen bitişi buradan kurulur ve her kare buradan çizilir.</summary>
    public sealed partial class Uygulama
    {
        OdaIsigi _odaIsik; Tabela _tabela; Transform _dunyaKok; Cayir _cayir; RampaGorsel _rampa; SonDunya _son; DunyaYildizi _yildiz; Gezegen _gezegen; int _safariTema;

        void DunyaHazirla() { DunyaOrtak.Kur(varliklar); SonDunya.Sifirla(); _odaIsik = new OdaIsigi(varliklar); _tabela = new Tabela(varliklar); }

        static Vector2 Duzlem(Vector3 p) => new Vector2(p.x, p.z);
        bool DunyaGecti(Vector2 q) => _son != null && _son.Gecti(q);
        /// <summary>Son turun dünyası her yarışta değişir. İlk yarış hep gece şehridir.</summary>
        DunyaTuru SiradakiDunya => CokluYarista ? _cokluDunya : Enum.TryParse(Ayar.Ortam("DENEME_DUNYA"), true, out DunyaTuru d) ? d : (DunyaTuru)(_kisi.yaris % 4);

        /// <summary>Yarış ya da safari kurulunca. Çayır BAŞLA ile yayılır.</summary>
        void DunyaKur()
        {
            DunyaSil(); _dunyaKok = new GameObject("Dunya").transform;
            _cayir = new Cayir(varliklar, _pist, _dunyaKok, _robot != null ? q => derinlik.Harita.KesinEngel(q.x, q.y) : (Func<Vector2, bool>)(q => SerbestZemin(q) < 0), SerbestZemin, _gorunur != null ? _gorunur.Deger : (Func<float, float>)null);
            if (_oyun == null)
            {
                if (_yakala != null && !_yakala.Isinma && _safariTema > 0)
                    _son = new SonDunya(varliklar, (DunyaTuru)(_safariTema - 1), _pist, _cayir, _pistAgi, () => _kaynak.Isaretler, _dunyaKok);
                return;
            }
            if (_oyun.Rampa >= 0f) _rampa = new RampaGorsel(varliklar, _oyun, _pist, _dunyaKok);
            _son = new SonDunya(varliklar, SiradakiDunya, _pist, _cayir, _pistAgi, () => _kaynak.Isaretler, _dunyaKok); _yildiz = new DunyaYildizi(varliklar, _son, _oyun, _pist, _cayir, _efekt, () => _kaynak.Isaretler, _dunyaKok);
        }

        void DunyaSil()
        {
            _gezegen?.Sil(); _gezegen = null; _tabela?.SonDunya(Color.white, Color.white, null);
            _yildiz?.Sil(); _son?.Sil(); _rampa?.Sil(); _cayir?.Sil(); _yildiz = null; _son = null; _rampa = null; _cayir = null;
            if (_dunyaKok != null) Destroy(_dunyaKok.gameObject); _dunyaKok = null;
        }

        /// <summary>Son tura girildi: kapıdan geçilen yerden yeni dünya yayılır.</summary>
        void DunyaDegis()
        {
            if (_son == null || _son.Yas >= 0f) return;
            var g = _govde.transform.position; _son.Basla(Duzlem(g)); _tabela.SonDunya(_son.Renk1, _son.Renk2, _son.Gecti); _rampa?.Renk(_son.Renk1);
            if (_son.Tur == DunyaTuru.Sehir) { if (_kokpit == null) _govde.AynaAc(); if (_araba != null) foreach (var a in _araba) a.AynaAc(); }      // safaride rakip araba yok
            _efekt.Ses.Cal("phaseJump3", 0.60f, 0.62f); _efekt.Ses.Cal("powerUp12", 0.50f, 0.80f); Titresim.Cal(Titresim.Bitis);
            _efekt.Parca.Sac(Parcaciklar.Daire, 30, g + Vector3.up * 0.05f, Vector3.up * 0.25f, 1.7f, _son.Renk2, 0.018f, 0.8f, 0.4f); _efekt.Parca.Sac(Parcaciklar.YildizBicim, 16, g + Vector3.up * 0.06f, Vector3.up * 0.35f, 1.7f, _son.Renk1, 0.022f, 0.9f, 0.4f);
        }

        /// <summary>Arabalar çizilmeden önce, her kare.</summary>
        void DunyaCiz(float dt)
        {
            DunyaOrtak.Guncelle(); _odaIsik.Guncelle(_robot, kure, _goz.Konum);
            _tabela.Goster(!_kor); _tabela.Guncelle(_kaynak.Isaretler, _serbest == null && _kesif == null ? _pist : null, dt);
            if (_pistAgi != null) _pistAgi.KemerYakin(kamera.transform.position, _oyun != null && _oyun.Oyuncu.S < 1.2f ? 0.74f : 0.42f);
            if (_dunyaKok == null || _govde == null) return;
            if (_dunyaKok.gameObject.activeSelf == _kor) _dunyaKok.gameObject.SetActive(!_kor);      // yeri bilinmeyen pist gizliyken dünyası da gizli
            _cayir.Guncelle(kamera.transform, Duzlem(_govde.transform.position), _goz.Konum, DunyaGecti, dt);
            _rampa?.Guncelle(_govde, _araba, kamera, _gorunur != null ? _gorunur.Deger : (Func<float, float>)null, _efekt, dt);
            if (_son == null) return;
            _son.Guncelle(_oyun != null ? _oyun.Oyuncu.S : 99f, _oyun != null ? (_oyun.TurSayisi - 1) * _pist.Boy : 0f, kamera.transform.position, _efekt, dt);
            if (_oyun != null && _son.Yas >= 0f) _yildiz?.Guncelle(kamera, dt);
        }

        /// <summary>Yarış bitti: arabalar durulunca oda küçük gezegene döner, sonra sonuç listesi gelir. Canlı 360 görüntü yoksa (sanal oda) doğrudan liste.</summary>
        void BitisGuncelle(float dt)
        {
            _bitisYas += dt;
            if (_gezegen == null && _bitisYas > 1.3f && _odaIsik.Canli && !_kor && !_oyunAyar)
            {
                KokpitSil(); _hud.Kumanda.OyunGoster(false); _efekt.Ses.Cal("spaceTrash1", 0.35f, 0.70f); Titresim.Cal(Titresim.Bitis);
                _gezegen = new Gezegen(varliklar, kamera, arkaPlan, _govde.transform.position, _hud.Kumanda.Tuval.transform, _oyun.Sira + ".", _kisi.ad, Hud.Sure(_oyun.Oyuncu.BitisSuresi));
            }
            if (_gezegen != null ? _gezegen.Yas > Gezegen.Sure : _bitisYas > 1.8f) { SonucGoster(); _gezegen?.Liste(); }
        }
    }
}
