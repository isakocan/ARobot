using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using ARaki.AR;
using ARaki.Stillhouse;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;

namespace HizliOyun
{
    /// <summary>
    /// Tanıtım videosu çekimi: kaydedilmiş bir tur, robot olmadan ve pencere açmadan kare kare yeniden çizilir (tools/bitirme_videosu).
    /// AROBOT_CEKIM klasöründe plan.csv, pist.csv ve isaret.csv bulunur. Her kare saydam zeminli PNG olur: ar/ (sahne) ve hud/ (göstergeler).
    /// Renk önceden örtüyle çarpılmıştır, örtü doğrusal ışıktadır. Kamera görüntüsü sonradan altına konur.
    /// </summary>
    public sealed partial class Uygulama
    {
        /// <summary>Çekimde göstergeler İngilizcedir. Oyunda boştur.</summary>
        public static Dictionary<string, string> CekimDili;
        CekimSurus _cekim;
        const float UzakBas = 1.6f, UzakSon = 2.0f;      // rapordaki sınır: derinlik 2 m'den sonra güvenilir değil, ötesi çizilmez

        void CekimBaslat(string yer)
        {
            CekimDili = new Dictionary<string, string>
            {
                { "GAZ", "GO" }, { "NİTRO", "NITRO" }, { "KORNA", "HORN" }, { "BAŞLA!", "GO!" }, { "BİTTİ!", "FINISH!" }, { "KAZANDIN!", "YOU WIN!" }, { "SON TUR", "FINAL LAP" },
                { "SÜPER DRİFT!", "SUPER DRIFT!" }, { "SÜPER TURBO!", "SUPER TURBO!" }, { "KIVILCIM!", "SPARK!" }, { "+NİTRO ŞARJ!", "+NITRO" }, { "ROKET KALKIŞ!", "ROCKET START!" }, { "Fıstık", "Peanut" },
                { "FISTIK GEÇİLDİ", "PEANUT PASSED" }, { "TURBO GEÇİLDİ", "TURBO PASSED" },
                { "◄ İLERİ DÖN", "◄ LOOK AHEAD" }, { "İLERİ DÖN ►", "LOOK AHEAD ►" }, { "İLERİ DÖN ▼", "LOOK AHEAD ▼" },
            };
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;      // 0:17.0, virgül değil
            Time.captureFramerate = 30;
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            var hat = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            hat.msaaSampleCount = 8;
            var c = CultureInfo.InvariantCulture;
            var nokta = new List<Vector2>();
            foreach (var l in File.ReadAllLines(Path.Combine(yer, "pist.csv"))) { var s = l.Split(','); nokta.Add(new Vector2(float.Parse(s[0], c), float.Parse(s[1], c))); }
            _cekim = new CekimSurus(yer);
            if (_oda != null) { Destroy(_oda.gameObject); _oda = null; }
            _sanal = null; _kaynak = _cekim; _goz.Sifirla(); _pozNo = -1;
            PistKur(new Pist(nokta.ToArray()), false);
            _kisi = _kayit.Bul("Player"); _kisi.yaris = 1;
            _deneme = () => _cekim.Simdi.girdi;
            YarisBaslat();
            PistNesneleri.UzakSon = UzakSon; PistAgi.SolmaAyarla(UzakBas, UzakSon); Shader.SetGlobalVector("_HizliUzak", new Vector4(UzakBas, UzakSon));
            _oyun.Oldu += (o, d) => _cekim.Olay(o + "," + d.ToString("0.##", c));
            new GameObject("Cekim").AddComponent<Cekimci>().Kur(_cekim, kamera, _hud.Kumanda.Tuval, yer);
            Debug.Log($"[Cekim] basladi: {_cekim.Say} kare, pist {_pist.Boy:0.0} m, {_oyun.TurSayisi} tur");
        }

        /// <summary>Bak() içinden: kamera plandaki yere konur.</summary>
        void CekimBak()
        {
            ref readonly var k = ref _cekim.Simdi;
            _goz.Koy(k.yer, k.bak, k.yaw);
            _bakis.Ayarla(k.ek);
            kamera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(k.fov, 16f / 9f);
            kamera.transform.SetPositionAndRotation(new Vector3(k.yer.x, CanliOnKamera.KameraYukseklik, k.yer.y), Quaternion.Euler(k.egim, k.bak + k.ek, 0f));
            if (k.kalk && _kalk > 90f) _kalk = 0f;
        }
    }

    /// <summary>Plandaki konum ve girdiler. Robot yoktur, teker komutları yutulur.</summary>
    public sealed class CekimSurus : ISurusKaynagi
    {
        public struct Kare { public float t; public Vector2 yer; public float yaw, bak, ek, egim, fov; public Girdi girdi; public bool cek, kalk; }
        readonly Kare[] _k;
        readonly List<string> _olay = new List<string>();
        readonly string _yer;
        public int No { get; private set; }
        public int Say => _k.Length;
        public ref readonly Kare Simdi => ref _k[Mathf.Clamp(No, 0, _k.Length - 1)];

        public CekimSurus(string yer)
        {
            _yer = yer; var c = CultureInfo.InvariantCulture;
            var l = File.ReadAllLines(Path.Combine(yer, "plan.csv"));
            _k = new Kare[l.Length - 1];
            for (int i = 0; i < _k.Length; i++)
            {
                var s = Array.ConvertAll(l[i + 1].Split(','), x => float.Parse(x, c));
                _k[i] = new Kare { t = s[0], yer = new Vector2(s[1], s[2]), yaw = s[3], bak = s[4], ek = s[5], egim = s[6], fov = s[7], girdi = new Girdi { Gaz = s[8] > 0.5f, Cubuk = s[9], Nitro = s[10] > 0.5f }, cek = s[11] > 0.5f, kalk = s[12] > 0.5f };
            }
            foreach (var x in File.ReadAllLines(Path.Combine(yer, "isaret.csv"))) { var s = Array.ConvertAll(x.Split(','), y => float.Parse(y, c)); Isaretler.Add(new IsaretYeri { id = (int)s[0], x = s[1], y = s[2], z = s[3], aci = s[4] }); }
        }

        public void Ilerle() => No++;
        public bool Bitti => No >= _k.Length;
        public void Olay(string s) => _olay.Add(Simdi.t.ToString("0.000", CultureInfo.InvariantCulture) + "," + s);
        public void Yaz() => File.WriteAllLines(Path.Combine(_yer, "olay.csv"), _olay);

        public bool Hazir => true; public bool KonumVar => true; public float KonumYasi => 0f; public bool OnKapali => false;
        public string Durum => ""; public string IsaretIpucu => "";
        public Vector2 Konum => Simdi.yer;
        public float YawDerece => Simdi.yaw;
        public float Hiz { get { int a = Mathf.Clamp(No - 3, 0, _k.Length - 1), b = Mathf.Clamp(No + 3, 0, _k.Length - 1); return a == b ? 0f : Vector2.Distance(_k[a].yer, _k[b].yer) / ((b - a) / 30f); } }
        public int PozNo => No;
        public List<IsaretYeri> Isaretler { get; } = new List<IsaretYeri>();
        public void Teker(float a, float b) { }
        public void ElleTeker(float a, float b) { }
        public void Guncelle(float dt) { }
        public void Durdur() { }
        public void KesifBasla() { }
    }

    /// <summary>Herkesten sonra çalışır: aynı an siyah ve beyaz zeminde iki kez çizilir, farkından örtü bulunur.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class Cekimci : MonoBehaviour
    {
        static readonly int En = Environment.GetEnvironmentVariable("AROBOT_SHOT_4K") == "1" ? 3840 : 1920, Boy = En * 9 / 16; const int Ui = 5;
        CekimSurus _c; Camera _kam, _uiKam; Canvas _tuval; string _yer;
        RenderTexture _rt; Texture2D _oku;
        readonly List<Task> _is = new List<Task>();
        static readonly float[] Dogru = new float[256];

        public void Kur(CekimSurus c, Camera kam, Canvas tuval, string yer)
        {
            _c = c; _kam = kam; _tuval = tuval; _yer = yer;
            Directory.CreateDirectory(Path.Combine(yer, "ar")); Directory.CreateDirectory(Path.Combine(yer, "hud"));
            for (int i = 0; i < 256; i++) Dogru[i] = Mathf.GammaToLinearSpace(i / 255f);
            _rt = new RenderTexture(En, Boy, 24, GraphicsFormat.R8G8B8A8_SRGB) { antiAliasing = 8 }; _rt.Create();
            _oku = new Texture2D(En, Boy, GraphicsFormat.R8G8B8A8_SRGB, TextureCreationFlags.None);
            _kam.targetTexture = _rt; _kam.enabled = false; _kam.aspect = (float)En / Boy; _kam.allowMSAA = true;
            _kam.cullingMask &= ~(1 << Ui);
            _uiKam = new GameObject("GostergeKamera").AddComponent<Camera>();
            _uiKam.transform.position = new Vector3(0f, -500f, 0f);
            _uiKam.clearFlags = CameraClearFlags.SolidColor; _uiKam.targetTexture = _rt; _uiKam.enabled = false; _uiKam.cullingMask = 1 << Ui; _uiKam.orthographic = true; _uiKam.nearClipPlane = 0.1f; _uiKam.farClipPlane = 50f;
            _uiKam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            _tuval.renderMode = RenderMode.ScreenSpaceCamera; _tuval.worldCamera = _uiKam; _tuval.planeDistance = 5f;
        }

        void Katman(Transform t) { t.gameObject.layer = Ui; for (int i = 0; i < t.childCount; i++) Katman(t.GetChild(i)); }

        void LateUpdate()
        {
            if (_c.Bitti) { Task.WaitAll(_is.ToArray()); _c.Yaz(); Debug.Log("[Cekim] bitti"); enabled = false; Application.Quit(); return; }
            if (_c.Simdi.cek)
            {
                Cek(_kam, "ar");
                Katman(_tuval.transform);
                var kok = (RectTransform)_tuval.transform;
                foreach (Transform t in kok)      // etiketlerin yeri ekran pikseliyle verilir
                    if (t.name == "Etiket" && t.gameObject.activeSelf && RectTransformUtility.ScreenPointToWorldPointInRectangle(kok, t.position, _uiKam, out var w)) t.position = w;
                Canvas.ForceUpdateCanvases();
                Cek(_uiKam, "hud");
            }
            _c.Ilerle();
        }

        Color32[] Ciz(Camera k, Color zemin)
        {
            Shader.SetGlobalVector("_HizliZemin", zemin.linear); k.backgroundColor = zemin; k.clearFlags = CameraClearFlags.SolidColor; k.Render();
            var eski = RenderTexture.active; RenderTexture.active = _rt;
            _oku.ReadPixels(new Rect(0, 0, En, Boy), 0, 0, false); RenderTexture.active = eski;
            return _oku.GetPixels32();
        }

        void Cek(Camera k, string alt)
        {
            var s = Ciz(k, Color.black); var b = Ciz(k, Color.white);
            string ad = Path.Combine(_yer, alt, $"{_c.No:00000}.png");
            _is.RemoveAll(x => x.IsCompleted);
            while (_is.Count >= 8) { Task.WaitAny(_is.ToArray()); _is.RemoveAll(x => x.IsCompleted); }
            _is.Add(Task.Run(() =>
            {
                for (int i = 0; i < s.Length; i++)
                {
                    float f = Mathf.Max(Dogru[b[i].r] - Dogru[s[i].r], Mathf.Max(Dogru[b[i].g] - Dogru[s[i].g], Dogru[b[i].b] - Dogru[s[i].b]));
                    s[i].a = (byte)Mathf.Clamp(Mathf.RoundToInt((1f - f) * 255f), 0, 255);
                }
                File.WriteAllBytes(ad, ImageConversion.EncodeArrayToPNG(s, GraphicsFormat.R8G8B8A8_SRGB, (uint)En, (uint)Boy));
            }));
        }
    }
}
