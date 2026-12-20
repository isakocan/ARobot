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

        int _sonDokunus;   // işlenen en yeni parmak numarası (her dokunuşta büyür)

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
                        // Basıp bırakma tek kareye sığdıysa da dokunuş sayılır, aynı dokunuş iki kez sayılmaz
                        if (bitti && !basladi && (id <= _sonDokunus || t.startTime.ReadValue() < Time.realtimeSinceStartupAsDouble - 1.0)) continue;
                        var hamBas = t.startPosition.ReadValue();
                        var bas = hamBas.sqrMagnitude > 1f ? Sanal(hamBas) : pos;
                        p = new Isaretci { Id = id, Bas = bas, Yeni = true, Zaman = Time.unscaledTime };
                        _isaretciler[id] = p;
                        _sonDokunus = Mathf.Max(_sonDokunus, id);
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

        /// <summary>Dokunup aynı yerde bırakılan tuş. odak=false: yalnız dokunuş ve fareyle basılır, kumandayla gezerken durulmaz.</summary>
        bool Tik(Rect r, bool odak = true)
        {
            if (!_girdi) return false;
            if (odak && OdakKaydet(r)) return true; // kumanda: seçili tuşa A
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
            if (OdakBasili(r)) return true;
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
        Font _baslik, _govde, _mono, _kitapFont, _kitapBaslikFont, _daktiloFont, _elFont;
        Texture2D _vinyet, _gradyan, _gradyanUst, _gradyanYatay, _karinca;
        readonly GUIStyle _stil = new GUIStyle();
        readonly GUIContent _icerik = new GUIContent();
        string _toast = "";
        float _toastZaman = -10f;
        bool _ofisIpucuGizle;

        void Toast(string s) { _toast = s; _toastZaman = Time.unscaledTime + 3.5f; }

        void Hazirla()
        {
            if (_baslik != null) return;
            _dogrusal = QualitySettings.activeColorSpace == ColorSpace.Linear;
            _baslik = varliklar.baslikFont != null ? varliklar.baslikFont : GUI.skin.font;
            _govde = varliklar.govdeFont != null ? varliklar.govdeFont : GUI.skin.font;
            _mono = varliklar.monoFont != null ? varliklar.monoFont : _govde;
            _kitapFont = _govde;
            _kitapBaslikFont = _baslik;
            _daktiloFont = _mono;
            if (!Application.isMobilePlatform)
            {
                try
                {
                    var osAdlari = new HashSet<string>(Font.GetOSInstalledFontNames(), StringComparer.OrdinalIgnoreCase);
                    string[] serifler = { "Georgia", "Palatino Linotype", "Cambria", "Times New Roman" };
                    var bulunanSerif = new List<string>();
                    foreach (var s in serifler) if (osAdlari.Contains(s)) bulunanSerif.Add(s);
                    if (bulunanSerif.Count > 0)
                    {
                        var arr = bulunanSerif.ToArray();
                        _kitapFont = Font.CreateDynamicFontFromOSFont(arr, 24) ?? _govde;
                        _kitapBaslikFont = Font.CreateDynamicFontFromOSFont(arr, 44) ?? _baslik;
                    }
                    foreach (var el in new[] { "Segoe Print", "Ink Free", "Bradley Hand ITC" })
                        if (osAdlari.Contains(el)) { _elFont = Font.CreateDynamicFontFromOSFont(el, 30); break; }
                    string[] daktilolar = { "Courier New", "Consolas", "Lucida Console" };
                    var bulunanDaktilo = new List<string>();
                    foreach (var d in daktilolar) if (osAdlari.Contains(d)) bulunanDaktilo.Add(d);
                    if (bulunanDaktilo.Count > 0)
                        _daktiloFont = Font.CreateDynamicFontFromOSFont(bulunanDaktilo.ToArray(), 24) ?? _mono;
                }
                catch
                {
                    _kitapFont = _govde;
                    _kitapBaslikFont = _baslik;
                    _daktiloFont = _mono;
                }
            }
            _karinca = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            var krng = new System.Random(1979);
            var kpx = new Color[128 * 128];
            for (int i = 0; i < kpx.Length; i++)
            {
                float v = (float)krng.NextDouble();
                kpx[i] = new Color(v, v, v, v > 0.55f ? 0.85f : 0.28f);
            }
            _karinca.SetPixels(kpx);
            _karinca.Apply();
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
            for (int y = 0; y < 64; y++) _gradyan.SetPixel(0, y, new Color(1, 1, 1, 1f - y / 63f));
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

        static readonly bool _mobilOnizleme = ARaki.AR.Ayar.Ortam("MOBIL_ONIZLEME") == "1";
        static bool MobilGorunum => Application.isMobilePlatform || _mobilOnizleme;
        Vector2? _demoJoy;
        bool _demoBas;                   // davranış denemesi: yakalama tuşu basılı

        static int MobilBoy(int boy)
        {
            if (!MobilGorunum) return boy;
            // Telefonda en küçük yazı da rahat okunsun: 1080 satırlık ekranda 28 satır yaklaşık 1,8 mm eder
            if (boy <= 24) return Mathf.Max(28, Mathf.RoundToInt(boy * 1.38f));
            if (boy <= 34) return Mathf.RoundToInt(boy * 1.24f);
            if (boy <= 46) return Mathf.RoundToInt(boy * 1.10f);
            return boy;
        }

        // Kutusuna sığmayan yazı kesilmez, sığana kadar küçülür (telefondaki iri yazılar ve İngilizce metinler için).
        // Ölçüm pahalı olduğundan her yazı bir kez ölçülür
        readonly Dictionary<(string, int, int, int, int), int> _sigdir = new Dictionary<(string, int, int, int, int), int>();

        int SigdirBoy(string s, int b, Rect r, bool sar)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2 || r.width < 12f) return b;
            var anahtar = (s, b, _stil.font != null ? _stil.font.GetHashCode() : 0, Mathf.RoundToInt(r.width), sar ? Mathf.RoundToInt(r.height) : 0);
            if (_sigdir.TryGetValue(anahtar, out int v)) return v;
            if (_sigdir.Count > 3000) _sigdir.Clear();
            _icerik.text = s;
            _stil.fontSize = b;
            _stil.wordWrap = sar;
            v = b;
            if (!sar)
            {
                float en = _stil.CalcSize(_icerik).x;
                if (en > r.width + 1f) v = Mathf.Max(Mathf.FloorToInt(b * 0.55f), Mathf.FloorToInt(b * r.width / en));
            }
            else
            {
                int enAz = Mathf.FloorToInt(b * 0.62f);
                while (v > enAz && _stil.CalcHeight(_icerik, r.width) > r.height + 3f) { v -= Mathf.Max(1, v / 18); _stil.fontSize = v; }
            }
            _sigdir[anahtar] = v;
            return v;
        }

        /// <summary>Tek satır yazının ekranda kaplayacağı en.</summary>
        float YaziEni(string s, int boy, Font f = null)
        {
            _stil.font = f ?? _govde;
            _stil.fontSize = MobilBoy(boy);
            _stil.wordWrap = false;
            _stil.richText = true;
            _icerik.text = Dil.Cevir(s);
            return _stil.CalcSize(_icerik).x;
        }

        bool _dogrusal;

        void Yaz(Rect r, string s, int boy, Color c, TextAnchor hiza = TextAnchor.UpperLeft, Font f = null, bool sar = false, bool sigdir = true)
        {
            s = Dil.Cevir(s);
            int b = MobilBoy(boy);
            if (MobilGorunum && !sar && r.height > 8f)
                b = Mathf.Min(b, Mathf.Max(12, Mathf.FloorToInt(r.height * 0.80f)));
            _stil.font = f ?? _govde;
            _stil.richText = true;
            if (sigdir) b = SigdirBoy(s, b, r, sar);
            _stil.fontSize = b;
            // Proje doğrusal renk uzayında: IMGUI yazı rengini bir kez fazla koyulaştırır (kehribar turuncuya, gri siyaha kaçıyordu).
            // Ters dönüşümle yazılar da kutular gibi tam tasarlandığı renkte çıkar
            _stil.normal.textColor = _dogrusal ? c.gamma : c;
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
            _stil.fontSize = MobilBoy(boy);
            _stil.wordWrap = true;
            _stil.richText = true;
            _icerik.text = Dil.Cevir(s);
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
            bool tik = etkin && Tik(r);
            if (etkin && birincil) OdakOnceligi(r, 2); // pencere açılınca kumanda önce bunu seçer
            return tik;
        }

        void Baslik(Rect r, string s, int boy = 26)
        {
            Yaz(r, s, boy, Pirinc, TextAnchor.UpperLeft, _mono);
        }

        // ------------------------------------------------------------ ana çizim
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            OyunGirdisi.Guncelle();
            GezinmeBasla();
            Hazirla();
            _s = Screen.height / H;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(_s, _s, 1f));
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
                case Katman.EgitimSonu: EgitimSonuKatmani(); break;
            }
            if (_ekran == Ekran.Tur && (_katman == Katman.Defter || _katman == Katman.Kapi)) EgitimSeridiCiz();
            CrtGecisi();

            PadGeri();   // kumanda B: pencereyi kapatır, ofiste bir adım geri döner

            if (Time.unscaledTime < _toastZaman && _toast != "")
            {
                bool mobilToast = MobilGorunum;
                float en = Mathf.Min(mobilToast ? 1040f : 920f, W - 180f);
                float th = mobilToast ? 82f : 68f;
                var r = new Rect((W - en) * 0.5f, H - (mobilToast ? 180f : 140f), en, th);
                Kutu(r, new Color(0.06f, 0.07f, 0.08f, 0.94f), th * 0.5f);
                Cerceve(r, PirincSoluk, th * 0.5f, 1.8f);
                Yaz(r, _toast, mobilToast ? 28 : 26, Metin, TextAnchor.MiddleCenter, _govde);
            }

            GezinmeBitir(); // kumanda: seçili tuş çerçevesi en üstte
        }

        void YumusakPerde(float koyuluk = 0.55f)
        {
            Kutu(new Rect(0, 0, W, H), new Color(0.04f, 0.05f, 0.06f, koyuluk));
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.55f), 0f, 0f);
        }

        static readonly System.Globalization.CultureInfo TrKultur = new System.Globalization.CultureInfo("tr-TR");
        static string Buyuk(string s) => string.IsNullOrEmpty(s) ? "" : Dil.Ingilizce ? Dil.Cevir(s).ToUpperInvariant() : s.ToUpper(TrKultur);

        // ------------------------------------------------------------ açılış & bağlantı ekranı (sol kurumsal panel, sağda net 3B ofis)
        void BaglantiEkrani()
        {
            bool mobil = MobilGorunum;
            // Sol tarafta temiz, derin atmosferik geçiş — sağda 3B ofis masası ve eşyalar net görünür
            // İki geçiş üst üste: yazıların arkası koyu kalır, panelin sert bir kenarı olmaz
            GUI.DrawTexture(new Rect(0, 0, W * (mobil ? 0.86f : 0.76f), H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.98f), 0f, 0f);
            GUI.DrawTexture(new Rect(0, 0, W * (mobil ? 0.70f : 0.60f), H), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.96f), 0f, 0f);
            GUI.DrawTexture(new Rect(0, 0, W, H), _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0, 0, 0, 0.40f), 0f, 0f);

            float x = _solBosluk + (mobil ? 56f : 64f);
            bool bagli = RobotBagli;
            bool wifiYok = Application.isMobilePlatform && Application.internetReachability != NetworkReachability.ReachableViaLocalAreaNetwork;
            var st = _panel.Status;
            bool kurulumModu = bagli && st != null && st.mod == "kurulum";
            float gecen = Time.unscaledTime - _aramaBaslangic;
            bool bulunamadi = !bagli && !wifiYok && gecen > 6f;

            // Üst sol kurumsal başlık (poster logosu ve gereksiz adres etiketi kaldırıldı, sade ve güçlü tipografi)
            Yaz(new Rect(x, mobil ? 108f : 148f, mobil ? 760f : 620f, 76f), "STILLHOUSE INC.", mobil ? 72 : 68, Metin, TextAnchor.MiddleLeft, _baslik);
            Kutu(new Rect(x, mobil ? 194f : 232f, 92, 3f), Kehribar, 1.5f);
            Kutu(new Rect(x + 104, mobil ? 195f : 233f, 496, 1f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.22f));

            // Durum satırı — başlık ve açıklama aynı sol x hizasında!
            float durumY = mobil ? 248f : 292f;
            Color nokta = wifiYok ? Bakir : kurulumModu ? Kehribar : bagli ? Yesil : (bulunamadi ? Pirinc : Kehribar);
            float nabiz = bagli ? 1f : (0.45f + 0.55f * Mathf.Sin(Time.unscaledTime * 3.8f));
            Daire(new Vector2(x - 24f, durumY + 30f), 7.5f, new Color(nokta.r, nokta.g, nokta.b, nabiz));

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
            Yaz(new Rect(x, durumY, mobil ? 780f : 640f, 62f), baslikDurum, mobil ? 42 : 40, Metin, TextAnchor.MiddleLeft, _baslik);

            string aciklama = wifiYok
                ? "Robotla bağlantı kurabilmek için telefonun Wi-Fi bağlantısını açman gerekiyor."
                : kurulumModu
                    ? "Saha robotu çevredeki Wi-Fi ağlarını taradı. Kullanmak istediğin ağları seçip kaydedebilirsin."
                    : bagli
                        ? (!string.IsNullOrEmpty(st?.ag) ? $"Saha robotu '{st.ag}' ağında hazır bekliyor." : "Saha robotu göreve hazır.")
                        : _agGecisHedef != ""
                            ? $"Robot '{_agGecisHedef}' ağına geçiyor. Telefonu da aynı ağa bağladığında ofis kendiliğinden açılacak."
                            : bulunamadi
                                ? "Robot bu ağda görünmüyor. Yeni bir yere geçtiysen kendi kurulum ağını açmıştır. Telefonun Wi-Fi ayarlarından o ağa bağlanıp geri dön."
                                : "Ağdaki saha robotu dinleniyor. Sinyal yakalandığında doğrudan ofise geçilecek.";
            Yaz(new Rect(x, durumY + 70f, mobil ? 700f : 660f, mobil ? 186f : 168f), aciklama, 26, new Color(0.84f, 0.85f, 0.82f), TextAnchor.UpperLeft, _govde, true);

            if (_robotKapatildi != "")
                Yaz(new Rect(x, durumY + 258f, mobil ? 820f : 660f, 46f), _robotKapatildi, 23, Kehribar, TextAnchor.MiddleLeft, _govde, true);

            // Ana eylem tuşları (duruma göre tek net adım)
            float by = mobil ? 566f : 582f;
            float btnH = mobil ? 92f : 78f;
            if (wifiYok)
            {
                if (Tus(new Rect(x, by, mobil ? 480f : 420f, btnH), "WI-FI AYARLARINI AÇ", true, true, 28)) WifiAyarlariniAc();
            }
            else if (kurulumModu)
            {
                if (Tus(new Rect(x, by, mobil ? 480f : 420f, btnH), "WI-FI AĞI SEÇ", true, true, 30)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bagli)
            {
                float ow = mobil ? 350f : 310f;
                if (Tus(new Rect(x, by, ow, btnH), "OFİSE GİR", true, true, 30)) RobotlaOyna();
                if (Tus(new Rect(x + ow + 18f, by, mobil ? 290f : 240f, btnH), "WI-FI AYARLARI", false, true, 24)) { _katman = Katman.Wifi; WifiYenile(); }
            }
            else if (bulunamadi || _agGecisHedef != "")
            {
                float aw = mobil ? 450f : 380f;
                if (Tus(new Rect(x, by, aw, btnH), "ROBOT AĞINA BAĞLAN", true, true, 28)) WifiAyarlariniAc();
                if (Tus(new Rect(x + aw + 18f, by, mobil ? 256f : 210f, btnH), "TEKRAR ARA", false, true, 24))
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
                if (Tus(new Rect(x, by + 58, mobil ? 390f : 320f, mobil ? 78f : 62f), "ROBOT AĞINA BAĞLAN", false, true, 23)) WifiAyarlariniAc();
            }

            // Sol alt: 3B Simülasyon Ev + Saha Eğitimi + Kayıtlı Oda
            float altBtnH = mobil ? 78f : 58f;
            float altY = H - (mobil ? 114f : 104f);
            float simW = mobil ? 350f : 290f;
            float alisW = mobil ? 286f : 218f;
            Kutu(new Rect(x, altY - (mobil ? 54f : 52f), mobil ? 720f : 600f, 1f), new Color(1, 1, 1, 0.08f));
            Yaz(new Rect(x, altY - (mobil ? 42f : 38f), mobil ? 720f : 540f, 30f), "ROBOT YANINDA DEĞİL Mİ? ÖZGÜRCE TEST ET", 17, Soluk, TextAnchor.MiddleLeft, _mono);
            var simR = new Rect(x, altY, simW, altBtnH);
            Kutu(simR, new Color(0.08f, 0.10f, 0.12f, 0.90f), 14f);
            Cerceve(simR, Kehribar, 14f, 1.8f);
            Yaz(simR, "SİMÜLASYON EV  ›", 22, Kehribar, TextAnchor.MiddleCenter, _baslik);
            if (Tik(simR)) SimulasyonlaOyna();

            var alisR = new Rect(x + simW + 14f, altY, alisW, altBtnH);
            Kutu(alisR, new Color(0.14f, 0.12f, 0.07f, 0.92f), 14f);
            Cerceve(alisR, Pirinc, 14f, 1.6f);
            Yaz(alisR, "SAHA EĞİTİMİ", 20, Metin, TextAnchor.MiddleCenter, _baslik);
            if (Tik(alisR)) SahaEgitimiBaslat(Ekran.Baglanti);

            if (_kayitVar)
            {
                var kr = new Rect(alisR.xMax + 14f, altY, mobil ? 182f : 150f, altBtnH);
                Kutu(kr, new Color(0.06f, 0.08f, 0.10f, 0.72f), 14f);
                Cerceve(kr, PirincSoluk, 14f, 1.2f);
                Yaz(kr, "Kayıt", 21, Soluk, TextAnchor.MiddleCenter, _govde);
                if (Tik(kr)) RobotsuzOyna();
            }

            float sx = W - _sagBosluk - 28f;
            if (bagli)
            {
                var kp = new Rect(sx - (mobil ? 276f : 220f), H - (mobil ? 110f : 96f), mobil ? 276f : 220f, mobil ? 74f : 56f);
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
            var c = miktar < 0 ? Bakir : Kehribar;
            Yaz(new Rect(sagX - 240, y, 200, boy + 10), s, boy, c, TextAnchor.MiddleRight, _mono);
            KrediSimge(new Vector2(sagX - 18f, y + (boy + 10) * 0.5f), boy * 0.30f, c);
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

            ("BÖLÜM 03  ·  ENERJİ FORMLARI VE TILSIM",
             "Kapının altından yalnızca robot geçer.",
             "Bu evlerdeki varlıklar etten kemikten değildir. Her biri üç farklı enerjiden iz bırakan gölge formlardır. İnsan sıcaklığına ve paniğe hızla tepki verdikleri için içeri yalnız robot girer. Robotun sol önüne asılı pirinç Tılsım şirket yapımıdır: enerji dalgalanmalarını hisseder ama ilk dakikalarda yanılabilir, odada durdukça kendini kalibre eder."),

            ("BÖLÜM 04  ·  SİNYAL KULELERİ",
             "Karanlıkta hayatta kalmanın tek kuralı.",
             "Gönderildiğin her evde bağlantını ayakta tutan eski pirinç kuleler ve bir çıkış Kapısı vardır. Odada boş bekleyip Tılsım'ın kalibre olmasını beklersen içerideki varlık hırslanır. Bir varlık yaklaştığında bir kulenin sinyaline sığınıp motoru susturursan karanlık seni göremez."),

            ("BÖLÜM 05  ·  SENİN AMACIN",
             "Aletlerle bölgeyi bul, türü teşhis et.",
             "Tılsım tek başına kesin yer vermez. Yanındaki saha aletlerini zemine bırakıp izleyerek gerçek bölgeyi sen keşfedersin. Madde, Ses, Isı, Işık ya da Elektrik izlerini gözünle gör, Saha Kitabı'ndan türleri ele ve bataryan bitmeden Kapı'ya dön. Kazandığın kredilerle robotunu geliştir."),

            ("BÖLÜM 06  ·  İLK VARDİYA",
             "Monitör az önce yandı.",
             "İlk çağrı masana düştü bile. Ofisteki her şeye dokunabilirsin: görev için Bilgisayar'a, varlıkları öğrenmek için Saha Kitabı'na, robotunu güçlendirmek için soldaki Market standına bak. Hazır olduğunda ilk vardiyana başla."),
        };

        // Taşma (Seviye 5) sonrası ilk kez el bitince gösterilen 3 bölümlük uyanış hikâye anlatımı
        static readonly (string bolum, string baslik, string metin)[] TasmaHikayeSahneleri =
        {
            ("OLAY KAYDI  ·  KULE TAŞMASI",
             "Kuleler yalnızca sinyal taşımıyor.",
             "Az önceki görevde evdeki pirinç kuleler aniden aşırı yüklendi. Şirket ofisindeki floresanlar titremeye, duvarların arkasından derin bir uğultu gelmeye başladı. Operatör 7'nin uyarısı boşuna değildi: kuleler sınırı aştı ve evlerdeki mühürler çatladı."),

            ("UYANIŞ  ·  YENİ TEHLİKE",
             "İçerideki varlıklar artık uyanık.",
             "Taşma dalgası evlerdeki varlıkları kışkırttı. Artık sadece gölgede bekleyip izlemiyorlar: sinyal kulelerine saldırıp bağlantını kırabilir, sıkıştıklarında ya da kaçış yolunda kendi gerçek güçlerini (alev, ayaz, yanılsama, karanlık...) üzerine salabilirler."),

            ("YENİ PROTOKOL  ·  STILLHOUSE INC.",
             "Şirket geri adım atmıyor.",
             "Yönetim olayı 'planlanmamış çevresel dalgalanma' deyip geçiştirdi ve ikinci bir duyuruya kadar portal ücretlerini kaldırdı. Bundan sonraki görevlerde kırılan kuleleri onarman gerekecek — ta ki ana kuleyi dengeleyeceğin son çağrı masana düşene kadar."),
        };

        void TanitimEkrani()
        {
            var sahneler = _tasmaHikayeModu ? TasmaHikayeSahneleri : TanitimSahneleri;
            _tanitimSahne = Mathf.Clamp(_tanitimSahne, 0, sahneler.Length - 1);
            var (bolum, baslik, metin) = sahneler[_tanitimSahne];
            float gecen = Time.unscaledTime - _tanitimSahneZaman;
            float alfa = _otomatik ? 1f : Mathf.Clamp01(gecen / 0.45f);
            float oran = (_tanitimSahne + 1f) / sahneler.Length;

            bool mobil = MobilGorunum;
            // Üst sinema bandı + geç tuşu
            float ustBarH = mobil ? 86f : 72f;
            Kutu(new Rect(0, 0, W, ustBarH), new Color(0.02f, 0.03f, 0.03f, 0.94f));
            string ustEtiket = _tasmaHikayeModu ? "TAŞMA RAPORU" : "STILLHOUSE INC.";
            Yaz(new Rect(_solBosluk + 24, 12, 540, ustBarH - 24f), $"{ustEtiket}  ·  {_tanitimSahne + 1:00} / {sahneler.Length:00}", 21, _tasmaHikayeModu ? Bakir : Pirinc, TextAnchor.MiddleLeft, _mono);
            var gec = mobil ? new Rect(W - _sagBosluk - 252f, 12f, 232f, 62f) : new Rect(W - _sagBosluk - 170f, 14f, 150f, 44f);
            Cerceve(gec, PirincSoluk, 22f, 1.5f);
            Yaz(gec, _tasmaHikayeModu ? "Geç" : "Tanıtımı Geç", 20, Soluk, TextAnchor.MiddleCenter, _govde);
            if (Tik(gec)) { TanitimiBitir(); return; }

            // Alt hikâye okuma alanı (geniş, ferah, kendi hızında okunur — asla kaçıp gitmez!)
            float bandH = mobil ? 424f : 360f;
            float bandY = H - bandH;
            GUI.DrawTexture(new Rect(0, bandY - 90f, W, 90f), _gradyan, ScaleMode.StretchToFill, true, 0f, new Color(0.02f, 0.03f, 0.04f, 0.94f), 0f, 0f);
            Kutu(new Rect(0, bandY, W, bandH), new Color(0.02f, 0.03f, 0.04f, 0.95f));
            Kutu(new Rect(0, bandY, W * oran, 3f), _tasmaHikayeModu ? Bakir : Kehribar);

            float mx = Mathf.Max(mobil ? 104f : 140f, _solBosluk + (mobil ? 72f : 90f));
            float mw = W - mx * 2f;
            Color bRenk = _tasmaHikayeModu ? Bakir : Pirinc;
            Yaz(new Rect(mx, bandY + 26f, mw, 32f), bolum, 20, new Color(bRenk.r, bRenk.g, bRenk.b, alfa), TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(mx, bandY + 60f, mw, 52f), baslik, 42, new Color(Metin.r, Metin.g, Metin.b, alfa), TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(mx, bandY + 120f, mw, mobil ? 186f : 146f), metin, 26, new Color(0.84f, 0.85f, 0.82f, alfa), TextAnchor.UpperLeft, _govde, true);

            // Alt navigasyon: GERİ ve DEVAM (okuyucu ne zaman isterse o zaman geçer!)
            float btnH = mobil ? 74f : 56f;
            float btnY = H - (mobil ? 98f : 84f);
            if (_tanitimSahne > 0)
            {
                var geri = new Rect(mx, btnY, mobil ? 240f : 190f, btnH);
                Cerceve(geri, PirincSoluk, 12f, 1.5f);
                Yaz(geri, "‹  GERİ", 24, Metin, TextAnchor.MiddleCenter, _baslik);
                if (Tik(geri)) { _tanitimSahne--; _tanitimSahneZaman = Time.unscaledTime; ses?.DefterAcildi(); }
            }

            // İlerleme noktaları
            for (int i = 0; i < sahneler.Length; i++)
            {
                float dx = W * 0.5f + (i - (sahneler.Length - 1) * 0.5f) * 26f;
                Daire(new Vector2(dx, btnY + btnH * 0.5f), i == _tanitimSahne ? 6.5f : 4f, i == _tanitimSahne ? (_tasmaHikayeModu ? Bakir : Kehribar) : new Color(1, 1, 1, 0.22f));
            }

            bool son = _tanitimSahne >= sahneler.Length - 1;
            float ileriW = mobil ? 372f : 250f;
            var ileri = new Rect(W - mx - ileriW, btnY, ileriW, btnH);
            Kutu(ileri, Basili(ileri) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 12f);
            string sonEtiket = _tasmaHikayeModu ? "OFİSE DÖN  ›" : (!Ilerleme.V.AlistirmaBitti ? "EĞİTİME BAŞLA  ›" : "OFİSE BAŞLA  ›");
            Yaz(ileri, son ? sonEtiket : "DEVAM  ›", 25, Celik, TextAnchor.MiddleCenter, _baslik);
            var kb = !Application.isMobilePlatform ? Keyboard.current : null;
            bool ileriTik = Tik(ileri) || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame))
                            || (_katman == Katman.Yok && OyunGirdisi.KullanBasti);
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
            bool mobil = MobilGorunum;
            Kutu(new Rect(0, 0, W, H), new Color(0.02f, 0.03f, 0.04f, 0.80f));
            var r = new Rect((W - en) * 0.5f, (H - boy) * 0.5f, en, boy);
            Kutu(r, Celik, 24f);
            Cerceve(r, PirincSoluk, 24f, 2f);
            Kutu(new Rect(r.x + 36, r.y + (mobil ? 94f : 84f), r.width - 72, 2), CelikCizgi);
            Yaz(new Rect(r.x + 36, r.y + 18, r.width - (mobil ? 240f : 200f), mobil ? 66f : 56f), baslik, 40, Metin, TextAnchor.MiddleLeft, _baslik);
            var kap = mobil ? new Rect(r.xMax - 190f, r.y + 18f, 158f, 62f) : new Rect(r.xMax - 134f, r.y + 24f, 104f, 50f);
            if (Tus(kap, "KAPAT", false, true, 22)) { _katman = Katman.Yok; _alanId = ""; _portalSlotHazir = false; }
            OdakOnceligi(kap, -1); // kumanda: pencere açılınca KAPAT en son seçilir
            return r;
        }

        void OnayKatmani()
        {
            bool mobil = MobilGorunum;
            var r = KatmanKutusu(mobil ? 1180f : 900f, mobil ? 500f : 420f, _onayBaslik);
            Yaz(new Rect(r.x + 36, r.y + (mobil ? 118f : 112f), r.width - 72, mobil ? 200f : 166f), _onayMetin, 28, Metin, TextAnchor.UpperLeft, _govde, true);
            float bw = mobil ? 480f : 380f, bh = mobil ? 86f : 74f;
            if (Tus(new Rect(r.x + 36, r.yMax - (bh + 32f), bw, bh), "VAZGEÇ")) _katman = Katman.Yok;
            if (Tus(new Rect(r.xMax - 36 - bw, r.yMax - (bh + 32f), bw, bh), _onayTus, true)) { _katman = Katman.Yok; _onayEylem?.Invoke(); }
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
                int maksSatir = Mathf.Max(1, Mathf.FloorToInt((r.yMax - 110f - y) / 66f));
                int n = Mathf.Min(aglar.Length, maksSatir);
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
                    if (Tik(sr)) { _secilenAg = a.ssid; _alanlar["sifre"] = ""; _alanId = ""; _klavye = null; _sifreGoster = false; }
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
            bool mobil = MobilGorunum;
            // Üst ince geçişli şerit: en üst koyu okunaklı, aşağı doğru tamamen şeffaf
            GUI.DrawTexture(new Rect(0, 0, W, mobil ? 132f : 118f), _gradyanUst, ScaleMode.StretchToFill, true, 0f, new Color(0.03f, 0.04f, 0.05f, 0.90f), 0f, 0f);
            float x0 = _solBosluk + 24f;
            float sx = W - _sagBosluk - 24f;

            // Sol üst: Seviye + ilerleme çubuğu + Stillhouse Kredisi (temiz ve okunaklı)
            Yaz(new Rect(x0, mobil ? 14f : 16f, mobil ? 220f : 170f, mobil ? 42f : 34f), $"SEVİYE {Ilerleme.Seviye}", mobil ? 32 : 28, Metin, TextAnchor.MiddleLeft, _baslik);
            var tb = new Rect(x0, mobil ? 62f : 56f, mobil ? 210f : 174f, mobil ? 10f : 7f);
            Kutu(tb, new Color(1, 1, 1, 0.14f), 4f);
            Kutu(new Rect(tb.x, tb.y, tb.width * Ilerleme.SeviyeIlerleme, tb.height), Pirinc, 4f);

            float bolX = x0 + (mobil ? 236f : 198f);
            Kutu(new Rect(bolX, mobil ? 20f : 22f, 1.5f, mobil ? 52f : 44f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.25f));
            KrediSimge(new Vector2(bolX + (mobil ? 30f : 28f), mobil ? 46f : 44f), mobil ? 13f : 11f, Kehribar);
            Yaz(new Rect(bolX + (mobil ? 54f : 48f), mobil ? 18f : 20f, mobil ? 220f : 170f, mobil ? 54f : 48f), $"{v.Para} SK", mobil ? 34 : 32, v.Para < 0 ? Bakir : Kehribar, TextAnchor.MiddleLeft, _mono);

            // Sağ üst: '?' (hikâye + saha eğitimi + ofis turu) + Ayarlar
            if (!_acikOge.HasValue || _acikOge.Value == Sekme.Tedarik)
            {
                float ayW = mobil ? 210f : 144f;
                float ayH = mobil ? 68f : 48f;
                float ayY = mobil ? 18f : 22f;
                if (!_acikOge.HasValue)
                {
                    float qW = ayH;
                    var qR = new Rect(sx - ayW - qW - 14f, ayY, qW, ayH);
                    Kutu(qR, new Color(0.14f, 0.12f, 0.07f, 0.88f), 14f);
                    Cerceve(qR, Pirinc, 14f, 1.8f);
                    Yaz(qR, "?", mobil ? 30 : 24, Kehribar, TextAnchor.MiddleCenter, _baslik);
                    if (Tik(qR))
                    {
                        Ilerleme.V.EgitimBitti = false;
                        Ilerleme.V.AlistirmaBitti = false;
                        Ilerleme.Kaydet();
                        _ofisEgitimAdim = 0;
                        _ofisIpucuGizle = false;
                        TanitimiBaslat();
                        return;
                    }
                }
                var ayarR = new Rect(sx - ayW, ayY, ayW, ayH);
                Kutu(ayarR, new Color(0.06f, 0.08f, 0.10f, 0.82f), 14f);
                Cerceve(ayarR, PirincSoluk, 14f, 1.6f);
                Yaz(ayarR, "AYARLAR", mobil ? 23 : 21, Metin, TextAnchor.MiddleCenter, _baslik);
                if (Tik(ayarR)) _katman = Katman.Ayarlar;
            }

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

                float hapH = mobil ? 64f : 44f;
                foreach (var (s, ogeAd, etiket, _) in OfisOgeleri)
                {
                    if (_ofis == null || !_ofis.EkranKutusu(ogeAd, _s, out var kutu, out var ust)) continue;
                    string yazi = s == Sekme.Isler ? "Bilgisayar  ·  Yeni Görev" : etiket;
                    float hapEn = mobil
                        ? Mathf.Clamp(yazi.Length * 18.5f + 74f, 214f, 510f)
                        : Mathf.Clamp(yazi.Length * 13.5f + 46f, 146f, 340f);
                    float px = Mathf.Clamp(ust.x - hapEn * 0.5f, _solBosluk + 12f, W - _sagBosluk - hapEn - 12f);
                    float py = Mathf.Clamp(ust.y - (hapH + 4f), mobil ? 136f : 108f, H - (mobil ? 198f : 150f));
                    var hap = new Rect(px, py, hapEn, hapH);

                    bool egitimVurgu = egitimHedef.HasValue && (egitimHedef.Value == s || (_ofisEgitimAdim == 3 && s == Sekme.Raporlar));
                    bool vurgu = egitimVurgu || (v.EgitimBitti && s == Sekme.Isler);
                    Kutu(hap, new Color(0.05f, 0.06f, 0.07f, 0.88f), hapH * 0.5f);
                    float nabiz = egitimVurgu ? (0.60f + 0.40f * Mathf.Sin(Time.unscaledTime * 5f)) : 1f;
                    Cerceve(hap, vurgu ? new Color(Kehribar.r, Kehribar.g, Kehribar.b, nabiz) : PirincSoluk, hapH * 0.5f, vurgu ? 2.6f : 1.6f);
                    Yaz(hap, yazi, mobil ? 24 : 22, vurgu ? Kehribar : Metin, TextAnchor.MiddleCenter, _govde);

                    if (s == Sekme.Posta && okunmamis > 0)
                    {
                        float br = mobil ? 19f : 15f;
                        var bm = new Vector2(hap.xMax - 4, hap.y + 4);
                        Daire(bm, br, Bakir);
                        Yaz(new Rect(bm.x - br, bm.y - br, br * 2f, br * 2f), okunmamis.ToString(), mobil ? 20 : 18, Metin, TextAnchor.MiddleCenter, _mono);
                    }
                    // Alttaki ofis tanıtım çubuğu açıkken 3B eşya kutusu (özellikle Raporlar dolabı) DEVAM tuşunun tıklamasını yutmasın!
                    var tikKutu = !v.EgitimBitti ? new Rect(kutu.x, kutu.y, kutu.width, Mathf.Max(0f, Mathf.Min(kutu.yMax, H - (mobil ? 148f : 96f)) - kutu.y)) : kutu;
                    bool hapTik = Tik(hap);
                    OdakOnceligi(hap, egitimVurgu || s == Sekme.Isler ? 2 : 0);
                    if (OdakBurada(hap)) KoseIsaretiCiz(kutu);
                    if (hapTik || Tik(tikKutu, false))
                    {
                        _ofisIpucuGizle = true;
                        if (!v.EgitimBitti && s == Sekme.Isler && _ofisEgitimAdim >= 4) _ofisEgitimAdim = 5;
                        OfisOgesiAc(s);
                        return;
                    }
                }

                // Önce ofisteki eşyaları hikâye diliyle tanıtan, sonra ilk saha görevine geçiren eğitim
                if (!v.EgitimBitti)
                {
                    string egMesaj = _ofisEgitimAdim switch
                    {
                        0 => "Masa 8'e hoş geldin (1/5) · Önündeki eski terminal şirketten gelen yeni ev çağrılarını taşır.",
                        1 => "Saha Kitabı (2/5) · Solundaki yıpranmış deri defterde önceki operatörlerin tuttuğu varlık notları durur.",
                        2 => "Robot Standı ve Market (3/5) · Sol köşedeki küçük saha robotunu kazandığın kredilerle zamanla güçlendirebilirsin.",
                        3 => "Posta ve Arşiv (4/5) · Kurum içi yazışmalar masadaki posta kutusuna, tamamladığın dosyalar sağdaki çelik dolaba gider.",
                        _ => "İlk Vardiya (5/5) · Masadaki Bilgisayar az önce bir çağrı aldı. Hazır olduğunda ekranı açıp ilk evine göz at.",
                    };
                    bool ileriGoster = _ofisEgitimAdim < 4;
                    OfisEgitimSeridiCiz(egMesaj, ileriGoster ? () => { _ofisEgitimAdim++; ses?.DefterAcildi(); } : (Action)null);
                }
                else if (!_ofisIpucuGizle)
                {
                    float ipW = mobil ? 740f : 560f, ipH = mobil ? 60f : 44f;
                    var ip = new Rect((W - ipW) * 0.5f, H - (mobil ? 86f : 76f), ipW, ipH);
                    Kutu(ip, new Color(0.04f, 0.05f, 0.06f, 0.78f), ipH * 0.5f);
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

            var k = new Rect(_solBosluk + 48, mobil ? 116f : 108f, W - _solBosluk - _sagBosluk - 96, H - (mobil ? 150f : 148f));
            Kutu(k, Celik, 24f);
            Cerceve(k, PirincSoluk, 24f, 2f);

            float donW = mobil ? 264f : 210f, donH = mobil ? 64f : 52f;
            var donR = new Rect(k.x + 28, k.y + 18, donW, donH);
            if (Tus(donR, "←  OFİSE DÖN", false, true, 24))
            {
                OfisOgesiKapat();
                return;
            }
            OdakOnceligi(donR, -1);
            Yaz(new Rect(k.x + donW + 46f, k.y + 18, k.width - donW - 74f, donH), panelBaslik, 32, Pirinc, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(k.x + 28, k.y + (mobil ? 94f : 84f), k.width - 56, 1.5f), new Color(1, 1, 1, 0.10f));

            var ic = new Rect(k.x + 40, k.y + (mobil ? 112f : 104f), k.width - 80, k.height - (mobil ? 140f : 134f));
            switch (aktif)
            {
                case Sekme.Posta: PostaSekmesi(ic); break;
                case Sekme.Raporlar: RaporlarSekmesi(ic); break;
            }
        }

        /// <summary>Kumandayla seçilen 3B eşyanın dört köşesine ışıklı ayraç: hangi eşyanın seçildiği uzaktan da belli olur.</summary>
        void KoseIsaretiCiz(Rect r)
        {
            float n = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4.2f);
            float p = 10f + 5f * n, u = Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.22f, 22f, 64f), k = 5f;
            r = new Rect(Mathf.Max(12f, r.x - p), Mathf.Max(12f, r.y - p), r.width + p * 2f, r.height + p * 2f);
            r.xMax = Mathf.Min(r.xMax, W - 12f); r.yMax = Mathf.Min(r.yMax, H - 12f);
            for (int g = 1; g >= 0; g--)
            {
                var c = g == 1 ? new Color(0.04f, 0.03f, 0.02f, 0.50f) : new Color(1f, 0.84f, 0.48f, 0.80f + 0.20f * n);
                float e = g * 2f;
                foreach (float x in new[] { r.x, r.xMax - k })
                    foreach (float y in new[] { r.y, r.yMax - k })
                    {
                        Kutu(new Rect((x > r.x ? x + k - u : x) - e, y - e, u + e * 2f, k + e * 2f), c, 2f);
                        Kutu(new Rect(x - e, (y > r.y ? y + k - u : y) - e, k + e * 2f, u + e * 2f), c, 2f);
                    }
            }
        }

        void OfisEgitimSeridiCiz(string mesaj, Action sonraki = null)
        {
            bool mobil = MobilGorunum;
            float en = mobil ? Mathf.Min(2000f, W - _solBosluk - _sagBosluk - 40f) : Mathf.Min(1380f, W - 96f);
            float h = mobil ? 124f : 60f;
            var r = new Rect((W - en) * 0.5f, H - (mobil ? 138f : 84f), en, h);
            Kutu(r, new Color(0.05f, 0.06f, 0.07f, 0.94f), mobil ? 26f : 30f);
            Cerceve(r, Kehribar, mobil ? 26f : 30f, mobil ? 2.2f : 1.8f);
            Daire(new Vector2(r.x + (mobil ? 32f : 26f), r.center.y), mobil ? 8f : 6f, Kehribar);
            float devW = mobil ? 204f : 130f;
            float gecW = mobil ? 196f : 112f;
            float btnH = mobil ? 76f : 38f;
            float btnY = r.y + (h - btnH) * 0.5f;
            float sagAlan = sonraki != null ? (devW + gecW + (mobil ? 46f : 34f)) : (gecW + (mobil ? 28f : 20f));
            Yaz(new Rect(r.x + (mobil ? 54f : 44f), r.y + 8f, r.width - sagAlan - (mobil ? 64f : 48f), r.height - 16f), mesaj, mobil ? 24 : 20, Metin, TextAnchor.MiddleLeft, _govde, true);
            if (sonraki != null)
            {
                var il = new Rect(r.xMax - gecW - devW - (mobil ? 32f : 24f), btnY, devW, btnH);
                Kutu(il, Kehribar, btnH * 0.5f);
                Yaz(il, "DEVAM  ›", mobil ? 22 : 17, Celik, TextAnchor.MiddleCenter, _baslik);
                if (Tik(il)) { sonraki(); return; }
            }
            var gec = new Rect(r.xMax - gecW - (mobil ? 16f : 14f), btnY, gecW, btnH);
            Cerceve(gec, PirincSoluk, btnH * 0.5f, 1.4f);
            Yaz(gec, "Eğitimi Geç", mobil ? 19 : 15, Soluk, TextAnchor.MiddleCenter, _mono);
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

            bool mobil = MobilGorunum;
            // Bombeli CRT camının tam iç alanı (köşe kavisinden içeride güvenli alan)
            var cam = new Rect(W * 0.105f, H * 0.130f, W * 0.790f, H * 0.735f);
            var e = mobil
                ? new Rect(W * 0.122f, H * 0.148f, W * 0.756f, H * 0.700f)
                : new Rect(W * 0.145f, H * 0.172f, W * 0.710f, H * 0.652f);

            // Hafif merkezi fosfor arka ışığı
            Daire(cam.center, cam.width * 0.38f, new Color(0.18f, 0.48f, 0.28f, 0.07f));

            // Alet bilgi penceresi açıkken alttaki terminal tuşları ve kartları tıklamayı yutmasın!
            bool eskiGirdi = _girdi;
            if (_bilgiAlet.HasValue) _girdi = false;

            // Üst retro terminal komut satırı
            float geriW = mobil ? 248f : 196f, geriH = mobil ? 56f : 44f;
            var geri = new Rect(e.x, e.y, geriW, geriH);
            Cerceve(geri, CrtCizgi, 6f, 1.8f);
            Yaz(geri, "←  OFİSE DÖN", 21, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(geri)) { _girdi = eskiGirdi; _bilgiAlet = null; OfisOgesiKapat(); return; }
            OdakOnceligi(geri, -1);

            Yaz(new Rect(e.x + geriW + 18f, e.y, 580, geriH), "STILLHOUSE TERMİNAL  //  MASA 08", 22, CrtFosfor, TextAnchor.MiddleLeft, _mono);
            string bagYazi = _mod == KaynakModu.Robot ? (RobotBagli ? "● ROBOT BAĞLI" : "○ ROBOT BEKLENİYOR")
                           : _mod == KaynakModu.Simulasyon ? "● SİMÜLASYON EV" : "● KAYITLI ODA";
            Yaz(new Rect(e.xMax - 390, e.y, 390, geriH), bagYazi, 20, _mod == KaynakModu.Robot && !RobotBagli ? Bakir : CrtSoluk, TextAnchor.MiddleRight, _mono);
            Kutu(new Rect(e.x, e.y + geriH + 8f, e.width, 1.5f), CrtCizgi);

            var ic = new Rect(e.x, e.y + geriH + 18f, e.width, e.height - (geriH + 18f));
            if (_hazirlik) HazirlikSekmesi(ic);
            else IslerSekmesi(ic);

            _girdi = eskiGirdi;
            if (_bilgiAlet.HasValue) AletBilgiPenceresi(e);

            // --- BOMBELİ CRT CAM KATMANI (metinlerin ÜZERİNE biner — yazılar camın arkasında kalır!)
            // 1) Yatay CRT tarama çizgileri (scanlines)
            for (float sy = cam.y + 4f; sy < cam.yMax - 4f; sy += 4.5f)
            {
                // Çizgiler camın yuvarlak köşelerinden dışarı taşmaz
                float ko = Mathf.Max(0f, 42f - Mathf.Min(sy - cam.y, cam.yMax - sy));
                float ic2 = 42f - Mathf.Sqrt(Mathf.Max(0f, 42f * 42f - ko * ko));
                Kutu(new Rect(cam.x + ic2, sy, cam.width - ic2 * 2f, 1.5f), new Color(0.01f, 0.04f, 0.02f, 0.22f));
            }
            // 2) Bombeli cam köşe gölgesi (kavisli kenar karartması)
            GUI.DrawTexture(cam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.01f, 0.03f, 0.02f, 0.68f), 0f, 42f);
            // 3) Üst sol kavisli cam yansıma parıltısı (specular glass sheen)
            GUI.DrawTexture(new Rect(cam.x, cam.y, cam.width, cam.height * 0.24f), _gradyanUst, ScaleMode.StretchToFill, true, 0f, new Color(0.75f, 0.90f, 0.80f, 0.065f), 0f, 42f);
            Cerceve(cam, new Color(0f, 0f, 0f, 0.55f), 42f, 14f);

            // Eğitim adımı (monitör çerçevesinin altında)
            if (!Ilerleme.V.EgitimBitti)
            {
                OfisEgitimSeridiCiz(_hazirlik
                    ? "Yanına alacağın 3 saha aletini seç (ayrıntı için köşedeki i'ye bak) ve robotu Kapı'dan içeri gönder."
                    : "Gelen ev çağrısını incele. Hazır olduğunda ekipmanını seçip ilk vardiyana çıkabilirsin.");
            }
        }

        string IsTuru(TurAyari a)
        {
            if (a.Egitim) return "İLK VARDİYA  ·  TESPİT";
            string zAd = Ilerleme.ZorlukAdi(a.Zorluk);
            if (a.SonIs) return $"ÖZEL ÇAĞRI  ·  ANA KULE  ·  {zAd}";
            if (a.Asama == OyunAsamasi.Sonsuz) return $"SAHA SÖZLEŞMESİ  ·  {zAd}";
            return (a.YakalamaIsi ? "MUHAFAZA SÖZLEŞMESİ" : "TESPİT ÇAĞRISI") + $"  ·  {zAd}";
        }

        string IsAciklama(TurAyari a)
        {
            if (a.Egitim) return "Ev sahipleri üç gece önce anahtarı zarfa koyup gitmiş. Odalardaki sessizliği acele etmeden dinle, bıraktığın aletlerin tepkilerini izle ve içeride ne olduğunu defterine işle.";
            if (a.SonIs) return "Merkez ana sinyal kulesindeki uğultunun normal sınırlara çekilmesini istiyor. Karanlık koridoru aşıp ana kuleyi yeniden dengele ve güvenle geri dön.";
            if (a.YakalamaIsi) return "Bu çağrı yalnızca teşhisle bitmiyor. İçerideki varlığın izlerini doğruladıktan sonra uygun muhafaza aracını ön kancaya takıp onu yakalaman bekleniyor.";
            return "Komşular gece yarısı boş evden gelen garip sesler ve ışıklar bildirmiş. Robotu gönder, izleri sabırla gözlemle ve bataryan tükenmeden Kapı'ya dön.";
        }

        void IslerSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            var a = SiradakiIs();
            var d = a.Dosya;
            bool mobil = MobilGorunum;

            // Sağda evin dosya fotoğrafı (fosforlu ekran tonunda), solda müşterinin kendi sözleri
            float fen = d != null ? Mathf.Min(r.width * 0.37f, mobil ? 640f : 520f) : 0f, sol = d != null ? r.width - fen - 46f : r.width;
            if (d != null)
            {
                var fr = new Rect(r.xMax - fen, r.y + 6f, fen, fen * 0.68f);
                Kutu(Genislet(fr, 6f), new Color(0.05f, 0.12f, 0.08f, 0.95f), 6f);
                var ev = Gorsel("ev_" + d.EvFoto);
                if (ev != null) GUI.DrawTexture(fr, ev, ScaleMode.ScaleAndCrop, true, 0f, new Color(0.70f, 0.95f, 0.76f, 0.94f), 0f, 4f);
                GUI.DrawTexture(fr, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.01f, 0.05f, 0.02f, 0.75f), 0f, 4f);
                Cerceve(Genislet(fr, 6f), CrtCizgi, 6f, 1.6f);
                Yaz(new Rect(fr.x, fr.yMax + 12f, fen, mobil ? 40f : 30f), Dil.Hazir(Dil.Cevir("VAKA") + "  ·  " + Buyuk(d.Vaka)), 18, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            }

            float nabiz = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.5f);
            Daire(new Vector2(r.x + 10, r.y + 20), 6.5f, new Color(Kehribar.r, Kehribar.g, Kehribar.b, nabiz));
            Yaz(new Rect(r.x + 28, r.y, 480, 40), "GELEN ÇAĞRI", 23, Kehribar, TextAnchor.MiddleLeft, _mono);

            Yaz(new Rect(r.x, r.y + 48, sol, 66), Ilerleme.Adres(v.IsNo), 54, CrtFosfor, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(r.x, r.y + 116, sol, 34), $"DOSYA #{v.IsNo:00}   ·   {IsTuru(a)}", 22, Kehribar, TextAnchor.MiddleLeft, _mono);
            Kutu(new Rect(r.x, r.y + 160, sol, 1.5f), CrtCizgi);

            if (d == null) Yaz(new Rect(r.x, r.y + 188, r.width, 150), IsAciklama(a), 27, new Color(0.84f, 0.92f, 0.85f), TextAnchor.UpperLeft, _govde, true);
            else
            {
                float y = r.y + 176f, ricaH = mobil ? 92f : 76f;
                bool rica = d.Rica != Rica.Yok;
                float alt = r.yMax - (a.Egitim ? 134f : (mobil ? 174f : 162f)) - (rica ? ricaH + 14f : 0f) - (a.YakalamaIsi ? (mobil ? 42f : 34f) : 0f);
                Yaz(new Rect(r.x, y, sol, mobil ? 36f : 28f), d.Musteri, 19, CrtSoluk, TextAnchor.MiddleLeft, _mono);
                y += mobil ? 40f : 32f;
                string soz = Dil.Hazir("“" + Dil.Birlestir(d.Ifade) + "”");
                float sh = Mathf.Min(Yukseklik(soz, 25, sol, _govde) + 4f, alt - y);
                Yaz(new Rect(r.x, y, sol, sh), soz, 25, new Color(0.84f, 0.92f, 0.85f), TextAnchor.UpperLeft, _govde, true);
                y += sh + 10f;
                if (a.YakalamaIsi)
                {
                    Yaz(new Rect(r.x, y, sol, mobil ? 36f : 28f), "Bu çağrıda varlığı yakalaman da bekleniyor.", 20, CrtSoluk, TextAnchor.MiddleLeft, _govde);
                    y += mobil ? 42f : 34f;
                }
                if (rica)
                {
                    var rr = new Rect(r.x, y + 4f, sol, ricaH);
                    Kutu(rr, new Color(0.16f, 0.14f, 0.06f, 0.55f), 6f);
                    Kutu(new Rect(rr.x, rr.y, 4f, rr.height), Kehribar, 2f);
                    Yaz(new Rect(rr.x + 20f, rr.y + 8f, 200f, mobil ? 32f : 24f), "RİCA", 17, Kehribar, TextAnchor.MiddleLeft, _mono);
                    Yaz(new Rect(rr.xMax - 200f, rr.y + 8f, 184f, mobil ? 32f : 24f), $"+{d.RicaUcreti} SK", 19, Kehribar, TextAnchor.MiddleRight, _mono);
                    Yaz(new Rect(rr.x + 20f, rr.y + (mobil ? 42f : 34f), rr.width - 36f, mobil ? 42f : 34f), d.RicaMetni, 22, new Color(0.92f, 0.90f, 0.78f), TextAnchor.MiddleLeft, _govde);
                }
            }

            if (!a.Egitim)
            {
                float zy = r.yMax - (mobil ? 156f : 144f), zh = mobil ? 52f : 44f;
                int aktifZ = Ilerleme.AktifZorluk;
                Yaz(new Rect(r.x, zy, 128f, zh), "ZORLUK:", 20, CrtSoluk, TextAnchor.MiddleLeft, _mono);
                float zw = mobil ? 132f : 118f;
                for (int zi = 1; zi <= 3; zi++)
                {
                    var zb = new Rect(r.x + 124f + (zi - 1) * (zw + 10f), zy, zw, zh);
                    bool zsec = aktifZ == zi;
                    Kutu(zb, zsec ? Kehribar : new Color(0.06f, 0.14f, 0.09f, 0.85f), 6f);
                    Cerceve(zb, zsec ? Kehribar : CrtCizgi, 6f, 1.4f);
                    Yaz(zb, Ilerleme.ZorlukAdi(zi), mobil ? 20 : 18, zsec ? Celik : CrtFosfor, TextAnchor.MiddleCenter, _mono);
                    if (Tik(zb)) { v.SeciliZorluk = zi; Ilerleme.Kaydet(); if (_isAyari != null) _isAyari.Zorluk = zi; ses?.CemberSecildi(); }
                }
                string zNot = aktifZ == 1 ? "Sakin tempo, rahat kaçış" : aktifZ == 2 ? "Dengeli gerilim ve tempo" : "Hızlı ve ısrarcı varlık";
                Yaz(new Rect(r.x + 124f + 3f * (zw + 10f) + 8f, zy, r.width - (132f + 3f * (zw + 10f)), zh), zNot, 18, CrtSoluk, TextAnchor.MiddleLeft, _govde);
            }
            else
            {
                string sonraki = Ilerleme.Seviye < Ilerleme.YakalamaSeviyesi ? $"Not: Muhafaza (yakalama) sözleşmeleri Seviye {Ilerleme.YakalamaSeviyesi}'te açılır." :
                                 Ilerleme.Seviye < Ilerleme.TasmaSeviyesi ? $"Not: Seviye {Ilerleme.TasmaSeviyesi}'da yeni şirket protokolü başlıyor." : "";
                if (sonraki != "") Yaz(new Rect(r.x, r.yMax - 122, r.width, 32), sonraki, 20, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            }

            var basla = new Rect(r.x, r.yMax - (mobil ? 86f : 76f), mobil ? 510f : 420f, mobil ? 80f : 68f);
            Kutu(basla, Basili(basla) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 8f);
            Yaz(basla, "EKİPMAN SEÇ VE HAZIRLAN  ›", 25, Celik, TextAnchor.MiddleCenter, _baslik);
            if (Tik(basla)) HazirligaGec();
            OdakOnceligi(basla, 2);
        }

        void HazirlikSekmesi(Rect r)
        {
            var a = _isAyari;
            bool mobil = MobilGorunum;
            Yaz(new Rect(r.x, r.y, r.width - 420, 32), $"EKİPMAN YÜKLEME   ·   {IsTuru(a)}", 22, Kehribar, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(r.x, r.y + 32, r.width - 440, 28), "Robot 3 eşya taşır. Detay için aletlerin köşesindeki (i) simgesine dokun.", 19, CrtSoluk, TextAnchor.MiddleLeft, _govde);
            if (_mod == KaynakModu.Robot)
            {
                bool kapiOk = _aruco != null && _aruco.KapiGorunuyor;
                var rozet = new Rect(r.xMax - 430, r.y + 4, 430, 50);
                Color rc = kapiOk ? new Color(0.14f, 0.36f, 0.22f, 0.90f) : new Color(0.45f, 0.16f, 0.12f, 0.92f);
                Color bc = kapiOk ? CrtFosfor : new Color(1f, 0.48f, 0.36f);
                Kutu(rozet, rc, 6f);
                Cerceve(rozet, bc, 6f, 1.5f);
                Yaz(rozet, kapiOk ? "KAPI (ID 0) GÖRÜLDÜ · HAZIR" : "KAPI (ID 0) ARANIYOR · 0 NOLU İŞARETE BAK", 16, bc, TextAnchor.MiddleCenter, _mono);
            }

            // Üst 3 slot şeridi
            float sw = mobil ? 248f : 200f;
            float sh = mobil ? 88f : 82f;
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(r.x + i * (sw + 14), r.y + 68, sw, sh);
                Kutu(sr, new Color(0.06f, 0.13f, 0.09f, 0.85f), 6f);
                Cerceve(sr, _yukleme[i].Dolu ? (_yukleme[i].Yakalama ? Bakir : Kehribar) : CrtCizgi, 6f, 1.8f);
                if (_yukleme[i].Dolu)
                {
                    Ikon(new Rect(sr.x + 10, sr.y + (sh - 56f) * 0.5f, 56, 56), SlotIkon(_yukleme[i]));
                    Yaz(new Rect(sr.x + 74, sr.y + 14, sw - 82, 32), Buyuk(_yukleme[i].Ad), 20, CrtFosfor, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(sr.x + 74, sr.y + 46, sw - 82, 26), "çıkar", 16, CrtSoluk, TextAnchor.MiddleLeft, _mono);
                    if (Tik(sr)) _yukleme[i] = default;
                }
                else Yaz(sr, $"SLOT {i + 1}", 19, CrtSoluk, TextAnchor.MiddleCenter, _mono);
            }

            float gBtnH = mobil ? 76f : 66f;
            float geriW = mobil ? 200f : 160f;
            float gonW = mobil ? 410f : 336f;
            var geri = new Rect(r.xMax - gonW - geriW - 14f, r.y + 74, geriW, gBtnH);
            Cerceve(geri, CrtCizgi, 6f, 1.5f);
            Yaz(geri, "← GERİ", 23, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(geri)) { _bilgiAlet = null; _hazirlik = false; }
            OdakOnceligi(geri, -1);

            var gonder = new Rect(r.xMax - gonW, r.y + 74, gonW, gBtnH);
            Kutu(gonder, Basili(gonder) ? new Color(0.80f, 0.58f, 0.20f) : Kehribar, 6f);
            Yaz(gonder, "KAPI'DAN GÖNDER  ›", 26, Celik, TextAnchor.MiddleCenter, _baslik);
            if (Tik(gonder)) { _bilgiAlet = null; TuruBaslat(); }
            OdakOnceligi(gonder, 2);

            // 5 Tür Aleti (ekran yüksekliğine taşmadan tam sığar)
            float y = r.y + 170f;
            float satirBosluk = 84f;
            float kartH = Mathf.Min(mobil ? 174f : 152f, Mathf.Max(118f, (r.yMax - y - satirBosluk) * 0.5f));
            Yaz(new Rect(r.x, y, 500, 26), "TÜR ALETLERİ", 19, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            y += 30;
            float ke = (r.width - 4 * 14f) / 5f;
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 14f), y, ke, kartH), Slot.Tur((TurAleti)i), true);

            // 5 Yakalama Aleti
            y += kartH + 18f;
            bool yakalamaAcik = a.YakalamaIsi || Ilerleme.Seviye >= Ilerleme.YakalamaSeviyesi;
            Yaz(new Rect(r.x, y, 760, 26),
                yakalamaAcik ? "YAKALAMA ALETLERİ" : $"YAKALAMA ALETLERİ  (SEVİYE {Ilerleme.YakalamaSeviyesi}'TE AÇILIR)", 19, CrtSoluk, TextAnchor.MiddleLeft, _mono);
            y += 30;
            for (int i = 0; i < 5; i++)
                SecenekKarti(new Rect(r.x + i * (ke + 14f), y, ke, kartH), Slot.Yak((YakalamaAleti)i), yakalamaAcik);
        }

        void SecenekKarti(Rect r, Slot s, bool etkin)
        {
            bool mobil = MobilGorunum;
            bool yuklu = Array.Exists(_yukleme, y => y.Dolu && y.Yakalama == s.Yakalama && y.Alet == s.Alet);
            Kutu(r, yuklu ? new Color(0.14f, 0.24f, 0.17f, 0.90f) : new Color(0.05f, 0.11f, 0.08f, etkin ? 0.85f : 0.42f), 8f);
            Cerceve(r, yuklu ? (s.Yakalama ? Bakir : Kehribar) : new Color(0.28f, 0.52f, 0.34f, etkin ? 0.40f : 0.15f), 8f, yuklu ? 2.5f : 1.2f);

            // Sağ üst köşe: temiz (i) bilgi tuşu
            float infoD = mobil ? 40f : 28f;
            var info = new Rect(r.xMax - infoD - 8f, r.y + 8f, infoD, infoD);
            Daire(info.center, infoD * 0.5f, new Color(0.08f, 0.18f, 0.12f, 0.92f));
            Halka(info.center, infoD * 0.5f, CrtSoluk, 1.4f);
            Yaz(info, "i", mobil ? 20 : 17, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(info, false) || (OdakBurada(r) && OyunGirdisi.FotoBasti)) { _bilgiAlet = s; ses?.DefterAcildi(); return; }

            float ik = Mathf.Min(78f, r.height * 0.48f);
            Ikon(new Rect(r.x + (r.width - ik) * 0.5f, r.y + 18f, ik, ik), SlotIkon(s), etkin ? Color.white : new Color(1, 1, 1, 0.24f));
            Yaz(new Rect(r.x + 6, r.yMax - 44f, r.width - 12, 36f), Buyuk(s.Ad), 21, etkin ? CrtFosfor : CrtSoluk, TextAnchor.MiddleCenter, _baslik);
            if (Tik(r)) { if (etkin) YuklemeDegistir(s); else ses?.DonanimUyariCal(); }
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
                _kitapSayfa = 0;
                OfisOgesiAc(Sekme.Kitap);
                return;
            }

            var kapat = new Rect(kutu.xMax - 172, kutu.yMax - 76, 140, 52);
            Kutu(kapat, CrtCizgi, 6f);
            Yaz(kapat, "TAMAM", 22, CrtFosfor, TextAnchor.MiddleCenter, _mono);
            if (Tik(kapat)) _bilgiAlet = null;
            OdakOnceligi(kapat, 2);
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
                YakalamaAleti.CamFanus => "Madde tabanlı yaratıkları yakalamak için ön kancaya takılır. Yakına girip sağ alttaki tuşa basılı tutarak fanusu kapat.",
                YakalamaAleti.Gramofon => "Ses tabanlı yaratıkların yankısını kaydedip hapseder. Tuşa basılı tutarken robotu sabit tut.",
                YakalamaAleti.Termos => "Isı tabanlı yaratıkları içine çeker. Çekim dolduğunda bırakma penceresini kaçırmadan tuşu bırakıp kapağı kapat.",
                YakalamaAleti.Ayna => "Işık tabanlı yaratıkları kendi yansımalarına hapseder. Hedefe doğru tutup tuşa basılı tut (karanlıkta saklananlar için far gerekebilir).",
                _ => "Elektrik tabanlı yaratıkların yükünü şişede toplar. Tuşa basılı tut ama aşırı yüklenmeden zamanında bırak.",
            };
        }

        string _okunanPosta = "", _yanitPosta = "";
        float _postaKaydir, _yanitAni;
        bool _yanitDuyuldu;
        float _raporListeKaydir;

        void PostaSekmesi(Rect r)
        {
            var v = Ilerleme.V;
            bool mobilPosta = MobilGorunum;
            float le = Mathf.Min(mobilPosta ? 680f : 560f, r.width * 0.36f);
            Baslik(new Rect(r.x, r.y, le, 30), "GELEN KUTUSU");
            var listeAlan = new Rect(r.x, r.y + 44, le, r.height - 44);
            float icYuk = v.Gelen.Count * 106f;
            float maksKay = Mathf.Max(0f, icYuk - listeAlan.height);
            Kaydir(listeAlan, ref _postaKaydir, maksKay);
            float y = listeAlan.y - _postaKaydir;
            GUI.BeginClip(listeAlan);
            for (int i = v.Gelen.Count - 1; i >= 0; i--)
            {
                var e = Epostalar.Getir(v.Gelen[i]);
                if (e == null) continue;
                float ly = y - listeAlan.y;
                if (ly + 96f >= 0f && ly <= listeAlan.height)
                {
                    var srLokal = new Rect(0f, ly, le - 12f, 96f);
                    var srEkran = new Rect(listeAlan.x, y, le - 12f, 96f);
                    bool sec = _okunanPosta == e.Id;
                    Kutu(srLokal, sec ? CelikCizgi : CelikAcik, 14f);
                    bool okunmadi = !v.Okunan.Contains(e.Id);
                    if (okunmadi) Daire(new Vector2(srLokal.x + 22, srLokal.y + 30), 7f, Kehribar);
                    Yaz(new Rect(srLokal.x + 40, srLokal.y + 10, le - 72, 36), e.Kimden, 22, okunmadi ? Pirinc : Soluk, TextAnchor.MiddleLeft, _mono);
                    Yaz(new Rect(srLokal.x + 40, srLokal.y + 44, le - 72, 42), string.IsNullOrEmpty(e.Konu) ? "(konu yok)" : e.Konu, 28, Metin, TextAnchor.MiddleLeft, okunmadi ? _baslik : _govde);
                    bool postaTik = listeAlan.Contains(new Vector2(srEkran.center.x, Mathf.Clamp(srEkran.center.y, listeAlan.y, listeAlan.yMax))) && Tik(srEkran);
                    if (postaTik || (OdakBurada(srEkran) && !sec && Time.unscaledTime - _odakAni > 0.12f))
                    {
                        _okunanPosta = e.Id;
                        if (okunmadi) { v.Okunan.Add(e.Id); Ilerleme.Kaydet(); }
                    }
                }
                y += 106f;
            }
            GUI.EndClip();
            var okuma = new Rect(r.x + le + 40, r.y, r.width - le - 40, r.height);
            var p = Epostalar.Getir(_okunanPosta);
            if (p == null) { Yaz(okuma, "Okumak için bir e-posta seç.", 28, Soluk, TextAnchor.MiddleCenter, _govde); return; }
            Kutu(okuma, Kagit, 10f);
            Yaz(new Rect(okuma.x + 40, okuma.y + 30, okuma.width - 80, 34), "GÖNDEREN: " + p.Kimden, 22, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _mono);
            Yaz(new Rect(okuma.x + 40, okuma.y + 66, okuma.width - 80, 50), p.Konu, 36, Murekkep, TextAnchor.UpperLeft, _baslik);
            Kutu(new Rect(okuma.x + 40, okuma.y + 124, okuma.width - 80, 2), new Color(0, 0, 0, 0.15f));
            // Ekteki fotoğraf: sağda hafif eğik baskı, yazı sütunu ona göre daralır
            bool cevapli = p.Cevaplar != null && p.Cevaplar.Length >= 2;
            float metinEn = okuma.width - 80f, metinBoy = okuma.height - (cevapli ? 300f : 176f);
            var ek = p.Foto != null ? Gorsel(Epostalar.EkFoto(p)) : null;
            if (ek != null)
            {
                float pen = Mathf.Min(okuma.width * 0.40f, 400f), pb = pen * ek.height / ek.width;
                metinEn -= pen + 46f;
                var kart = new Rect(okuma.xMax - 46f - pen, okuma.y + 152f, pen, pb);
                var esk = GUI.matrix;
                GUIUtility.RotateAroundPivot(2.2f, kart.center * _s);
                Kutu(new Rect(kart.x - 8f, kart.y - 6f, kart.width + 24f, kart.height + 26f), new Color(0f, 0f, 0f, 0.22f), 4f);
                Kutu(Genislet(kart, 12f), new Color(0.975f, 0.965f, 0.935f), 3f);
                GUI.DrawTexture(kart, ek, ScaleMode.ScaleAndCrop, true);
                GUI.matrix = esk;
            }
            Yaz(new Rect(okuma.x + 40, okuma.y + 146, metinEn, metinBoy), p.Metin, 27, Murekkep, TextAnchor.UpperLeft, _mono, true);
            if (cevapli)
            {
                int cv = Epostalar.Cevap(p.Id);
                if (v.Cevaplanan.Contains(p.Id))
                {
                    var soluk = new Color(0.4f, 0.36f, 0.3f);
                    if (cv < 0) Yaz(new Rect(okuma.x + 40, okuma.yMax - 80, okuma.width - 80, 50), "yanıt gönderildi", 24, soluk, TextAnchor.MiddleLeft, _mono);
                    else
                    {
                        // Kısa yazışma: kendi yanıtın, biraz sonra karşılığı
                        float yb = mobilPosta ? 62f : 50f, yy = okuma.yMax - 30f - yb * 2f;
                        Kutu(new Rect(okuma.x + 40, yy - 12f, okuma.width - 80, 1.5f), new Color(0, 0, 0, 0.14f));
                        Yaz(new Rect(okuma.x + 40, yy, okuma.width - 80, yb), Dil.Birlestir("SEN:", p.Cevaplar[cv]), 23, soluk, TextAnchor.MiddleLeft, _mono);
                        float gecti = _yanitPosta == p.Id ? Time.unscaledTime - _yanitAni : 99f;
                        if (p.Karsilik != null && cv < p.Karsilik.Length && p.Karsilik[cv] != "")
                        {
                            if (gecti < 1.8f) Yaz(new Rect(okuma.x + 40, yy + yb, 200f, yb), new string('.', 1 + Mathf.FloorToInt(gecti * 3f) % 3), 26, soluk, TextAnchor.MiddleLeft, _mono);
                            else
                            {
                                if (!_yanitDuyuldu && _yanitPosta == p.Id) { _yanitDuyuldu = true; ses?.EpostaGeldi(); }
                                Yaz(new Rect(okuma.x + 40, yy + yb, okuma.width - 80, yb), p.Karsilik[cv], 24, Murekkep, TextAnchor.MiddleLeft, _mono, true);
                            }
                        }
                    }
                }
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
                            Epostalar.Cevapla(p, i);
                            _yanitPosta = p.Id;
                            _yanitAni = Time.unscaledTime;
                            _yanitDuyuldu = false;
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

            bool mobil = MobilGorunum;
            // Sol üstte sade deri üstü geri tuşu
            var geri = new Rect(x0, 20, mobil ? 260f : 198f, mobil ? 64f : 48f);
            Kutu(geri, new Color(0.08f, 0.06f, 0.04f, 0.84f), 10f);
            Cerceve(geri, Pirinc, 10f, 1.6f);
            Yaz(geri, "←  OFİSE DÖN", 22, Kagit, TextAnchor.MiddleCenter, _baslik);
            if (Tik(geri)) { OfisOgesiKapat(); return; }
            OdakOnceligi(geri, -1);
            int cevir = PadSekme();
            if (cevir != 0 && _kitap != null && _kitapSayfa + cevir >= 0 && _kitapSayfa + cevir < _kitap.Count) KitapSayfaAc(_kitapSayfa + cevir, ref _kitapKaydir);

            KitapIkiSayfaCiz(ref _kitapKaydir);
        }

        void KitapSayfaAc(int i, ref float kaydir)
        {
            _kitapSayfa = i;
            kaydir = 0f;
            ses?.DefterAcildi();
            if (_padGezinme && i < _kitapSatir.Length && _kitapSatir[i].width > 0f) _odak = _kitapSatir[i];
        }

        readonly Rect[] _kitapSatir = new Rect[12];
        static readonly string[] RomenRakam = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X", "XI", "XII" };

        // YaratikId sırasıyla. Her yaratıkta yok, bulan bulur
        static readonly string[] ElYazisi = { "ayaz dede", null, "vidasöken", null, "paspas", null, null, "şapkasız", "üst kat komşusu", "pilci" };

        /// <summary>1970'ler eski deri saha günlüğü: kutusuz, tablosuz, hikâye odaklı klasik kitap düzeni.</summary>
        void KitapIkiSayfaCiz(ref float kaydir)
        {
            if (_kitap == null || _kitap.Count == 0) return;
            _kitapSayfa = Mathf.Clamp(_kitapSayfa, 0, _kitap.Count - 1);
            var s = _kitap[_kitapSayfa];

            var solSayfa = new Rect(W * 0.088f, H * 0.125f, W * 0.392f, H * 0.755f);
            var sagSayfa = new Rect(W * 0.522f, H * 0.125f, W * 0.392f, H * 0.755f);

            // --- SOL SAYFA: ince fihrist kenarı + eski kitap bölüm açılışı
            float icEn = 196f;
            Yaz(new Rect(solSayfa.x, solSayfa.y + 4f, icEn, 24), "FİHRİST", 15, MurekkepSoluk, TextAnchor.MiddleLeft, _kitapFont);
            Kutu(new Rect(solSayfa.x, solSayfa.y + 32, icEn - 22, 1f), new Color(0.28f, 0.22f, 0.16f, 0.26f));

            for (int i = 0; i < _kitap.Count && i < 12; i++)
            {
                bool sec = _kitapSayfa == i;
                var sr = new Rect(solSayfa.x, solSayfa.y + 44 + i * 54f, icEn - 12, 46f);
                if (sec) Yaz(new Rect(sr.x, sr.y, 18, sr.height), "›", 24, MurekkepKirmizi, TextAnchor.MiddleLeft, _kitapBaslikFont);
                Yaz(new Rect(sr.x + 18, sr.y, sr.width - 18, sr.height), _kitap[i].Baslik, sec ? 23 : 20, sec ? MurekkepKirmizi : new Color32(72, 58, 44, 255), TextAnchor.MiddleLeft, sec ? _kitapBaslikFont : _kitapFont);
                _kitapSatir[i] = sr;
                if (Tik(sr) || (OdakBurada(sr) && !sec)) { _kitapSayfa = i; kaydir = 0f; ses?.DefterAcildi(); }
                if (sec) OdakOnceligi(sr, 1);
            }

            // İnce el çizimi dikey çizgi
            float vx = solSayfa.x + icEn + 6f;
            Kutu(new Rect(vx, solSayfa.y + 18, 1f, solSayfa.height - 36), new Color(0.28f, 0.22f, 0.16f, 0.18f));

            // Sol sayfa ana bölüm: Romen rakamı, büyük serif başlık, hikâyesel anlatı, altta sade temel iz özeti
            float px = vx + 26f;
            float pw = solSayfa.xMax - px - 8f;
            string romen = _kitapSayfa < RomenRakam.Length ? RomenRakam[_kitapSayfa] : (_kitapSayfa + 1).ToString();
            Yaz(new Rect(px, solSayfa.y + 12f, pw, 26), $"BÖLÜM {romen}", 16, MurekkepSoluk, TextAnchor.MiddleCenter, _kitapFont);
            Yaz(new Rect(px, solSayfa.y + 42f, pw, 62), s.Baslik, 46, Murekkep, TextAnchor.MiddleCenter, _kitapBaslikFont);
            Yaz(new Rect(px, solSayfa.y + 106f, pw, 24), "—  ✦  —", 18, new Color(0.58f, 0.17f, 0.13f, 0.65f), TextAnchor.MiddleCenter, _kitapFont);

            float y = solSayfa.y + 150f;
            if (!string.IsNullOrEmpty(s.Koken))
            {
                float kh = Yukseklik("“" + s.Koken + "”", 24, pw - 16f, _kitapFont);
                Yaz(new Rect(px + 8f, y, pw - 16f, kh + 14f), "“" + s.Koken + "”", 24, new Color32(58, 46, 34, 255), TextAnchor.UpperCenter, _kitapFont, true);
                y += kh + 42f;
            }

            if (_kitapSayfa < 10)
            {
                var yv = StillhouseKatalog.Getir((YaratikId)_kitapSayfa);
                // İnce kitap süs çizgisi — sade 3 enerji ve doğrudan yakalama aracı
                Kutu(new Rect(px + pw * 0.22f, y, pw * 0.56f, 1.2f), new Color(0.28f, 0.22f, 0.16f, 0.28f));
                y += 30f;

                var enerjiAdlari = new List<string>();
                for (int j = 0; j < yv.Enerjiler.Length; j++)
                {
                    var ej = yv.Enerjiler[j];
                    string ad = TurOyunu.EnerjiAdi(ej);
                    if (ej == Enerji.Isi && yv.Isi != IsiYonu.Yok)
                        ad += yv.Isi == IsiYonu.Soguk ? " (Soğuk)" : " (Sıcak)";
                    enerjiAdlari.Add(ad);
                }
                Yaz(new Rect(px, y, pw, 24), "Taşıdığı Enerjiler", 18, MurekkepSoluk, TextAnchor.MiddleCenter, _kitapFont);
                float eh = Yukseklik(string.Join("  ·  ", enerjiAdlari), 25, pw - 12f, _kitapFont);
                Yaz(new Rect(px + 6f, y + 28, pw - 12f, eh + 12f), string.Join("  ·  ", enerjiAdlari), 25, Murekkep, TextAnchor.UpperCenter, _kitapFont, true);
                y += eh + 68f;

                Yaz(new Rect(px, y, pw, 24), "Yakalama Aracı", 18, MurekkepSoluk, TextAnchor.MiddleCenter, _kitapFont);
                Yaz(new Rect(px, y + 28, pw, 44), TurOyunu.YakalamaAdi(yv.YakalamaAleti), 32, MurekkepKirmizi, TextAnchor.MiddleCenter, _kitapBaslikFont);

                // Oyuncunun kendi karesi sayfaya bantlanır
                var foto = FotoArsivi.KitapFotosu(_kitapSayfa);
                float bosluk = solSayfa.yMax - 20f - (y + 92f);
                bool fotoVar = foto != null && bosluk >= 110f;
                if (fotoVar)
                {
                    float fb = Mathf.Min(176f, bosluk - 18f), fe = fb * 1.5f;
                    if (fe > pw * 0.47f) { fe = pw * 0.47f; fb = fe / 1.5f; }
                    var kart = new Rect(px + 10f, y + 96f, fe + 16f, fb + 16f);
                    var esk = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-4f, kart.center * _s);
                    Kutu(new Rect(kart.x + 3f, kart.y + 5f, kart.width, kart.height), new Color(0f, 0f, 0f, 0.22f), 3f);
                    Kutu(kart, new Color(0.95f, 0.93f, 0.88f), 2f);
                    GUI.DrawTexture(new Rect(kart.x + 8f, kart.y + 8f, fe, fb), foto, ScaleMode.ScaleAndCrop, false);
                    Kutu(new Rect(kart.center.x - 38f, kart.y - 11f, 76f, 24f), new Color(0.80f, 0.72f, 0.52f, 0.62f), 1f);   // bant
                    GUI.matrix = esk;
                }

                // 7 numaralı masa boşaldıktan sonra bazı sayfalarda el yazısı belirir (kimin yazdığı söylenmez)
                var iv = Ilerleme.V;
                if (iv.Op7Yakinlik >= 1 && iv.Gelen.Contains("op7_yok") && ElYazisi[_kitapSayfa] != null)
                {
                    var er = fotoVar ? new Rect(px + pw * 0.53f, y + 112f, pw * 0.45f, 130f) : new Rect(px + pw * 0.30f, solSayfa.yMax - 148f, pw * 0.66f, 56f);
                    var eski = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-5f, er.center * _s);
                    Yaz(er, "<i>" + ElYazisi[_kitapSayfa] + "</i>", 30, new Color(0.16f, 0.22f, 0.42f, 0.82f), TextAnchor.MiddleCenter, _elFont ?? _kitapFont, fotoVar);
                    GUI.matrix = eski;
                }
            }

            // --- SAĞ SAYFA: bölüm başlığı ve kutu olmadan tek tip akan hikâyesel saha günlüğü
            var ic = new Rect(sagSayfa.x + 14f, sagSayfa.y + 22f, sagSayfa.width - 28f, sagSayfa.height - 78f);
            GUI.BeginClip(ic);
            float ky = -kaydir;
            var satirlar = s.Metin.Split('\n');
            foreach (var ham in satirlar)
            {
                string t = ham.Trim();
                if (t.Length == 0) continue;
                if (t.StartsWith("•")) t = t.Substring(1).Trim();
                float mh = Yukseklik(t, 24, ic.width - 10f, _kitapFont);
                Yaz(new Rect(0, ky, ic.width - 10f, mh + 12f), t, 24, Murekkep, TextAnchor.UpperLeft, _kitapFont, true);
                ky += mh + 26f;
            }
            float toplam = ky + kaydir;
            GUI.EndClip();
            Kaydir(ic, ref kaydir, toplam - ic.height + 24f);

            // Alt klasik kitap sayfa numarası + ince sayfa çevirme
            bool mobil = MobilGorunum;
            float navH = mobil ? 48f : 32f;
            float navY = sagSayfa.yMax - (mobil ? 46f : 38f);
            Yaz(new Rect(sagSayfa.x, navY, sagSayfa.width, navH), $"—  {_kitapSayfa + 1}  —", 19, MurekkepSoluk, TextAnchor.MiddleCenter, _kitapFont);
            if (_kitapSayfa > 0)
            {
                var onc = new Rect(sagSayfa.x + 8f, navY, mobil ? 200f : 150f, navH);
                Yaz(onc, "‹  Önceki", 19, MurekkepSoluk, TextAnchor.MiddleLeft, _kitapFont);
                if (Tik(onc, false)) { _kitapSayfa--; kaydir = 0f; ses?.DefterAcildi(); }
            }
            if (_kitapSayfa < _kitap.Count - 1)
            {
                var son = new Rect(sagSayfa.xMax - (mobil ? 208f : 158f), navY, mobil ? 200f : 150f, navH);
                Yaz(son, "Sonraki  ›", 19, MurekkepSoluk, TextAnchor.MiddleRight, _kitapFont);
                if (Tik(son, false)) { _kitapSayfa++; kaydir = 0f; ses?.DefterAcildi(); }
            }
        }

        /// <summary>Parmakla sürükleyerek dikey kaydırma (sürüklenen dokunuş tık sayılmaz).</summary>
        void Kaydir(Rect r, ref float deger, float maks)
        {
            maks = Mathf.Max(0f, maks);
            GezinmeKaydir(r, ref deger, maks);
            deger = Mathf.Clamp(deger, 0f, maks);   // içerik kısalınca boş sayfada kalmaz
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
            // İki çekmece: iş raporları ve robotun altına takılıp gelen eşyalar
            float cen = MobilGorunum ? 420f : 320f, cboy = MobilGorunum ? 58f : 42f;
            if (PadSekme() != 0) { _raporEsya = !_raporEsya; _odakVar = false; ses?.CemberSecildi(); }
            void Cekmece(Rect cr, string ad, bool esya)
            {
                bool acik = _raporEsya == esya;
                Yaz(cr, ad, 22, acik ? Kehribar : Soluk, TextAnchor.MiddleLeft, _mono);
                Kutu(new Rect(cr.x, cr.yMax, cr.width, acik ? 3f : 1.5f), acik ? Kehribar : new Color(1f, 1f, 1f, 0.10f));
                if (Tik(cr) && !acik) { _raporEsya = esya; ses?.CemberSecildi(); }
            }
            Cekmece(new Rect(r.x, r.y - 8f, cen, cboy), $"RAPORLAR ({v.Raporlar.Count})", false);
            Cekmece(new Rect(r.x + cen + 26f, r.y - 8f, cen + 60f, cboy), $"BULUNAN EŞYALAR ({v.Esyalar.Count}/{Esyalar.Hepsi.Length})", true);
            r.yMin += cboy - 22f;
            if (_raporEsya) { EsyaDolabi(new Rect(r.x, r.y + 34f, r.width, r.height - 34f)); return; }
            if (v.Raporlar.Count == 0) { Yaz(r, "Henüz arşivlenmiş rapor yok. İlk görevini tamamla.", 30, Soluk, TextAnchor.MiddleCenter); return; }
            var listeAlan = new Rect(r.x, r.y + 50, r.width, r.height - 50);
            float maksKay = Mathf.Max(0f, v.Raporlar.Count * 108f - listeAlan.height);
            Kaydir(listeAlan, ref _raporListeKaydir, maksKay);
            float y = listeAlan.y - _raporListeKaydir;
            GUI.BeginClip(listeAlan);
            // En yeni rapor index 0'da olduğu için baştan sona sırala
            for (int i = 0; i < v.Raporlar.Count; i++)
            {
                var rp = v.Raporlar[i];
                float ly = y - listeAlan.y;
                if (ly + 96f >= 0f && ly <= listeAlan.height)
                {
                    var srLokal = new Rect(0f, ly, r.width - 14f, 96f);
                    var srEkran = new Rect(listeAlan.x, y, r.width - 14f, 96f);
                    Kutu(srLokal, new Color(0.93f, 0.90f, 0.84f, 0.96f), 10f);
                    Kutu(new Rect(srLokal.x, srLokal.y, 7, srLokal.height), rp.Dogru ? Yesil : Bakir, 3f);
                    Yaz(new Rect(srLokal.x + 28, srLokal.y + 12, 420, 40), $"Görev #{rp.IsNo:00}  ·  {rp.Adres}", 29, Murekkep, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(srLokal.x + 28, srLokal.y + 52, 460, 30), rp.Tarih, 20, new Color(0.42f, 0.37f, 0.30f), TextAnchor.MiddleLeft, _mono);
                    string tes = rp.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)rp.Teshis).Ad : "Teşhis yok";
                    Yaz(new Rect(srLokal.x + 520, srLokal.y, 320, srLokal.height), tes, 28, Murekkep, TextAnchor.MiddleLeft, _baslik);
                    var damga = new Rect(srLokal.x + 860, srLokal.y + 24, 148, 48);
                    Cerceve(damga, rp.Dogru ? new Color(0.18f, 0.48f, 0.30f) : Bakir, 8f, 2.5f);
                    Yaz(damga, DamgaYazisi(rp), rp.Teshis < 0 ? 18 : 22, rp.Dogru ? new Color(0.18f, 0.48f, 0.30f) : Bakir, TextAnchor.MiddleCenter, _mono);
                    Yaz(new Rect(srLokal.xMax - 230, srLokal.y, 204, srLokal.height), (rp.Net >= 0 ? "+" : "") + rp.Net + " SK", 30, rp.Net >= 0 ? new Color(0.55f, 0.36f, 0.08f) : Bakir, TextAnchor.MiddleRight, _mono);
                    if (Tik(srEkran)) { GUI.EndClip(); RaporGoster(rp, true); return; }
                }
                y += 108f;
            }
            GUI.EndClip();
        }

        // 8 farklı robot yükseltmesi (tam 2x4 düzenli ızgara) + 3B robot üstündeki konumları
        static readonly (string id, string parca, string ad, string aciklama, int fiyat, Vector3 ofset)[] MarketOgeleri =
        {
            ("batarya",  "Batarya", "Uzun Ömürlü Batarya", "Robot sahada belirgin biçimde daha uzun kalır, yeni pil için portal açmaya daha az gerek duyarsın.", Ilerleme.ParcaFiyati["batarya"], new Vector3(-0.062f, 0.021f, -0.070f)),
            ("sessiz",   "Dişli",   "Sessiz Dişli Takımı", "Motor sesi çok daha kısa mesafeden duyulur. Sese duyarlı yaratıklar seni geç fark eder.", Ilerleme.ParcaFiyati["sessiz"], new Vector3(0.146f, -0.089f, 0.039f)),
            ("far",      "Far",     "Güçlü Halojen Far",   "Hüzme belirgin biçimde genişler ve odanın daha uzağına ulaşır. Prizma izleri de daha uzaktan seçilir.", Ilerleme.ParcaFiyati["far"], new Vector3(-0.058f, -0.030f, 0.087f)),
            ("tampon",   "Tampon",  "Zırhlı Ön Tampon",    "Robot bir yaratık darbesine daha dayanır, hemen bozulmaz.", Ilerleme.ParcaFiyati["tampon"], new Vector3(0.055f, -0.070f, 0.110f)),
            ("kapak",    "Kanca",   "Yalıtımlı Kapak",     "Yakalama aletlerinde kapanma penceresi uzar, kaçırma riski azalır.", Ilerleme.ParcaFiyati["kapak"], new Vector3(0.0f, -0.074f, 0.154f)),
            ("lens",     "Kamera",  "Telefoto Lens",       "Yaratık fotoğrafları çok daha fazla kredi (35–60 SK) kazandırır. Film robotun içindedir, robot dönmezse ödenmez.", Ilerleme.ParcaFiyati["lens"], new Vector3(0.0f, 0.067f, -0.008f)),
            ("tuz_kese", "Kese",    "Büyük Tuz Kesesi",    "Tuz aleti 3 yerine 5 kez dökülebilir.", Ilerleme.ParcaFiyati["tuz_kese"], new Vector3(0.095f, -0.016f, -0.050f)),
            ("anten",    "Anten",   "Güçlü Sinyal Anteni", "Sinyal kulelerinin kapsama alanını genişletir, uzak odalarda bağlantı daha geç zayıflar.", Ilerleme.ParcaFiyati["anten"], new Vector3(0.072f, 0.133f, -0.111f)),
        };

        // Saha aletlerinin yükseltmeleri: her alet ayrı geliştirilir
        static readonly (string id, string parca, string ad, string aciklama, int fiyat, Slot alet)[] EkipmanOgeleri =
        {
            ("mum_uzun",     "Mum",     "Uzun Fitilli Mum",      "Mum 85 saniye yerine 150 saniye yanar.", 90, Slot.Tur(TurAleti.Mum)),
            ("ampul_parlak", "Ampul",   "Parlak Telli Ampul",    "Ampul daha parlak yanar, ışığı uzaktan seçilir ve daha geç söner.", 80, Slot.Tur(TurAleti.Ampul)),
            ("diyapazon_gumus", "Diyapazon", "Gümüş Diyapazon",   "Çınlaması daha uzun sürer ve daha uzaktan izlenir. Yaratığa yaklaşmadan dinlersin.", 90, Slot.Tur(TurAleti.Diyapazon)),
            ("hiz_fanus",    "Fanus",   "Yaylı Fanus Kapağı",    "Cam fanus daha çabuk kapanır, tuşu daha kısa basılı tutarsın.", 110, Slot.Yak(YakalamaAleti.CamFanus)),
            ("hiz_gramofon", "Gramofon","Hızlı Kayıt İğnesi",    "Gramofon sesi daha çabuk kaydeder, tuşu daha kısa basılı tutarsın.", 110, Slot.Yak(YakalamaAleti.Gramofon)),
            ("hiz_termos",   "Termos",  "Geniş Ağızlı Termos",   "Termos daha hızlı çeker, tuşu daha kısa basılı tutarsın.", 110, Slot.Yak(YakalamaAleti.Termos)),
            ("hiz_ayna",     "Ayna",    "Gümüş Sırlı Ayna",      "Ayna yansımayı daha çabuk hapseder, tuşu daha kısa basılı tutarsın.", 110, Slot.Yak(YakalamaAleti.Ayna)),
            ("hiz_leyden",   "Leyden",  "Kalın Folyolu Şişe",    "Leyden şişesi yükü daha çabuk toplar, tuşu daha kısa basılı tutarsın.", 110, Slot.Yak(YakalamaAleti.LeydenSisesi)),
        };

        int _marketSecim;
        Rect _marketAl;
        bool _marketEkipman;

        void MarketEkrani(float x0, float sx)
        {
            var v = Ilerleme.V;
            bool mobil = MobilGorunum;
            var marketGeri = new Rect(x0, mobil ? 124f : 114f, mobil ? 264f : 210f, mobil ? 66f : 52f);
            if (Tus(marketGeri, "←  OFİSE DÖN", false, true, 24)) { OfisOgesiKapat(); return; }
            OdakOnceligi(marketGeri, -1);
            if (PadSekme() != 0) { _marketEkipman = !_marketEkipman; _marketSecim = 0; _odakVar = false; _odakHafiza.Remove(_gezBaglam); ses?.CemberSecildi(); }
            Yaz(new Rect(x0, mobil ? 208f : 182f, 520, 48), "MARKET", 38, Pirinc, TextAnchor.MiddleLeft, _baslik);

            // 3B robot üstünde sade noktalar (yalnız seçili parçanın etiketi çıkar, robotun üstü yazıya boğulmaz!)
            for (int i = 0; i < MarketOgeleri.Length && !_marketEkipman; i++)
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
                    var et = new Rect(p.x + 18f, p.y - 22f, mobil ? 174f : 134f, mobil ? 48f : 38f);
                    Kutu(et, new Color(0.05f, 0.07f, 0.08f, 0.92f), 22f);
                    Cerceve(et, c, 22f, 2f);
                    Yaz(et, u.parca, 20, c, TextAnchor.MiddleCenter, _baslik);
                }
                if (Tik(new Rect(p.x - 36f, p.y - 36f, 72f, 72f), false)) { _marketSecim = i; ses?.CemberSecildi(); }
            }

            // Sağda tek sade odak kartı + üstte ince parça sekmeleri (karmaşa yok!)
            float sagX = W * 0.51f;
            float sagW = sx - sagX;
            var panel = new Rect(sagX, mobil ? 136f : 178f, sagW, mobil ? 856f : 690f);
            Kutu(panel, new Color(0.052f, 0.070f, 0.080f, 1f), 20f);   // opak: arkadaki raf ve eşyalar yazının altından görünmez
            Cerceve(panel, PirincSoluk, 20f, 1.8f);

            // İnce parça sekmeleri (tek satırda 4 + 4 ferah hap)
            // Üstte iki bölüm: robotun kendisi ve taşıdığı aletler
            float bolH = mobil ? 66f : 50f, bolW = (panel.width - 60f - 12f) * 0.5f;
            void Bolum(Rect br, string ad, bool ekipman)
            {
                bool acik = _marketEkipman == ekipman;
                Yaz(br, ad, 23, acik ? Kehribar : Soluk, TextAnchor.MiddleCenter, _baslik);
                Kutu(new Rect(br.x, br.yMax - 3f, br.width, acik ? 3f : 1.5f), acik ? Kehribar : new Color(1, 1, 1, 0.10f));
                if (Tik(br, false) && !acik) { _marketEkipman = ekipman; _marketSecim = 0; ses?.CemberSecildi(); }
            }
            Bolum(new Rect(panel.x + 30f, panel.y + 18f, bolW, bolH), "ROBOT", false);
            Bolum(new Rect(panel.x + 42f + bolW, panel.y + 18f, bolW, bolH), "EKİPMAN GELİŞTİRME", true);

            float px = panel.x + 30f, py = panel.y + 18f + bolH + 18f;
            float pw = (panel.width - 60f - 30f) / 4f;
            float ph = mobil ? 64f : 48f;
            float pAdim = mobil ? 76f : 58f;
            int adet = _marketEkipman ? EkipmanOgeleri.Length : MarketOgeleri.Length;
            for (int i = 0; i < adet; i++)
            {
                string parca = _marketEkipman ? EkipmanOgeleri[i].parca : MarketOgeleri[i].parca;
                bool sec = _marketSecim == i;
                bool takili = Ilerleme.Var(_marketEkipman ? EkipmanOgeleri[i].id : MarketOgeleri[i].id);
                var tr = new Rect(px + (i % 4) * (pw + 10f), py + (i / 4) * pAdim, pw, ph);
                Kutu(tr, sec ? Kehribar : new Color(1, 1, 1, 0.05f), ph * 0.5f);
                if (!sec && takili) Cerceve(tr, Yesil, ph * 0.5f, 1.5f);
                Yaz(tr, parca, 21, sec ? Celik : (takili ? Yesil : Metin), TextAnchor.MiddleCenter, _baslik);
                bool parcaTik = Tik(tr);
                if (sec) OdakOnceligi(tr, 1);
                if (parcaTik && sec && _padGezinme && _marketAl.width > 0f) OdakSec(_marketAl);   // kumanda: A satın alma tuşuna götürür
                else if (parcaTik || (OdakBurada(tr) && !sec)) { _marketSecim = i; ses?.CemberSecildi(); }
            }
            _marketAl = default;

            float ayirY = py + pAdim * 2f + 16f;
            Kutu(new Rect(panel.x + 30, ayirY, panel.width - 60, 1.5f), new Color(1, 1, 1, 0.10f));

            // Tek büyük odaklı parça açıklaması
            int si = Mathf.Clamp(_marketSecim, 0, adet - 1);
            var alet = _marketEkipman ? EkipmanOgeleri[si].alet : default;
            (string id, string parca, string ad, string aciklama, int fiyat) s = _marketEkipman
                ? (EkipmanOgeleri[si].id, EkipmanOgeleri[si].parca, EkipmanOgeleri[si].ad, EkipmanOgeleri[si].aciklama, EkipmanOgeleri[si].fiyat)
                : (MarketOgeleri[si].id, MarketOgeleri[si].parca, MarketOgeleri[si].ad, MarketOgeleri[si].aciklama, MarketOgeleri[si].fiyat);
            bool kilitli = alet.Dolu && alet.Yakalama && Ilerleme.Seviye < Ilerleme.YakalamaSeviyesi;
            if (alet.Dolu) Ikon(new Rect(panel.xMax - 122f, ayirY + 26f, 88f, 88f), SlotIkon(alet));
            bool var_ = Ilerleme.Var(s.id);
            Yaz(new Rect(panel.x + 34, ayirY + 24f, panel.width - 68, 32), Buyuk(s.parca) + " YÜKSELTMESİ", 19, Pirinc, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(panel.x + 34, ayirY + 60f, panel.width - 68, 58), s.ad, 44, Metin, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(panel.x + 34, ayirY + 138f, panel.width - 68, 190), s.aciklama, 27, new Color(0.84f, 0.85f, 0.82f), TextAnchor.UpperLeft, _govde, true);

            if (!_marketEkipman)
                Yaz(new Rect(panel.x + 360f, panel.yMax - (var_ ? (mobil ? 98f : 95f) : (mobil ? 186f : 166f)), panel.width - 394f, 42f),
                    $"Robot bozulursa sigortaya +{Ilerleme.ParcaSigortasi(s.id)} SK", 21, Soluk, TextAnchor.MiddleRight, _govde);
            if (var_)
            {
                var tk = new Rect(panel.x + 34, panel.yMax - (mobil ? 116f : 108f), 250, mobil ? 78f : 68f);
                Cerceve(tk, Yesil, 12f, 2.5f);
                Yaz(tk, _marketEkipman ? "✓  ALINDI" : "✓  TAKILI", 28, Yesil, TextAnchor.MiddleCenter, _mono);
            }
            else
            {
                KrediSimge(new Vector2(panel.x + 50, panel.yMax - (mobil ? 166f : 146f)), 14f, Kehribar);
                Yaz(new Rect(panel.x + 76, panel.yMax - (mobil ? 186f : 166f), 280, 42), $"{s.fiyat} SK", 34, Kehribar, TextAnchor.MiddleLeft, _mono);
                string almaYazi = kilitli ? $"SEVİYE {Ilerleme.YakalamaSeviyesi}'DE AÇILIR" : v.Para < s.fiyat ? $"YETERSİZ KREDİ ({v.Para} / {s.fiyat} SK)" : _marketEkipman ? "SATIN AL" : "SATIN AL VE ROBOTA TAK";
                var alR = new Rect(panel.x + 34, panel.yMax - (mobil ? 118f : 104f), panel.width - 68, mobil ? 88f : 72f);
                if (!kilitli && v.Para >= s.fiyat) _marketAl = alR;
                bool satinAl = Tus(alR, almaYazi, true, !kilitli && v.Para >= s.fiyat, 28);
                OdakOnceligi(alR, 0);
                if (satinAl)
                {
                    v.Para -= s.fiyat;
                    v.Yukseltmeler.Add(s.id);
                    Ilerleme.Kaydet();
                    ses?.RaporDamgaCal();
                    Toast(s.ad + (_marketEkipman ? " ekipmanına eklendi." : " robota takıldı."));
                }
            }
        }

        void DilDegistir()
        {
            Dil.Ingilizce = !Dil.Ingilizce;
            _kitap = SahaKitabi.Sayfalar(varliklar.sahaKitabi);
            _sigdir.Clear();
            ses?.DefterAcildi();
        }

        void SesKaydiriciCiz(Rect r, string sahipId)
        {
            bool mobil = MobilGorunum;
            // Sol tarafta tek tık sessize alma, ortada sürüklenebilir ses barı, sağda canlı yüzde
            float sbW = mobil ? 156f : 118f;
            float sbH = mobil ? 58f : 46f;
            var sessizBtn = new Rect(r.x, r.y + (r.height - sbH) * 0.5f, sbW, sbH);
            bool kapali = AudioListener.volume <= 0.01f;
            Kutu(sessizBtn, kapali ? new Color(0.58f, 0.22f, 0.16f, 0.85f) : CelikAcik, 12f);
            Cerceve(sessizBtn, kapali ? Bakir : PirincSoluk, 12f, 1.5f);
            Yaz(sessizBtn, kapali ? "SESSİZ" : "SES AÇIK", 18, Metin, TextAnchor.MiddleCenter, _mono);
            if (Tik(sessizBtn)) { AudioListener.volume = kapali ? 0.80f : 0f; PlayerPrefs.SetFloat("stillhouse_ses", AudioListener.volume); PlayerPrefs.Save(); }

            float sagPctW = mobil ? 102f : 90f;
            var track = new Rect(r.x + sbW + 24f, r.y + r.height * 0.5f - 7f, r.width - sbW - sagPctW - 36f, 14f);
            var hit = new Rect(track.x - 18f, r.y, track.width + 36f, r.height);
            var p = Sahibi(sahipId) ?? Yakala(hit, sahipId);
            if (p != null)
            {
                AudioListener.volume = Mathf.Clamp01((p.Simdi.x - track.x) / Mathf.Max(1f, track.width));
                if (p.Bitti) { PlayerPrefs.SetFloat("stillhouse_ses", AudioListener.volume); PlayerPrefs.Save(); }
            }
            // Kumanda: kaydırıcı seçiliyken sağ/sol sesi %5 değiştirir; en uçtayken sola basmak SESSİZ tuşuna geçer
            if (_girdi)
            {
                OdakKaydet(hit, true);
                int adim = OdakKaydiriciAdimi(hit);
                float v0 = AudioListener.volume;
                if (adim < 0 && v0 <= 0.001f) OdakTasi(new Vector2Int(-1, 0));
                else if (adim != 0)
                {
                    AudioListener.volume = Mathf.Clamp01(Mathf.Round((v0 + adim * 0.05f) * 20f) / 20f);
                    PlayerPrefs.SetFloat("stillhouse_ses", AudioListener.volume);
                    PlayerPrefs.Save();
                }
            }
            float val = Mathf.Clamp01(AudioListener.volume);
            Kutu(track, new Color(1, 1, 1, 0.14f), 7f);
            Kutu(new Rect(track.x, track.y, track.width * val, track.height), Kehribar, 7f);
            var dugmeM = new Vector2(track.x + track.width * val, track.center.y);
            Daire(dugmeM, mobil ? 22f : 18f, Kehribar);
            Halka(dugmeM, mobil ? 22f : 18f, Metin, 2.5f);
            Daire(dugmeM, 6f, Celik);

            Yaz(new Rect(r.xMax - sagPctW, r.y, sagPctW, r.height), $"%{Mathf.RoundToInt(val * 100f)}", 26, Kehribar, TextAnchor.MiddleRight, _mono);
        }

        // ------------------------------------------------------------ ayarlar katmanı (ses kaydırıcısı + test/seviye seçici + bağlantı)
        void AyarlarKatmani()
        {
            bool mobil = MobilGorunum;
            var r = KatmanKutusu(mobil ? 1600f : 1120f, mobil ? 800f : 730f, "Ayarlar");
            float x = r.x + 44f, w = r.width - 88f, y = r.y + (mobil ? 108f : 96f);

            // 1) Sürüklenebilir Ses Seviyesi Çubuğu
            float dilEn = mobil ? 330f : 236f;
            Baslik(new Rect(x, y, 500, 28), "SES SEVİYESİ", 20);
            Baslik(new Rect(x + w - dilEn, y, dilEn, 28), "DİL  ·  LANGUAGE", 20);
            y += mobil ? 32f : 28f;
            SesKaydiriciCiz(new Rect(x, y, w - dilEn - 44f, mobil ? 64f : 56f), "ayarlar_ses");
            if (Tus(new Rect(x + w - dilEn, y + 2f, dilEn, mobil ? 62f : 52f), Dil.Hazir(Dil.Ingilizce ? "ENGLISH  ›" : "TÜRKÇE  ›"), false, true, 21)) DilDegistir();

            float bH = mobil ? 66f : 52f;

            // 2) Test ve Seviye Seçimi (gerçek kayıt otomatik yedeklenir, tek tıkla geri dönülebilir)
            y += mobil ? 92f : 84f;
            string testBaslik = Ilerleme.TestModunda
                ? $"TEST VE SEVİYE SEÇİMİ  ·  ŞU AN S{Ilerleme.Seviye} (TEST MODU)"
                : $"TEST VE SEVİYE SEÇİMİ  ·  ŞU AN S{Ilerleme.Seviye}";
            Baslik(new Rect(x, y, w, 28), testBaslik, 20);
            y += 28f;
            Yaz(new Rect(x, y, w, 30), "İstediğin aşamaya atlayıp test et. Gerçek kaydın korunur, istediğin zaman geri dönebilirsin.", 19, Soluk, TextAnchor.MiddleLeft, _govde);
            y += mobil ? 36f : 32f;

            void SeviyeyeGec(string ad, int sev, bool tasma, bool sonsuz, bool egitim = false)
            {
                Ilerleme.TestSeviyesiSec(sev, tasma, sonsuz, egitim);
                _ofisEgitimAdim = egitim ? 0 : 3;
                _katman = Katman.Yok;
                if (tur.Aktif) tur.Iptal();
                OfiseGec();
                Toast($"Test modu: {ad} yüklendi.");
            }

            float uclu = (w - 32f) / 3f;
            float sH = mobil ? 64f : 50f;
            float sAdim = mobil ? 74f : 58f;
            if (Tus(new Rect(x, y, uclu, sH), "S1 · EĞİTİM", false, true, 20)) { SeviyeyeGec("S1 Eğitim", 1, false, false, true); return; }
            if (Tus(new Rect(x + uclu + 16f, y, uclu, sH), "S1 · TESPİT", false, true, 20)) { SeviyeyeGec("S1 Tespit", 1, false, false); return; }
            if (Tus(new Rect(x + (uclu + 16f) * 2f, y, uclu, sH), "S3 · YAKALAMA", false, true, 20)) { SeviyeyeGec("S3 Yakalama", 3, false, false); return; }
            y += sAdim;
            if (Tus(new Rect(x, y, uclu, sH), "S6 · TAŞMA", false, true, 20)) { SeviyeyeGec("S6 Taşma", 6, true, false); return; }
            if (Tus(new Rect(x + uclu + 16f, y, uclu, sH), "S9 · SON İŞ", false, true, 20)) { SeviyeyeGec("S9 Son İş", 9, true, false); return; }
            if (Tus(new Rect(x + (uclu + 16f) * 2f, y, uclu, sH), "S10 · SONSUZ", false, true, 20)) { SeviyeyeGec("S10 Sonsuz", 10, true, true); return; }
            y += sAdim + 2f;
            // Günlük her turda kendiliğinden tutulur, bu tuş yalnız bilgisayarda videoyu da ekler
            bool goruntu = TurKaydi.GoruntuUygun && Ilerleme.GoruntuKaydi;
            if (Tus(new Rect(x, y, uclu, bH), goruntu ? "GÖRÜNTÜ KAYDI: AÇIK" : "GÖRÜNTÜ KAYDI: KAPALI", goruntu, TurKaydi.GoruntuUygun, 18))
            {
                Ilerleme.GoruntuKaydi = !goruntu;
                Toast(Ilerleme.GoruntuKaydi ? "Sonraki turun videosu da kaydedilecek (dakikada yaklaşık 30 MB)." : "Video kaydı kapatıldı. Tur günlüğü yine tutulur.");
            }
            if (Tus(new Rect(x + uclu + 16f, y, uclu, bH), "GERÇEK KAYDA DÖN", Ilerleme.TestModunda, Ilerleme.TestModunda, 18))
            {
                if (Ilerleme.GercekKaydaDon())
                {
                    _katman = Katman.Yok;
                    if (tur.Aktif) tur.Iptal();
                    OfiseGec();
                    Toast($"Gerçek kaydına dönüldü (S{Ilerleme.Seviye}).");
                    return;
                }
            }
            if (Tus(new Rect(x + (uclu + 16f) * 2f, y, uclu, bH), "SIFIRDAN BAŞLA", false, true, 18))
                Onayla("Tüm ilerleme sıfırlansın mı?", "Para, seviye, raporlar ve yedek silinir, oyun açılış hikâyesinden en baştan başlar.", "SIFIRLA", () =>
                {
                    Ilerleme.Sifirla();
                    PlayerPrefs.DeleteKey("stillhouse_kule_sayisi");
                    PlayerPrefs.Save();
                    Epostalar.Dagit();
                    _ofisEgitimAdim = 0;
                    _ofisIpucuGizle = false;
                    _katman = Katman.Yok;
                    if (tur.Aktif) tur.Iptal();
                    TanitimiBaslat();
                    Toast("Oyun sıfırdan başlatıldı.");
                });

            // 3) Robot ve Bağlantı
            y += bH + (mobil ? 22f : 20f);
            Baslik(new Rect(x, y, 500, 28), "ROBOT VE BAĞLANTI", 20);
            y += mobil ? 32f : 28f;
            string durum = _mod == KaynakModu.Robot
                ? (RobotBagli ? (!string.IsNullOrEmpty(_panel.Status?.ag) ? $"Saha robotu '{_panel.Status.ag}' ağına bağlı. Harita her turda anlık çıkarılır." : "Saha robotu bağlı. Harita her turda anlık çıkarılır.") : "Saha robotuyla bağlantı kesildi.")
                : _mod == KaynakModu.Simulasyon
                    ? "Şu an 3B Simülasyon Ev modundasın — gerçek robot olmadan özgürce test edebilirsin."
                    : "Şu an Kayıtlı Oda modundasın — gerçek robot bağlı değil.";
            Yaz(new Rect(x, y, w, 32), durum, 19, Soluk, TextAnchor.MiddleLeft, _govde);
            y += mobil ? 42f : 38f;
            float rH = mobil ? 68f : 54f;
            if (Tus(new Rect(x, y, uclu, rH), "BAĞLANTI EKRANI", false, true, 20)) { _katman = Katman.Yok; BaglantiyaDon(); }
            if (Tus(new Rect(x + uclu + 16f, y, uclu, rH), "WI-FI AYARLARI", false, RobotBagli, 20)) { _katman = Katman.Wifi; WifiYenile(); }
            if (Tus(new Rect(x + (uclu + 16f) * 2f, y, uclu, rH), "ROBOTU KAPAT", false, RobotBagli, 20))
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

            bool mobil = MobilGorunum;
            // Sol üstte geri tuşu
            var geri = new Rect(x0, 20, mobil ? 260f : 198f, mobil ? 64f : 48f);
            Kutu(geri, new Color(0.08f, 0.06f, 0.04f, 0.82f), 10f);
            Cerceve(geri, Pirinc, 10f, 1.6f);
            Yaz(geri, "←  OFİSE DÖN", 22, Kagit, TextAnchor.MiddleCenter, _baslik);
            if (Tik(geri)) { OfisOgesiKapat(); return; }
            OdakOnceligi(geri, -1);

            // Üst koyu şerit (mandal tam ortada %50'de — sol ve sağa tam oturur!)
            Yaz(new Rect(W * 0.220f, H * 0.278f, W * 0.24f, 44), "STILLHOUSE INC.", 34, Kagit, TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(W * 0.220f, H * 0.314f, W * 0.24f, 28), "PERSONEL KİMLİĞİ", 17, Pirinc, TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(W * 0.560f, H * 0.286f, W * 0.22f, 48), "NO: OP-08", 34, Pirinc, TextAnchor.MiddleRight, _mono);

            // Sol gömme çerçeve içine vesikalık + ıslak damga
            var foto = new Rect(W * 0.236f, H * 0.425f, W * 0.168f, H * 0.382f);
            var yuz = Gorsel("vesikalik");
            if (yuz != null) GUI.DrawTexture(new Rect(foto.x + 12, foto.y + 14, foto.width - 24, foto.height - 28), yuz, ScaleMode.ScaleAndCrop, true);
            else if (varliklar.poster != null)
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
                "DOĞRU TEŞHİS|" + dogru + (v.Raporlar.Count > 0 ? (Dil.Ingilizce ? $"  ({100 * dogru / v.Raporlar.Count}%)" : $"  (%{100 * dogru / v.Raporlar.Count})") : "  (—)"),
                "FOTOĞRAF|" + v.ToplamFoto + " arşiv karesi",
                "SİGORTA PRİMİ|" + Ilerleme.SigortaPrimi + " SK" + (Ilerleme.DenemeSuresi ? "  (deneme süresi)" : ""),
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
        Rect _vitesRect;
        int _seciliSlot;
        static readonly float BakisDeneme = float.TryParse(ARaki.AR.Ayar.Ortam("BAKIS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bd) ? bd : 0f;
        bool _seciliDoluydu = true;   // seçili yuva az önce doluydu: boşalınca sıradaki eşyaya geçilir

        void TurEkrani()
        {
            if (tur.Bitti && tur.Rapor != null && _ekran == Ekran.Tur) { RaporGoster(tur.Rapor); return; }
            var rb = tur.Robot;
            if (rb == null) return;
            EkranEtkileri();

            // --- sol üst: SEÇENEK B (Fırçalanmış çelik yuva içinde canlı 3B kristal-pirinç Tılsım + spektral aura + tek kırmızı Can barı + Pil & Sinyal)
            bool mobil = MobilGorunum;
            float x = _solBosluk + 14f, y = 18f;
            float pil = tur.Kalan01;
            float sinyal = Mathf.Min(_kaynak != null ? _kaynak.Sinyal : 1f, tur.Sinyal01);
            float tl = tur.Tilsim01;
            float canOran = Mathf.Clamp01((rb.EfektifMaksHasar - rb.Hasar) / (float)Mathf.Max(1, rb.EfektifMaksHasar));

            float medYari = mobil ? 58f : 48f;
            var medMerkez = new Vector2(x + medYari + 8f, y + medYari + 6f);
            float barX = medMerkez.x + (mobil ? 50f : 42f);

            // 1) Tek kırmızı 3 parçalı Can barı (metal çerçeveli, HASAR yazısı ve sarı bar yok!)
            float canEn = mobil ? 310f : 256f;
            float canYuk = mobil ? 32f : 24f;
            var canCer = new Rect(barX - 6f, medMerkez.y - (mobil ? 22f : 16f), canEn, canYuk);
            Kutu(canCer, new Color(0.05f, 0.06f, 0.07f, 0.90f), 5f);
            Cerceve(canCer, new Color(0.42f, 0.47f, 0.50f, 0.72f), 5f, 1.8f);
            var canIc = new Rect(canCer.x + 4f, canCer.y + 4f, canCer.width - 8f, canCer.height - 8f);
            Kutu(canIc, new Color(0.14f, 0.04f, 0.04f, 0.90f), 2f);
            if (canOran > 0.01f)
            {
                var doluR = new Rect(canIc.x, canIc.y, canIc.width * canOran, canIc.height);
                Kutu(doluR, new Color32(204, 48, 42, 255), 2f);
                // İnce üst parlama (3B cam çubuk hissi)
                Kutu(new Rect(doluR.x, doluR.y, doluR.width, 4f), new Color(1f, 0.55f, 0.48f, 0.35f), 1f);
            }
            for (int i = 1; i < rb.EfektifMaksHasar; i++)
                Kutu(new Rect(canIc.x + canIc.width * (i / (float)rb.EfektifMaksHasar), canIc.y - 1f, 2f, canIc.height + 2f), new Color(0.04f, 0.05f, 0.06f, 0.95f));

            // 2) Can barının hemen altında net Pil (%100) + Sinyal çubukları
            float altY = medMerkez.y + (mobil ? 20f : 18f);
            var pilKutu = new Rect(barX + 10f, altY + 5f, mobil ? 38f : 30f, mobil ? 20f : 15f);
            Color pilC = pil < 0.2f ? Bakir : new Color(0.86f, 0.88f, 0.86f, 0.92f);
            Cerceve(pilKutu, pilC, 2.5f, 1.8f);
            Kutu(new Rect(pilKutu.xMax, pilKutu.y + (mobil ? 5f : 4f), 3.5f, mobil ? 10f : 7f), pilC, 1f);
            Kutu(new Rect(pilKutu.x + 2.5f, pilKutu.y + 2.5f, (pilKutu.width - 5f) * pil, pilKutu.height - 5f), pil < 0.2f ? Bakir : new Color(0.82f, 0.86f, 0.84f, 0.88f), 1f);
            Yaz(new Rect(pilKutu.xMax + 10f, altY, mobil ? 76f : 64f, mobil ? 30f : 26f), $"%{pil * 100f:0}", mobil ? 21 : 18, pil < 0.2f ? Bakir : Metin, TextAnchor.MiddleLeft, _mono);
            SinyalCubugu(new Rect(pilKutu.xMax + (mobil ? 92f : 76f), altY + 3f, mobil ? 36f : 28f, mobil ? 24f : 19f), sinyal);

            // 3) Fırçalanmış çelik yuva + spektral camgöbeği/kehribar enerji aurası + canlı 3B kristal-pirinç çekirdek!
            float auraNabiz = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * (2.6f + tl * 9f));
            Color auraRenk = Color.Lerp(new Color(0.32f, 0.72f, 0.78f), new Color(0.98f, 0.66f, 0.22f), tl);
            // Yeni Tılsım madalyonu kendi halesini ve ateşini çizer: eski yuvarlak çelik yuva ve aura yalnız eski tılsımda
            if (_robotOnu == null || !_robotOnu.YeniTilsim)
            {
                Daire(medMerkez, medYari + 6f + tl * 10f, new Color(auraRenk.r, auraRenk.g, auraRenk.b, (0.16f + tl * 0.28f) * auraNabiz));
                Halka(medMerkez, medYari + 4f + tl * 6f, new Color(auraRenk.r, auraRenk.g, auraRenk.b, (0.28f + tl * 0.45f) * auraNabiz), 2.5f);

                Daire(medMerkez, medYari, new Color(0.04f, 0.06f, 0.07f, 0.94f));
                Halka(medMerkez, medYari, new Color(0.44f, 0.50f, 0.54f, 0.88f), 3.2f);
                Halka(medMerkez, medYari - 4f, new Color(0.14f, 0.17f, 0.19f, 0.95f), 2f);
                Halka(medMerkez, medYari - 6f, new Color(auraRenk.r, auraRenk.g, auraRenk.b, 0.42f + tl * 0.48f), 1.4f);
            }
            if (_robotOnu != null && _robotOnu.TilsimDoku != null)
            {
                // Yeni madalyonda disk yuvaya tam oturur, zinciri ve halesi dışarı taşar
                bool yeniT = _robotOnu.YeniTilsim;
                float dokuBoy = medYari * (yeniT ? 2f * TilsimMadalyon.KadrajYari / TilsimMadalyon.DiskYari : 2.16f);
                float kay = yeniT ? dokuBoy * TilsimMadalyon.KadrajMerkezY / (2f * TilsimMadalyon.KadrajYari) : 0f;
                GUI.DrawTexture(new Rect(medMerkez.x - dokuBoy * 0.5f, medMerkez.y - dokuBoy * 0.5f - kay, dokuBoy, dokuBoy), _robotOnu.TilsimDoku, ScaleMode.ScaleToFit, true);
            }

            bool alistirma = tur.Ayar != null && tur.Ayar.SahaEgitimi;
            if (Vurgula(EgitimVurgu.Tilsim)) VurguCiz(new Rect(medMerkez.x - medYari - 4f, medMerkez.y - medYari - 4f, medYari * 2f + 8f, medYari * 2f + 8f), medYari + 4f);
            if (alistirma || (tur.Ayar != null && tur.Ayar.Egitim))
            {
                float tw = mobil ? 104f : 84f;
                float th = mobil ? 26f : 22f;
                var tr = new Rect(medMerkez.x - tw * 0.5f, medMerkez.y + medYari + 8f, tw, th);
                Kutu(tr, new Color(0.03f, 0.04f, 0.05f, 0.86f), th * 0.5f);
                Cerceve(tr, PirincSoluk, th * 0.5f, 1.2f);
                Yaz(tr, "TILSIM", mobil ? 14 : 12, Kehribar, TextAnchor.MiddleCenter, _mono);
            }

            // --- üst orta görev mesajı: eğitim / alıştırmada kalıcı, standart turda 7 sn sonra süzülerek kaybolur
            bool otoGoster = _mod == KaynakModu.Kayit;
            float gorevGecen = Time.unscaledTime - tur.GorevDegisimZamani;
            bool gorevKalici = _otomatik || alistirma || (tur.Ayar != null && tur.Ayar.Egitim);
            float gorevAlfa = gorevKalici ? 0.96f : Mathf.Clamp01(1f - Mathf.InverseLerp(6.5f, 8.2f, gorevGecen));
            if (alistirma) EgitimKartiCiz();
            else if (!string.IsNullOrEmpty(tur.Gorev) && gorevAlfa > 0.02f)
            {
                float ge = Mathf.Min(mobil ? 820f : 700f, W - (mobil ? 860f : 760f));
                float gh = mobil ? 58f : 46f;
                var g = new Rect((W - ge) * 0.5f, 18f, ge, gh);
                Kutu(g, new Color(0.03f, 0.04f, 0.05f, (mobil ? 0.78f : 0.58f) * gorevAlfa), gh * 0.5f);
                Yaz(new Rect(g.x + 20f, g.y + 4f, g.width - 40f, g.height - 8f), tur.Gorev, mobil ? 22 : 20, new Color(Metin.r, Metin.g, Metin.b, gorevAlfa), TextAnchor.MiddleCenter, _govde);
            }
            DosyaKartiCiz();

            // --- sağ üst: ince, zarif koyu cam DEFTER & MENÜ (alıştırmada MENÜ yerine GEÇ)
            float sx = W - _sagBosluk;
            float ustH = mobil ? 74f : 46f;
            float ustW = mobil ? 216f : 154f;
            if (otoGoster)
            {
                var otoR = new Rect(sx - (ustW * 3f + 30f), 22, ustW, ustH);
                Kutu(otoR, _otoIzleme ? Kehribar : new Color(0.03f, 0.04f, 0.05f, 0.72f), 12f);
                Cerceve(otoR, Kehribar, 12f, 1.6f);
                Yaz(otoR, _otoIzleme ? "⏹ DURDUR" : "▶ OTO-TUR", mobil ? 22 : 18, _otoIzleme ? Celik : Kehribar, TextAnchor.MiddleCenter, _baslik);
                if (Tik(otoR)) OtoIzlemeBaslat(!_otoIzleme);
            }
            if (!(tur.Ayar != null && tur.Ayar.KuleKurulum))
            {
                var defR = new Rect(sx - (ustW * 2f + 22f), 20, ustW, ustH);
                if (KucukTus(defR, "DEFTER")) { if (alistirma) _defterSekme = 0; _katman = Katman.Defter; ses?.DefterAcildi(); }
                if (Vurgula(EgitimVurgu.Defter)) VurguCiz(defR, 12f);
            }
            var sagUstR = new Rect(sx - ustW - 8f, 20, ustW, ustH);
            if (alistirma)
            {
                if (KucukTus(sagUstR, "GEÇ")) { AlistirmayiBitir(false); return; }
            }
            else if (KucukTus(sagUstR, "MENÜ"))
            {
                _katman = Katman.Menu;
            }

            // PC klavye kısayolları: Tab = Defter, Esc = Menü/Kapat
            if (!Application.isMobilePlatform && _alanId == "" && Keyboard.current != null)
            {
                var kTur = Keyboard.current;
                if (kTur.tabKey.wasPressedThisFrame && !(tur.Ayar != null && tur.Ayar.KuleKurulum))
                {
                    if (_katman == Katman.Yok) { _katman = Katman.Defter; ses?.DefterAcildi(); }
                    else if (_katman == Katman.Defter) _katman = Katman.Yok;
                }
                else if (kTur.escapeKey.wasPressedThisFrame)
                {
                    if (_katman == Katman.Yok) _katman = Katman.Menu;
                    else { _katman = Katman.Yok; _portalSlotHazir = false; }
                }
            }

            // Kumanda kısayolları (telefonda da çalışır): Back = Defter, Start = Menü/Kapat
            if (_alanId == "")
            {
                if (OyunGirdisi.DefterBasti && !(tur.Ayar != null && tur.Ayar.KuleKurulum))
                {
                    if (_katman == Katman.Yok) { if (alistirma) _defterSekme = 0; _katman = Katman.Defter; ses?.DefterAcildi(); }
                    else if (_katman == Katman.Defter) _katman = Katman.Yok;
                }
                else if (OyunGirdisi.MenuBasti)
                {
                    if (_katman == Katman.Yok) _katman = Katman.Menu;
                    else { _katman = Katman.Yok; _portalSlotHazir = false; }
                }
            }

            // --- 360° sürükleyerek etrafa bakma + Ortaya Dön tuşu
            bool bakisKaydi = false;
            if ((_mod == KaynakModu.Robot && _canli != null) || (_mod == KaynakModu.Simulasyon && _simKaynak != null))
                bakisKaydi = BakisSurukleCiz();

            // --- zayıf sinyal ve ön engel uyarıları (saklanma şeridiyle ve yakalama barıyla çakışmaz!)
            bool surucuAriza = _robotlu && link != null && link.Status != null && link.Status.motor != null && link.Status.motor.ariza;
            if (surucuAriza)
            {
                float aw = mobil ? 620f : 520f;
                float ah = mobil ? 54f : 44f;
                var ar = new Rect((W - aw) * 0.5f, mobil ? 142f : 134f, aw, ah);
                Kutu(ar, new Color(0.72f, 0.12f, 0.10f, 0.94f), ah * 0.5f);
                Yaz(ar, "▲  MOTOR SÜRÜCÜSÜ ARIZA BİLDİRİYOR  ·  DUR VE KONTROL ET", mobil ? 21 : 18, Metin, TextAnchor.MiddleCenter, _baslik);
            }
            bool zayifSinyal = sinyal < 0.52f || (_robotlu && link != null && link.IsWeak);
            if (zayifSinyal)
            {
                float nabiz = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 6f);
                float sw = mobil ? 600f : 520f;
                float sh = mobil ? 54f : 42f;
                var sr = new Rect((W - sw) * 0.5f, alistirma ? EgitimKartAlt + (tur.Guvende ? 70f : 12f) : tur.Guvende ? (mobil ? 142f : 132f) : (mobil ? 86f : 84f), sw, sh);
                Kutu(sr, new Color(0.58f, 0.16f, 0.10f, 0.86f * nabiz), sh * 0.5f);
                Yaz(sr, "▲  KULE SİNYALİ ZAYIFLIYOR  ·  KULEYE YAKLAŞ", mobil ? 22 : 19, Metin, TextAnchor.MiddleCenter, _baslik);
            }
            if (derinlik != null && derinlik.CarpismaFreniAktif)
            {
                float ew = mobil ? 640f : 540f;
                float eh = mobil ? 56f : 44f;
                float ey = AltYiginUst(bakisKaydi) - eh;
                var er = new Rect((W - ew) * 0.5f, ey, ew, eh);
                Kutu(er, new Color(0.10f, 0.08f, 0.05f, 0.90f), eh * 0.5f);
                Cerceve(er, PirincSoluk, eh * 0.5f, 1.6f);
                Yaz(er, "▲  ÖNÜNDE ENGEL VAR  ·  DÖN VEYA GERİ ÇEKİL", mobil ? 22 : 19, Kehribar, TextAnchor.MiddleCenter, _baslik);
            }

            // --- sol alt: sabit merkezli şık joystick + kompakt hız seçici ---
            float vh = mobil ? 66f : 38f;
            float vw = mobil ? 264f : 188f;
            float restJoyX = _solBosluk + (mobil ? 215f : 152f);
            float restJoyY = H - (mobil ? 200f : 154f);
            float vUst = mobil ? 266f : 192f;
            _vitesRect = new Rect(restJoyX - vw * 0.5f, restJoyY - vUst, vw, vh);
            Kutu(_vitesRect, new Color(0.03f, 0.04f, 0.05f, mobil ? 0.78f : 0.66f), vh * 0.5f);
            Cerceve(_vitesRect, PirincSoluk, vh * 0.5f, mobil ? 1.8f : 1.2f);
            string vites = rb.AktifVites switch { Vites.Yavas => "›  YAVAŞ", Vites.Hizli => "›››  HIZLI", Vites.Duruyor => "·  DUR", _ => "››  NORMAL" };
            Yaz(_vitesRect, vites, mobil ? 24 : 17, Metin, TextAnchor.MiddleCenter, _mono);
            if (Tik(_vitesRect)) tur.VitesDegistir();
            JoystickCiz();

            if (tur.Aktif && _katman == Katman.Yok) PencereTitresimi();

            // --- sağ kenar: ince koyu cam FAR & FOTO
            SagKenarYardimcilarCiz(sx);

            // --- sağ alt: 3 slot + TEK BİRLEŞİK AKILLI EYLEM TUŞU (KAPI / TAMİR / AL / SAKLAN / KULLAN — ortada yüzen tuş yok!)
            _padKullan = default;
            SagAltKullanCiz(sx);
            if (_padKullan.width > 0f) PadHarfi(_padKullan, "A");

            // --- yakalama dolum çubuğu
            if (tur.SeciliYakalama >= 0) YakalamaCiz();

            PolaroidCiz();

            // --- bildirim: üstte, görev satırının ve uyarı şeritlerinin altında. Kancadaki aleti ve yerdeki izleri örtmez
            if (BildirimAcik)
            {
                float a = Mathf.Clamp01((tur.BildirimZamani - Time.time) * 2f);
                float en = Mathf.Min(mobil ? 960f : 860f, W - (mobil ? 820f : 900f));
                float bh = mobil ? 66f : 52f;
                float by = mobil ? 88f : 76f;
                if (tur.Saklaniyor || tur.KapiGuvenli || zayifSinyal) by = mobil ? 146f : 132f;
                if (surucuAriza || (zayifSinyal && tur.Guvende)) by = mobil ? 206f : 188f;
                if (alistirma) by = EgitimKartAlt + (tur.Saklaniyor || zayifSinyal ? 68f : 12f);
                var r = new Rect((W - en) * 0.5f, by, en, bh);
                Kutu(r, new Color(0.05f, 0.06f, 0.08f, (mobil ? 0.90f : 0.84f) * a), bh * 0.5f);
                Cerceve(r, new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.45f * a), bh * 0.5f, 1.8f);
                Yaz(r, tur.Bildirim, mobil ? 26 : 25, new Color(Metin.r, Metin.g, Metin.b, a), TextAnchor.MiddleCenter, _govde);
            }

            // robot bozuldu: kumanda kesilir, kısa çöküşten sonra rapor açılır (StillhouseUygulama.Update)
            if (rb.Bozuldu)
            {
                float k = Mathf.Clamp01(tur.BozulmaSuresi / 0.8f);
                Kutu(new Rect(-40, -40, W + 80, H + 80), new Color(0.01f, 0.01f, 0.015f, 0.72f * k));
                Yaz(new Rect(0, H * 0.40f, W, 70), "BAĞLANTI KOPTU", 58, new Color(Metin.r, Metin.g, Metin.b, k), TextAnchor.MiddleCenter, _baslik);
                Yaz(new Rect(0, H * 0.40f + 78f, W, 40), rb.Batarya <= 0f ? "Pil bitti, robot içeride kaldı." : "Robot ağır hasar aldı.", 27, new Color(Soluk.r, Soluk.g, Soluk.b, k), TextAnchor.MiddleCenter, _govde);
                return;
            }

            // robot koptu uyarısı
            if (_robotlu && !RobotBagli)
            {
                var r = new Rect((W - 760) * 0.5f, H * 0.4f, 760, 120);
                Kutu(r, new Color(0.3f, 0.08f, 0.05f, 0.88f), 20f);
                Yaz(r, "Robotla bağlantı koptu\n<size=24>Robot durdu. Bağlantı dönünce devam edebilirsin.</size>", 36, Metin, TextAnchor.MiddleCenter, _baslik);
            }
        }

        // Çekilen kare: soldan kayarak gelir, birkaç saniyede banyosu tamamlanır, sonra deftere gider
        TurOyunu.FotoKaydi _polaroid;
        float _polaroidBas = -99f;
        const float PolaroidSure = 3.4f;

        void PolaroidGoster(TurOyunu.FotoKaydi k) { _polaroid = k; _polaroidBas = Time.unscaledTime; }

        void PolaroidCiz()
        {
            if (_polaroid == null) return;
            float t = Time.unscaledTime - _polaroidBas;
            if (_polaroid.Doku == null || t > PolaroidSure) { _polaroid = null; return; }
            bool mobil = MobilGorunum;
            float g = Mathf.Clamp01(t / 0.42f), c = Mathf.Clamp01((t - (PolaroidSure - 0.38f)) / 0.38f);
            // Yerini hafifçe aşıp oturur, giderken hızlanarak çekilir
            float giris = 1f + 2.2f * Mathf.Pow(g - 1f, 3f) + 1.2f * Mathf.Pow(g - 1f, 2f);
            float en = mobil ? 348f : 300f, boy = en * 2f / 3f;
            float x = Mathf.Lerp(-en - 60f, _solBosluk + 26f, giris) - c * c * (en + 120f);
            var kart = new Rect(x, mobil ? 196f : 176f, en + 24f, boy + (mobil ? 74f : 62f));
            var esk = GUI.matrix;
            GUIUtility.RotateAroundPivot(-3.2f + 2.4f * (1f - giris), kart.center * _s);
            Kutu(new Rect(kart.x + 5f, kart.y + 8f, kart.width, kart.height), new Color(0f, 0f, 0f, 0.38f), 5f);
            Kutu(kart, new Color(0.945f, 0.925f, 0.875f), 4f);
            var ic = new Rect(kart.x + 12f, kart.y + 12f, en, boy);
            Kutu(ic, new Color(0.10f, 0.085f, 0.07f));
            float banyo = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.25f) / 1.5f));
            GUI.DrawTexture(ic, _polaroid.Doku, ScaleMode.ScaleAndCrop, true, 0f, Color.Lerp(new Color(0.55f, 0.42f, 0.30f, 0.12f), Color.white, banyo), 0f, 0f);
            Yaz(new Rect(ic.x, ic.yMax + 4f, en, kart.yMax - ic.yMax - 8f), _polaroid.Baslik, mobil ? 19 : 21, Murekkep, TextAnchor.MiddleCenter, _daktiloFont ?? _mono);
            GUI.matrix = esk;
        }

        bool BildirimAcik => Time.time < tur.BildirimZamani && !string.IsNullOrEmpty(tur.Bildirim);
        /// <summary>Yakalama çubukları yalnız alet çalışırken görünür, beklerken tek satır ipucu yeter.</summary>
        bool YakalamaCubuklu => tur.YakalamaDurum == YakalamaDurumu.Aktif || tur.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi || tur.YakalamaDolum > 0.01f;
        /// <summary>Yakalama panelinin alt kenarı kancadaki aletin üstünde biter.</summary>
        float YakalamaPanelAlt => H - (MobilGorunum ? 276f : 262f);
        float YakalamaPanelBoy => MobilGorunum ? 132f : 114f;
        /// <summary>Alt ortadaki bildirim ve uyarıların oturduğu çizgi: altındaki panel ya da tuşla çakışmaz.</summary>
        float AltYiginUst(bool bakisKaydi)
        {
            bool mobil = MobilGorunum;
            if (tur.SeciliYakalama >= 0 && YakalamaCubuklu) return YakalamaPanelAlt - YakalamaPanelBoy - 12f;
            return H - (bakisKaydi ? (mobil ? 202f : 190f) : (mobil ? 148f : 148f));
        }

        Rect _padKullan;
        /// <summary>Kumandayla oynanırken tuşun köşesinde kumandadaki harfi gösterir.</summary>
        void PadHarfi(Rect r, string harf)
        {
            if (!_padKullaniliyor) return;
            var m = new Vector2(r.x + 4f, r.y + 4f);
            float yc = MobilGorunum ? 21f : 15f;
            Daire(m, yc, new Color(0.05f, 0.06f, 0.07f, 0.97f));
            Halka(m, yc, Pirinc, 1.8f);
            Yaz(new Rect(m.x - yc, m.y - yc, yc * 2f, yc * 2f), harf, MobilGorunum ? (harf.Length > 1 ? 15 : 20) : (harf.Length > 1 ? 13 : 17), Metin, TextAnchor.MiddleCenter, _baslik);
        }

        void SagKenarYardimcilarCiz(float sx)
        {
            var rb = tur.Robot;
            bool mobil = MobilGorunum;
            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;
            bool pad = _girdi && _alanId == ""; // kumanda telefonda da okunur
            float bw = mobil ? 128f : 68f;
            float bh = mobil ? 114f : 64f;
            float rx = sx - bw - 8f;
            float yBas = mobil ? 112f : 86f;
            float sc = mobil ? 1.02f : 0.64f;

            // Koyu cam taktik anahtarlar (kulede saklanırken far kilitli görünür ve açılmaz)
            bool farKilitli = tur.Saklaniyor || rb.Bozuldu;
            var farR = new Rect(rx, yBas, bw, bh);
            Kutu(farR, farKilitli ? new Color(0.03f, 0.04f, 0.05f, 0.42f) : rb.FarAcik ? new Color(0.24f, 0.18f, 0.09f, 0.90f) : new Color(0.03f, 0.04f, 0.05f, mobil ? 0.76f : 0.64f), 16f);
            Cerceve(farR, farKilitli ? new Color(0.45f, 0.42f, 0.36f, 0.35f) : rb.FarAcik ? Kehribar : PirincSoluk, 16f, rb.FarAcik ? 2.0f : (mobil ? 1.6f : 1.1f));
            FarSimgesiCiz(new Vector2(farR.center.x, farR.y + bh * 0.36f), farKilitli ? new Color(0.55f, 0.55f, 0.55f, 0.42f) : rb.FarAcik ? Kehribar : Metin, !farKilitli && rb.FarAcik, sc);
            PadHarfi(farR, "X");
            Yaz(new Rect(farR.x, farR.y + bh * 0.60f, farR.width, bh * 0.36f), "FAR", mobil ? 20 : 11, farKilitli ? new Color(0.55f, 0.55f, 0.55f, 0.45f) : rb.FarAcik ? Kehribar : Metin, TextAnchor.MiddleCenter, _mono);
            if (Vurgula(EgitimVurgu.Far)) VurguCiz(farR, 16f);
            if (Tik(farR) || (kb != null && kb.fKey.wasPressedThisFrame) || (pad && OyunGirdisi.FarBasti)) tur.FarDegistir();

            var fotoR = new Rect(rx, yBas + bh + 16f, bw, bh);
            Kutu(fotoR, new Color(0.03f, 0.04f, 0.05f, Basili(fotoR) ? 0.92f : (mobil ? 0.76f : 0.64f)), 16f);
            Cerceve(fotoR, PirincSoluk, 16f, mobil ? 1.6f : 1.1f);
            FotoSimgesiCiz(new Vector2(fotoR.center.x, fotoR.y + bh * 0.36f), Metin, sc);
            PadHarfi(fotoR, "Y");
            Yaz(new Rect(fotoR.x, fotoR.y + bh * 0.60f, fotoR.width, bh * 0.36f), "FOTO", mobil ? 20 : 11, Metin, TextAnchor.MiddleCenter, _mono);
            if (Vurgula(EgitimVurgu.Foto)) VurguCiz(fotoR, 16f);
            if (Tik(fotoR) || (kb != null && kb.cKey.wasPressedThisFrame) || (pad && OyunGirdisi.FotoBasti)) { tur.FotografCek(); Titret(HaptikTip.Hafif); }
        }

        void SagAltKullanCiz(float sx)
        {
            bool mobil = MobilGorunum;
            var kb = !Application.isMobilePlatform && _girdi && _alanId == "" ? Keyboard.current : null;
            bool pad = _girdi && _alanId == ""; // kumanda telefonda da okunur
            bool kurulum = tur.Ayar != null && tur.Ayar.KuleKurulum;

            // Kumanda yuva seçimi: LB/RB önceki/sonraki (1→2→3→1), D-pad ← ↑ → doğrudan 1/2/3
            int padYuva = -1;
            if (pad && !kurulum)
            {
                int adim = OyunGirdisi.YuvaAdimi;
                if (adim != 0) padYuva = _seciliSlot < 0 ? (adim > 0 ? 0 : 2) : (_seciliSlot + adim + 3) % 3;
                else padYuva = OyunGirdisi.YuvaSecimi;
            }

            float sb = mobil ? 122f : 76f;
            float ara = mobil ? 14f : 10f;
            float kh = mobil ? 116f : 76f;
            float topEn = sb * 3f + ara * 2f;
            float x0 = sx - topEn - 12f;
            float krY = H - kh - (mobil ? 28f : 38f);
            float sy = krY - sb - 16f;

            // 1) 3 ince koyu cam slot (kule kurulumu dışında görünür)
            if (!kurulum)
            {
                for (int i = 0; i < 3; i++)
                {
                    var s = tur.Slotlar[i];
                    var sr = new Rect(x0 + i * (sb + ara), sy, sb, sb);
                    bool sec = _seciliSlot == i;
                    Kutu(sr, sec ? new Color(0.11f, 0.13f, 0.15f, s.Dolu ? 0.92f : 0.76f) : new Color(0.03f, 0.04f, 0.05f, s.Dolu ? (mobil ? 0.78f : 0.68f) : 0.44f), 12f);
                    Cerceve(sr, sec ? (s.Dolu && s.Yakalama ? Bakir : s.Dolu ? Pirinc : PirincSoluk) : new Color(1, 1, 1, s.Dolu ? (mobil ? 0.24f : 0.14f) : 0.08f), 12f, sec ? 2.2f : 1.2f);
                    if (sec) Kutu(new Rect(sr.x + 16f, sr.yMax - 4.5f, sr.width - 32f, 3.5f), s.Dolu && s.Yakalama ? Bakir : s.Dolu ? Kehribar : PirincSoluk, 1.5f);
                    Yaz(new Rect(sr.x + 8, sr.y + 6, 26, 22), (i + 1).ToString(), mobil ? 18 : 12, sec ? Kehribar : Soluk, TextAnchor.UpperLeft, _mono);

                    if (s.Dolu)
                    {
                        float ikonBoy = mobil ? 64f : 44f;
                        Ikon(new Rect(sr.x + (sb - ikonBoy) * 0.5f, sr.y + (sb - ikonBoy) * 0.5f + 4f, ikonBoy, ikonBoy), SlotIkon(s));
                        if (!s.Yakalama && s.Kalan > 1)
                        {
                            float rw = mobil ? 36f : 24f;
                            float rh = mobil ? 26f : 18f;
                            var roz = new Rect(sr.xMax - rw - 4f, sr.y + 5f, rw, rh);
                            Kutu(roz, new Color(0.14f, 0.12f, 0.08f, 0.94f), 7f);
                            Yaz(roz, $"×{s.Kalan}", mobil ? 17 : 12, Kehribar, TextAnchor.MiddleCenter, _mono);
                        }
                    }
                    else
                    {
                        Yaz(sr, sec ? "BOŞ" : "·", sec ? (mobil ? 19 : 13) : (mobil ? 28 : 22), sec ? Soluk : new Color(1, 1, 1, 0.18f), TextAnchor.MiddleCenter, _mono);
                    }

                    bool secTik = Tik(sr) || (kb != null && ((i == 0 && kb.digit1Key.wasPressedThisFrame) || (i == 1 && kb.digit2Key.wasPressedThisFrame) || (i == 2 && kb.digit3Key.wasPressedThisFrame))) || padYuva == i;
                    if (secTik)
                    {
                        // Seçili yuvaya tekrar dokunulursa boş kancaya geç (aleti kancadan indir)
                        if (_seciliSlot == i)
                        {
                            _seciliSlot = -1;
                            if (tur.SeciliYakalama >= 0) tur.YakalamaSifirla();
                        }
                        else
                        {
                            _seciliSlot = i;
                            if (s.Dolu && s.Yakalama)
                            {
                                if (tur.SeciliYakalama != i) tur.SlotKullan(i);
                            }
                            else if (tur.SeciliYakalama >= 0)
                            {
                                tur.YakalamaSifirla();
                            }
                        }
                        _seciliDoluydu = _seciliSlot >= 0 && tur.Slotlar[_seciliSlot].Dolu;
                        ses?.CemberSecildi();
                    }
                }
            }

            if (!kurulum && _padKullaniliyor)
            {
                // Yuvalar LB / RB ile gezilir: harfler şeridin iki ucunda durur
                PadHarfi(new Rect(x0 - 4f, sy + sb * 0.5f - 4f, 0f, 0f), "LB");
                PadHarfi(new Rect(x0 + topEn - 4f, sy + sb * 0.5f - 4f, 0f, 0f), "RB");
            }

            // 2) Seçili yuvanın üstünde adı ve tek satır ne yaptığı (her turda görünür)
            bool dolu = !kurulum && _seciliSlot >= 0 && _seciliSlot < 3 && tur.Slotlar[_seciliSlot].Dolu;
            var secSlot = dolu ? tur.Slotlar[_seciliSlot] : default;
            if (!kurulum && dolu)
            {
                string ipucuKisa = secSlot.Yakalama
                    ? "Varlık önünde basılı tut"
                    : ((TurAleti)secSlot.Alet) switch
                    {
                        TurAleti.Mum => "Yere koy (Isı)",
                        TurAleti.Tuz => "Yere dök (Madde)",
                        TurAleti.Diyapazon => "Yere koy (Ses)",
                        TurAleti.Prizma => "Yere koy, far tut (Işık)",
                        _ => "Yere koy (Elektrik)",
                    };
                // Ad ve ne yaptığı ayrı satırda: uzun alet adları şeride sığar, kesilmez
                float etH = mobil ? 60f : 46f;
                var etR = new Rect(x0, sy - etH - 8f, topEn, etH);
                Kutu(etR, new Color(0.03f, 0.04f, 0.05f, 0.84f), 12f);
                Cerceve(etR, PirincSoluk, 12f, 1.2f);
                Yaz(new Rect(etR.x, etR.y + 4f, etR.width, etH * 0.5f), Buyuk(secSlot.Ad), mobil ? 20 : 15, Kehribar, TextAnchor.MiddleCenter, _baslik);
                Yaz(new Rect(etR.x, etR.y + etH * 0.48f, etR.width, etH * 0.46f), ipucuKisa, mobil ? 17 : 13, Metin, TextAnchor.MiddleCenter, _govde);
            }

            // 3) TEK BİRLEŞİK AKILLI EYLEM TUŞU: Yakalama aleti kancadayken ve varlık öndeyse (alet de hazırsa) yakalama öncelikli;
            //    soğumada, varlık uzaktayken ya da boş/başka slota geçilince aynı tuş SAKLAN / AL olur!
            bool yakalama = dolu && secSlot.Yakalama;
            bool yakalamaHazir = yakalama && tur.YakalamaSoguma <= 0f;
            bool yakalamaOncelikli = yakalamaHazir && (
                tur.YakalamaDurum == YakalamaDurumu.Aktif ||
                tur.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi ||
                (tur.Aktor != null && tur.Aktor.Gorunur && !tur.Aktor.Kopya && tur.Aktor.Mesafe <= 2.05f));

            var kr = new Rect(x0, krY, topEn, kh);
            string baglam = tur.BaglamTusu;
            _padKullan = kr;
            bool baglamGoster = !string.IsNullOrEmpty(baglam) && !(yakalamaOncelikli && (baglam == "SAKLAN" || baglam == "AL"));
            if (baglamGoster)
            {
                tur.YakalamaBasili = false;
                bool tamir = baglam == "TAMİR" || baglam == "KALİBRE";
                bool b = _girdi && (Basili(kr) || (tamir && kb != null && kb.spaceKey.isPressed) || (tamir && pad && OyunGirdisi.KullanBasili));
                Kutu(kr, b ? new Color(0.76f, 0.54f, 0.20f, 0.95f) : new Color(0.16f, 0.13f, 0.08f, 0.92f), 14f);
                Cerceve(kr, Kehribar, 14f, 2.2f);
                if (Vurgula(EgitimVurgu.Baglam)) VurguCiz(kr, 14f);
                Yaz(kr, tamir ? baglam + (mobil ? "\n<size=16>BASILI TUT</size>" : "\n<size=13>BASILI TUT</size>") : baglam, tamir ? (mobil ? 26 : 22) : (mobil ? 32 : 26), b ? Celik : Kehribar, TextAnchor.MiddleCenter, _baslik);
                if (tamir)
                {
                    tur.TamirEt(b, Time.deltaTime);
                    if (tur.TamirIlerleme > 0f) Kutu(new Rect(kr.x + 12, kr.yMax - 10, (kr.width - 24) * tur.TamirIlerleme, 4), Kehribar, 2f);
                    return;
                }
                tur.TamirEt(false, Time.deltaTime);
                if (Tik(kr) || (kb != null && kb.spaceKey.wasPressedThisFrame) || (pad && OyunGirdisi.KullanBasti))
                {
                    Titret();
                    if (baglam == "EVİ KAYDET")
                    {
                        tur.KuleKurulumBitir();
                        OfiseGec();
                        Toast("Ev haritası kaydedildi. Tüm sinyal kuleleri görev için hazır!");
                    }
                    else if (baglam == "KAPI") _katman = Katman.Kapi;
                    else tur.BaglamTusunaBas();
                }
                return;
            }
            tur.TamirEt(false, Time.deltaTime);
            if (kurulum) return;

            if (yakalama)
            {
                if (tur.SeciliYakalama != _seciliSlot) tur.SlotKullan(_seciliSlot);
                bool soguyor = tur.YakalamaSoguma > 0f;
                var kp = _girdi && !soguyor ? (Sahibi("kullan") ?? Yakala(kr, "kullan")) : null;
                bool basili = _girdi && !soguyor && (_demoBas || (kp != null && !kp.Bitti) || (kb != null && kb.spaceKey.isPressed) || (pad && OyunGirdisi.KullanBasili));
                tur.YakalamaBasili = basili;
                bool pencere = tur.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi;
                bool kilitli = tur.YakalamaDoluyor;
                Color bg = soguyor ? new Color(0.10f, 0.08f, 0.08f, 0.78f)
                         : pencere ? new Color(0.92f, 0.68f, 0.22f, 0.96f)
                         : kilitli ? new Color(0.80f, 0.30f, 0.14f, 0.96f)
                         : basili ? new Color(0.62f, 0.20f, 0.14f, 0.92f)
                         : new Color(0.24f, 0.09f, 0.07f, 0.90f);
                Kutu(kr, bg, 14f);
                Cerceve(kr, soguyor ? Soluk : pencere || kilitli ? Kehribar : Bakir, 14f, pencere || kilitli ? 2.6f : 2.0f);
                if (Vurgula(EgitimVurgu.Kullan) && !basili) VurguCiz(kr, 14f);
                string etiket = soguyor ? $"SOĞUYOR ({Mathf.CeilToInt(tur.YakalamaSoguma)}s)"
                              : pencere ? "ŞİMDİ BIRAK!"
                              : kilitli ? "YAKALIYOR..."
                              : basili ? "TUTULUYOR..."
                              : "BASILI TUT";
                Yaz(kr, etiket, soguyor ? (mobil ? 25 : 21) : (mobil ? 31 : 25), soguyor ? Soluk : pencere ? Celik : Metin, TextAnchor.MiddleCenter, _baslik);
            }
            else
            {
                tur.YakalamaBasili = false;
                bool bas = Basili(kr);
                Kutu(kr, dolu ? (bas ? new Color(0.80f, 0.58f, 0.22f, 0.94f) : new Color(0.08f, 0.09f, 0.10f, 0.88f)) : new Color(0.03f, 0.04f, 0.05f, 0.48f), 14f);
                Cerceve(kr, dolu ? Pirinc : new Color(1, 1, 1, 0.10f), 14f, dolu ? 2.0f : 1.2f);
                if (dolu && Vurgula(EgitimVurgu.Kullan)) VurguCiz(kr, 14f);
                Yaz(kr, dolu ? "KULLAN" : "BOŞ", mobil ? 32 : 26, dolu ? (bas ? Celik : Metin) : Soluk, TextAnchor.MiddleCenter, _baslik);
                if (dolu && (Tik(kr) || (kb != null && kb.spaceKey.wasPressedThisFrame) || (pad && OyunGirdisi.KullanBasti))) { tur.SlotKullan(_seciliSlot); Titret(); }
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
            bool mobil = MobilGorunum;
            bool b = Basili(r);
            Kutu(r, new Color(0.03f, 0.04f, 0.05f, b ? 0.90f : (mobil ? 0.78f : 0.62f)), 12f);
            Cerceve(r, PirincSoluk, 12f, mobil ? 1.8f : 1.2f);
            Yaz(r, s, mobil ? 26 : 19, Metin, TextAnchor.MiddleCenter, _baslik);
            return Tik(r);
        }

        public enum HaptikTip { Hafif, Orta, Guclu, Tilsim, Yakalama, Tik }

        YakalamaDurumu _oncekiYakalamaDurum;

        /// <summary>"Şimdi bırak" anı elde de duyulur. Tılsım ve yakalama titreşimleri olayın kendisinden gelir (TurHissi).</summary>
        void PencereTitresimi()
        {
            if (tur.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi && _oncekiYakalamaDurum != YakalamaDurumu.KapatmaPenceresi)
                Titret(HaptikTip.Orta);
            _oncekiYakalamaDurum = tur.YakalamaDurum;
        }

        void Titret(HaptikTip tip = HaptikTip.Hafif)
        {
            // Kumanda titreşimi (sol motor ağır, sağ motor ince). Kumanda yoksa hiçbir şey yapmaz.
            switch (tip)
            {
                case HaptikTip.Guclu: OyunGirdisi.Titret(0.75f, 0.90f, 0.28f); break;
                case HaptikTip.Orta: OyunGirdisi.Titret(0.30f, 0.50f, 0.10f); break;
                case HaptikTip.Tilsim: OyunGirdisi.Titret(0.10f, 0.30f, 0.08f); break;
                case HaptikTip.Yakalama: OyunGirdisi.Titret(0.15f, 0.35f, 0.06f); break;
                case HaptikTip.Tik: OyunGirdisi.Titret(0f, 0.14f, 0.025f); break;
                default: OyunGirdisi.Titret(0f, 0.25f, 0.05f); break;
            }
            // Karar (oyun-kararlar.md): kol bağlıyken yalnız kol titrer, telefon sessiz. Kol çıkınca telefon kendi titreşimine döner.
            if (OyunGirdisi.Bagli) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                using var vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vib == null) return;
                using var ver = new AndroidJavaClass("android.os.Build$VERSION");
                int sdk = ver.GetStatic<int>("SDK_INT");
                if (sdk >= 26)
                {
                    using var ve = new AndroidJavaClass("android.os.VibrationEffect");
                    AndroidJavaObject efekt;
                    if (tip == HaptikTip.Guclu)
                        efekt = ve.CallStatic<AndroidJavaObject>("createWaveform", new long[] { 0, 55, 45, 80 }, new int[] { 0, 200, 0, 240 }, -1);
                    else
                    {
                        long ms = tip == HaptikTip.Orta ? 24 : tip == HaptikTip.Tilsim ? 18 : tip == HaptikTip.Yakalama ? 14 : 12;
                        int amp = tip == HaptikTip.Orta ? 115 : tip == HaptikTip.Tilsim ? 70 : tip == HaptikTip.Yakalama ? 75 : 50;
                        efekt = ve.CallStatic<AndroidJavaObject>("createOneShot", ms, amp);
                    }
                    vib.Call("vibrate", efekt);
                    efekt?.Dispose();
                }
                else
                {
                    vib.Call("vibrate", tip == HaptikTip.Guclu ? 95L : tip == HaptikTip.Orta ? 26L : 14L);
                }
            }
            catch (Exception) { Handheld.Vibrate(); }
#endif
        }

        Vector2 _bakisOnceki;
        bool _bakisMerkezle;

        bool BakisSurukleCiz()
        {
            float yaw = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisYaw : (_simKaynak != null ? _simKaynak.BakisYaw : 0f);
            float pitch = _mod == KaynakModu.Robot && _canli != null ? _canli.BakisPitch : (_simKaynak != null ? _simKaynak.BakisPitch : 0f);

            bool mobil = MobilGorunum;
            bool kaydiOnce = Mathf.Abs(yaw) > 5f || Mathf.Abs(pitch) > 5f;
            float orW = mobil ? 280f : 220f;
            float orH = mobil ? 62f : 48f;
            var orBtn = new Rect((W - orW) * 0.5f, H - (mobil ? 192f : 178f), orW, orH);

            var alan = mobil
                ? new Rect(W * 0.35f, 110f, W * 0.34f, H - 230f)
                : new Rect(W * 0.24f, 110f, W * 0.54f, H - 220f);
            var p = Sahibi("bakis");
            if (p == null && _girdi)
            {
                foreach (var q in _isaretciler.Values)
                    if (q.Yeni && q.Sahip == null && alan.Contains(q.Bas) && !(kaydiOnce && orBtn.Contains(q.Bas)))
                    {
                        q.Sahip = "bakis";
                        p = q;
                        _bakisOnceki = q.Simdi;
                        _bakisMerkezle = false;
                        break;
                    }
            }
            if (_girdi && p != null && !p.Bitti)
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

            // Kumanda: sağ çubuk ne kadar itilirse o kadar hızlı bakar, B ya da R3 ortaya döndürür
            if (_girdi && _alanId == "")
            {
                var pb = OyunGirdisi.Bakis();
                if (pb != Vector2.zero)
                {
                    yaw = Mathf.Repeat(yaw + pb.x * OyunGirdisi.BakisYawHizi * Time.unscaledDeltaTime + 180f, 360f) - 180f;
                    pitch = Mathf.Clamp(pitch - pb.y * OyunGirdisi.BakisPitchHizi * Time.unscaledDeltaTime, -24f, 44f);
                    _bakisMerkezle = false;
                }
                if (OyunGirdisi.OrtayaDonBasti) _bakisMerkezle = true;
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

            // Kayıtla deneme: AROBOT_BAKIS=60 turun ikinci yarım dakikalarında 60 derece yana bakar
            if (BakisDeneme != 0f) yaw = Mathf.Repeat(Time.unscaledTime, 30f) > 20f ? BakisDeneme : 0f;
            if (_mod == KaynakModu.Robot && _canli != null) { _canli.BakisYaw = yaw; _canli.BakisPitch = pitch; }
            else if (_simKaynak != null) { _simKaynak.BakisYaw = yaw; _simKaynak.BakisPitch = pitch; }

            bool kaydi = Mathf.Abs(yaw) > 5f || Mathf.Abs(pitch) > 5f;
            if (kaydi)
            {
                Kutu(orBtn, new Color(0.04f, 0.05f, 0.06f, 0.90f), orH * 0.5f);
                Cerceve(orBtn, Kehribar, orH * 0.5f, 2.0f);
                Yaz(orBtn, "ORTAYA DÖN", mobil ? 24 : 21, Kehribar, TextAnchor.MiddleCenter, _baslik);
                PadHarfi(orBtn, "B");
                if (Tik(orBtn)) _bakisMerkezle = true;
            }
            if (Vurgula(EgitimVurgu.Bakis))
            {
                if (Mathf.Abs(yaw) > 35f) VurguCiz(orBtn, orH * 0.5f);
                else
                {
                    // Yana bakmayı anlatan iki ok: ortadan dışarı kayıp söner
                    float t = Mathf.Repeat(Time.unscaledTime, 1.4f) / 1.4f, u = (mobil ? 120f : 90f) + 110f * t, ob = mobil ? 130f : 104f;
                    var oc = Soldur(Kehribar, Mathf.Sin(t * Mathf.PI));
                    Yaz(new Rect(W * 0.5f - u - ob, H * 0.50f - ob * 0.5f, ob, ob), "‹", 96, oc, TextAnchor.MiddleCenter, _baslik);
                    Yaz(new Rect(W * 0.5f + u, H * 0.50f - ob * 0.5f, ob, ob), "›", 96, oc, TextAnchor.MiddleCenter, _baslik);
                }
            }
            return kaydi;
        }

        void JoystickCiz()
        {
            bool mobil = MobilGorunum;
            float R = mobil ? 168f : 112f;
            _joyMerkez = new Vector2(_solBosluk + (mobil ? 215f : 152f), H - (mobil ? 200f : 154f));
            var alan = mobil
                ? new Rect(_joyMerkez.x - R - 54f, _joyMerkez.y - R - 38f, (R + 54f) * 2f, (R + 46f) * 2f)
                : new Rect(_joyMerkez.x - R - 38f, _joyMerkez.y - R - 38f, (R + 38f) * 2f, (R + 38f) * 2f);
            var p = Sahibi("joy");
            if (p == null && _girdi)
            {
                foreach (var q in _isaretciler.Values)
                    if (q.Yeni && q.Sahip == null && alan.Contains(q.Bas) && !_vitesRect.Contains(q.Bas))
                    {
                        q.Sahip = "joy";
                        p = q;
                        break;
                    }
            }
            Vector2 cizimMerkez = _joyMerkez;
            bool kumandaSurdu = false;
            if (p != null && !p.Bitti)
            {
                if (_otoIzleme) _otoIzleme = false;
                var d = p.Simdi - _joyMerkez;
                var ham = Vector2.ClampMagnitude(d / R, 1f);
                ham.y = -ham.y;
                if (ham.magnitude < 0.08f)
                {
                    _joy = Vector2.zero;
                }
                else
                {
                    // İleri/geri sürerken küçük el titremelerinde düz çizgiyi koruyan ölü bölge + yumuşak dönüş eğrisi
                    float ax = Mathf.Abs(ham.x);
                    float ay = Mathf.Abs(ham.y);
                    float esikX = mobil ? (ay > 0.16f ? 0.24f : 0.09f) : (ay > 0.20f ? 0.17f : 0.08f);
                    float powX = mobil ? 1.55f : 1.35f;
                    float powY = mobil ? 1.25f : 1.0f;
                    float jx = ax <= esikX ? 0f : Mathf.Sign(ham.x) * Mathf.Pow((ax - esikX) / (1f - esikX), powX);
                    float jy = ay <= 0.08f ? 0f : Mathf.Sign(ham.y) * Mathf.Pow((ay - 0.08f) / 0.92f, powY);
                    _joy = new Vector2(jx, jy);
                }
            }
            else if (_demoJoy.HasValue)
            {
                _joy = _demoJoy.Value;
            }
            else if (_girdi && _alanId == "" && OyunGirdisi.Surus() != Vector2.zero)
            {
                // Kumanda: R2 gaz, L2 geri, sol çubuk dönüş (hepsi orantılı). Dokunuş gibi oto-turu da keser.
                if (_otoIzleme) _otoIzleme = false;
                _joy = OyunGirdisi.Surus();
                kumandaSurdu = true;
            }
            else if (_otoIzleme && _mod == KaynakModu.Kayit && _katman == Katman.Yok)
            {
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
            // Kumanda bırakılınca son değer korunur (vites kumandanın son seçtiği yerde kalır); başka girdiyle sürülünce kapanır
            if (kumandaSurdu) tur.KumandaSurus = true;
            else if (_joy != Vector2.zero || !OyunGirdisi.Bagli) tur.KumandaSurus = false;
            tur.Sur(_katman == Katman.Yok ? _joy : Vector2.zero);
            bool aktif = _joy.sqrMagnitude > 0.01f;
            Daire(cizimMerkez, R, new Color(0.02f, 0.03f, 0.04f, mobil ? 0.62f : 0.52f));
            Halka(cizimMerkez, R, aktif ? Kehribar : PirincSoluk, mobil ? 2.6f : 1.8f);
            if (Vurgula(EgitimVurgu.Joystick)) VurguCiz(new Rect(cizimMerkez.x - R, cizimMerkez.y - R, R * 2f, R * 2f), R);
            Halka(cizimMerkez, R - 10f, new Color(1, 1, 1, 0.08f), 1f);
            // İnce yön çizgileri
            Kutu(new Rect(cizimMerkez.x - 1.5f, cizimMerkez.y - R + 10f, 3f, 12f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.55f));
            Kutu(new Rect(cizimMerkez.x - 1.5f, cizimMerkez.y + R - 22f, 3f, 12f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.30f));
            Kutu(new Rect(cizimMerkez.x - R + 10f, cizimMerkez.y - 1.5f, 12f, 3f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.30f));
            Kutu(new Rect(cizimMerkez.x + R - 22f, cizimMerkez.y - 1.5f, 12f, 3f), new Color(Pirinc.r, Pirinc.g, Pirinc.b, 0.30f));
            float topR = mobil ? 52f : 38f;
            var tp = cizimMerkez + new Vector2(_joy.x, -_joy.y) * (R * 0.72f);
            Daire(tp, topR, aktif ? new Color(0.24f, 0.20f, 0.12f, 0.90f) : new Color(0.08f, 0.10f, 0.12f, 0.80f));
            Halka(tp, topR, aktif ? Kehribar : Pirinc, mobil ? 2.6f : 2f);
            Daire(tp, mobil ? 8f : 6f, aktif ? Kehribar : PirincSoluk);
        }

        void YakalamaCiz()
        {
            bool mobil = MobilGorunum;
            var s = tur.Slotlar[tur.SeciliYakalama];
            float en = mobil ? 600f : 520f;
            float yh = YakalamaPanelBoy;
            // Beklerken ne yapılacağı zaten sağ alttaki alet şeridinde yazar, ikinci kez yazılmaz
            if (!YakalamaCubuklu) return;
            var r = new Rect((W - en) * 0.5f, YakalamaPanelAlt - yh, en, yh);
            bool pencere = tur.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi;
            bool doluyor = tur.YakalamaDoluyor;
            Kutu(r, pencere ? new Color(0.18f, 0.13f, 0.04f, 0.92f) : new Color(0.05f, 0.06f, 0.08f, 0.88f), 18f);
            Cerceve(r, pencere || doluyor ? Kehribar : Bakir, 18f, pencere ? 2.6f : 2f);
            Yaz(new Rect(r.x + 20, r.y + 8, en - 40, mobil ? 30 : 26), Buyuk(s.Ad) + "  ·  " + DurumAdi(tur.YakalamaDurum), mobil ? 22 : 20, Metin, TextAnchor.MiddleLeft, _mono);
            string ipucu = tur.YakalamaIpucuCanli;
            Color ipucuRenk = pencere ? Kehribar : doluyor ? Yesil : new Color(0.95f, 0.78f, 0.52f);
            Yaz(new Rect(r.x + 20, r.y + (mobil ? 40 : 34), en - 40, mobil ? 28 : 24), ipucu, mobil ? 20 : 18, ipucuRenk, TextAnchor.MiddleLeft, _govde);
            var d = new Rect(r.x + 20, r.y + (mobil ? 76 : 64), en - 40, mobil ? 18 : 15);
            Kutu(d, new Color(1, 1, 1, 0.15f), 8f);
            Kutu(new Rect(d.x, d.y, d.width * tur.YakalamaDolum, d.height), pencere ? Yesil : Kehribar, 8f);
            var t = new Rect(r.x + 20, r.y + (mobil ? 104 : 88), en - 40, mobil ? 12 : 10);
            Kutu(t, new Color(1, 1, 1, 0.1f), 6f);
            Kutu(new Rect(t.x, t.y, t.width * tur.YakalamaTehlike, t.height), Bakir, 6f);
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

        Texture2D _kiragi;
        /// <summary>Kamera camında kenardan içeri büyüyen kırağı: ince dallı buz damarları.</summary>
        static Texture2D KiragiYap()
        {
            const int en = 512, boy = 256;
            var t = new Texture2D(en, boy, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Kiragi" };
            var px = new Color32[en * boy];
            float Damar(float x, float y) { float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x, y) - 1f); return r * r * r; }
            for (int j = 0; j < boy; j++)
                for (int i = 0; i < en; i++)
                {
                    float x = i / (float)en * 2f, y = j / (float)boy;
                    float dx = x - 1f, dy = (y - 0.5f) * 2f;
                    float kenar = Mathf.InverseLerp(0.62f, 1.25f, Mathf.Sqrt(dx * dx * 0.85f + dy * dy * 0.75f));
                    float bx = x + 0.10f * Mathf.PerlinNoise(x * 5f + 7f, y * 5f), by = y + 0.10f * Mathf.PerlinNoise(x * 5f, y * 5f + 31f);
                    float d = Mathf.Max(Damar(bx * 7f, by * 7f + 3f), 0.85f * Mathf.Max(Damar(bx * 17f + 5f, by * 17f), Damar(bx * 34f, by * 34f + 9f)));
                    float a = Mathf.Clamp01(kenar * 1.15f - 0.38f * (1f - d)) * Mathf.Lerp(0.55f, 1f, d);
                    px[j * en + i] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        void EkranEtkileri()
        {
            var tam = new Rect(-40, -40, W + 80, H + 80);
            if (tur.Karanlik01 > 0.01f) Kutu(tam, new Color(0, 0, 0, tur.Karanlik01 * 0.92f));
            if (tur.KayitKarartma01 > 0.01f) Kutu(tam, new Color(0.008f, 0.012f, 0.018f, tur.KayitKarartma01));
            if (tur.Buz01 > 0.01f) GUI.DrawTexture(tam, _kiragi != null ? _kiragi : _kiragi = KiragiYap(), ScaleMode.StretchToFill, true, 0f, new Color(0.80f, 0.91f, 0.98f, tur.Buz01 * 0.88f), 0f, 0f);
            CatlakCiz();
            float hasar = tur.Sarsinti;
            if (hasar > 0.05f) GUI.DrawTexture(tam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.8f, 0.1f, 0.05f, hasar * 0.7f), 0f, 0f);
            // Arkadan yaklaşan tehlike: ok ya da yazı olmadan alt/yan kenarda yumuşak nabızlı soğuk-kızıl atmosfer gölgesi
            if (tur.ArkaTehlike01 > 0.04f && !tur.Guvende && !tur.Robot.Bozuldu)
            {
                float a01 = tur.ArkaTehlike01;
                float nabizA = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(4.2f, 10f, a01));
                float mx = W * (0.5f + Mathf.Clamp(tur.ArkaTehlikeYon, -1f, 1f) * 0.42f);
                float my = H * 0.96f;
                float gen = Mathf.Lerp(560f, 920f, a01);
                float yuk = Mathf.Lerp(280f, 520f, a01);
                var renkA = Color.Lerp(new Color(0.32f, 0.52f, 0.76f), new Color(0.86f, 0.18f, 0.14f), a01 * 0.85f);
                renkA.a = Mathf.Clamp01(a01 * 0.68f * nabizA);
                GUI.DrawTexture(new Rect(mx - gen * 0.5f, my - yuk * 0.5f, gen, yuk), StillhouseGorsel.Yuvarlak, ScaleMode.StretchToFill, true, 0f, renkA, 0f, 0f);
            }
            // Gerçek analog RF kamera karıncalanması ve parazit (sinyal zayıfladıkça karıncalanma artar!)
            float sinyalZayif = Mathf.InverseLerp(0.55f, 0.12f, Mathf.Min(_kaynak != null ? _kaynak.Sinyal : 1f, tur.Sinyal01));
            float par = Mathf.Max(Mathf.Max(tur.Parazit01, tur.Statik01), sinyalZayif * 0.72f);
            if (par > 0.02f)
            {
                if (_karinca != null)
                {
                    var eskiRenk = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(par * 0.44f));
                    float ox = UnityEngine.Random.Range(0f, 1f);
                    float oy = UnityEngine.Random.Range(0f, 1f);
                    GUI.DrawTextureWithTexCoords(tam, _karinca, new Rect(ox, oy, W / 260f, H / 260f));
                    GUI.color = eskiRenk;
                }
                int n = Mathf.RoundToInt(4 + par * 26);
                for (int i = 0; i < n; i++)
                {
                    float y = UnityEngine.Random.Range(0f, H);
                    float h = UnityEngine.Random.Range(1f, 3f + 12f * par);
                    Kutu(new Rect(0, y, W, h), new Color(1, 1, 1, UnityEngine.Random.Range(0.03f, 0.16f) * par));
                }
                if (tur.Statik01 > 0.5f) Kutu(tam, new Color(0.5f, 0.5f, 0.5f, 0.25f * tur.Statik01));
            }
            if (tur.FotoFlas > 0.01f) Kutu(tam, new Color(1, 1, 1, tur.FotoFlas * 0.9f));
            if (tur.Kamasma01 > 0.01f)
            {
                // Göz kamaşması meşalenin durduğu yerden yayılır, düz gri perde değil
                Kutu(tam, new Color(1f, 0.90f, 0.70f, tur.Kamasma01 * 0.34f));
                var km = new Vector2(W * 0.5f, H * 0.42f);
                if (kamera != null && tur.Aktor != null)
                {
                    var ep = kamera.WorldToScreenPoint(new Vector3(tur.Aktor.Konum2.x, 0.30f, tur.Aktor.Konum2.y));
                    if (ep.z > 0f) km = new Vector2(ep.x / _s, (Screen.height - ep.y) / _s);
                }
                foreach (float b in new[] { 2.6f, 1.3f, 0.55f })
                {
                    float kb = H * b * (0.94f + 0.06f * Mathf.Sin(Time.unscaledTime * 9f + b * 5f));
                    GUI.DrawTexture(new Rect(km.x - kb * 0.5f, km.y - kb * 0.5f, kb, kb), StillhouseGorsel.Yuvarlak, ScaleMode.StretchToFill, true, 0f, new Color(1f, 0.94f, 0.80f, tur.Kamasma01 * 0.80f), 0f, 0f);
                }
            }
            if (tur.Saklaniyor)
            {
                // Seçenek 2 (dengeli yumuşak doz): saklandığını anında hissettiren ama göz yormayan camgöbeği sinyal örtüsü
                bool mobilSaklan = MobilGorunum;
                float nabiz = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 2.2f);
                GUI.DrawTexture(tam, _vinyet, ScaleMode.StretchToFill, true, 0f, new Color(0.12f, 0.58f, 0.68f, 0.54f * nabiz), 0f, 0f);
                Cerceve(new Rect(5, 5, W - 10, H - 10), new Color(0.30f, 0.88f, 0.96f, 0.26f * nabiz), 20f, 2.5f);
                float sbw = mobilSaklan ? 490f : 410f;
                float sbh = mobilSaklan ? 50f : 38f;
                var sb = new Rect((W - sbw) * 0.5f, tur.EgitimAktif ? EgitimKartAlt + 12f : 84f, sbw, sbh);
                Kutu(sb, new Color(0.03f, 0.08f, 0.10f, 0.84f), sbh * 0.5f);
                Cerceve(sb, new Color(0.32f, 0.88f, 0.96f, 0.66f * nabiz), sbh * 0.5f, 1.6f);
                Yaz(sb, "●  KULE SİNYALİNDE SAKLANIYORSUN", mobilSaklan ? 20 : 16, new Color(0.74f, 0.96f, 1f, 0.96f), TextAnchor.MiddleCenter, _mono);
            }
            else if (tur.KapiGuvenli && !(tur.Ayar != null && tur.Ayar.SahaEgitimi))
            {
                bool mobilSaklan = MobilGorunum;
                float sbw = mobilSaklan ? 420f : 340f;
                float sbh = mobilSaklan ? 46f : 36f;
                var sb = new Rect((W - sbw) * 0.5f, mobilSaklan ? 88f : 78f, sbw, sbh);
                Kutu(sb, new Color(0.03f, 0.08f, 0.10f, 0.76f), sbh * 0.5f);
                Cerceve(sb, new Color(0.32f, 0.88f, 0.96f, 0.52f), sbh * 0.5f, 1.4f);
                Yaz(sb, "●  KAPI GÜVENLİ ALANI", mobilSaklan ? 19 : 15, new Color(0.74f, 0.96f, 1f, 0.92f), TextAnchor.MiddleCenter, _mono);
            }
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

            // Üst deri kenarında gerçek kitap ayraç sekmeleri (DEFTER / KİTAP / FOTOĞRAFLAR / KAPAT)
            bool mobil = MobilGorunum;
            float sx = W - _sagBosluk - 36f;
            float sekH = mobil ? 64f : 48f;
            string fotoSekAd = tur.Fotograflar.Count > 0 ? $"FOTO ({tur.Fotograflar.Count}/{TurOyunu.MaksFoto})" : "FOTOĞRAFLAR";
            var sek1 = new Rect(sx - (mobil ? 770f : 710f), 16f, mobil ? 182f : 166f, sekH);
            var sek2 = new Rect(sx - (mobil ? 574f : 532f), 16f, mobil ? 182f : 166f, sekH);
            var sek3 = new Rect(sx - (mobil ? 378f : 354f), 16f, mobil ? 228f : 218f, sekH);
            var kap = new Rect(sx - (mobil ? 136f : 124f), 16f, mobil ? 136f : 124f, sekH);
            if (AyraSekme(sek1, "DEFTER", _defterSekme == 0)) _defterSekme = 0;
            if (AyraSekme(sek2, "KİTAP", _defterSekme == 1)) _defterSekme = 1;
            if (AyraSekme(sek3, fotoSekAd, _defterSekme == 2)) _defterSekme = 2;
            var defterHizli = tur.Cekirdek.Defter;
            bool alistirmaDefter = tur.Ayar != null && tur.Ayar.SahaEgitimi;
            Kutu(kap, new Color(0.08f, 0.06f, 0.04f, 0.88f), 8f);
            Cerceve(kap, Pirinc, 8f, 1.5f);
            Yaz(kap, "KAPAT", mobil ? 24 : 21, Kagit, TextAnchor.MiddleCenter, _mono);
            if (alistirmaDefter)
            {
                bool teshisAdimi = tur.EgitimAdim == EgitimAdimi.Teshis;
                if (_defterSekme == 1 && teshisAdimi) _egKitapGordu = true;
                else if (!teshisAdimi) _egKitapGordu = false;
                if (tur.EgitimDefteriBitti) VurguCiz(kap, 8f);
                else if (teshisAdimi && !defterHizli.SeciliTeshis.HasValue && !_egKitapGordu) VurguCiz(sek2, 8f);
                else if (_defterSekme != 0) VurguCiz(sek1, 8f);
            }
            if (Tik(kap)) { _katman = Katman.Yok; return; }
            OdakOnceligi(kap, -1);
            // Kumanda LB / RB: önceki / sonraki sekme
            if (_alanId == "")
            {
                int sekAdim = OyunGirdisi.YuvaAdimi;
                if (sekAdim != 0) { _defterSekme = (_defterSekme + sekAdim + 3) % 3; ses?.DefterAcildi(); }
            }

            if (_defterSekme == 1)
            {
                KitapIkiSayfaCiz(ref _defterKitapKaydir);
                return;
            }
            if (_defterSekme == 2)
            {
                FotoIkiSayfaCiz();
                return;
            }

            var solSayfa = new Rect(W * 0.088f, H * 0.125f, W * 0.392f, H * 0.755f);
            var sagSayfa = new Rect(W * 0.522f, H * 0.125f, W * 0.392f, H * 0.755f);
            var defter = tur.Cekirdek.Defter;

            // --- SOL SAYFA: SAHA KANITLARI (ikon yok — el yazısı/daktilo dedektif kontrol listesi!)
            Yaz(new Rect(solSayfa.x, solSayfa.y, solSayfa.width, 44), "SAHA KANITLARI", 34, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Yaz(new Rect(solSayfa.x, solSayfa.y + 44, solSayfa.width, 24), "Satıra dokunarak işaretle:  DOĞRULANDI  /  ELENDİ  /  BOŞ", 16, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            if (tur.Ayar?.Dosya != null && tur.Ayar.Dosya.Rica != Rica.Yok)
            {
                // Müşterinin ricası el yazısıyla sayfanın kenarında durur, bozulunca üstü çizilir
                string rk = Dil.Hazir(Dil.Cevir(tur.Ayar.Dosya.RicaKisa));
                var rf = _elFont ?? _kitapFont;
                var rr = new Rect(solSayfa.xMax - 420f, solSayfa.y - 2f, 420f, 46f);
                bool bozuk = tur.RicaBozuldu;
                Yaz(rr, rk, 27, bozuk ? MurekkepSoluk : new Color(0.16f, 0.22f, 0.42f, 0.95f), TextAnchor.MiddleRight, rf);
                float ren = Mathf.Min(rr.width, YaziEni(rk, 27, rf));
                if (bozuk) Kutu(new Rect(rr.xMax - ren, rr.center.y, ren, 2.5f), MurekkepKirmizi);
            }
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
                if (alistirmaDefter && tur.EgitimEnerjisi == e && isr != DefterIsareti.Var) VurguCiz(sr, 8f);
                if (Tik(sr)) { tur.DefterIsaret(e); ses?.DefterAcildi(); }
            }

            // --- SAĞ SAYFA: OLASI TÜRLER (fotoğrafsız & ikonsuz, 2 sütun x 5 satır gerçek dedektif dizini!)
            var aday = defter.UyanYaratiklar();
            Yaz(new Rect(sagSayfa.x, sagSayfa.y, sagSayfa.width, 44), $"OLASI TÜRLER  ({aday.Count})", 34, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Yaz(new Rect(sagSayfa.x, sagSayfa.y + 44, sagSayfa.width, 24), "Kanıtlara uyan türler kalır  ·  Teşhis için türe dokun", 16, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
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

                // 3 enerji sade metin dizisi — doğrulanmış enerji yeşil ve kalın
                var parcalar = new List<string>();
                for (int j = 0; j < y.Enerjiler.Length; j++)
                {
                    var ej = y.Enerjiler[j];
                    string ad = TurOyunu.EnerjiAdi(ej);
                    bool isVar = defter.IsaretGetir(ej) == DefterIsareti.Var;
                    if (uyar && isVar)
                        parcalar.Add($"<color=#247040><b>{ad}✓</b></color>");
                    else
                        parcalar.Add(ad);
                }
                Yaz(new Rect(k.x + 12, k.y + 54, k.width - 20, 36), string.Join("  ·  ", parcalar), 19, uyar ? MurekkepSoluk : new Color(0.45f, 0.39f, 0.32f, 0.40f), TextAnchor.MiddleLeft, _kitapFont);

                if (Tik(k)) tur.Teshis(sec ? (YaratikId?)null : y.Id);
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

        /// <summary>Seçenek 3-B: İki sayfada tek bakışta 3 büyük fotoğraf çerçevesi + sağ altta film özeti.</summary>
        void FotoIkiSayfaCiz()
        {
            var solSayfa = new Rect(W * 0.088f, H * 0.125f, W * 0.392f, H * 0.755f);
            var sagSayfa = new Rect(W * 0.522f, H * 0.125f, W * 0.392f, H * 0.755f);

            Yaz(new Rect(solSayfa.x, solSayfa.y, solSayfa.width, 40), "SAHA FOTOĞRAFLARI", 32, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Kutu(new Rect(solSayfa.x, solSayfa.y + 44, solSayfa.width, 1.5f), MurekkepCizgi);

            float basY = solSayfa.y + 58f;
            float kartH = (solSayfa.height - 76f) * 0.5f;
            var r0 = new Rect(solSayfa.x, basY, solSayfa.width, kartH - 10f);
            var r1 = new Rect(solSayfa.x, basY + kartH + 8f, solSayfa.width, kartH - 10f);
            var r2 = new Rect(sagSayfa.x, basY, sagSayfa.width, kartH - 10f);
            var ozetR = new Rect(sagSayfa.x, basY + kartH + 8f, sagSayfa.width, kartH - 10f);

            Yaz(new Rect(sagSayfa.x, sagSayfa.y, sagSayfa.width, 40), $"FİLM KAYDI  ({tur.FotoSayisi}/{TurOyunu.MaksFoto})", 32, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Kutu(new Rect(sagSayfa.x, sagSayfa.y + 44, sagSayfa.width, 1.5f), MurekkepCizgi);

            var kutular = new[] { r0, r1, r2 };
            for (int i = 0; i < 3; i++)
            {
                var r = kutular[i];
                bool varMi = i < tur.Fotograflar.Count;
                Kutu(r, varMi ? new Color(0.95f, 0.93f, 0.88f, 0.96f) : new Color(0.84f, 0.80f, 0.72f, 0.55f), 6f);
                Cerceve(r, varMi ? new Color(0.45f, 0.38f, 0.30f, 0.55f) : new Color(0.45f, 0.38f, 0.30f, 0.28f), 6f, 1.5f);
                if (varMi)
                {
                    var fk = tur.Fotograflar[i];
                    // Kare kendi oranında (3:2) ve olabildiğince büyük, yazısı yanında
                    float ih = Mathf.Min(r.height - 24f, r.width * 0.70f / 1.5f);
                    var imgR = new Rect(r.x + 12f, r.y + (r.height - ih) * 0.5f, ih * 1.5f, ih);
                    Kutu(imgR, new Color(0.06f, 0.06f, 0.07f, 1f), 3f);
                    if (fk.Doku != null) GUI.DrawTexture(imgR, fk.Doku, ScaleMode.ScaleAndCrop, false);
                    Color bRenk = fk.Tehlike ? MurekkepKirmizi : fk.Gecerli ? new Color(0.14f, 0.42f, 0.24f) : MurekkepSoluk;
                    float yx = imgR.xMax + 18f, yw = r.xMax - yx - 14f;
                    Yaz(new Rect(yx, imgR.y + 8f, yw, 92f), fk.Baslik, 23, bRenk, TextAnchor.UpperLeft, _baslik, true);
                    Yaz(new Rect(yx, imgR.y + 108f, yw, imgR.height - 116f), fk.Detay, 18, MurekkepSoluk, TextAnchor.UpperLeft, _kitapFont, true);
                }
                else
                {
                    Yaz(r, $"BOŞ FİLM KARESİ  #{i + 1}", 20, new Color(0.45f, 0.39f, 0.32f, 0.52f), TextAnchor.MiddleCenter, _mono);
                }
            }

            // Sağ alt: Film özeti
            Kutu(ozetR, new Color(0.84f, 0.80f, 0.72f, 0.52f), 8f);
            Cerceve(ozetR, MurekkepCizgi, 8f, 1.4f);
            float oy = ozetR.y + 24f;
            Yaz(new Rect(ozetR.x + 24f, oy, ozetR.width - 48f, 34f), "FİLM ÖZETİ", 26, Murekkep, TextAnchor.MiddleLeft, _kitapBaslikFont);
            Kutu(new Rect(ozetR.x + 24f, oy + 40f, ozetR.width - 48f, 1.2f), MurekkepCizgi);
            Yaz(new Rect(ozetR.x + 24f, oy + 58f, ozetR.width - 48f, 30f), $"Geçerli kanıt karesi:  {tur.FotoSayisi} / {TurOyunu.MaksFoto}", 21, Murekkep, TextAnchor.MiddleLeft, _kitapFont);
            Yaz(new Rect(ozetR.x + 24f, oy + 96f, ozetR.width - 48f, 30f), $"Fotoğraf kazancı:  +{tur.FotoGeliri} SK", 21, new Color(0.55f, 0.34f, 0.10f), TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(ozetR.x + 24f, oy + 142f, ozetR.width - 48f, 88f), "Varlık görünürken çekilen kareler tur sonu ödemesine eklenir. Saldırı anında çekilen kareler daha yüksek prim verir.", 19, MurekkepSoluk, TextAnchor.UpperLeft, _kitapFont, true);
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
            bool mobil = MobilGorunum;
            var r = KatmanKutusu(mobil ? 1240f : 960f, mobil ? 740f : 620f, "Menü");
            float y = r.y + (mobil ? 124f : 116f);
            float btnH = mobil ? 92f : 76f;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, mobil ? 96f : 84f), "DEVAM ET", true, true, 34)) _katman = Katman.Yok;
            y += mobil ? 126f : 116f;
            Baslik(new Rect(r.x + 40, y, 600, 30), "SES SEVİYESİ", 22);
            y += 38;
            SesKaydiriciCiz(new Rect(r.x + 40, y, r.width - 80, mobil ? 70f : 64f), "menu_ses");
            y += mobil ? 116f : 108f;
            bool kurulum = tur.Ayar != null && tur.Ayar.KuleKurulum;
            if (Tus(new Rect(r.x + 40, y, r.width - 80, btnH), kurulum ? "KULE KURULUMUNDAN ÇIK" : "İŞİ BIRAK (ÖDEME YOK)"))
                Onayla(kurulum ? "Kurulumdan çıkılsın mı?" : "İş bırakılsın mı?",
                    kurulum ? "Kule bağlantısı kaydedilmeden ofise dönülür." : "Bu iş için rapor yazılmaz, ödeme alınmaz. İşi bitirip rapor yazmak için Kapı'ya dönmelisin.",
                    kurulum ? "ÇIK" : "BIRAK", TuruBirak);
            y += btnH + 18f;
            if (_robotlu && Tus(new Rect(r.x + 40, y, r.width - 80, btnH), "ROBOTU KAPAT", false, RobotBagli))
                Onayla("Robot kapatılsın mı?", "Tur biter ve robot güvenli biçimde kapanır. Yeniden açmak için güç tuşuna basman gerekir.", "KAPAT", RobotuKapat);
        }

        readonly Slot[] _portalSlot = new Slot[3];
        bool _portalSlotHazir;

        void KapiKatmani()
        {
            if (!_portalSlotHazir)
            {
                for (int i = 0; i < 3; i++) _portalSlot[i] = tur.Slotlar[i];
                _portalSlotHazir = true;
            }
            bool mobil = MobilGorunum;
            var r = KatmanKutusu(mobil ? 1480f : 1080f, mobil ? 930f : 810f, "Kapı");
            float x = r.x + 40f, w = r.width - 80f;

            // 1) Üst eylem: İşi Bitir ve (hasarlıysa yanında) Gövdeyi Onar
            float ustBtnH = mobil ? 88f : 78f;
            bool egPortal = tur.EgitimAktif && tur.EgitimAdim == EgitimAdimi.Portal, egDon = tur.EgitimAktif && tur.EgitimAdim == EgitimAdimi.Don;
            bool hasarli = tur.Robot != null && tur.Robot.Hasar > 0 && !tur.Robot.Bozuldu;
            float ustY = r.y + (mobil ? 116f : 108f);
            float bitirW = hasarli ? w * 0.56f - 8f : w;
            var bitirR = new Rect(x, ustY, bitirW, ustBtnH);
            if (egDon) VurguCiz(bitirR, 14f);
            if (Tus(bitirR, "İŞİ BİTİR VE RAPOR YAZ", true, !tur.EgitimAktif || egDon, hasarli ? 26 : 30))
            {
                _portalSlotHazir = false;
                _katman = Katman.Yok;
                TuruBitir();
                return;
            }
            if (hasarli)
            {
                int tUcret = (tur.Ayar.Egitim || tur.Ayar.SahaEgitimi) ? 0 : Ilerleme.KapiTamirUcreti(tur.Robot.Hasar);
                string tMetin = tUcret == 0
                    ? $"GÖVDEYİ ONAR ({tur.Robot.Hasar} HASAR · ÜCRETSİZ)"
                    : $"GÖVDEYİ ONAR ({tur.Robot.Hasar} HASAR · -{tUcret} SK)";
                var onarR = new Rect(x + bitirW + 16f, ustY, w - bitirW - 16f, ustBtnH);
                if (Tus(onarR, tMetin, false, !egDon, 20))
                {
                    tur.KapiGovdeTamirEt(false);
                    _portalSlotHazir = false;
                    _katman = Katman.Yok;
                    return;
                }
            }

            // 2) Portal: pil tazele + gövde onar + istediğin aletleri DEĞİŞTİR!
            float py = r.y + (mobil ? 228f : 212f);
            Kutu(new Rect(x, py - 12f, w, 1.5f), CelikCizgi);
            int ucret = Ilerleme.PortalUcreti;
            Yaz(new Rect(x, py, w - 220f, 34), "PORTAL  ·  PİL, ONARIM VE EKİPMAN DEĞİŞİMİ", 20, Pirinc, TextAnchor.MiddleLeft, _mono);
            KrediGosterSag(r.xMax - 40f, py - 4f, Ilerleme.V.Para, 26);

            // Robotun 3 slotu (dokunup çıkarabilirsin)
            float sy = py + 46f;
            float sw = (w - 28f) / 3f;
            float slH = mobil ? 84f : 74f;
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(x + i * (sw + 14f), sy, sw, slH);
                bool d = _portalSlot[i].Dolu;
                Kutu(sr, CelikAcik, 12f);
                Cerceve(sr, d ? (_portalSlot[i].Yakalama ? Bakir : Kehribar) : CelikCizgi, 12f, 1.8f);
                if (d)
                {
                    Ikon(new Rect(sr.x + 12, sr.y + (slH - 52f) * 0.5f, 52, 52), SlotIkon(_portalSlot[i]));
                    Yaz(new Rect(sr.x + 74, sr.y + 12, sw - 84, 30), Buyuk(_portalSlot[i].Ad), 20, Metin, TextAnchor.MiddleLeft, _baslik);
                    Yaz(new Rect(sr.x + 74, sr.y + 44, sw - 84, 24), "çıkar", 15, Soluk, TextAnchor.MiddleLeft, _mono);
                    if (Tik(sr)) _portalSlot[i] = default;
                }
                else Yaz(sr, $"SLOT {i + 1} BOŞ", 18, Soluk, TextAnchor.MiddleCenter, _mono);
            }

            // Seçilebilir alet satırı (5 Tür aleti + açıksa 5 Yakalama aleti)
            bool yakAcik = (tur.Ayar != null && tur.Ayar.YakalamaIsi) || Ilerleme.Seviye >= Ilerleme.YakalamaSeviyesi || tur.EgitimAktif;
            bool Secili(Slot sl) => Array.Exists(_portalSlot, q => q.Dolu && q.Yakalama == sl.Yakalama && q.Alet == sl.Alet);
            bool Istenen(Slot sl) => sl.Yakalama ? sl.Alet == (int)YakalamaAleti.Termos : sl.Alet == (int)TurAleti.Diyapazon;
            float ay = sy + slH + 18f;
            float ke = (w - 4 * 10f) / 5f;
            float kartH = mobil ? 112f : 92f;
            void PortalSecimButonu(Rect br, Slot sl, bool etkin)
            {
                bool secili = Secili(sl);
                if (egPortal && !secili && Istenen(sl)) VurguCiz(br, 10f);
                Kutu(br, secili ? new Color(0.20f, 0.25f, 0.22f, 0.95f) : new Color(0.08f, 0.10f, 0.12f, etkin ? 0.90f : 0.40f), 10f);
                Cerceve(br, secili ? (sl.Yakalama ? Bakir : Kehribar) : CelikCizgi, 10f, secili ? 2f : 1.2f);
                float ikB = mobil ? 56f : 48f;
                Ikon(new Rect(br.x + (br.width - ikB) * 0.5f, br.y + 10f, ikB, ikB), SlotIkon(sl), etkin ? Color.white : new Color(1, 1, 1, 0.22f));
                Yaz(new Rect(br.x + 4, br.yMax - 32f, br.width - 8, 28f), Buyuk(sl.Ad), 17, etkin ? Metin : Soluk, TextAnchor.MiddleCenter, _baslik);
                if (etkin && Tik(br))
                {
                    for (int k = 0; k < 3; k++)
                        if (_portalSlot[k].Dolu && _portalSlot[k].Yakalama == sl.Yakalama && _portalSlot[k].Alet == sl.Alet) { _portalSlot[k] = default; return; }
                    for (int k = 0; k < 3; k++)
                        if (!_portalSlot[k].Dolu) { _portalSlot[k] = sl; ses?.CemberSecildi(); return; }
                    ses?.DonanimUyariCal();
                }
            }
            for (int i = 0; i < 5; i++)
                PortalSecimButonu(new Rect(x + i * (ke + 10f), ay, ke, kartH), Slot.Tur((TurAleti)i), true);
            for (int i = 0; i < 5; i++)
                PortalSecimButonu(new Rect(x + i * (ke + 10f), ay + kartH + 14f, ke, kartH), Slot.Yak((YakalamaAleti)i), yakAcik);

            // Alt aksiyonlar
            float altH = mobil ? 78f : 64f;
            float altY = r.yMax - (altH + 28f);
            float donW = mobil ? 284f : 240f;
            if (Tus(new Rect(x, altY, donW, altH), "SAHAYA DÖN", false, true, 22))
            {
                _portalSlotHazir = false;
                _katman = Katman.Yok;
                return;
            }
            string pt = ucret == 0
                    ? "PORTALI AÇ  ·  YENİ EKİPMAN & PİL  (ÜCRETSİZ)"
                    : Ilerleme.V.Para >= ucret
                        ? $"PORTALI AÇ  ·  YENİ EKİPMAN & PİL  (-{ucret} SK)"
                        : $"PORTALI AÇ  ·  YENİ EKİPMAN & PİL  (-{ucret} SK AVANS)";
            var portalR = new Rect(x + donW + 18f, altY, w - donW - 18f, altH);
            if (egPortal && Secili(Slot.Tur(TurAleti.Diyapazon)) && Secili(Slot.Yak(YakalamaAleti.Termos))) VurguCiz(portalR, 14f);
            if (Tus(portalR, pt, false, !egDon, 23)) PortaliAc();
        }

        void PortaliAc()
        {
            if (tur.PortalAc() < 0) return;
            tur.PilYenile();
            if (tur.Robot.Hasar > 0) tur.KapiGovdeTamirEt(true);
            tur.SlotlariGuncelle(_portalSlot);
            for (int i = 0; i < 3; i++) _yukleme[i] = _portalSlot[i];
            _portalSlotHazir = false;
            _katman = Katman.Yok;
        }

        // ------------------------------------------------------------ daktilo fişi tarzı kaydırılabilir rapor
        int _sonDaktilo;
        float _raporKaydir;
        bool _raporTakip = true;      // yazılırken fiş kendiliğinden aşağı kayar, oyuncu kaydırınca bırakır
        int _buyukFoto = -1, _buyukKlip = -1;

        /// <summary>Daktilo hizalı hesap satırı: ad, noktalar, tutar.</summary>
        static string HesapSatiri(string ad, int tutar)
        {
            string t = (tutar > 0 ? "+" : "") + tutar + " SK";
            ad = Dil.Cevir(ad);
            return "  " + ad + " " + new string('.', Mathf.Max(2, 40 - ad.Length - t.Length)) + " " + t + "\n";
        }

        static string DamgaYazisi(KayitliRapor r) => r.Dogru ? "DOĞRU" : r.Teshis < 0 ? "TEŞHİS YOK" : "HATALI";

        KayitliRapor _metinRapor;
        string _metinHazir;
        bool _metinDil;

        /// <summary>Fişin tamamı. Daktilo harf harf yazdığından çevirisi burada, satır satır kurulurken yapılır.</summary>
        string RaporMetni(KayitliRapor r)
        {
            if (_metinRapor == r && _metinDil == Dil.Ingilizce) return _metinHazir;
            _metinRapor = r;
            _metinDil = Dil.Ingilizce;
            string C(string s) => Dil.Cevir(s);
            var sb = new StringBuilder();
            void Satir(string ad, string deger) => sb.Append(C(ad).PadRight(11)).Append(": ").Append(C(deger)).Append('\n');
            void Liste(string ad, List<string> l)
            {
                if (l.Count == 0) return;
                sb.Append('\n').Append(C(ad)).Append('\n');
                foreach (var d in l) sb.Append("  - ").Append(C(d)).Append('\n');
            }
            sb.Append(C("STILLHOUSE INC.  ·  SAHA FİŞİ")).Append('\n');
            sb.Append("--------------------------------------------\n");
            Satir("DOSYA", $"#{r.IsNo:00}");
            Satir("ADRES", r.Adres);
            Satir("TARİH", r.Tarih);
            sb.Append("--------------------------------------------\n");
            Satir("TEŞHİS", r.Teshis >= 0 ? StillhouseKatalog.Getir((YaratikId)r.Teshis).Ad : "Teşhis konmadı");
            Satir("GERÇEK TÜR", StillhouseKatalog.Getir((YaratikId)r.GercekTur).Ad);
            var kanitlar = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                int v = Mathf.Clamp(r.Isaretler[i], 0, 2);
                if (v == 1) kanitlar.Add(C(TurOyunu.EnerjiAdi((Enerji)i)) + " (+)");
                else if (v == 2) kanitlar.Add(C(TurOyunu.EnerjiAdi((Enerji)i)) + " (-)");
            }
            if (kanitlar.Count == 0) Satir("KANITLAR", "İşaretlenmedi");
            else sb.Append(C("KANITLAR").PadRight(11)).Append(": ").Append(string.Join(", ", kanitlar)).Append('\n');
            if (r.YakalamaIsi) Satir("MUHAFAZA", r.Yakalama == 1 ? "yakalandı" : r.Yakalama == 3 ? "başarısız" : r.Yakalama == 4 ? "yakalandı, teslim edilemedi" : "bırakıldı");
            sb.Append(C("FOTOĞRAF").PadRight(11)).Append(": ").Append(r.Foto).Append("    ").Append(C("PORTAL")).Append(" : ").Append(r.Portal).Append('\n');
            if (r.Rica > 0) Satir("RİCA", r.RicaOldu ? "yerine getirildi" : "yerine getirilmedi");
            if (r.Bozuldu) Satir("ROBOT", "içeride kaldı");
            Liste("ÖLÇÜMLER", r.Denemeler);
            Liste("SAHA KAYDI", r.Olaylar);
            if (r.Esya >= 0 && r.Esya < Esyalar.Hepsi.Length)
                sb.Append('\n').Append(C("ROBOTUN ALTINA TAKILMIŞ")).Append("\n  - ").Append(C(Esyalar.Hepsi[r.Esya].ad)).Append('\n');
            bool dokum = r.Hesap != null && r.Hesap.Count > 0;
            if (dokum)
            {
                // Hesap tek yerde, satır satır: ne kazandırdı, ne götürdü
                sb.Append('\n').Append(C("HESAP")).Append('\n');
                foreach (var d in r.Hesap)
                {
                    int b = d.LastIndexOf('|');
                    if (b > 0 && int.TryParse(d.Substring(b + 1), out int tutar)) sb.Append(HesapSatiri(d.Substring(0, b), tutar));
                }
            }
            else if (r.Sarf != null && r.Sarf.Count > 0)
            {
                sb.Append('\n').Append(C("KULLANILAN VE GERİ GELMEYEN EKİPMAN")).Append('\n');
                foreach (var d in r.Sarf)
                {
                    var p = d.Split('|');
                    sb.Append("  - ").Append(C(p[0])).Append(" : -").Append(p.Length > 1 ? p[1] : "0").Append(" SK\n");
                }
            }
            sb.Append("--------------------------------------------\n");
            if (!dokum) sb.Append(C($"KAZANÇ : {r.Kazanc} SK   GİDER : {r.Gider} SK")).Append('\n');
            sb.Append($"NET    : {(r.Net >= 0 ? "+" : "")}{r.Net} SK     +{r.Tp} TP\n");
            sb.Append("--------------------------------------------\n");
            sb.Append(C("ŞİRKET NOTU:")).Append('\n').Append(C(r.SirketNotu));
            return _metinHazir = Dil.Hazir(sb.ToString());
        }

        void RaporEkrani()
        {
            YumusakPerde(0.74f);
            var r = _gosterilenRapor;
            if (r == null) { OfiseGec(); return; }
            string metin = RaporMetni(r);
            float gecen = Time.unscaledTime - _raporBaslangic;
            int n = Mathf.Min(metin.Length, Mathf.FloorToInt(gecen * 110f));
            bool bitti = n >= metin.Length;
            if (n / 6 > _sonDaktilo && !bitti) { _sonDaktilo = n / 6; ses?.DaktiloTusCal(); }

            // Dar, gerçek daktilo makbuzu / arşiv fişi oranı
            bool mobil = MobilGorunum;
            float fisEn = mobil ? 1040f : 820f;
            var k = new Rect((W - fisEn) * 0.5f, 36f, fisEn, H - 72f);
            Kutu(k, Kagit, 6f);
            // Üst yırtma delikli makbuz şeridi
            for (float dx = k.x + 18f; dx < k.xMax - 18f; dx += 24f)
                Daire(new Vector2(dx, k.y + 14f), 4f, new Color(0.12f, 0.10f, 0.08f, 0.45f));

            var ic = new Rect(k.x + 54f, k.y + 40f, k.width - 108f, k.height - 156f);
            Font f = _daktiloFont ?? _mono;
            string yazilan = bitti ? metin : metin.Substring(0, n);
            float mh = Yukseklik(yazilan, 22, ic.width - 14f, f);

            // Turda çekilen fotoğraflar fişin altına iğnelenir (ikişerli)
            int fotoN = bitti && r.FotoDosya != null ? r.FotoDosya.Count : 0;
            float fw = (ic.width - 14f - 22f) * 0.5f, fh = fw * 2f / 3f, fSatir = fh + 58f;
            // Robotun kaseti: yalnız az önce biten turda, fotoğrafların altında
            var kaset = bitti && ReferenceEquals(r, tur.Rapor) ? tur.Kaset : null;
            int klipN = kaset?.Doku != null ? kaset.Klipler.Count : 0;
            float kw = (ic.width - 14f - 28f) / 3f, kh = kw * 9f / 16f;
            float fotoBoy = fotoN > 0 ? 62f + ((fotoN + 1) / 2) * fSatir : 0f;
            float icerik = mh + fotoBoy + (klipN > 0 ? 62f + kh + 44f : 0f);
            float maksKay = Mathf.Max(0f, icerik - ic.height + 24f);

            // Büyütülen fotoğraf: herhangi bir yere dokununca kapanır
            if (_buyukFoto >= 0)
            {
                var bd = FotoArsivi.Getir(r, _buyukFoto);
                if (bd == null || Tik(new Rect(0, 0, W, H)) || OyunGirdisi.KapatBasti) _buyukFoto = -1;
                else
                {
                    float bw = Mathf.Min(W - 260f, (H - 220f) * 1.5f), bh = bw / 1.5f;
                    var br = new Rect((W - bw) * 0.5f, (H - bh) * 0.5f - 24f, bw, bh);
                    Kutu(new Rect(0, 0, W, H), new Color(0.01f, 0.01f, 0.02f, 0.80f));
                    Kutu(new Rect(br.x - 18f, br.y - 18f, br.width + 36f, br.height + 92f), new Color(0.95f, 0.93f, 0.88f), 5f);
                    GUI.DrawTexture(br, bd, ScaleMode.ScaleAndCrop, false);
                    Yaz(new Rect(br.x, br.yMax + 10f, br.width, 50f), FotoYazisi(r, _buyukFoto), 28, Murekkep, TextAnchor.MiddleCenter, f);
                }
                return;
            }

            // Büyütülen klip
            if (_buyukKlip >= 0)
            {
                if (_buyukKlip >= klipN || Tik(new Rect(0, 0, W, H)) || OyunGirdisi.KapatBasti) _buyukKlip = -1;
                else
                {
                    var kl = kaset.Klipler[_buyukKlip];
                    float bw = Mathf.Min(1100f, (H - 280f) * 16f / 9f), bh = bw * 9f / 16f;
                    var br = new Rect((W - bw) * 0.5f, (H - bh) * 0.5f - 30f, bw, bh);
                    Kutu(new Rect(0, 0, W, H), new Color(0.01f, 0.01f, 0.02f, 0.82f));
                    Kutu(new Rect(br.x - 16f, br.y - 16f, br.width + 32f, br.height + 32f), new Color(0.07f, 0.07f, 0.065f), 8f);
                    GUI.DrawTextureWithTexCoords(br, kaset.Doku, SahaKaseti.KareUv(kl, Time.unscaledTime - _raporBaslangic), false);
                    Yaz(new Rect(br.x, br.yMax + 24f, br.width, 46f), KlipYazisi(kl), 28, new Color(0.80f, 0.86f, 0.80f), TextAnchor.MiddleCenter, f);
                }
                return;
            }

            float once = _raporKaydir;
            Kaydir(ic, ref _raporKaydir, maksKay);
            if (Mathf.Abs(_raporKaydir - once) > 0.5f) _raporTakip = false;
            if (!bitti && _raporTakip) _raporKaydir = Mathf.Lerp(_raporKaydir, maksKay, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));

            GUI.BeginClip(ic);
            Yaz(new Rect(0, -_raporKaydir, ic.width - 14f, mh + 24f), yazilan, 22, Murekkep, TextAnchor.UpperLeft, f, true, false);
            if (fotoN > 0)
            {
                float fy = mh + 18f - _raporKaydir;
                Yaz(new Rect(0, fy, ic.width, 32f), "FOTOĞRAFLAR", 22, Murekkep, TextAnchor.MiddleLeft, f);
                fy += 44f;
                for (int i = 0; i < fotoN; i++)
                {
                    var fr = new Rect((i % 2) * (fw + 22f), fy + (i / 2) * fSatir, fw, fh);
                    if (fr.yMax + 40f < 0f || fr.y > ic.height) continue;
                    Kutu(new Rect(fr.x, fr.y, fr.width, fr.height + 42f), new Color(0.97f, 0.96f, 0.92f), 4f);
                    var doku = FotoArsivi.Getir(r, i);
                    var gr = new Rect(fr.x + 8f, fr.y + 8f, fr.width - 16f, fr.height - 8f);
                    if (doku != null) GUI.DrawTexture(gr, doku, ScaleMode.ScaleAndCrop, false);
                    else Yaz(gr, "kare bulunamadı", 18, MurekkepSoluk, TextAnchor.MiddleCenter, f);
                    Yaz(new Rect(fr.x + 8f, fr.yMax + 4f, fr.width - 16f, 34f), FotoYazisi(r, i), 18, Murekkep, TextAnchor.MiddleCenter, f);
                    float ust = Mathf.Max(0f, fr.y), alt = Mathf.Min(ic.height, fr.yMax + 42f);
                    if (doku != null && alt - ust > 40f && Tik(new Rect(ic.x + fr.x, ic.y + ust, fr.width, alt - ust))) _buyukFoto = i;
                }
            }
            if (klipN > 0)
            {
                float ky = mh + fotoBoy + 18f - _raporKaydir;
                Yaz(new Rect(0, ky, ic.width, 32f), "SAHA KASETİ", 22, Murekkep, TextAnchor.MiddleLeft, f);
                ky += 44f;
                for (int i = 0; i < klipN; i++)
                {
                    var kr = new Rect(i * (kw + 14f), ky, kw, kh);
                    if (kr.yMax + 40f < 0f || kr.y > ic.height) continue;
                    Kutu(kr, new Color(0.07f, 0.07f, 0.065f), 5f);
                    GUI.DrawTextureWithTexCoords(new Rect(kr.x + 6f, kr.y + 6f, kr.width - 12f, kr.height - 12f), kaset.Doku, SahaKaseti.KareUv(kaset.Klipler[i], Time.unscaledTime - _raporBaslangic + i * 0.7f), false);
                    Yaz(new Rect(kr.x, kr.yMax + 4f, kr.width, 32f), KlipYazisi(kaset.Klipler[i]), 17, Murekkep, TextAnchor.MiddleCenter, f);
                    float ust = Mathf.Max(0f, kr.y), alt = Mathf.Min(ic.height, kr.yMax + 36f);
                    if (alt - ust > 40f && Tik(new Rect(ic.x + kr.x, ic.y + ust, kr.width, alt - ust))) _buyukKlip = i;
                }
            }
            GUI.EndClip();

            if (maksKay > 10f)
                Yaz(new Rect(k.x + 54f, k.yMax - 92f, 340f, 56f), "↕  Yukarı / aşağı kaydır", 19, MurekkepSoluk, TextAnchor.MiddleLeft, f);
            if (bitti)
            {
                if (_sonDaktilo >= 0) { _sonDaktilo = -1; ses?.RaporDamgaCal(); if (r.Esya >= 0) ses?.DamlaCal(); }
                // Köşe ıslak damga (fişin başında durur, aşağı kaydırınca yazıyı kapatmaz)
                float da = Mathf.Clamp01(1f - _raporKaydir / 90f);
                if (da > 0.02f)
                {
                    var d = new Rect(k.xMax - 270f, k.y + 42f, 226f, 82f);
                    var esk = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-10f, d.center * _s);
                    Color dc = r.Dogru ? new Color(0.18f, 0.46f, 0.28f, 0.85f * da) : new Color(0.65f, 0.16f, 0.12f, 0.85f * da);
                    Cerceve(d, dc, 8f, 4.5f);
                    Yaz(d, DamgaYazisi(r), r.Teshis < 0 ? 34 : 42, dc, TextAnchor.MiddleCenter, _baslik);
                    GUI.matrix = esk;
                }
                var don = new Rect(k.xMax - (mobil ? 394f : 354f), k.yMax - (mobil ? 106f : 96f), mobil ? 340f : 300f, mobil ? 78f : 66f);
                if (Tus(don, "OFİSE DÖN", true, true, 26)) OfiseGec();
            }
            else if (Tik(new Rect(0, 0, W, H)))
            {
                // Dokununca fiş tamamlanır, baştan okunur
                _raporBaslangic -= 999f;
                _raporKaydir = 0f;
            }
        }

        static string KlipYazisi(SahaKaseti.Klip k) => $"{k.Ad} · {Mathf.FloorToInt(k.Zaman / 60f):00}:{Mathf.FloorToInt(k.Zaman % 60f):00}";

        static string FotoYazisi(KayitliRapor r, int i) => r.FotoNot != null && i < r.FotoNot.Count ? r.FotoNot[i] : "";

        // ------------------------------------------------------------ son
        void SonEkrani()
        {
            YumusakPerde(0.65f);
            var v = Ilerleme.V;
            var k = new Rect((W - 1300) * 0.5f, 80, 1300, H - 160);
            Kutu(k, Kagit, 10f);
            if (Ilerleme.SonSecimBekliyor)
            {
                if (!v.Okunan.Contains("teklif")) { v.Okunan.Add("teklif"); Ilerleme.Kaydet(); }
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
                : v.Op7Yakinlik >= 2
                    ? "Kartını masaya bıraktın. Robot standı boş kaldı. Bir hafta sonra tanımadığın bir adresten kısa bir e-posta geldi."
                    : "Kartını masaya bıraktın. Robot standı boş kaldı. Artık kendi adına çalışıyorsun, evler hâlâ sessiz değil.";
            // Davranış bayrağı (7 Ara kararı): çok fotoğraf çekenin kareleri sonda karşısına çıkar
            if (v.ToplamFoto >= 12)
                metin += v.Son == 1
                    ? "\n\nYeni ürün kataloğunun kapağındaki fotoğraf tanıdık. Sen çekmiştin."
                    : "\n\nÇektiğin fotoğraflar hâlâ çekmecende.";
            Yaz(new Rect(k.x + 60, k.y + 60, k.width - 120, 70), baslik, 64, Murekkep, TextAnchor.UpperLeft, _baslik);
            Yaz(new Rect(k.x + 60, k.y + 170, k.width - 120, 300), metin, 32, Murekkep, TextAnchor.UpperLeft, _govde, true);
            Yaz(new Rect(k.x + 60, k.y + 480, k.width - 120, 100), "Sürekli sözleşme açıldı: istediğin kadar iş al, zorluğu sen seç.", 28, new Color(0.4f, 0.36f, 0.3f), TextAnchor.UpperLeft, _govde, true);
            for (int i = 1; i <= 3; i++)
            {
                var b = new Rect(k.x + 60 + (i - 1) * 210, k.y + 600, 190, 80);
                bool sec = Ilerleme.AktifZorluk == i;
                Kutu(b, sec ? Murekkep : new Color(0, 0, 0, 0.1f), 12f);
                Yaz(b, Ilerleme.ZorlukAdi(i), 28, sec ? Kagit : Murekkep, TextAnchor.MiddleCenter, _baslik);
                if (Tik(b)) { v.SeciliZorluk = i; Ilerleme.Kaydet(); }
            }
            if (Tus(new Rect(k.xMax - 500, k.yMax - 130, 440, 90), "OFİSE DÖN", true)) OfiseGec();
        }
    }
}
