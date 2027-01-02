using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Bütün oyun ekranlarının ortak parçası: çubuk, GAZ, NİTRO, TOP, KORNA, 360° dokunmatik bakış ve duraklama.</summary>
    public sealed class Kumanda : MonoBehaviour
    {
        static readonly Vector2 SolAlt = Vector2.zero, SagAlt = new Vector2(1, 0), UstOrta = new Vector2(0.5f, 1f), SagUst = Vector2.one, Orta = Parca.Orta;
        const float TopYol = 104f;

        Varliklar _v;
        RectTransform _top, _gaz, _nitro, _at, _korna, _ileriDugme, _elle, _oto;
        Text _mesaj, _duraklama, _ipGaz, _ipCubuk, _ipNitro, _ileriYazi;
        Image _doluluk, _perde;
        float _mesajYas = 99f, _mesajOmur = 1f, _mesajBoy = 1f, _cubukBas;
        int _cubukParmak = -1, _gazParmak = -1, _atParmak = -1, _kornaParmak = -1, _nitroParmak = -1;
        bool _elleAcik = true, _nitroOgrendi, _gazOgrendi, _yakalaModu, _kornaOnceki, _atOnceki;
        readonly HashSet<int> _eski = new HashSet<int>(), _simdi = new HashSet<int>();
        readonly Dictionary<int, (Vector2 bas, Vector2 son, bool surukledi)> _bakisParmak = new Dictionary<int, (Vector2, Vector2, bool)>();
        readonly List<int> _silinecek = new List<int>();

        public Canvas Tuval { get; private set; }
        public RectTransform Kok { get; private set; }
        public RectTransform Oyun { get; private set; }
        /// <summary>Bu karede düğmelerin dışına yeni dokunan parmaklar (ekran noktası).</summary>
        public readonly List<Vector2> Dokunus = new List<Vector2>();
        /// <summary>Bu karede düğmelerin dışında (sürüklemeden) basılı tutulan parmaklar.</summary>
        public readonly List<Vector2> BasiliDokunus = new List<Vector2>();
        /// <summary>Oyuncu "İLERİ DÖN" yongasına bastığında çağrılır.</summary>
        public Action MerkezleBas;

        public static Kumanda Kur(Varliklar v, bool nitro, bool yakalaModu = false)
        {
            var kok = Parca.Ekran("OyunEkrani", 1, out var tuval);
            var k = tuval.gameObject.AddComponent<Kumanda>();
            k.Tuval = tuval; k.Kok = kok; k._v = v; k._yakalaModu = yakalaModu;
            k.Yap(nitro, yakalaModu);
            return k;
        }

        Transform _cubukKutu; bool _egim;
        /// <summary>Telefon direksiyonken çubuk ekrandan kalkar, yeri etrafa bakmaya kalır.</summary>
        public void EgimGoster(bool egim)
        {
            if (egim == _egim) return;
            _egim = egim; _cubukParmak = -1; _cubukKutu.gameObject.SetActive(!egim); Parca.Yaz(_ipCubuk, egim ? "TELEFONU SAĞA SOLA ÇEVİR" : "SAĞA SOLA KAYDIR");
        }

        public void Sil() { gameObject.SetActive(false); Destroy(gameObject); }

        void Yap(bool nitroVar, bool yakalaModu)
        {
            Font b = _v.buyukYazi, k = _v.kucukYazi;
            Oyun = Parca.Bos(Kok, "Oyun", Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(Oyun);
            // bütün oyunlarda aynı tutuş: sol başparmak çubukta, sağ başparmak GAZ'da. Safaride robot kendisi gider: solda NİTRO, sağda TOP AT, çubuk ve GAZ yalnız işaret kaybolunca çıkar
            _elle = Parca.Bos(Oyun, "Elle", Orta, Vector2.zero, Vector2.zero); Parca.Yay(_elle);
            _oto = Parca.Bos(Oyun, "Oto", Orta, Vector2.zero, Vector2.zero); Parca.Yay(_oto);
            var cubuk = _cubukKutu = Parca.Resim(_elle, Parca.Hap, new Color(0, 0, 0, 0.42f), SolAlt, new Vector2(44, 38), new Vector2(330, 120)).transform;
            foreach (int y in new[] { -1, 1 })
                Parca.Yazi(cubuk, b, 44, y < 0 ? "<" : ">", TextAnchor.MiddleCenter, Orta, new Vector2(y * 128, 2), new Vector2(40, 60), 0).color = new Color(1, 1, 1, 0.45f);
            _top = Parca.Resim(cubuk, Parca.Daire, Color.white, Orta, Vector2.zero, new Vector2(98, 98)).rectTransform;
            _ipCubuk = Parca.Yazi(_elle, k, 26, "SAĞA SOLA KAYDIR", TextAnchor.MiddleCenter, SolAlt, new Vector2(29, 166), new Vector2(360, 40), 3);
            _ipCubuk.enabled = false;
            _gaz = Yuvarlak(_elle, 178, 44, Ayarlar.AnaDugme);
            Parca.Resim(_gaz, Parca.Halka, new Color(1, 1, 1, 0.33f), Orta, Vector2.zero, Vector2.one * 178);
            Parca.Yazi(_gaz, b, 36, "GAZ", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(170, 60), 3);
            if (nitroVar)
            {
                float nb = yakalaModu ? 168f : 124f;
                _nitro = Yuvarlak(yakalaModu ? _oto : _elle, nb, yakalaModu ? 44 : 252, new Color(0, 0, 0, 0.5f), 38f, yakalaModu);
                _doluluk = Parca.Resim(_nitro, Parca.Daire, Ayarlar.Nitro, Orta, Vector2.zero, Vector2.one * nb);
                _doluluk.type = Image.Type.Filled; _doluluk.fillMethod = Image.FillMethod.Radial360; _doluluk.fillOrigin = (int)Image.Origin360.Top; _doluluk.fillClockwise = true;
                Parca.Resim(_nitro, Parca.Daire, Ayarlar.Renk(0x0B0F1C), Orta, Vector2.zero, Vector2.one * (nb * 0.79f));
                Parca.Yazi(_nitro, b, yakalaModu ? 31 : 23, "NİTRO", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(nb - 10f, 40), 0);
            }
            if (yakalaModu)
            {
                _at = Yuvarlak(_oto, 178, 44, Ayarlar.Renk(0x18B46B));
                Parca.Resim(_at, Parca.Halka, new Color(1, 1, 1, 0.45f), Orta, Vector2.zero, Vector2.one * 178);
                Parca.Yazi(_at, b, 32, "TOP AT", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(170, 54), 3);
                _ipNitro = Parca.Yazi(_oto, k, 24, "BASILI TUT", TextAnchor.MiddleCenter, SolAlt, new Vector2(8, 212), new Vector2(240, 36), 3);
                _ipNitro.enabled = false;
                SafariElle(false);
            }
            // Sol tarafta kompakt KORNA butonu (hem yarışta hem safaride tek tık)
            _korna = Parca.Bos(Oyun, "Korna", SolAlt, Vector2.zero, Vector2.one * 88f);
            _korna.pivot = Orta;
            _korna.anchoredPosition = new Vector2(88f, yakalaModu ? 322f : 298f);      // çubuktan uzak: sürerken yanlışlıkla basılmasın
            Parca.Resim(_korna, Parca.Daire, new Color(0, 0, 0, 0.34f), Orta, new Vector2(0, -6), Vector2.one * 88f);
            Parca.Resim(_korna, Parca.Daire, Ayarlar.Altin, Orta, Vector2.zero, Vector2.one * 88f);
            Parca.Resim(_korna, Parca.Halka, new Color(1, 1, 1, 0.45f), Orta, Vector2.zero, Vector2.one * 88f);
            Parca.Yazi(_korna, b, 17, "KORNA", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(84, 34), 2).color = Ayarlar.Kontur;
            _ipGaz = Parca.Yazi(_elle, k, 24, "BASILI TUT", TextAnchor.MiddleCenter, SagAlt, new Vector2(-13, 226), new Vector2(240, 36), 3);

            // Üst orta: yana/arkaya bakınca görünen "İLERİ DÖN" pusula hapı
            _ileriDugme = Parca.Bos(Oyun, "IleriBak", UstOrta, new Vector2(0, yakalaModu ? -144 : -130), new Vector2(210, 44));
            var iImg = Parca.Resim(_ileriDugme, Parca.Hap, new Color(0.06f, 0.12f, 0.25f, 0.80f), Orta, Vector2.zero, new Vector2(210, 44));
            iImg.raycastTarget = true;
            iImg.gameObject.AddComponent<BasmaTepkisi>().Basildi = () => MerkezleBas?.Invoke();
            _ileriYazi = Parca.Yazi(_ileriDugme, k, 20, "◄ İLERİ DÖN", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(204, 40), 0);
            _ileriDugme.gameObject.SetActive(false);

            _mesaj = Parca.Yazi(Kok, b, 102, "", TextAnchor.MiddleCenter, Orta, new Vector2(0, 140), new Vector2(920, 150), 7);
            var mKontur = _mesaj.gameObject.AddComponent<Outline>();
            mKontur.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
            mKontur.effectDistance = new Vector2(3f, -3f);
            _perde = Parca.Resim(Tuval.transform, null, new Color(0, 0, 0, 0.4f), Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(_perde.rectTransform);
            var dh = Parca.Resim(_perde.transform, Parca.Hap, new Color(0, 0, 0, 0.78f), Orta, Vector2.zero, new Vector2(640, 86));
            _duraklama = Parca.Yazi(dh.transform, k, 34, "", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(620, 84), 0);
            _perde.gameObject.SetActive(false);
        }

        /// <summary>Safaride düğme takımı: robot kendisi giderken NİTRO ve TOP AT, işaret kaybolunca GAZ ve çubuk.</summary>
        public void SafariElle(bool elle)
        {
            if (!_yakalaModu || _elleAcik == elle) return;
            _elleAcik = elle; _elle.gameObject.SetActive(elle); _oto.gameObject.SetActive(!elle);
            _cubukParmak = _gazParmak = _atParmak = _nitroParmak = -1;
        }

        RectTransform Yuvarlak(Transform ust, float boy, float kenar, Color renk, float alt = 38f, bool sol = false)
        {
            var k = Parca.Bos(ust, "Yuvarlak", sol ? SolAlt : SagAlt, Vector2.zero, Vector2.one * boy);
            k.pivot = Orta; k.anchoredPosition = sol ? new Vector2(kenar + boy * 0.5f, alt + boy * 0.5f) : new Vector2(-kenar, alt) + new Vector2(-boy, boy) * 0.5f;
            Parca.Resim(k, Parca.Daire, new Color(0, 0, 0, 0.3f), Orta, new Vector2(0, -9), Vector2.one * boy);
            Parca.Resim(k, Parca.Daire, renk, Orta, Vector2.zero, Vector2.one * boy);
            return k;
        }

        public Girdi Oku()
        {
            Dokunus.Clear(); BasiliDokunus.Clear(); _simdi.Clear();
            var g = new Girdi();
            bool atBas = false;
            var k = Keyboard.current;
            if (k != null)
            {
                g.Gaz = k.wKey.isPressed || k.upArrowKey.isPressed;
                g.Nitro = k.leftShiftKey.isPressed || !_yakalaModu && k.spaceKey.isPressed;
                atBas = _yakalaModu && (k.spaceKey.isPressed || k.fKey.isPressed);
                g.KornaBasti = k.hKey.wasPressedThisFrame;
                g.Cubuk = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            }
            var p = Gamepad.current;
            if (p != null)
            {
                g.Gaz |= p.rightTrigger.ReadValue() > 0.3f;
                g.Nitro |= _yakalaModu ? p.leftTrigger.ReadValue() > 0.3f : p.buttonSouth.isPressed;
                atBas |= _yakalaModu && (p.buttonSouth.isPressed || !_elleAcik && p.rightTrigger.ReadValue() > 0.3f);
                g.KornaBasti |= p.rightShoulder.wasPressedThisFrame;
                if (Mathf.Abs(p.leftStick.x.ReadValue()) > 0.12f) g.Cubuk = p.leftStick.x.ReadValue();
            }
            bool cubuk = false, gaz = false, at = false, korna = false, nitro = false, oto = _yakalaModu && !_elleAcik;
            float surukEsik = 14f * Mathf.Max(0.5f, Tuval.scaleFactor);

            void Parmak(int id, Vector2 yer)
            {
                _simdi.Add(id);
                if (id != _cubukParmak && id != _gazParmak && id != _atParmak && id != _kornaParmak && id != _nitroParmak)
                {
                    if (!_eski.Contains(id))
                    {
                        // Üstteki hızlı yongaya basıldıysa sürüklemeye/ateşe alma
                        if (_ileriDugme.gameObject.activeInHierarchy && DikdortgenIcinde(_ileriDugme, yer))
                            return;
                        if (_cik != null && _cik.gameObject.activeInHierarchy && DikdortgenIcinde(_cik, yer))
                            return;

                        if (oto && _atParmak == -1 && Icinde(_at, yer, 1.2f)) _atParmak = id;
                        else if (oto && _nitroParmak == -1 && Icinde(_nitro, yer, 1.2f)) _nitroParmak = id;
                        else if (!oto && _gazParmak == -1 && ((_nitro != null && !_yakalaModu && Icinde(_nitro, yer, 1.1f)) || Icinde(_gaz, yer, 1.25f))) _gazParmak = id;
                        else if (_korna != null && _kornaParmak == -1 && Icinde(_korna, yer, 1.05f)) _kornaParmak = id;
                        else if (!oto && !_egim && _cubukParmak == -1 && yer.x < Screen.width * 0.45f && yer.y < Screen.height * 0.56f) { _cubukParmak = id; _cubukBas = yer.x; }
                        else
                        {
                            _bakisParmak[id] = (yer, yer, false);
                            BasiliDokunus.Add(yer);
                            return;
                        }
                    }
                    else if (_bakisParmak.TryGetValue(id, out var st))
                    {
                        var delta = yer - st.son;
                        bool suruk = st.surukledi || Vector2.Distance(yer, st.bas) > surukEsik;
                        _bakisParmak[id] = (st.bas, yer, suruk);
                        if (suruk) g.BakisDelta += delta;
                        else BasiliDokunus.Add(yer);
                        return;
                    }
                    else return;
                }
                if (id == _cubukParmak) { cubuk = true; float cb = Mathf.Clamp((yer.x - _cubukBas) / (115f * Tuval.scaleFactor), -1f, 1f); g.Cubuk = cb * (0.55f + 0.45f * Mathf.Abs(cb)); }
                else if (id == _gazParmak) { gaz = true; g.Gaz = true; g.Nitro |= _nitro != null && !_yakalaModu && Icinde(_nitro, yer, 1.15f); }      // GAZ'daki parmak kayarak nitroya da basar
                else if (id == _atParmak) { at = true; atBas = true; }
                else if (id == _nitroParmak) { nitro = true; g.Nitro = true; }
                else if (id == _kornaParmak) { korna = true; }
            }
            var d = Touchscreen.current;
            if (d != null) foreach (var t in d.touches) if (t.press.isPressed) Parmak(t.touchId.ReadValue(), t.position.ReadValue());
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) Parmak(-7, m.position.ReadValue());

            if (korna && !_kornaOnceki) g.KornaBasti = true;
            _kornaOnceki = korna;
            g.AtBasti = atBas && !_atOnceki;
            _atOnceki = atBas;

            if (!cubuk) _cubukParmak = -1;
            if (!gaz) _gazParmak = -1;
            if (!at) _atParmak = -1;
            if (!nitro) _nitroParmak = -1;
            if (!korna) _kornaParmak = -1;

            _silinecek.Clear();
            foreach (var kv in _bakisParmak) if (!_simdi.Contains(kv.Key)) _silinecek.Add(kv.Key);
            foreach (var id in _silinecek) { var st = _bakisParmak[id]; if (!st.surukledi) Dokunus.Add(st.son); _bakisParmak.Remove(id); }      // etrafa bakmak için sürükleyen parmak dokunuş sayılmaz

            _eski.Clear(); _eski.UnionWith(_simdi);
            return g;
        }

        bool Icinde(RectTransform r, Vector2 ekran, float pay) => Vector2.Distance(ekran, r.position) < r.rect.width * 0.5f * pay * Tuval.scaleFactor;
        bool DikdortgenIcinde(RectTransform r, Vector2 ekran) => RectTransformUtility.RectangleContainsScreenPoint(r, ekran, null);

        public void Mesaj(string yazi, float omur, Color renk, float boy = 1f) { _mesajBoy = boy; _mesaj.text = Parca.Cevir(yazi); _mesaj.color = renk; _mesajYas = 0f; _mesajOmur = omur; }
        public bool MesajVar => _mesaj != null && _mesaj.enabled;

        public void OyunGoster(bool goster) { Oyun.gameObject.SetActive(goster); if (_cik != null) _cik.gameObject.SetActive(goster); }

        RectTransform _cik; Action _cikBas; int _ayarKare;

        /// <summary>Sol üstte AYARLAR: oyunu durdurup ayarları açar, ana menüye de oradan dönülür. Duraklama perdesinin üstünde durur, robot koptuğunda da çalışır.</summary>
        public void AyarKur(float y, Action ac)
        {
            _cikBas = ac;
            _cik = Parca.Bos(Tuval.transform, "Ayar", new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(200f, 60f));
            _cik.anchorMin = _cik.anchorMax = new Vector2(Kok.anchorMin.x, Kok.anchorMax.y);      // çentikli telefonda da yanındaki düğmelerle aynı hizada
            var r = Parca.Resim(_cik, Parca.Hap, Ayarlar.KoyuDugme, Orta, Vector2.zero, new Vector2(200f, 60f));
            r.raycastTarget = true; r.gameObject.AddComponent<BasmaTepkisi>().Basildi = () => _cikBas?.Invoke();
            Parca.Yazi(r.transform, _v.buyukYazi, 25, "AYARLAR", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(196f, 56f), 0);
        }

        public bool AyarOlur => _cik != null && _cik.gameObject.activeInHierarchy;

        /// <summary>Ayarlar açıkken düğme gizlenir, basılı kalan parmaklar unutulur.</summary>
        public void AyarAcik(bool acik)
        {
            if (_cik != null) _cik.gameObject.SetActive(!acik);
            Oyun.gameObject.SetActive(!acik); _ayarKare = Time.frameCount;
            _cubukParmak = _gazParmak = _atParmak = _kornaParmak = _nitroParmak = -1; _bakisParmak.Clear();
            _mesajYas = 99f; _mesaj.enabled = false;
        }

        /// <summary>AYARLAR, Android geri tuşu, Esc ve gamepad B aynı işi yapar.</summary>
        void Update()
        {
            if (_cik == null || !_cik.gameObject.activeInHierarchy || Time.frameCount <= _ayarKare + 1) return;
            var k = Keyboard.current; var p = Gamepad.current;
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (p != null && p.buttonEast.wasPressedThisFrame)) _cikBas?.Invoke();
        }

        /// <summary>Aynı kişi ikinci kez oynarsa ipucu çıkmaz.</summary>
        public bool Ogrendi { get => _gazOgrendi; set => _gazOgrendi = value; }
        public bool CubukIpucu { set { if (_ipCubuk != null) _ipCubuk.enabled = value; } }

        /// <summary>Yana/arkaya bakınca çıkan "İLERİ DÖN" yongasını günceller.</summary>
        public void BakisGoster(float ekYaw)
        {
            if (_ileriDugme != null)
            {
                bool goster = Mathf.Abs(ekYaw) > (_ileriDugme.gameObject.activeSelf ? 20f : 32f);
                if (_ileriDugme.gameObject.activeSelf != goster) _ileriDugme.gameObject.SetActive(goster);
                if (goster)
                {
                    string ok = ekYaw > 0f ? "◄ İLERİ DÖN" : "İLERİ DÖN ►";
                    Parca.Yaz(_ileriYazi, ok);
                }
            }
        }

        /// <summary>Yakala modundaki top düğmesinin durumunu günceller.</summary>
        public void SafariGoster(float dt)
        {
            if (_at != null) Bas(_at, _atOnceki, dt);
        }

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
                if (_ipNitro != null)      // dolunca bir kez gösterilir, basmayı öğrenince bir daha çıkmaz
                {
                    _nitroOgrendi |= g.Nitro && depo >= Ayarlar.NitroEnAz;
                    _ipNitro.enabled = !_nitroOgrendi && depo >= Ayarlar.NitroEnAz;
                }
                if (_ipNitro != null && _ipNitro.enabled) _nitro.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(Time.time * 4f));
                else Bas(_nitro, g.Nitro, dt);
            }
            _top.anchoredPosition = new Vector2(Mathf.Lerp(_top.anchoredPosition.x, g.Cubuk * TopYol, 1f - Mathf.Exp(-dt / 0.03f)), 0f);
            if (_korna != null) Bas(_korna, _kornaOnceki, dt);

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
            _perde.color = new Color(0f, 0f, 0f, _perdeAcik ? 0f : 0.4f);
            if (dur) Parca.Yaz(_duraklama, duraklama);
        }

        bool _perdeAcik;
        /// <summary>İşaret ararken görüntü karartılmaz: oyuncu robotu görerek çevirir.</summary>
        public void PerdeAcik(bool acik) => _perdeAcik = acik;

        static void Bas(RectTransform r, bool basili, float dt) => r.localScale = Vector3.one * Mathf.Lerp(r.localScale.x, basili ? 0.93f : 1f, 1f - Mathf.Exp(-dt / 0.04f));
    }
}
