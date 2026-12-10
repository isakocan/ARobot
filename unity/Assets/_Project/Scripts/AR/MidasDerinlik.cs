using System;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.Rendering;

namespace ARaki.AR
{
    /// <summary>
    /// Ön kamera görüntüsünden telefonda canlı metrik derinlik (MiDaS v2.1 small 256, FP16, Unity Inference Engine).
    /// tools/hareketli_nesne/hat.py midas_metrik'in birebir karşılığı:
    ///   - Görüntü 256x256'ya sıkıştırılır, ImageNet ortalama/sapma ile normalize edilir (grafın içinde, GPU'da).
    ///   - Ters derinlik çıktısı zemin ışınlarına (alt %40, ışın 0,12'den dik aşağı) en küçük kareler ile oturtulur,
    ///     %75 artık eşiğiyle bir kez daha oturtulur, ölçek 0,8/0,2 ile zamanda süzülür.
    ///   - Sonuç 128x76 metre dizisi (satır üstten alta), DerinlikGorunurlukSistemi.DerinlikKaresiIsle'ye uygun.
    /// GPU'dan geri okuma eşzamansızdır: Isle() hemen döner, sonuç hazır olunca DerinlikHazir çağrılır.
    ///
    /// Telefonda (Android) model LiteRT + GPU vekiliyle ayrı bir iş parçacığında çalışır (tools/telefon_olcum/SONUC.md:
    /// S21+ GPU 24,4 ms). Unity Inference Engine aynı telefonda 290 ms tuttuğu için yalnız editörde kullanılır.
    /// Kare 256x256'ya GPU'da küçültülür, eşzamansız geri okunur, Java'ya verilir; ana iş parçacığı hiç beklemez.
    /// </summary>
    public sealed class MidasDerinlik : MonoBehaviour
    {
        public const int Gen = 128, Yuk = 76;
        const int M = 256;

        [SerializeField] ModelAsset model;
        [SerializeField] BackendType arkaUc = BackendType.GPUCompute;
        [SerializeField] float yatayFovDerece = 95f;
        [SerializeField] float egimAsagiDerece = 4f;
        [SerializeField] float kameraYukseklikM = 0.1721f;
        [SerializeField] string tfliteAdi = "midas_v21_small_256.tflite";

        Worker _worker;
        Tensor<float> _giris;
        Tensor<float> _cikis;
        bool _bekliyor;
        float _baslangic;
        readonly float[] _metre = new float[Gen * Yuk];
        float[] _zeminTers;      // zemin pikselinin beklenen ters derinliği (1/m), zemin değilse 0
        int[] _zeminIndeks;      // zemin piksellerinin indeksleri
        float[] _artik;
        bool _abVar;
        float _a, _b;

        AndroidJavaObject _lite;
        RenderTexture _kucuk;
        readonly sbyte[] _rgb = new sbyte[M * M * 3];
        bool _liteYukleniyor;

        /// <summary>Model yüklenip ilk kareyi işlemeye hazır mı (yükleniyor ekranı bunu bekler).</summary>
        public bool Hazir => _worker != null || (_lite != null && !_liteYukleniyor);
        public bool Mesgul => _bekliyor;
        /// <summary>Hangi motorla çalışıyor: "LiteRT GPU", "LiteRT CPU", "Inference Engine", "yükleniyor"...</summary>
        public string Motor { get; private set; } = "yok";
        public string Hata { get; private set; } = "";
        /// <summary>Son karede gönderimden sonuca kadar geçen süre (ms), GPU + geri okuma dâhil.</summary>
        public float SonSureMs { get; private set; }
        public event Action<float[], int, int> DerinlikHazir;

        public void Ayarla(ModelAsset m, float fov, float egimAsagi, float kamH)
        {
            model = m;
            yatayFovDerece = fov;
            egimAsagiDerece = egimAsagi;
            kameraYukseklikM = kamH;
        }

        void Start()
        {
            ZeminTablosu();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var oyuncu = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var etkinlik = oyuncu.GetStatic<AndroidJavaObject>("currentActivity");
                _lite = new AndroidJavaObject("com.bitirme.derinlik.MidasLiteRT", etkinlik, "asset:" + tfliteAdi);
                _liteYukleniyor = true;
                Motor = "yükleniyor";
                _kucuk = new RenderTexture(M, M, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
                return;
            }
            catch (Exception e)
            {
                Hata = "LiteRT açılmadı: " + e.Message;
                Debug.LogWarning("[MidasDerinlik] " + Hata);
                _lite = null;
            }
#endif
            if (model == null) return;
            var ham = ModelLoader.Load(model);
            var g = new FunctionalGraph();
            var x = g.AddInput<float>(new TensorShape(1, 3, M, M));
            var ort = Functional.Constant(new TensorShape(1, 3, 1, 1), new[] { 0.485f, 0.456f, 0.406f });
            var sap = Functional.Constant(new TensorShape(1, 3, 1, 1), new[] { 0.229f, 0.224f, 0.225f });
            var y = Functional.Forward(ham, (x - ort) / sap)[0];
            _worker = new Worker(g.Compile(y), arkaUc);
            _giris = new Tensor<float>(new TensorShape(1, 3, M, M));
            Motor = "Inference Engine";
        }

        void OnDestroy()
        {
            _giris?.Dispose();
            _worker?.Dispose();
            if (_lite != null)
            {
                _lite.Call("kapat");
                _lite.Dispose();
            }
            if (_kucuk != null) _kucuk.Release();
        }

        void ZeminTablosu()
        {
            float f = Gen * 0.5f / Mathf.Tan(yatayFovDerece * 0.5f * Mathf.Deg2Rad);
            float cy = Yuk * 0.5f;
            float e = egimAsagiDerece * Mathf.Deg2Rad;
            _zeminTers = new float[Gen * Yuk];
            var liste = new System.Collections.Generic.List<int>();
            for (int v = 0; v < Yuk; v++)
            {
                float ny = (cy - (v + 0.5f)) / f;
                float dy = Mathf.Cos(e) * ny - Mathf.Sin(e);
                if (dy >= -0.12f || v <= (int)(Yuk * 0.60f)) continue;
                float zf = Mathf.Clamp(kameraYukseklikM / -dy, 0.3f, 3f);
                for (int u = 0; u < Gen; u++)
                {
                    _zeminTers[v * Gen + u] = 1f / zf;
                    liste.Add(v * Gen + u);
                }
            }
            _zeminIndeks = liste.ToArray();
            _artik = new float[_zeminIndeks.Length];
        }

        /// <summary>Yeni ön kamera karesini işlemeye gönderir. Önceki kare bitmediyse false döner (kare atlanır).</summary>
        public bool Isle(Texture kaynak)
        {
            if (_lite != null) return LiteIsle(kaynak);
            if (_worker == null || _bekliyor || kaynak == null) return false;
            TextureConverter.ToTensor(kaynak, _giris); // boyut hedef tensörden (1x3x256x256) alınır
            _worker.Schedule(_giris);
            _cikis = _worker.PeekOutput() as Tensor<float>;
            _cikis.ReadbackRequest();
            _bekliyor = true;
            _baslangic = Time.realtimeSinceStartup;
            return true;
        }

        bool LiteIsle(Texture kaynak)
        {
            if (_liteYukleniyor || _bekliyor || kaynak == null) return false;
            _bekliyor = true;
            _baslangic = Time.realtimeSinceStartup;
            Graphics.Blit(kaynak, _kucuk);
            AsyncGPUReadback.Request(_kucuk, 0, TextureFormat.RGB24, istek =>
            {
                if (istek.hasError || _lite == null) { _bekliyor = false; return; }
                var veri = istek.GetData<byte>().Reinterpret<sbyte>(1);
                // Unity dokusu alttan üste, model üstten alta bekler: satırları ters çevir
                const int satir = M * 3;
                for (int y = 0; y < M; y++)
                    Unity.Collections.NativeArray<sbyte>.Copy(veri, (M - 1 - y) * satir, _rgb, y * satir, satir);
                if (!_lite.Call<bool>("gonder", _rgb)) _bekliyor = false;
            });
            return true;
        }

        void LiteGuncelle()
        {
            if (_liteYukleniyor)
            {
                if (_lite.Call<bool>("modelHazir"))
                {
                    _liteYukleniyor = false;
                    Motor = "LiteRT " + _lite.Call<string>("arkaUc");
                    Debug.Log("[MidasDerinlik] hazır: " + Motor);
                }
                else if (_lite.Call<string>("arkaUc") == "yok")
                {
                    Hata = _lite.Call<string>("hata");
                    Motor = "yok";
                    Debug.LogError("[MidasDerinlik] " + Hata);
                    _lite.Dispose();
                    _lite = null;
                }
                return;
            }
            if (!_bekliyor || !_lite.Call<bool>("hazirMi")) return;
            var p = _lite.Call<float[]>("sonucAl");
            _bekliyor = false;
            SonSureMs = (Time.realtimeSinceStartup - _baslangic) * 1000f;
            ModelSureMs = _lite.Call<float>("sonSureMs");
            Olcekle(p);
            DerinlikHazir?.Invoke(_metre, Gen, Yuk);
        }

        /// <summary>Yalnız modelin kendi süresi (LiteRT'de normalize + çıkarım), kopya ve bekleme hariç.</summary>
        public float ModelSureMs { get; private set; }

        void Update()
        {
            if (_lite != null) { LiteGuncelle(); return; }
            if (!_bekliyor || !_cikis.IsReadbackRequestDone()) return;
            _bekliyor = false;
            var p = _cikis.DownloadToArray();
            SonSureMs = (Time.realtimeSinceStartup - _baslangic) * 1000f;
            Olcekle(p);
            DerinlikHazir?.Invoke(_metre, Gen, Yuk);
        }

        /// <summary>256x256 ters derinlik -> 128x76 metre (zemin ışınlarına oturtma ile).</summary>
        void Olcekle(float[] p)
        {
            // 1) 128x76 ızgarada model çıktısını örnekle (256x256 sıkıştırılmış görüntü koordinatı)
            for (int v = 0; v < Yuk; v++)
            {
                float sy = (v + 0.5f) * M / Yuk - 0.5f;
                int y0 = Mathf.Clamp((int)sy, 0, M - 2);
                float ty = Mathf.Clamp01(sy - y0);
                for (int u = 0; u < Gen; u++)
                {
                    float sx = (u + 0.5f) * M / Gen - 0.5f;
                    int x0 = Mathf.Clamp((int)sx, 0, M - 2);
                    float tx = Mathf.Clamp01(sx - x0);
                    int i = y0 * M + x0;
                    float ust = p[i] + (p[i + 1] - p[i]) * tx;
                    float alt = p[i + M] + (p[i + M + 1] - p[i + M]) * tx;
                    _metre[v * Gen + u] = ust + (alt - ust) * ty; // şimdilik ham değer
                }
            }

            // 2) Zemine oturt: a*p + b = 1/z_zemin
            Oturt(null, out float a, out float b);
            int n = _zeminIndeks.Length;
            for (int k = 0; k < n; k++)
            {
                int i = _zeminIndeks[k];
                _artik[k] = Mathf.Abs(a * _metre[i] + b - _zeminTers[i]);
            }
            var sirali = (float[])_artik.Clone();
            Array.Sort(sirali);
            float esik = sirali[(int)(0.75f * (n - 1))];
            int icerde = 0;
            for (int k = 0; k < n; k++) if (_artik[k] < esik) icerde++;
            if (icerde > n / 5) Oturt(esik, out a, out b);

            if (_abVar)
            {
                a = 0.8f * _a + 0.2f * a;
                b = 0.8f * _b + 0.2f * b;
            }
            _a = a;
            _b = b;
            _abVar = true;

            for (int i = 0; i < _metre.Length; i++)
                _metre[i] = 1f / Mathf.Clamp(a * _metre[i] + b, 0.14f, 4f);
        }

        void Oturt(float? esik, out float a, out float b)
        {
            double sx = 0, sy = 0, sxx = 0, sxy = 0;
            int c = 0;
            for (int k = 0; k < _zeminIndeks.Length; k++)
            {
                if (esik.HasValue && !(_artik[k] < esik.Value)) continue;
                int i = _zeminIndeks[k];
                double x = _metre[i], y = _zeminTers[i];
                sx += x; sy += y; sxx += x * x; sxy += x * y;
                c++;
            }
            double d = c * sxx - sx * sx;
            if (c < 2 || Math.Abs(d) < 1e-12)
            {
                a = _abVar ? _a : 0f;
                b = _abVar ? _b : 1f;
                return;
            }
            a = (float)((c * sxy - sx * sy) / d);
            b = (float)((sy - a * sx) / c);
        }

        /// <summary>Kayıt başa sarılınca ölçek süzgecini sıfırla.</summary>
        public void Sifirla() => _abVar = false;
    }
}
