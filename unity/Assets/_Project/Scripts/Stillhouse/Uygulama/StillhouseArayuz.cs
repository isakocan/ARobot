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

        static readonly System.Globalization.CultureInfo TrKultur = new System.Globalization.CultureInfo("tr-TR");
        static string Buyuk(string s) => string.IsNullOrEmpty(s) ? "" : s.ToUpper(TrKultur);

        // ------------------------------------------------------------ açılış & bağlantı ekranı (3B ofis arkada canlı)
        void BaglantiEkrani()
        {
            // Sol tarafa iki kat yumuşak karanlık perde: tüm yazılar ve başlık yüksek kontrastla okunur, 3B ofis sağda canlı kalır
            GUI.DrawTexture(new Rect(0, 0, W * 0.84f, H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.96f), 0f, 0f);
            GUI.DrawTexture(new Rect(0, 0, W * 0.54f, H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.78f), 0f, 0f);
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

        // ------------------------------------------------------------ özel Stillhouse kredi simgesi (dolar yerine)
        void KrediSimge(Vector2 m, float yaricap, Color renk)
        {
            var esk = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, m * _s);
            Cerceve(new Rect(m.x - yaricap, m.y - yaricap, yaricap * 2f, yaricap * 2f), renk, 3f, 2.5f);
            Kutu(new Rect(m.x - yaricap * 0.42f, m.y - yaricap * 0.42f, yaricap * 0.84f, yaricap * 0.84f), renk, 1.5f);
            GUI.matrix = esk;
        }

        void KrediGosterSag(float sagX, float y, int miktar, int boy = 38)
        {
            string s = miktar.ToString();
            Yaz(new Rect(sagX - 240, y, 200, boy + 10), s, boy, Kehribar, TextAnchor.MiddleRight, _mono);
            KrediSimge(new Vector2(sagX - 18f, y + (boy + 10) * 0.5f), boy * 0.30f, Kehribar);
        }

        // ------------------------------------------------------------ sinematik tanıtım (ilk giriş — hikâyeyi net kurar)
        static readonly (string baslik, string metin)[] TanitimSahneleri =
        {
            ("STILLHOUSE INC.", "Sıradan evlerin görünmeyen kiracılarını inceliyoruz."),
            ("SEN KİMSİN?", "8 numaralı masanın yeni Saha Operatörüsün. Evlere insanlar girmez — sadece senin robotun girer."),
            ("SİNYAL KULELERİ", "Her evde bağlantını koruyan kuleler ve bir Kapı bulunur. Tehlike yaklaşınca kulelere sığın."),
            ("GÖREVİN", "Sensörlerle izi bul, alet bırakıp geri çekil, tepkiyi izle ve defterden türü teşhis et."),
            ("İLK GÜNÜN BAŞLIYOR", "Bilgisayarın açık, ilk vaka dosyası seni bekliyor. Ofisteki tüm eşyalara dokunabilirsin."),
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
            (Sekme.Tedarik,  "Tedarik",  "Market",          "ROBOT MARKETİ"),
            (Sekme.Posta,    "Posta",    "Posta",           "GELEN POSTALAR"),
            (Sekme.Robot,    "Robot",    "Robot Standı",    "ROBOT STANDI"),
            (Sekme.Raporlar, "Raporlar", "Raporlar",        "DOSYA DOLABI · RAPORLAR"),
            (Sekme.Belge,    "Belge",    "Çalışan Belgesi", "PERSONEL KİMLİĞİ"),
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
            Yaz(new Rect(rHap.x + 36, rHap.y, rHap.width - 44, rHap.height), _robotlu ? (RobotBagli ? "Robot bağlı" : "Bağlantı yok") : "Deneme modu", 20, Metin, TextAnchor.MiddleLeft, _govde);
            if (Tik(rHap)) BaglantiyaDon();

            // Sağ üst: Seviye + Stillhouse Kredisi (özel simgeyle)
            KrediGosterSag(sx, 16, v.Para, 38);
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
                    string yazi = s == Sekme.Isler ? $"{etiket}  ·  {Ilerleme.VakaAdi(v.IsNo)}" : etiket;
                    float hapEn = Mathf.Clamp(yazi.Length * 13.5f + 46f, 146f, 360f);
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

                // Alt sağ: doğrudan Bilgisayar vaka dosyasını açar (kafa karışıklığı yok!)
                if (Tus(new Rect(sx - 310, H - 106, 310, 74), "VAKA DOSYASI  ›", true, true, 30))
                {
                    _ofisIpucuGizle = true;
                    OfisOgesiAc(Sekme.Isler);
                }
                return;
            }

            // Market özel yerleşimi: sol taraf TAMAMEN AÇIK, gerçek 3B robot dönerken üstündeki parçalar seçilir!
            var aktif = _acikOge.Value;
            if (aktif == Sekme.Tedarik)
            {
                MarketEkrani(x0, sx);
                return;
            }

            // Çalışan Belgesi özel yerleşimi: ortada gerçek kağıt personel kimlik kartı (ağır siyah kutu yok!)
            if (aktif == Sekme.Belge)
            {
                Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.62f));
                if (Tus(new Rect(x0, 114, 210, 52), "←  OFİSE DÖN", false, true, 24)) { OfisOgesiKapat(); return; }
                BelgeSekmesi(new Rect((W - 1180f) * 0.5f, 180f, 1180f, 760f));
                return;
            }

            // Diğer 3B eşyalar: arkada o eşyaya yakınlaşmış 3B kamera, önde tematik şık çerçeve
            Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.56f));
            string panelBaslik = "";
            foreach (var o in OfisOgeleri) if (o.s == aktif) { panelBaslik = o.baslik; break; }

            var k = new Rect(_solBosluk + 48, 108, W - _solBosluk - _sagBosluk - 96, H - 148);
            bool crt = aktif == Sekme.Isler;
            bool kitap = aktif == Sekme.Kitap;
            Color zemin = crt ? new Color32(12, 20, 16, 244) : kitap ? new Color32(42, 31, 22, 248) : Celik;
            Color kenar = crt ? new Color32(108, 178, 128, 180) : kitap ? new Color32(180, 140, 82, 170) : PirincSoluk;
            Kutu(k, zemin, 24f);
            Cerceve(k, kenar, 24f, crt ? 3f : 2f);
            if (crt)
            {
                // İnce CRT monitör tarama çizgisi dokunuşu
                for (float sy = k.y + 92; sy < k.yMax - 12; sy += 10f)
                    Kutu(new Rect(k.x + 8, sy, k.width - 16, 1.5f), new Color(0.35f, 0.85f, 0.55f, 0.025f));
            }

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
                case Sekme.Robot: RobotSekmesi(ic); break;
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
            Baslik(new Rect(r.x, r.y, 600, 34), $"VAKA DOSYASI #{v.IsNo:00}");
            Yaz(new Rect(r.x, r.y + 40, r.width * 0.62f, 84), Ilerleme.VakaAdi(v.IsNo), 66, Metin, TextAnchor.UpperLeft, _baslik);
            Yaz(new Rect(r.x + 4, r.y + 124, r.width * 0.62f, 40), Ilerleme.Adres(v.IsNo), 28, Soluk, TextAnchor.UpperLeft, _mono);
            var etiket = new Rect(r.x, r.y + 180, 480, 52);
            Kutu(etiket, a.YakalamaIsi || a.SonIs ? new Color(0.77f, 0.33f, 0.23f, 0.25f) : new Color(0.95f, 0.71f, 0.27f, 0.16f), 12f);
            Yaz(etiket, IsTuru(a), 26, a.YakalamaIsi || a.SonIs ? Bakir : Kehribar, TextAnchor.MiddleCenter, _mono);
            float en = Mathf.Min(r.width * 0.56f, 860f);
            Yaz(new Rect(r.x, r.y + 258, en, 240), IsAciklama(a), 29, Metin, TextAnchor.UpperLeft, _govde, true);

            // Sağda kredi ödeme kartı (özel Stillhouse kredisi)
            var k = new Rect(r.x + en + 50, r.y + 36, r.width - en - 50, 428);
            if (k.width > 300)
            {
                Kutu(k, CelikAcik, 18f);
                Cerceve(k, new Color(1, 1, 1, 0.08f), 18f, 1.5f);
                Baslik(new Rect(k.x + 28, k.y + 24, k.width - 56, 30), "KREDİ ÖDEME TABLOSU", 22);
                int fotoOdul = Ilerleme.Var("lens") ? 30 : 15;
                string[] satir =
                {
                    "Doğru teşhis|+" + (a.Egitim ? 40 : 60) + " SK",
                    "Yakalama|" + (a.YakalamaIsi ? "+90 SK" : "—"),
                    "Fotoğraf (her biri)|+" + fotoOdul + " SK",
                    "Portal|" + (Ilerleme.PortalUcreti == 0 ? "ücretsiz" : "-" + Ilerleme.PortalUcreti + " SK"),
                    "Hasar sigortası|-" + Ilerleme.SigortaPrimi + " SK",
                };
                for (int i = 0; i < satir.Length; i++)
                {
                    var p = satir[i].Split('|');
                    float yy = k.y + 74 + i * 64;
                    Yaz(new Rect(k.x + 28, yy, k.width - 190, 50), p[0], 26, Soluk, TextAnchor.MiddleLeft, _govde);
                    Yaz(new Rect(k.xMax - 190, yy, 162, 50), p[1], 27, p[1].StartsWith("+") ? Kehribar : Metin, TextAnchor.MiddleRight, _mono);
                    if (i < satir.Length - 1) Kutu(new Rect(k.x + 28, yy + 58, k.width - 56, 1), CelikCizgi);
                }
            }

            string sonraki = Ilerleme.Seviye < Ilerleme.YakalamaSeviyesi ? $"Seviye {Ilerleme.YakalamaSeviyesi}'te yakalama vakaları açılır." :
                             Ilerleme.Seviye < Ilerleme.TasmaSeviyesi ? $"Seviye {Ilerleme.TasmaSeviyesi}'da şirket yeni bir protokole geçiyor." : "";
            if (sonraki != "") Yaz(new Rect(r.x, r.yMax - 148, en, 40), sonraki, 24, Soluk, TextAnchor.UpperLeft, _govde);
            if (Tus(new Rect(r.x, r.yMax - 92, 420, 88), "EKİPMAN SEÇ  ›", true, true, 36)) HazirligaGec();
        }

        void HazirlikSekmesi(Rect r)
        {
            var a = _isAyari;
            Baslik(new Rect(r.x, r.y, 950, 34), $"{Buyuk(Ilerleme.VakaAdi(Ilerleme.V.IsNo))}  ·  {IsTuru(a)}  ·  ROBOTA YÜKLE");
            Yaz(new Rect(r.x, r.y + 38, r.width - 440, 36), "Robot 3 eşya taşır (Far, Fotoğraf ve Telsiz zaten robotta sabit). Dokunarak seç.", 24, Soluk, TextAnchor.UpperLeft, _govde);

            // Üst 3 slot (kompakt şık şerit)
            float sw = 230f;
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(r.x + i * (sw + 20), r.y + 84, sw, 114);
                Kutu(sr, CelikAcik, 16f);
                Cerceve(sr, _yukleme[i].Dolu ? (_yukleme[i].Yakalama ? Bakir : Kehribar) : CelikCizgi, 16f, 2f);
                if (_yukleme[i].Dolu)
                {
                    Ikon(new Rect(sr.x + 14, sr.y + 22, 68, 68), SlotIkon(_yukleme[i]));
                    Yaz(new Rect(sr.x + 90, sr.y + 18, sw - 98, 42), Buyuk(_yukleme[i].Ad), 23, Metin, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(sr.x + 90, sr.y + 60, sw - 98, 30), "çıkar", 18, Soluk, TextAnchor.MiddleLeft, _mono);
                    if (Tik(sr)) { _yukleme[i] = default; Titret(); }
                }
                else Yaz(sr, $"SLOT {i + 1} · BOŞ", 22, Soluk, TextAnchor.MiddleCenter, _mono);
            }
            if (Tus(new Rect(r.xMax - 640, r.y + 98, 220, 82), "← GERİ", false, true, 28)) _hazirlik = false;
            if (Tus(new Rect(r.xMax - 400, r.y + 98, 400, 82), "KAPI'DAN GÖNDER  ›", true, true, 32)) TuruBaslat();

            // 10 aletin tamamı görünür: 5 Tür Aleti + 5 Yakalama Aleti (10'dan 3 seçmek mantıklı ve stratejik!)
            float y = r.y + 220;
            Baslik(new Rect(r.x, y, 600, 28), "TÜR ALETLERİ  ·  YERE BIRAKILIR", 21);
            y += 34;
            float ke = Mathf.Min(260f, (r.width - 4 * 18) / 5f);
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 18), y, ke, 186), Slot.Tur((TurAleti)i), TurOyunu.TurIpucu((TurAleti)i), true);

            y += 206;
            bool yakalamaAcik = a.YakalamaIsi || Ilerleme.Seviye >= Ilerleme.YakalamaSeviyesi;
            Baslik(new Rect(r.x, y, 900, 28),
                yakalamaAcik ? "YAKALAMA ALETLERİ  ·  ÖN KANCAYA TAKILIR" : $"YAKALAMA ALETLERİ  ·  SEVİYE {Ilerleme.YakalamaSeviyesi}'TE AÇILIR", 21);
            y += 34;
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 18), y, ke, 186), Slot.Yak((YakalamaAleti)i), TurOyunu.YakalamaIpucu((YakalamaAleti)i), yakalamaAcik);
        }

        void SecenekKarti(Rect r, Slot s, string ipucu, bool etkin)
        {
            bool yuklu = Array.Exists(_yukleme, y => y.Dolu && y.Yakalama == s.Yakalama && y.Alet == s.Alet);
            Kutu(r, yuklu ? CelikCizgi : new Color(0.11f, 0.14f, 0.16f, etkin ? 0.94f : 0.48f), 16f);
            if (yuklu) Cerceve(r, s.Yakalama ? Bakir : Kehribar, 16f, 3f);
            else Cerceve(r, new Color(1, 1, 1, etkin ? 0.08f : 0.03f), 16f, 1.5f);
            Ikon(new Rect(r.x + (r.width - 68) * 0.5f, r.y + 12, 68, 68), SlotIkon(s), etkin ? Color.white : new Color(1, 1, 1, 0.25f));
            Yaz(new Rect(r.x, r.y + 84, r.width, 32), Buyuk(s.Ad), 23, etkin ? Metin : Soluk, TextAnchor.MiddleCenter, _baslik);
            Yaz(new Rect(r.x + 12, r.y + 116, r.width - 24, 64), ipucu, 18, yuklu ? Metin : new Color(0.56f, 0.61f, 0.65f, etkin ? 1f : 0.55f), TextAnchor.UpperCenter, _govde, true);
            if (etkin && Tik(r)) { YuklemeDegistir(s); Titret(); }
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
            Yaz(new Rect(okuma.x + 40, okuma.y + 30, okuma.width - 80, 34), "GÖNDEREN: " + p.Kimden, 22, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _mono);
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

        static readonly Color[] EnerjiRenk =
        {
            new Color32(214, 206, 188, 255), // Madde (fildişi)
            new Color32(107, 168, 155, 255), // Ses (turkuaz)
            new Color32(217, 104, 70, 255),  // Isı (kor mercan)
            new Color32(226, 190, 91, 255),  // Işık (sıcak altın)
            new Color32(105, 156, 224, 255), // Elektrik (mavi)
        };

        void KitapSayfasiCiz(Rect o, SahaKitabi.Sayfa s, int sayfaIdx, ref float kaydir)
        {
            Kutu(o, Kagit, 14f);
            // Sol kitap cilt çizgisi (gerçek defter hissi)
            Kutu(new Rect(o.x, o.y, 16f, o.height), new Color(0.28f, 0.21f, 0.14f, 0.28f), 6f);
            var ic = new Rect(o.x + 48, o.y + 28, o.width - 88, o.height - 56);
            GUI.BeginClip(ic);
            float ky = -kaydir;
            var portre = YaratikPortre(sayfaIdx);
            float ustEn = portre != null ? ic.width - 220f : ic.width;
            if (portre != null)
            {
                var pr = new Rect(ic.width - 200f, ky, 200f, 200f);
                Kutu(pr, new Color(0.16f, 0.14f, 0.11f, 0.10f), 16f);
                Cerceve(pr, new Color(0.35f, 0.29f, 0.21f, 0.30f), 16f, 1.5f);
                Ikon(new Rect(pr.x + 8, pr.y + 8, pr.width - 16, pr.height - 16), portre);
            }
            Yaz(new Rect(0, ky, ustEn, 58), s.Baslik, 52, Murekkep, TextAnchor.UpperLeft, _baslik);
            ky += 60;
            // Yaratığın 3 enerjisini renkli rozet olarak başlığın hemen altına koy
            if (sayfaIdx >= 0 && sayfaIdx < 10)
            {
                var yv = StillhouseKatalog.Getir((YaratikId)sayfaIdx);
                float ex = 0f;
                foreach (var enr in yv.Enerjiler)
                {
                    Color ec = EnerjiRenk[(int)enr];
                    string eAd = Buyuk(TurOyunu.EnerjiAdi(enr));
                    float we = eAd.Length * 13f + 42f;
                    var er = new Rect(ex, ky, we, 36f);
                    Kutu(er, new Color(0.14f, 0.12f, 0.10f, 0.92f), 18f);
                    Daire(new Vector2(er.x + 16f, er.center.y), 6f, ec);
                    Yaz(new Rect(er.x + 28f, er.y, er.width - 34f, er.height), eAd, 19, Color.Lerp(ec, Color.white, 0.42f), TextAnchor.MiddleLeft, _mono);
                    ex += we + 10f;
                }
                ky += 48f;
            }
            if (!string.IsNullOrEmpty(s.Koken))
            {
                float kh = Yukseklik(s.Koken, 23, ustEn, _govde);
                Yaz(new Rect(0, ky, ustEn, kh + 6), s.Koken, 23, new Color(0.42f, 0.35f, 0.26f), TextAnchor.UpperLeft, _govde, true);
                ky += kh + 14f;
            }
            if (portre != null) ky = Mathf.Max(ky, -kaydir + 216f);
            Kutu(new Rect(0, ky, ic.width, 1.5f), new Color(0.25f, 0.20f, 0.14f, 0.18f));
            ky += 18f;

            // Yoğun düz yazı yerine her maddeyi ferah etiketli bloklar hâlinde göster
            var satirlar = s.Metin.Split('\n');
            foreach (var ham in satirlar)
            {
                string t = ham.Trim();
                if (t.Length == 0) continue;
                if (t.StartsWith("•")) t = t.Substring(1).Trim();
                int ikiNokta = t.IndexOf(':');
                if (ikiNokta > 0 && ikiNokta < 24)
                {
                    string bas = t.Substring(0, ikiNokta).Trim();
                    string gov = t.Substring(ikiNokta + 1).Trim();
                    if (bas.Equals("Enerji", StringComparison.OrdinalIgnoreCase) && sayfaIdx >= 0 && sayfaIdx < 10) continue;
                    float gh = Yukseklik(gov, 24, ic.width - 44f, _govde);
                    var blok = new Rect(0, ky, ic.width, gh + 48f);
                    bool dikkat = bas.Equals("Dikkat", StringComparison.OrdinalIgnoreCase);
                    Kutu(blok, dikkat ? new Color(0.75f, 0.25f, 0.16f, 0.10f) : new Color(0.20f, 0.16f, 0.10f, 0.06f), 12f);
                    Kutu(new Rect(blok.x, blok.y + 10, 5, blok.height - 20), dikkat ? Bakir : Pirinc, 2.5f);
                    Yaz(new Rect(blok.x + 22, blok.y + 8, blok.width - 36, 30), Buyuk(bas), 19, dikkat ? Bakir : new Color(0.45f, 0.34f, 0.18f), TextAnchor.MiddleLeft, _mono);
                    Yaz(new Rect(blok.x + 22, blok.y + 38, blok.width - 38, gh + 6), gov, 24, Murekkep, TextAnchor.UpperLeft, _govde, true);
                    ky += blok.height + 14f;
                }
                else
                {
                    float mh = Yukseklik(t, 25, ic.width, _govde);
                    Yaz(new Rect(0, ky, ic.width, mh + 6), t, 25, Murekkep, TextAnchor.UpperLeft, _govde, true);
                    ky += mh + 12f;
                }
            }
            float toplam = ky + kaydir;
            GUI.EndClip();
            Kaydir(o, ref kaydir, toplam - ic.height + 36f);
        }

        void KitapSekmesi(Rect r)
        {
            if (_kitap == null || _kitap.Count == 0) { Yaz(r, "Saha Kitabı yüklenemedi.", 28, Soluk, TextAnchor.MiddleCenter); return; }
            float le = 330f;
            float y = r.y + 4;
            for (int i = 0; i < _kitap.Count && y < r.yMax - 48; i++)
            {
                var sr = new Rect(r.x, y, le, 56);
                bool sec = _kitapSayfa == i;
                Kutu(sr, sec ? new Color(0.95f, 0.71f, 0.27f, 0.16f) : new Color(1, 1, 1, 0.03f), 12f);
                if (sec) Kutu(new Rect(sr.x, sr.y + 10, 5, sr.height - 20), Kehribar, 2.5f);
                var pt = YaratikPortre(i);
                if (pt != null) Ikon(new Rect(sr.x + 14, sr.y + 8, 40, 40), pt);
                Yaz(new Rect(sr.x + (pt != null ? 64 : 20), sr.y, le - 72, sr.height), _kitap[i].Baslik, 25, sec ? Kehribar : Metin, TextAnchor.MiddleLeft, _baslik);
                if (Tik(sr)) { _kitapSayfa = i; _kitapKaydir = 0f; ses?.DefterAcildi(); }
                y += 62;
            }
            var s = _kitap[Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1)];
            KitapSayfasiCiz(new Rect(r.x + le + 30, r.y, r.width - le - 30, r.height), s, _kitapSayfa, ref _kitapKaydir);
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
            Baslik(new Rect(r.x, r.y, 700, 30), "ARŞİVLENMİŞ VAKA RAPORLARI  ·  İNCELEMEK İÇİN DOKUN");
            if (v.Raporlar.Count == 0) { Yaz(r, "Henüz arşivlenmiş rapor yok. İlk vakanı tamamla.", 30, Soluk, TextAnchor.MiddleCenter); return; }
            float y = r.y + 50;
            for (int i = v.Raporlar.Count - 1; i >= 0 && y < r.yMax - 104; i--)
            {
                var rp = v.Raporlar[i];
                var sr = new Rect(r.x, y, r.width, 96);
                Kutu(sr, new Color(0.93f, 0.90f, 0.84f, 0.96f), 12f);
                Kutu(new Rect(sr.x, sr.y, 8, sr.height), rp.Dogru ? Yesil : Bakir, 4f);
                Yaz(new Rect(sr.x + 28, sr.y + 12, 420, 40), $"{Ilerleme.VakaAdi(rp.IsNo)}  (#{rp.IsNo:00})", 30, Murekkep, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sr.x + 28, sr.y + 52, 460, 30), $"{rp.Adres}  ·  {rp.Tarih}", 20, new Color(0.42f, 0.37f, 0.30f), TextAnchor.MiddleLeft, _mono);
                string tes = rp.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)rp.Teshis).Ad : "Teşhis yok";
                Yaz(new Rect(sr.x + 520, sr.y, 320, sr.height), tes, 28, Murekkep, TextAnchor.MiddleLeft, _baslik);
                var damga = new Rect(sr.x + 860, sr.y + 24, 148, 48);
                Cerceve(damga, rp.Dogru ? new Color(0.18f, 0.48f, 0.30f) : Bakir, 8f, 2.5f);
                Yaz(damga, rp.Dogru ? "DOĞRU" : "HATALI", 22, rp.Dogru ? new Color(0.18f, 0.48f, 0.30f) : Bakir, TextAnchor.MiddleCenter, _mono);
                Yaz(new Rect(sr.xMax - 230, sr.y, 204, sr.height), (rp.Net >= 0 ? "+" : "") + rp.Net + " SK", 30, rp.Net >= 0 ? new Color(0.55f, 0.36f, 0.08f) : Bakir, TextAnchor.MiddleRight, _mono);
                if (Tik(sr)) RaporGoster(rp);
                y += 108;
            }
        }

        // 7 farklı robot yükseltmesi (oyun-kararlar.md) + 3B robot üstündeki konumları
        static readonly (string id, string parca, string ad, string aciklama, string bedelNot, int fiyat, Vector3 ofset)[] MarketOgeleri =
        {
            ("batarya",  "Batarya",   "Uzun Ömürlü Batarya", "Saha süresini 8 dakikadan 11 dakikaya çıkarır.", "Kalıcı pil paketi.", 120, new Vector3(0.0f, 0.05f, -0.09f)),
            ("sessiz",   "Dişli",     "Sessiz Dişli Takımı", "Motor sesi çok daha kısa mesafeden duyulur. Sese duyarlı yaratıklar seni geç fark eder.", "Hareket gürültüsünü düşürür.", 90, new Vector3(-0.12f, -0.04f, 0.0f)),
            ("far",      "Far",       "Güçlü Halojen Far",   "Far ışığı karanlıkta daha uzağa ulaşır, prizma izleri daha net seçilir.", "Far açıkken pil biraz daha hızlı gider.", 80, new Vector3(0.0f, 0.03f, 0.13f)),
            ("tampon",   "Tampon",    "Zırhlı Ön Tampon",    "Robot bir yaratık darbesine daha dayanır, hemen bozulmaz.", "Ek koruma plakası.", 110, new Vector3(0.0f, -0.05f, 0.14f)),
            ("kapak",    "Kanca",     "Yalıtımlı Kapak",     "Yakalama aletlerinde kapanma penceresi uzar, kaçırma riski azalır.", "Termos ve Leyden ile en etkili.", 140, new Vector3(0.11f, -0.02f, 0.08f)),
            ("lens",     "Kamera",    "Telefoto Lens",       "Yaratık fotoğrafları iki kat (30 SK) kredi kazandırır.", "Kamera modülüne takılır.", 100, new Vector3(0.0f, 0.14f, 0.02f)),
            ("tuz_kese", "Kese",      "Büyük Tuz Kesesi",    "Tuz aleti 3 yerine 5 kez dökülebilir.", "Aynı slotta daha fazla kullanım.", 60, new Vector3(0.12f, 0.04f, -0.05f)),
        };

        int _marketSecim;

        void MarketEkrani(float x0, float sx)
        {
            var v = Ilerleme.V;
            // Sol yarı TAMAMEN AÇIK: gerçek 3B robot standında yavaşça dönüyor!
            if (Tus(new Rect(x0, 114, 210, 52), "←  OFİSE DÖN", false, true, 24)) { OfisOgesiKapat(); return; }
            Yaz(new Rect(x0, 180, 520, 44), "ROBOT MARKETİ", 36, Pirinc, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(x0, 224, 520, 34), "Robot üzerindeki parçalara dokunarak yükseltmeleri incele.", 22, Soluk, TextAnchor.MiddleLeft, _govde);

            // 3B robot üstünde etkileşimli yükseltme noktaları
            for (int i = 0; i < MarketOgeleri.Length; i++)
            {
                var u = MarketOgeleri[i];
                if (_ofis == null || !_ofis.RobotNoktaEkran(u.ofset, _s, out var p)) continue;
                bool sec = _marketSecim == i;
                bool takili = Ilerleme.Var(u.id);
                // Noktayı sol alana sınırla ki sağ kartla çakışmasın
                p.x = Mathf.Clamp(p.x, x0 + 60f, W * 0.45f);
                p.y = Mathf.Clamp(p.y, 280f, H - 90f);
                Color c = takili ? Yesil : sec ? Kehribar : Pirinc;
                Daire(p, sec ? 14f : 10f, new Color(c.r, c.g, c.b, 0.35f));
                Daire(p, sec ? 7f : 5f, c);
                var et = new Rect(p.x + 14f, p.y - 18f, 118f, 36f);
                Kutu(et, new Color(0.05f, 0.07f, 0.08f, sec ? 0.92f : 0.74f), 18f);
                Cerceve(et, sec ? c : new Color(1, 1, 1, 0.14f), 18f, sec ? 2f : 1f);
                Yaz(et, u.parca, 19, sec ? c : Metin, TextAnchor.MiddleCenter, _govde);
                if (Tik(et) || Tik(new Rect(p.x - 22f, p.y - 22f, 44f, 44f))) { _marketSecim = i; ses?.CemberSecildi(); }
            }

            // Sağ yarı: sade, ferah Market listesi + seçili parça detay kartı
            float sagX = W * 0.49f;
            float sagW = sx - sagX;
            var panel = new Rect(sagX, 114, sagW, H - 150);
            Kutu(panel, new Color(0.06f, 0.08f, 0.09f, 0.93f), 24f);
            Cerceve(panel, PirincSoluk, 24f, 2f);

            // Seçili yükseltme detay kartı (üstte)
            var s = MarketOgeleri[Mathf.Clamp(_marketSecim, 0, MarketOgeleri.Length - 1)];
            bool var_ = Ilerleme.Var(s.id);
            var ust = new Rect(panel.x + 28, panel.y + 26, panel.width - 56, 260);
            Kutu(ust, CelikAcik, 18f);
            Cerceve(ust, var_ ? Yesil : Kehribar, 18f, 2f);
            Yaz(new Rect(ust.x + 26, ust.y + 18, ust.width - 180, 48), s.ad, 36, Metin, TextAnchor.MiddleLeft, _baslik);
            if (var_) Yaz(new Rect(ust.xMax - 170, ust.y + 22, 146, 38), "TAKILI", 22, Yesil, TextAnchor.MiddleRight, _mono);
            else KrediGosterSag(ust.xMax - 22, ust.y + 20, s.fiyat, 32);
            Yaz(new Rect(ust.x + 26, ust.y + 76, ust.width - 52, 86), s.aciklama, 25, Metin, TextAnchor.UpperLeft, _govde, true);
            Yaz(new Rect(ust.x + 26, ust.y + 158, ust.width - 300, 34), s.bedelNot, 20, Soluk, TextAnchor.MiddleLeft, _mono);
            if (!var_ && Tus(new Rect(ust.xMax - 266, ust.yMax - 80, 240, 62), $"SATIN AL ({s.fiyat} SK)", true, v.Para >= s.fiyat, 24))
            {
                v.Para -= s.fiyat;
                v.Yukseltmeler.Add(s.id);
                Ilerleme.Kaydet();
                ses?.RaporDamgaCal();
                Titret();
                Toast(s.ad + " robota takıldı.");
            }

            // Alt: 7 parçanın tamamı (2 sütun, rahat dokunma)
            float ly = ust.yMax + 22f;
            float ce = (panel.width - 56 - 16) * 0.5f;
            for (int i = 0; i < MarketOgeleri.Length; i++)
            {
                var u = MarketOgeleri[i];
                bool sec = _marketSecim == i;
                bool takili = Ilerleme.Var(u.id);
                var cr = new Rect(panel.x + 28 + (i % 2) * (ce + 16), ly + (i / 2) * 112, ce, 98);
                Kutu(cr, sec ? CelikCizgi : CelikAcik, 14f);
                Cerceve(cr, sec ? Kehribar : (takili ? Yesil : new Color(1, 1, 1, 0.08f)), 14f, sec ? 2.5f : 1.2f);
                Yaz(new Rect(cr.x + 18, cr.y + 12, cr.width - 36, 36), u.ad, 24, Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(cr.x + 18, cr.y + 52, cr.width - 130, 30), Buyuk(u.parca), 18, Soluk, TextAnchor.MiddleLeft, _mono);
                Yaz(new Rect(cr.xMax - 120, cr.y + 48, 102, 34), takili ? "TAKILI" : $"{u.fiyat} SK", 21, takili ? Yesil : Kehribar, TextAnchor.MiddleRight, _mono);
                if (Tik(cr)) { _marketSecim = i; ses?.CemberSecildi(); }
            }
        }

        static readonly (string ad, string aciklama)[] OnSecenekleri =
        {
            ("KAPUT", "Robotun ön kenarı altta hafifçe görünür. İçinden sürüyormuş hissi verir."),
            ("GİZLİ", "Ekranda robottan hiçbir şey görünmez, görüş tamamen açıktır."),
            ("KANCA UCU", "Yalnız ön kancanın pirinç ucu görünür. Yakalama aletini taktığında ucunda sallanır."),
        };

        void RobotSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            Baslik(new Rect(r.x, r.y, 900, 30), "EKRANDA ROBOT GÖRÜNÜMÜ");
            Yaz(new Rect(r.x, r.y + 38, r.width, 38), "Sürüş sırasında ekranın alt kenarında robotun nasıl görüneceğini seç.", 25, Soluk, TextAnchor.UpperLeft, _govde);
            float ke = (r.width - 60) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var k = new Rect(r.x + i * (ke + 30), r.y + 92, ke, 346);
                bool sec = v.RobotOnu == i;
                Kutu(k, sec ? CelikCizgi : CelikAcik, 18f);
                Cerceve(k, sec ? Kehribar : CelikCizgi, 18f, sec ? 3f : 2f);
                OnizlemeCiz(new Rect(k.x + 22, k.y + 22, k.width - 44, 162), i);
                Yaz(new Rect(k.x + 22, k.y + 198, k.width - 44, 42), OnSecenekleri[i].ad, 32, sec ? Kehribar : Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(k.x + 22, k.y + 242, k.width - 44, 96), OnSecenekleri[i].aciklama, 22, sec ? Metin : Soluk, TextAnchor.UpperLeft, _govde, true);
                if (Tik(k)) { v.RobotOnu = i; Ilerleme.Kaydet(); _robotOnu?.ModAyarla(i); Titret(); }
            }
            // robot durumu ve eylemler (sade, kafa karıştırmayan)
            var b = new Rect(r.x, r.y + 468, r.width, 198);
            Kutu(b, CelikAcik, 18f);
            Baslik(new Rect(b.x + 30, b.y + 22, 600, 30), "ROBOT VE BAĞLANTI", 22);
            string d = _robotlu
                ? (RobotBagli ? (!string.IsNullOrEmpty(_panel.Status?.ag) ? $"Robot '{_panel.Status.ag}' ağına bağlı" : "Robot bağlı ve hazır") : "Robotla bağlantı kesildi")
                : "Deneme modu (kayıtlı oda)";
            Yaz(new Rect(b.x + 30, b.y + 60, b.width - 60, 44), d, 29, Metin, TextAnchor.MiddleLeft, _govde);
            float bx = b.x + 30, by = b.yMax - 80;
            if (Tus(new Rect(bx, by, 240, 58), "WI-FI AYARLARI", false, RobotBagli, 22)) { _katman = Katman.Wifi; WifiYenile(); }
            if (Tus(new Rect(bx + 258, by, 250, 58), "ODAYI SIFIRLA", false, true, 22))
                Onayla("Oda haritası sıfırlansın mı?", "Kayıtlı kule yerleri silinir. Yeni odada Kapı ve kuleler yeniden öğrenilir.", "SIFIRLA", () => { _aruco?.HaritayiSifirla(); Toast("Oda haritası sıfırlandı."); });
            if (Tus(new Rect(bx + 526, by, 240, 58), "TANITIMI İZLE", false, true, 22)) TanitimiBaslat();
            if (Tus(new Rect(bx + 784, by, 240, 58), "ROBOTU KAPAT", false, RobotBagli, 22))
                Onayla("Robot kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
        }

        /// <summary>Karanlık oda kamera görünümü + gerçekçi kaput / açık görüş / pirinç kanca önizlemesi.</summary>
        void OnizlemeCiz(Rect r, int mod)
        {
            Kutu(r, new Color(0.03f, 0.04f, 0.05f, 1f), 12f);
            // Karanlık oda duvarı + yer perspektifi + fener konisi
            Kutu(new Rect(r.x, r.y + r.height * 0.44f, r.width, r.height * 0.56f), new Color(0.08f, 0.09f, 0.09f, 1f), 4f);
            Daire(new Vector2(r.center.x, r.y + r.height * 0.48f), r.height * 0.44f, new Color(0.95f, 0.85f, 0.62f, 0.16f));
            Daire(new Vector2(r.center.x, r.y + r.height * 0.52f), r.height * 0.24f, new Color(0.95f, 0.88f, 0.70f, 0.18f));
            // Uzakta küçük sinyal kulesi ışığı
            Daire(new Vector2(r.x + r.width * 0.72f, r.y + r.height * 0.42f), 5f, new Color(0.95f, 0.72f, 0.30f, 0.85f));
            if (mod == 0)
            {
                // Zarif alçak robot kaput kenarı + far ışığı
                Kutu(new Rect(r.x + r.width * 0.22f, r.yMax - 24f, r.width * 0.56f, 26f), new Color(0.20f, 0.22f, 0.22f), 10f);
                Kutu(new Rect(r.x + r.width * 0.30f, r.yMax - 22f, r.width * 0.40f, 3f), Pirinc, 1.5f);
                Daire(new Vector2(r.center.x, r.yMax - 25f), 7f, new Color(0.96f, 0.86f, 0.60f, 0.75f));
            }
            else if (mod == 2)
            {
                Kutu(new Rect(r.center.x - 4, r.yMax - 36f, 8, 36f), Pirinc, 3f);
                Kutu(new Rect(r.center.x - 16, r.yMax - 38f, 32, 7f), Pirinc, 3f);
            }
            Cerceve(r, new Color(1, 1, 1, 0.08f), 12f, 1f);
        }

        void BelgeSekmesi(Rect k)
        {
            var v = Ilerleme.V;
            // Gerçek kağıt personel kimlik kartı tasarımı
            Kutu(new Rect(k.x + 8, k.y + 10, k.width, k.height), new Color(0, 0, 0, 0.42f), 14f);
            Kutu(k, Kagit, 14f);
            Cerceve(k, new Color(0.32f, 0.26f, 0.18f, 0.45f), 14f, 2f);
            // Üst kurumsal şerit
            Kutu(new Rect(k.x, k.y, k.width, 108), new Color32(22, 27, 29, 255), 14f);
            Kutu(new Rect(k.x, k.y + 92, k.width, 16), new Color32(22, 27, 29, 255));
            Kutu(new Rect(k.x, k.y + 108, k.width, 4), Pirinc);
            Yaz(new Rect(k.x + 44, k.y + 14, 720, 48), "STILLHOUSE INC.", 40, Kagit, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(k.x + 44, k.y + 60, 720, 32), "SAHA OPERASYONLARI  ·  RESMİ PERSONEL KİMLİĞİ", 20, Pirinc, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(k.xMax - 240, k.y + 26, 196, 56), "OP-08", 44, Pirinc, TextAnchor.MiddleRight, _mono);

            // Sol kolon: şirket amblemi + resmi mühür
            float sx = k.x + 44, sy = k.y + 142;
            var amblem = new Rect(sx, sy, 260, 330);
            Kutu(amblem, new Color(0.14f, 0.12f, 0.10f, 0.08f), 10f);
            Cerceve(amblem, new Color(0.28f, 0.23f, 0.18f, 0.35f), 10f, 1.5f);
            if (varliklar.poster != null)
                GUI.DrawTexture(new Rect(amblem.x + 12, amblem.y + 12, amblem.width - 24, amblem.height - 24), varliklar.poster, ScaleMode.ScaleToFit);

            // Resmi damga (eğik)
            var damga = new Rect(sx + 10, sy + 362, 240, 78);
            var esk = GUI.matrix;
            GUIUtility.RotateAroundPivot(-7f, damga.center * _s);
            Color dc = v.TasmaOldu ? Bakir : new Color(0.16f, 0.44f, 0.28f, 0.88f);
            Cerceve(damga, dc, 8f, 4f);
            Yaz(damga, v.TasmaOldu ? "ACİL PROTOKOL" : "AKTİF PERSONEL", 24, dc, TextAnchor.MiddleCenter, _mono);
            GUI.matrix = esk;

            // Sağ kolon: ferah 2 sütunlu sicil tablosu + imza çizgisi
            float gx = sx + 308, gw = k.xMax - gx - 48;
            int dogru = 0;
            foreach (var rp in v.Raporlar) if (rp.Dogru) dogru++;
            string[] satir =
            {
                "UNVAN|Saha Operatörü (Masa 8)",
                "SEVİYE|Seviye " + Ilerleme.Seviye + "   ·   " + v.TP + " TP",
                "BAKİYE|" + v.Para + " SK",
                "TAMAMLANAN VAKA|" + v.Raporlar.Count,
                "DOĞRU TEŞHİS|" + dogru + (v.Raporlar.Count > 0 ? $"  (%{100 * dogru / v.Raporlar.Count})" : "  (—)"),
                "ARŞİV FOTOĞRAFI|" + v.ToplamFoto,
                "HASAR KAYDI|" + v.Bozulma + " kez",
                "GÖREV DURUMU|" + (v.Son == 1 ? "Kule Operasyonları" : v.Son == 2 ? "Bağımsız" : v.TasmaOldu ? "Taşma sonrası protokol" : "Aktif"),
            };
            float cw = (gw - 28f) * 0.5f;
            for (int i = 0; i < satir.Length; i++)
            {
                var p = satir[i].Split('|');
                float cx = gx + (i % 2) * (cw + 28f);
                float cy = sy + (i / 2) * 108f;
                Kutu(new Rect(cx, cy, cw, 92), new Color(0.18f, 0.14f, 0.09f, 0.06f), 10f);
                Yaz(new Rect(cx + 18, cy + 12, cw - 36, 26), p[0], 18, new Color(0.45f, 0.39f, 0.31f), TextAnchor.MiddleLeft, _mono);
                Yaz(new Rect(cx + 18, cy + 40, cw - 36, 40), p[1], 28, Murekkep, TextAnchor.MiddleLeft, _baslik);
            }
            // Alt imza şeridi
            float iy = k.yMax - 92f;
            Kutu(new Rect(gx, iy, gw, 1.5f), new Color(0.25f, 0.20f, 0.15f, 0.25f));
            Yaz(new Rect(gx, iy + 12, gw * 0.6f, 34), "YETKİLENDİREN: STILLHOUSE İNSAN KAYNAKLARI", 18, new Color(0.45f, 0.39f, 0.31f), TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(gx + gw * 0.55f, iy + 12, gw * 0.45f, 34), "41 HOLLIS LANE MERKEZ OFİS", 18, new Color(0.45f, 0.39f, 0.31f), TextAnchor.MiddleRight, _mono);
        }

        // ------------------------------------------------------------ tur HUD'u
        Vector2 _joyMerkez, _joy;

        void TurEkrani()
        {
            if (tur.Bitti && tur.Rapor != null && _ekran == Ekran.Tur) { RaporGoster(tur.Rapor); return; }
            var rb = tur.Robot;
            if (rb == null) return;
            EkranEtkileri();

            // --- sol üst telemetri şeridi
            float x = _solBosluk + 8f, y = 22f;
            Kutu(new Rect(x - 8, y - 6, 588, 78), new Color(0.05f, 0.06f, 0.08f, 0.54f), 18f);
            Cerceve(new Rect(x - 8, y - 6, 588, 78), new Color(1, 1, 1, 0.08f), 18f, 1.5f);

            // pil
            float pil = tur.Kalan01;
            var pr = new Rect(x + 12, y + 19, 54, 28);
            Cerceve(pr, Metin, 5f, 2f);
            Kutu(new Rect(pr.xMax, pr.y + 9, 5, 10), Metin, 2f);
            Kutu(new Rect(pr.x + 4, pr.y + 4, (pr.width - 8) * pil, pr.height - 8), pil < 0.2f ? Bakir : Metin, 3f);
            Yaz(new Rect(x + 74, y, 92, 66), $"%{pil * 100f:0}", 29, pil < 0.2f ? Bakir : Metin, TextAnchor.MiddleLeft, _mono);

            // sinyal
            float sinyal = Mathf.Min(_kaynak != null ? _kaynak.Sinyal : 1f, tur.Sinyal01);
            SinyalCubugu(new Rect(x + 170, y + 17, 44, 32), sinyal);

            // belirgin termometre widget'ı
            TermometreCiz(new Rect(x + 230, y + 6, 152, 54), tur.Sicaklik);

            // tılsım
            float tl = tur.Tilsim01;
            var tm = new Vector2(x + 416, y + 33);
            float titre = tl > 0.6f ? UnityEngine.Random.Range(-1.5f, 1.5f) * tl : 0f;
            Daire(tm + new Vector2(titre, 0), 22f + 10f * tl, new Color(Kehribar.r, Kehribar.g, Kehribar.b, 0.28f * tl));
            Halka(tm + new Vector2(titre, 0), 15f, Color.Lerp(Soluk, Kehribar, tl), 3f);
            Daire(tm + new Vector2(titre, 0), 6f, Color.Lerp(Soluk, Kehribar, tl));

            // hasar göstergesi
            for (int i = 0; i < rb.MaksHasar; i++)
                Kutu(new Rect(x + 458 + i * 26, y + 24, 18, 18), i < rb.Hasar ? Bakir : new Color(1, 1, 1, 0.20f), 4f);

            // telsiz canlı seviye çubuğu
            if (rb.TelsizAcik && tur.TelsizSeviye > 0.05f)
            {
                var tr = new Rect(x + 8, y + 78, 240, 10);
                Kutu(tr, new Color(0, 0, 0, 0.45f), 5f);
                Kutu(new Rect(tr.x + 1, tr.y + 1, (tr.width - 2) * tur.TelsizSeviye, tr.height - 2), Color.Lerp(Kehribar, Bakir, tur.TelsizSeviye), 4f);
            }

            // --- görev satırı
            if (!string.IsNullOrEmpty(tur.Gorev))
            {
                float solSinir = x + 592f;
                float sagSinir = W - _sagBosluk - 396f;
                float aralik = sagSinir - solSinir;
                Rect g;
                if (aralik >= 500f)
                {
                    float ge = Mathf.Min(820f, aralik);
                    g = new Rect(solSinir + (aralik - ge) * 0.5f, 24, ge, 58);
                }
                else
                {
                    float ge = Mathf.Min(840f, W - 200f);
                    g = new Rect((W - ge) * 0.5f, 108, ge, 52);
                }
                Kutu(g, new Color(0.05f, 0.06f, 0.08f, 0.58f), 28f);
                Cerceve(g, new Color(1, 1, 1, 0.08f), 28f, 1.5f);
                Daire(new Vector2(g.x + 28, g.center.y), 6f, Kehribar);
                Yaz(new Rect(g.x + 46, g.y, g.width - 58, g.height), tur.Gorev, 24, Metin, TextAnchor.MiddleLeft, _govde);
            }

            // --- sağ üst
            float sx = W - _sagBosluk;
            if (KucukTus(new Rect(sx - 380, 22, 180, 70), "DEFTER")) { _katman = Katman.Defter; ses?.DefterAcildi(); Titret(); }
            if (KucukTus(new Rect(sx - 186, 22, 180, 70), "MENÜ")) { _katman = Katman.Menu; Titret(); }

            // --- Kapı oku (bozukken ya da pil azken)
            if (rb.Bozuldu || pil < 0.25f)
            {
                var m = new Vector2(W * 0.5f, 160);
                Kutu(new Rect(m.x - 90, m.y - 34, 180, 68), new Color(0, 0, 0, 0.50f), 34f);
                var esk = GUI.matrix;
                GUIUtility.RotateAroundPivot(tur.KapiYonu, new Vector2(m.x - 44, m.y) * _s);
                Kutu(new Rect(m.x - 52, m.y - 4, 22, 8), Kehribar, 3f);
                Kutu(new Rect(m.x - 36, m.y - 12, 8, 24), Kehribar, 3f);
                GUI.matrix = esk;
                Yaz(new Rect(m.x - 20, m.y - 34, 100, 68), "KAPI", 24, Kehribar, TextAnchor.MiddleLeft, _mono);
            }

            // --- 360° sürükleyerek etrafa bakma (canlı robotta) + Ortaya Dön tuşu
            bool bakisKaydi = false;
            if (_robotlu && _canli != null) bakisKaydi = BakisSurukleCiz();

            // --- zayıf sinyal ve ön engel uyarıları
            bool zayifSinyal = sinyal < 0.35f || (_robotlu && link != null && link.IsWeak);
            if (zayifSinyal)
            {
                float nabiz = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 6f);
                var sr = new Rect((W - 520f) * 0.5f, 108f, 520f, 52f);
                Kutu(sr, new Color(0.68f, 0.18f, 0.10f, 0.88f * nabiz), 26f);
                Cerceve(sr, new Color(1f, 0.78f, 0.25f, 0.9f), 26f, 2f);
                Yaz(sr, "▲  KULE SİNYALİ ZAYIFLIYOR", 25, Metin, TextAnchor.MiddleCenter, _baslik);
            }
            if (derinlik != null && derinlik.CarpismaFreniAktif)
            {
                float ey = bakisKaydi ? H - 294f : H - 226f;
                var er = new Rect((W - 640f) * 0.5f, ey, 640f, 54f);
                Kutu(er, new Color(0.14f, 0.10f, 0.05f, 0.90f), 27f);
                Cerceve(er, Kehribar, 27f, 2f);
                Yaz(er, $"▲  ÖN SENSÖR: ENGEL ({derinlik.OnEngelMesafesiM * 100f:0} cm)  ·  DÖN VEYA GERİ ÇEKİL", 22, Kehribar, TextAnchor.MiddleCenter, _baslik);
            }

            // --- sabit joystick ve sürüş modu (sol alt)
            JoystickCiz();
            var vr = new Rect(x + 14, H - 398, 326, 62);
            Kutu(vr, new Color(0.05f, 0.06f, 0.08f, 0.62f), 31f);
            Cerceve(vr, PirincSoluk, 31f, 2f);
            string vites = rb.AktifVites switch { Vites.Yavas => "YAVAŞ", Vites.Hizli => "HIZLI", Vites.Duruyor => "DUR", _ => "NORMAL" };
            Yaz(vr, "SÜRÜŞ MODU: " + vites, 23, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(vr)) { tur.VitesDegistir(); Titret(); }

            // --- alt orta: 3 slotluk tek tık envanter çubuğu
            EnvanterCubuguCiz();

            // --- sağ alt: ayrı FAR, TELSİZ ve FOTO simge tuşları + kancada yakalama varsa YAKALA tuşu
            SagAltTuslarCiz(sx);

            // --- bağlam tuşu (KAPI / TAMİR / KALİBRE)
            BaglamCiz(sx);

            // --- yakalama dolum çubuğu
            if (tur.SeciliYakalama >= 0) YakalamaCiz();

            // --- bildirim (envanter çubuğunun üstünde temiz konum)
            if (Time.time < tur.BildirimZamani && !string.IsNullOrEmpty(tur.Bildirim))
            {
                float a = Mathf.Clamp01((tur.BildirimZamani - Time.time) * 2f);
                float en = Mathf.Min(920f, W - 880f);
                float by = tur.SeciliYakalama >= 0 ? H - 396f : (bakisKaydi ? H - 294f : H - 234f);
                var r = new Rect((W - en) * 0.5f, by, en, 64);
                Kutu(r, new Color(0.05f, 0.06f, 0.08f, 0.84f * a), 32f);
                Cerceve(r, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.35f * a), 32f, 1.5f);
                Yaz(r, tur.Bildirim, 26, new Color(Metin.r, Metin.g, Metin.b, a), TextAnchor.MiddleCenter, _govde);
            }

            // robot koptu uyarısı
            if (_robotlu && !RobotBagli)
            {
                var r = new Rect((W - 760) * 0.5f, H * 0.4f, 760, 120);
                Kutu(r, new Color(0.3f, 0.08f, 0.05f, 0.88f), 20f);
                Yaz(r, "Robotla bağlantı koptu\n<size=24>Robot durdu. Bağlantı dönünce devam edebilirsin.</size>", 36, Metin, TextAnchor.MiddleCenter, _baslik);
            }
        }

        void TermometreCiz(Rect r, float derece)
        {
            bool soguk = derece < 10f;
            bool sicak = derece > 26f;
            Color civa = soguk ? new Color32(115, 208, 255, 255) : sicak ? new Color32(242, 114, 72, 255) : new Color32(236, 200, 128, 255);
            Kutu(r, new Color(1f, 1f, 1f, soguk || sicak ? 0.12f : 0.05f), 14f);
            if (soguk || sicak) Cerceve(r, new Color(civa.r, civa.g, civa.b, 0.65f), 14f, 1.5f);

            // Cam tüp + hazne
            float tx = r.x + 22f;
            float ty = r.y + 8f;
            Cerceve(new Rect(tx - 5f, ty, 10f, 28f), new Color(1, 1, 1, 0.55f), 5f, 1.5f);
            float dolum = Mathf.Clamp01((derece + 5f) / 40f);
            float ch = Mathf.Max(5f, 22f * dolum);
            Kutu(new Rect(tx - 3f, ty + 26f - ch, 6f, ch), civa, 3f);
            Daire(new Vector2(tx, ty + 32f), 8.5f, civa);
            Halka(new Vector2(tx, ty + 32f), 9.5f, new Color(1, 1, 1, 0.55f), 1.5f);

            Yaz(new Rect(r.x + 42f, r.y + 2f, r.width - 48f, 34f), $"{derece:0}°C", 29, civa, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(r.x + 44f, r.y + 32f, r.width - 50f, 20f), soguk ? "SOĞUK!" : sicak ? "SICAK!" : "TERMOMETRE", 13, soguk || sicak ? civa : Soluk, TextAnchor.MiddleLeft, _mono);
        }

        void EnvanterCubuguCiz()
        {
            const float ke = 158f, kh = 122f, ara = 14f;
            float topEn = ke * 3f + ara * 2f;
            float x0 = (W - topEn) * 0.5f;
            float y0 = H - kh - 24f;

            // Arka plan kapsülü
            Kutu(new Rect(x0 - 14f, y0 - 10f, topEn + 28f, kh + 20f), new Color(0.05f, 0.06f, 0.08f, 0.58f), 22f);
            Cerceve(new Rect(x0 - 14f, y0 - 10f, topEn + 28f, kh + 20f), new Color(1, 1, 1, 0.09f), 22f, 1.5f);

            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;
            for (int i = 0; i < 3; i++)
            {
                var s = tur.Slotlar[i];
                var sr = new Rect(x0 + i * (ke + ara), y0, ke, kh);
                bool kancada = tur.SeciliYakalama == i && s.Dolu;
                bool basili = Basili(sr);
                Color kenar = !s.Dolu ? new Color(1, 1, 1, 0.08f) : kancada ? Bakir : (s.Yakalama ? new Color(0.88f, 0.48f, 0.34f, 0.85f) : Pirinc);
                Color dolgu = !s.Dolu ? new Color(0.08f, 0.09f, 0.11f, 0.45f)
                    : kancada ? new Color(0.65f, 0.24f, 0.16f, basili ? 0.82f : 0.62f)
                    : new Color(0.11f, 0.13f, 0.16f, basili ? 0.96f : 0.84f);
                Kutu(sr, dolgu, 16f);
                Cerceve(sr, kenar, 16f, kancada ? 3f : 2f);

                // Sol üst slot numarası
                Yaz(new Rect(sr.x + 10, sr.y + 6, 26, 22), (i + 1).ToString(), 17, s.Dolu ? Pirinc : Soluk, TextAnchor.UpperLeft, _mono);

                if (s.Dolu)
                {
                    Ikon(new Rect(sr.x + (ke - 56f) * 0.5f, sr.y + 12f, 56f, 56f), SlotIkon(s));
                    string etiket = Buyuk(s.Ad);
                    Yaz(new Rect(sr.x + 6, sr.y + 72f, ke - 12f, 28f), etiket, etiket.Length > 9 ? 18 : 21, Metin, TextAnchor.MiddleCenter, _baslik);
                    string alt = kancada ? "KANCADA" : (s.Yakalama ? "TAK" : "BIRAK");
                    Yaz(new Rect(sr.x + 6, sr.y + 96f, ke - 12f, 20f), alt, 14, kancada ? Kehribar : Soluk, TextAnchor.MiddleCenter, _mono);
                    if (!s.Yakalama && s.Kalan > 1)
                    {
                        var rozet = new Rect(sr.xMax - 42f, sr.y + 6f, 36f, 24f);
                        Kutu(rozet, Kehribar, 12f);
                        Yaz(rozet, $"×{s.Kalan}", 16, Celik, TextAnchor.MiddleCenter, _mono);
                    }
                }
                else
                {
                    Yaz(sr, "BOŞ", 20, new Color(1, 1, 1, 0.20f), TextAnchor.MiddleCenter, _mono);
                }

                bool tusTik = Tik(sr) || (kb != null && ((i == 0 && kb.digit1Key.wasPressedThisFrame) || (i == 1 && kb.digit2Key.wasPressedThisFrame) || (i == 2 && kb.digit3Key.wasPressedThisFrame)));
                if (tusTik)
                {
                    if (s.Dolu) { tur.SlotKullan(i); Titret(); }
                    else ses?.DonanimUyariCal();
                }
            }
        }

        void SagAltTuslarCiz(float sx)
        {
            var rb = tur.Robot;
            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;

            // Kancada yakalama aleti varsa üstte büyük basılı tutma tuşu
            bool kancada = tur.SeciliYakalama >= 0 && tur.Slotlar[tur.SeciliYakalama].Dolu;
            if (kancada)
            {
                var yr = new Rect(sx - 310f, H - 284f, 280f, 88f);
                var yp = Sahibi("yakala") ?? Yakala(yr, "yakala");
                bool basili = yp != null && !yp.Bitti;
                tur.YakalamaBasili = basili;
                Kutu(yr, basili ? new Color(0.86f, 0.32f, 0.20f, 0.96f) : new Color(0.68f, 0.24f, 0.16f, 0.88f), 22f);
                Cerceve(yr, Kehribar, 22f, basili ? 3.5f : 2.5f);
                Yaz(new Rect(yr.x, yr.y + 8f, yr.width, 40f), Buyuk(tur.Slotlar[tur.SeciliYakalama].Ad), 28, Metin, TextAnchor.MiddleCenter, _baslik);
                Yaz(new Rect(yr.x, yr.y + 48f, yr.width, 28f), "YAKALA  ·  BASILI TUT", 18, Kehribar, TextAnchor.MiddleCenter, _mono);
            }
            else
            {
                tur.YakalamaBasili = false;
            }

            // 1) FAR (sol)
            var farM = new Vector2(sx - 350f, H - 100f);
            float farR = 54f;
            var farRect = new Rect(farM.x - farR, farM.y - farR, farR * 2f, farR * 2f);
            bool farBas = Basili(farRect);
            Daire(farM, farR, rb.FarAcik ? new Color(0.95f, 0.72f, 0.30f, 0.92f) : new Color(0.06f, 0.08f, 0.10f, farBas ? 0.85f : 0.66f));
            Halka(farM, farR, rb.FarAcik ? Kehribar : PirincSoluk, 2.5f);
            FarSimgesiCiz(new Vector2(farM.x, farM.y - 10f), rb.FarAcik ? Celik : Metin, rb.FarAcik);
            Yaz(new Rect(farM.x - farR, farM.y + 18f, farR * 2f, 26f), "FAR", 18, rb.FarAcik ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(farRect) || (kb != null && kb.fKey.wasPressedThisFrame)) { tur.FarDegistir(); Titret(); }

            // 2) TELSİZ (orta)
            var telM = new Vector2(sx - 224f, H - 100f);
            float telR = 54f;
            var telRect = new Rect(telM.x - telR, telM.y - telR, telR * 2f, telR * 2f);
            bool telBas = Basili(telRect);
            bool telAcik = rb.TelsizAcik;
            Color telDolgu = telAcik ? new Color(0.82f, 0.56f, 0.22f, 0.86f) : new Color(0.06f, 0.08f, 0.10f, telBas ? 0.85f : 0.66f);
            Daire(telM, telR, telDolgu);
            Halka(telM, telR, telAcik ? Kehribar : PirincSoluk, 2.5f);
            TelsizSimgesiCiz(new Vector2(telM.x, telM.y - 10f), telAcik ? Celik : Soluk, telAcik);
            Yaz(new Rect(telM.x - telR, telM.y + 18f, telR * 2f, 26f), "TELSİZ", 17, telAcik ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(telRect) || (kb != null && kb.tKey.wasPressedThisFrame)) { tur.TelsizDegistir(); Titret(); }

            // 3) FOTO (sağ, ana aksiyon)
            var fotoM = new Vector2(sx - 88f, H - 110f);
            float fotoR = 64f;
            var fotoRect = new Rect(fotoM.x - fotoR, fotoM.y - fotoR, fotoR * 2f, fotoR * 2f);
            bool fotoBas = Basili(fotoRect);
            Daire(fotoM, fotoR, new Color(0.08f, 0.10f, 0.12f, fotoBas ? 0.92f : 0.74f));
            Halka(fotoM, fotoR, Pirinc, 3f);
            Halka(fotoM, fotoR - 6f, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.25f), 1.5f);
            FotoSimgesiCiz(new Vector2(fotoM.x, fotoM.y - 11f), Metin);
            Yaz(new Rect(fotoM.x - fotoR, fotoM.y + 22f, fotoR * 2f, 28f), "FOTO", 19, Kehribar, TextAnchor.MiddleCenter, _baslik);
            if (Tik(fotoRect) || (kb != null && kb.cKey.wasPressedThisFrame)) { tur.FotografCek(); Titret(); }
        }

        void FarSimgesiCiz(Vector2 m, Color c, bool acik)
        {
            // Far gövdesi (sola yuvarlak yarım kapsül)
            Kutu(new Rect(m.x - 20f, m.y - 12f, 20f, 24f), c, 10f);
            Kutu(new Rect(m.x - 6f, m.y - 12f, 8f, 24f), c, 2f);
            // 3 ışık huzmesi çizgisi
            float a = acik ? 1f : 0.55f;
            Color ic = new Color(c.r, c.g, c.b, a);
            Kutu(new Rect(m.x + 8f, m.y - 11f, 14f, 3.5f), ic, 1.5f);
            Kutu(new Rect(m.x + 8f, m.y - 1.5f, 17f, 3.5f), ic, 1.5f);
            Kutu(new Rect(m.x + 8f, m.y + 8f, 14f, 3.5f), ic, 1.5f);
        }

        void TelsizSimgesiCiz(Vector2 m, Color c, bool acik)
        {
            // Gövde + anten + hoparlör çizgileri
            Kutu(new Rect(m.x - 14f, m.y - 10f, 24f, 26f), c, 5f);
            Kutu(new Rect(m.x + 2f, m.y - 24f, 4f, 16f), c, 2f);
            Color oyuk = acik ? new Color(0.90f, 0.65f, 0.28f, 0.9f) : new Color(0.08f, 0.10f, 0.12f, 0.9f);
            Kutu(new Rect(m.x - 9f, m.y - 4f, 14f, 6f), oyuk, 2f);
            Kutu(new Rect(m.x - 9f, m.y + 6f, 14f, 3f), oyuk, 1.5f);
            if (acik)
            {
                // Canlı yayın dalgası
                Halka(new Vector2(m.x + 12f, m.y - 18f), 7f, c, 2f);
            }
        }

        void FotoSimgesiCiz(Vector2 m, Color c)
        {
            // Vizör çıkıntısı + kamera gövdesi + mercek
            Kutu(new Rect(m.x - 10f, m.y - 20f, 20f, 8f), c, 3f);
            Kutu(new Rect(m.x - 24f, m.y - 14f, 48f, 32f), c, 7f);
            Daire(new Vector2(m.x, m.y + 2f), 11f, new Color(0.08f, 0.10f, 0.12f));
            Halka(new Vector2(m.x, m.y + 2f), 7.5f, Kehribar, 2f);
            Daire(new Vector2(m.x + 15f, m.y - 7f), 2.5f, Bakir);
        }

        void EnerjiSimgeCiz(Rect r, int i, Color c)
        {
            var m = r.center;
            float s = Mathf.Min(r.width, r.height) * 0.5f;
            switch (i)
            {
                case 0: // Madde: katı eşkenar küp / elmas
                    var e0 = GUI.matrix;
                    GUIUtility.RotateAroundPivot(45f, m * _s);
                    Cerceve(new Rect(m.x - s * 0.55f, m.y - s * 0.55f, s * 1.1f, s * 1.1f), c, 3f, 2.5f);
                    Kutu(new Rect(m.x - s * 0.24f, m.y - s * 0.24f, s * 0.48f, s * 0.48f), c, 2f);
                    GUI.matrix = e0;
                    break;
                case 1: // Ses: 3 ses dalgası çubuğu + halka
                    Kutu(new Rect(m.x - s * 0.55f, m.y - s * 0.28f, s * 0.22f, s * 0.56f), c, 3f);
                    Kutu(new Rect(m.x - s * 0.11f, m.y - s * 0.62f, s * 0.22f, s * 1.24f), c, 3f);
                    Kutu(new Rect(m.x + s * 0.33f, m.y - s * 0.38f, s * 0.22f, s * 0.76f), c, 3f);
                    break;
                case 2: // Isı: alev / termal damla
                    Halka(new Vector2(m.x, m.y + s * 0.12f), s * 0.48f, c, 2.5f);
                    Daire(new Vector2(m.x, m.y + s * 0.14f), s * 0.25f, c);
                    Kutu(new Rect(m.x - s * 0.10f, m.y - s * 0.68f, s * 0.20f, s * 0.52f), c, 3f);
                    break;
                case 3: // Işık: güneş / parlama
                    Daire(m, s * 0.28f, c);
                    Kutu(new Rect(m.x - s * 0.08f, m.y - s * 0.72f, s * 0.16f, s * 1.44f), c, 2f);
                    Kutu(new Rect(m.x - s * 0.72f, m.y - s * 0.08f, s * 1.44f, s * 0.16f), c, 2f);
                    break;
                default: // Elektrik: şimşek
                    var e4 = GUI.matrix;
                    GUIUtility.RotateAroundPivot(22f, m * _s);
                    Kutu(new Rect(m.x - s * 0.14f, m.y - s * 0.66f, s * 0.26f, s * 0.74f), c, 2f);
                    Kutu(new Rect(m.x - s * 0.26f, m.y - s * 0.10f, s * 0.54f, s * 0.22f), c, 2f);
                    Kutu(new Rect(m.x - s * 0.08f, m.y - s * 0.02f, s * 0.26f, s * 0.72f), c, 2f);
                    GUI.matrix = e4;
                    break;
            }
        }

        bool KucukTus(Rect r, string s)
        {
            bool b = Basili(r);
            Kutu(r, new Color(0.05f, 0.06f, 0.08f, b ? 0.78f : 0.56f), 16f);
            Cerceve(r, PirincSoluk, 16f, 2f);
            Yaz(r, s, 26, Metin, TextAnchor.MiddleCenter, _baslik);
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

        bool BakisSurukleCiz()
        {
            var alan = new Rect(W * 0.24f, 110f, W * 0.54f, H - 310f);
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

            bool kaydi = Mathf.Abs(_canli.BakisYaw) > 5f || Mathf.Abs(_canli.BakisPitch) > 5f;
            if (kaydi)
            {
                var or = new Rect((W - 250f) * 0.5f, H - 224f, 250f, 54f);
                Kutu(or, new Color(0.06f, 0.08f, 0.10f, 0.88f), 27f);
                Cerceve(or, Kehribar, 27f, 2f);
                Yaz(or, "ORTAYA DÖN", 24, Kehribar, TextAnchor.MiddleCenter, _baslik);
                if (Tik(or)) { _bakisMerkezle = true; Titret(); }
            }
            return kaydi;
        }

        void JoystickCiz()
        {
            const float R = 130f;
            _joyMerkez = new Vector2(_solBosluk + 185f, H - 185f);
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
            Daire(_joyMerkez, R, new Color(0.05f, 0.06f, 0.08f, 0.48f));
            Halka(_joyMerkez, R, _joy.sqrMagnitude > 0.01f ? Kehribar : new Color(1, 1, 1, 0.36f), 2.5f);
            // İnce yön kılavuzu noktaları
            Daire(_joyMerkez + new Vector2(0, -R + 14), 3.5f, new Color(1, 1, 1, 0.25f));
            Daire(_joyMerkez + new Vector2(0, R - 14), 3.5f, new Color(1, 1, 1, 0.18f));
            Daire(_joyMerkez + new Vector2(-R + 14, 0), 3.5f, new Color(1, 1, 1, 0.18f));
            Daire(_joyMerkez + new Vector2(R - 14, 0), 3.5f, new Color(1, 1, 1, 0.18f));
            var tp = _joyMerkez + new Vector2(_joy.x, -_joy.y) * (R * 0.78f);
            Daire(tp, 50f, new Color(1, 1, 1, _joy.sqrMagnitude > 0.01f ? 0.65f : 0.30f));
            Halka(tp, 50f, Pirinc, 2.5f);
        }

        void BaglamCiz(float sx)
        {
            string t = tur.BaglamTusu;
            bool tamir = t == "TAMİR" || t == "KALİBRE";
            var r = new Rect(sx - 300, H * 0.40f, 280, 92);
            if (string.IsNullOrEmpty(t)) { tur.TamirEt(false, Time.deltaTime); return; }
            bool b = Basili(r);
            Kutu(r, b ? new Color(0.8f, 0.58f, 0.2f, 0.95f) : new Color(0.95f, 0.71f, 0.27f, 0.90f), 20f);
            Yaz(r, t, 38, Celik, TextAnchor.MiddleCenter, _baslik);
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
                Titret();
                if (t == "KAPI") _katman = Katman.Kapi;
                else tur.BaglamTusunaBas();
            }
        }

        void YakalamaCiz()
        {
            var s = tur.Slotlar[tur.SeciliYakalama];
            float en = 520f;
            var r = new Rect((W - en) * 0.5f, H - 270f, en, 96f);
            Kutu(r, new Color(0.05f, 0.06f, 0.08f, 0.72f), 18f);
            Cerceve(r, Bakir, 18f, 2f);
            Yaz(new Rect(r.x + 20, r.y + 8, en - 40, 30), Buyuk(s.Ad) + "  ·  " + DurumAdi(tur.YakalamaDurum), 22, Metin, TextAnchor.MiddleLeft, _mono);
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

        static readonly string[] EnerjiIpucuKisa =
        {
            "Tuz üzerinde ayak izi veya temas",
            "Diyapazonda yankı veya fısıltı",
            "Mumda titreşim veya sert soğuma",
            "Prizmada parlama veya ışık oyunu",
            "Ampulde kıvılcım veya parazit",
        };

        void DefterKatmani()
        {
            var r = KatmanKutusu(Mathf.Min(1740f, W - 120f), 930f, _defterSekme == 0 ? "Teşhis Defteri" : "Saha Kitabı");
            if (KucukSekme(new Rect(r.xMax - 560, r.y + 24, 200, 50), "DEFTER", _defterSekme == 0)) _defterSekme = 0;
            if (KucukSekme(new Rect(r.xMax - 350, r.y + 24, 200, 50), "KİTAP", _defterSekme == 1)) _defterSekme = 1;
            var ic = new Rect(r.x + 36, r.y + 106, r.width - 72, r.height - 134);
            if (_defterSekme == 1)
            {
                if (_kitap == null || _kitap.Count == 0) { Yaz(ic, "Saha Kitabı yüklenemedi.", 28, Soluk, TextAnchor.MiddleCenter); return; }
                float le = 320f;
                for (int i = 0; i < _kitap.Count && i < 12; i++)
                {
                    var sr = new Rect(ic.x, ic.y + i * 62, le, 56);
                    bool sec = _kitapSayfa == i;
                    Kutu(sr, sec ? new Color(0.95f, 0.71f, 0.27f, 0.16f) : new Color(1, 1, 1, 0.03f), 12f);
                    if (sec) Kutu(new Rect(sr.x, sr.y + 10, 5, sr.height - 20), Kehribar, 2.5f);
                    var pt = YaratikPortre(i);
                    if (pt != null) Ikon(new Rect(sr.x + 14, sr.y + 8, 40, 40), pt);
                    Yaz(new Rect(sr.x + (pt != null ? 64 : 20), sr.y, le - 72, sr.height), _kitap[i].Baslik, 25, sec ? Kehribar : Metin, TextAnchor.MiddleLeft, _baslik);
                    if (Tik(sr)) { _kitapSayfa = i; _defterKitapKaydir = 0f; ses?.DefterAcildi(); }
                }
                var s = _kitap[Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1)];
                KitapSayfasiCiz(new Rect(ic.x + le + 28, ic.y, ic.width - le - 28, ic.height), s, _kitapSayfa, ref _defterKitapKaydir);
                return;
            }

            var defter = tur.Cekirdek.Defter;
            // Sol sütun: 5 renkli enerji kartı (yeni geometrik simgeler + kısa sensör notu)
            float solEn = 500f;
            Baslik(new Rect(ic.x, ic.y, solEn, 30), "KANITLAR  ·  DOKUN: VAR / YOK / BOŞ", 19);
            for (int i = 0; i < 5; i++)
            {
                var e = (Enerji)i;
                var isr = defter.IsaretGetir(e);
                Color ec = EnerjiRenk[i];
                var sr = new Rect(ic.x, ic.y + 42 + i * 124, solEn, 112);
                bool varMi = isr == DefterIsareti.Var;
                bool yokMu = isr == DefterIsareti.Yok;
                Kutu(sr, varMi ? new Color(ec.r, ec.g, ec.b, 0.14f) : new Color(0.11f, 0.13f, 0.16f, yokMu ? 0.55f : 0.92f), 16f);
                Cerceve(sr, varMi ? ec : new Color(1, 1, 1, yokMu ? 0.04f : 0.10f), 16f, varMi ? 2.5f : 1.5f);
                Kutu(new Rect(sr.x, sr.y + 16, 6, sr.height - 32), yokMu ? new Color(1, 1, 1, 0.12f) : ec, 3f);

                // Yeni çizilmiş renkli enerji rozeti
                var roz = new Rect(sr.x + 20, sr.y + 22, 68, 68);
                Kutu(roz, new Color(0.06f, 0.08f, 0.10f, 0.85f), 14f);
                Cerceve(roz, new Color(ec.r, ec.g, ec.b, yokMu ? 0.25f : 0.65f), 14f, 1.5f);
                EnerjiSimgeCiz(new Rect(roz.x + 12, roz.y + 12, 44, 44), i, yokMu ? new Color(ec.r, ec.g, ec.b, 0.30f) : ec);

                Yaz(new Rect(sr.x + 104, sr.y + 18, 250, 36), Buyuk(TurOyunu.EnerjiAdi(e)), 29, yokMu ? Soluk : Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sr.x + 104, sr.y + 54, 260, 42), EnerjiIpucuKisa[i], 18, yokMu ? new Color(1, 1, 1, 0.25f) : Soluk, TextAnchor.UpperLeft, _govde, true);

                var cip = new Rect(sr.xMax - 118, sr.y + 32, 100, 48);
                Kutu(cip, varMi ? ec : yokMu ? new Color(0.32f, 0.35f, 0.40f) : new Color(1, 1, 1, 0.07f), 24f);
                Yaz(cip, varMi ? "VAR" : yokMu ? "YOK" : "—", 22, varMi ? Celik : Metin, TextAnchor.MiddleCenter, _mono);
                if (Tik(sr)) { tur.DefterIsaret(e); ses?.DefterAcildi(); Titret(); }
            }

            // Sağ taraf: 2×5 yaratık kataloğu
            var aday = defter.UyanYaratiklar();
            float gx = ic.x + solEn + 32f, ge = ic.width - solEn - 32f;
            Baslik(new Rect(gx, ic.y, ge, 30), $"OLASI TÜRLER: {aday.Count}  ·  TEŞHİS İÇİN KARTA DOKUN", 19);
            float ke = (ge - 4 * 14f) / 5f;
            float kh = 278f;
            for (int i = 0; i < 10; i++)
            {
                var y = StillhouseKatalog.Getir((YaratikId)i);
                bool uyar = aday.Exists(a => a.Id == y.Id);
                bool sec = defter.SeciliTeshis.HasValue && defter.SeciliTeshis.Value == y.Id;
                var k = new Rect(gx + (i % 5) * (ke + 14f), ic.y + 42 + (i / 5) * (kh + 14f), ke, kh);
                Kutu(k, sec ? new Color(0.95f, 0.71f, 0.27f, 0.20f) : new Color(0.11f, 0.13f, 0.16f, uyar ? 0.94f : 0.48f), 16f);
                Cerceve(k, sec ? Kehribar : new Color(1, 1, 1, uyar ? 0.12f : 0.04f), 16f, sec ? 3f : 1.5f);

                var pt = YaratikPortre(i);
                if (pt != null)
                {
                    float pb = 116f;
                    var pr = new Rect(k.x + (k.width - pb) * 0.5f, k.y + 14, pb, pb);
                    Kutu(pr, new Color(0.06f, 0.08f, 0.10f, uyar ? 0.65f : 0.25f), 14f);
                    Ikon(new Rect(pr.x + 4, pr.y + 4, pb - 8, pb - 8), pt, uyar ? Color.white : new Color(1, 1, 1, 0.18f));
                }
                Yaz(new Rect(k.x + 8, k.y + 138, k.width - 16, 36), y.Ad, 24, uyar ? Metin : new Color(1, 1, 1, 0.28f), TextAnchor.MiddleCenter, _baslik);

                // 3 renkli enerji simgesi rozeti
                float eb = 44f, eAra = 10f;
                float ex0 = k.x + (k.width - (y.Enerjiler.Length * eb + (y.Enerjiler.Length - 1) * eAra)) * 0.5f;
                for (int j = 0; j < y.Enerjiler.Length; j++)
                {
                    int ei = (int)y.Enerjiler[j];
                    Color ec = EnerjiRenk[ei];
                    bool isaretliVar = defter.IsaretGetir(y.Enerjiler[j]) == DefterIsareti.Var;
                    var er = new Rect(ex0 + j * (eb + eAra), k.y + 182, eb, eb);
                    Kutu(er, isaretliVar ? new Color(ec.r, ec.g, ec.b, 0.24f) : new Color(0.06f, 0.08f, 0.10f, uyar ? 0.72f : 0.28f), 10f);
                    if (isaretliVar) Cerceve(er, ec, 10f, 1.5f);
                    EnerjiSimgeCiz(new Rect(er.x + 9, er.y + 9, eb - 18, eb - 18), ei, uyar ? ec : new Color(ec.r, ec.g, ec.b, 0.22f));
                }

                if (!uyar) Kutu(new Rect(k.x + 18, k.y + 155, k.width - 36, 2.5f), new Color(1, 1, 1, 0.28f));
                if (sec)
                {
                    var dm = new Rect(k.x + 22, k.yMax - 42, k.width - 44, 30);
                    Kutu(dm, Kehribar, 15f);
                    Yaz(dm, "TEŞHİS", 19, Celik, TextAnchor.MiddleCenter, _mono);
                }
                if (Tik(k)) { tur.Teshis(sec ? (YaratikId?)null : y.Id); Titret(); }
            }

            // Alt bilgi ve hızlı kitap geçiş şeridi
            var alt = new Rect(gx, ic.yMax - 92, ge, 86);
            Kutu(alt, new Color(0.07f, 0.09f, 0.11f, 0.90f), 14f);
            Cerceve(alt, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.25f), 14f, 1.5f);
            if (defter.SeciliTeshis.HasValue)
            {
                int secIdx = (int)defter.SeciliTeshis.Value;
                var secY = StillhouseKatalog.Getir(defter.SeciliTeshis.Value);
                Yaz(new Rect(alt.x + 22, alt.y + 10, alt.width - 260, 32), $"SEÇİLİ TEŞHİS: {Buyuk(secY.Ad)}", 23, Kehribar, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(alt.x + 22, alt.y + 44, alt.width - 260, 32), "Turu Kapı'da bitirdiğinde bu teşhis şirket raporuna yazılır.", 20, Soluk, TextAnchor.MiddleLeft, _govde);
                if (Tus(new Rect(alt.xMax - 224, alt.y + 16, 206, 54), "KİTAPTA GÖR ›", false, true, 22))
                {
                    _kitapSayfa = Mathf.Clamp(secIdx, 0, Mathf.Max(0, _kitap.Count - 1));
                    _defterKitapKaydir = 0f;
                    _defterSekme = 1;
                }
            }
            else
            {
                Yaz(new Rect(alt.x + 24, alt.y, alt.width - 48, alt.height), "Sol sütundan gördüğün kanıtları işaretle. Elenen türler solar, kalan adaylardan birine dokunup teşhis koy.", 22, Soluk, TextAnchor.MiddleLeft, _govde, true);
            }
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
            string pt = ucret == 0 ? "PORTAL AÇ  ·  YENİ PİL VE ALETLER  (ÜCRETSİZ)" : $"PORTAL AÇ  ·  YENİ PİL VE ALETLER  (-{ucret} SK)";
            if (Tus(new Rect(r.x + 40, r.y + 320, r.width - 80, 84), pt, false, Ilerleme.V.Para >= ucret, 28))
            {
                if (tur.PortalAc() >= 0)
                {
                    tur.PilYenile();
                    for (int i = 0; i < 3; i++) if (!tur.Slotlar[i].Dolu) tur.Slotlar[i] = _yukleme[i];
                    _katman = Katman.Yok;
                }
            }
            KrediSimge(new Vector2(r.x + 54, r.y + 440), 14f, Kehribar);
            Yaz(new Rect(r.x + 78, r.y + 420, r.width - 120, 40), $"Bakiye: {Ilerleme.V.Para} SK", 26, Kehribar, TextAnchor.MiddleLeft, _mono);
            if (Tus(new Rect(r.x + 40, r.yMax - 110, 360, 76), "SAHAYA DÖN")) _katman = Katman.Yok;
        }

        // ------------------------------------------------------------ rapor
        int _sonDaktilo;

        string RaporMetni(KayitliRapor r)
        {
            var sb = new StringBuilder();
            sb.Append("STILLHOUSE INC.  ·  SAHA RAPORU\n\n");
            sb.Append($"Vaka       : {Ilerleme.VakaAdi(r.IsNo)} (#{r.IsNo:00})\nAdres      : {r.Adres}\nTarih      : {r.Tarih}\n\n");
            string tes = r.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)r.Teshis).Ad : "Teşhis konmadı";
            string ger = StillhouseKatalog.Getir((YaratikId)r.GercekTur).Ad;
            sb.Append($"Teşhis     : {tes}\nGerçek Tür : {ger}\n");
            var kanitlar = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                int v = Mathf.Clamp(r.Isaretler[i], 0, 2);
                if (v == 1) kanitlar.Add(TurOyunu.EnerjiAdi((Enerji)i) + " (VAR)");
                else if (v == 2) kanitlar.Add(TurOyunu.EnerjiAdi((Enerji)i) + " (YOK)");
            }
            sb.Append("Kanıtlar   : ").Append(kanitlar.Count > 0 ? string.Join(", ", kanitlar) : "İşaretlenmedi").Append('\n');
            if (r.YakalamaIsi) sb.Append("Yakalama   : ").Append(r.Yakalama == 1 ? "yakalandı" : r.Yakalama == 3 ? "başarısız" : "bırakıldı").Append('\n');
            sb.Append($"Fotoğraf   : {r.Foto}\nPortal     : {r.Portal}\n");
            if (r.Bozuldu) sb.Append("Robot      : bozuldu, sigorta kesildi\n");
            if (r.Denemeler.Count > 0) { sb.Append("\nDenemeler\n"); foreach (var d in r.Denemeler) sb.Append("  · ").Append(d).Append('\n'); }
            if (r.Olaylar.Count > 0) { sb.Append("\nOlaylar\n"); foreach (var d in r.Olaylar) sb.Append("  · ").Append(d).Append('\n'); }
            sb.Append($"\nKazanç {r.Kazanc} SK   Gider {r.Gider} SK   Net {(r.Net >= 0 ? "+" : "")}{r.Net} SK   +{r.Tp} TP\n");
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
                Yaz(new Rect(k.x + 60, k.y + 40, k.width - 120, 36), "GÖNDEREN: " + e.Kimden, 24, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _mono);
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
