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
        Font _baslik, _govde, _mono, _kitapFont, _kitapBaslikFont;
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
            try
            {
                string[] serifler = { "Georgia", "Palatino Linotype", "Cambria", "Times New Roman", "Serif" };
                _kitapFont = Font.CreateDynamicFontFromOSFont(serifler, 24) ?? _govde;
                _kitapBaslikFont = Font.CreateDynamicFontFromOSFont(serifler, 44) ?? _baslik;
            }
            catch
            {
                _kitapFont = _govde;
                _kitapBaslikFont = _baslik;
            }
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
                case Katman.Ayarlar: AyarlarKatmani(); break;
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

        // ------------------------------------------------------------ açılış & bağlantı ekranı (sol kurumsal panel, sağda net 3B ofis)
        void BaglantiEkrani()
        {
            // Sol tarafta temiz, derin atmosferik geçiş — sağda 3B ofis masası ve eşyalar net görünür
            GUI.DrawTexture(new Rect(0, 0, W * 0.72f, H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.98f), 0f, 0f);
            Kutu(new Rect(0, 0, W * 0.44f, H), new Color(0.03f, 0.04f, 0.05f, 0.76f));
            Kutu(new Rect(W * 0.44f, 64, 1.5f, H - 128), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.22f));
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.40f), 0f, 0f);

            float x = _solBosluk + 64f;
            bool bagli = RobotBagli;
            bool wifiYok = Application.isMobilePlatform && Application.internetReachability != NetworkReachability.ReachableViaLocalAreaNetwork;
            var st = _panel.Status;
            bool kurulumModu = bagli && st != null && st.mod == "kurulum";
            float gecen = Time.unscaledTime - _aramaBaslangic;
            bool bulunamadi = !bagli && !wifiYok && gecen > 6f;

            // Üst sol kurumsal başlık (poster logosu ve gereksiz adres etiketi kaldırıldı, sade ve güçlü tipografi)
            Yaz(new Rect(x, 148, 620, 72), "STILLHOUSE INC.", 68, Metin, TextAnchor.MiddleLeft, _baslik);
            Kutu(new Rect(x, 232, 92, 3f), Kehribar, 1.5f);
            Kutu(new Rect(x + 104, 233, 496, 1f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.22f));

            // Durum satırı — başlık ve açıklama aynı sol x hizasında!
            Color nokta = wifiYok ? Bakir : kurulumModu ? Kehribar : bagli ? Yesil : (bulunamadi ? Pirinc : Kehribar);
            float nabiz = bagli ? 1f : (0.45f + 0.55f * Mathf.Sin(Time.unscaledTime * 3.8f));
            Daire(new Vector2(x - 24f, 322f), 7.5f, new Color(nokta.r, nokta.g, nokta.b, nabiz));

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
            Yaz(new Rect(x, 292, 640, 60), baslikDurum, 40, Metin, TextAnchor.MiddleLeft, _baslik);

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
            Yaz(new Rect(x, 366, 620, 130), aciklama, 27, new Color(0.84f, 0.85f, 0.82f), TextAnchor.UpperLeft, _govde, true);

            if (_robotKapatildi != "")
                Yaz(new Rect(x, 514, 620, 44), _robotKapatildi, 23, Kehribar, TextAnchor.MiddleLeft, _govde, true);

            // Ana eylem tuşları (duruma göre tek net adım)
            float by = 568f;
            if (wifiYok)
            {
                if (Tus(new Rect(x, by, 420, 78), "WI-FI AYARLARINI AÇ", true, true, 28)) WifiAyarlariniAc();
            }
            else if (kurulumModu)
            {
                if (Tus(new Rect(x, by, 420, 78), "WI-FI AĞI SEÇ", true, true, 30)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bagli)
            {
                if (Tus(new Rect(x, by, 310, 78), "OFİSE GİR", true, true, 30)) RobotlaOyna();
                if (Tus(new Rect(x + 328, by, 240, 78), "WI-FI AYARLARI", false, true, 24)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bulunamadi || _agGecisHedef != "")
            {
                if (Tus(new Rect(x, by, 380, 78), "ROBOT AĞINA BAĞLAN", true, true, 28)) WifiAyarlariniAc();
                if (Tus(new Rect(x + 398, by, 210, 78), "TEKRAR ARA", false, true, 24))
                {
                    _aramaBaslangic = Time.unscaledTime;
                    _robotKapatildi = "";
                    link?.FindRobot();
                }
            }
            else
            {
                var cb = new Rect(x, by + 24, 340, 6);
                Kutu(cb, new Color(1, 1, 1, 0.14f), 3f);
                float p = (Time.unscaledTime * 0.7f) % 1f;
                Kutu(new Rect(cb.x + cb.width * p * 0.65f, cb.y, cb.width * 0.35f, cb.height), Pirinc, 3f);
                if (Tus(new Rect(x, by + 58, 320, 62), "ROBOT AĞINA BAĞLAN", false, true, 23)) WifiAyarlariniAc();
            }

            // Sol alt: 3B Simülasyon Ev (robotsuz özgür oynanış) + ikincil Kayıtlı Oda seçeneği
            Kutu(new Rect(x, H - 156, 600, 1f), new Color(1, 1, 1, 0.08f));
            Yaz(new Rect(x, H - 142, 540, 28), "ROBOT YANINDA DEĞİL Mİ? ÖZGÜRCE TEST ET", 17, Soluk, TextAnchor.MiddleLeft, _mono);
            var simR = new Rect(x, H - 104, 344, 58);
            Kutu(simR, new Color(0.08f, 0.10f, 0.12f, 0.90f), 12f);
            Cerceve(simR, Kehribar, 12f, 1.8f);
            Yaz(simR, "SİMÜLASYON EVDE OYNA  ›", 23, Kehribar, TextAnchor.MiddleCenter, _baslik);
            if (Tik(simR)) SimulasyonlaOyna();

            if (_kayitVar)
            {
                var kr = new Rect(x + 360, H - 104, 210, 58);
                Kutu(kr, new Color(0.06f, 0.08f, 0.10f, 0.72f), 12f);
                Cerceve(kr, PirincSoluk, 12f, 1.2f);
                Yaz(kr, "Kayıtlı Oda", 21, Soluk, TextAnchor.MiddleCenter, _govde);
                if (Tik(kr)) RobotsuzOyna();
            }

            float sx = W - _sagBosluk - 28f;
            if (bagli)
            {
                var kp = new Rect(sx - 220, H - 96, 220, 56);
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

        // ------------------------------------------------------------ sinematik hikâye tanıtımı (kendi hızında okunan 6 bölümlük açılış)
        static readonly (string bolum, string baslik, string metin)[] TanitimSahneleri =
        {
            ("BÖLÜM 01  ·  41 HOLLIS LANE",
             "Bazı evler hiç boş kalmaz.",
             "Şehirde kimsenin yüksek sesle konuşmadığı bir liste vardır. Gece yarısı durduk yere buz kesen koridorlar, kendi kendine patlayan ampuller, boş odalardan gelen fısıltılar... Polis dosyayı kapatır, ev sahipleri anahtarı zarfa koyup Stillhouse Inc.'e gönderir."),

            ("BÖLÜM 02  ·  MASA 8",
             "İçeri giren son operatör geri dönmedi.",
             "Şirketin bodrum katındaki 8 numaralı masa iki aydır boştu. Bugün o sandalyeye sen oturdun. Duvarın köşesindeki kart artık senin adını taşıyor, önünde eski bir şirket terminali ve solunda küçük, tekerlekli bir keşif robotu duruyor."),

            ("BÖLÜM 03  ·  NEDEN İNSAN GİRMEZ?",
             "Kapının altından yalnızca robot geçer.",
             "Bu evlerdeki varlıklar insan kokusuna, sıcaklığına ve paniğin sesine hızla tepki verir. O yüzden sen güvenli ofisinden hiç çıkmazsın. Tüm gözlerin ve kulakların bu küçük robotun kamerası, termometresi, telsizi ve ön kancasıdır."),

            ("BÖLÜM 04  ·  SİNYAL KULELERİ",
             "Karanlıkta hayatta kalmanın tek kuralı.",
             "Gönderildiğin her evde bağlantını ayakta tutan eski pirinç kuleler ve bir çıkış Kapısı vardır. Bir varlık seni fark edip yaklaştığında kaçacak yerin yoktur — ama bir kulenin sinyaline sığınıp motoru susturursan karanlık seni göremez."),

            ("BÖLÜM 05  ·  SENİN AMACIN",
             "İzi bul, türü teşhis et, canlı dön.",
             "Her varlık arkasında üç farklı enerji belirtisi bırakır: Madde, Ses, Isı, Işık ya da Elektrik. Yanına aldığın aletleri zemine bırak, geri çekilip tepkiyi izle, Saha Kitabı'ndan türleri ele ve bataryan bitmeden Kapı'ya dönüp raporunu yaz. Kazandığın kredilerle robotunu geliştir."),

            ("BÖLÜM 06  ·  İLK VARDİYA",
             "Monitör az önce yandı.",
             "İlk çağrı masana düştü bile. Ofisteki her şeye dokunabilirsin: görev için Bilgisayar'a, varlıkları öğrenmek için Saha Kitabı'na, robotunu güçlendirmek için soldaki Market standına bak. Hazır olduğunda ilk vardiyana başla."),
        };

        void TanitimEkrani()
        {
            _tanitimSahne = Mathf.Clamp(_tanitimSahne, 0, TanitimSahneleri.Length - 1);
            var (bolum, baslik, metin) = TanitimSahneleri[_tanitimSahne];
            float gecen = Time.unscaledTime - _tanitimSahneZaman;
            float alfa = _otomatik ? 1f : Mathf.Clamp01(gecen / 0.45f);
            float oran = (_tanitimSahne + 1f) / TanitimSahneleri.Length;

            // Üst sinema bandı + geç tuşu
            Kutu(new Rect(0, 0, W, 72), new Color(0.02f, 0.03f, 0.03f, 0.94f));
            Yaz(new Rect(_solBosluk + 24, 16, 460, 40), $"STILLHOUSE INC.  ·  {_tanitimSahne + 1:00} / {TanitimSahneleri.Length:00}", 21, Pirinc, TextAnchor.MiddleLeft, _mono);
            var gec = new Rect(W - _sagBosluk - 170, 14, 150, 44);
            Cerceve(gec, PirincSoluk, 22f, 1.5f);
            Yaz(gec, "Tanıtımı Geç", 20, Soluk, TextAnchor.MiddleCenter, _govde);
            if (Tik(gec)) { TanitimiBitir(); return; }

            // Alt hikâye okuma alanı (geniş, ferah, kendi hızında okunur — asla kaçıp gitmez!)
            float bandY = H - 360f;
            GUI.DrawTexture(new Rect(0, bandY - 90f, W, 90f), _gradyan, ScaleMode.StretchToFill, true, 0f, new Color(0.02f, 0.03f, 0.04f, 0.94f), 0f, 0f);
            Kutu(new Rect(0, bandY, W, 360f), new Color(0.02f, 0.03f, 0.04f, 0.95f));
            Kutu(new Rect(0, bandY, W * oran, 3f), Kehribar);

            float mx = Mathf.Max(140f, _solBosluk + 90f);
            float mw = W - mx * 2f;
            Yaz(new Rect(mx, bandY + 26f, mw, 30f), bolum, 20, new Color(Pirinc.r, Pirinc.g, Pirinc.b, alfa), TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(mx, bandY + 58f, mw, 50f), baslik, 42, new Color(Metin.r, Metin.g, Metin.b, alfa), TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(mx, bandY + 116f, mw, 146f), metin, 27, new Color(0.84f, 0.85f, 0.82f, alfa), TextAnchor.UpperLeft, _govde, true);

            // Alt navigasyon: GERİ ve DEVAM (okuyucu ne zaman isterse o zaman geçer!)
            float btnY = H - 84f;
            if (_tanitimSahne > 0)
            {
                var geri = new Rect(mx, btnY, 190, 56);
                Cerceve(geri, PirincSoluk, 12f, 1.5f);
                Yaz(geri, "‹  GERİ", 24, Metin, TextAnchor.MiddleCenter, _baslik);
                if (Tik(geri)) { _tanitimSahne--; _tanitimSahneZaman = Time.unscaledTime; ses?.DefterAcildi(); }
            }

            // İlerleme noktaları
            for (int i = 0; i < TanitimSahneleri.Length; i++)
            {
                float dx = W * 0.5f + (i - (TanitimSahneleri.Length - 1) * 0.5f) * 26f;
                Daire(new Vector2(dx, btnY + 28f), i == _tanitimSahne ? 6.5f : 4f, i == _tanitimSahne ? Kehribar : new Color(1, 1, 1, 0.22f));
            }

            bool son = _tanitimSahne >= TanitimSahneleri.Length - 1;
            var ileri = new Rect(W - mx - 250f, btnY, 250, 56);
            Kutu(ileri, Basili(ileri) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 12f);
            Yaz(ileri, son ? "OFİSE BAŞLA  ›" : "DEVAM  ›", 26, Celik, TextAnchor.MiddleCenter, _baslik);
            var kb = !Application.isMobilePlatform ? Keyboard.current : null;
            bool ileriTik = Tik(ileri) || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame));
            if (ileriTik)
            {
                ses?.DefterAcildi();
                if (son) TanitimiBitir();
                else { _tanitimSahne++; _tanitimSahneZaman = Time.unscaledTime; }
            }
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
            (Sekme.Raporlar, "Raporlar", "Raporlar",        "DOSYA DOLABI · RAPORLAR"),
            (Sekme.Belge,    "Belge",    "Çalışan Belgesi", "PERSONEL KİMLİĞİ"),
        };

        void OfisEkrani()
        {
            var v = Ilerleme.V;
            // Üst ince geçişli şerit: en üst koyu okunaklı, aşağı doğru tamamen şeffaf
            GUI.DrawTexture(new Rect(0, 0, W, 118), _gradyanUst, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.90f), 0f, 0f);
            float x0 = _solBosluk + 24f;
            float sx = W - _sagBosluk - 24f;

            // Sol üst: Seviye + ilerleme çubuğu + Stillhouse Kredisi (temiz ve okunaklı)
            Yaz(new Rect(x0, 16, 170, 34), $"SEVİYE {Ilerleme.Seviye}", 28, Metin, TextAnchor.MiddleLeft, _baslik);
            var tb = new Rect(x0, 56, 174, 7);
            Kutu(tb, new Color(1, 1, 1, 0.14f), 3.5f);
            Kutu(new Rect(tb.x, tb.y, tb.width * Ilerleme.SeviyeIlerleme, tb.height), Pirinc, 3.5f);

            Kutu(new Rect(x0 + 198, 22, 1.5f, 44), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.25f));
            KrediSimge(new Vector2(x0 + 226, 44), 11f, Kehribar);
            Yaz(new Rect(x0 + 246, 20, 170, 48), $"{v.Para} SK", 32, Kehribar, TextAnchor.MiddleLeft, _mono);

            // Sağ üst: Yalnızca AYARLAR (sade ve ferah)
            var ayarR = new Rect(sx - 144, 22, 144, 48);
            Kutu(ayarR, new Color(0.06f, 0.08f, 0.10f, 0.78f), 12f);
            Cerceve(ayarR, PirincSoluk, 12f, 1.5f);
            Yaz(ayarR, "AYARLAR", 21, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(ayarR)) { _katman = Katman.Ayarlar; Titret(); }

            if (!_acikOge.HasValue)
            {
                // 3B ofisteki her eşyaya doğrudan dokunulabilir + üzerinde ince sade etiket hapı
                int okunmamis = Epostalar.Okunmamis();
                Sekme? egitimHedef = !v.EgitimBitti ? _ofisEgitimAdim switch
                {
                    0 => Sekme.Isler,
                    1 => Sekme.Kitap,
                    2 => Sekme.Tedarik,
                    3 => Sekme.Posta,
                    _ => Sekme.Isler,
                } : (Sekme?)null;

                foreach (var (s, ogeAd, etiket, _) in OfisOgeleri)
                {
                    if (_ofis == null || !_ofis.EkranKutusu(ogeAd, _s, out var kutu, out var ust)) continue;
                    string yazi = s == Sekme.Isler ? "Bilgisayar  ·  Yeni Görev" : etiket;
                    float hapEn = Mathf.Clamp(yazi.Length * 13.5f + 46f, 146f, 340f);
                    float px = Mathf.Clamp(ust.x - hapEn * 0.5f, _solBosluk + 12f, W - _sagBosluk - hapEn - 12f);
                    float py = Mathf.Clamp(ust.y - 46f, 108f, H - 150f);
                    var hap = new Rect(px, py, hapEn, 44f);

                    bool egitimVurgu = egitimHedef.HasValue && (egitimHedef.Value == s || (_ofisEgitimAdim == 3 && s == Sekme.Raporlar));
                    bool vurgu = egitimVurgu || (v.EgitimBitti && s == Sekme.Isler);
                    Kutu(hap, new Color(0.05f, 0.06f, 0.07f, 0.84f), 22f);
                    float nabiz = egitimVurgu ? (0.60f + 0.40f * Mathf.Sin(Time.unscaledTime * 5f)) : 1f;
                    Cerceve(hap, vurgu ? new Color(Kehribar.r, Kehribar.g, Kehribar.b, nabiz) : PirincSoluk, 22f, vurgu ? 2.4f : 1.5f);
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
                        if (!v.EgitimBitti && s == Sekme.Isler && _ofisEgitimAdim >= 4) _ofisEgitimAdim = 5;
                        OfisOgesiAc(s);
                        return;
                    }
                }

                // Önce ofisteki tüm eşyaları sırayla tanıtan, sonra ilk saha görevine geçiren adım adım eğitim
                if (!v.EgitimBitti)
                {
                    string egMesaj = _ofisEgitimAdim switch
                    {
                        0 => "OFİS TANITIMI  (1/5)  ·  Masadaki BİLGİSAYAR şirket terminalindir. Yeni ev görevleri ve kule kurulumları buraya düşer.",
                        1 => "OFİS TANITIMI  (2/5)  ·  SAHA KİTABI'nda 10 varlığın izlerini, huylarını ve baskın enerjilerini okuyabilirsin.",
                        2 => "OFİS TANITIMI  (3/5)  ·  Soldaki MARKET standından kazandığın kredilerle batarya, anten, far ve tampon geliştirebilirsin.",
                        3 => "OFİS TANITIMI  (4/5)  ·  POSTA'ya şirketten gelen mesajlar, sağdaki RAPORLAR dolabına bitirdiğin görevlerin daktilo dosyaları düşer.",
                        _ => "OFİS TANITIMI  (5/5)  ·  Ofisi tanıdın! Şimdi masadaki BİLGİSAYAR'a dokunup evin kule kurulumunu ya da ilk görevini başlat.",
                    };
                    bool ileriGoster = _ofisEgitimAdim < 4;
                    OfisEgitimSeridiCiz(egMesaj, ileriGoster ? () => { _ofisEgitimAdim++; ses?.DefterAcildi(); } : (Action)null);
                }
                else if (!_ofisIpucuGizle)
                {
                    var ip = new Rect((W - 560f) * 0.5f, H - 76, 560, 44);
                    Kutu(ip, new Color(0.04f, 0.05f, 0.06f, 0.72f), 22f);
                    Yaz(ip, "Ofisteki eşyalara dokunarak inceleyebilirsin.", 22, Soluk, TextAnchor.MiddleCenter, _govde);
                }
                return;
            }

            var aktif = _acikOge.Value;

            // 1) Market: sol yarı tamamen açık, 3B robot dönerken sade tek odak paneli
            if (aktif == Sekme.Tedarik)
            {
                MarketEkrani(x0, sx);
                return;
            }

            // 2) Bilgisayar: gerçek fiziksel CRT monitör çerçevesi ve bombeli cam fosfor terminal ekranı
            if (aktif == Sekme.Isler)
            {
                CrtBilgisayarEkrani();
                return;
            }

            // 3) Saha Kitabı: gerçek fiziksel iki sayfalık eski deri saha defteri
            if (aktif == Sekme.Kitap)
            {
                FizikselKitapEkrani(x0);
                return;
            }

            // 4) Çalışan Belgesi: gerçek fiziksel mandallı lamine personel yaka kartı
            if (aktif == Sekme.Belge)
            {
                FizikselBelgeEkrani(x0);
                return;
            }

            // Diğer 3B eşyalar (Posta, Raporlar)
            Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.58f));
            string panelBaslik = "";
            foreach (var o in OfisOgeleri) if (o.s == aktif) { panelBaslik = o.baslik; break; }

            var k = new Rect(_solBosluk + 48, 108, W - _solBosluk - _sagBosluk - 96, H - 148);
            Kutu(k, Celik, 24f);
            Cerceve(k, PirincSoluk, 24f, 2f);

            if (Tus(new Rect(k.x + 28, k.y + 20, 210, 52), "←  OFİSE DÖN", false, true, 24))
            {
                OfisOgesiKapat();
                return;
            }
            Yaz(new Rect(k.x + 258, k.y + 20, k.width - 300, 52), panelBaslik, 32, Pirinc, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(k.x + 28, k.y + 84, k.width - 56, 1.5f), new Color(1, 1, 1, 0.10f));

            var ic = new Rect(k.x + 40, k.y + 104, k.width - 80, k.height - 134);
            switch (aktif)
            {
                case Sekme.Posta: PostaSekmesi(ic); break;
                case Sekme.Raporlar: RaporlarSekmesi(ic); break;
            }
        }

        void OfisEgitimSeridiCiz(string mesaj, Action sonraki = null)
        {
            float en = Mathf.Min(1380f, W - 96f);
            var r = new Rect((W - en) * 0.5f, H - 84f, en, 60f);
            Kutu(r, new Color(0.05f, 0.06f, 0.07f, 0.94f), 30f);
            Cerceve(r, Kehribar, 30f, 1.8f);
            Daire(new Vector2(r.x + 26f, r.center.y), 6f, Kehribar);
            float sagAlan = sonraki != null ? 276f : 140f;
            Yaz(new Rect(r.x + 44f, r.y, r.width - sagAlan - 48f, r.height), mesaj, 20, Metin, TextAnchor.MiddleLeft, _govde, true);
            if (sonraki != null)
            {
                var il = new Rect(r.xMax - 266f, r.y + 11f, 130f, 38f);
                Kutu(il, Kehribar, 19f);
                Yaz(il, "DEVAM  ›", 17, Celik, TextAnchor.MiddleCenter, _baslik);
                if (Tik(il)) { sonraki(); return; }
            }
            var gec = new Rect(r.xMax - 126f, r.y + 11f, 112f, 38f);
            Cerceve(gec, PirincSoluk, 19f, 1f);
            Yaz(gec, "Eğitimi Geç", 15, Soluk, TextAnchor.MiddleCenter, _mono);
            if (Tik(gec)) { Ilerleme.V.EgitimBitti = true; Ilerleme.Kaydet(); }
        }

        // ------------------------------------------------------------ gerçek CRT monitör (bombeli cam + fosfor parlama + tarama çizgisi)
        static readonly Color CrtFosfor = new Color32(162, 232, 176, 255);
        static readonly Color CrtSoluk = new Color32(126, 184, 140, 255);
        static readonly Color CrtCizgi = new Color32(72, 132, 88, 110);
        Slot? _bilgiAlet;

        void CrtBilgisayarEkrani()
        {
            if (varliklar.crtCerceve != null)
                GUI.DrawTexture(new Rect(0, 0, W, H), varliklar.crtCerceve, ScaleMode.StretchToFill);
            else
                Kutu(new Rect(0, 0, W, H), new Color32(10, 18, 14, 255));

            // Bombeli CRT camının tam iç alanı (köşe kavisinden içeride güvenli alan)
            var cam = new Rect(W * 0.105f, H * 0.130f, W * 0.790f, H * 0.735f);
            var e = new Rect(W * 0.145f, H * 0.172f, W * 0.710f, H * 0.652f);

            // Hafif merkezi fosfor arka ışığı
            Daire(cam.center, cam.width * 0.38f, new Color(0.18f, 0.48f, 0.28f, 0.07f));

            // Üst retro terminal komut satırı
            var geri = new Rect(e.x, e.y, 196, 44);
            Cerceve(geri, CrtCizgi, 4f, 1.5f);
            Yaz(geri, "←  OFİSE DÖN", 21, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(geri)) { _bilgiAlet = null; OfisOgesiKapat(); return; }

            Yaz(new Rect(e.x + 214, e.y, 520, 44), "STILLHOUSE TERMİNAL  //  MASA 08", 22, CrtFosfor, TextAnchor.MiddleLeft, _mono);
            string bagYazi = _mod == KaynakModu.Robot ? (RobotBagli ? "● ROBOT BAĞLI" : "○ ROBOT BEKLENİYOR")
                           : _mod == KaynakModu.Simulasyon ? "● SİMÜLASYON EV" : "● KAYITLI ODA";
            Yaz(new Rect(e.xMax - 340, e.y, 340, 44), bagYazi, 20, _mod == KaynakModu.Robot && !RobotBagli ? Bakir : CrtSoluk, TextAnchor.MiddleRight, _mono);
            Kutu(new Rect(e.x, e.y + 52, e.width, 1.5f), CrtCizgi);

            var ic = new Rect(e.x, e.y + 66, e.width, e.height - 66);
            if (_hazirlik) HazirlikSekmesi(ic);
            else IslerSekmesi(ic);

            if (_bilgiAlet.HasValue) AletBilgiPenceresi(e);

            // --- BOMBELİ CRT CAM KATMANI (metinlerin ÜZERİNE biner — yazılar camın arkasında kalır!)
            // 1) Yatay CRT tarama çizgileri (scanlines)
            for (float sy = cam.y + 4f; sy < cam.yMax - 4f; sy += 4.5f)
                Kutu(new Rect(cam.x, sy, cam.width, 1.5f), new Color(0.01f, 0.04f, 0.02f, 0.22f));
            // 2) Bombeli cam köşe gölgesi (kavisli kenar karartması)
            GUI.DrawTexture(cam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.01f, 0.03f, 0.02f, 0.68f), 0f, 0f);
            // 3) Üst sol kavisli cam yansıma parıltısı (specular glass sheen)
            GUI.DrawTexture(new Rect(cam.x, cam.y, cam.width, cam.height * 0.24f), _gradyanUst, ScaleMode.StretchToFill, true, 0f, new Color(0.75f, 0.90f, 0.80f, 0.065f), 0f, 0f);
            Cerceve(cam, new Color(0f, 0f, 0f, 0.55f), 42f, 14f);

            // Eğitim adımı 2 veya 3 (monitör çerçevesinin altında)
            if (!Ilerleme.V.EgitimBitti)
            {
                OfisEgitimSeridiCiz(_hazirlik
                    ? "EĞİTİM  ·  3 alet seçili (detay için köşedeki i'ye dokun). Başlamak için KAPI'DAN GÖNDER'e bas."
                    : "EĞİTİM  ·  Önce kuleleri tanıtmak için KULE BAĞLANTISI KUR'a, hemen başlamak için GÖREVE GEÇ'e bas.");
            }
        }

        string IsTuru(TurAyari a)
        {
            if (a.Egitim) return "EĞİTİM GÖREVİ";
            if (a.SonIs) return "SON GÖREV  ·  ANA KULE";
            if (a.Asama == OyunAsamasi.Sonsuz) return $"SÜREKLİ GÖREV  ·  ZORLUK {a.Zorluk}";
            return a.YakalamaIsi ? "YAKALAMA GÖREVİ" : "TESPİT GÖREVİ";
        }

        string IsAciklama(TurAyari a)
        {
            if (a.Egitim) return "İlk saha görevin. Kapı'dan içeri gir, Tılsım'la bölgeyi bul, alet bırakıp tepkiyi izle ve defterden türü belirle.";
            if (a.SonIs) return "Merkez ana sinyal kulesinin kalibre edilmesini istiyor. Kuleye ulaş, kalibrasyonu tamamla ve Kapı'ya dön.";
            if (a.YakalamaIsi) return "Önce türü doğrula, ardından doğru yakalama aletini ön kancaya takıp hedefi yakala.";
            return "Bölgeyi tara, aletlerinle 3 enerji belirtisini doğrula ve batarya bitmeden Kapı'ya dön.";
        }

        void IslerSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            var a = SiradakiIs();

            // Yanıp sönen gelen çağrı satırı
            float nabiz = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.5f);
            Daire(new Vector2(r.x + 10, r.y + 20), 6.5f, new Color(Kehribar.r, Kehribar.g, Kehribar.b, nabiz));
            Yaz(new Rect(r.x + 28, r.y, 480, 40), "YENİ GÖREV GELDİ", 24, Kehribar, TextAnchor.MiddleLeft, _mono);

            Yaz(new Rect(r.x, r.y + 48, r.width, 66), Ilerleme.Adres(v.IsNo), 54, CrtFosfor, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(r.x, r.y + 118, r.width, 34), $"GÖREV #{v.IsNo:00}   ·   {IsTuru(a)}", 23, Kehribar, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(r.x, r.y + 162, r.width, 1.5f), CrtCizgi);

            // Görev brifingi (ödeme tablosu kaldırıldı — ödemeler görev bitiminde raporda kesilir!)
            Yaz(new Rect(r.x, r.y + 180, r.width, 92), IsAciklama(a), 26, new Color(0.84f, 0.92f, 0.85f), TextAnchor.UpperLeft, _govde, true);

            // Hikâyeye yedirilmiş Sinyal Kuleleri kontrol bölümü
            float ky = r.y + 286f;
            var kuleKutu = new Rect(r.x, ky, r.width, 168f);
            Kutu(kuleKutu, new Color(0.05f, 0.12f, 0.08f, 0.72f), 8f);
            Cerceve(kuleKutu, CrtCizgi, 8f, 1.5f);
            Yaz(new Rect(kuleKutu.x + 24, kuleKutu.y + 16, kuleKutu.width - 48, 30),
                v.OdaKuruldu ? "SİNYAL KULELERİ  ·  KAYITLI EV HARİTASI HAZIR" : "SİNYAL KULELERİ  ·  YENİ EV KURULUMU GEREKİYOR MU?",
                20, Kehribar, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(kuleKutu.x + 24, kuleKutu.y + 52, kuleKutu.width - 48, 102),
                v.OdaKuruldu
                    ? "Kuleler hâlâ önceki görevdeki yerlerindeyse doğrudan ekipmanını seçip göreve çıkabilirsin. Farklı bir eve geçtiysen ya da kule yerlerini değiştirdiysen önce kule kurulum sürüşü yap."
                    : "Robotun içeride yönünü koruyabilmesi için evdeki pirinç sinyal kulelerinin haritaya işlenmesi gerekir. İlk kez bu eve giriyorsan önce robotu gönderip kuleleri sırayla bağla, ardından asıl görev başlar.",
                23, CrtFosfor, TextAnchor.UpperLeft, _govde, true);

            string sonraki = Ilerleme.Seviye < Ilerleme.YakalamaSeviyesi ? $"Not: Yakalama görevleri Seviye {Ilerleme.YakalamaSeviyesi}'te açılır." :
                             Ilerleme.Seviye < Ilerleme.TasmaSeviyesi ? $"Not: Seviye {Ilerleme.TasmaSeviyesi}'da yeni protokol başlıyor." : "";
            if (sonraki != "") Yaz(new Rect(r.x, r.yMax - 120, r.width, 32), sonraki, 20, CrtSoluk, TextAnchor.MiddleLeft, _mono);

            // İki net saha seçeneği: Kule Kurulumu ve Göreve Hazırlık
            float btnW = (r.width - 24f) * 0.5f;
            var solBtn = new Rect(r.x, r.yMax - 76, btnW, 68);
            var sagBtn = new Rect(r.x + btnW + 24f, r.yMax - 76, btnW, 68);

            if (!v.OdaKuruldu)
            {
                Kutu(solBtn, Basili(solBtn) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 6f);
                Yaz(solBtn, "KULE BAĞLANTISI KUR (YENİ EV)  ›", 24, Celik, TextAnchor.MiddleCenter, _baslik);
                if (Tik(solBtn)) { Titret(); KuleKurulumuBaslat(); return; }

                Kutu(sagBtn, new Color(0.06f, 0.14f, 0.09f, 0.85f), 6f);
                Cerceve(sagBtn, CrtFosfor, 6f, 1.8f);
                Yaz(sagBtn, "KULELER HAZIR · GÖREVE GEÇ  ›", 23, CrtFosfor, TextAnchor.MiddleCenter, _baslik);
                if (Tik(sagBtn)) { Titret(); HazirligaGec(); }
            }
            else
            {
                Kutu(solBtn, Basili(solBtn) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 6f);
                Yaz(solBtn, "KULELER AYNI YERDE · HAZIRLAN  ›", 24, Celik, TextAnchor.MiddleCenter, _baslik);
                if (Tik(solBtn)) { Titret(); HazirligaGec(); return; }

                Kutu(sagBtn, new Color(0.06f, 0.14f, 0.09f, 0.85f), 6f);
                Cerceve(sagBtn, CrtSoluk, 6f, 1.6f);
                Yaz(sagBtn, "YENİ EV · KULELERİ KUR  ›", 23, CrtFosfor, TextAnchor.MiddleCenter, _baslik);
                if (Tik(sagBtn)) { Titret(); KuleKurulumuBaslat(); }
            }
        }

        void HazirlikSekmesi(Rect r)
        {
            var a = _isAyari;
            Yaz(new Rect(r.x, r.y, r.width - 420, 32), $"EKİPMAN YÜKLEME   ·   {IsTuru(a)}", 23, Kehribar, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(r.x, r.y + 32, r.width - 440, 28), "Robot 3 eşya taşır. Detay için aletlerin köşesindeki (i) simgesine dokun.", 20, CrtSoluk, TextAnchor.MiddleLeft, _govde);

            // Üst 3 slot şeridi
            float sw = 200f;
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(r.x + i * (sw + 14), r.y + 70, sw, 82);
                Kutu(sr, new Color(0.06f, 0.13f, 0.09f, 0.85f), 6f);
                Cerceve(sr, _yukleme[i].Dolu ? (_yukleme[i].Yakalama ? Bakir : Kehribar) : CrtCizgi, 6f, 1.8f);
                if (_yukleme[i].Dolu)
                {
                    Ikon(new Rect(sr.x + 10, sr.y + 13, 56, 56), SlotIkon(_yukleme[i]));
                    Yaz(new Rect(sr.x + 74, sr.y + 12, sw - 82, 32), Buyuk(_yukleme[i].Ad), 20, CrtFosfor, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(sr.x + 74, sr.y + 44, sw - 82, 24), "çıkar", 16, CrtSoluk, TextAnchor.MiddleLeft, _mono);
                    if (Tik(sr)) { _yukleme[i] = default; Titret(); }
                }
                else Yaz(sr, $"SLOT {i + 1}", 19, CrtSoluk, TextAnchor.MiddleCenter, _mono);
            }

            var geri = new Rect(r.xMax - 510, r.y + 78, 160, 66);
            Cerceve(geri, CrtCizgi, 6f, 1.5f);
            Yaz(geri, "← GERİ", 23, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(geri)) { _bilgiAlet = null; _hazirlik = false; }

            var gonder = new Rect(r.xMax - 336, r.y + 78, 336, 66);
            Kutu(gonder, Basili(gonder) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 6f);
            Yaz(gonder, "KAPI'DAN GÖNDER  ›", 27, Celik, TextAnchor.MiddleCenter, _baslik);
            if (Tik(gonder)) { _bilgiAlet = null; TuruBaslat(); }

            // 5 Tür Aleti (altında KÖTÜ AÇIKLAMA YOK — sadece ikon, ad ve köşede (i) tuşu!)
            float y = r.y + 174;
            Yaz(new Rect(r.x, y, 500, 26), "TÜR ALETLERİ", 19, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            y += 30;
            float ke = (r.width - 4 * 14f) / 5f;
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 14f), y, ke, 152), Slot.Tur((TurAleti)i), true);

            // 5 Yakalama Aleti
            y += 172;
            bool yakalamaAcik = a.YakalamaIsi || Ilerleme.Seviye >= Ilerleme.YakalamaSeviyesi;
            Yaz(new Rect(r.x, y, 760, 26),
                yakalamaAcik ? "YAKALAMA ALETLERİ" : $"YAKALAMA ALETLERİ  (SEVİYE {Ilerleme.YakalamaSeviyesi}'TE AÇILIR)", 19, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            y += 30;
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 14f), y, ke, 152), Slot.Yak((YakalamaAleti)i), yakalamaAcik);
        }

        void SecenekKarti(Rect r, Slot s, bool etkin)
        {
            bool yuklu = Array.Exists(_yukleme, y => y.Dolu && y.Yakalama == s.Yakalama && y.Alet == s.Alet);
            Kutu(r, yuklu ? new Color(0.14f, 0.24f, 0.17f, 0.90f) : new Color(0.05f, 0.11f, 0.08f, etkin ? 0.85f : 0.42f), 8f);
            Cerceve(r, yuklu ? (s.Yakalama ? Bakir : Kehribar) : new Color(0.28f, 0.52f, 0.34f, etkin ? 0.40f : 0.15f), 8f, yuklu ? 2.5f : 1.2f);

            // Sağ üst köşe: temiz (i) bilgi tuşu
            var info = new Rect(r.xMax - 36f, r.y + 8f, 28f, 28f);
            Daire(info.center, 14f, new Color(0.08f, 0.18f, 0.12f, 0.92f));
            Halka(info.center, 14f, CrtSoluk, 1.2f);
            Yaz(info, "i", 17, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(info)) { _bilgiAlet = s; ses?.DefterAcildi(); return; }

            Ikon(new Rect(r.x + (r.width - 76f) * 0.5f, r.y + 20f, 76f, 76f), SlotIkon(s), etkin ? Color.white : new Color(1, 1, 1, 0.24f));
            Yaz(new Rect(r.x + 6, r.y + 104f, r.width - 12, 34), Buyuk(s.Ad), 22, etkin ? CrtFosfor : CrtSoluk, TextAnchor.MiddleCenter, _baslik);
            if (etkin && Tik(r)) { YuklemeDegistir(s); Titret(); }
        }

        void AletBilgiPenceresi(Rect e)
        {
            var s = _bilgiAlet.Value;
            Kutu(e, new Color(0.02f, 0.05f, 0.03f, 0.82f));
            var kutu = new Rect(e.center.x - 360f, e.center.y - 190f, 720f, 380f);
            Kutu(kutu, new Color32(14, 24, 18, 252), 10f);
            Cerceve(kutu, CrtFosfor, 10f, 2f);

            Ikon(new Rect(kutu.x + 28, kutu.y + 28, 86, 86), SlotIkon(s));
            Yaz(new Rect(kutu.x + 132, kutu.y + 30, 440, 44), Buyuk(s.Ad), 34, Kehribar, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(kutu.x + 132, kutu.y + 74, 440, 30), s.Yakalama ? "YAKALAMA ALETİ  ·  ÖN KANCAYA TAKILIR" : "TÜR ALETİ  ·  ZEMİNE BIRAKILIR", 18, CrtSoluk, TextAnchor.MiddleLeft, _mono);

            string detay = AletUzunAciklama(s);
            Yaz(new Rect(kutu.x + 32, kutu.y + 134, kutu.width - 64, 146), detay, 24, CrtFosfor, TextAnchor.UpperLeft, _govde, true);

            var kitapBtn = new Rect(kutu.x + 32, kutu.yMax - 76, 300, 52);
            Cerceve(kitapBtn, Kehribar, 6f, 1.5f);
            Yaz(kitapBtn, "SAHA KİTABINI AÇ  ›", 22, Kehribar, TextAnchor.MiddleCenter, _mono);
            if (Tik(kitapBtn))
            {
                _bilgiAlet = null;
                _kitapSayfa = Mathf.Clamp(_kitap != null ? _kitap.Count - 2 : 0, 0, Mathf.Max(0, (_kitap?.Count ?? 1) - 1));
                OfisOgesiAc(Sekme.Kitap);
                return;
            }

            var kapat = new Rect(kutu.xMax - 172, kutu.yMax - 76, 140, 52);
            Kutu(kapat, CrtCizgi, 6f);
            Yaz(kapat, "TAMAM", 22, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(kapat)) _bilgiAlet = null;
        }

        static string AletUzunAciklama(Slot s)
        {
            if (!s.Yakalama)
            {
                return (TurAleti)s.Alet switch
                {
                    TurAleti.Tuz => "Yere ince bir tuz şeridi döker. Madde enerjisi taşıyan bir yaratık üzerinden geçtiğinde ayak izi veya donma izi bırakır.",
                    TurAleti.Diyapazon => "Yere bırakıldığında metal çatalı yankılanır. Ses enerjili yaratıklar yaklaştığında çınlar, fısıldar ya da aniden susar.",
                    TurAleti.Mum => "Isı değişimlerine duyarlıdır. Yakında Isı enerjili bir yaratık varsa alev sertçe harlar ya da buz gibi bir esintiyle söner.",
                    TurAleti.Prizma => "Robotun farı üzerine tutulduğunda kırılma bandı verir. Işık enerjili yaratıklar prizmanın rengini bozar veya parlama yaratır.",
                    _ => "Ortamdaki elektriksel dalgalanmayı ölçer. Elektrik enerjili yaratıklar ampulü titreştirir, mavi kıvılcım çıkarır ya da patlatır.",
                };
            }
            return (YakalamaAleti)s.Alet switch
            {
                YakalamaAleti.CamFanus => "Madde tabanlı yaratıkları yakalamak için ön kancaya takılır. Çok yakına girip KULLAN tuşuna basılı tutarak fanusu kapat.",
                YakalamaAleti.Gramofon => "Ses tabanlı yaratıkların yankısını kaydedip hapseder. KULLAN tuşuna basılı tutarken robotu sabit tut.",
                YakalamaAleti.Termos => "Isı tabanlı yaratıkları içine çeker. Çekim dolduğunda bırakma penceresini kaçırmadan kapağı kapat.",
                YakalamaAleti.Ayna => "Işık tabanlı yaratıkları kendi yansımalarına hapseder. Far açıkken hedefe doğru tutup KULLAN'a basılı tut.",
                _ => "Elektrik tabanlı yaratıkların yükünü şişede toplar. KULLAN'a basılı tut ama aşırı yüklenip patlamasına izin verme.",
            };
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

        // ------------------------------------------------------------ gerçek fiziksel açık deri saha defteri (Saha Kitabı + Teşhis Defteri)
        int _kitapSayfa;
        float _kitapKaydir;

        static readonly Color MurekkepSoluk = new Color32(102, 86, 66, 255);
        static readonly Color MurekkepKirmizi = new Color32(148, 44, 34, 255);
        static readonly Color MurekkepCizgi = new Color32(74, 58, 40, 68);

        void FizikselKitapEkrani(float x0)
        {
            if (varliklar.acikDefter != null)
                GUI.DrawTexture(new Rect(0, 0, W, H), varliklar.acikDefter, ScaleMode.StretchToFill);
            else
                Kutu(new Rect(0, 0, W, H), new Color32(44, 32, 22, 255));

            // Sol üstte sade deri üstü geri tuşu
            var geri = new Rect(x0, 22, 198, 48);
            Kutu(geri, new Color(0.08f, 0.06f, 0.04f, 0.84f), 8f);
            Cerceve(geri, Pirinc, 8f, 1.5f);
            Yaz(geri, "←  OFİSE DÖN", 22, Kagit, TextAnchor.MiddleCenter, _baslik);
            if (Tik(geri)) { OfisOgesiKapat(); return; }

            KitapIkiSayfaCiz(ref _kitapKaydir);
        }

        /// <summary>Fiziksel iki sayfalık kitap düzeni: Fotoğrafsız ve ikonsuz, gerçek serif kitap tipografisi ve belirgin Baskın Enerji mührü.</summary>
        void KitapIkiSayfaCiz(ref float kaydir)
        {
            if (_kitap == null || _kitap.Count == 0) return;
            _kitapSayfa = Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1);
            var s = _kitap[_kitapSayfa];

            var solSayfa = new Rect(W * 0.088f, H * 0.125f, W * 0.392f, H * 0.755f);
            var sagSayfa = new Rect(W * 0.522f, H * 0.125f, W * 0.392f, H * 0.755f);

            // --- SOL SAYFA: klasik kitap içindekiler dizini
            float icEn = 212f;
            Yaz(new Rect(solSayfa.x, solSayfa.y, icEn, 28), "İÇİNDEKİLER", 17, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(solSayfa.x, solSayfa.y + 30, icEn - 12, 1.5f), MurekkepCizgi);

            for (int i = 0; i < _kitap.Count && i < 12; i++)
            {
                bool sec = _kitapSayfa == i;
                var sr = new Rect(solSayfa.x, solSayfa.y + 42 + i * 56f, icEn - 8, 50f);
                if (sec) Kutu(new Rect(sr.x, sr.y + 6, 3.5f, sr.height - 12), MurekkepKirmizi, 2f);
                Yaz(new Rect(sr.x + 14, sr.y, sr.width - 16, sr.height), _kitap[i].Baslik, sec ? 23 : 21, sec ? MurekkepKirmizi : Murekkep, TextAnchor.MiddleLeft, sec ? _kitapBaslikFont : _kitapFont);
                if (Tik(sr)) { _kitapSayfa = i; kaydir = 0f; ses?.DefterAcildi(); }
            }

            // İnce dikey kitap ayracı
            float vx = solSayfa.x + icEn + 10f;
            Kutu(new Rect(vx - 5f, solSayfa.y + 8, 1.2f, solSayfa.height - 16), MurekkepCizgi);

            // Sol sayfa sağ sütun: yaratık fotoğrafı ve simge YOK — saf tipografi, belirgin Baskın Enerji ve köken anlatısı
            float px = vx + 16f;
            float pw = solSayfa.xMax - px;
            Yaz(new Rect(px, solSayfa.y - 2f, pw, 58), s.Baslik, 44, Murekkep, TextAnchor.UpperLeft, _kitapBaslikFont);
            Yaz(new Rect(px, solSayfa.y + 56, pw, 24), $"ARŞİV KAYDI  ·  {_kitapSayfa + 1:00} / {_kitap.Count:00}", 16, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(px, solSayfa.y + 86, pw, 1.5f), MurekkepCizgi);

            float y = solSayfa.y + 108f;
            if (_kitapSayfa < 10)
            {
                var yv = StillhouseKatalog.Getir((YaratikId)_kitapSayfa);
                // BASKIN ENERJİ: kitabın en vurgulu damgalı alanı (ikon yok, sade ve çarpıcı)
                var baskinKutu = new Rect(px, y, pw, 126f);
                Kutu(baskinKutu, new Color(0.58f, 0.17f, 0.13f, 0.08f), 4f);
                Cerceve(baskinKutu, MurekkepKirmizi, 4f, 2f);
                Cerceve(new Rect(baskinKutu.x + 5, baskinKutu.y + 5, baskinKutu.width - 10, baskinKutu.height - 10), new Color(0.58f, 0.17f, 0.13f, 0.35f), 2f, 1f);
                Yaz(new Rect(baskinKutu.x + 18, baskinKutu.y + 12, baskinKutu.width - 36, 24), "BASKIN ENERJİ", 16, MurekkepKirmizi, TextAnchor.MiddleLeft, _mono);
                string isiNot = yv.BaskinEnerji == Enerji.Isi && yv.Isi != IsiYonu.Yok ? (yv.Isi == IsiYonu.Soguk ? "  (Soğuk)" : "  (Sıcak)") : "";
                Yaz(new Rect(baskinKutu.x + 18, baskinKutu.y + 38, baskinKutu.width - 36, 48), Buyuk(TurOyunu.EnerjiAdi(yv.BaskinEnerji)) + isiNot, 36, MurekkepKirmizi, TextAnchor.MiddleLeft, _kitapBaslikFont);
                Yaz(new Rect(baskinKutu.x + 18, baskinKutu.y + 88, baskinKutu.width - 36, 26), $"Yakalama aracı: {TurOyunu.YakalamaAdi(yv.YakalamaAleti)}", 17, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                y += 148f;

                // İkincil enerjiler (sade zarif tipografi)
                var diger = new List<string>();
                for (int j = 0; j < yv.Enerjiler.Length; j++)
                    if (yv.Enerjiler[j] != yv.BaskinEnerji) diger.Add(TurOyunu.EnerjiAdi(yv.Enerjiler[j]));
                Yaz(new Rect(px, y, pw, 22), "EŞLİK EDEN BELİRTİLER", 15, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                Yaz(new Rect(px, y + 26, pw, 36), string.Join("   ·   ", diger), 26, Murekkep, TextAnchor.MiddleLeft, _kitapFont);
                y += 72f;

                // Tür sınıfı notu
                Yaz(new Rect(px, y, pw, 24), $"VARLIK SINIFI:  {(yv.Tip == VarlikTipi.Ruhsal ? "RUHSAL" : "BEDENLİ")}", 15, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                y += 38f;
            }

            if (!string.IsNullOrEmpty(s.Koken))
            {
                Kutu(new Rect(px, y, pw, 1.2f), MurekkepCizgi);
                y += 18f;
                Yaz(new Rect(px, y, pw, 22), "KÖKEN VE FOLKLOR", 15, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                y += 30f;
                Yaz(new Rect(px, y, pw, solSayfa.yMax - y - 10f), "“" + s.Koken + "”", 23, new Color32(64, 52, 38, 255), TextAnchor.UpperLeft, _kitapFont, true);
            }

            // --- SAĞ SAYFA: gerçek kitap tipografisiyle saha notları
            Yaz(new Rect(sagSayfa.x, sagSayfa.y, sagSayfa.width, 28), "SAHA NOTLARI VE GÖZLEMLER", 17, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(sagSayfa.x, sagSayfa.y + 30, sagSayfa.width, 1.5f), MurekkepCizgi);

            var ic = new Rect(sagSayfa.x, sagSayfa.y + 46, sagSayfa.width, sagSayfa.height - 96);
            GUI.BeginClip(ic);
            float ky = -kaydir;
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
                    if (bas.Equals("Enerji", StringComparison.OrdinalIgnoreCase) && _kitapSayfa < 10) continue;
                    bool dikkat = bas.Equals("Dikkat", StringComparison.OrdinalIgnoreCase);

                    Yaz(new Rect(dikkat ? 16 : 0, ky, ic.width - 20, 28), Buyuk(bas), 18, dikkat ? MurekkepKirmizi : MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                    float gh = Yukseklik(gov, 24, ic.width - (dikkat ? 24f : 10f), _kitapFont);
                    if (dikkat) Kutu(new Rect(0, ky + 4, 3.5f, gh + 30f), MurekkepKirmizi, 2f);
                    Yaz(new Rect(dikkat ? 16 : 0, ky + 30, ic.width - (dikkat ? 22f : 8f), gh + 10), gov, 24, dikkat ? new Color32(96, 28, 22, 255) : Murekkep, TextAnchor.UpperLeft, _kitapFont, true);
                    ky += gh + 50f;
                    Kutu(new Rect(0, ky - 14f, ic.width - 12f, 1f), new Color(0.28f, 0.22f, 0.16f, 0.14f));
                }
                else
                {
                    float mh = Yukseklik(t, 24, ic.width - 8f, _kitapFont);
                    Yaz(new Rect(0, ky, ic.width - 8f, mh + 10), t, 24, Murekkep, TextAnchor.UpperLeft, _kitapFont, true);
                    ky += mh + 18f;
                }
            }
            float toplam = ky + kaydir;
            GUI.EndClip();
            Kaydir(ic, ref kaydir, toplam - ic.height + 24f);

            // Alt sayfa çevirme okları
            if (_kitapSayfa > 0)
            {
                var onc = new Rect(sagSayfa.x, sagSayfa.yMax - 40, 180, 36);
                Yaz(onc, "‹  ÖNCEKİ SAYFA", 18, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
                if (Tik(onc)) { _kitapSayfa--; kaydir = 0f; ses?.DefterAcildi(); }
            }
            if (_kitapSayfa < _kitap.Count - 1)
            {
                var son = new Rect(sagSayfa.xMax - 190, sagSayfa.yMax - 40, 190, 36);
                Yaz(son, "SONRAKİ SAYFA  ›", 18, MurekkepSoluk, TextAnchor.MiddleRight, _mono);
                if (Tik(son)) { _kitapSayfa++; kaydir = 0f; ses?.DefterAcildi(); }
            }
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
                var cubuk = new Rect(r.xMax - 8, r.y + 8 + (r.height - 16) * (1f - oran) * (deger / maks), 4, (r.height - 16) * oran);
                Kutu(cubuk, new Color(0.25f, 0.18f, 0.12f, 0.30f), 2f);
            }
        }

        readonly Dictionary<int, float> _kaydirY = new Dictionary<int, float>();
        void RaporlarSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            Baslik(new Rect(r.x, r.y, 700, 30), "ARŞİVLENMİŞ GÖREV RAPORLARI  ·  İNCELEMEK İÇİN DOKUN");
            if (v.Raporlar.Count == 0) { Yaz(r, "Henüz arşivlenmiş rapor yok. İlk görevini tamamla.", 30, Soluk, TextAnchor.MiddleCenter); return; }
            float y = r.y + 50;
            for (int i = v.Raporlar.Count - 1; i >= 0 && y < r.yMax - 104; i--)
            {
                var rp = v.Raporlar[i];
                var sr = new Rect(r.x, y, r.width, 96);
                Kutu(sr, new Color(0.93f, 0.90f, 0.84f, 0.96f), 10f);
                Kutu(new Rect(sr.x, sr.y, 7, sr.height), rp.Dogru ? Yesil : Bakir, 3f);
                Yaz(new Rect(sr.x + 28, sr.y + 12, 420, 40), $"Görev #{rp.IsNo:00}  ·  {rp.Adres}", 29, Murekkep, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sr.x + 28, sr.y + 52, 460, 30), rp.Tarih, 20, new Color(0.42f, 0.37f, 0.30f), TextAnchor.MiddleLeft, _mono);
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

        // 8 farklı robot yükseltmesi (tam 2x4 düzenli ızgara) + 3B robot üstündeki konumları
        static readonly (string id, string parca, string ad, string aciklama, int fiyat, Vector3 ofset)[] MarketOgeleri =
        {
            ("batarya",  "Batarya", "Uzun Ömürlü Batarya", "Saha süresini 8 dakikadan 11 dakikaya çıkarır.", 120, new Vector3(0.0f, 0.05f, -0.09f)),
            ("sessiz",   "Dişli",   "Sessiz Dişli Takımı", "Motor sesi çok daha kısa mesafeden duyulur. Sese duyarlı yaratıklar seni geç fark eder.", 90, new Vector3(-0.12f, -0.04f, 0.0f)),
            ("far",      "Far",     "Güçlü Halojen Far",   "Far ışığı karanlıkta daha uzağa ulaşır, prizma izleri daha net seçilir.", 80, new Vector3(0.0f, 0.03f, 0.13f)),
            ("tampon",   "Tampon",  "Zırhlı Ön Tampon",    "Robot bir yaratık darbesine daha dayanır, hemen bozulmaz.", 110, new Vector3(0.0f, -0.05f, 0.14f)),
            ("kapak",    "Kanca",   "Yalıtımlı Kapak",     "Yakalama aletlerinde kapanma penceresi uzar, kaçırma riski azalır.", 140, new Vector3(0.11f, -0.02f, 0.08f)),
            ("lens",     "Kamera",  "Telefoto Lens",       "Yaratık fotoğrafları iki kat (30 SK) kredi kazandırır.", 100, new Vector3(0.0f, 0.14f, 0.02f)),
            ("tuz_kese", "Kese",    "Büyük Tuz Kesesi",    "Tuz aleti 3 yerine 5 kez dökülebilir.", 60, new Vector3(0.12f, 0.04f, -0.05f)),
            ("anten",    "Anten",   "Güçlü Sinyal Anteni", "Sinyal kulelerinin kapsama alanını genişletir, uzak odalarda bağlantı daha geç zayıflar.", 130, new Vector3(-0.11f, 0.13f, -0.06f)),
        };

        int _marketSecim;

        void MarketEkrani(float x0, float sx)
        {
            var v = Ilerleme.V;
            if (Tus(new Rect(x0, 114, 210, 52), "←  OFİSE DÖN", false, true, 24)) { OfisOgesiKapat(); return; }
            Yaz(new Rect(x0, 182, 520, 44), "ROBOT MARKETİ", 38, Pirinc, TextAnchor.MiddleLeft, _baslik);

            // 3B robot üstünde sade noktalar (yalnız seçili parçanın etiketi çıkar, robotun üstü yazıya boğulmaz!)
            for (int i = 0; i < MarketOgeleri.Length; i++)
            {
                var u = MarketOgeleri[i];
                if (_ofis == null || !_ofis.RobotNoktaEkran(u.ofset, _s, out var p)) continue;
                bool sec = _marketSecim == i;
                bool takili = Ilerleme.Var(u.id);
                p.x = Mathf.Clamp(p.x, x0 + 50f, W * 0.46f);
                p.y = Mathf.Clamp(p.y, 260f, H - 100f);
                Color c = takili ? Yesil : sec ? Kehribar : new Color(0.85f, 0.72f, 0.48f, 0.85f);
                Daire(p, sec ? 18f : 11f, new Color(c.r, c.g, c.b, sec ? 0.35f : 0.22f));
                Halka(p, sec ? 13f : 8f, c, sec ? 2.5f : 1.5f);
                Daire(p, sec ? 6f : 4f, c);
                if (sec)
                {
                    var et = new Rect(p.x + 18f, p.y - 19f, 134f, 38f);
                    Kutu(et, new Color(0.05f, 0.07f, 0.08f, 0.92f), 19f);
                    Cerceve(et, c, 19f, 2f);
                    Yaz(et, u.parca, 20, c, TextAnchor.MiddleCenter, _baslik);
                }
                if (Tik(new Rect(p.x - 28f, p.y - 28f, 56f, 56f))) { _marketSecim = i; ses?.CemberSecildi(); }
            }

            // Sağda tek sade odak kartı + üstte ince parça sekmeleri (karmaşa yok!)
            float sagX = W * 0.52f;
            float sagW = sx - sagX;
            var panel = new Rect(sagX, 178, sagW, 690);
            Kutu(panel, new Color(0.05f, 0.07f, 0.08f, 0.90f), 20f);
            Cerceve(panel, PirincSoluk, 20f, 1.8f);

            // İnce parça sekmeleri (tek satırda 4 + 3 ferah hap)
            float px = panel.x + 30f, py = panel.y + 30f;
            float pw = (panel.width - 60f - 30f) / 4f;
            for (int i = 0; i < MarketOgeleri.Length; i++)
            {
                var u = MarketOgeleri[i];
                bool sec = _marketSecim == i;
                bool takili = Ilerleme.Var(u.id);
                var tr = new Rect(px + (i % 4) * (pw + 10f), py + (i / 4) * 58f, pw, 48f);
                Kutu(tr, sec ? Kehribar : new Color(1, 1, 1, 0.05f), 24f);
                if (!sec && takili) Cerceve(tr, Yesil, 24f, 1.5f);
                Yaz(tr, u.parca, 21, sec ? Celik : (takili ? Yesil : Metin), TextAnchor.MiddleCenter, _baslik);
                if (Tik(tr)) { _marketSecim = i; ses?.CemberSecildi(); }
            }

            Kutu(new Rect(panel.x + 30, panel.y + 162, panel.width - 60, 1.5f), new Color(1, 1, 1, 0.10f));

            // Tek büyük odaklı parça açıklaması
            var s = MarketOgeleri[Mathf.Clamp(_marketSecim, 0, MarketOgeleri.Length - 1)];
            bool var_ = Ilerleme.Var(s.id);
            Yaz(new Rect(panel.x + 34, panel.y + 188, panel.width - 68, 30), Buyuk(s.parca) + " YÜKSELTMESİ", 19, Pirinc, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(panel.x + 34, panel.y + 224, panel.width - 68, 58), s.ad, 44, Metin, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(panel.x + 34, panel.y + 304, panel.width - 68, 170), s.aciklama, 28, new Color(0.84f, 0.85f, 0.82f), TextAnchor.UpperLeft, _govde, true);

            if (var_)
            {
                var tk = new Rect(panel.x + 34, panel.yMax - 108, 220, 68);
                Cerceve(tk, Yesil, 12f, 2.5f);
                Yaz(tk, "✓  TAKILI", 28, Yesil, TextAnchor.MiddleCenter, _mono);
            }
            else
            {
                KrediSimge(new Vector2(panel.x + 50, panel.yMax - 146), 14f, Kehribar);
                Yaz(new Rect(panel.x + 76, panel.yMax - 166, 280, 40), $"{s.fiyat} SK", 34, Kehribar, TextAnchor.MiddleLeft, _mono);
                if (Tus(new Rect(panel.x + 34, panel.yMax - 104, panel.width - 68, 72), v.Para >= s.fiyat ? "SATIN AL VE ROBOTA TAK" : $"YETERSİZ KREDİ ({v.Para} / {s.fiyat} SK)", true, v.Para >= s.fiyat, 28))
                {
                    v.Para -= s.fiyat;
                    v.Yukseltmeler.Add(s.id);
                    Ilerleme.Kaydet();
                    ses?.RaporDamgaCal();
                    Titret();
                    Toast(s.ad + " robota takıldı.");
                }
            }
        }

        void SesKaydiriciCiz(Rect r, string sahipId)
        {
            // Sol tarafta tek tık sessize alma, ortada sürüklenebilir ses barı, sağda canlı yüzde
            var sessizBtn = new Rect(r.x, r.y + (r.height - 46f) * 0.5f, 118f, 46f);
            bool kapali = AudioListener.volume <= 0.01f;
            Kutu(sessizBtn, kapali ? new Color(0.58f, 0.22f, 0.16f, 0.85f) : CelikAcik, 10f);
            Cerceve(sessizBtn, kapali ? Bakir : PirincSoluk, 10f, 1.5f);
            Yaz(sessizBtn, kapali ? "SESSİZ" : "SES AÇIK", 18, Metin, TextAnchor.MiddleCenter, _mono);
            if (Tik(sessizBtn)) { AudioListener.volume = kapali ? 0.80f : 0f; Titret(); }

            var track = new Rect(r.x + 140f, r.y + r.height * 0.5f - 6f, r.width - 244f, 12f);
            var hit = new Rect(track.x - 16f, r.y, track.width + 32f, r.height);
            var p = Sahibi(sahipId) ?? Yakala(hit, sahipId);
            if (p != null)
            {
                AudioListener.volume = Mathf.Clamp01((p.Simdi.x - track.x) / Mathf.Max(1f, track.width));
            }
            float val = Mathf.Clamp01(AudioListener.volume);
            Kutu(track, new Color(1, 1, 1, 0.14f), 6f);
            Kutu(new Rect(track.x, track.y, track.width * val, track.height), Kehribar, 6f);
            var dugmeM = new Vector2(track.x + track.width * val, track.center.y);
            Daire(dugmeM, 18f, Kehribar);
            Halka(dugmeM, 18f, Metin, 2.5f);
            Daire(dugmeM, 6f, Celik);

            Yaz(new Rect(r.xMax - 90f, r.y, 90f, r.height), $"%{Mathf.RoundToInt(val * 100f)}", 26, Kehribar, TextAnchor.MiddleRight, _mono);
        }

        // ------------------------------------------------------------ ayarlar katmanı (ses kaydırıcısı + hikâyeye yedirilmiş ev/kule seçenekleri)
        void AyarlarKatmani()
        {
            var r = KatmanKutusu(1080, 770, "Ayarlar");
            float x = r.x + 44f, w = r.width - 88f, y = r.y + 108f;

            // 1) Sürüklenebilir Ses Seviyesi Çubuğu
            Baslik(new Rect(x, y, 500, 26), "SES SEVİYESİ", 20);
            y += 32f;
            SesKaydiriciCiz(new Rect(x, y, w, 62f), "ayarlar_ses");

            // 2) Hikâye ve Eğitim
            y += 86f;
            Baslik(new Rect(x, y, 500, 26), "HİKÂYE VE OFİS EĞİTİMİ", 20);
            y += 30f;
            Yaz(new Rect(x, y, w, 34), "Masa 8'deki ilk gününe dönüp açılış hikâyesini izleyebilir ya da ofis ve saha eğitimini baştan açabilirsin.", 21, Soluk, TextAnchor.MiddleLeft, _govde);
            y += 42f;
            float yari = (w - 20f) * 0.5f;
            if (Tus(new Rect(x, y, yari, 62), "AÇILIŞ HİKÂYESİNİ İZLE", false, true, 23))
            {
                _katman = Katman.Yok;
                TanitimiBaslat();
                return;
            }
            if (Tus(new Rect(x + yari + 20f, y, yari, 62), "EĞİTİMİ BAŞTAN BAŞLAT", false, true, 23))
            {
                Ilerleme.V.EgitimBitti = false;
                Ilerleme.Kaydet();
                _ofisEgitimAdim = 0;
                _katman = Katman.Yok;
                Toast("Ofis ve saha eğitimi baştan açıldı.");
                return;
            }

            // 3) Ev Haritası ve Sinyal Kuleleri (hikâyeye uygun açıklayıcı bölüm)
            y += 88f;
            Baslik(new Rect(x, y, 600, 26), "SİNYAL KULELERİ VE EV HARİTASI", 20);
            y += 30f;
            Yaz(new Rect(x, y, w, 54), "Yeni bir eve taşındığında ya da odadaki sinyal kulelerinin yerini değiştirdiğinde haritayı sıfırlayıp robotla yeniden kule bağlantısı kurabilirsin.", 21, Soluk, TextAnchor.UpperLeft, _govde, true);
            y += 62f;
            if (Tus(new Rect(x, y, yari, 62), "KULE KURULUMUNA ÇIK", true, true, 23))
            {
                _katman = Katman.Yok;
                KuleKurulumuBaslat();
                return;
            }
            if (Tus(new Rect(x + yari + 20f, y, yari, 62), "KAYITLI EV HARİTASINI SIFIRLA", false, true, 22))
                Onayla("Ev haritası sıfırlansın mı?", "Kayıtlı sinyal kulelerinin konumları silinir. Bir sonraki girişte robot kuleleri yeni yerlerinden tekrar öğrenir.", "SIFIRLA", () =>
                {
                    _aruco?.HaritayiSifirla();
                    Ilerleme.V.OdaKuruldu = false;
                    Ilerleme.Kaydet();
                    Toast("Ev haritası sıfırlandı. Bir sonraki görevde kule kurulumu önerilecek.");
                });

            // 4) Robot ve Bağlantı
            y += 88f;
            Baslik(new Rect(x, y, 500, 26), "ROBOT VE BAĞLANTI", 20);
            y += 30f;
            string durum = _mod == KaynakModu.Robot
                ? (RobotBagli ? (!string.IsNullOrEmpty(_panel.Status?.ag) ? $"Saha robotu '{_panel.Status.ag}' ağına bağlı ve göreve hazır." : "Saha robotu bağlı ve göreve hazır.") : "Saha robotuyla bağlantı kesildi.")
                : _mod == KaynakModu.Simulasyon
                    ? "Şu an 3B Simülasyon Ev modundasın — gerçek robot olmadan özgürce test edebilirsin."
                    : "Şu an Kayıtlı Oda modundasın — gerçek robot bağlı değil.";
            Yaz(new Rect(x, y, w, 34), durum, 21, Soluk, TextAnchor.MiddleLeft, _govde);
            y += 42f;
            float uclu = (w - 32f) / 3f;
            if (Tus(new Rect(x, y, uclu, 60), "BAĞLANTI EKRANI", false, true, 21)) { _katman = Katman.Yok; BaglantiyaDon(); }
            if (Tus(new Rect(x + uclu + 16f, y, uclu, 60), "WI-FI AYARLARI", false, RobotBagli, 21)) { _katman = Katman.Wifi; WifiYenile(); }
            if (Tus(new Rect(x + (uclu + 16f) * 2f, y, uclu, 60), "ROBOTU KAPAT", false, RobotBagli, 21))
                Onayla("Saha robotu kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için üzerindeki güç anahtarını kullanman gerekir.", "KAPAT", RobotuKapat);
        }

        // ------------------------------------------------------------ gerçek fiziksel mandallı personel yaka kartı
        void FizikselBelgeEkrani(float x0)
        {
            var v = Ilerleme.V;
            if (varliklar.personelKarti != null)
                GUI.DrawTexture(new Rect(0, 0, W, H), varliklar.personelKarti, ScaleMode.StretchToFill);
            else
                Kutu(new Rect(0, 0, W, H), new Color32(36, 26, 18, 255));

            // Sol üstte geri tuşu
            var geri = new Rect(x0, 26, 198, 48);
            Kutu(geri, new Color(0.08f, 0.06f, 0.04f, 0.82f), 8f);
            Cerceve(geri, Pirinc, 8f, 1.5f);
            Yaz(geri, "←  OFİSE DÖN", 22, Kagit, TextAnchor.MiddleCenter, _baslik);
            if (Tik(geri)) { OfisOgesiKapat(); return; }

            // Üst koyu şerit (mandal tam ortada %50'de — sol ve sağa tam oturur!)
            Yaz(new Rect(W * 0.220f, H * 0.278f, W * 0.24f, 44), "STILLHOUSE INC.", 34, Kagit, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(W * 0.220f, H * 0.314f, W * 0.24f, 28), "PERSONEL KİMLİĞİ", 17, Pirinc, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(W * 0.560f, H * 0.286f, W * 0.22f, 48), "NO: OP-08", 34, Pirinc, TextAnchor.MiddleRight, _mono);

            // Sol gömme çerçeve içine şirket arması + ıslak damga
            var foto = new Rect(W * 0.236f, H * 0.425f, W * 0.168f, H * 0.382f);
            if (varliklar.poster != null)
                GUI.DrawTexture(new Rect(foto.x + 14, foto.y + 18, foto.width - 28, foto.height - 36), varliklar.poster, ScaleMode.ScaleToFit);

            // Islak damga (çerçevenin alt kenarına hafifçe basılmış gibi)
            var damga = new Rect(W * 0.248f, H * 0.725f, 240, 68);
            var esk = GUI.matrix;
            GUIUtility.RotateAroundPivot(-8f, damga.center * _s);
            Color dc = v.TasmaOldu ? MurekkepKirmizi : new Color(0.14f, 0.42f, 0.24f, 0.88f);
            Cerceve(damga, dc, 6f, 4f);
            Yaz(damga, v.TasmaOldu ? "ACİL PROTOKOL" : "AKTİF PERSONEL", 23, dc, TextAnchor.MiddleCenter, _mono);
            GUI.matrix = esk;

            // Sağdaki 8 gerçek daktilo satırının üstüne doğrudan mürekkep yazı (SIFIR gri kutu!)
            int dogru = 0;
            foreach (var rp in v.Raporlar) if (rp.Dogru) dogru++;
            string[] satir =
            {
                "UNVAN|Saha Operatörü (Masa 8)",
                "SEVİYE|Seviye " + Ilerleme.Seviye + "  ·  " + v.TP + " TP",
                "BAKİYE|" + v.Para + " SK",
                "TAMAMLANAN|" + v.Raporlar.Count + " görev",
                "DOĞRU TEŞHİS|" + dogru + (v.Raporlar.Count > 0 ? $"  (%{100 * dogru / v.Raporlar.Count})" : "  (—)"),
                "FOTOĞRAF|" + v.ToplamFoto + " arşiv karesi",
                "HASAR KAYDI|" + v.Bozulma + " kez",
                "DURUM|" + (v.Son == 1 ? "Kule Operasyonları" : v.Son == 2 ? "Bağımsız" : v.TasmaOldu ? "Taşma sonrası" : "Aktif"),
            };
            float lx = W * 0.440f;
            float lw = W * 0.332f;
            // Kart üzerindeki basılı yatay çizgilerin tam üstüne oturacak hassas taban hizası
            for (int i = 0; i < satir.Length; i++)
            {
                var p = satir[i].Split('|');
                float cizgiY = H * (0.455f + i * 0.0448f);
                Yaz(new Rect(lx, cizgiY - 35f, 185f, 30f), p[0], 18, MurekkepSoluk, TextAnchor.LowerLeft, _mono);
                Yaz(new Rect(lx + 190f, cizgiY - 37f, lw - 190f, 33f), p[1], 24, Murekkep, TextAnchor.LowerLeft, _baslik);
            }
        }

        // ------------------------------------------------------------ tur HUD'u
        Vector2 _joyMerkez, _joy;
        int _seciliSlot;

        void TurEkrani()
        {
            if (tur.Bitti && tur.Rapor != null && _ekran == Ekran.Tur) { RaporGoster(tur.Rapor); return; }
            var rb = tur.Robot;
            if (rb == null) return;
            EkranEtkileri();

            // --- sol üst sade taktik kamera telemetri şeridi (kalın kutu yok, ince koyu bant + dikey ayraçlar)
            float x = _solBosluk + 8f, y = 18f;
            var ustBar = new Rect(x - 6, y, 634, 62);
            Kutu(ustBar, new Color(0.03f, 0.04f, 0.05f, 0.72f), 12f);
            Kutu(new Rect(ustBar.x + 12, ustBar.yMax - 1.5f, ustBar.width - 24, 1.5f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.25f));

            // 1) PİL
            float pil = tur.Kalan01;
            var pr = new Rect(x + 12, y + 19, 36, 20);
            Cerceve(pr, pil < 0.2f ? Bakir : Metin, 3f, 1.8f);
            Kutu(new Rect(pr.xMax, pr.y + 6, 3, 8), pil < 0.2f ? Bakir : Metin, 1.5f);
            Kutu(new Rect(pr.x + 3, pr.y + 3, (pr.width - 6) * pil, pr.height - 6), pil < 0.2f ? Bakir : Yesil, 1.5f);
            Yaz(new Rect(x + 56, y + 8, 72, 42), $"%{pil * 100f:0}", 24, pil < 0.2f ? Bakir : Metin, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(x + 134, y + 14, 1f, 34), new Color(1, 1, 1, 0.10f));

            // 2) SİNYAL
            float sinyal = Mathf.Min(_kaynak != null ? _kaynak.Sinyal : 1f, tur.Sinyal01);
            SinyalCubugu(new Rect(x + 150, y + 17, 34, 24), sinyal);
            Yaz(new Rect(x + 190, y + 8, 52, 42), $"%{sinyal * 100f:0}", 19, sinyal < 0.35f ? Bakir : Soluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(x + 248, y + 14, 1f, 34), new Color(1, 1, 1, 0.10f));

            // 3) ISI (TERMOMETRE)
            TermometreCiz(new Rect(x + 260, y + 7, 112, 46), tur.Sicaklik);
            Kutu(new Rect(x + 380, y + 14, 1f, 34), new Color(1, 1, 1, 0.10f));

            // 4) TILSIM (yakınlık elması)
            float tl = tur.Tilsim01;
            var tm = new Vector2(x + 408, y + 30);
            float titre = tl > 0.55f ? UnityEngine.Random.Range(-1.6f, 1.6f) * tl : 0f;
            Color tc = Color.Lerp(Soluk, Kehribar, tl);
            if (tl > 0.15f) Daire(tm + new Vector2(titre, 0), 16f + 8f * tl, new Color(Kehribar.r, Kehribar.g, Kehribar.b, 0.28f * tl));
            var tEsk = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, (tm + new Vector2(titre, 0)) * _s);
            Cerceve(new Rect(tm.x + titre - 9f, tm.y - 9f, 18f, 18f), tc, 2.5f, 2f);
            Kutu(new Rect(tm.x + titre - 3.5f, tm.y - 3.5f, 7f, 7f), tc, 1.5f);
            GUI.matrix = tEsk;
            Yaz(new Rect(x + 428, y + 8, 86, 42), tl > 0.55f ? "YAKIN!" : "TILSIM", 16, tl > 0.55f ? Kehribar : Soluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(x + 516, y + 14, 1f, 34), new Color(1, 1, 1, 0.10f));

            // 5) GÖVDE / ZIRH
            float hx = x + 530;
            for (int i = 0; i < rb.MaksHasar; i++)
            {
                bool saglam = i < (rb.MaksHasar - rb.Hasar);
                var hr = new Rect(hx + i * 28, y + 21, 20, 18);
                Kutu(hr, saglam ? new Color(0.46f, 0.78f, 0.56f, 0.88f) : new Color(0.77f, 0.25f, 0.18f, 0.88f), 4f);
            }

            // telsiz canlı seviye çubuğu
            if (rb.TelsizAcik && tur.TelsizSeviye > 0.05f)
            {
                var tr = new Rect(x + 6, y + 66, 240, 7);
                Kutu(tr, new Color(0, 0, 0, 0.52f), 3.5f);
                Kutu(new Rect(tr.x + 1, tr.y + 1, (tr.width - 2) * tur.TelsizSeviye, tr.height - 2), Color.Lerp(Kehribar, Bakir, tur.TelsizSeviye), 3f);
            }

            // --- görev satırı
            bool otoGoster = _mod == KaynakModu.Kayit;
            if (!string.IsNullOrEmpty(tur.Gorev))
            {
                float solSinir = ustBar.xMax + 16f;
                float sagSinir = W - _sagBosluk - (otoGoster ? 602f : 396f);
                float aralik = sagSinir - solSinir;
                Rect g;
                if (aralik >= 420f)
                {
                    float ge = Mathf.Min(780f, aralik);
                    g = new Rect(solSinir + (aralik - ge) * 0.5f, 20, ge, 58);
                }
                else
                {
                    float ge = Mathf.Min(820f, W - 240f);
                    g = new Rect((W - ge) * 0.5f, 92, ge, 48);
                }
                Kutu(g, new Color(0.03f, 0.04f, 0.05f, 0.68f), 28f);
                Cerceve(g, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.22f), 28f, 1.2f);
                Daire(new Vector2(g.x + 24, g.center.y), 5.5f, Kehribar);
                Yaz(new Rect(g.x + 42, g.y, g.width - 54, g.height), tur.Gorev, 22, Metin, TextAnchor.MiddleLeft, _govde);
            }

            // --- sağ üst (yalnızca kayıtlı odada OTO-TUR, simülasyonda ve robotta doğrudan sürüş!)
            float sx = W - _sagBosluk;
            if (otoGoster)
            {
                var otoR = new Rect(sx - 586, 20, 192, 62);
                Kutu(otoR, _otoIzleme ? Kehribar : new Color(0.04f, 0.05f, 0.06f, 0.68f), 14f);
                Cerceve(otoR, Kehribar, 14f, 1.8f);
                Yaz(otoR, _otoIzleme ? "⏹ DURDUR" : "▶ OTO-TUR", 22, _otoIzleme ? Celik : Kehribar, TextAnchor.MiddleCenter, _baslik);
                if (Tik(otoR)) { OtoIzlemeBaslat(!_otoIzleme); Titret(); }
            }
            if (!(tur.Ayar != null && tur.Ayar.KuleKurulum))
                if (KucukTus(new Rect(sx - 380, 20, 180, 62), "DEFTER")) { _katman = Katman.Defter; ses?.DefterAcildi(); Titret(); }
            if (KucukTus(new Rect(sx - 186, 20, 180, 62), "MENÜ")) { _katman = Katman.Menu; Titret(); }

            // --- Kapı oku (bozukken, pil azken ya da tüm kuleler bağlanıp Kapı'ya dönüş gerektiğinde)
            if (rb.Bozuldu || pil < 0.25f || (tur.Ayar != null && tur.Ayar.KuleKurulum && tur.TumKulelerKalibre))
            {
                var m = new Vector2(W * 0.5f, 162);
                Kutu(new Rect(m.x - 90, m.y - 34, 180, 68), new Color(0, 0, 0, 0.52f), 34f);
                var esk = GUI.matrix;
                GUIUtility.RotateAroundPivot(tur.KapiYonu, new Vector2(m.x - 44, m.y) * _s);
                Kutu(new Rect(m.x - 52, m.y - 4, 22, 8), Kehribar, 3f);
                Kutu(new Rect(m.x - 36, m.y - 12, 8, 24), Kehribar, 3f);
                GUI.matrix = esk;
                Yaz(new Rect(m.x - 20, m.y - 34, 100, 68), "KAPI", 24, Kehribar, TextAnchor.MiddleLeft, _mono);
            }

            // --- 360° sürükleyerek etrafa bakma (hem canlı robotta hem 3B Simülasyon Evde!) + Ortaya Dön tuşu
            bool bakisKaydi = false;
            if ((_mod == KaynakModu.Robot && _canli != null) || (_mod == KaynakModu.Simulasyon && _simKaynak != null))
                bakisKaydi = BakisSurukleCiz();

            // --- zayıf sinyal ve ön engel uyarıları
            bool zayifSinyal = sinyal < 0.35f || (_robotlu && link != null && link.IsWeak);
            if (zayifSinyal)
            {
                float nabiz = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 6f);
                var sr = new Rect((W - 520f) * 0.5f, 114f, 520f, 50f);
                Kutu(sr, new Color(0.68f, 0.18f, 0.10f, 0.88f * nabiz), 25f);
                Cerceve(sr, new Color(1f, 0.78f, 0.25f, 0.9f), 25f, 2f);
                Yaz(sr, "▲  KULE SİNYALİ ZAYIFLIYOR", 24, Metin, TextAnchor.MiddleCenter, _baslik);
            }
            if (derinlik != null && derinlik.CarpismaFreniAktif)
            {
                float ey = bakisKaydi ? H - 252f : H - 190f;
                var er = new Rect((W - 620f) * 0.5f, ey, 620f, 52f);
                Kutu(er, new Color(0.14f, 0.10f, 0.05f, 0.90f), 26f);
                Cerceve(er, Kehribar, 26f, 2f);
                Yaz(er, $"▲  ÖN SENSÖR: ENGEL ({derinlik.OnEngelMesafesiM * 100f:0} cm)  ·  DÖN VEYA GERİ ÇEKİL", 22, Kehribar, TextAnchor.MiddleCenter, _baslik);
            }

            // --- sol alt: sabit joystick + sürüş modu
            JoystickCiz();
            var vr = new Rect(x + 14, H - 398, 326, 60);
            Kutu(vr, new Color(0.05f, 0.06f, 0.08f, 0.62f), 30f);
            Cerceve(vr, PirincSoluk, 30f, 2f);
            string vites = rb.AktifVites switch { Vites.Yavas => "YAVAŞ", Vites.Hizli => "HIZLI", Vites.Duruyor => "DUR", _ => "NORMAL" };
            Yaz(vr, "SÜRÜŞ MODU: " + vites, 23, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(vr)) { tur.VitesDegistir(); Titret(); }

            // --- sağ kenar ve sağ alt (kule kurulum turunda yalnız FAR ve sürüş görünür, sade ve yormaz)
            SagKenarYardimcilarCiz(sx);
            if (!(tur.Ayar != null && tur.Ayar.KuleKurulum))
                SagAltKullanCiz(sx);

            // --- bağlam tuşu (KAPI / TAMİR / KALİBRE)
            BaglamCiz(sx);

            // --- yakalama dolum çubuğu
            if (tur.SeciliYakalama >= 0) YakalamaCiz();

            // --- bildirim
            if (Time.time < tur.BildirimZamani && !string.IsNullOrEmpty(tur.Bildirim))
            {
                float a = Mathf.Clamp01((tur.BildirimZamani - Time.time) * 2f);
                float en = Mathf.Min(860f, W - 900f);
                float by = tur.SeciliYakalama >= 0 ? H - 356f : (bakisKaydi ? H - 256f : H - 208f);
                var r = new Rect((W - en) * 0.5f, by, en, 60);
                Kutu(r, new Color(0.05f, 0.06f, 0.08f, 0.84f * a), 30f);
                Cerceve(r, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.35f * a), 30f, 1.5f);
                Yaz(r, tur.Bildirim, 25, new Color(Metin.r, Metin.g, Metin.b, a), TextAnchor.MiddleCenter, _govde);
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
            if (soguk || sicak)
            {
                Kutu(r, new Color(civa.r, civa.g, civa.b, 0.16f), 8f);
                Cerceve(r, new Color(civa.r, civa.g, civa.b, 0.55f), 8f, 1.2f);
            }

            float tx = r.x + 15f;
            float ty = r.y + 8f;
            Cerceve(new Rect(tx - 3.5f, ty, 7f, 20f), new Color(1, 1, 1, 0.55f), 3.5f, 1.3f);
            float dolum = Mathf.Clamp01((derece + 5f) / 40f);
            float ch = Mathf.Max(4f, 16f * dolum);
            Kutu(new Rect(tx - 2f, ty + 18f - ch, 4f, ch), civa, 2f);
            Daire(new Vector2(tx, ty + 24f), 6f, civa);
            Halka(new Vector2(tx, ty + 24f), 6.8f, new Color(1, 1, 1, 0.55f), 1.2f);

            Yaz(new Rect(r.x + 28f, r.y + 2f, r.width - 30f, r.height - 4f), $"{derece:0}°C", 24, civa, TextAnchor.MiddleLeft, _mono);
        }

        void SagKenarYardimcilarCiz(float sx)
        {
            var rb = tur.Robot;
            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;
            float mx = sx - 52f;
            const float R = 36f;

            // 1) FAR (mini ikon)
            var farM = new Vector2(mx, 168f);
            var farR = new Rect(farM.x - R, farM.y - R, R * 2f, R * 2f);
            Daire(farM, R, rb.FarAcik ? new Color(0.95f, 0.72f, 0.30f, 0.90f) : new Color(0.05f, 0.06f, 0.08f, 0.62f));
            Halka(farM, R, rb.FarAcik ? Kehribar : PirincSoluk, 2f);
            FarSimgesiCiz(new Vector2(farM.x, farM.y - 7f), rb.FarAcik ? Celik : Metin, rb.FarAcik, 0.72f);
            Yaz(new Rect(farM.x - R, farM.y + 11f, R * 2f, 20f), "FAR", 13, rb.FarAcik ? Celik : Soluk, TextAnchor.MiddleCenter, _mono);
            if (Tik(farR) || (kb != null && kb.fKey.wasPressedThisFrame)) { tur.FarDegistir(); Titret(); }

            // 2) TELSİZ (mini ikon)
            var telM = new Vector2(mx, 256f);
            var telR = new Rect(telM.x - R, telM.y - R, R * 2f, R * 2f);
            bool telAcik = rb.TelsizAcik;
            Daire(telM, R, telAcik ? new Color(0.84f, 0.58f, 0.24f, 0.85f) : new Color(0.05f, 0.06f, 0.08f, 0.62f));
            Halka(telM, R, telAcik ? Kehribar : PirincSoluk, 2f);
            TelsizSimgesiCiz(new Vector2(telM.x, telM.y - 7f), telAcik ? Celik : Soluk, telAcik, 0.72f);
            Yaz(new Rect(telM.x - R, telM.y + 11f, R * 2f, 20f), "TELSİZ", 12, telAcik ? Celik : Soluk, TextAnchor.MiddleCenter, _mono);
            if (Tik(telR) || (kb != null && kb.tKey.wasPressedThisFrame)) { tur.TelsizDegistir(); Titret(); }

            // 3) FOTO (mini ikon)
            var fotoM = new Vector2(mx, 344f);
            var fotoR = new Rect(fotoM.x - R, fotoM.y - R, R * 2f, R * 2f);
            Daire(fotoM, R, new Color(0.06f, 0.08f, 0.10f, Basili(fotoR) ? 0.90f : 0.66f));
            Halka(fotoM, R, Pirinc, 2f);
            FotoSimgesiCiz(new Vector2(fotoM.x, fotoM.y - 7f), Metin, 0.72f);
            Yaz(new Rect(fotoM.x - R, fotoM.y + 11f, R * 2f, 20f), "FOTO", 13, Kehribar, TextAnchor.MiddleCenter, _mono);
            if (Tik(fotoR) || (kb != null && kb.cKey.wasPressedThisFrame)) { tur.FotografCek(); Titret(); }
        }

        void SagAltKullanCiz(float sx)
        {
            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;

            // Üstte ufak 3 slot seçici (seçmek güvenli — hemen bırakmaz, seçili alet 3B robot kancasına geçer!)
            const float sb = 82f, ara = 12f;
            float topEn = sb * 3f + ara * 2f; // 270 px
            float x0 = sx - topEn - 12f;
            float sy = H - 238f;

            for (int i = 0; i < 3; i++)
            {
                var s = tur.Slotlar[i];
                var sr = new Rect(x0 + i * (sb + ara), sy, sb, sb);
                bool sec = _seciliSlot == i && s.Dolu;
                Color kenar = !s.Dolu ? new Color(1, 1, 1, 0.08f) : sec ? (s.Yakalama ? Bakir : Kehribar) : PirincSoluk;
                Kutu(sr, sec ? new Color(0.16f, 0.18f, 0.20f, 0.92f) : new Color(0.05f, 0.06f, 0.08f, s.Dolu ? 0.70f : 0.36f), 16f);
                Cerceve(sr, kenar, 16f, sec ? 3f : 1.5f);
                Yaz(new Rect(sr.x + 7, sr.y + 4, 22, 18), (i + 1).ToString(), 14, sec ? Kehribar : Soluk, TextAnchor.UpperLeft, _mono);

                if (s.Dolu)
                {
                    Ikon(new Rect(sr.x + (sb - 50f) * 0.5f, sr.y + 15f, 50f, 50f), SlotIkon(s));
                    if (!s.Yakalama && s.Kalan > 1)
                    {
                        var roz = new Rect(sr.xMax - 32f, sr.y + 4f, 28f, 20f);
                        Kutu(roz, Kehribar, 10f);
                        Yaz(roz, $"×{s.Kalan}", 13, Celik, TextAnchor.MiddleCenter, _mono);
                    }
                }
                else
                {
                    Yaz(sr, "—", 22, new Color(1, 1, 1, 0.18f), TextAnchor.MiddleCenter, _mono);
                }

                bool secTik = Tik(sr) || (kb != null && ((i == 0 && kb.digit1Key.wasPressedThisFrame) || (i == 1 && kb.digit2Key.wasPressedThisFrame) || (i == 2 && kb.digit3Key.wasPressedThisFrame)));
                if (secTik && s.Dolu)
                {
                    _seciliSlot = i;
                    // Yakalama aleti seçildiyse hemen kancaya hazırla
                    if (s.Yakalama && tur.SeciliYakalama != i) tur.SlotKullan(i);
                    else if (!s.Yakalama && tur.SeciliYakalama >= 0) tur.SlotKullan(tur.SeciliYakalama);
                    ses?.CemberSecildi();
                    Titret();
                }
            }

            // Altta 1 ana KULLAN tuşu (tüm 270 px genişlik — başparmak için rahat ve net!)
            var kr = new Rect(x0, H - 140f, topEn, 108f);
            bool dolu = _seciliSlot >= 0 && _seciliSlot < 3 && tur.Slotlar[_seciliSlot].Dolu;
            var secSlot = dolu ? tur.Slotlar[_seciliSlot] : default;
            bool yakalama = dolu && secSlot.Yakalama;

            if (yakalama)
            {
                if (tur.SeciliYakalama != _seciliSlot) tur.SlotKullan(_seciliSlot);
                var kp = Sahibi("kullan") ?? Yakala(kr, "kullan");
                bool basili = (kp != null && !kp.Bitti) || (kb != null && kb.spaceKey.isPressed);
                tur.YakalamaBasili = basili;
                Kutu(kr, basili ? new Color(0.86f, 0.32f, 0.20f, 0.96f) : new Color(0.68f, 0.24f, 0.16f, 0.88f), 24f);
                Cerceve(kr, Kehribar, 24f, basili ? 3.5f : 2.5f);
                Ikon(new Rect(kr.x + 18, kr.y + 22, 62, 62), SlotIkon(secSlot));
                Yaz(new Rect(kr.x + 88, kr.y + 18, kr.width - 102, 42), "KULLAN", 34, Metin, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(kr.x + 88, kr.y + 58, kr.width - 102, 30), Buyuk(secSlot.Ad) + "  ·  BASILI TUT", 15, Kehribar, TextAnchor.MiddleLeft, _mono);
            }
            else
            {
                tur.YakalamaBasili = false;
                bool bas = Basili(kr);
                Kutu(kr, dolu ? (bas ? new Color(0.82f, 0.60f, 0.22f, 0.96f) : new Color(0.95f, 0.71f, 0.27f, 0.92f)) : new Color(0.08f, 0.10f, 0.12f, 0.55f), 24f);
                Cerceve(kr, dolu ? Kehribar : new Color(1, 1, 1, 0.12f), 24f, 2.5f);
                if (dolu)
                {
                    Ikon(new Rect(kr.x + 18, kr.y + 22, 62, 62), SlotIkon(secSlot));
                    Yaz(new Rect(kr.x + 88, kr.y + 18, kr.width - 102, 42), "KULLAN", 36, Celik, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(kr.x + 88, kr.y + 58, kr.width - 102, 30), Buyuk(secSlot.Ad) + "  ·  YERE BIRAK", 16, new Color(0.14f, 0.12f, 0.08f), TextAnchor.MiddleLeft, _mono);
                    if (Tik(kr) || (kb != null && kb.spaceKey.wasPressedThisFrame)) { tur.SlotKullan(_seciliSlot); Titret(); }
                }
                else
                {
                    Yaz(kr, "ALET YOK", 28, Soluk, TextAnchor.MiddleCenter, _baslik);
                }
            }
        }

        void FarSimgesiCiz(Vector2 m, Color c, bool acik, float sc = 1f)
        {
            Kutu(new Rect(m.x - 20f * sc, m.y - 12f * sc, 20f * sc, 24f * sc), c, 10f * sc);
            Kutu(new Rect(m.x - 6f * sc, m.y - 12f * sc, 8f * sc, 24f * sc), c, 2f * sc);
            float a = acik ? 1f : 0.55f;
            Color ic = new Color(c.r, c.g, c.b, a);
            Kutu(new Rect(m.x + 8f * sc, m.y - 11f * sc, 14f * sc, 3.5f * sc), ic, 1.5f);
            Kutu(new Rect(m.x + 8f * sc, m.y - 1.5f * sc, 17f * sc, 3.5f * sc), ic, 1.5f);
            Kutu(new Rect(m.x + 8f * sc, m.y + 8f * sc, 14f * sc, 3.5f * sc), ic, 1.5f);
        }

        void TelsizSimgesiCiz(Vector2 m, Color c, bool acik, float sc = 1f)
        {
            Kutu(new Rect(m.x - 14f * sc, m.y - 10f * sc, 24f * sc, 26f * sc), c, 5f * sc);
            Kutu(new Rect(m.x + 2f * sc, m.y - 24f * sc, 4f * sc, 16f * sc), c, 2f * sc);
            Color oyuk = acik ? new Color(0.90f, 0.65f, 0.28f, 0.9f) : new Color(0.08f, 0.10f, 0.12f, 0.9f);
            Kutu(new Rect(m.x - 9f * sc, m.y - 4f * sc, 14f * sc, 6f * sc), oyuk, 2f * sc);
            Kutu(new Rect(m.x - 9f * sc, m.y + 6f * sc, 14f * sc, 3f * sc), oyuk, 1.5f);
            if (acik) Halka(new Vector2(m.x + 12f * sc, m.y - 18f * sc), 7f * sc, c, 2f);
        }

        void FotoSimgesiCiz(Vector2 m, Color c, float sc = 1f)
        {
            Kutu(new Rect(m.x - 10f * sc, m.y - 20f * sc, 20f * sc, 8f * sc), c, 3f * sc);
            Kutu(new Rect(m.x - 24f * sc, m.y - 14f * sc, 48f * sc, 32f * sc), c, 7f * sc);
            Daire(new Vector2(m.x, m.y + 2f * sc), 11f * sc, new Color(0.08f, 0.10f, 0.12f));
            Halka(new Vector2(m.x, m.y + 2f * sc), 7.5f * sc, Kehribar, 2f);
            Daire(new Vector2(m.x + 15f * sc, m.y - 7f * sc), 2.5f * sc, Bakir);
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
            float yaw = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisYaw : (_simKaynak != null ? _simKaynak.BakisYaw : 0f);
            float pitch = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisPitch : (_simKaynak != null ? _simKaynak.BakisPitch : 0f);

            var alan = new Rect(W * 0.24f, 110f, W * 0.54f, H - 220f);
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
                yaw = Mathf.Repeat(yaw - d.x * 0.22f + 180f, 360f) - 180f;
                pitch = Mathf.Clamp(pitch - d.y * 0.16f, -24f, 44f);
            }

            var kb = Keyboard.current;
            if (!Application.isMobilePlatform && kb != null && _girdi && _alanId == "")
            {
                if (kb.qKey.isPressed) { yaw = Mathf.Repeat(yaw - 95f * Time.unscaledDeltaTime + 180f, 360f) - 180f; _bakisMerkezle = false; }
                if (kb.eKey.isPressed) { yaw = Mathf.Repeat(yaw + 95f * Time.unscaledDeltaTime + 180f, 360f) - 180f; _bakisMerkezle = false; }
                if (kb.rKey.wasPressedThisFrame) _bakisMerkezle = true;
            }

            if (_bakisMerkezle)
            {
                float k = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
                yaw = Mathf.LerpAngle(yaw, 0f, k);
                pitch = Mathf.Lerp(pitch, 0f, k);
                if (Mathf.Abs(yaw) < 0.5f && Mathf.Abs(pitch) < 0.5f)
                {
                    yaw = 0f;
                    pitch = 0f;
                    _bakisMerkezle = false;
                }
            }

            if (_mod == KaynakModu.Robot && _canli != null) { _canli.BakisYaw = yaw; _canli.BakisPitch = pitch; }
            else if (_simKaynak != null) { _simKaynak.BakisYaw = yaw; _simKaynak.BakisPitch = pitch; }

            bool kaydi = Mathf.Abs(yaw) > 5f || Mathf.Abs(pitch) > 5f;
            if (kaydi)
            {
                var or = new Rect((W - 240f) * 0.5f, H - 190f, 240f, 52f);
                Kutu(or, new Color(0.06f, 0.08f, 0.10f, 0.88f), 26f);
                Cerceve(or, Kehribar, 26f, 2f);
                Yaz(or, "ORTAYA DÖN", 23, Kehribar, TextAnchor.MiddleCenter, _baslik);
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
                if (_otoIzleme) _otoIzleme = false;
                var d = p.Simdi - _joyMerkez;
                _joy = Vector2.ClampMagnitude(d / R, 1f);
                _joy.y = -_joy.y;
            }
            else if (_otoIzleme && _mod == KaynakModu.Kayit && _katman == Katman.Yok)
            {
                // Oto-Tur izleme modunda joystick sanki kendi sürüyormuş gibi canlanır ve oda videosu akar!
                _joy = _otoJoy;
            }
            else
            {
                _joy = Vector2.zero;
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
            // Sağ kenar mini ikonlarının solunda, KULLAN tuşuna çakışmayan temiz konum
            var r = new Rect(sx - 376, H * 0.48f, 260, 86);
            if (string.IsNullOrEmpty(t)) { tur.TamirEt(false, Time.deltaTime); return; }
            bool b = Basili(r);
            Kutu(r, b ? new Color(0.8f, 0.58f, 0.2f, 0.95f) : new Color(0.95f, 0.71f, 0.27f, 0.90f), 20f);
            Yaz(r, t, 36, Celik, TextAnchor.MiddleCenter, _baslik);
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
                if (t == "EVİ KAYDET")
                {
                    tur.KuleKurulumBitir();
                    OfiseGec();
                    Toast("Ev haritası kaydedildi. Tüm sinyal kuleleri görev için hazır!");
                }
                else if (t == "KAPI") _katman = Katman.Kapi;
                else tur.BaglamTusunaBas();
            }
        }

        void YakalamaCiz()
        {
            var s = tur.Slotlar[tur.SeciliYakalama];
            float en = 480f;
            var r = new Rect((W - en) * 0.5f, H - 280f, en, 92f);
            Kutu(r, new Color(0.05f, 0.06f, 0.08f, 0.74f), 18f);
            Cerceve(r, Bakir, 18f, 2f);
            Yaz(new Rect(r.x + 20, r.y + 8, en - 40, 30), Buyuk(s.Ad) + "  ·  " + DurumAdi(tur.YakalamaDurum), 21, Metin, TextAnchor.MiddleLeft, _mono);
            var d = new Rect(r.x + 20, r.y + 44, en - 40, 14);
            Kutu(d, new Color(1, 1, 1, 0.15f), 7f);
            Kutu(new Rect(d.x, d.y, d.width * tur.YakalamaDolum, d.height), Kehribar, 7f);
            var t = new Rect(r.x + 20, r.y + 66, en - 40, 10);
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

        // ------------------------------------------------------------ gerçek fiziksel açık deri defter (Teşhis Defteri + Saha Kitabı)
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
            if (varliklar.acikDefter != null)
                GUI.DrawTexture(new Rect(0, 0, W, H), varliklar.acikDefter, ScaleMode.StretchToFill);
            else
                Kutu(new Rect(0, 0, W, H), new Color32(44, 32, 22, 255));

            // Üst deri kenarında gerçek kitap ayraç sekmeleri (DEFTER / KİTAP / KAPAT)
            float sx = W - _sagBosluk - 36f;
            var sek1 = new Rect(sx - 500, 18, 174, 48);
            var sek2 = new Rect(sx - 314, 18, 174, 48);
            var kap = new Rect(sx - 124, 18, 124, 48);
            if (AyraSekme(sek1, "DEFTER", _defterSekme == 0)) _defterSekme = 0;
            if (AyraSekme(sek2, "KİTAP", _defterSekme == 1)) _defterSekme = 1;
            Kutu(kap, new Color(0.08f, 0.06f, 0.04f, 0.88f), 8f);
            Cerceve(kap, Pirinc, 8f, 1.5f);
            Yaz(kap, "KAPAT", 21, Kagit, TextAnchor.MiddleCenter, _mono);
            if (Tik(kap)) { _katman = Katman.Yok; return; }

            if (_defterSekme == 1)
            {
                KitapIkiSayfaCiz(ref _defterKitapKaydir);
                return;
            }

            var solSayfa = new Rect(W * 0.088f, H * 0.125f, W * 0.392f, H * 0.755f);
            var sagSayfa = new Rect(W * 0.522f, H * 0.125f, W * 0.392f, H * 0.755f);
            var defter = tur.Cekirdek.Defter;

            // --- SOL SAYFA: SAHA KANITLARI (ikon yok — el yazısı/daktilo dedektif kontrol listesi!)
            Yaz(new Rect(solSayfa.x, solSayfa.y, solSayfa.width, 44), "SAHA KANITLARI", 34, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Yaz(new Rect(solSayfa.x, solSayfa.y + 44, solSayfa.width, 24), "Satıra dokunarak işaretle:  DOĞRULANDI  /  ELENDİ  /  BOŞ", 16, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(solSayfa.x, solSayfa.y + 76, solSayfa.width, 1.8f), MurekkepCizgi);

            float y0 = solSayfa.y + 92f;
            float sh = (solSayfa.height - 110f) / 5f;
            for (int i = 0; i < 5; i++)
            {
                var e = (Enerji)i;
                var isr = defter.IsaretGetir(e);
                bool varMi = isr == DefterIsareti.Var;
                bool yokMu = isr == DefterIsareti.Yok;
                var sr = new Rect(solSayfa.x, y0 + i * sh, solSayfa.width, sh - 8f);

                // El çizimi kare kontrol kutusu ([✓] / [✕] / [ ])
                var cb = new Rect(sr.x + 6, sr.y + (sr.height - 46f) * 0.5f, 46, 46);
                Color kutuRenk = varMi ? new Color(0.14f, 0.44f, 0.25f) : yokMu ? MurekkepKirmizi : Murekkep;
                if (varMi) Kutu(cb, new Color(0.14f, 0.44f, 0.25f, 0.14f), 4f);
                else if (yokMu) Kutu(cb, new Color(0.58f, 0.17f, 0.13f, 0.12f), 4f);
                Cerceve(cb, kutuRenk, 4f, varMi || yokMu ? 2.5f : 1.6f);
                Yaz(cb, varMi ? "✓" : yokMu ? "✕" : "", 28, kutuRenk, TextAnchor.MiddleCenter, _baslik);

                Yaz(new Rect(sr.x + 70, sr.y + 18, sr.width - 210, 38), Buyuk(TurOyunu.EnerjiAdi(e)), 28, yokMu ? MurekkepSoluk : Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
                Yaz(new Rect(sr.x + 70, sr.y + 56, sr.width - 210, 44), EnerjiIpucuKisa[i], 19, MurekkepSoluk, TextAnchor.UpperLeft, _kitapFont, true);
                if (yokMu) Kutu(new Rect(sr.x + 68, sr.y + 37, 160, 2.5f), MurekkepKirmizi);

                string durumYazi = varMi ? "DOĞRULANDI" : yokMu ? "ELENDİ" : "—";
                Yaz(new Rect(sr.xMax - 140, sr.y, 134, sr.height), durumYazi, 17, varMi ? new Color(0.14f, 0.44f, 0.25f) : yokMu ? MurekkepKirmizi : MurekkepSoluk, TextAnchor.MiddleRight, _mono);

                if (i < 4) Kutu(new Rect(sr.x + 4, sr.yMax + 2, sr.width - 8, 1f), new Color(0.28f, 0.22f, 0.16f, 0.16f));
                if (Tik(sr)) { tur.DefterIsaret(e); ses?.DefterAcildi(); Titret(); }
            }

            // --- SAĞ SAYFA: OLASI TÜRLER (fotoğrafsız & ikonsuz, 2 sütun x 5 satır gerçek dedektif dizini!)
            var aday = defter.UyanYaratiklar();
            Yaz(new Rect(sagSayfa.x, sagSayfa.y, sagSayfa.width, 44), $"OLASI TÜRLER  ({aday.Count})", 34, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Yaz(new Rect(sagSayfa.x, sagSayfa.y + 44, sagSayfa.width, 24), "Kırmızı enerji baskındır  ·  Teşhis için türe dokun", 16, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(sagSayfa.x, sagSayfa.y + 76, sagSayfa.width, 1.8f), MurekkepCizgi);

            float colGap = 24f;
            float ke = (sagSayfa.width - colGap) * 0.5f;
            float kh = 104f;
            float gy = sagSayfa.y + 92f;
            // Orta ince dikey mürekkep çizgisi
            Kutu(new Rect(sagSayfa.x + ke + colGap * 0.5f, gy, 1f, kh * 5f + 4f * 10f), new Color(0.28f, 0.22f, 0.16f, 0.16f));

            for (int i = 0; i < 10; i++)
            {
                var y = StillhouseKatalog.Getir((YaratikId)i);
                bool uyar = aday.Exists(a => a.Id == y.Id);
                bool sec = defter.SeciliTeshis.HasValue && defter.SeciliTeshis.Value == y.Id;
                int sut = i / 5;
                int sat = i % 5;
                var k = new Rect(sagSayfa.x + sut * (ke + colGap), gy + sat * (kh + 10f), ke, kh);

                if (sec)
                {
                    Kutu(k, new Color(0.58f, 0.17f, 0.13f, 0.10f), 6f);
                    Cerceve(k, MurekkepKirmizi, 6f, 2.2f);
                }
                else if (sat < 4)
                {
                    Kutu(new Rect(k.x + 4, k.yMax + 4, k.width - 8, 1f), new Color(0.28f, 0.22f, 0.16f, 0.14f));
                }

                // Tür adı (serif kitap başlığı)
                Yaz(new Rect(k.x + 12, k.y + 10, k.width - 110, 38), y.Ad, 25, uyar ? Murekkep : new Color(0.45f, 0.39f, 0.32f, 0.45f), TextAnchor.MiddleLeft, _kitapBaslikFont);
                if (!uyar)
                    Kutu(new Rect(k.x + 10, k.y + 29, Mathf.Min(k.width - 28, y.Ad.Length * 15f + 14f), 2.5f), MurekkepKirmizi);

                if (sec)
                {
                    var dm = new Rect(k.xMax - 92f, k.y + 14f, 82f, 28f);
                    Cerceve(dm, MurekkepKirmizi, 4f, 1.8f);
                    Yaz(dm, "TEŞHİS", 15, MurekkepKirmizi, TextAnchor.MiddleCenter, _mono);
                }

                // 3 enerji sade metin dizisi — BASKIN enerji kırmızı/kalın, doğrulanmış enerji yeşil!
                var parcalar = new List<string>();
                for (int j = 0; j < y.Enerjiler.Length; j++)
                {
                    var ej = y.Enerjiler[j];
                    string ad = TurOyunu.EnerjiAdi(ej);
                    bool baskin = ej == y.BaskinEnerji;
                    bool isVar = defter.IsaretGetir(ej) == DefterIsareti.Var;
                    if (!uyar)
                        parcalar.Add(baskin ? $"<b>{ad}</b>" : ad);
                    else if (baskin)
                        parcalar.Add($"<color=#942C22><b>{Buyuk(ad)}</b></color>" + (isVar ? "<color=#247040>✓</color>" : ""));
                    else if (isVar)
                        parcalar.Add($"<color=#247040><b>{ad}✓</b></color>");
                    else
                        parcalar.Add(ad);
                }
                Yaz(new Rect(k.x + 12, k.y + 54, k.width - 20, 36), string.Join("  ·  ", parcalar), 19, uyar ? MurekkepSoluk : new Color(0.45f, 0.39f, 0.32f, 0.40f), TextAnchor.MiddleLeft, _kitapFont);

                if (Tik(k)) { tur.Teshis(sec ? (YaratikId?)null : y.Id); Titret(); }
            }

            // Sağ sayfa alt şeridi: seçili teşhis özeti + kitap bağlantısı
            float ay = sagSayfa.yMax - 68f;
            Kutu(new Rect(sagSayfa.x, ay - 10f, sagSayfa.width, 1.5f), MurekkepCizgi);
            if (defter.SeciliTeshis.HasValue)
            {
                int secIdx = (int)defter.SeciliTeshis.Value;
                var secY = StillhouseKatalog.Getir(defter.SeciliTeshis.Value);
                Yaz(new Rect(sagSayfa.x, ay, sagSayfa.width - 210, 30), $"SEÇİLİ TEŞHİS: {Buyuk(secY.Ad)}", 22, MurekkepKirmizi, TextAnchor.MiddleLeft, _baslik);
                Yaz(new Rect(sagSayfa.x, ay + 30, sagSayfa.width - 210, 28), "Turu Kapı'da bitirince rapora işlenir.", 18, MurekkepSoluk, TextAnchor.MiddleLeft, _govde);
                var kb = new Rect(sagSayfa.xMax - 196, ay + 6, 196, 46);
                Cerceve(kb, Murekkep, 6f, 1.8f);
                Yaz(kb, "KİTAPTA GÖR  ›", 19, Murekkep, TextAnchor.MiddleCenter, _mono);
                if (Tik(kb))
                {
                    _kitapSayfa = Mathf.Clamp(secIdx, 0, Mathf.Max(0, _kitap.Count - 1));
                    _defterKitapKaydir = 0f;
                    _defterSekme = 1;
                }
            }
            else
            {
                Yaz(new Rect(sagSayfa.x, ay + 6, sagSayfa.width, 50), "Sol sayfadan bulduğun kanıtları işaretle — uymayan türler elenir, kalanlardan teşhisini seç.", 20, MurekkepSoluk, TextAnchor.MiddleLeft, _govde, true);
            }
        }

        bool AyraSekme(Rect r, string s, bool sec)
        {
            Kutu(r, sec ? Kagit : new Color(0.14f, 0.10f, 0.07f, 0.88f), 8f);
            Cerceve(r, sec ? Murekkep : PirincSoluk, 8f, 1.5f);
            Yaz(r, s, 21, sec ? Murekkep : Kagit, TextAnchor.MiddleCenter, _baslik);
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
            y += 38;
            SesKaydiriciCiz(new Rect(r.x + 40, y, r.width - 80, 64f), "menu_ses");
            y += 108;
            bool kurulum = tur.Ayar != null && tur.Ayar.KuleKurulum;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 76), kurulum ? "KULE KURULUMUNDAN ÇIK" : "İŞİ BIRAK (ÖDEME YOK)"))
                Onayla(kurulum ? "Kurulumdan çıkılsın mı?" : "İş bırakılsın mı?",
                    kurulum ? "Kule bağlantısı kaydedilmeden ofise dönülür." : "Bu iş için rapor yazılmaz, ödeme alınmaz. İşi bitirip rapor yazmak için Kapı'ya dönmelisin.",
                    kurulum ? "ÇIK" : "BIRAK", TuruBirak);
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
            sb.Append($"Görev      : #{r.IsNo:00}\nAdres      : {r.Adres}\nTarih      : {r.Tarih}\n\n");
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
