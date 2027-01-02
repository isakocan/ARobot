using UnityEngine;
using UnityEngine.InputSystem;

namespace HizliOyun
{
    /// <summary>Oyuncunun seçtiği iki sürüş ayarı: telefonu direksiyon gibi çevirmek ve direksiyon başından bakmak.</summary>
    public sealed partial class Uygulama
    {
        const float EgimBos = 2f, EgimTam = 16f;
        float _duz; bool _duzVar, _yonKilit;

        void YonKilidiAc()
        {
            if (!_yonKilit) return;
            _yonKilit = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        /// <summary>Telefon direksiyon gibi çevrilince çubuğun yerini alır. Yarışta açı doğrudan şerittir: telefon düzse araba ortadadır.</summary>
        void EgimleSur(Kumanda k, float dt)
        {
            var g = GravitySensor.current; bool acik = Ayarlar.Jiro == Ayarlar.JiroModu.Direksiyon && g != null && g.enabled && _ekran != Ekran.Ayar && !(_yakala != null && _yakala.Yanas == null && !_yakala.Kor);
            k?.EgimGoster(acik); if (!acik || !OyunEkrani) { _duzVar = false; YonKilidiAc(); return; }
            if (!_yonKilit) { _yonKilit = true; Screen.orientation = Screen.orientation == ScreenOrientation.LandscapeRight ? ScreenOrientation.LandscapeRight : ScreenOrientation.LandscapeLeft; }
            var y = g.gravity.ReadValue(); if (y.sqrMagnitude < 0.2f) return;
            EgimUygula(Mathf.Asin(Mathf.Clamp(y.normalized.x, -1f, 1f)) * Mathf.Rad2Deg * (Ayarlar.JiroTers ? 1f : -1f), dt);
        }

        /// <param name="aci">telefonun yana yatışı, derece, sağ artı</param>
        void EgimUygula(float aci, float dt)
        {
            // düz duruş: oyun başlamadan ve GAZ bırakılınca elin o anki tutuşu ortadır
            bool bekliyor = !_girdi.Gaz || _oyun != null && _oyun.Durum != YarisDurumu.Yaris && _oyun.Yanas == null;
            if (!_duzVar) { _duz = Mathf.Clamp(aci, -15f, 15f); _duzVar = true; } else if (bekliyor) _duz = Mathf.Lerp(_duz, Mathf.Clamp(aci, -15f, 15f), 1f - Mathf.Exp(-dt / 0.5f));
            float f = aci - _duz, u = Mathf.Sign(f) * Mathf.Clamp01((Mathf.Abs(f) - EgimBos) / (EgimTam / Ayarlar.JiroCarpan - EgimBos));
            if (Mathf.Abs(_girdi.Cubuk) > 0.05f) return;      // gamepad ya da klavye kullanılıyorsa o geçer
            _girdi.Cubuk = _oyun != null && _oyun.Yanas == null && !_oyun.Kor ? Mathf.Clamp((u * Ayarlar.SeritEnCok - _oyun.Yan.D) / 0.06f, -1f, 1f) : u;
        }

        Kokpit _kokpit; Govde _kokpitGovde;

        void KokpitSil() { if (_kokpit == null) return; _kokpit.Sil(); _kokpit = null; if (_kokpitGovde != null) _kokpitGovde.Gizle(false); }

        /// <summary>Arabalar çizildikten sonra, her kare. Ayar oyunun ortasında değişse de hemen uyar.</summary>
        void KokpitCiz(float dt)
        {
            bool ac = Ayarlar.Direksiyonda && _govde != null && _gezegen == null && (_ekran == Ekran.Yaris && _oyun != null || _ekran == Ekran.Serbest && _serbest != null);
            if (!ac || _kokpitGovde != _govde) KokpitSil(); if (!ac) return;
            if (_kokpit == null)
            {
                _kokpit = new Kokpit(varliklar, kamera, _kisi.takili.araba); _kokpitGovde = _govde; _govde.Gizle(true);
            }
            if (_oyun != null) { float s = _oyun.Oyuncu.S; _kokpit.Guncelle(_goz.Yaw, _oyun.Cubuk, _oyun.Yanas != null ? 0f : Mathf.DeltaAngle(_pist.YawS(s - 0.30f), _pist.YawS(s + 0.05f)), _oyun.UcusT, dt, _oyun.Yan.D - _oyun.Oto.Yan); }
            else _kokpit.Guncelle(_goz.Yaw, _girdi.Cubuk, 0f, -1f, dt);
        }
    }
}
