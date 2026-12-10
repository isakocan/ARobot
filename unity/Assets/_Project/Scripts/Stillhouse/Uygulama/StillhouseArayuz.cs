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
            if (!dokunusVar && ts == null && fare != null)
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
        Texture2D _vinyet, _gradyan;
        readonly GUIStyle _stil = new GUIStyle();
        readonly GUIContent _icerik = new GUIContent();
        string _toast = "";
        float _toastZaman = -10f;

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
                case Katman.Adres: AdresKatmani(); break;
            }

            if (Time.unscaledTime < _toastZaman && _toast != "")
            {
                float en = Mathf.Min(900f, W - 200f);
                var r = new Rect((W - en) * 0.5f, H - 220f, en, 76f);
                Kutu(r, new Color(0.06f, 0.07f, 0.08f, 0.92f), 38f);
                Cerceve(r, PirincSoluk, 38f, 2f);
                Yaz(r, _toast, 28, Metin, TextAnchor.MiddleCenter, _govde);
            }
        }

        void ArkaPlan(bool poster)
        {
            Kutu(new Rect(0, 0, W, H), new Color32(11, 13, 16, 255));
            if (poster && varliklar.poster != null)
            {
                float pb = H * 0.92f;
                float pe = pb * varliklar.poster.width / Mathf.Max(1, varliklar.poster.height);
                GUI.DrawTexture(new Rect(W - pe - 40f, (H - pb) * 0.5f, pe, pb), varliklar.poster, ScaleMode.ScaleToFit, true, 0f, new Color(1, 1, 1, 0.22f), 0f, 0f);
            }
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.85f), 0f, 0f);
            // ince pirinç çizgiler
            Kutu(new Rect(0, 0, W, 4), Pirinc);
            Kutu(new Rect(0, H - 4, W, 4), PirincSoluk);
        }

        // ------------------------------------------------------------ bağlantı ekranı
        void BaglantiEkrani()
        {
            ArkaPlan(true);
            float x = _solBosluk + 60f;
            Yaz(new Rect(x, 70, 1100, 130), "STILLHOUSE", 124, Metin, TextAnchor.UpperLeft, _baslik);
            Yaz(new Rect(x + 6, 196, 1100, 40), "SAHA OPERASYONLARI  ·  TESPİT VE MUHAFAZA", 26, Pirinc, TextAnchor.UpperLeft, _mono);

            // Robot kartı
            var kart = new Rect(x, 260, 860, 470);
            Kutu(kart, Celik, 22f);
            bool bagli = RobotBagli;
            bool goruntu = RobotGoruntu;
            bool wifiYok = Application.isMobilePlatform && Application.internetReachability != NetworkReachability.ReachableViaLocalAreaNetwork;
            var st = _panel.Status;
            bool kurulumModu = bagli && st != null && st.mod == "kurulum";
            Cerceve(kart, kurulumModu ? Kehribar : wifiYok ? Bakir : CelikCizgi, 22f, (kurulumModu || wifiYok) ? 3f : 2f);
            Baslik(new Rect(kart.x + 36, kart.y + 28, 760, 34),
                kurulumModu ? "SAHA ROBOTU  ·  KURULUM AĞI ALGILANDI" : wifiYok ? "SAHA ROBOTU  ·  WI-FI BAĞLI DEĞİL" : "SAHA ROBOTU");

            Color nokta = wifiYok ? Bakir : kurulumModu ? Kehribar : bagli ? (goruntu ? Yesil : Kehribar) : (link != null && link.Searching ? Kehribar : Bakir);
            float nabiz = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f);
            Daire(new Vector2(kart.x + 52, kart.y + 104), 13f, new Color(nokta.r, nokta.g, nokta.b, bagli ? 1f : nabiz));
            string durum = wifiYok
                ? "Telefon Wi-Fi'a bağlı değil"
                : kurulumModu
                    ? $"Kurulum ağı açık ({(string.IsNullOrEmpty(st.kurulum_agi) ? "Robot-XXXX" : st.kurulum_agi)})"
                    : bagli
                        ? (goruntu ? "Robot bağlı, kamera hazır" : "Robot bağlı, kamera açılıyor")
                        : (_agGecisHedef != "" ? $"'{_agGecisHedef}' ağında aranıyor" : (link != null && link.Searching ? "Robot aranıyor" : "Robot bulunamadı"));
            Yaz(new Rect(kart.x + 82, kart.y + 78, 740, 54), durum, 40, Metin, TextAnchor.MiddleLeft, _baslik);

            string agBilgi = st != null && !string.IsNullOrEmpty(st.ag) ? $"Wi-Fi: {st.ag}   ·   " : "";
            string ayrinti = wifiYok
                ? "Önce telefonunu robotla aynı Wi-Fi ağına (ya da robotun açtığı Robot-XXXX ağına) bağla, dönünce otomatik bulunur."
                : kurulumModu
                    ? "Robot kendi Wi-Fi ağında. Aşağıdan oynamak istediğin Wi-Fi ağını seçip şifresini gir."
                    : bagli
                        ? $"{agBilgi}gecikme {link.RoundTripMs:0} ms   ·   kayıp %{link.Loss * 100f:0}"
                        : _agGecisHedef != ""
                            ? $"Robot '{_agGecisHedef}' ağına geçiyor. Telefonunu da aynı Wi-Fi ağına bağla, dönünce otomatik bağlanır."
                            : "Robot kayıtlı Wi-Fi görünce kendisi bağlanır. Bulamazsa 20 sn sonra Robot-XXXX ağını açar: WI-FI AYARLARI'ndan o ağa bağlanıp dön.";
            Yaz(new Rect(kart.x + 82, kart.y + 134, 740, 84), ayrinti, 24, (kurulumModu || wifiYok) ? Kehribar : Soluk, TextAnchor.UpperLeft, _govde, true);
            if (_robotKapatildi != "") Yaz(new Rect(kart.x + 82, kart.y + 220, 740, 36), _robotKapatildi, 23, Kehribar, TextAnchor.UpperLeft, _govde, true);
            else if (bagli && !kurulumModu && _aruco != null)
            {
                int kuleSay = Mathf.Max(0, _aruco.HaritaSayisi - 1);
                string arMetin = _aruco.GorenBilinen > 0
                    ? $"ArUco: {_aruco.SonGorulenOzet}   ·   Harita: Kapı + {kuleSay} kule"
                    : _aruco.KonumKilitli
                        ? $"ArUco konum kilitli   ·   Harita: Kapı + {kuleSay} kule"
                        : "ArUco: Kapı (ID 0) bekleniyor — robotu ID 0 kâğıdına göster";
                Yaz(new Rect(kart.x + 82, kart.y + 220, 740, 34), arMetin, 21, _aruco.GorenBilinen > 0 ? Yesil : Kehribar, TextAnchor.UpperLeft, _mono);
            }
            else if (!bagli && !wifiYok && link != null && !string.IsNullOrEmpty(link.SearchText))
                Yaz(new Rect(kart.x + 82, kart.y + 220, 740, 34), "Durum: " + Buyut(link.SearchText), 21, Pirinc, TextAnchor.UpperLeft, _mono);

            if (wifiYok)
            {
                if (Tus(new Rect(kart.x + 36, kart.y + 266, 788, 84), "WI-FI AYARLARINI AÇ", true, true, 34))
                    WifiAyarlariniAc();
            }
            else if (kurulumModu)
            {
                if (Tus(new Rect(kart.x + 36, kart.y + 266, 788, 84), "WI-FI AĞI SEÇ VE BAĞLA", true, true, 34))
                {
                    _katman = Katman.Wifi;
                    WifiYenile();
                }
            }
            else if (Tus(new Rect(kart.x + 36, kart.y + 266, 788, 84), bagli ? "ROBOTLA OYNA" : "ROBOT BEKLENİYOR", true, bagli, 36))
                RobotlaOyna();

            float bx = kart.x + 36, be = 250f, gap = 19f;
            if (Tus(new Rect(bx, kart.y + 368, be, 56), "YENİDEN ARA", false, !wifiYok, 23)) { link?.FindRobot(); _robotKapatildi = ""; }
            if (Tus(new Rect(bx + (be + gap), kart.y + 368, be, 56), "TELEFON WI-FI", false, true, 23)) WifiAyarlariniAc();
            if (Tus(new Rect(bx + 2 * (be + gap), kart.y + 368, be, 56), "ROBOT WI-FI", false, bagli, 23)) { _katman = Katman.Wifi; WifiYenile(); }

            // Robotsuz kart
            var k2 = new Rect(x, 756, 860, 190);
            Kutu(k2, Celik, 22f);
            Cerceve(k2, CelikCizgi, 22f, 2f);
            Baslik(new Rect(k2.x + 36, k2.y + 24, 600, 34), "ROBOTSUZ TEST (KAYIT)");
            Yaz(new Rect(k2.x + 36, k2.y + 62, 510, 104), _kayitVar ? "Kayıtlı saha turunda arayüzü ve oyunu dene. Çubukla kayıt boyunca ileri ve geri gidersin." : "Robotsuz test için kayıt telefonda bulunamadı (oda_15fps).", 24, Soluk, TextAnchor.UpperLeft, _govde, true);
            if (Tus(new Rect(k2.x + 566, k2.y + 58, 258, 96), "ROBOTSUZ\nOYNA", false, _kayitVar, 28)) RobotsuzOyna();

            if (bagli && Tus(new Rect(W - _sagBosluk - 300, H - 110, 260, 60), "ROBOTU KAPAT", false, true, 24))
                Onayla("Robot kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için robotun güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
        }

        static string Buyut(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        void Onayla(string baslik, string metin, string tus, Action eylem)
        {
            _onayBaslik = baslik; _onayMetin = metin; _onayTus = tus; _onayEylem = eylem;
            _katman = Katman.Onay;
        }

        // ------------------------------------------------------------ katman ortak
        Rect KatmanKutusu(float en, float boy, string baslik)
        {
            Kutu(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.62f));
            var r = new Rect((W - en) * 0.5f, (H - boy) * 0.5f, en, boy);
            Kutu(r, Celik, 24f);
            Cerceve(r, PirincSoluk, 24f, 2f);
            Kutu(new Rect(r.x + 36, r.y + 84, r.width - 72, 2), CelikCizgi);
            Yaz(new Rect(r.x + 36, r.y + 22, r.width - 200, 56), baslik, 40, Metin, TextAnchor.MiddleLeft, _baslik);
            if (Tus(new Rect(r.xMax - 130, r.y + 24, 100, 50), "KAPAT", false, true, 22)) { _katman = Katman.Yok; _alanId = ""; }
            return r;
        }

        void OnayKatmani()
        {
            var r = KatmanKutusu(900, 420, _onayBaslik);
            Yaz(new Rect(r.x + 36, r.y + 110, r.width - 72, 170), _onayMetin, 30, Metin, TextAnchor.UpperLeft, _govde, true);
            if (Tus(new Rect(r.x + 36, r.yMax - 110, 380, 76), "VAZGEÇ")) _katman = Katman.Yok;
            if (Tus(new Rect(r.xMax - 416, r.yMax - 110, 380, 76), _onayTus, true)) { _katman = Katman.Yok; _onayEylem?.Invoke(); }
        }

        void AdresKatmani()
        {
            var r = KatmanKutusu(900, 400, "Robot adresi");
            Yaz(new Rect(r.x + 36, r.y + 104, r.width - 72, 40), "Robotun ekranında ya da panelinde yazan IP adresi:", 26, Soluk, TextAnchor.UpperLeft, _govde);
            Alan(new Rect(r.x + 36, r.y + 150, r.width - 72, 80), "adres", "örn. 192.168.1.42", false, TouchScreenKeyboardType.URL);
            if (Tus(new Rect(r.xMax - 416, r.yMax - 110, 380, 76), "BAĞLAN", true, AlanDegeri("adres").Trim().Length > 6))
            {
                link?.UseRobot(AlanDegeri("adres").Trim());
                _katman = Katman.Yok;
                _alanId = "";
            }
        }

        string _secilenAg = "";

        void WifiKatmani()
        {
            var st = _panel.Status;
            bool kurulumModu = st != null && st.mod == "kurulum";
            var r = KatmanKutusu(1440, 940, kurulumModu ? "Robot Kurulum Ağı  ·  Wi-Fi Seç" : "Robotun Wi-Fi Ağı ve Güç");
            float y = r.y + 102;
            string modMetin = st == null
                ? (_panel.Error != "" ? _panel.Error : "Robot paneli okunuyor…")
                : kurulumModu
                    ? $"Kurulum modu açık: <b>{st.kurulum_agi}</b>   ·   {st.ip}   ·   Aşağıdan oynamak istediğin Wi-Fi ağını seç."
                    : st.mod == "baglaniyor"
                        ? $"<b>{st.son_deneme}</b> ağına bağlanıyor…"
                        : $"Bağlı ağ: <b>{(string.IsNullOrEmpty(st.ag) ? "yok" : st.ag)}</b>   ·   İnternet: {(st.internet == "var" ? "var" : st.internet == "portal" ? "giriş bekliyor" : "yok")}   ·   {st.ip}{(st.frekans > 0 ? (st.frekans > 4000 ? "   ·   5 GHz" : "   ·   2,4 GHz") : "")}";
            Yaz(new Rect(r.x + 36, y, r.width - 72, 44), modMetin, 26, kurulumModu ? Kehribar : Metin, TextAnchor.MiddleLeft, _govde);
            y += 46;
            string altNot = !string.IsNullOrEmpty(st?.son_hata)
                ? "Son hata: " + st.son_hata
                : "Kayıtlı ağlar ve eduroam girişi asla silinmez. Yeni ağa geçince telefonu da aynı ağa bağla, uygulama robotu otomatik bulur.";
            Yaz(new Rect(r.x + 36, y, r.width - 72, 38), altNot, 22, !string.IsNullOrEmpty(st?.son_hata) ? Bakir : Soluk, TextAnchor.MiddleLeft, _govde);
            y += 46;

            // Üst eylem şeridi: Tara, Telefon Wi-Fi, Bant, Kurulum Ağı, Yeniden Başlat
            if (Tus(new Rect(r.x + 36, y, 220, 54), _panel.Scanning ? "TARANIYOR…" : "AĞLARI TARA", false, !_panel.Scanning && RobotBagli, 22))
                StartCoroutine(_panel.Scan(link.Host));
            if (Tus(new Rect(r.x + 268, y, 230, 54), "TELEFON WI-FI", false, true, 22))
                WifiAyarlariniAc();

            // Wi-Fi bandı (Otomatik / 2.4 / 5 GHz)
            string[] bantKod = { "", "bg", "a" };
            string[] bantAd = { "OTO", "2.4 GHz", "5 GHz" };
            float bantX = r.x + 520;
            for (int i = 0; i < 3; i++)
            {
                string bk = bantKod[i], ba = bantAd[i];
                bool secBant = st != null && (st.bant ?? "") == bk;
                if (Tus(new Rect(bantX + i * 116, y, 108, 54), ba, secBant, RobotBagli && !kurulumModu, 20))
                {
                    Onayla("Wi-Fi bandı değişsin mi?", $"Robot {ba} bandına geçer, bağlantı 15–30 sn kopup kendiliğinden gelir.", "DEĞİŞTİR", () =>
                        StartCoroutine(_panel.Post(link.Host, "/api/bant", ARaki.Net.RobotPanelClient.Json("bant", bk), (ok, hata) =>
                            _panelMesaj = ok ? $"Bant {ba} olarak ayarlanıyor, robot yeniden bağlanacak." : hata)));
                }
            }

            if (Tus(new Rect(r.xMax - 460, y, 210, 54), "KURULUM AĞI", false, RobotBagli && !kurulumModu, 20))
                Onayla("Kurulum ağı açılsın mı?", "Robot mevcut ağdan çıkıp kendi Wi-Fi ağını (Robot-XXXX) açar.", "AÇ", KurulumModunaAl);
            if (Tus(new Rect(r.xMax - 238, y, 202, 54), "YENİDEN BAŞLAT", false, RobotBagli, 19))
                Onayla("Robot yeniden başlasın mı?", "Robot yeniden başlar (~1 dk), açılınca otomatik bağlanır.", "BAŞLAT", RobotuYenidenBaslat);

            y += 68;
            if (_panelMesaj != "")
            {
                Kutu(new Rect(r.x + 36, y, r.width - 72, 50), new Color(0.95f, 0.71f, 0.27f, 0.14f), 10f);
                Yaz(new Rect(r.x + 52, y, r.width - 104, 50), _panelMesaj, 23, Kehribar, TextAnchor.MiddleLeft, _govde);
                y += 60;
            }

            var aglar = st?.aglar;
            float listeEn = 680f;
            if (aglar != null && aglar.Length > 0)
            {
                int n = Mathf.Min(aglar.Length, 9);
                for (int i = 0; i < n; i++)
                {
                    var a = aglar[i];
                    var sr = new Rect(r.x + 36, y + i * 62, listeEn, 54);
                    bool sec = _secilenAg == a.ssid;
                    bool bagliAg = st.ag == a.ssid && !kurulumModu;
                    Kutu(sr, sec ? CelikCizgi : CelikAcik, 12f);
                    if (bagliAg) Kutu(new Rect(sr.x, sr.y + 8, 5, sr.height - 16), Yesil, 2f);
                    else if (sec) Cerceve(sr, Kehribar, 12f, 2f);
                    Yaz(new Rect(sr.x + 20, sr.y, 350, sr.height), a.ssid, 26, Metin, TextAnchor.MiddleLeft, _govde);
                    string etiket = bagliAg ? "BAĞLI" : a.kurumsal ? (a.kayitli ? "KAYITLI · KURUMSAL" : "KURUMSAL") : a.kayitli ? "KAYITLI" :
                        (string.IsNullOrEmpty(a.guvenlik) || a.guvenlik == "--" ? "AÇIK" : "ŞİFRELİ");
                    Yaz(new Rect(sr.x + 350, sr.y, 210, sr.height), etiket, 17, bagliAg ? Yesil : a.kayitli ? Pirinc : Soluk, TextAnchor.MiddleRight, _mono);
                    Yaz(new Rect(sr.xMax - 110, sr.y, 44, sr.height), $"%{a.sinyal}", 17, Soluk, TextAnchor.MiddleRight, _mono);
                    SinyalCubugu(new Rect(sr.xMax - 58, sr.y + 14, 42, 26), a.sinyal / 100f);
                    if (Tik(sr)) { _secilenAg = a.ssid; _alanlar["sifre"] = ""; _sifreGoster = false; }
                }
            }
            else if (st != null)
            {
                Yaz(new Rect(r.x + 36, y + 40, listeEn, 60), "Yakındaki ağ listesi boş. Yukarıdan AĞLARI TARA tuşuna bas.", 24, Soluk, TextAnchor.MiddleLeft, _govde);
            }

            // Seçili ağa bağlanma paneli
            if (_secilenAg != "" && aglar != null)
            {
                var a = Array.Find(aglar, g => g.ssid == _secilenAg);
                if (a != null)
                {
                    var sag = new Rect(r.x + 36 + listeEn + 28, y, r.width - listeEn - 100, 440);
                    Kutu(sag, CelikAcik, 16f);
                    Cerceve(sag, PirincSoluk, 16f, 2f);
                    Yaz(new Rect(sag.x + 24, sag.y + 18, sag.width - 48, 44), a.ssid, 34, Metin, TextAnchor.MiddleLeft, _baslik);
                    bool sifreGerek = !a.kayitli && !string.IsNullOrEmpty(a.guvenlik) && a.guvenlik != "--";
                    if (a.kurumsal && !a.kayitli)
                    {
                        Yaz(new Rect(sag.x + 24, sag.y + 78, sag.width - 48, 160), "Bu kurumsal ağ henüz kayıtlı değil. Kayıtlı eduroam girişin korunur, yeni kurumsal ağ eklemek için robot paneli gerekir.", 24, Soluk, TextAnchor.UpperLeft, _govde, true);
                    }
                    else
                    {
                        if (sifreGerek)
                        {
                            Alan(new Rect(sag.x + 24, sag.y + 82, sag.width - 178, 72), "sifre", "Wi-Fi şifresi", !_sifreGoster);
                            if (Tus(new Rect(sag.xMax - 144, sag.y + 82, 120, 72), _sifreGoster ? "GİZLE" : "GÖSTER", false, true, 20))
                                _sifreGoster = !_sifreGoster;
                            Yaz(new Rect(sag.x + 24, sag.y + 166, sag.width - 48, 70), "Robot bu ağa geçince kurulum ağı kapanır. Telefonu da aynı ağa bağla.", 22, Soluk, TextAnchor.UpperLeft, _govde, true);
                        }
                        else
                        {
                            Yaz(new Rect(sag.x + 24, sag.y + 82, sag.width - 48, 110),
                                a.kayitli ? "Robot bu ağı zaten tanıyor, şifre gerekmez. Bağlan deyince robot bu ağa geçer." : "Açık ağ, şifre gerekmez.",
                                24, Soluk, TextAnchor.UpperLeft, _govde, true);
                        }
                        bool hazir = !sifreGerek || AlanDegeri("sifre").Length >= 8;
                        bool zatenBagli = !kurulumModu && st.ag == a.ssid;
                        if (Tus(new Rect(sag.x + 24, sag.yMax - 102, sag.width - 48, 78), zatenBagli ? "ZATEN BU AĞDA" : "BU AĞA BAĞLAN", true, hazir && !zatenBagli, 30))
                        {
                            string hedefSsid = a.ssid;
                            string json = sifreGerek ? RobotPanelClientJson(hedefSsid, AlanDegeri("sifre")) : RobotPanelClientJson(hedefSsid, "");
                            _panelMesaj = $"Robot '{hedefSsid}' ağına geçiyor…";
                            _agGecisHedef = hedefSsid;
                            StartCoroutine(_panel.Post(link.Host, "/api/baglan", json, (ok, hata) =>
                            {
                                if (ok)
                                {
                                    _panelMesaj = $"Robot '{hedefSsid}' ağına geçiyor. Şimdi TELEFON WI-FI'dan telefonunu da '{hedefSsid}' ağına bağla, ben otomatik bağlanacağım.";
                                    _agGecisAraZaman = Time.unscaledTime + 6f;
                                    _katman = Katman.Yok;
                                    Toast($"Robot '{hedefSsid}' ağına geçiyor. Telefonu da aynı ağa bağla.");
                                }
                                else
                                {
                                    _panelMesaj = hata;
                                    _agGecisHedef = "";
                                }
                            }));
                            _alanId = "";
                        }
                    }
                }
            }
            else
            {
                var sag = new Rect(r.x + 36 + listeEn + 28, y, r.width - listeEn - 100, 220);
                Kutu(sag, new Color(1, 1, 1, 0.03f), 16f);
                Yaz(new Rect(sag.x + 24, sag.y + 24, sag.width - 48, 170),
                    "Soldan bağlanmak istediğin Wi-Fi ağını seç.\n\n• Kayıtlı ağlar şifresiz geçer.\n• Bağlanamazsa robot kendi ağına döner.",
                    24, Soluk, TextAnchor.UpperLeft, _govde, true);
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

        // ------------------------------------------------------------ ofis
        static readonly (Sekme s, string ad)[] Sekmeler =
        {
            (Sekme.Isler, "İŞLER"), (Sekme.Posta, "POSTA"), (Sekme.Kitap, "SAHA KİTABI"), (Sekme.Raporlar, "RAPORLAR"),
            (Sekme.Tedarik, "TEDARİK"), (Sekme.Robot, "ROBOT STANDI"), (Sekme.Belge, "ÇALIŞAN BELGESİ"),
        };

        void OfisEkrani()
        {
            ArkaPlan(false);
            var v = Ilerleme.V;
            float x0 = _solBosluk + 20f;
            // üst şerit
            Yaz(new Rect(x0 + 10, 26, 500, 60), "STILLHOUSE", 52, Metin, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(x0 + 300, 34, 600, 50), "SAHA OFİSİ  ·  41 HOLLIS LANE", 22, Pirinc, TextAnchor.MiddleLeft, _mono);
            float sx = W - _sagBosluk - 20f;
            Yaz(new Rect(sx - 300, 22, 300, 40), $"{v.Para} $", 40, Kehribar, TextAnchor.MiddleRight, _mono);
            Yaz(new Rect(sx - 300, 62, 300, 28), "BAKİYE", 18, Soluk, TextAnchor.MiddleRight, _mono);
            Yaz(new Rect(sx - 620, 22, 280, 40), $"SEVİYE {Ilerleme.Seviye}", 34, Metin, TextAnchor.MiddleRight, _baslik);
            var tb = new Rect(sx - 620, 68, 280, 10);
            Kutu(tb, CelikAcik, 5f);
            Kutu(new Rect(tb.x, tb.y, tb.width * Ilerleme.SeviyeIlerleme, tb.height), Pirinc, 5f);

            // sol sekmeler
            float sy = 130f;
            foreach (var (s, ad) in Sekmeler)
            {
                var r = new Rect(x0, sy, 300, 80);
                bool sec = _sekme == s;
                if (sec) { Kutu(r, CelikAcik, 14f); Kutu(new Rect(r.x, r.y + 16, 6, r.height - 32), Kehribar, 3f); }
                Yaz(new Rect(r.x + 30, r.y, r.width - 40, r.height), ad, 30, sec ? Metin : Soluk, TextAnchor.MiddleLeft, _baslik);
                if (s == Sekme.Posta)
                {
                    int ok = Epostalar.Okunmamis();
                    if (ok > 0) { Daire(new Vector2(r.xMax - 40, r.center.y), 18f, Bakir); Yaz(new Rect(r.xMax - 58, r.y, 36, r.height), ok.ToString(), 22, Metin, TextAnchor.MiddleCenter, _mono); }
                }
                if (Tik(r) && _sekme != s) { _sekme = s; ses?.DefterAcildi(); }
                sy += 86f;
            }
            // robot hapı
            var hap = new Rect(x0, H - 130, 300, 92);
            Kutu(hap, Celik, 16f);
            Cerceve(hap, CelikCizgi, 16f, 2f);
            Color hn = _robotlu ? (RobotBagli ? Yesil : Bakir) : Soluk;
            Daire(new Vector2(hap.x + 30, hap.y + 34), 9f, hn);
            Yaz(new Rect(hap.x + 52, hap.y + 12, 240, 44), _robotlu ? (RobotBagli ? "Robot bağlı" : "Robot koptu") : "Robotsuz oyun", 26, Metin, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(hap.x + 52, hap.y + 50, 240, 30), "bağlantıyı değiştir", 20, Soluk, TextAnchor.MiddleLeft, _govde);
            if (Tik(hap)) { _ekran = Ekran.Baglanti; SahneGizle(true); }

            var icerik = new Rect(x0 + 330, 130, W - x0 - 330 - _sagBosluk - 20, H - 170);
            Kutu(icerik, Celik, 24f);
            Cerceve(icerik, CelikCizgi, 24f, 2f);
            var ic = new Rect(icerik.x + 44, icerik.y + 36, icerik.width - 88, icerik.height - 72);
            switch (_sekme)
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
            // robot bağlantı bilgisi
            var b = new Rect(r.x, r.y + 470, r.width, 200);
            Kutu(b, CelikAcik, 18f);
            Baslik(new Rect(b.x + 30, b.y + 24, 600, 30), "SAHA ROBOTU", 22);
            string d = _robotlu ? (RobotBagli ? $"Bağlı  ·  {link.Host}  ·  gecikme {link.RoundTripMs:0} ms" : "Robotla bağlantı yok") : "Robotsuz oyun (kayıt)";
            Yaz(new Rect(b.x + 30, b.y + 64, b.width - 60, 44), d, 30, Metin, TextAnchor.MiddleLeft, _govde);
            if (Tus(new Rect(b.x + 30, b.yMax - 82, 260, 60), "ROBOT WI-FI", false, RobotBagli, 23)) { _katman = Katman.Wifi; WifiYenile(); }
            if (Tus(new Rect(b.x + 308, b.yMax - 82, 310, 60), $"ODAYI SIFIRLA ({Mathf.Max(0, (_aruco?.HaritaSayisi ?? 1) - 1)} KULE)", false, true, 21))
                Onayla("Oda ArUco haritası sıfırlansın mı?", "Kayıtlı kule konumları silinir. Yeni odada Kapı (ID 0) ve kuleler yeniden taranır.", "SIFIRLA", () => { _aruco?.HaritayiSifirla(); Toast("Oda ArUco haritası sıfırlandı."); });
            if (Tus(new Rect(b.x + 636, b.yMax - 82, 260, 60), "ROBOTU KAPAT", false, RobotBagli, 23))
                Onayla("Robot kapatılsın mı?", "Robot güvenli biçimde kapanır. Yeniden açmak için robotun güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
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
            Yaz(new Rect(k.x + 40, k.y, k.width - 80, 90), "STILLHOUSE  ·  ÇALIŞAN BELGESİ", 32, Kagit, TextAnchor.MiddleLeft, _baslik);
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
            // canlı ArUco durum rozeti (gerçek robot modunda)
            if (_robotlu && _aruco != null)
            {
                float ay = y + 88f;
                bool goren = _aruco.GorenBilinen > 0;
                bool kilit = _aruco.KonumKilitli;
                string arYazi = goren
                    ? $"ARUCO: {_aruco.SonGorulenOzet}"
                    : kilit
                        ? $"ARUCO KİLİTLİ · {Mathf.Max(0, _aruco.HaritaSayisi - 1)} KULE"
                        : "ARUCO: KAPI (ID 0) BEKLENİYOR";
                var arRect = new Rect(x - 8, ay, 420, 34);
                Kutu(arRect, new Color(0, 0, 0, 0.45f), 10f);
                Daire(new Vector2(arRect.x + 18, arRect.center.y), 5f, goren ? Yesil : Kehribar);
                Yaz(new Rect(arRect.x + 32, arRect.y, arRect.width - 40, arRect.height), arYazi, 18, goren ? Yesil : (kilit ? Soluk : Kehribar), TextAnchor.MiddleLeft, _mono);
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

            // --- joystick ve vites
            JoystickCiz();
            var vr = new Rect(x + 30, H - 420, 300, 66);
            Kutu(vr, new Color(0, 0, 0, 0.45f), 33f);
            Cerceve(vr, PirincSoluk, 33f, 2f);
            string vites = rb.AktifVites switch { Vites.Yavas => "YAVAŞ", Vites.Hizli => "HIZLI", Vites.Duruyor => "DUR", _ => "NORMAL" };
            Yaz(vr, "VİTES: " + vites, 28, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(vr)) { tur.VitesDegistir(); Titret(); }

            // --- sağ alt: ALETLER ve FAR
            AletlerCiz();
            var far = new Vector2(sx - 400, H - 110);
            bool farBasili = Basili(new Rect(far.x - 64, far.y - 64, 128, 128));
            Daire(far, 64f, rb.FarAcik ? new Color(1f, 0.85f, 0.5f, 0.85f) : new Color(0, 0, 0, farBasili ? 0.6f : 0.45f));
            Halka(far, 64f, rb.FarAcik ? Kehribar : PirincSoluk, 2f);
            Yaz(new Rect(far.x - 64, far.y - 64, 128, 128), "FAR", 30, rb.FarAcik ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(new Rect(far.x - 64, far.y - 64, 128, 128))) tur.FarDegistir();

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

        void JoystickCiz()
        {
            var bolge = new Rect(0, H * 0.4f, W * 0.42f, H * 0.6f);
            var p = Sahibi("joy");
            if (p == null)
            {
                var vr = new Rect(_solBosluk + 38, H - 420, 300, 66);
                foreach (var q in _isaretciler.Values)
                    if (q.Yeni && q.Sahip == null && bolge.Contains(q.Bas) && !vr.Contains(q.Bas) && _girdi) { q.Sahip = "joy"; p = q; _joyMerkez = q.Bas; break; }
            }
            const float R = 130f;
            var varsayilan = new Vector2(_solBosluk + 200, H - 200);
            if (p != null && !p.Bitti)
            {
                var d = p.Simdi - _joyMerkez;
                if (d.magnitude > R) { _joyMerkez += d.normalized * (d.magnitude - R) * 0.6f; d = p.Simdi - _joyMerkez; }
                _joy = Vector2.ClampMagnitude(d / R, 1f);
                _joy.y = -_joy.y;
            }
            else { _joy = Vector2.zero; _joyMerkez = varsayilan; }
            tur.Sur(_katman == Katman.Yok ? _joy : Vector2.zero);
            Daire(_joyMerkez, R, new Color(0, 0, 0, 0.28f));
            Halka(_joyMerkez, R, new Color(1, 1, 1, 0.35f), 2f);
            var tp = _joyMerkez + new Vector2(_joy.x, -_joy.y) * R;
            Daire(tp, 52f, new Color(1, 1, 1, p != null ? 0.55f : 0.3f));
            Halka(tp, 52f, PirincSoluk, 2f);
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
            var r = KatmanKutusu(1000, 760, "Menü");
            float y = r.y + 116;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 84), "DEVAM ET", true, true, 34)) _katman = Katman.Yok;
            y += 116;
            Baslik(new Rect(r.x + 40, y, 600, 30), "EKRANDA ROBOTUN ÖNÜ", 22);
            y += 40;
            float be = (r.width - 80 - 40) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var b = new Rect(r.x + 40 + i * (be + 20), y, be, 76);
                bool sec = _robotOnu != null && _robotOnu.Mod == i;
                Kutu(b, sec ? Kehribar : CelikAcik, 14f);
                Yaz(b, OnSecenekleri[i].ad, 28, sec ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
                if (Tik(b)) { Ilerleme.V.RobotOnu = i; Ilerleme.Kaydet(); _robotOnu?.ModAyarla(i); }
            }
            y += 120;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 76), "İŞİ BURADA BİTİR VE RAPOR YAZ"))
                Onayla("İş bitirilsin mi?", "Robot Kapı'ya dönmeden iş biter. Defterdeki teşhisin rapora yazılır.", "BİTİR", TuruBitir);
            y += 92;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, 76), "İŞİ BIRAK (ÖDEME YOK)"))
                Onayla("İş bırakılsın mı?", "Bu iş için rapor yazılmaz, ödeme alınmaz.", "BIRAK", TuruBirak);
            y += 92;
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
            sb.Append("STILLHOUSE  ·  SAHA RAPORU\n\n");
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
            ArkaPlan(false);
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
                if (Tus(new Rect(k.xMax - 480, k.yMax - 110, 420, 80), "OFİSE DÖN", true)) { OfiseGec(); _sekme = Sekme.Isler; }
            }
            else if (Tik(new Rect(0, 0, W, H))) _raporBaslangic -= 999f;
        }

        // ------------------------------------------------------------ son
        void SonEkrani()
        {
            ArkaPlan(true);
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
            if (Tus(new Rect(k.xMax - 500, k.yMax - 130, 440, 90), "OFİSE DÖN", true)) { _ekran = Ekran.Ofis; _sekme = Sekme.Isler; }
        }
    }
}
