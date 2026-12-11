using System;
using System.Collections.Generic;
using System.Text;
using ARaki.Robot;
using UnityEngine;
using UnityEngine.InputSystem;
using DokunusEvresi = UnityEngine.InputSystem.TouchPhase;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Stillhouse arayüzü (IMGUI, koyu çelik + eskitilmiş pirinç). Çoklu dokunuş kendi işaretçi sistemimizle okunur:
    /// joystick, ALETLER ve bağlam tuşu aynı anda basılı tutulabilir. Çizim ve tıklama her karede bir kez (Repaint).
    /// Tüm ölçüler 1080 piksel yükseklikli sanal ekrana göredir.
    /// </summary>
    public sealed partial class StillhouseUygulama
    {
        public static readonly string[] IkonAdlari =
        {
            "alet_tuz", "alet_diyapazon", "alet_mum", "alet_prizma", "alet_ampul",
            "yakala_fanus", "yakala_gramofon", "yakala_termos", "yakala_ayna", "yakala_leyden",
            "enerji_madde", "enerji_ses", "enerji_isi", "enerji_isik", "enerji_elektrik",
        };

        // ------------------------------------------------------------ renkler
        static readonly Color Celik = new Color32(16, 20, 24, 235);
        static readonly Color CelikAcik = new Color32(30, 36, 42, 240);
        static readonly Color CelikCizgi = new Color32(58, 66, 74, 255);
        static readonly Color Pirinc = new Color32(201, 161, 90, 255);
        static readonly Color PirincSoluk = new Color32(201, 161, 90, 90);
        static readonly Color Kehribar = new Color32(242, 181, 68, 255);
        static readonly Color Bakir = new Color32(197, 85, 58, 255);
        static readonly Color Metin = new Color32(232, 226, 212, 255);
        static readonly Color Soluk = new Color32(143, 154, 163, 255);
        static readonly Color Yesil = new Color32(120, 200, 140, 255);
        static readonly Color Kagit = new Color32(237, 230, 214, 255);
        static readonly Color Murekkep = new Color32(38, 34, 30, 255);

        // ------------------------------------------------------------ işaretçiler (çoklu dokunuş + fare)
        sealed class Isaretci
        {
            public int Id;
            public Vector2 Bas, Simdi;
            public bool Yeni, Bitti, Tuketildi;
            public string Sahip;
            public float Zaman;
        }

        readonly Dictionary<int, Isaretci> _isaretciler = new Dictionary<int, Isaretci>();
        readonly List<int> _silinecek = new List<int>();
        readonly HashSet<int> _gorulen = new HashSet<int>();
        float _s = 1f;                 // ölçek: gerçek piksel / sanal piksel
        float W => Screen.width / _s;  // sanal genişlik
        const float H = 1080f;
        float _solBosluk, _sagBosluk;  // çentik / kamera deliği için güvenli alan

        Vector2 Sanal(Vector2 ekran) => new Vector2(ekran.x / _s, (Screen.height - ekran.y) / _s);

        void Isaretcileri()
        {
            _s = Screen.height / H;
            var sa = Screen.safeArea;
            _solBosluk = Mathf.Max(24f, sa.xMin / _s + 8f);
            _sagBosluk = Mathf.Max(24f, (Screen.width - sa.xMax) / _s + 8f);
            _silinecek.Clear();
            foreach (var kv in _isaretciler) if (kv.Value.Bitti) _silinecek.Add(kv.Key);
            foreach (var k in _silinecek) _isaretciler.Remove(k);
            foreach (var p in _isaretciler.Values) p.Yeni = false;

            bool dokunusVar = false;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                _gorulen.Clear();
                var liste = ts.touches;
                for (int i = 0; i < liste.Count; i++)
                {
                    var t = liste[i];
                    var evre = t.phase.ReadValue();
                    bool basili = t.press.isPressed;
                    bool basladi = evre == DokunusEvresi.Began || t.press.wasPressedThisFrame;
                    bool bitti = evre == DokunusEvresi.Ended || evre == DokunusEvresi.Canceled || t.press.wasReleasedThisFrame;
                    if (!basili && !basladi && !bitti) continue;

                    dokunusVar = true;
                    int id = t.touchId.ReadValue();
                    if (id == 0) id = i + 1;
                    _gorulen.Add(id);
                    var pos = Sanal(t.position.ReadValue());
                    if (!_isaretciler.TryGetValue(id, out var p))
                    {
                        if (bitti && !basladi) continue;
                        var hamBas = t.startPosition.ReadValue();
                        var bas = hamBas.sqrMagnitude > 1f ? Sanal(hamBas) : pos;
                        p = new Isaretci { Id = id, Bas = bas, Yeni = true, Zaman = Time.unscaledTime };
                        _isaretciler[id] = p;
                    }
                    p.Simdi = pos;
                    if (bitti) p.Bitti = true;
                }
                // Artık aktif listede olmayan parmakları sonlandır (takılı kalmasın)
                foreach (var kv in _isaretciler)
                    if (kv.Key != -1 && !_gorulen.Contains(kv.Key)) kv.Value.Bitti = true;
            }
            var fare = Mouse.current;
            if (!dokunusVar && !Application.isMobilePlatform && fare != null)
            {
                var pos = Sanal(fare.position.ReadValue());
                if (fare.leftButton.wasPressedThisFrame && !_isaretciler.ContainsKey(-1))
                    _isaretciler[-1] = new Isaretci { Id = -1, Bas = pos, Simdi = pos, Yeni = true, Zaman = Time.unscaledTime };
                if (_isaretciler.TryGetValue(-1, out var p))
                {
                    p.Simdi = pos;
                    if (!fare.leftButton.isPressed) p.Bitti = true;
                }
            }
            KlavyeGuncelle();
        }

        bool _girdi = true;   // üstte katman açıkken alttaki ekran dokunuş almaz

        /// <summary>Dokunup aynı yerde bırakılan tuş.</summary>
        bool Tik(Rect r)
        {
            if (!_girdi) return false;
            foreach (var p in _isaretciler.Values)
                if (p.Bitti && !p.Tuketildi && p.Sahip == null && r.Contains(p.Bas) && r.Contains(p.Simdi) && (p.Simdi - p.Bas).magnitude < 40f)
                {
                    p.Tuketildi = true;
                    return true;
                }
            return false;
        }

        bool Basili(Rect r)
        {
            if (!_girdi) return false;
            foreach (var p in _isaretciler.Values)
                if (!p.Bitti && p.Sahip == null && r.Contains(p.Bas)) return true;
            return false;
        }

        /// <summary>Bu kare yeni başlayan ve henüz sahibi olmayan dokunuş (joystick, ALETLER gibi tutulan denetimler için).</summary>
        Isaretci Yakala(Rect r, string sahip)
        {
            if (!_girdi) return null;
            foreach (var p in _isaretciler.Values)
                if (p.Yeni && p.Sahip == null && r.Contains(p.Bas)) { p.Sahip = sahip; return p; }
            return null;
        }

        Isaretci Sahibi(string sahip)
        {
            foreach (var p in _isaretciler.Values) if (p.Sahip == sahip) return p;
            return null;
        }

        // ------------------------------------------------------------ metin girişi
        TouchScreenKeyboard _klavye;
        string _alanId = "";
        readonly Dictionary<string, string> _alanlar = new Dictionary<string, string>();
        bool _klavyeAbone;

        string AlanDegeri(string id) => _alanlar.TryGetValue(id, out var v) ? v : "";

        void KlavyeGuncelle()
        {
            if (_alanId == "") return;
            if (_klavye != null)
            {
                _alanlar[_alanId] = _klavye.text;
                if (_klavye.status != TouchScreenKeyboard.Status.Visible) { _klavye = null; _alanId = ""; }
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (!_klavyeAbone) { kb.onTextInput += KlavyeYazi; _klavyeAbone = true; }
            if (kb.backspaceKey.wasPressedThisFrame && AlanDegeri(_alanId).Length > 0) _alanlar[_alanId] = AlanDegeri(_alanId).Substring(0, AlanDegeri(_alanId).Length - 1);
            if (kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) _alanId = "";
        }

        void KlavyeYazi(char c)
        {
            if (_alanId == "" || _klavye != null || char.IsControl(c)) return;
            _alanlar[_alanId] = AlanDegeri(_alanId) + c;
        }

        void Alan(Rect r, string id, string ipucu, bool gizli, TouchScreenKeyboardType tur = TouchScreenKeyboardType.Default)
        {
            bool odak = _alanId == id;
            Kutu(r, CelikAcik, 12f);
            Cerceve(r, odak ? Kehribar : CelikCizgi, 12f, 2f);
            string v = AlanDegeri(id);
            string goster = v.Length == 0 ? ipucu : gizli ? new string('•', v.Length) : v;
            Yaz(new Rect(r.x + 20, r.y, r.width - 40, r.height), goster + (odak && Time.unscaledTime % 1f < 0.5f ? "|" : ""), 30, v.Length == 0 ? Soluk : Metin, TextAnchor.MiddleLeft, _govde);
            if (Tik(r))
            {
                _alanId = id;
                if (TouchScreenKeyboard.isSupported) _klavye = TouchScreenKeyboard.Open(v, tur, false, false, gizli);
            }
        }

        // ------------------------------------------------------------ çizim yardımcıları
        Font _baslik, _govde, _mono;
        Texture2D _vinyet, _gradyan, _gradyanUst, _gradyanYatay;
        readonly GUIStyle _stil = new GUIStyle();
        readonly GUIContent _icerik = new GUIContent();
        string _toast = "";
        float _toastZaman = -10f;
        bool _ofisIpucuGizle;

        void Toast(string s) { _toast = s; _toastZaman = Time.unscaledTime + 3.5f; }

        void Hazirla()
        {
            if (_baslik != null) return;
            _baslik = varliklar.baslikFont != null ? varliklar.baslikFont : GUI.skin.font;
            _govde = varliklar.govdeFont != null ? varliklar.govdeFont : GUI.skin.font;
            _mono = varliklar.monoFont != null ? varliklar.monoFont : _govde;
            _vinyet = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f;
                    float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                    _vinyet.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.25f, d))));
                }
            _vinyet.Apply();
            _gradyan = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) _gradyan.SetPixel(0, y, new Color(1, 1, 1, y / 63f));
            _gradyan.Apply();
            _gradyanUst = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++) _gradyanUst.SetPixel(0, y, new Color(1, 1, 1, y / 63f));
            _gradyanUst.Apply();
            _gradyanYatay = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) _gradyanYatay.SetPixel(x, 0, new Color(1, 1, 1, 1f - x / 63f));
            _gradyanYatay.Apply();
        }

        void Kutu(Rect r, Color c, float yaricap = 0f)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, yaricap);
        }

        void Cerceve(Rect r, Color c, float yaricap, float kalinlik)
        {
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, kalinlik, yaricap);
        }

        void Daire(Vector2 m, float yaricap, Color c) => Kutu(new Rect(m.x - yaricap, m.y - yaricap, yaricap * 2, yaricap * 2), c, yaricap);
        void Halka(Vector2 m, float yaricap, Color c, float kalinlik) => Cerceve(new Rect(m.x - yaricap, m.y - yaricap, yaricap * 2, yaricap * 2), c, yaricap, kalinlik);

        void Yaz(Rect r, string s, int boy, Color c, TextAnchor hiza = TextAnchor.UpperLeft, Font f = null, bool sar = false)
        {
            _stil.font = f ?? _govde;
            _stil.fontSize = boy;
            _stil.normal.textColor = c;
            _stil.alignment = hiza;
            _stil.wordWrap = sar;
            _stil.richText = true;
            _stil.clipping = TextClipping.Clip;
            _icerik.text = s;
            GUI.Label(r, _icerik, _stil);
        }

        float Yukseklik(string s, int boy, float en, Font f = null)
        {
            _stil.font = f ?? _govde;
            _stil.fontSize = boy;
            _stil.wordWrap = true;
            _stil.richText = true;
            _icerik.text = s;
            return _stil.CalcHeight(_icerik, en);
        }

        void Ikon(Rect r, Texture t, Color? c = null)
        {
            if (t == null) return;
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0f, c ?? Color.white, 0f, 0f);
        }

        Texture IkonTur(int i) => IkonAl(i);
        Texture IkonYak(int i) => IkonAl(5 + i);
        Texture IkonEnerji(int i) => IkonAl(10 + i);
        Texture IkonAl(int i) => varliklar.ikonlar != null && i < varliklar.ikonlar.Length ? varliklar.ikonlar[i] : null;
        Texture YaratikPortre(int i) => varliklar.yaratikPortreleri != null && i >= 0 && i < varliklar.yaratikPortreleri.Length ? varliklar.yaratikPortreleri[i] : null;
        Texture SlotIkon(Slot s) => !s.Dolu ? null : s.Yakalama ? IkonYak(s.Alet) : IkonTur(s.Alet);

        /// <summary>Etiketli dikdörtgen tuş. birincil: kehribar dolgulu.</summary>
        bool Tus(Rect r, string etiket, bool birincil = false, bool etkin = true, int boy = 30)
        {
            bool bas = etkin && Basili(r);
            Color zemin = !etkin ? new Color(0.12f, 0.14f, 0.16f, 0.8f) : birincil ? (bas ? new Color(0.8f, 0.58f, 0.2f) : Kehribar) : (bas ? CelikCizgi : CelikAcik);
            Kutu(r, zemin, 14f);
            if (!birincil) Cerceve(r, etkin ? PirincSoluk : CelikCizgi, 14f, 2f);
            Yaz(r, etiket, boy, !etkin ? Soluk : birincil ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            return etkin && Tik(r);
        }

        void Baslik(Rect r, string s, int boy = 26)
        {
            Yaz(r, s, boy, Pirinc, TextAnchor.UpperLeft, _mono);
        }

        // ------------------------------------------------------------ ana çizim
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            Hazirla();
            _s = Screen.height / H;
            var sars = Vector2.zero;
            if (_ekran == Ekran.Tur && tur.Sarsinti > 0.01f)
                sars = UnityEngine.Random.insideUnitCircle * tur.Sarsinti * 14f;
            GUI.matrix = Matrix4x4.TRS(new Vector3(sars.x * _s, sars.y * _s, 0f), Quaternion.identity, new Vector3(_s, _s, 1f));
            _girdi = _katman == Katman.Yok;

            switch (_ekran)
            {
                case Ekran.Baglanti: BaglantiEkrani(); break;
                case Ekran.Tanitim: TanitimEkrani(); break;
                case Ekran.Ofis: OfisEkrani(); break;
                case Ekran.Tur: TurEkrani(); break;
                case Ekran.Rapor: RaporEkrani(); break;
                case Ekran.Son: SonEkrani(); break;
            }

            _girdi = true;
            switch (_katman)
            {
                case Katman.Defter: DefterKatmani(); break;
                case Katman.Menu: MenuKatmani(); break;
                case Katman.Kapi: KapiKatmani(); break;
                case Katman.Wifi: WifiKatmani(); break;
                case Katman.Onay: OnayKatmani(); break;
            }

            if (Time.unscaledTime < _toastZaman && _toast != "")
            {
                float en = Mathf.Min(920f, W - 200f);
                var r = new Rect((W - en) * 0.5f, H - 140f, en, 68f);
                Kutu(r, new Color(0.06f, 0.07f, 0.08f, 0.92f), 34f);
                Cerceve(r, PirincSoluk, 34f, 1.5f);
                Yaz(r, _toast, 26, Metin, TextAnchor.MiddleCenter, _govde);
            }
        }

        void YumusakPerde(float koyuluk = 0.55f)
        {
            Kutu(new Rect(0, 0, W, H), new Color(0.04f, 0.05f, 0.06f, koyuluk));
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.55f), 0f, 0f);
        }

        // ------------------------------------------------------------ açılış & bağlantı ekranı (3B ofis arkada canlı)
        void BaglantiEkrani()
        {
            // Sol tarafa yumuşak geçişli karanlık perde: yazı net, 3B ofis sağda canlı görünür
            GUI.DrawTexture(new Rect(0, 0, W * 0.74f, H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.04f, 0.05f, 0.06f, 0.96f), 0f, 0f);
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.45f), 0f, 0f);

            float x = _solBosluk + 72f;
            bool bagli = RobotBagli;
            bool wifiYok = Application.isMobilePlatform && Application.internetReachability != NetworkReachability.ReachableViaLocalAreaNetwork;
            var st = _panel.Status;
            bool kurulumModu = bagli && st != null && st.mod == "kurulum";
            float gecen = Time.unscaledTime - _aramaBaslangic;
            bool bulunamadi = !bagli && !wifiYok && gecen > 6f;

            // Başlık: sade, net, yüksek okunurluklu marka kimliği
            Yaz(new Rect(x - 4, 152, 920, 126), "STILLHOUSE INC.", 116, Metin, TextAnchor.MiddleLeft, _baslik);
            Kutu(new Rect(x, 286, 120, 3), Pirinc, 1.5f);

            // Durum satırı
            Color nokta = wifiYok ? Bakir : kurulumModu ? Kehribar : bagli ? Yesil : (bulunamadi ? Pirinc : Kehribar);
            float nabiz = bagli ? 1f : (0.45f + 0.55f * Mathf.Sin(Time.unscaledTime * 3.8f));
            Daire(new Vector2(x + 12, 360), 10f, new Color(nokta.r, nokta.g, nokta.b, nabiz));

            string baslikDurum = wifiYok
                ? "Wi-Fi bağlantısı kapalı"
                : kurulumModu
                    ? "Robot kurulum ağı hazır"
                    : bagli
                        ? "Robot bağlı"
                        : _agGecisHedef != ""
                            ? $"'{_agGecisHedef}' ağı bekleniyor…"
                            : bulunamadi
                                ? "Robot bulunamadı"
                                : "Robot aranıyor…";
            Yaz(new Rect(x + 38, 328, 760, 62), baslikDurum, 44, Metin, TextAnchor.MiddleLeft, _baslik);

            string aciklama = wifiYok
                ? "Telefonunun Wi-Fi bağlantısını açıp ev ağına ya da robotun ağına bağlan."
                : kurulumModu
                    ? "Robotun gördüğü Wi-Fi ağlarını seçip kaydedebilir, ardından bağlanabilirsin."
                    : bagli
                        ? (!string.IsNullOrEmpty(st?.ag) ? $"Bağlı Wi-Fi: {st.ag}" : "Oyun için hazır.")
                        : _agGecisHedef != ""
                            ? $"Telefonunu da '{_agGecisHedef}' ağına bağla. Bağlandığında oyun otomatik açılır."
                            : bulunamadi
                                ? "Robot açık ve yeni bir yerdeyse kendi Wi-Fi ağını yayar. Telefonun Wi-Fi ayarlarından robotun ağına bağlanıp geri dön."
                                : "Aynı Wi-Fi ağında robot bulunursa oyun otomatik açılacak.";
            Yaz(new Rect(x, 404, 700, 122), aciklama, 30, new Color(0.90f, 0.89f, 0.86f), TextAnchor.UpperLeft, _govde, true);

            if (_robotKapatildi != "")
                Yaz(new Rect(x, 522, 700, 44), _robotKapatildi, 24, Kehribar, TextAnchor.MiddleLeft, _govde, true);

            // Ana eylem tuşları (duruma göre tek net adım)
            float by = 588f;
            if (wifiYok)
            {
                if (Tus(new Rect(x, by, 440, 82), "WI-FI AYARLARINI AÇ", true, true, 30)) WifiAyarlariniAc();
            }
            else if (kurulumModu)
            {
                if (Tus(new Rect(x, by, 440, 82), "WI-FI AĞI SEÇ", true, true, 32)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bagli)
            {
                if (Tus(new Rect(x, by, 340, 82), "OFİSE GİR", true, true, 32)) RobotlaOyna();
                if (Tus(new Rect(x + 360, by, 250, 82), "WI-FI AYARLARI", false, true, 26)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bulunamadi || _agGecisHedef != "")
            {
                if (Tus(new Rect(x, by, 410, 82), "ROBOT AĞINA BAĞLAN", true, true, 30)) WifiAyarlariniAc();
                if (Tus(new Rect(x + 430, by, 240, 82), "TEKRAR ARA", false, true, 26))
                {
                    _aramaBaslangic = Time.unscaledTime;
                    _robotKapatildi = "";
                    link?.FindRobot();
                }
            }
            else
            {
                // İlk 6 saniyede sessiz arama çubuğu
                var cb = new Rect(x, by + 26, 360, 6);
                Kutu(cb, new Color(1, 1, 1, 0.14f), 3f);
                float p = (Time.unscaledTime * 0.7f) % 1f;
                Kutu(new Rect(cb.x + cb.width * p * 0.65f, cb.y, cb.width * 0.35f, cb.height), Pirinc, 3f);
                if (Tus(new Rect(x, by + 62, 340, 64), "ROBOT AĞINA BAĞLAN", false, true, 24)) WifiAyarlariniAc();
            }

            // Sağ alt: göze batmayan sade "Kayıtla Dene" hapı (PC ve robotsuz deneme için)
            float sx = W - _sagBosluk - 28f;
            if (_kayitVar)
            {
                var kr = new Rect(sx - 230, H - 96, 230, 56);
                Kutu(kr, new Color(0.06f, 0.08f, 0.09f, 0.72f), 28f);
                Cerceve(kr, new Color(0.79f, 0.63f, 0.35f, 0.35f), 28f, 1.5f);
                Yaz(kr, "Kayıtla Dene  ›", 24, Soluk, TextAnchor.MiddleCenter, _govde);
                if (Tik(kr)) RobotsuzOyna();
            }
            if (bagli)
            {
                var kp = new Rect(sx - (_kayitVar ? 470 : 220), H - 96, 220, 56);
                if (Tus(kp, "ROBOTU KAPAT", false, true, 22))
                    Onayla("Robot kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
            }
        }

        // ------------------------------------------------------------ sinematik tanıtım (ilk giriş)
        static readonly (string baslik, string metin)[] TanitimSahneleri =
        {
            ("STILLHOUSE INC.", "Sıradan evlerin görünmeyen kiracılarını inceliyoruz."),
            ("SAHA ROBOTU", "Sen ofistesin. Karanlık odalara bu küçük robot girer."),
            ("TESPİT VE MUHAFAZA", "İpuçlarını topla, türü deftere işle ve batarya bitmeden Kapı'ya dön."),
            ("İLK GÜNÜN", "Masan hazır. Bilgisayardan ilk görevini açabilirsin."),
        };

        void TanitimEkrani()
        {
            float gecen = Time.unscaledTime - _tanitimBaslangic;
            float oran = Mathf.Clamp01(gecen / TanitimSuresi);

            // Sinema bantları (üst & alt)
            Kutu(new Rect(0, 0, W, 76), new Color(0.02f, 0.03f, 0.03f, 0.96f));
            Kutu(new Rect(0, H - 94, W, 94), new Color(0.02f, 0.03f, 0.03f, 0.96f));
            GUI.DrawTexture(new Rect(0, H - 310, W, 216), _gradyan, ScaleMode.StretchToFill, true, 0f, new Color(0.02f, 0.03f, 0.03f, 0.78f), 0f, 0f);

            int idx = Mathf.Clamp(Mathf.FloorToInt(oran * TanitimSahneleri.Length), 0, TanitimSahneleri.Length - 1);
            float dilim = TanitimSuresi / TanitimSahneleri.Length;
            float icZaman = gecen - idx * dilim;
            float alfa = Mathf.Clamp01(icZaman / 0.55f) * Mathf.Clamp01((dilim - icZaman) / 0.45f);
            if (_otomatik) alfa = 1f;

            var (b, m) = TanitimSahneleri[idx];
            Yaz(new Rect(140, H - 252, W - 280, 38), b, 24, new Color(Pirinc.r, Pirinc.g, Pirinc.b, alfa), TextAnchor.MiddleCenter, _mono);
            Yaz(new Rect(140, H - 208, W - 280, 90), m, 44, new Color(Metin.r, Metin.g, Metin.b, alfa), TextAnchor.MiddleCenter, _baslik, true);

            // İnce ilerleme çizgisi
            Kutu(new Rect(0, H - 94, W * oran, 3), Pirinc);

            // Sağ alt: tek dokunuşla geç
            var gec = new Rect(W - _sagBosluk - 190, H - 72, 166, 50);
            Kutu(gec, new Color(1, 1, 1, 0.08f), 25f);
            Cerceve(gec, PirincSoluk, 25f, 1.5f);
            Yaz(gec, "Geç  ›", 25, Metin, TextAnchor.MiddleCenter, _govde);
            if (Tik(gec)) TanitimiBitir();
        }

        void Onayla(string baslik, string metin, string tus, Action eylem)
        {
            _onayBaslik = baslik; _onayMetin = metin; _onayTus = tus; _onayEylem = eylem;
            _katman = Katman.Onay;
        }

        // ------------------------------------------------------------ katman ortak
        Rect KatmanKutusu(float en, float boy, string baslik)
        {
            Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.80f));
            var r = new Rect((W - en) * 0.5f, (H - boy) * 0.5f, en, boy);
            Kutu(r, Celik, 24f);
            Cerceve(r, PirincSoluk, 24f, 2f);
            Kutu(new Rect(r.x + 36, r.y + 84, r.width - 72, 2), CelikCizgi);
            Yaz(new Rect(r.x + 36, r.y + 22, r.width - 200, 56), baslik, 40, Metin, TextAnchor.MiddleLeft, _baslik);
            if (Tus(new Rect(r.xMax - 134, r.y + 24, 104, 50), "KAPAT", false, true, 22)) { _katman = Katman.Yok; _alanId = ""; }
            return r;
        }

        void OnayKatmani()
        {
            var r = KatmanKutusu(900, 420, _onayBaslik);
            Yaz(new Rect(r.x + 36, r.y + 112, r.width - 72, 166), _onayMetin, 29, Metin, TextAnchor.UpperLeft, _govde, true);
            if (Tus(new Rect(r.x + 36, r.yMax - 108, 380, 74), "VAZGEÇ")) _katman = Katman.Yok;
            if (Tus(new Rect(r.xMax - 416, r.yMax - 108, 380, 74), _onayTus, true)) { _katman = Katman.Yok; _onayEylem?.Invoke(); }
        }

        string _secilenAg = "";

        static readonly ARaki.Net.PanelStatus.Network[] DemoAglar =
        {
            new ARaki.Net.PanelStatus.Network { ssid = "Ev-WiFi", sinyal = 88, guvenlik = "WPA2", kayitli = true },
            new ARaki.Net.PanelStatus.Network { ssid = "Misafir-5G", sinyal = 71, guvenlik = "WPA2", kayitli = false },
            new ARaki.Net.PanelStatus.Network { ssid = "Atolye-WiFi", sinyal = 56, guvenlik = "WPA2", kayitli = false },
            new ARaki.Net.PanelStatus.Network { ssid = "EDUROAM", sinyal = 48, guvenlik = "WPA2 802.1X", kayitli = true, kurumsal = true },
        };

        void WifiKatmani()
        {
            var st = _panel.Status;
            bool demo = _demoWifiKurulum && st == null;
            bool kurulumModu = demo || (st != null && st.mod == "kurulum");
            var r = KatmanKutusu(1400, 880, kurulumModu ? "Wi-Fi Kurulumu" : "Wi-Fi Ayarları");
            float y = r.y + 104;

            // Kısa, sade açıklama (teknik terim yok)
            string ozet = demo
                ? "Robotun gördüğü Wi-Fi ağları aşağıda. İstediğin ağları kaydedip sonra bağlanabilirsin."
                : st == null
                    ? (_panel.Error != "" ? _panel.Error : "Yakındaki Wi-Fi ağları okunuyor…")
                    : kurulumModu
                        ? "Robotun gördüğü Wi-Fi ağlarını seç, şifresini girip kaydet. İstediğin kadar ağ ekleyebilirsin."
                        : st.mod == "baglaniyor"
                            ? $"Robot '{st.son_deneme}' ağına bağlanıyor…"
                            : $"Bağlı Wi-Fi: <b>{(string.IsNullOrEmpty(st.ag) ? "Yok" : st.ag)}</b>";
            Yaz(new Rect(r.x + 36, y, r.width - 320, 44), ozet, 26, kurulumModu ? Kehribar : Metin, TextAnchor.MiddleLeft, _govde);

            if (!kurulumModu && Tus(new Rect(r.xMax - 256, y - 4, 220, 52), _panel.Scanning ? "TARANIYOR…" : "AĞLARI YENİLE", false, !_panel.Scanning && RobotBagli, 22))
                StartCoroutine(_panel.Scan(link.Host));
            y += 58;

            if (!string.IsNullOrEmpty(st?.son_hata))
            {
                Kutu(new Rect(r.x + 36, y, r.width - 72, 48), new Color(0.77f, 0.33f, 0.23f, 0.18f), 10f);
                Yaz(new Rect(r.x + 52, y, r.width - 104, 48), st.son_hata, 23, Bakir, TextAnchor.MiddleLeft, _govde);
                y += 58;
            }
            else if (_panelMesaj != "")
            {
                Kutu(new Rect(r.x + 36, y, r.width - 72, 48), new Color(0.95f, 0.71f, 0.27f, 0.14f), 10f);
                Yaz(new Rect(r.x + 52, y, r.width - 104, 48), _panelMesaj, 23, Kehribar, TextAnchor.MiddleLeft, _govde);
                y += 58;
            }

            var aglar = demo ? DemoAglar : st?.aglar;
            if (demo && _secilenAg == "") _secilenAg = "Ev-WiFi";
            float listeEn = 640f;
            if (aglar != null && aglar.Length > 0)
            {
                int n = Mathf.Min(aglar.Length, 9);
                for (int i = 0; i < n; i++)
                {
                    var a = aglar[i];
                    var sr = new Rect(r.x + 36, y + i * 66, listeEn, 58);
                    bool sec = _secilenAg == a.ssid;
                    bool bagliAg = !demo && st != null && st.ag == a.ssid && !kurulumModu;
                    bool kayitli = a.kayitli || _kaydedilenAglar.ContainsKey(a.ssid);
                    Kutu(sr, sec ? CelikCizgi : CelikAcik, 14f);
                    if (bagliAg) Kutu(new Rect(sr.x, sr.y + 10, 5, sr.height - 20), Yesil, 2.5f);
                    else if (sec) Cerceve(sr, Kehribar, 14f, 2f);
                    Yaz(new Rect(sr.x + 22, sr.y, 350, sr.height), a.ssid, 28, Metin, TextAnchor.MiddleLeft, _govde);
                    string etiket = bagliAg ? "Bağlı" : kayitli ? "Kayıtlı" : (string.IsNullOrEmpty(a.guvenlik) || a.guvenlik == "--" ? "Açık" : "");
                    if (etiket != "")
                        Yaz(new Rect(sr.x + 360, sr.y, 195, sr.height), etiket, 20, bagliAg ? Yesil : kayitli ? Pirinc : Soluk, TextAnchor.MiddleRight, _mono);
                    SinyalCubugu(new Rect(sr.xMax - 60, sr.y + 16, 42, 26), a.sinyal / 100f);
                    if (Tik(sr)) { _secilenAg = a.ssid; _alanlar["sifre"] = ""; _sifreGoster = false; }
                }
            }
            else if (st != null)
            {
                Yaz(new Rect(r.x + 36, y + 40, listeEn, 64), "Yakında Wi-Fi ağı görünmüyor.", 26, Soluk, TextAnchor.MiddleLeft, _govde);
            }

            // Sağ kart: seçili ağ için Kaydet (birden fazla ağ) ve Onaylı Bağlan
            var sag = new Rect(r.x + 36 + listeEn + 32, y, r.width - listeEn - 104, 490);
            Kutu(sag, CelikAcik, 18f);
            Cerceve(sag, PirincSoluk, 18f, 1.5f);

            var secili = aglar != null && _secilenAg != "" ? Array.Find(aglar, g => g.ssid == _secilenAg) : null;
            if (secili != null)
            {
                bool kayitli = secili.kayitli || _kaydedilenAglar.ContainsKey(secili.ssid);
                bool acikAg = string.IsNullOrEmpty(secili.guvenlik) || secili.guvenlik == "--";
                bool sifreGerek = !kayitli && !acikAg;
                bool zatenBagli = !demo && !kurulumModu && st != null && st.ag == secili.ssid;

                Yaz(new Rect(sag.x + 28, sag.y + 24, sag.width - 56, 48), secili.ssid, 38, Metin, TextAnchor.MiddleLeft, _baslik);
                if (secili.kurumsal && !kayitli)
                {
                    Yaz(new Rect(sag.x + 28, sag.y + 92, sag.width - 56, 150),
                        "Bu ağ kullanıcı adı gerektiriyor. Ev veya telefon Wi-Fi ağı seçebilirsin.", 25, Soluk, TextAnchor.UpperLeft, _govde, true);
                }
                else
                {
                    if (sifreGerek)
                    {
                        Yaz(new Rect(sag.x + 28, sag.y + 84, sag.width - 56, 36), "Wi-Fi şifresi", 22, Soluk, TextAnchor.MiddleLeft, _govde);
                        Alan(new Rect(sag.x + 28, sag.y + 124, sag.width - 184, 72), "sifre", "Şifreyi yaz", !_sifreGoster);
                        if (Tus(new Rect(sag.xMax - 144, sag.y + 124, 116, 72), _sifreGoster ? "GİZLE" : "GÖSTER", false, true, 20))
                            _sifreGoster = !_sifreGoster;
                        Yaz(new Rect(sag.x + 28, sag.y + 214, sag.width - 56, 74),
                            "Önce Kaydet deyip başka ağlar da ekleyebilirsin. Hazır olunca Bağlan'a bas.", 23, Soluk, TextAnchor.UpperLeft, _govde, true);
                    }
                    else
                    {
                        Yaz(new Rect(sag.x + 28, sag.y + 96, sag.width - 56, 110),
                            kayitli
                                ? "Bu Wi-Fi kayıtlı. Bağlan dediğinde robot bu ağa geçer ve bundan sonra kendiliğinden bağlanır."
                                : "Şifresiz Wi-Fi ağı. Kaydedebilir ya da hemen bağlanabilirsin.",
                            25, Soluk, TextAnchor.UpperLeft, _govde, true);
                    }

                    string girilenSifre = AlanDegeri("sifre");
                    bool sifreTamam = !sifreGerek || girilenSifre.Length >= 8;

                    // 1) Kaydet tuşu (kurulumdan çıkmadan birden fazla ağ kaydetmek için)
                    if (!kayitli && Tus(new Rect(sag.x + 28, sag.yMax - 196, sag.width - 56, 70), "KAYDET", false, sifreTamam && !demo, 28))
                    {
                        AgKaydet(secili.ssid, sifreGerek ? girilenSifre : "");
                        _alanlar["sifre"] = "";
                        _alanId = "";
                    }

                    // 2) Bağlan tuşu -> her zaman onay penceresi açar!
                    string baglanEtiket = zatenBagli ? "ZATEN BU AĞDA" : "BAĞLAN";
                    bool baglanEtkin = (kayitli || sifreTamam) && !zatenBagli;
                    if (Tus(new Rect(sag.x + 28, sag.yMax - 108, sag.width - 56, 80), baglanEtiket, true, baglanEtkin, 32) && !demo)
                    {
                        string hedef = secili.ssid;
                        string sifre = sifreGerek ? girilenSifre : "";
                        Onayla("Bu Wi-Fi'a bağlanmak istiyor musun?",
                            $"Robot '{hedef}' ağına geçecek ve kendi kurulum ağını kapatacak.\nTelefonunu da '{hedef}' ağına bağladığında oyun kendiliğinden açılır.",
                            "EVET, BAĞLAN", () => AgaBaglan(hedef, sifre));
                    }
                }
            }
            else
            {
                Yaz(new Rect(sag.x + 28, sag.y + 36, sag.width - 56, 220),
                    "Soldan bir Wi-Fi ağı seç.\n\n• İstediğin kadar Wi-Fi kaydedebilirsin.\n• Bağlan deyince robot o ağa geçer ve bir daha kurulum ağı açmaz.",
                    25, Soluk, TextAnchor.UpperLeft, _govde, true);
            }

            // Alt sade ek işlemler (kurulum modunda gereksiz kalabalık yapmaz)
            if (!kurulumModu && !demo)
            {
                float altY = r.yMax - 82;
                if (Tus(new Rect(r.x + 36, altY, 270, 56), "BAŞKA AĞA GEÇ", false, RobotBagli, 22))
                    Onayla("Yeni Wi-Fi ağına geçilsin mi?", "Robot kendi kurulum ağını açar. Telefonu o ağa bağlayınca yeni Wi-Fi seçebilirsin.", "GEÇ", KurulumModunaAl);
                if (Tus(new Rect(r.x + 324, altY, 270, 56), "ROBOTU YENİDEN BAŞLAT", false, RobotBagli, 21))
                    Onayla("Robot yeniden başlasın mı?", "Robot yeniden başlar ve açılınca kendiliğinden bağlanır.", "BAŞLAT", RobotuYenidenBaslat);
            }
        }

        static string RobotPanelClientJson(string ssid, string sifre) => ARaki.Net.RobotPanelClient.Json("ssid", ssid, "sifre", sifre);

        void SinyalCubugu(Rect r, float g)
        {
            for (int i = 0; i < 4; i++)
            {
                float h = r.height * (0.35f + 0.65f * i / 3f);
                var c = g >= (i + 0.5f) / 4f ? Metin : new Color(1, 1, 1, 0.18f);
                Kutu(new Rect(r.x + i * (r.width / 4f), r.yMax - h, r.width / 4f - 3f, h), c, 2f);
            }
        }

        // ------------------------------------------------------------ gerçek 3B etkileşimli ofis (sol menü yok!)
        static readonly (Sekme s, string ogeAd, string etiket, string baslik)[] OfisOgeleri =
        {
            (Sekme.Isler,    "Isler",    "Bilgisayar",      "STILLHOUSE TERMİNAL"),
            (Sekme.Kitap,    "Kitap",    "Saha Kitabı",     "SAHA KİTABI"),
            (Sekme.Tedarik,  "Tedarik",  "Tedarik",         "TEDARİK KATALOĞU"),
            (Sekme.Posta,    "Posta",    "Posta",           "GELEN POSTALAR"),
            (Sekme.Robot,    "Robot",    "Robot Standı",    "ROBOT STANDI"),
            (Sekme.Raporlar, "Raporlar", "Raporlar",        "DOSYA DOLABI · RAPORLAR"),
            (Sekme.Belge,    "Belge",    "Çalışan Belgesi", "ÇALIŞAN BELGESİ"),
        };

        void OfisEkrani()
        {
            var v = Ilerleme.V;
            // Üst ince geçişli şerit: en üst koyu okunaklı, aşağı doğru tamamen şeffaf
            GUI.DrawTexture(new Rect(0, 0, W, 118), _gradyanUst, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.90f), 0f, 0f);
            float x0 = _solBosluk + 28f;
            float sx = W - _sagBosluk - 28f;

            Yaz(new Rect(x0, 22, 420, 56), "STILLHOUSE INC.", 44, Metin, TextAnchor.MiddleLeft, _baslik);
            // Minik robot durum hapı
            var rHap = new Rect(x0 + 324, 30, 210, 40);
            Kutu(rHap, new Color(0.05f, 0.07f, 0.08f, 0.70f), 20f);
            Cerceve(rHap, new Color(1, 1, 1, 0.14f), 20f, 1.2f);
            Color hn = _robotlu ? (RobotBagli ? Yesil : Bakir) : Pirinc;
            Daire(new Vector2(rHap.x + 22, rHap.center.y), 6f, hn);
            Yaz(new Rect(rHap.x + 36, rHap.y, rHap.width - 44, rHap.height), _robotlu ? (RobotBagli ? "Robot bağlı" : "Bağlantı yok") : "Kayıt modu", 20, Metin, TextAnchor.MiddleLeft, _govde);
            if (Tik(rHap)) BaglantiyaDon();

            // Sağ üst: Seviye + Bakiye
            Yaz(new Rect(sx - 230, 18, 230, 44), $"{v.Para} $", 40, Kehribar, TextAnchor.MiddleRight, _mono);
            Yaz(new Rect(sx - 500, 18, 240, 36), $"SEVİYE {Ilerleme.Seviye}", 30, Metin, TextAnchor.MiddleRight, _baslik);
            var tb = new Rect(sx - 460, 60, 200, 7);
            Kutu(tb, new Color(1, 1, 1, 0.14f), 3.5f);
            Kutu(new Rect(tb.x, tb.y, tb.width * Ilerleme.SeviyeIlerleme, tb.height), Pirinc, 3.5f);

            if (!_acikOge.HasValue)
            {
                // 3B ofisteki her eşyaya doğrudan dokunulabilir + üzerinde ince sade etiket hapı
                int okunmamis = Epostalar.Okunmamis();
                foreach (var (s, ogeAd, etiket, _) in OfisOgeleri)
                {
                    if (_ofis == null || !_ofis.EkranKutusu(ogeAd, _s, out var kutu, out var ust)) continue;
                    string yazi = s == Sekme.Isler ? $"{etiket}  ·  İş #{v.IsNo}" : etiket;
                    float hapEn = Mathf.Clamp(yazi.Length * 13.5f + 44f, 146f, 290f);
                    float px = Mathf.Clamp(ust.x - hapEn * 0.5f, _solBosluk + 12f, W - _sagBosluk - hapEn - 12f);
                    float py = Mathf.Clamp(ust.y - 46f, 108f, H - 140f);
                    var hap = new Rect(px, py, hapEn, 44f);

                    bool vurgu = s == Sekme.Isler;
                    Kutu(hap, new Color(0.05f, 0.06f, 0.07f, 0.80f), 22f);
                    Cerceve(hap, vurgu ? Kehribar : PirincSoluk, 22f, vurgu ? 2f : 1.5f);
                    Yaz(hap, yazi, 22, vurgu ? Kehribar : Metin, TextAnchor.MiddleCenter, _govde);

                    if (s == Sekme.Posta && okunmamis > 0)
                    {
                        var bm = new Vector2(hap.xMax - 4, hap.y + 4);
                        Daire(bm, 15f, Bakir);
                        Yaz(new Rect(bm.x - 15, bm.y - 15, 30, 30), okunmamis.ToString(), 18, Metin, TextAnchor.MiddleCenter, _mono);
                    }
                    if (Tik(hap) || Tik(kutu))
                    {
                        _ofisIpucuGizle = true;
                        OfisOgesiAc(s);
                        return;
                    }
                }

                // Alt orta: ilk bakışta minik yönlendirme (robot standını kapatmaz)
                if (!_ofisIpucuGizle)
                {
                    var ip = new Rect((W - 560f) * 0.5f, H - 76, 560, 44);
                    Kutu(ip, new Color(0.04f, 0.05f, 0.06f, 0.70f), 22f);
                    Yaz(ip, "Ofisteki eşyalara dokunarak inceleyebilirsin.", 22, Soluk, TextAnchor.MiddleCenter, _govde);
                }

                // Alt sağ: tek tıkla sıradaki göreve geç
                if (Tus(new Rect(sx - 320, H - 106, 320, 74), "SIRADAKİ GÖREV  ›", true, true, 30))
                {
                    _ofisIpucuGizle = true;
                    HazirligaGec();
                }
                return;
            }

            // Bir 3B eşya açıldı: arkada o eşyaya yakınlaşmış 3B kamera, önde tematik şık panel
            var aktif = _acikOge.Value;
            Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.56f));
            string panelBaslik = "";
            foreach (var o in OfisOgeleri) if (o.s == aktif) { panelBaslik = o.baslik; break; }

            var k = new Rect(_solBosluk + 48, 108, W - _solBosluk - _sagBosluk - 96, H - 148);
            bool crt = aktif == Sekme.Isler;
            bool kitap = aktif == Sekme.Kitap;
            Color zemin = crt ? new Color32(14, 21, 18, 245) : kitap ? new Color32(34, 27, 21, 245) : Celik;
            Color kenar = crt ? new Color32(108, 168, 124, 150) : PirincSoluk;
            Kutu(k, zemin, 24f);
            Cerceve(k, kenar, 24f, 2f);

            // Üst panel şeridi + Ofise Dön
            if (Tus(new Rect(k.x + 28, k.y + 20, 210, 52), "←  OFİSE DÖN", false, true, 24))
            {
                OfisOgesiKapat();
                return;
            }
            Yaz(new Rect(k.x + 258, k.y + 20, k.width - 300, 52), panelBaslik, 32, crt ? Yesil : Pirinc, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(k.x + 28, k.y + 84, k.width - 56, 1.5f), new Color(1, 1, 1, 0.10f));

            var ic = new Rect(k.x + 40, k.y + 104, k.width - 80, k.height - 134);
            switch (aktif)
            {
                case Sekme.Isler: if (_hazirlik) HazirlikSekmesi(ic); else IslerSekmesi(ic); break;
                case Sekme.Posta: PostaSekmesi(ic); break;
                case Sekme.Kitap: KitapSekmesi(ic); break;
                case Sekme.Raporlar: RaporlarSekmesi(ic); break;
                case Sekme.Tedarik: TedarikSekmesi(ic); break;
                case Sekme.Robot: RobotSekmesi(ic); break;
                case Sekme.Belge: BelgeSekmesi(ic); break;
            }
        }

        string IsTuru(TurAyari a)
        {
            if (a.Egitim) return "EĞİTİM TURU";
            if (a.SonIs) return "SON İŞ  ·  ANA KULE";
            if (a.Asama == OyunAsamasi.Sonsuz) return $"SÜREKLİ SÖZLEŞME  ·  ZORLUK {a.Zorluk}";
            return a.YakalamaIsi ? "YAKALAMA İŞİ" : "TESPİT İŞİ";
        }

        string IsAciklama(TurAyari a)
        {
            if (a.Egitim) return "İlk saha turun. Kapı'dan çık, bölgeyi Tılsım'la bul, mumu bırak ve yaratığın ısıya nasıl tepki verdiğini izle. Deftere işaretle, teşhis koy, Kapı'ya dön. Görev satırı her adımı söyler.";
            if (a.SonIs) return "Şirket ana sinyal kulesinin kalibre edilmesini istiyor. Kuleye git, KALİBRE tuşunu basılı tut, sonra Kapı'ya dön. Bundan sonrası sana kalmış.";
            if (a.YakalamaIsi) return "Yaratığın türünü belirle, kancaya doğru yakalama aletini tak ve ALETLER tuşunu basılı tutarak yakala. Yanlış alet robota zarar verir.";
            return "Bölgeyi bul, tür aletlerini bırak, tepkileri izle. Üç enerjiyi deftere işaretle ve türü teşhis et. Batarya bitmeden Kapı'ya dön.";
        }

        void IslerSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            var a = SiradakiIs();
            Baslik(new Rect(r.x, r.y, 600, 34), "SIRADAKİ İŞ");
            Yaz(new Rect(r.x, r.y + 40, r.width, 80), $"İş #{v.IsNo}", 72, Metin, TextAnchor.UpperLeft, _baslik);
            Yaz(new Rect(r.x + 4, r.y + 124, r.width, 40), Ilerleme.Adres(v.IsNo), 30, Soluk, TextAnchor.UpperLeft, _mono);
            var etiket = new Rect(r.x, r.y + 180, 520, 52);
            Kutu(etiket, a.YakalamaIsi || a.SonIs ? new Color(0.77f, 0.33f, 0.23f, 0.25f) : new Color(0.95f, 0.71f, 0.27f, 0.16f), 12f);
            Yaz(etiket, IsTuru(a), 26, a.YakalamaIsi || a.SonIs ? Bakir : Kehribar, TextAnchor.MiddleCenter, _mono);
            float en = Mathf.Min(r.width * 0.58f, 900f);
            Yaz(new Rect(r.x, r.y + 260, en, 260), IsAciklama(a), 30, Metin, TextAnchor.UpperLeft, _govde, true);

            // Sağda ödeme kartı
            var k = new Rect(r.x + en + 50, r.y + 40, r.width - en - 50, 420);
            if (k.width > 300)
            {
                Kutu(k, CelikAcik, 18f);
                Baslik(new Rect(k.x + 28, k.y + 24, k.width - 56, 30), "ÖDEME TABLOSU", 22);
                string[] satir =
                {
                    "Doğru teşhis|" + (a.Egitim ? 40 : 60),
                    "Yakalama|" + (a.YakalamaIsi ? "+90" : "—"),
                    "Fotoğraf (her biri)|+15",
                    "Portal|" + (Ilerleme.PortalUcreti == 0 ? "ücretsiz" : "-" + Ilerleme.PortalUcreti),
                    "Bozulursa sigorta|-" + Ilerleme.SigortaPrimi,
                };
                for (int i = 0; i < satir.Length; i++)
                {
                    var p = satir[i].Split('|');
                    float yy = k.y + 74 + i * 62;
                    Yaz(new Rect(k.x + 28, yy, k.width - 160, 50), p[0], 27, Soluk, TextAnchor.MiddleLeft, _govde);
                    Yaz(new Rect(k.xMax - 160, yy, 132, 50), p[1], 28, Metin, TextAnchor.MiddleRight, _mono);
                    if (i < satir.Length - 1) Kutu(new Rect(k.x + 28, yy + 56, k.width - 56, 1), CelikCizgi);
                }
            }

            string sonraki = Ilerleme.Seviye < Ilerleme.YakalamaSeviyesi ? $"Seviye {Ilerleme.YakalamaSeviyesi}'te yakalama işleri açılır." :
                             Ilerleme.Seviye < Ilerleme.TasmaSeviyesi ? $"Seviye {Ilerleme.TasmaSeviyesi}'da şirket yeni bir protokole geçiyor." : "";
            if (sonraki != "") Yaz(new Rect(r.x, r.yMax - 150, en, 40), sonraki, 24, Soluk, TextAnchor.UpperLeft, _govde);
            if (Tus(new Rect(r.x, r.yMax - 96, 420, 96), "HAZIRLAN", true, true, 40)) HazirligaGec();
        }

        void HazirlikSekmesi(Rect r)
        {
            var a = _isAyari;
            Baslik(new Rect(r.x, r.y, 900, 34), $"İŞ #{Ilerleme.V.IsNo}  ·  {IsTuru(a)}  ·  ROBOTA YÜKLE");
            Yaz(new Rect(r.x, r.y + 40, r.width, 40), "Robot üç eşya taşır. Dokunarak ekle ya da çıkar.", 27, Soluk, TextAnchor.UpperLeft, _govde);
            // 3 slot
            float sw = 230f;
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(r.x + i * (sw + 24), r.y + 96, sw, 150);
                Kutu(sr, CelikAcik, 18f);
                Cerceve(sr, _yukleme[i].Dolu ? (_yukleme[i].Yakalama ? Bakir : Kehribar) : CelikCizgi, 18f, 2f);
                if (_yukleme[i].Dolu)
                {
                    Ikon(new Rect(sr.x + (sw - 80) * 0.5f, sr.y + 16, 80, 80), SlotIkon(_yukleme[i]));
                    Yaz(new Rect(sr.x, sr.y + 104, sw, 36), _yukleme[i].Ad.ToUpperInvariant(), 24, Metin, TextAnchor.MiddleCenter, _baslik);
                    if (Tik(sr)) _yukleme[i] = default;
                }
                else Yaz(sr, "BOŞ", 26, Soluk, TextAnchor.MiddleCenter, _mono);
            }
            // seçenekler
            float y = r.y + 290;
            Baslik(new Rect(r.x, y, 600, 30), "TÜR ALETLERİ", 22);
            y += 40;
            float ke = Mathf.Min(220f, (r.width - 4 * 20) / 5f);
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 20), y, ke, 190), Slot.Tur((TurAleti)i), TurOyunu.TurIpucu((TurAleti)i));
            y += 214;
            if (a.YakalamaIsi)
            {
                Baslik(new Rect(r.x, y, 600, 30), "YAKALAMA ALETLERİ  ·  KANCAYA TAKILIR", 22);
                y += 40;
                for (int i = 0; i < 5; i++)
                    SecenekKarti(new Rect(r.x + i * (ke + 20), y, ke, 190), Slot.Yak((YakalamaAleti)i), TurOyunu.YakalamaIpucu((YakalamaAleti)i));
            }
            if (Tus(new Rect(r.xMax - 760, r.yMax - 90, 300, 90), "GERİ")) _hazirlik = false;
            if (Tus(new Rect(r.xMax - 430, r.yMax - 90, 430, 90), "KAPI'DAN GÖNDER", true, true, 36)) TuruBaslat();
        }

        void SecenekKarti(Rect r, Slot s, string ipucu)
        {
            bool yuklu = Array.Exists(_yukleme, y => y.Dolu && y.Yakalama == s.Yakalama && y.Alet == s.Alet);
            Kutu(r, yuklu ? CelikCizgi : CelikAcik, 16f);
            if (yuklu) Cerceve(r, s.Yakalama ? Bakir : Kehribar, 16f, 3f);
            Ikon(new Rect(r.x + (r.width - 70) * 0.5f, r.y + 14, 70, 70), SlotIkon(s));
            Yaz(new Rect(r.x, r.y + 88, r.width, 34), s.Ad.ToUpperInvariant(), 24, Metin, TextAnchor.MiddleCenter, _baslik);
            Yaz(new Rect(r.x + 10, r.y + 120, r.width - 20, 66), ipucu, 18, yuklu ? Metin : Soluk, TextAnchor.UpperCenter, _govde, true);
            if (Tik(r)) YuklemeDegistir(s);
        }

        string _okunanPosta = "";

        void PostaSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            float le = Mathf.Min(560f, r.width * 0.4f);
            Baslik(new Rect(r.x, r.y, le, 30), "GELEN KUTUSU");
            float y = r.y + 44;
            for (int i = v.Gelen.Count - 1; i >= 0 && y < r.yMax - 90; i--)
            {
                var e = Epostalar.Getir(v.Gelen[i]);
                if (e == null) continue;
                var sr = new Rect(r.x, y, le, 96);
                bool sec = _okunanPosta == e.Id;
                Kutu(sr, sec ? CelikCizgi : CelikAcik, 14f);
                bool okunmadi = !v.Okunan.Contains(e.Id);
                if (okunmadi) Daire(new Vector2(sr.x + 22, sr.y + 30), 7f, Kehribar);
                Yaz(new Rect(sr.x + 40, sr.y + 10, le - 60, 36), e.Kimden, 22, okunmadi ? Pirinc : Soluk, TextAnchor.MiddleLeft, _mono);
                Yaz(new Rect(sr.x + 40, sr.y + 44, le - 60, 42), string.IsNullOrEmpty(e.Konu) ? "(konu yok)" : e.Konu, 28, Metin, TextAnchor.MiddleLeft, okunmadi ? _baslik : _govde);
                if (Tik(sr)) { _okunanPosta = e.Id; if (okunmadi) { v.Okunan.Add(e.Id); Ilerleme.Kaydet(); } }
                y += 106;
            }
            var okuma = new Rect(r.x + le + 40, r.y, r.width - le - 40, r.height);
            var p = Epostalar.Getir(_okunanPosta);
            if (p == null) { Yaz(okuma, "Okumak için bir e-posta seç.", 28, Soluk, TextAnchor.MiddleCenter, _govde); return; }
            Kutu(okuma, Kagit, 10f);
            Yaz(new Rect(okuma.x + 40, okuma.y + 30, okuma.width - 80, 34), "FROM: " + p.Kimden, 22, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _mono);
            Yaz(new Rect(okuma.x + 40, okuma.y + 66, okuma.width - 80, 50), p.Konu, 36, Murekkep, TextAnchor.UpperLeft, _baslik);
            Kutu(new Rect(okuma.x + 40, okuma.y + 124, okuma.width - 80, 2), new Color(0, 0, 0, 0.15f));
            Yaz(new Rect(okuma.x + 40, okuma.y + 146, okuma.width - 80, okuma.height - 300), p.Metin, 27, Murekkep, TextAnchor.UpperLeft, _mono, true);
            if (p.Cevaplar != null && p.Cevaplar.Length >= 2)
            {
                if (v.Cevaplanan.Contains(p.Id))
                    Yaz(new Rect(okuma.x + 40, okuma.yMax - 80, okuma.width - 80, 50), "yanıt gönderildi", 24, new Color(0.4f, 0.36f, 0.3f), TextAnchor.MiddleLeft, _mono);
                else
                {
                    float be = (okuma.width - 100) * 0.5f;
                    for (int i = 0; i < 2; i++)
                    {
                        var br = new Rect(okuma.x + 40 + i * (be + 20), okuma.yMax - 110, be, 80);
                        Kutu(br, new Color(0, 0, 0, Basili(br) ? 0.25f : 0.12f), 12f);
                        Yaz(new Rect(br.x + 16, br.y, br.width - 32, br.height), p.Cevaplar[i], 24, Murekkep, TextAnchor.MiddleCenter, _mono, true);
                        if (Tik(br))
                        {
                            v.Cevaplanan.Add(p.Id);
                            if (i == 0) v.Op7Yakinlik++;
                            Ilerleme.Kaydet();
                            ses?.DaktiloTusCal();
                        }
                    }
                }
            }
        }

        int _kitapSayfa;
        float _kitapKaydir;

        void KitapSekmesi(Rect r)
        {
            if (_kitap == null || _kitap.Count == 0) { Yaz(r, "Saha Kitabı yüklenemedi.", 28, Soluk, TextAnchor.MiddleCenter); return; }
            float le = 360f;
            Baslik(new Rect(r.x, r.y, le, 30), "SAHA KİTABI");
            float y = r.y + 44;
            for (int i = 0; i < _kitap.Count && y < r.yMax - 50; i++)
            {
                var sr = new Rect(r.x, y, le, 56);
                bool sec = _kitapSayfa == i;
                if (sec) Kutu(sr, CelikCizgi, 10f);
                Yaz(new Rect(sr.x + 20, sr.y, le - 30, sr.height), _kitap[i].Baslik, 27, sec ? Metin : Soluk, TextAnchor.MiddleLeft, _baslik);
                if (Tik(sr)) { _kitapSayfa = i; _kitapKaydir = 0f; ses?.DefterAcildi(); }
                y += 60;
            }
            var s = _kitap[Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1)];
            var o = new Rect(r.x + le + 40, r.y, r.width - le - 40, r.height);
            Kutu(o, Kagit, 10f);
            var ic = new Rect(o.x + 44, o.y + 30, o.width - 88, o.height - 60);
            GUI.BeginClip(ic);
            float ky = -_kitapKaydir;
            var portre = YaratikPortre(_kitapSayfa);
            float ustEn = portre != null ? ic.width - 210f : ic.width;
            if (portre != null)
            {
                var pr = new Rect(ic.width - 190f, ky, 190f, 190f);
                Kutu(pr, new Color(0.12f, 0.14f, 0.16f, 0.10f), 14f);
                Ikon(new Rect(pr.x + 6, pr.y + 6, pr.width - 12, pr.height - 12), portre);
            }
            Yaz(new Rect(0, ky, ustEn, 60), s.Baslik, 50, Murekkep, TextAnchor.UpperLeft, _baslik);
            ky += 64;
            if (!string.IsNullOrEmpty(s.Koken))
            {
                float kh = Yukseklik(s.Koken, 24, ustEn, _mono);
                Yaz(new Rect(0, ky, ustEn, kh + 8), s.Koken, 24, new Color(0.45f, 0.38f, 0.28f), TextAnchor.UpperLeft, _mono, true);
                ky += kh + 14;
            }
            if (portre != null) ky = Mathf.Max(ky, -_kitapKaydir + 204f);
            float mh = Yukseklik(s.Metin, 27, ic.width);
            Yaz(new Rect(0, ky, ic.width, mh + 10), s.Metin, 27, Murekkep, TextAnchor.UpperLeft, _govde, true);
            float toplam = ky + _kitapKaydir + mh;
            GUI.EndClip();
            Kaydir(o, ref _kitapKaydir, toplam - ic.height + 40);
        }

        /// <summary>Parmakla sürükleyerek dikey kaydırma (sürüklenen dokunuş tık sayılmaz).</summary>
        void Kaydir(Rect r, ref float deger, float maks)
        {
            maks = Mathf.Max(0f, maks);
            foreach (var p in _isaretciler.Values)
            {
                if (p.Bitti || !r.Contains(p.Bas) || p.Sahip != null) continue;
                float onceki = _kaydirY.TryGetValue(p.Id, out var oy) && !p.Yeni ? oy : p.Bas.y;
                _kaydirY[p.Id] = p.Simdi.y;
                if ((p.Simdi - p.Bas).magnitude > 24f) deger = Mathf.Clamp(deger - (p.Simdi.y - onceki), 0f, maks);
            }
            var fare = Mouse.current;
            if (fare != null && _girdi)
            {
                var m = Sanal(fare.position.ReadValue());
                if (r.Contains(m)) deger = Mathf.Clamp(deger - fare.scroll.ReadValue().y * 0.5f, 0f, maks);
            }
            if (maks > 1f)
            {
                float oran = r.height / (r.height + maks);
                var cubuk = new Rect(r.xMax - 10, r.y + 10 + (r.height - 20) * (1f - oran) * (deger / maks), 5, (r.height - 20) * oran);
                Kutu(cubuk, new Color(0, 0, 0, 0.25f), 2.5f);
            }
        }

        readonly Dictionary<int, float> _kaydirY = new Dictionary<int, float>();
        void RaporlarSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            Baslik(new Rect(r.x, r.y, 600, 30), "SAHA RAPORLARI");
            if (v.Raporlar.Count == 0) { Yaz(r, "Henüz rapor yok. İlk işini tamamla.", 30, Soluk, TextAnchor.MiddleCenter); return; }
            float y = r.y + 50;
            foreach (var rp in v.Raporlar)
            {
                if (y > r.yMax - 100) break;
                var sr = new Rect(r.x, y, r.width, 92);
                Kutu(sr, CelikAcik, 14f);
                Yaz(new Rect(sr.x + 28, sr.y, 160, sr.height), $"#{rp.IsNo}", 40, Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sr.x + 170, sr.y + 12, 600, 36), rp.Adres, 26, Metin, TextAnchor.MiddleLeft, _govde);
                Yaz(new Rect(sr.x + 170, sr.y + 46, 600, 32), rp.Tarih, 20, Soluk, TextAnchor.MiddleLeft, _mono);
                string tes = rp.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)rp.Teshis).Ad : "teşhis yok";
                Yaz(new Rect(sr.x + 640, sr.y, 400, sr.height), tes, 28, rp.Dogru ? Yesil : Bakir, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sr.xMax - 228, sr.y, 200, sr.height), (rp.Net >= 0 ? "+" : "") + rp.Net + " $", 32, rp.Net >= 0 ? Kehribar : Bakir, TextAnchor.MiddleRight, _mono);
                if (Tik(sr)) RaporGoster(rp);
                y += 104;
            }
        }

        static readonly (string id, string ad, string aciklama, int fiyat)[] Tedarikler =
        {
            ("batarya", "Uzun ömürlü batarya", "Saha süresi 8 dakikadan 11 dakikaya çıkar.", 120),
            ("sessiz", "Sessiz dişli", "Motor sesi daha kısa mesafeden duyulur. Sese duyarlı yaratıklar geç fark eder.", 90),
            ("far", "Güçlü far", "Far ışığı daha uzağa ulaşır, karanlıkta daha çok görürsün.", 80),
            ("tampon", "Zırhlı tampon", "Robot bir darbeye daha dayanır.", 110),
        };

        void TedarikSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            Baslik(new Rect(r.x, r.y, 600, 30), "TEDARİK KATALOĞU");
            float ke = (r.width - 30) * 0.5f;
            for (int i = 0; i < Tedarikler.Length; i++)
            {
                var (id, ad, ac, fiyat) = Tedarikler[i];
                var k = new Rect(r.x + (i % 2) * (ke + 30), r.y + 50 + (i / 2) * 300, ke, 270);
                bool var_ = Ilerleme.Var(id);
                Kutu(k, CelikAcik, 18f);
                if (var_) Cerceve(k, Yesil, 18f, 2f);
                Yaz(new Rect(k.x + 32, k.y + 24, k.width - 64, 50), ad, 38, Metin, TextAnchor.UpperLeft, _baslik);
                Yaz(new Rect(k.x + 32, k.y + 80, k.width - 64, 100), ac, 26, Soluk, TextAnchor.UpperLeft, _govde, true);
                if (var_) Yaz(new Rect(k.x + 32, k.yMax - 80, k.width - 64, 56), "ROBOTTA TAKILI", 26, Yesil, TextAnchor.MiddleLeft, _mono);
                else if (Tus(new Rect(k.xMax - 292, k.yMax - 92, 260, 68), $"SATIN AL  {fiyat} $", true, v.Para >= fiyat, 26))
                {
                    v.Para -= fiyat;
                    v.Yukseltmeler.Add(id);
                    Ilerleme.Kaydet();
                    ses?.RaporDamgaCal();
                    Toast(ad + " robota takıldı.");
                }
            }
        }

        static readonly (string ad, string aciklama)[] OnSecenekleri =
        {
            ("KAPUT", "Robotun burnu ekranın altında, araba kaputu gibi. Nereye gittiğini hissettirir."),
            ("GİZLİ", "Ekranda robottan hiçbir şey yok, görüş tamamen açık. Kancadaki alet yine görünür."),
            ("KANCA UCU", "Yalnız ön kancanın pirinç ucu görünür. Yakalama aletini taktığında ucunda sallanır."),
        };

        void RobotSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            Baslik(new Rect(r.x, r.y, 900, 30), "ROBOT STANDI  ·  EKRANDA ROBOTUN ÖNÜ");
            Yaz(new Rect(r.x, r.y + 40, r.width, 40), "Sahada nasıl görüneceğini seç. Turdayken MENÜ'den de değiştirebilirsin.", 27, Soluk, TextAnchor.UpperLeft, _govde);
            float ke = (r.width - 60) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var k = new Rect(r.x + i * (ke + 30), r.y + 100, ke, 330);
                bool sec = v.RobotOnu == i;
                Kutu(k, sec ? CelikCizgi : CelikAcik, 18f);
                Cerceve(k, sec ? Kehribar : CelikCizgi, 18f, sec ? 3f : 2f);
                OnizlemeCiz(new Rect(k.x + 24, k.y + 24, k.width - 48, 140), i);
                Yaz(new Rect(k.x + 24, k.y + 178, k.width - 48, 44), OnSecenekleri[i].ad, 34, sec ? Kehribar : Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(k.x + 24, k.y + 224, k.width - 48, 100), OnSecenekleri[i].aciklama, 22, sec ? Metin : Soluk, TextAnchor.UpperLeft, _govde, true);
                if (Tik(k)) { v.RobotOnu = i; Ilerleme.Kaydet(); _robotOnu?.ModAyarla(i); }
            }
            // robot durumu ve eylemler (teknik jargonsuz)
            var b = new Rect(r.x, r.y + 462, r.width, 206);
            Kutu(b, CelikAcik, 18f);
            Baslik(new Rect(b.x + 30, b.y + 22, 600, 30), "ROBOT VE BAĞLANTI", 22);
            string d = _robotlu
                ? (RobotBagli ? (!string.IsNullOrEmpty(_panel.Status?.ag) ? $"Robot '{_panel.Status.ag}' ağına bağlı" : "Robot bağlı ve hazır") : "Robotla bağlantı kesildi")
                : "Kayıtlı saha turuyla deneme modu";
            Yaz(new Rect(b.x + 30, b.y + 62, b.width - 60, 44), d, 30, Metin, TextAnchor.MiddleLeft, _govde);
            float bx = b.x + 30, by = b.yMax - 82;
            if (Tus(new Rect(bx, by, 240, 60), "WI-FI AYARLARI", false, RobotBagli, 22)) { _katman = Katman.Wifi; WifiYenile(); }
            if (Tus(new Rect(bx + 258, by, 250, 60), "ODAYI SIFIRLA", false, true, 22))
                Onayla("Oda haritası sıfırlansın mı?", "Kayıtlı kule yerleri silinir. Yeni odada Kapı ve kuleler yeniden öğrenilir.", "SIFIRLA", () => { _aruco?.HaritayiSifirla(); Toast("Oda haritası sıfırlandı."); });
            if (Tus(new Rect(bx + 526, by, 240, 60), "TANITIMI İZLE", false, true, 22)) TanitimiBaslat();
            if (Tus(new Rect(bx + 784, by, 240, 60), "ROBOTU KAPAT", false, RobotBagli, 22))
                Onayla("Robot kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
        }

        /// <summary>Robot önü seçeneklerinin küçük şematik çizimi.</summary>
        void OnizlemeCiz(Rect r, int mod)
        {
            Kutu(r, new Color(0.05f, 0.06f, 0.07f, 1f), 10f);
            GUI.DrawTexture(new Rect(r.x, r.y + r.height * 0.45f, r.width, r.height * 0.55f), _gradyan, ScaleMode.StretchToFill, true, 0f, new Color(0.35f, 0.3f, 0.25f, 0.5f), 0f, 0f);
            if (mod == 0)
            {
                Kutu(new Rect(r.x + r.width * 0.18f, r.yMax - r.height * 0.2f, r.width * 0.64f, r.height * 0.2f + 2), new Color(0.25f, 0.22f, 0.2f), 18f);
                Kutu(new Rect(r.x + r.width * 0.3f, r.yMax - r.height * 0.2f + 6, r.width * 0.4f, 4), Pirinc, 2f);
            }
            else if (mod == 2)
            {
                Kutu(new Rect(r.center.x - 5, r.yMax - r.height * 0.24f, 10, r.height * 0.24f), Pirinc, 4f);
                Kutu(new Rect(r.center.x - 18, r.yMax - r.height * 0.26f, 36, 8), Pirinc, 4f);
            }
            Yaz(new Rect(r.x + 14, r.y + 10, 200, 26), "ÖNİZLEME", 16, Soluk, TextAnchor.UpperLeft, _mono);
        }

        void BelgeSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            var k = new Rect(r.x, r.y, Mathf.Min(980f, r.width), r.height);
            Kutu(k, Kagit, 10f);
            Kutu(new Rect(k.x, k.y, k.width, 90), new Color(0.15f, 0.17f, 0.19f), 10f);
            Yaz(new Rect(k.x + 40, k.y, k.width - 80, 90), "STILLHOUSE INC.  ·  ÇALIŞAN BELGESİ", 32, Kagit, TextAnchor.MiddleLeft, _baslik);
            int dogru = 0;
            foreach (var rp in v.Raporlar) if (rp.Dogru) dogru++;
            string[] satir =
            {
                "GÖREV|Saha Operatörü",
                "SEVİYE|" + Ilerleme.Seviye + "  (" + v.TP + " TP)",
                "TAMAMLANAN İŞ|" + v.Raporlar.Count,
                "DOĞRU TEŞHİS|" + dogru + (v.Raporlar.Count > 0 ? $"  (%{100 * dogru / v.Raporlar.Count})" : ""),
                "FOTOĞRAF|" + v.ToplamFoto,
                "ROBOT BOZULMASI|" + v.Bozulma,
                "DURUM|" + (v.Son == 1 ? "Kule Operasyonları" : v.Son == 2 ? "Bağımsız" : v.TasmaOldu ? "Taşma sonrası protokol" : "Aktif"),
            };
            for (int i = 0; i < satir.Length; i++)
            {
                var p = satir[i].Split('|');
                float y = k.y + 130 + i * 72;
                Yaz(new Rect(k.x + 50, y, 360, 56), p[0], 22, new Color(0.45f, 0.4f, 0.33f), TextAnchor.MiddleLeft, _mono);
                Yaz(new Rect(k.x + 400, y, k.width - 450, 56), p[1], 32, Murekkep, TextAnchor.MiddleLeft, _baslik);
                Kutu(new Rect(k.x + 50, y + 62, k.width - 100, 1), new Color(0, 0, 0, 0.12f));
            }
        }

        // ------------------------------------------------------------ tur HUD'u
        Vector2 _joyMerkez, _joy;
        bool _cemberAcik;
        int _cemberSecim = -1;
        bool _tamirBasili;

        void TurEkrani()
        {
            if (tur.Bitti && tur.Rapor != null && _ekran == Ekran.Tur) { RaporGoster(tur.Rapor); return; }
            var rb = tur.Robot;
            if (rb == null) return;
            EkranEtkileri();

            // --- sol üst şerit
            float x = _solBosluk + 8f, y = 22f;
            var serit = new Rect(x, y, 560, 64);
            GUI.DrawTexture(serit, _gradyan, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0f), 0f, 0f);
            Kutu(new Rect(x - 8, y - 6, 540, 76), new Color(0, 0, 0, 0.35f), 16f);
            // pil
            float pil = tur.Kalan01;
            var pr = new Rect(x + 10, y + 18, 56, 28);
            Cerceve(pr, Metin, 5f, 2f);
            Kutu(new Rect(pr.xMax, pr.y + 9, 5, 10), Metin, 2f);
            Kutu(new Rect(pr.x + 4, pr.y + 4, (pr.width - 8) * pil, pr.height - 8), pil < 0.2f ? Bakir : Metin, 3f);
            Yaz(new Rect(x + 76, y, 100, 64), $"%{pil * 100f:0}", 30, pil < 0.2f ? Bakir : Metin, TextAnchor.MiddleLeft, _mono);
            // sinyal
            float sinyal = Mathf.Min(_kaynak != null ? _kaynak.Sinyal : 1f, tur.Sinyal01);
            SinyalCubugu(new Rect(x + 176, y + 16, 44, 32), sinyal);
            // sıcaklık
            Yaz(new Rect(x + 238, y, 130, 64), $"{tur.Sicaklik:0}°C", 30, tur.Sicaklik < 8f ? new Color(0.6f, 0.85f, 1f) : Metin, TextAnchor.MiddleLeft, _mono);
            // tılsım
            float tl = tur.Tilsim01;
            var tm = new Vector2(x + 400, y + 32);
            float titre = tl > 0.6f ? UnityEngine.Random.Range(-1.5f, 1.5f) * tl : 0f;
            Daire(tm + new Vector2(titre, 0), 22f + 10f * tl, new Color(Kehribar.r, Kehribar.g, Kehribar.b, 0.25f * tl));
            Halka(tm + new Vector2(titre, 0), 15f, Color.Lerp(Soluk, Kehribar, tl), 3f);
            Daire(tm + new Vector2(titre, 0), 6f, Color.Lerp(Soluk, Kehribar, tl));
            // hasar
            for (int i = 0; i < rb.MaksHasar; i++)
                Kutu(new Rect(x + 444 + i * 26, y + 24, 18, 18), i < rb.Hasar ? Bakir : new Color(1, 1, 1, 0.2f), 4f);
            // telsiz
            if (rb.TelsizAcik && tur.TelsizSeviye > 0.05f)
            {
                var tr = new Rect(x + 10, y + 74, 220, 8);
                Kutu(tr, new Color(1, 1, 1, 0.15f), 4f);
                Kutu(new Rect(tr.x, tr.y, tr.width * tur.TelsizSeviye, tr.height), Color.Lerp(Kehribar, Bakir, tur.TelsizSeviye), 4f);
            }

            // --- görev satırı
            if (!string.IsNullOrEmpty(tur.Gorev))
            {
                float solSinir = x + 548f;
                float sagSinir = W - _sagBosluk - 396f;
                float aralik = sagSinir - solSinir;
                Rect g;
                if (aralik >= 520f)
                {
                    float ge = Mathf.Min(860f, aralik);
                    g = new Rect(solSinir + (aralik - ge) * 0.5f, 24, ge, 56);
                }
                else
                {
                    float ge = Mathf.Min(860f, W - 200f);
                    g = new Rect((W - ge) * 0.5f, 102, ge, 52);
                }
                Kutu(g, new Color(0, 0, 0, 0.42f), 28f);
                Daire(new Vector2(g.x + 28, g.center.y), 6f, Kehribar);
                Yaz(new Rect(g.x + 46, g.y, g.width - 58, g.height), tur.Gorev, 24, Metin, TextAnchor.MiddleLeft, _govde);
            }

            // --- sağ üst
            float sx = W - _sagBosluk;
            if (KucukTus(new Rect(sx - 380, 22, 180, 70), "DEFTER")) { _katman = Katman.Defter; ses?.DefterAcildi(); }
            if (KucukTus(new Rect(sx - 186, 22, 180, 70), "MENÜ")) _katman = Katman.Menu;

            // --- Kapı oku (bozukken ya da pil azken)
            if (rb.Bozuldu || pil < 0.25f)
            {
                var m = new Vector2(W * 0.5f, 150);
                Kutu(new Rect(m.x - 90, m.y - 34, 180, 68), new Color(0, 0, 0, 0.45f), 34f);
                var esk = GUI.matrix;
                GUIUtility.RotateAroundPivot(tur.KapiYonu, new Vector2(m.x - 44, m.y) * _s);
                Kutu(new Rect(m.x - 52, m.y - 4, 22, 8), Kehribar, 3f);
                Kutu(new Rect(m.x - 36, m.y - 12, 8, 24), Kehribar, 3f);
                GUI.matrix = esk;
                Yaz(new Rect(m.x - 20, m.y - 34, 100, 68), "KAPI", 24, Kehribar, TextAnchor.MiddleLeft, _mono);
            }

            // --- 360° sürükleyerek etrafa bakma (canlı robotta) + Ortaya Dön tuşu
            if (_robotlu && _canli != null) BakisSurukleCiz();

            // --- zayıf sinyal ve ön engel uyarıları (oyun parazitinden net biçimde ayrı donanım/sensör şeridi)
            bool zayifSinyal = sinyal < 0.35f || (_robotlu && link != null && link.IsWeak);
            if (zayifSinyal)
            {
                float nabiz = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 6f);
                var sr = new Rect((W - 520f) * 0.5f, 104f, 520f, 52f);
                Kutu(sr, new Color(0.68f, 0.18f, 0.10f, 0.88f * nabiz), 26f);
                Cerceve(sr, new Color(1f, 0.78f, 0.25f, 0.9f), 26f, 2f);
                Yaz(sr, "▲  KULE SİNYALİ ZAYIFLIYOR", 25, Metin, TextAnchor.MiddleCenter, _baslik);
            }
            if (derinlik != null && derinlik.CarpismaFreniAktif)
            {
                var er = new Rect((W - 640f) * 0.5f, H - 172f, 640f, 56f);
                Kutu(er, new Color(0.14f, 0.10f, 0.05f, 0.88f), 28f);
                Cerceve(er, Kehribar, 28f, 2f);
                Yaz(er, $"▲  ÖN SENSÖR: ENGEL ({derinlik.OnEngelMesafesiM * 100f:0} cm)  ·  DÖN VEYA GERİ ÇEKİL", 23, Kehribar, TextAnchor.MiddleCenter, _baslik);
            }

            // --- sabit joystick ve sürüş modu
            JoystickCiz();
            var vr = new Rect(x + 22, H - 418, 336, 66);
            Kutu(vr, new Color(0, 0, 0, 0.52f), 33f);
            Cerceve(vr, PirincSoluk, 33f, 2f);
            string vites = rb.AktifVites switch { Vites.Yavas => "YAVAŞ", Vites.Hizli => "HIZLI", Vites.Duruyor => "DUR", _ => "NORMAL" };
            Yaz(vr, "SÜRÜŞ MODU: " + vites, 24, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(vr)) { tur.VitesDegistir(); Titret(); }

            // --- sağ alt: ALETLER ve FAR
            AletlerCiz();
            var far = new Vector2(sx - 400, H - 110);
            bool farBasili = Basili(new Rect(far.x - 64, far.y - 64, 128, 128));
            Daire(far, 64f, rb.FarAcik ? new Color(1f, 0.85f, 0.5f, 0.85f) : new Color(0, 0, 0, farBasili ? 0.6f : 0.45f));
            Halka(far, 64f, rb.FarAcik ? Kehribar : PirincSoluk, 2f);
            Yaz(new Rect(far.x - 64, far.y - 64, 128, 128), "FAR", 30, rb.FarAcik ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(new Rect(far.x - 64, far.y - 64, 128, 128))) { tur.FarDegistir(); Titret(); }

            // --- bağlam tuşu
            BaglamCiz(sx);

            // --- yakalama çubuğu
            if (tur.SeciliYakalama >= 0) YakalamaCiz();

            // --- bildirim
            if (Time.time < tur.BildirimZamani && !string.IsNullOrEmpty(tur.Bildirim))
            {
                float a = Mathf.Clamp01((tur.BildirimZamani - Time.time) * 2f);
                float en = Mathf.Min(1000f, W - 900f);
                var r = new Rect((W - en) * 0.5f, H * 0.66f, en, 70);
                Kutu(r, new Color(0.05f, 0.06f, 0.07f, 0.8f * a), 35f);
                Yaz(r, tur.Bildirim, 28, new Color(Metin.r, Metin.g, Metin.b, a), TextAnchor.MiddleCenter, _govde);
            }

            // robot koptu uyarısı
            if (_robotlu && !RobotBagli)
            {
                var r = new Rect((W - 760) * 0.5f, H * 0.4f, 760, 120);
                Kutu(r, new Color(0.3f, 0.08f, 0.05f, 0.85f), 20f);
                Yaz(r, "Robotla bağlantı koptu\n<size=24>Robot durdu. Bağlantı dönünce devam edebilirsin.</size>", 36, Metin, TextAnchor.MiddleCenter, _baslik);
            }

            if (_cemberAcik) CemberCiz();
        }

        bool KucukTus(Rect r, string s)
        {
            bool b = Basili(r);
            Kutu(r, new Color(0, 0, 0, b ? 0.65f : 0.45f), 16f);
            Cerceve(r, PirincSoluk, 16f, 2f);
            Yaz(r, s, 28, Metin, TextAnchor.MiddleCenter, _baslik);
            return Tik(r);
        }

        void Titret()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

        Vector2 _bakisOnceki;
        bool _bakisMerkezle;

        void BakisSurukleCiz()
        {
            var alan = new Rect(W * 0.24f, 110f, W * 0.54f, H - 290f);
            var p = Sahibi("bakis");
            if (p == null && _girdi)
            {
                foreach (var q in _isaretciler.Values)
                    if (q.Yeni && q.Sahip == null && alan.Contains(q.Bas))
                    {
                        q.Sahip = "bakis";
                        p = q;
                        _bakisOnceki = q.Simdi;
                        _bakisMerkezle = false;
                        break;
                    }
            }
            if (p != null && !p.Bitti)
            {
                var d = p.Simdi - _bakisOnceki;
                _bakisOnceki = p.Simdi;
                _canli.BakisYaw = Mathf.Repeat(_canli.BakisYaw - d.x * 0.22f + 180f, 360f) - 180f;
                _canli.BakisPitch = Mathf.Clamp(_canli.BakisPitch - d.y * 0.14f, -22f, 22f);
            }

            // Masaüstü klavye kısayolları: Q/E etrafa bak, R ortaya dön
            var kb = Keyboard.current;
            if (!Application.isMobilePlatform && kb != null && _girdi && _alanId == "")
            {
                if (kb.qKey.isPressed) { _canli.BakisYaw = Mathf.Repeat(_canli.BakisYaw - 95f * Time.unscaledDeltaTime + 180f, 360f) - 180f; _bakisMerkezle = false; }
                if (kb.eKey.isPressed) { _canli.BakisYaw = Mathf.Repeat(_canli.BakisYaw + 95f * Time.unscaledDeltaTime + 180f, 360f) - 180f; _bakisMerkezle = false; }
                if (kb.rKey.wasPressedThisFrame) _bakisMerkezle = true;
                if (kb.fKey.wasPressedThisFrame) tur.FarDegistir();
            }

            if (_bakisMerkezle)
            {
                float k = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
                _canli.BakisYaw = Mathf.LerpAngle(_canli.BakisYaw, 0f, k);
                _canli.BakisPitch = Mathf.Lerp(_canli.BakisPitch, 0f, k);
                if (Mathf.Abs(_canli.BakisYaw) < 0.5f && Mathf.Abs(_canli.BakisPitch) < 0.5f)
                {
                    _canli.BakisYaw = 0f;
                    _canli.BakisPitch = 0f;
                    _bakisMerkezle = false;
                }
            }

            if (Mathf.Abs(_canli.BakisYaw) > 5f || Mathf.Abs(_canli.BakisPitch) > 5f)
            {
                var or = new Rect((W - 250f) * 0.5f, H - 102f, 250f, 60f);
                Kutu(or, new Color(0.06f, 0.08f, 0.10f, 0.85f), 30f);
                Cerceve(or, Kehribar, 30f, 2f);
                Yaz(or, "ORTAYA DÖN", 26, Kehribar, TextAnchor.MiddleCenter, _baslik);
                if (Tik(or)) { _bakisMerkezle = true; Titret(); }
            }
        }

        void JoystickCiz()
        {
            const float R = 135f;
            _joyMerkez = new Vector2(_solBosluk + 195f, H - 195f);
            var alan = new Rect(_joyMerkez.x - R - 35f, _joyMerkez.y - R - 35f, (R + 35f) * 2f, (R + 35f) * 2f);
            var p = Sahibi("joy");
            if (p == null && _girdi)
            {
                foreach (var q in _isaretciler.Values)
                    if (q.Yeni && q.Sahip == null && alan.Contains(q.Bas)) { q.Sahip = "joy"; p = q; break; }
            }
            if (p != null && !p.Bitti)
            {
                // Sabit joystick: merkez yerinden asla oynamaz!
                var d = p.Simdi - _joyMerkez;
                _joy = Vector2.ClampMagnitude(d / R, 1f);
                _joy.y = -_joy.y;
            }
            else
            {
                _joy = Vector2.zero;
                // PC klavye desteği (WASD / yön tuşları)
                var kb = Keyboard.current;
                if (!Application.isMobilePlatform && kb != null && _girdi && _alanId == "")
                {
                    float kx = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                    float ky = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                    _joy = Vector2.ClampMagnitude(new Vector2(kx, ky), 1f);
                }
            }
            tur.Sur(_katman == Katman.Yok ? _joy : Vector2.zero);
            Daire(_joyMerkez, R, new Color(0, 0, 0, 0.38f));
            Halka(_joyMerkez, R, _joy.sqrMagnitude > 0.01f ? Kehribar : new Color(1, 1, 1, 0.38f), 2.5f);
            var tp = _joyMerkez + new Vector2(_joy.x, -_joy.y) * (R * 0.78f);
            Daire(tp, 54f, new Color(1, 1, 1, _joy.sqrMagnitude > 0.01f ? 0.65f : 0.32f));
            Halka(tp, 54f, Pirinc, 2.5f);
        }

        static readonly string[] CemberEk = { "FOTOĞRAF", "TELSİZ" };

        void AletlerCiz()
        {
            float sx = W - _sagBosluk;
            var m = new Vector2(sx - 160, H - 170);
            const float R = 118f;
            var alan = new Rect(m.x - R, m.y - R, R * 2, R * 2);
            var p = Sahibi("alet") ?? Yakala(alan, "alet");
            bool kancada = tur.SeciliYakalama >= 0 && tur.Slotlar[tur.SeciliYakalama].Dolu;
            bool basili = p != null && !p.Bitti;
            if (_otoCember) { _cemberAcik = true; basili = false; }
            else if (basili)
            {
                float uzak = (p.Simdi - p.Bas).magnitude;
                if (kancada && uzak < 60f && !_cemberAcik) { tur.YakalamaBasili = true; }
                else
                {
                    tur.YakalamaBasili = false;
                    if (!_cemberAcik) { _cemberAcik = true; tur.Cekirdek.AletCemberiAyarla(true); }
                    var d = p.Simdi - p.Bas;
                    _cemberSecim = d.magnitude < 50f ? -1 : CemberDilimi(d);
                }
            }
            else
            {
                tur.YakalamaBasili = false;
                if (_cemberAcik)
                {
                    _cemberAcik = false;
                    tur.Cekirdek.AletCemberiAyarla(false);
                    CemberSec(_cemberSecim);
                    _cemberSecim = -1;
                }
            }
            Daire(m, R, kancada ? new Color(0.77f, 0.33f, 0.23f, basili ? 0.75f : 0.55f) : new Color(0, 0, 0, basili ? 0.65f : 0.45f));
            Halka(m, R, kancada ? Bakir : Pirinc, 3f);
            string ad = kancada ? tur.Slotlar[tur.SeciliYakalama].Ad.ToUpperInvariant() : "ALETLER";
            Yaz(new Rect(m.x - R, m.y - 34, R * 2, 50), ad, ad.Length > 9 ? 28 : 36, Metin, TextAnchor.MiddleCenter, _baslik);
            Yaz(new Rect(m.x - R, m.y + 14, R * 2, 34), kancada ? "BASILI TUT: KULLAN" : "BASILI TUT", 18, kancada ? Metin : Soluk, TextAnchor.MiddleCenter, _mono);
        }

        int CemberDilimi(Vector2 d)
        {
            // Dilimler ekran ortasındaki çemberle aynı yönde: üstten saat yönünde 5 dilim
            float aci = Mathf.Atan2(d.x, -d.y) * Mathf.Rad2Deg;   // 0 = yukarı
            if (aci < 0f) aci += 360f;
            return Mathf.FloorToInt(((aci + 36f) % 360f) / 72f);
        }

        void CemberSec(int i)
        {
            if (i < 0) return;
            if (i < 3) { if (tur.Slotlar[i].Dolu) tur.SlotKullan(i); else ses?.DonanimUyariCal(); }
            else if (i == 3) tur.FotografCek();
            else if (i == 4) tur.TelsizDegistir();
        }

        void CemberCiz()
        {
            Kutu(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));
            var m = new Vector2(W * 0.5f, H * 0.5f);
            const float R = 300f;
            Daire(m, R + 20, new Color(0.04f, 0.05f, 0.06f, 0.55f));
            for (int i = 0; i < 5; i++)
            {
                float aci = (i * 72f) * Mathf.Deg2Rad;
                var yon = new Vector2(Mathf.Sin(aci), -Mathf.Cos(aci));
                var c = m + yon * R * 0.66f;
                bool sec = _cemberSecim == i;
                Slot s = i < 3 ? tur.Slotlar[i] : default;
                bool dolu = i >= 3 || s.Dolu;
                Color kenar = i < 3 && s.Dolu && s.Yakalama ? Bakir : Kehribar;
                Daire(c, sec ? 104f : 92f, sec ? new Color(kenar.r, kenar.g, kenar.b, 0.4f) : new Color(0.08f, 0.09f, 0.1f, 0.85f));
                Halka(c, sec ? 104f : 92f, dolu ? kenar : CelikCizgi, sec ? 4f : 2f);
                string ad = i < 3 ? (s.Dolu ? s.Ad.ToUpperInvariant() + (s.Dolu && !s.Yakalama && s.Alet == (int)TurAleti.Tuz && s.Kalan > 1 ? $" ×{s.Kalan}" : "") : "BOŞ") : CemberEk[i - 3];
                if (i < 3 && s.Dolu) Ikon(new Rect(c.x - 38, c.y - 58, 76, 76), SlotIkon(s));
                else if (i == 3) { Kutu(new Rect(c.x - 30, c.y - 42, 60, 42), Metin, 8f); Daire(new Vector2(c.x, c.y - 21), 13f, new Color(0.08f, 0.09f, 0.1f)); }
                else if (i == 4) { Kutu(new Rect(c.x - 20, c.y - 40, 40, 44), tur.Robot.TelsizAcik ? Metin : Soluk, 8f); Kutu(new Rect(c.x + 8, c.y - 62, 5, 24), tur.Robot.TelsizAcik ? Metin : Soluk, 2f); }
                Yaz(new Rect(c.x - 100, c.y + 18, 200, 40), ad, 24, dolu ? Metin : Soluk, TextAnchor.MiddleCenter, _baslik);
            }
            // orta: seçili açıklama
            string bas = "", alt = "";
            if (_cemberSecim >= 0 && _cemberSecim < 3 && tur.Slotlar[_cemberSecim].Dolu)
            {
                var s = tur.Slotlar[_cemberSecim];
                bas = s.Ad.ToUpperInvariant();
                alt = s.Yakalama ? TurOyunu.YakalamaIpucu((YakalamaAleti)s.Alet) : TurOyunu.TurIpucu((TurAleti)s.Alet);
            }
            else if (_cemberSecim == 3) { bas = "FOTOĞRAF"; alt = "Kadraja giren yaratık para eder."; }
            else if (_cemberSecim == 4) { bas = "TELSİZ"; alt = tur.Robot.TelsizAcik ? "Kapat: sessiz kalırsın ama uyarıları duymazsın." : "Aç: yaklaşan tehlikeyi cızırtıdan duyarsın."; }
            else { bas = "SEÇ"; alt = "Parmağını bir dilime kaydır, bırak."; }
            Yaz(new Rect(m.x - 150, m.y - 46, 300, 46), bas, 34, Kehribar, TextAnchor.MiddleCenter, _baslik);
            Yaz(new Rect(m.x - 150, m.y + 2, 300, 90), alt, 20, Metin, TextAnchor.UpperCenter, _govde, true);
        }

        void BaglamCiz(float sx)
        {
            string t = tur.BaglamTusu;
            bool tamir = t == "TAMİR" || t == "KALİBRE";
            var r = new Rect(sx - 300, H * 0.42f, 280, 96);
            if (string.IsNullOrEmpty(t)) { tur.TamirEt(false, Time.deltaTime); return; }
            bool b = Basili(r);
            Kutu(r, b ? new Color(0.8f, 0.58f, 0.2f, 0.95f) : new Color(0.95f, 0.71f, 0.27f, 0.88f), 20f);
            Yaz(r, t, 40, Celik, TextAnchor.MiddleCenter, _baslik);
            if (tamir)
            {
                tur.TamirEt(b, Time.deltaTime);
                if (tur.TamirIlerleme > 0f) Kutu(new Rect(r.x + 14, r.yMax - 14, (r.width - 28) * tur.TamirIlerleme, 6), Celik, 3f);
                Yaz(new Rect(r.x, r.yMax + 4, r.width, 30), "BASILI TUT", 18, Metin, TextAnchor.MiddleCenter, _mono);
                return;
            }
            tur.TamirEt(false, Time.deltaTime);
            if (Tik(r))
            {
                if (t == "KAPI") _katman = Katman.Kapi;
                else tur.BaglamTusunaBas();
            }
        }

        void YakalamaCiz()
        {
            var s = tur.Slotlar[tur.SeciliYakalama];
            float en = 560f;
            var r = new Rect((W - en) * 0.5f, H - 330, en, 96);
            Kutu(r, new Color(0, 0, 0, 0.5f), 18f);
            Yaz(new Rect(r.x + 20, r.y + 8, en - 40, 30), s.Ad.ToUpperInvariant() + "  ·  " + DurumAdi(tur.YakalamaDurum), 22, Metin, TextAnchor.MiddleLeft, _mono);
            var d = new Rect(r.x + 20, r.y + 46, en - 40, 14);
            Kutu(d, new Color(1, 1, 1, 0.15f), 7f);
            Kutu(new Rect(d.x, d.y, d.width * tur.YakalamaDolum, d.height), Kehribar, 7f);
            var t = new Rect(r.x + 20, r.y + 68, en - 40, 10);
            Kutu(t, new Color(1, 1, 1, 0.1f), 5f);
            Kutu(new Rect(t.x, t.y, t.width * tur.YakalamaTehlike, t.height), Bakir, 5f);
        }

        static string DurumAdi(YakalamaDurumu d) => d switch
        {
            YakalamaDurumu.Hazir => "HAZIR",
            YakalamaDurumu.Aktif => "ÇEKİYOR",
            YakalamaDurumu.KapatmaPenceresi => "ŞİMDİ BIRAK!",
            YakalamaDurumu.Yakalandi => "YAKALANDI",
            YakalamaDurumu.Basarisiz => "KAÇTI",
            _ => "BEKLİYOR",
        };

        void EkranEtkileri()
        {
            var tam = new Rect(-40, -40, W + 80, H + 80);
            if (tur.Karanlik01 > 0.01f) Kutu(tam, new Color(0, 0, 0, tur.Karanlik01 * 0.92f));
            if (tur.Buz01 > 0.01f) GUI.DrawTexture(tam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.7f, 0.88f, 1f, tur.Buz01 * 0.9f), 0f, 0f);
            float hasar = tur.Sarsinti;
            if (hasar > 0.05f) GUI.DrawTexture(tam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.8f, 0.1f, 0.05f, hasar * 0.7f), 0f, 0f);
            float par = Mathf.Max(tur.Parazit01, tur.Statik01);
            if (par > 0.02f)
            {
                int n = Mathf.RoundToInt(6 + par * 40);
                for (int i = 0; i < n; i++)
                {
                    float y = UnityEngine.Random.Range(0f, H);
                    float h = UnityEngine.Random.Range(1f, 4f + 18f * par);
                    Kutu(new Rect(0, y, W, h), new Color(1, 1, 1, UnityEngine.Random.Range(0.03f, 0.18f) * par));
                }
                if (tur.Statik01 > 0.5f) Kutu(tam, new Color(0.5f, 0.5f, 0.5f, 0.25f * tur.Statik01));
            }
            float beyaz = Mathf.Max(tur.Kamasma01 * 0.85f, tur.FotoFlas * 0.9f);
            if (beyaz > 0.01f) Kutu(tam, new Color(1, 1, 1, beyaz));
            GUI.DrawTexture(tam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.35f), 0f, 0f);
        }

        // ------------------------------------------------------------ defter
        int _defterSekme;
        float _defterKitapKaydir;

        void DefterKatmani()
        {
            var r = KatmanKutusu(Mathf.Min(1700f, W - 160f), 920f, _defterSekme == 0 ? "Defter" : "Saha Kitabı");
            if (KucukSekme(new Rect(r.xMax - 560, r.y + 24, 200, 50), "DEFTER", _defterSekme == 0)) _defterSekme = 0;
            if (KucukSekme(new Rect(r.xMax - 350, r.y + 24, 200, 50), "KİTAP", _defterSekme == 1)) _defterSekme = 1;
            var ic = new Rect(r.x + 40, r.y + 110, r.width - 80, r.height - 140);
            if (_defterSekme == 1)
            {
                // Saha kitabı: yaratık listesi + sayfa
                float le = 300f;
                for (int i = 0; i < _kitap.Count && i < 12; i++)
                {
                    var sr = new Rect(ic.x, ic.y + i * 62, le, 56);
                    if (_kitapSayfa == i) Kutu(sr, CelikCizgi, 10f);
                    Yaz(new Rect(sr.x + 16, sr.y, le - 20, sr.height), _kitap[i].Baslik, 26, _kitapSayfa == i ? Metin : Soluk, TextAnchor.MiddleLeft, _baslik);
                    if (Tik(sr)) { _kitapSayfa = i; _defterKitapKaydir = 0f; }
                }
                if (_kitap.Count == 0) return;
                var s = _kitap[Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1)];
                var o = new Rect(ic.x + le + 30, ic.y, ic.width - le - 30, ic.height);
                Kutu(o, Kagit, 10f);
                var oi = new Rect(o.x + 36, o.y + 26, o.width - 72, o.height - 52);
                GUI.BeginClip(oi);
                float y = -_defterKitapKaydir;
                var portre = YaratikPortre(_kitapSayfa);
                float ustEn = portre != null ? oi.width - 185f : oi.width;
                if (portre != null)
                {
                    var pr = new Rect(oi.width - 168f, y, 168f, 168f);
                    Kutu(pr, new Color(0.12f, 0.14f, 0.16f, 0.10f), 14f);
                    Ikon(new Rect(pr.x + 6, pr.y + 6, pr.width - 12, pr.height - 12), portre);
                }
                Yaz(new Rect(0, y, ustEn, 56), s.Baslik, 44, Murekkep, TextAnchor.UpperLeft, _baslik);
                y += 60;
                if (!string.IsNullOrEmpty(s.Koken))
                {
                    float kh = Yukseklik(s.Koken, 22, ustEn, _mono);
                    Yaz(new Rect(0, y, ustEn, kh + 6), s.Koken, 22, new Color(0.45f, 0.38f, 0.28f), TextAnchor.UpperLeft, _mono, true);
                    y += kh + 12;
                }
                if (portre != null) y = Mathf.Max(y, -_defterKitapKaydir + 180f);
                float mh = Yukseklik(s.Metin, 25, oi.width);
                Yaz(new Rect(0, y, oi.width, mh + 10), s.Metin, 25, Murekkep, TextAnchor.UpperLeft, _govde, true);
                GUI.EndClip();
                Kaydir(o, ref _defterKitapKaydir, y + _defterKitapKaydir + mh - oi.height + 40);
                return;
            }
            var defter = tur.Cekirdek.Defter;
            Baslik(new Rect(ic.x, ic.y, 500, 30), "ENERJİLER  ·  DOKUN: VAR / YOK / BOŞ", 20);
            for (int i = 0; i < 5; i++)
            {
                var e = (Enerji)i;
                var sr = new Rect(ic.x, ic.y + 44 + i * 108, 520, 96);
                var isr = defter.IsaretGetir(e);
                Kutu(sr, CelikAcik, 14f);
                Ikon(new Rect(sr.x + 14, sr.y + 12, 72, 72), IkonEnerji(i), isr == DefterIsareti.Yok ? new Color(1, 1, 1, 0.3f) : Color.white);
                Yaz(new Rect(sr.x + 100, sr.y, 240, sr.height), TurOyunu.EnerjiAdi(e).ToUpperInvariant(), 30, Metin, TextAnchor.MiddleLeft, _baslik);
                var cip = new Rect(sr.xMax - 140, sr.y + 24, 120, 48);
                Kutu(cip, isr == DefterIsareti.Var ? Kehribar : isr == DefterIsareti.Yok ? new Color(0.35f, 0.38f, 0.42f) : new Color(1, 1, 1, 0.08f), 24f);
                Yaz(cip, isr == DefterIsareti.Var ? "VAR" : isr == DefterIsareti.Yok ? "YOK" : "—", 24, isr == DefterIsareti.Var ? Celik : Metin, TextAnchor.MiddleCenter, _mono);
                if (Tik(sr)) { tur.DefterIsaret(e); ses?.DefterAcildi(); }
            }
            // yaratıklar
            var aday = defter.UyanYaratiklar();
            float gx = ic.x + 560, ge = ic.width - 560;
            Baslik(new Rect(gx, ic.y, ge, 30), $"OLASI TÜRLER: {aday.Count}  ·  TEŞHİS İÇİN DOKUN", 20);
            float ke = (ge - 4 * 16) / 5f;
            for (int i = 0; i < 10; i++)
            {
                var y = StillhouseKatalog.Getir((YaratikId)i);
                bool uyar = aday.Exists(a => a.Id == y.Id);
                bool sec = defter.SeciliTeshis.HasValue && defter.SeciliTeshis.Value == y.Id;
                var k = new Rect(gx + (i % 5) * (ke + 16), ic.y + 44 + (i / 5) * 260, ke, 246);
                Kutu(k, sec ? new Color(0.95f, 0.71f, 0.27f, 0.22f) : CelikAcik, 14f);
                Cerceve(k, sec ? Kehribar : CelikCizgi, 14f, sec ? 3f : 2f);
                var pt = YaratikPortre(i);
                if (pt != null)
                {
                    float pb = 112f;
                    Ikon(new Rect(k.x + (k.width - pb) * 0.5f, k.y + 10, pb, pb), pt, uyar ? Color.white : new Color(1, 1, 1, 0.18f));
                }
                Yaz(new Rect(k.x + 8, k.y + 126, k.width - 16, 38), y.Ad, 25, uyar ? Metin : new Color(1, 1, 1, 0.25f), TextAnchor.MiddleCenter, _baslik);
                for (int j = 0; j < y.Enerjiler.Length; j++)
                {
                    int ei = (int)y.Enerjiler[j];
                    var ir = new Rect(k.x + (k.width - y.Enerjiler.Length * 46) * 0.5f + j * 46, k.y + 174, 40, 40);
                    Ikon(ir, IkonEnerji(ei), uyar ? (defter.IsaretGetir(y.Enerjiler[j]) == DefterIsareti.Var ? Kehribar : Color.white) : new Color(1, 1, 1, 0.2f));
                }
                if (!uyar) Kutu(new Rect(k.x + 18, k.center.y, k.width - 36, 3), new Color(1, 1, 1, 0.3f));
                if (sec) Yaz(new Rect(k.x, k.yMax - 56, k.width, 40), "TEŞHİS", 22, Kehribar, TextAnchor.MiddleCenter, _mono);
                if (Tik(k)) tur.Teshis(sec ? (YaratikId?)null : y.Id);
            }
            Yaz(new Rect(gx, ic.yMax - 60, ge, 60), "Teşhis kule sinyaliyle bildirilir. Turu Kapı'da bitirince rapora yazılır.", 22, Soluk, TextAnchor.MiddleLeft, _govde, true);
        }

        bool KucukSekme(Rect r, string s, bool sec)
        {
            Kutu(r, sec ? CelikCizgi : new Color(0, 0, 0, 0f), 12f);
            Yaz(r, s, 24, sec ? Metin : Soluk, TextAnchor.MiddleCenter, _baslik);
            return Tik(r);
        }

        // ------------------------------------------------------------ menü ve kapı
        void MenuKatmani()
        {
            var r = KatmanKutusu(960, 620, "Menü");
            float y = r.y + 116;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 84), "DEVAM ET", true, true, 34)) _katman = Katman.Yok;
            y += 116;
            Baslik(new Rect(r.x + 40, y, 600, 30), "SES SEVİYESİ", 22);
            y += 40;
            float[] sesDeger = { 0f, 0.35f, 0.70f, 1.0f };
            string[] sesAd = { "SESSİZ", "%35", "%70", "%100" };
            float be = (r.width - 80 - 60) / 4f;
            for (int i = 0; i < 4; i++)
            {
                var b = new Rect(r.x + 40 + i * (be + 20), y, be, 72);
                bool sec = Mathf.Abs(AudioListener.volume - sesDeger[i]) < 0.12f;
                Kutu(b, sec ? Kehribar : CelikAcik, 14f);
                Yaz(b, sesAd[i], 26, sec ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
                if (Tik(b)) { AudioListener.volume = sesDeger[i]; Titret(); }
            }
            y += 116;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 76), "İŞİ BIRAK (ÖDEME YOK)"))
                Onayla("İş bırakılsın mı?", "Bu iş için rapor yazılmaz, ödeme alınmaz. İşi bitirip rapor yazmak için Kapı'ya dönmelisin.", "BIRAK", TuruBirak);
            y += 94;
            if (_robotlu && Tus(new Rect(r.x + 40, y, r.width - 80, 76), "ROBOTU KAPAT", false, RobotBagli))
                Onayla("Robot kapatılsın mı?", "Tur biter ve robot güvenli biçimde kapanır. Yeniden açmak için güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
        }

        void KapiKatmani()
        {
            var r = KatmanKutusu(1000, 620, "Kapı");
            Yaz(new Rect(r.x + 40, r.y + 108, r.width - 80, 70), "Şirketle bağlantı noktası. İşi burada bitirirsin ya da portalla robotu tazelersin.", 27, Soluk, TextAnchor.UpperLeft, _govde, true);
            if (Tus(new Rect(r.x + 40, r.y + 200, r.width - 80, 96), "İŞİ BİTİR VE RAPOR YAZ", true, true, 34)) { _katman = Katman.Yok; TuruBitir(); return; }
            int ucret = Ilerleme.PortalUcreti;
            string pt = ucret == 0 ? "PORTAL AÇ  ·  YENİ PİL VE ALETLER  (ÜCRETSİZ)" : $"PORTAL AÇ  ·  YENİ PİL VE ALETLER  (-{ucret} $)";
            if (Tus(new Rect(r.x + 40, r.y + 320, r.width - 80, 84), pt, false, Ilerleme.V.Para >= ucret, 28))
            {
                if (tur.PortalAc() >= 0)
                {
                    tur.PilYenile();
                    for (int i = 0; i < 3; i++) if (!tur.Slotlar[i].Dolu) tur.Slotlar[i] = _yukleme[i];
                    _katman = Katman.Yok;
                }
            }
            Yaz(new Rect(r.x + 40, r.y + 420, r.width - 80, 40), $"Bakiye: {Ilerleme.V.Para} $", 26, Kehribar, TextAnchor.MiddleLeft, _mono);
            if (Tus(new Rect(r.x + 40, r.yMax - 110, 360, 76), "SAHAYA DÖN")) _katman = Katman.Yok;
        }

        // ------------------------------------------------------------ rapor
        int _sonDaktilo;

        string RaporMetni(KayitliRapor r)
        {
            var sb = new StringBuilder();
            sb.Append("STILLHOUSE INC.  ·  SAHA RAPORU\n\n");
            sb.Append($"İş no      : #{r.IsNo}\nAdres      : {r.Adres}\nTarih      : {r.Tarih}\n\n");
            string tes = r.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)r.Teshis).Ad : "—";
            string ger = StillhouseKatalog.Getir((YaratikId)r.GercekTur).Ad;
            sb.Append($"Teşhis     : {tes}\nKayıt      : {ger}\n");
            string[] isaret = { "—", "VAR", "YOK" };
            sb.Append("Defter     : ");
            for (int i = 0; i < 5; i++) sb.Append(TurOyunu.EnerjiAdi((Enerji)i)).Append(' ').Append(isaret[Mathf.Clamp(r.Isaretler[i], 0, 2)]).Append(i < 4 ? "  " : "\n");
            if (r.YakalamaIsi) sb.Append("Yakalama   : ").Append(r.Yakalama == 1 ? "yakalandı" : r.Yakalama == 3 ? "başarısız" : "bırakıldı").Append('\n');
            sb.Append($"Fotoğraf   : {r.Foto}\nPortal     : {r.Portal}\n");
            if (r.Bozuldu) sb.Append("Robot      : bozuldu, sigorta kesildi\n");
            if (r.Denemeler.Count > 0) { sb.Append("\nDenemeler\n"); foreach (var d in r.Denemeler) sb.Append("  · ").Append(d).Append('\n'); }
            if (r.Olaylar.Count > 0) { sb.Append("\nOlaylar\n"); foreach (var d in r.Olaylar) sb.Append("  · ").Append(d).Append('\n'); }
            sb.Append($"\nKazanç {r.Kazanc} $   Gider {r.Gider} $   Net {(r.Net >= 0 ? "+" : "")}{r.Net} $   +{r.Tp} TP\n");
            sb.Append("\nŞirket notu: ").Append(r.SirketNotu);
            return sb.ToString();
        }

        void RaporEkrani()
        {
            YumusakPerde(0.68f);
            var r = _gosterilenRapor;
            if (r == null) { OfiseGec(); return; }
            string metin = RaporMetni(r);
            float gecen = Time.unscaledTime - _raporBaslangic;
            int n = Mathf.Min(metin.Length, Mathf.FloorToInt(gecen * 90f));
            bool bitti = n >= metin.Length;
            if (n / 6 > _sonDaktilo && !bitti) { _sonDaktilo = n / 6; ses?.DaktiloTusCal(); }
            var k = new Rect((W - 1300) * 0.5f, 40, 1300, H - 80);
            Kutu(k, Kagit, 8f);
            Kutu(new Rect(k.x, k.y, k.width, 10), new Color(0.15f, 0.17f, 0.19f), 4f);
            var ic = new Rect(k.x + 70, k.y + 50, k.width - 140, k.height - 180);
            GUI.BeginClip(ic);
            float mh = Yukseklik(metin, 25, ic.width, _mono);
            float kay = Mathf.Max(0f, mh - ic.height);
            Yaz(new Rect(0, -kay * Mathf.Clamp01((float)n / metin.Length), ic.width, mh + 20), metin.Substring(0, n), 25, Murekkep, TextAnchor.UpperLeft, _mono, true);
            GUI.EndClip();
            if (bitti)
            {
                if (_sonDaktilo >= 0) { _sonDaktilo = -1; ses?.RaporDamgaCal(); }
                // damga
                var d = new Rect(k.xMax - 470, k.y + 60, 380, 130);
                var esk = GUI.matrix;
                GUIUtility.RotateAroundPivot(-12f, d.center * _s);
                Color dc = r.Dogru ? new Color(0.2f, 0.45f, 0.3f, 0.85f) : new Color(0.65f, 0.15f, 0.1f, 0.85f);
                Cerceve(d, dc, 12f, 6f);
                Yaz(d, r.Dogru ? "DOĞRU" : "HATALI", 64, dc, TextAnchor.MiddleCenter, _baslik);
                GUI.matrix = esk;
                if (Tus(new Rect(k.xMax - 480, k.yMax - 110, 420, 80), "OFİSE DÖN", true)) OfiseGec();
            }
            else if (Tik(new Rect(0, 0, W, H))) _raporBaslangic -= 999f;
        }

        // ------------------------------------------------------------ son
        void SonEkrani()
        {
            YumusakPerde(0.65f);
            var v = Ilerleme.V;
            var k = new Rect((W - 1300) * 0.5f, 80, 1300, H - 160);
            Kutu(k, Kagit, 10f);
            if (Ilerleme.SonSecimBekliyor)
            {
                var e = Epostalar.Getir("teklif");
                Yaz(new Rect(k.x + 60, k.y + 40, k.width - 120, 36), "FROM: " + e.Kimden, 24, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _mono);
                Yaz(new Rect(k.x + 60, k.y + 80, k.width - 120, 60), e.Konu, 48, Murekkep, TextAnchor.UpperLeft, _baslik);
                Yaz(new Rect(k.x + 60, k.y + 160, k.width - 120, k.height - 340), e.Metin, 29, Murekkep, TextAnchor.UpperLeft, _mono, true);
                if (Tus(new Rect(k.x + 60, k.yMax - 130, 540, 90), "TEKLİFİ KABUL ET", true, true, 34))
                    Onayla("Teklif kabul edilsin mi?", "Kule Operasyonları'na geçersin. Bu seçim geri alınamaz.", "KABUL", () => SonSec(1));
                if (Tus(new Rect(k.xMax - 600, k.yMax - 130, 540, 90), "İSTİFA ET", false, true, 34))
                    Onayla("İstifa edilsin mi?", "Şirketten ayrılırsın. Bu seçim geri alınamaz.", "İSTİFA", () => SonSec(2));
                return;
            }
            string baslik = v.Son == 1 ? "Kule Operasyonları" : "Bağımsız";
            string metin = v.Son == 1
                ? "Yeni ofisin kulenin en üst katında. Ekranlarda yüzlerce saha robotu yanıp sönüyor. Raporlar artık sana geliyor. Uğultu hiç kesilmiyor."
                : "Kartını masaya bıraktın. Robot standı boş kaldı. Bir hafta sonra tanımadığın bir adresten kısa bir e-posta geldi.";
            Yaz(new Rect(k.x + 60, k.y + 60, k.width - 120, 70), baslik, 64, Murekkep, TextAnchor.UpperLeft, _baslik);
            Yaz(new Rect(k.x + 60, k.y + 170, k.width - 120, 300), metin, 32, Murekkep, TextAnchor.UpperLeft, _govde, true);
            Yaz(new Rect(k.x + 60, k.y + 480, k.width - 120, 100), "Sürekli sözleşme açıldı: istediğin kadar iş al, zorluğu sen seç.", 28, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _govde, true);
            for (int i = 1; i <= 5; i++)
            {
                var b = new Rect(k.x + 60 + (i - 1) * 130, k.y + 600, 110, 80);
                bool sec = v.SonsuzZorluk == i;
                Kutu(b, sec ? Murekkep : new Color(0, 0, 0, 0.1f), 12f);
                Yaz(b, i.ToString(), 36, sec ? Kagit : Murekkep, TextAnchor.MiddleCenter, _baslik);
                if (Tik(b)) { v.SonsuzZorluk = i; Ilerleme.Kaydet(); }
            }
            if (Tus(new Rect(k.xMax - 500, k.yMax - 130, 440, 90), "OFİSE DÖN", true)) OfiseGec();
        }
    }
}
