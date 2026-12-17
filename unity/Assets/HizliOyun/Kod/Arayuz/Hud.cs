using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Yarış ekranı: sıra, tur, süre, fark, altın, harita, çubuk, GAZ, NİTRO ve ortadaki kısa yazılar. Dokunmayı da okur.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Vector2 SolUst = new Vector2(0, 1), SagUst = Vector2.one, OrtaUst = new Vector2(0.5f, 1), SolAlt = Vector2.zero, SagAlt = new Vector2(1, 0), Orta = Parca.Orta;
        public static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        const float TopYol = 104f;

        Varliklar _v;
        Camera _kam;
        Canvas _tuval;
        RectTransform _kok, _top, _gaz, _nitro, _oyun;
        Text _sira, _siraSon, _tur, _sure, _fark, _altin, _mesaj, _duraklama;
        Image _doluluk, _cizgi, _perde, _altinSimge;
        GameObject _farkHap;
        RectTransform[] _nokta;
        (RectTransform kok, Text yazi)[] _etiket;
        Material _cizgiMat;
        Pist _pist;
        Vector2 _harOrta;
        float _harOlcek, _mesajYas = 99f, _mesajOmur = 1f, _farkSaat, _altinZipla, _cizgiGuc, _siraZipla, _cubukBas, _mesajBoy = 1f;
        Text _ipGaz, _ipCubuk;
        bool _gazOgrendi, _cubukOgrendi;
        int _cubukParmak = -1, _gazParmak = -1, _eskiSira;

        public static Hud Kur(Varliklar v, Camera kam, Pist pist, int rakip)
        {
            var h = new GameObject("Hud").AddComponent<Hud>();
            h._v = v; h._kam = kam; h._pist = pist;
            h._kok = Parca.Ekran("YarisEkrani", 1, out h._tuval);
            h.Yap(rakip);
            return h;
        }

        void Yap(int rakip)
        {
            Font b = _v.buyukYazi, k = _v.kucukYazi;
            _cizgiMat = new Material(_v.cizgi);
            _cizgi = Parca.Resim(_tuval.transform, null, Color.white, Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_cizgi.rectTransform);
            _cizgi.material = _cizgiMat; _cizgi.transform.SetAsFirstSibling();
            _oyun = Parca.Bos(_kok, "Oyun", Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_oyun);

            _etiket = new (RectTransform, Text)[rakip];
            for (int i = 0; i < rakip; i++)
            {
                var r = Parca.Bos(_tuval.transform, "Etiket", SolAlt, Vector2.zero, new Vector2(104, 34));
                r.pivot = new Vector2(0.5f, 0f);
                r.SetSiblingIndex(1);
                Parca.Resim(r, Parca.Hap, new Color(0.12f, 0.55f, 0.22f, 0.9f), Orta, Vector2.zero, new Vector2(104, 34));
                _etiket[i] = (r, Parca.Yazi(r, k, 21, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(104, 34), 0));
            }

            _sira = Parca.Yazi(_oyun, b, 92, "1", TextAnchor.MiddleLeft, SolUst, new Vector2(36, -14), new Vector2(70, 100), 5);
            _siraSon = Parca.Yazi(_oyun, b, 34, "/3", TextAnchor.MiddleLeft, SolUst, new Vector2(104, -38), new Vector2(80, 50));
            _tur = Parca.Yazi(_oyun, k, 26, "", TextAnchor.MiddleLeft, SolUst, new Vector2(40, -116), new Vector2(200, 34), 2);
            _sure = Parca.Yazi(_oyun, b, 46, "0:00,0", TextAnchor.MiddleCenter, OrtaUst, new Vector2(0, -14), new Vector2(240, 60));
            var fh = Parca.Resim(_oyun, Parca.Hap, Ayarlar.HapRengi, OrtaUst, new Vector2(0, -78), new Vector2(250, 38));
            _farkHap = fh.gameObject;
            _fark = Parca.Yazi(fh.transform, k, 21, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(250, 38), 0);

            _altin = Parca.Yazi(_oyun, b, 40, "0", TextAnchor.MiddleLeft, SagUst, new Vector2(-205, -20), new Vector2(70, 50));
            _altinSimge = Parca.Resim(_oyun, Parca.Daire, Ayarlar.Renk(0xF29A00), SagUst, new Vector2(-283, -28), new Vector2(36, 36));
            Parca.Resim(_altinSimge.transform, Parca.Daire, Ayarlar.Altin, Orta, Vector2.zero, new Vector2(26, 26));
            Harita(rakip);

            var cubuk = Parca.Resim(_oyun, Parca.Hap, new Color(0, 0, 0, 0.42f), SolAlt, new Vector2(44, 38), new Vector2(330, 120)).transform;
            foreach (int y in new[] { -1, 1 })
                Parca.Yazi(cubuk, b, 44, y < 0 ? "<" : ">", TextAnchor.MiddleCenter, Orta, new Vector2(y * 128, 2), new Vector2(40, 60), 0).color = new Color(1, 1, 1, 0.45f);
            _top = Parca.Resim(cubuk, Parca.Daire, Color.white, Orta, Vector2.zero, new Vector2(98, 98)).rectTransform;

            _gaz = Yuvarlak(178, new Vector2(-44, 38), Ayarlar.AnaDugme);
            Parca.Resim(_gaz, Parca.Halka, new Color(1, 1, 1, 0.33f), Orta, Vector2.zero, new Vector2(178, 178));
            Parca.Yazi(_gaz, b, 36, "GAZ", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(178, 60), 3);
            _nitro = Yuvarlak(124, new Vector2(-252, 38), new Color(0, 0, 0, 0.5f));
            _doluluk = Parca.Resim(_nitro, Parca.Daire, Ayarlar.Nitro, Orta, Vector2.zero, new Vector2(124, 124));
            _doluluk.type = Image.Type.Filled; _doluluk.fillMethod = Image.FillMethod.Radial360; _doluluk.fillOrigin = (int)Image.Origin360.Top; _doluluk.fillClockwise = true;
            Parca.Resim(_nitro, Parca.Daire, Ayarlar.Renk(0x0B0F1C), Orta, Vector2.zero, new Vector2(98, 98));
            Parca.Yazi(_nitro, b, 23, "NİTRO", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(120, 40), 0);

            _ipGaz = Parca.Yazi(_oyun, k, 26, "BASILI TUT", TextAnchor.MiddleCenter, SagAlt, new Vector2(-13, 226), new Vector2(240, 40), 3);
            _ipCubuk = Parca.Yazi(_oyun, k, 26, "SAĞA SOLA KAYDIR", TextAnchor.MiddleCenter, SolAlt, new Vector2(29, 166), new Vector2(360, 40), 3);
            _ipCubuk.enabled = false;

            _mesaj = Parca.Yazi(_kok, b, 110, "", TextAnchor.MiddleCenter, Orta, new Vector2(0, 150), new Vector2(900, 160), 7);
            _perde = Parca.Resim(_tuval.transform, null, new Color(0, 0, 0, 0.4f), Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_perde.rectTransform);
            var dh = Parca.Resim(_perde.transform, Parca.Hap, new Color(0, 0, 0, 0.75f), Orta, Vector2.zero, new Vector2(620, 84));
            _duraklama = Parca.Yazi(dh.transform, k, 36, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(620, 84), 0);
            _perde.gameObject.SetActive(false);
        }

        RectTransform Yuvarlak(float boy, Vector2 yer, Color renk)
        {
            var k = Parca.Bos(_oyun, "Yuvarlak", SagAlt, Vector2.zero, Vector2.one * boy);
            k.pivot = Orta; k.anchoredPosition = yer + new Vector2(-boy, boy) * 0.5f;
            Parca.Resim(k, Parca.Daire, new Color(0, 0, 0, 0.3f), Orta, new Vector2(0, -9), Vector2.one * boy);
            Parca.Resim(k, Parca.Daire, renk, Orta, Vector2.zero, Vector2.one * boy);
            return k;
        }

        void Harita(int rakip)
        {
            const int b = 320;
            Vector2 a = _pist.Orta[0], c = a;
            foreach (var p in _pist.Orta) { a = Vector2.Min(a, p); c = Vector2.Max(c, p); }
            _harOrta = (a + c) * 0.5f;
            _harOlcek = 128f / Mathf.Max(c.x - a.x, c.y - a.y);
            var r = new Color[b * b];
            for (int i = 0; i < r.Length; i++) r[i] = new Color(1, 1, 1, 0);
            for (int i = 0; i < _pist.N * 4; i++)
            {
                var q = (_pist.OrtaS(i * _pist.Adim * 0.25f) - _harOrta) * (_harOlcek * 2f) + Vector2.one * (b * 0.5f);
                for (int y = -11; y <= 11; y++) for (int x = -11; x <= 11; x++)
                {
                    int px = Mathf.RoundToInt(q.x) + x, py = Mathf.RoundToInt(q.y) + y;
                    if (px < 0 || py < 0 || px >= b || py >= b) continue;
                    ref var h = ref r[py * b + px];
                    h.a = Mathf.Max(h.a, Mathf.Clamp01(9.5f - Vector2.Distance(new Vector2(px, py), q)));
                }
            }
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(r); t.Apply();
            var harita = Parca.Bos(_oyun, "Harita", SagUst, new Vector2(-30, -16), Vector2.one * 160);
            Parca.Resim(harita, Sprite.Create(t, new Rect(0, 0, b, b), Orta), Color.white, Orta, Vector2.zero, Vector2.one * 160);
            _nokta = new RectTransform[rakip + 1];
            for (int i = rakip; i >= 0; i--)
            {
                float boy = i == 0 ? 24 : 19;
                var n = Parca.Resim(harita, Parca.Daire, Color.white, Orta, Vector2.zero, Vector2.one * boy);
                Parca.Resim(n.transform, Parca.Daire, i == 0 ? Ayarlar.AnaDugme : Ayarlar.RakipRengi, Orta, Vector2.zero, Vector2.one * (boy - 6));
                _nokta[i] = n.rectTransform;
            }
        }

        void NoktaKoy(int i, float s) => _nokta[i].anchoredPosition = (_pist.OrtaS(s) - _harOrta) * _harOlcek;

        // ---- girdi: klavye, kol ve dokunma birlikte ----
        public Girdi Oku()
        {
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
                if (id != _cubukParmak && id != _gazParmak)
                {
                    // sol alt bölge çubuk: parmak nereye değerse orası orta olur
                    if (_cubukParmak == -1 && yer.x < Screen.width * 0.45f && yer.y < Screen.height * 0.6f) { _cubukParmak = id; _cubukBas = yer.x; }
                    else if (_gazParmak == -1 && (Icinde(_nitro, yer, 1.1f) || Icinde(_gaz, yer, 1.25f))) _gazParmak = id;
                    else return;
                }
                if (id == _cubukParmak) { cubuk = true; g.Cubuk = Mathf.Clamp((yer.x - _cubukBas) / (90f * _tuval.scaleFactor), -1f, 1f); }
                else { gaz = true; g.Gaz = true; g.Nitro |= Icinde(_nitro, yer, 1.15f); }       // NİTRO'ya basan ya da kayan parmak GAZ'ı da basılı tutar
            }
            var d = Touchscreen.current;
            if (d != null) foreach (var t in d.touches) if (t.press.isPressed) Parmak(t.touchId.ReadValue(), t.position.ReadValue());
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) Parmak(-7, m.position.ReadValue());
            if (!cubuk) _cubukParmak = -1;
            if (!gaz) _gazParmak = -1;
            return g;
        }

        bool Icinde(RectTransform r, Vector2 ekran, float pay) => Vector2.Distance(ekran, r.position) < r.rect.width * 0.5f * pay * _tuval.scaleFactor;

        // ---- görüntü ----
        public void Mesaj(string yazi, float omur, Color renk, float boy = 1f) { _mesajBoy = boy; _mesaj.text = yazi; _mesaj.color = renk; _mesajYas = 0f; _mesajOmur = omur; }

        public void OyunGoster(bool goster) => _oyun.gameObject.SetActive(goster);

        /// <summary>İki ipucu yeter: GAZ'a basılana kadar ve ilk altın dizisine yaklaşırken. Aynı kişi ikinci kez oynarsa çıkmaz.</summary>
        public void IpucuSifirla() { _gazOgrendi = _cubukOgrendi = false; _ipCubuk.enabled = false; }

        void Ipucu(YarisOyunu y, Girdi g)
        {
            _gazOgrendi |= g.Gaz && y.Durum == YarisDurumu.Yaris;
            _ipGaz.enabled = !_gazOgrendi && !g.Gaz;
            if (_ipGaz.enabled) _gaz.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.time * 4f));
            if (_cubukOgrendi || y.Durum != YarisDurumu.Yaris) return;
            if (Mathf.Abs(g.Cubuk) > 0.3f) { _cubukOgrendi = true; _ipCubuk.enabled = false; }
            else if (!_ipCubuk.enabled)
                foreach (var (s, d) in y.Altinlar) if (Mathf.Abs(d) > 0.01f && s > y.Oyuncu.S && s - y.Oyuncu.S < 1.2f) { _ipCubuk.enabled = true; break; }
        }

        public void Guncelle(YarisOyunu y, Girdi g, float dt)
        {
            if (y.Sira != _eskiSira) { _eskiSira = y.Sira; _siraZipla = 1f; }
            Parca.Yaz(_sira, y.Sira.ToString());
            Parca.Yaz(_siraSon, "/" + (y.Rakipler.Length + 1));
            Parca.Yaz(_tur, $"TUR {y.Tur} / {y.TurSayisi}");
            Parca.Yaz(_sure, Sure(y.Durum == YarisDurumu.Bitti ? y.Oyuncu.BitisSuresi : y.Saat));
            _farkSaat -= dt;
            if (_farkSaat <= 0f)
            {
                _farkSaat = 0.5f;
                _farkHap.SetActive(y.Durum == YarisDurumu.Yaris);
                var (ad, sn) = y.YakinFark();
                Parca.Yaz(_fark, $"{ad} {Mathf.Abs(sn).ToString("0.0", Tr)} sn {(sn >= 0f ? "önde" : "geride")}");
            }
            string altin = y.Altin.ToString();
            if (_altin.text != altin) { _altin.text = altin; _altinZipla = 1f; }
            _altinZipla = Mathf.MoveTowards(_altinZipla, 0f, dt * 5f); _siraZipla = Mathf.MoveTowards(_siraZipla, 0f, dt * 4f);
            _altin.transform.localScale = _altinSimge.transform.localScale = Vector3.one * (1f + 0.25f * _altinZipla);
            _sira.transform.localScale = Vector3.one * (1f + 0.2f * _siraZipla);

            _doluluk.fillAmount = y.Depo;
            _doluluk.color = y.Depo >= Ayarlar.NitroEnAz ? Ayarlar.Nitro : Color.Lerp(Ayarlar.Nitro, Color.gray, 0.65f);
            Bas(_gaz, g.Gaz, dt); Bas(_nitro, g.Nitro, dt);
            Ipucu(y, g);
            _top.anchoredPosition = new Vector2(Mathf.Lerp(_top.anchoredPosition.x, g.Cubuk * TopYol, 1f - Mathf.Exp(-dt / 0.03f)), 0f);

            NoktaKoy(0, y.Oyuncu.S);
            for (int i = 0; i < y.Rakipler.Length; i++) NoktaKoy(i + 1, y.Rakipler[i].S);

            _cizgiGuc = Mathf.MoveTowards(_cizgiGuc, y.NitroAcik ? 1f : 0f, dt / 0.3f);
            _cizgi.enabled = _cizgiGuc > 0.01f;
            _cizgiMat.SetFloat("_Guc", _cizgiGuc);

            _mesajYas += dt;
            float u = _mesajYas / _mesajOmur;
            _mesaj.enabled = u < 1f;
            if (u < 1f)
            {
                _mesaj.transform.localScale = Vector3.one * (_mesajBoy * (1f + 0.7f * Mathf.Exp(-_mesajYas * 14f)));
                var c = _mesaj.color; c.a = Mathf.Clamp01((1f - u) * 4f); _mesaj.color = c;
            }
            bool dur = y.Duraklama != null;
            if (_perde.gameObject.activeSelf != dur) _perde.gameObject.SetActive(dur);
            if (dur) Parca.Yaz(_duraklama, y.Duraklama);
        }

        static void Bas(RectTransform r, bool basili, float dt) => r.localScale = Vector3.one * Mathf.Lerp(r.localScale.x, basili ? 0.93f : 1f, 1f - Mathf.Exp(-dt / 0.04f));

        /// <summary>Arabanın üstündeki ad. Uzakta küçülür, kadraj dışında görünmez.</summary>
        public void Etiket(int i, string ad, Vector3 dunya, bool goster)
        {
            var e = _etiket[i];
            var p = _kam.WorldToScreenPoint(dunya);
            goster &= p.z > 0.2f && p.x > 0f && p.x < Screen.width;
            if (e.kok.gameObject.activeSelf != goster) e.kok.gameObject.SetActive(goster);
            if (!goster) return;
            Parca.Yaz(e.yazi, ad);
            e.kok.position = new Vector3(p.x, p.y, 0f);
            e.kok.localScale = Vector3.one * Mathf.Clamp(1.1f / p.z, 0.6f, 1f);
        }

        public static string Sure(float sn)
        {
            int onda = Mathf.Max(0, Mathf.FloorToInt(sn * 10f));
            return $"{onda / 600}:{onda / 10 % 60:00},{onda % 10}";
        }
    }
}
