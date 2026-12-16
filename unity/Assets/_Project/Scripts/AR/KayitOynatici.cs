using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ARaki.AR
{
    /// <summary>
    /// Robotu açmadan test tezgâhı: tools/unity_aktar/kayit_aktar.py çıktısını (ön kamera kareleri, robot konumu,
    /// metre cinsinden MiDaS derinliği) canlı akış gibi 15 fps oynatır. Telefonda canlı hattın vereceği verinin aynısı.
    /// Her yeni karede: arka plan dokusu değişir, kamera robot konumuna oturur, derinlik DerinlikGorunurlukSistemi'ne gider.
    /// Klavye: Boşluk = durdur/oynat, sol/sağ ok = kare adımı, F = fener aç/kapa, R = başa sar.
    /// Kayıt klasörü: ARAKI_KAYIT ortam değişkeni, yoksa kayitKlasoru (proje köküne göre ya da tam yol).
    /// </summary>
    public sealed class KayitOynatici : MonoBehaviour
    {
        [Serializable]
        sealed class Bilgi
        {
            public int kare_sayisi;
            public float fps = 15f;
            public int[] goruntu;
            public int[] derinlik;
            public float yatay_fov = 95f;
            public float kamera_egim_asagi_derece = 4f;
            public float kamera_yukseklik_m = 0.1721f;
        }

        public struct Poz
        {
            public float X, Z, Yaw, TMs;
            public string Kaynak;
        }

        [SerializeField] string kayitKlasoru = "../veri_setleri/unity/oda_15fps";
        [SerializeField] Camera kamera;
        [SerializeField] Renderer arkaPlan;
        [SerializeField] DerinlikGorunurlukSistemi derinlikSistemi;
        [Tooltip("Varsa derinlik kayıttan değil, her karede telefonda MiDaS ile canlı hesaplanır (D tuşu ile değişir)")]
        [SerializeField] MidasDerinlik canliDerinlik;
        [SerializeField] KameraUyumu kameraUyumu;
        [SerializeField] bool canliKullan = true;
        [SerializeField] bool dongu = true;
        [SerializeField] bool oynuyor = true;
        [SerializeField, Range(0.1f, 4f)] float hiz = 1f;

        Bilgi _bilgi;
        readonly List<Poz> _pozlar = new List<Poz>(2048);
        byte[] _derinlikHam;
        float[] _derinlik;
        Texture2D _doku;
        string _klasor;
        float _saat;
        int _kare = -1;

        public bool Hazir => _bilgi != null;
        /// <summary>Kayıttaki zaman (sn, kesirli): yaratık yolları buna göre çizim karesi arasında da akıcı ilerler.</summary>
        public float Zaman => _saat;
        public float KameraFps => _bilgi != null ? _bilgi.fps : 0f;
        public KameraUyumu KameraUyumu => kameraUyumu;
        public bool Oynuyor { get => oynuyor; set => oynuyor = value; }
        /// <summary>Doluysa kayıt bu hızla akar (eksi = geri, 0 = durur): oyun joystick'i kaydı raylı sürer.</summary>
        public float? DisHiz { get; set; }
        /// <summary>Kapalıysa klavye kısayolları (boşluk, oklar, F, R, D) çalışmaz, oyun kendi tuşlarını kullanır.</summary>
        public bool Klavye { get; set; } = true;
        public int Kare => _kare;
        public int KareSayisi => _bilgi?.kare_sayisi ?? 0;
        public float Fps => _bilgi?.fps ?? 15f;
        public Poz MevcutPoz => _kare >= 0 && _kare < _pozlar.Count ? _pozlar[_kare] : default;
        public IReadOnlyList<Poz> Pozlar => _pozlar;
        public float KameraYukseklik => _bilgi?.kamera_yukseklik_m ?? 0.1721f;
        public string Hata { get; private set; }
        public MidasDerinlik CanliDerinlik => canliDerinlik;
        public bool CanliKullaniliyor => canliKullan && canliDerinlik != null && canliDerinlik.Hazir;

        /// <summary>Kare değişince (yeni kare no) çağrılır.</summary>
        public event Action<int> KareDegisti;

        // Start: DerinlikGorunurlukSistemi.Awake önce çalışmış olsun (haritası hazır)
        void Start()
        {
            if (!Hazir) Yukle();
            if (Ayar.Oku("derinlik", "") == "kayit") canliKullan = false;
            if (canliDerinlik != null)
                canliDerinlik.DerinlikHazir += (z, w, h) =>
                {
                    if (CanliKullaniliyor) derinlikSistemi?.DerinlikKaresiIsle(z, w, h, null, 0f, canliDerinlik.SonSinir);
                    if (_karsilastir) KayitlaKarsilastir(z);
                };
        }

        // Ekran görüntüsü modunda canlı derinliği kayıttaki (Mac'te telefon modeliyle üretilmiş) derinlikle karşılaştır
        readonly bool _karsilastir = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ARAKI_SHOT_DIR"));

        void KayitlaKarsilastir(float[] canli)
        {
            if (_derinlik == null || _derinlikHam == null || canli == null) return;
            int n = _derinlik.Length, ofset = _kare * n * 2;
            if (canli.Length != n || ofset < 0 || ofset + n * 2 > _derinlikHam.Length) return;
            var fark = new List<float>(n);
            for (int k = 0; k < n; k++)
            {
                float z = Mathf.HalfToFloat(BitConverter.ToUInt16(_derinlikHam, ofset + 2 * k));
                if (z < 2f) fark.Add(Mathf.Abs(canli[k] - z));
            }
            if (fark.Count == 0) return;
            fark.Sort();
            Debug.Log($"[KayitOynatici] kare {_kare}: canlı - kayıt derinlik farkı medyan {100f * fark[fark.Count / 2]:0.0} cm, {canliDerinlik.SonSureMs:0} ms");
        }

        void OnDestroy()
        {
            if (_doku != null) Destroy(_doku);
        }

        public static string KlasorCoz(string ayar)
        {
            string env = Environment.GetEnvironmentVariable("ARAKI_KAYIT");
            string yol = !string.IsNullOrEmpty(env) ? env : ayar;
            if (Path.IsPathRooted(yol)) return yol;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Telefonda kayıt adb ile uygulama klasörüne atılır: .../Android/data/<paket>/files/<kayıt adı>
            return Path.Combine(Application.persistentDataPath, Path.GetFileName(yol.TrimEnd('/', '\\')));
#else
            string ilk = Path.GetFullPath(Path.Combine(Application.dataPath, "..", yol));
            if (File.Exists(Path.Combine(ilk, "bilgi.json"))) return ilk;
            // Worktree veya build alt klasöründen doğrudan .exe çift tıklandığında üst klasörlerde veri_setleri'ni otomatik bul
            string temiz = yol.Replace('\\', '/').TrimStart('.', '/');
            var dir = new DirectoryInfo(Application.dataPath);
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string aday = Path.Combine(dir.FullName, temiz);
                if (File.Exists(Path.Combine(aday, "bilgi.json"))) return aday;
                dir = dir.Parent;
            }
            return ilk;
#endif
        }

        public bool Yukle()
        {
            _klasor = KlasorCoz(kayitKlasoru);
            string bilgiYolu = Path.Combine(_klasor, "bilgi.json");
            if (!File.Exists(bilgiYolu))
            {
                Hata = "Kayıt bulunamadı: " + _klasor + " (tools/unity_aktar/kayit_aktar.py ile üret)";
                Debug.LogWarning("[KayitOynatici] " + Hata);
                return false;
            }
            _bilgi = JsonUtility.FromJson<Bilgi>(File.ReadAllText(bilgiYolu));
            PozlariOku(Path.Combine(_klasor, "poz.csv"));
            _derinlikHam = File.ReadAllBytes(Path.Combine(_klasor, "derinlik.bin"));
            _derinlik = new float[_bilgi.derinlik[0] * _bilgi.derinlik[1]];
            _doku = new Texture2D(_bilgi.goruntu[0], _bilgi.goruntu[1], TextureFormat.RGB24, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "KayitKaresi",
            };
            if (arkaPlan != null) arkaPlan.material.SetTexture("_MainTex", _doku);
            KameraAyarla();
            KareGoster(0);
            return true;
        }

        void PozlariOku(string yol)
        {
            _pozlar.Clear();
            var inv = CultureInfo.InvariantCulture;
            foreach (var satir in File.ReadLines(yol))
            {
                if (satir.Length == 0 || satir.StartsWith("kare")) continue;
                var p = satir.Split(',');
                _pozlar.Add(new Poz
                {
                    TMs = float.Parse(p[1], inv),
                    X = float.Parse(p[2], inv),
                    Z = float.Parse(p[3], inv),
                    Yaw = float.Parse(p[4], inv),
                    Kaynak = p.Length > 5 ? p[5] : "",
                });
            }
        }

        /// <summary>Kamera FOV'u ve arka plan dörtgeni kayıttaki sanal ön kameraya (95° yatay) birebir oturur.</summary>
        void KameraAyarla()
        {
            if (kamera == null) return;
            float en = _bilgi.goruntu[0], boy = _bilgi.goruntu[1];
            float ekran = (float)Screen.width / Mathf.Max(1, Screen.height);
            float kaynak = en / Mathf.Max(1f, boy);
            float yatay = _bilgi.yatay_fov * Mathf.Deg2Rad;
            float dikeyKaynak = 2f * Mathf.Atan(Mathf.Tan(yatay * 0.5f) / kaynak);
            float dikey = ekran >= kaynak
                ? 2f * Mathf.Atan(Mathf.Tan(yatay * 0.5f) / ekran)
                : dikeyKaynak;
            kamera.rect = new Rect(0f, 0f, 1f, 1f);
            kamera.aspect = ekran;
            kamera.fieldOfView = dikey * Mathf.Rad2Deg;
            // Ufuk çizgisinin ekrandaki yüksekliği (arka plan ışığı ufkun üstünde derinliğe güvenmez, ARakiOrtam.hlsl)
            Shader.SetGlobalFloat("_ARakiUfuk", 0.5f + 0.5f * Mathf.Tan(_bilgi.kamera_egim_asagi_derece * Mathf.Deg2Rad) / Mathf.Tan(dikey * 0.5f));
            if (arkaPlan != null)
            {
                float d = kamera.farClipPlane * 0.9f;
                var t = arkaPlan.transform;
                t.SetParent(kamera.transform, false);
                t.localPosition = new Vector3(0f, 0f, d);
                t.localRotation = Quaternion.identity;
                t.localScale = new Vector3(2f * d * Mathf.Tan(yatay * 0.5f), 2f * d * Mathf.Tan(dikeyKaynak * 0.5f), 1f);
            }
        }

        void Update()
        {
            if (!Hazir) return;
            var kb = Keyboard.current;
            if (kb != null && Klavye)
            {
                if (kb.spaceKey.wasPressedThisFrame) oynuyor = !oynuyor;
                if (kb.rightArrowKey.wasPressedThisFrame) { oynuyor = false; KareGoster(_kare + 1); }
                if (kb.leftArrowKey.wasPressedThisFrame) { oynuyor = false; KareGoster(_kare - 1); }
                if (kb.rKey.wasPressedThisFrame) { _saat = 0f; KareGoster(0); }
                if (kb.fKey.wasPressedThisFrame && derinlikSistemi != null) derinlikSistemi.FenerAcik = !derinlikSistemi.FenerAcik;
                if (kb.dKey.wasPressedThisFrame) canliKullan = !canliKullan;
            }
            // Telefonda durdur/oynat ekrandaki düğmeyle (KayitSahnesiDuzeni), ekrana her dokunuş durdurmasın
            if (!oynuyor) return;
            if (DisHiz.HasValue)
            {
                // Raylı sürüş: kayıt joystick'le ileri/geri akar, uçlarda öbür uca sarar
                float uzunluk = _bilgi.kare_sayisi / _bilgi.fps;
                _saat += Time.deltaTime * DisHiz.Value;
                if (_saat < 0f) _saat += uzunluk;
                if (_saat >= uzunluk) _saat -= uzunluk;
                int k = Mathf.Clamp(Mathf.FloorToInt(_saat * _bilgi.fps), 0, _bilgi.kare_sayisi - 1);
                if (k != _kare) KareGoster(k, false);
                return;
            }
            _saat += Time.deltaTime * hiz;
            int hedef = Mathf.FloorToInt(_saat * _bilgi.fps);
            if (hedef >= _bilgi.kare_sayisi)
            {
                if (!dongu) { oynuyor = false; return; }
                _saat = 0f;
                hedef = 0;
                derinlikSistemi?.HaritayiSifirla();
                canliDerinlik?.Sifirla();
            }
            if (hedef != _kare) KareGoster(hedef, false); // kesirli saat korunur (yaratıklar akıcı ilerlesin)
        }

        /// <summary>Belirli bir kareye atlar (test ve ekran görüntüsü için de kullanılır).</summary>
        public void KareGoster(int i, bool saatiAyarla = true)
        {
            if (!Hazir) return;
            i = Mathf.Clamp(i, 0, _bilgi.kare_sayisi - 1);
            if (i == _kare) return;
            _kare = i;
            if (saatiAyarla) _saat = i / _bilgi.fps;

            byte[] jpg = File.ReadAllBytes(Path.Combine(_klasor, "kareler", i.ToString("D6") + ".jpg"));
            _doku.LoadImage(jpg, false);
            kameraUyumu?.KareIsle(_doku);

            var p = _pozlar[Mathf.Min(i, _pozlar.Count - 1)];
            if (kamera != null)
            {
                kamera.transform.SetPositionAndRotation(
                    new Vector3(p.X, _bilgi.kamera_yukseklik_m, p.Z),
                    Quaternion.Euler(_bilgi.kamera_egim_asagi_derece, p.Yaw, 0f));
            }

            int n = _derinlik.Length;
            int ofset = i * n * 2;
            if (CanliKullaniliyor)
            {
                canliDerinlik.Isle(_doku); // önceki kare bitmediyse bu kare atlanır (telefondaki gibi)
            }
            else if (_derinlikHam != null && ofset + n * 2 <= _derinlikHam.Length)
            {
                for (int k = 0; k < n; k++)
                    _derinlik[k] = Mathf.HalfToFloat(BitConverter.ToUInt16(_derinlikHam, ofset + 2 * k));
                derinlikSistemi?.DerinlikKaresiIsle(_derinlik, _bilgi.derinlik[0], _bilgi.derinlik[1]);
            }
            KareDegisti?.Invoke(i);
        }
    }
}
