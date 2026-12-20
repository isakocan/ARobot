using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Bütün oyun ekranlarının ortak parçası: çubuk, GAZ, NİTRO, KEMENT/SONAR, 360° dokunmatik bakış, JİRO yongası ve duraklama.</summary>
    public sealed class Kumanda : MonoBehaviour
    {
        static readonly Vector2 SolAlt = Vector2.zero, SagAlt = new Vector2(1, 0), UstOrta = new Vector2(0.5f, 1f), SagUst = Vector2.one, Orta = Parca.Orta;
        const float TopYol = 104f;

        Varliklar _v;
        RectTransform _top, _gaz, _nitro, _kement, _sonar, _ileriDugme, _jiroDugme;
        Text _mesaj, _duraklama, _ipGaz, _ipCubuk, _ileriYazi, _jiroYazi;
        Image _doluluk, _sonarDoluluk, _perde, _jiroNokta;
        float _mesajYas = 99f, _mesajOmur = 1f, _mesajBoy = 1f, _cubukBas;
        int _cubukParmak = -1, _gazParmak = -1, _kementParmak = -1, _sonarParmak = -1;
        bool _gazOgrendi, _yakalaModu, _sonarOnceki;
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
        /// <summary>Oyuncu "İLERİ BAK" yongasına bastığında çağrılır.</summary>
        public Action MerkezleBas;
        /// <summary>Oyuncu "JİRO" hızlı yongasına bastığında çağrılır.</summary>
        public Action JiroBas;

        public static Kumanda Kur(Varliklar v, bool cubuk, bool nitro, bool gazSolda, bool yakalaModu = false)
        {
            var kok = Parca.Ekran("OyunEkrani", 1, out var tuval);
            var k = tuval.gameObject.AddComponent<Kumanda>();
            k.Tuval = tuval; k.Kok = kok; k._v = v; k._yakalaModu = yakalaModu;
            k.Yap(cubuk, nitro, gazSolda, yakalaModu);
            return k;
        }

        public void Sil() { gameObject.SetActive(false); Destroy(gameObject); }

        void Yap(bool cubukVar, bool nitroVar, bool gazSolda, bool yakalaModu)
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
            _gaz = Yuvarlak(yakalaModu ? 156 : 178, gazSolda, 44, Ayarlar.AnaDugme);
            Parca.Resim(_gaz, Parca.Halka, new Color(1, 1, 1, 0.33f), Orta, Vector2.zero, Vector2.one * (yakalaModu ? 156 : 178));
            Parca.Yazi(_gaz, b, yakalaModu ? 32 : 36, "GAZ", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(170, 60), 3);
            if (nitroVar)
            {
                _nitro = Yuvarlak(124, false, 252, new Color(0, 0, 0, 0.5f));
                _doluluk = Parca.Resim(_nitro, Parca.Daire, Ayarlar.Nitro, Orta, Vector2.zero, new Vector2(124, 124));
                _doluluk.type = Image.Type.Filled; _doluluk.fillMethod = Image.FillMethod.Radial360; _doluluk.fillOrigin = (int)Image.Origin360.Top; _doluluk.fillClockwise = true;
                Parca.Resim(_nitro, Parca.Daire, Ayarlar.Renk(0x0B0F1C), Orta, Vector2.zero, new Vector2(98, 98));
                Parca.Yazi(_nitro, b, 23, "NİTRO", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(120, 40), 0);
            }
            if (yakalaModu)
            {
                _kement = Yuvarlak(166, false, 44, Ayarlar.Nitro);
                Parca.Resim(_kement, Parca.Halka, new Color(1, 1, 1, 0.45f), Orta, Vector2.zero, Vector2.one * 166);
                Parca.Yazi(_kement, b, 28, "KEMENT", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(160, 54), 3);

                _sonar = Yuvarlak(118, false, 232, new Color(0, 0, 0, 0.52f));
                _sonarDoluluk = Parca.Resim(_sonar, Parca.Daire, Ayarlar.Altin, Orta, Vector2.zero, new Vector2(118, 118));
                _sonarDoluluk.type = Image.Type.Filled; _sonarDoluluk.fillMethod = Image.FillMethod.Radial360; _sonarDoluluk.fillOrigin = (int)Image.Origin360.Top; _sonarDoluluk.fillClockwise = true;
                Parca.Resim(_sonar, Parca.Daire, Ayarlar.Renk(0x0B0F1C), Orta, Vector2.zero, new Vector2(92, 92));
                Parca.Yazi(_sonar, b, 21, "SONAR", TextAnchor.MiddleCenter, Orta, Vector2.zero, new Vector2(114, 38), 0);
            }
            _ipGaz = Parca.Yazi(Oyun, k, 24, "BASILI TUT", TextAnchor.MiddleCenter, gazSolda ? SolAlt : SagAlt, new Vector2(gazSolda ? 13 : -13, yakalaModu ? 206 : 226), new Vector2(240, 36), 3);

            // Sağ üst hızlı JİRO yongası
            float jx = yakalaModu ? -330f : nitroVar ? -385f : -36f;
            float jy = (!yakalaModu && !nitroVar) ? -28f : -36f;
            _jiroDugme = Parca.Bos(Oyun, "JiroYonga", SagUst, new Vector2(jx, jy), new Vector2(146, 42));
            var jImg = Parca.Resim(_jiroDugme, Parca.Hap, new Color(0, 0, 0, 0.54f), Orta, Vector2.zero, new Vector2(146, 42));
            jImg.raycastTarget = true;
            jImg.gameObject.AddComponent<BasmaTepkisi>().Basildi = () =>
            {
                var next = Ayarlar.Jiro == Ayarlar.JiroModu.Kapali ? Ayarlar.JiroModu.VrPencere : Ayarlar.JiroModu.Kapali;
                Ayarlar.JiroModuSec(next);
                JiroBas?.Invoke();
            };
            _jiroNokta = Parca.Resim(_jiroDugme, Parca.Daire, Ayarlar.Nitro, Orta, new Vector2(-50, 0), new Vector2(14, 14));
            _jiroYazi = Parca.Yazi(_jiroDugme, k, 18, "VR BAKIŞ", TextAnchor.MiddleCenter, Orta, new Vector2(10, 0), new Vector2(114, 38), 0);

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
            Dokunus.Clear(); BasiliDokunus.Clear(); _simdi.Clear();
            var g = new Girdi();
            var k = Keyboard.current;
            if (k != null)
            {
                g.Gaz = k.wKey.isPressed || k.upArrowKey.isPressed;
                g.Nitro = k.spaceKey.isPressed || k.leftShiftKey.isPressed;
                g.YakalaBasili = _yakalaModu && (k.spaceKey.isPressed || k.fKey.isPressed);
                g.SonarBasti = _yakalaModu && (k.leftShiftKey.wasPressedThisFrame || k.gKey.wasPressedThisFrame);
                g.Cubuk = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            }
            var p = Gamepad.current;
            if (p != null)
            {
                g.Gaz |= p.rightTrigger.ReadValue() > 0.3f;
                g.Nitro |= p.buttonSouth.isPressed;
                g.YakalaBasili |= _yakalaModu && p.buttonSouth.isPressed;
                g.SonarBasti |= _yakalaModu && (p.buttonWest.wasPressedThisFrame || p.leftTrigger.wasPressedThisFrame);
                if (Mathf.Abs(p.leftStick.x.ReadValue()) > 0.12f) g.Cubuk = p.leftStick.x.ReadValue();
            }
            bool cubuk = false, gaz = false, kement = false, sonar = false;
            float surukEsik = 14f * Mathf.Max(0.5f, Tuval.scaleFactor);

            void Parmak(int id, Vector2 yer)
            {
                _simdi.Add(id);
                if (id != _cubukParmak && id != _gazParmak && id != _kementParmak && id != _sonarParmak)
                {
                    if (!_eski.Contains(id))
                    {
                        // Üstteki küçük hızlı yongalara basıldıysa sürüklemeye/ateşe alma
                        if ((_jiroDugme.gameObject.activeInHierarchy && DikdortgenIcinde(_jiroDugme, yer)) ||
                            (_ileriDugme.gameObject.activeInHierarchy && DikdortgenIcinde(_ileriDugme, yer)))
                            return;

                        if (_gazParmak == -1 && ((_nitro != null && Icinde(_nitro, yer, 1.1f)) || Icinde(_gaz, yer, 1.25f))) _gazParmak = id;
                        else if (_kement != null && _kementParmak == -1 && Icinde(_kement, yer, 1.2f)) _kementParmak = id;
                        else if (_sonar != null && _sonarParmak == -1 && Icinde(_sonar, yer, 1.2f)) _sonarParmak = id;
                        else if (_top != null && _cubukParmak == -1 && yer.x < Screen.width * 0.45f && yer.y < Screen.height * 0.56f) { _cubukParmak = id; _cubukBas = yer.x; }
                        else
                        {
                            _bakisParmak[id] = (yer, yer, false);
                            Dokunus.Add(yer);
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
                if (id == _cubukParmak) { cubuk = true; g.Cubuk = Mathf.Clamp((yer.x - _cubukBas) / (90f * Tuval.scaleFactor), -1f, 1f); }
                else if (id == _gazParmak) { gaz = true; g.Gaz = true; g.Nitro |= _nitro != null && Icinde(_nitro, yer, 1.15f); }
                else if (id == _kementParmak) { kement = true; g.YakalaBasili = true; }
                else if (id == _sonarParmak) { sonar = true; }
            }
            var d = Touchscreen.current;
            if (d != null) foreach (var t in d.touches) if (t.press.isPressed) Parmak(t.touchId.ReadValue(), t.position.ReadValue());
            var m = Mouse.current;
            if (m != null && m.leftButton.isPressed) Parmak(-7, m.position.ReadValue());

            if (sonar && !_sonarOnceki) g.SonarBasti = true;
            _sonarOnceki = sonar;

            if (!cubuk) _cubukParmak = -1;
            if (!gaz) _gazParmak = -1;
            if (!kement) _kementParmak = -1;
            if (!sonar) _sonarParmak = -1;

            _silinecek.Clear();
            foreach (var kv in _bakisParmak) if (!_simdi.Contains(kv.Key)) _silinecek.Add(kv.Key);
            foreach (var id in _silinecek) _bakisParmak.Remove(id);

            _eski.Clear(); _eski.UnionWith(_simdi);
            return g;
        }

        bool Icinde(RectTransform r, Vector2 ekran, float pay) => Vector2.Distance(ekran, r.position) < r.rect.width * 0.5f * pay * Tuval.scaleFactor;
        bool DikdortgenIcinde(RectTransform r, Vector2 ekran) => RectTransformUtility.RectangleContainsScreenPoint(r, ekran, null);

        public void Mesaj(string yazi, float omur, Color renk, float boy = 1f) { _mesajBoy = boy; _mesaj.text = yazi; _mesaj.color = renk; _mesajYas = 0f; _mesajOmur = omur; }
        public bool MesajVar => _mesaj != null && _mesaj.enabled;

        public void OyunGoster(bool goster) => Oyun.gameObject.SetActive(goster);

        /// <summary>Aynı kişi ikinci kez oynarsa ipucu çıkmaz.</summary>
        public bool Ogrendi { get => _gazOgrendi; set => _gazOgrendi = value; }
        public bool CubukIpucu { set { if (_ipCubuk != null) _ipCubuk.enabled = value; } }

        /// <summary>360° bakış ve jiroskop yongalarını günceller.</summary>
        public void BakisGoster(float ekYaw, float ekPitch)
        {
            if (_jiroNokta != null)
            {
                bool acik = Ayarlar.Jiro != Ayarlar.JiroModu.Kapali;
                _jiroNokta.color = acik ? Ayarlar.Nitro : new Color(1f, 1f, 1f, 0.25f);
                Parca.Yaz(_jiroYazi, acik ? "VR BAKIŞ" : "SABİT BAKIŞ");
            }
            if (_ileriDugme != null)
            {
                bool goster = Mathf.Abs(ekYaw) > 12f || Mathf.Abs(ekPitch) > 5f;
                if (_ileriDugme.gameObject.activeSelf != goster) _ileriDugme.gameObject.SetActive(goster);
                if (goster)
                {
                    string ok = ekYaw > 12f ? "◄ İLERİ DÖN" : ekYaw < -12f ? "İLERİ DÖN ►" : "İLERİ DÖN ▼";
                    Parca.Yaz(_ileriYazi, ok);
                }
            }
        }

        /// <summary>Yakala modundaki kement ve sonar düğmelerinin durumunu günceller.</summary>
        public void SafariGoster(bool kementAktif, float sonarDoluluk, float dt)
        {
            if (_kement != null) Bas(_kement, kementAktif, dt);
            if (_sonar != null && _sonarDoluluk != null)
            {
                _sonarDoluluk.fillAmount = Mathf.Clamp01(sonarDoluluk);
                _sonarDoluluk.color = sonarDoluluk >= 0.999f ? Ayarlar.Altin : Color.Lerp(Ayarlar.Nitro, Color.gray, 0.65f);
                Bas(_sonar, _sonarOnceki, dt);
            }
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
