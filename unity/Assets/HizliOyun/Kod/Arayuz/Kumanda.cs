using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Bütün oyun ekranlarının ortak parçası: çubuk, GAZ, NİTRO, ortadaki kısa yazı ve duraklama. Klavye, kol ve dokunmayı birlikte okur.</summary>
    public sealed class Kumanda : MonoBehaviour
    {
        static readonly Vector2 SolAlt = Vector2.zero, SagAlt = new Vector2(1, 0), Orta = Parca.Orta;
        const float TopYol = 104f;

        Varliklar _v;
        RectTransform _top, _gaz, _nitro;
        Text _mesaj, _duraklama, _ipGaz, _ipCubuk;
        Image _doluluk, _perde;
        float _mesajYas = 99f, _mesajOmur = 1f, _mesajBoy = 1f, _cubukBas;
        int _cubukParmak = -1, _gazParmak = -1;
        bool _gazOgrendi;
        readonly HashSet<int> _eski = new HashSet<int>(), _simdi = new HashSet<int>();

        public Canvas Tuval { get; private set; }
        public RectTransform Kok { get; private set; }
        public RectTransform Oyun { get; private set; }
        /// <summary>Bu karede düğmelerin dışına yeni dokunan parmaklar (ekran noktası).</summary>
        public readonly List<Vector2> Dokunus = new List<Vector2>();

        public static Kumanda Kur(Varliklar v, bool cubuk, bool nitro, bool gazSolda)
        {
            var kok = Parca.Ekran("OyunEkrani", 1, out var tuval);
            var k = tuval.gameObject.AddComponent<Kumanda>();
            k.Tuval = tuval; k.Kok = kok; k._v = v;
            k.Yap(cubuk, nitro, gazSolda);
            return k;
        }

        public void Sil() { gameObject.SetActive(false); Destroy(gameObject); }

        void Yap(bool cubukVar, bool nitroVar, bool gazSolda)
        {
            Font b = _v.buyukYazi, k = _v.kucukYazi;
            Oyun = Parca.Bos(Kok, "Oyun", Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(Oyun);
            if (cubukVar)
            {
                var cubuk = Parca.Resim(Oyun, Parca.Hap, new Color(0, 0, 0, 0.42f), SolAlt, new Vector2(44, 38), new Vector2(330, 120)).transform;
                foreach (int y in new[] { -1, 1 })
                    Parca.Yazi(cubuk, b, 44, y < 0 ? "<" : ">", TextAnchor.MiddleCenter, Orta, new Vector2(y * 128, 2), new Vector2(40, 60), 0).color = new Color(1, 1, 1, 0.45f);
                _top = Parca.Resim(cubuk, Parca.Daire, Color.white, Orta, Vector2.zero, new Vector2(98, 98)).rectTransform;
                _ipCubuk = Parca.Yazi(Oyun, k, 26, "SAĞA SOLA KAYDIR", TextAnchor.MiddleCenter, SolAlt, new Vector2(29, 166), new Vector2(360, 40), 3);
                _ipCubuk.enabled = false;
            }
            _gaz = Yuvarlak(178, gazSolda, 44, Ayarlar.AnaDugme);
            Parca.Resim(_gaz, Parca.Halka, new Color(1, 1, 1, 0.33f), Orta, Vector2.zero, new Vector2(178, 178));
            Parca.Yazi(_gaz, b, 36, "GAZ", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(178, 60), 3);
            if (nitroVar)
            {
                _nitro = Yuvarlak(124, false, 252, new Color(0, 0, 0, 0.5f));
                _doluluk = Parca.Resim(_nitro, Parca.Daire, Ayarlar.Nitro, Orta, Vector2.zero, new Vector2(124, 124));
                _doluluk.type = Image.Type.Filled; _doluluk.fillMethod = Image.FillMethod.Radial360; _doluluk.fillOrigin = (int)Image.Origin360.Top; _doluluk.fillClockwise = true;
                Parca.Resim(_nitro, Parca.Daire, Ayarlar.Renk(0x0B0F1C), Orta, Vector2.zero, new Vector2(98, 98));
                Parca.Yazi(_nitro, b, 23, "NİTRO", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(120, 40), 0);
            }
            _ipGaz = Parca.Yazi(Oyun, k, 26, "BASILI TUT", TextAnchor.MiddleCenter, gazSolda ? SolAlt : SagAlt, new Vector2(gazSolda ? 13 : -13, 226), new Vector2(240, 40), 3);

            _mesaj = Parca.Yazi(Kok, b, 110, "", TextAnchor.MiddleCenter, Orta, new Vector2(0, 150), new Vector2(900, 160), 7);
            _perde = Parca.Resim(Tuval.transform, null, new Color(0, 0, 0, 0.4f), Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_perde.rectTransform);
            var dh = Parca.Resim(_perde.transform, Parca.Hap, new Color(0, 0, 0, 0.75f), Orta, Vector2.zero, new Vector2(620, 84));
            _duraklama = Parca.Yazi(dh.transform, k, 36, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(620, 84), 0);
            _perde.gameObject.SetActive(false);
        }

        RectTransform Yuvarlak(float boy, bool sol, float kenar, Color renk)
        {
            var k = Parca.Bos(Oyun, "Yuvarlak", sol ? SolAlt : SagAlt, Vector2.zero, Vector2.one * boy);
            k.pivot = Orta; k.anchoredPosition = new Vector2(sol ? kenar : -kenar, 38f) + new Vector2(sol ? boy : -boy, boy) * 0.5f;
            Parca.Resim(k, Parca.Daire, new Color(0, 0, 0, 0.3f), Orta, new Vector2(0, -9), Vector2.one * boy);
            Parca.Resim(k, Parca.Daire, renk, Orta, Vector2.zero, Vector2.one * boy);
            return k;
        }

        public Girdi Oku()
        {
            Dokunus.Clear(); _simdi.Clear();
            var g = new Girdi();
            var k = Keyboard.current;
            if (k != null)
            {
                g.Gaz = k.wKey.isPressed || k.upArrowKey.isPressed;
                g.Nitro = k.spaceKey.isPressed || k.leftShiftKey.isPressed;
                g.Cubuk = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            }
            var p = Gamepad.current;
            if (p != null)
            {
                g.Gaz |= p.rightTrigger.ReadValue() > 0.3f;
                g.Nitro |= p.buttonSouth.isPressed;
                if (Mathf.Abs(p.leftStick.x.ReadValue()) > 0.12f) g.Cubuk = p.leftStick.x.ReadValue();
            }
            bool cubuk = false, gaz = false;
            void Parmak(int id, Vector2 yer)
            {
                _simdi.Add(id);
                if (id != _cubukParmak && id != _gazParmak)
                {
                    if (_eski.Contains(id) && _top == null) return;
                    // GAZ ve NİTRO önce. Sonra sol alt bölge çubuk: parmak nereye değerse orası orta olur
                    if (_gazParmak == -1 && ((_nitro != null && Icinde(_nitro, yer, 1.1f)) || Icinde(_gaz, yer, 1.25f))) _gazParmak = id;
                    else if (_top != null && _cubukParmak == -1 && yer.x < Screen.width * 0.45f && yer.y < Screen.height * 0.6f) { _cubukParmak = id; _cubukBas = yer.x; }
                    else { if (!_eski.Contains(id)) Dokunus.Add(yer); return; }
                }
                if (id == _cubukParmak) { cubuk = true; g.Cubuk = Mathf.Clamp((yer.x - _cubukBas) / (90f * Tuval.scaleFactor), -1f, 1f); }
                else { gaz = true; g.Gaz = true; g.Nitro |= _nitro != null && Icinde(_nitro, yer, 1.15f); }       // NİTRO'ya basan ya da kayan parmak GAZ'ı da basılı tutar
            }
            var d = Touchscreen.current;
            if (d != null) foreach (var t in d.touches) if (t.press.isPressed) Parmak(t.touchId.ReadValue(), t.position.ReadValue());
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) Parmak(-7, m.position.ReadValue());
            if (!cubuk) _cubukParmak = -1;
            if (!gaz) _gazParmak = -1;
            _eski.Clear(); _eski.UnionWith(_simdi);
            return g;
        }

        bool Icinde(RectTransform r, Vector2 ekran, float pay) => Vector2.Distance(ekran, r.position) < r.rect.width * 0.5f * pay * Tuval.scaleFactor;

        public void Mesaj(string yazi, float omur, Color renk, float boy = 1f) { _mesajBoy = boy; _mesaj.text = yazi; _mesaj.color = renk; _mesajYas = 0f; _mesajOmur = omur; }

        public void OyunGoster(bool goster) => Oyun.gameObject.SetActive(goster);

        /// <summary>Aynı kişi ikinci kez oynarsa ipucu çıkmaz.</summary>
        public bool Ogrendi { get => _gazOgrendi; set => _gazOgrendi = value; }
        public bool CubukIpucu { set { if (_ipCubuk != null) _ipCubuk.enabled = value; } }

        /// <param name="ogrenir">GAZ'a basınca robot gerçekten yürüyor mu: ancak o zaman ipucu biter</param>
        public void Guncelle(Girdi g, float depo, string duraklama, bool ogrenir, float dt)
        {
            _gazOgrendi |= g.Gaz && ogrenir;
            _ipGaz.enabled = !_gazOgrendi && !g.Gaz;
            if (_ipGaz.enabled) _gaz.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.time * 4f));
            else Bas(_gaz, g.Gaz, dt);
            if (_nitro != null)
            {
                _doluluk.fillAmount = depo;
                _doluluk.color = depo >= Ayarlar.NitroEnAz ? Ayarlar.Nitro : Color.Lerp(Ayarlar.Nitro, Color.gray, 0.65f);
                Bas(_nitro, g.Nitro, dt);
            }
            if (_top != null) _top.anchoredPosition = new Vector2(Mathf.Lerp(_top.anchoredPosition.x, g.Cubuk * TopYol, 1f - Mathf.Exp(-dt / 0.03f)), 0f);

            _mesajYas += dt;
            float u = _mesajYas / _mesajOmur;
            _mesaj.enabled = u < 1f;
            if (u < 1f)
            {
                _mesaj.transform.localScale = Vector3.one * (_mesajBoy * (1f + 0.7f * Mathf.Exp(-_mesajYas * 14f)));
                var c = _mesaj.color; c.a = Mathf.Clamp01((1f - u) * 4f); _mesaj.color = c;
            }
            bool dur = duraklama != null;
            if (_perde.gameObject.activeSelf != dur) _perde.gameObject.SetActive(dur);
            if (dur) Parca.Yaz(_duraklama, duraklama);
        }

        static void Bas(RectTransform r, bool basili, float dt) => r.localScale = Vector3.one * Mathf.Lerp(r.localScale.x, basili ? 0.93f : 1f, 1f - Mathf.Exp(-dt / 0.04f));
    }
}
