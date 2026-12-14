using System;
using Unity.Collections;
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
    /// Kayıt karesi işlemcide 256x256'ya küçültülüp normalize edilir ve Java ile ortak belleğe yazılır (kopyasız,
    /// her karede çöp yok). Model sonucu da ortak belleğe yazar. Ana iş parçacığı hiç beklemez.
    /// Arka uç deneme için seçilebilir (Ayar "derinlik": gpu, gpu-tek, gpu-gl, cpu, nnapi).
    /// </summary>
    public sealed class MidasDerinlik : MonoBehaviour
    {
        public const int Gen = 128, Yuk = 76;
        const int M = 256;

        [SerializeField] ModelAsset model;
        [SerializeField] BackendType arkaUc = BackendType.GPUCompute;
        [SerializeField] float yatayFovDerece = 95f;
        [SerializeField] float egimAsagiDerece = 4f;
        [SerializeField] float kameraYukseklikM = 0.1815f;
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
        float[] _sirali;
        bool _abVar;
        float _a, _b;

        AndroidJavaObject _lite;
        RenderTexture _kucuk;
        bool _liteYukleniyor;
        bool _readbackHataLoglandi;
        int _logSayac;
        Texture _bekleyen;
        NativeArray<byte> _girisB, _cikisB;     // Java ile ortak bellek
        NativeArray<float> _girisF, _cikisF;
        readonly float[] _ham = new float[M * M];
        static float[] _normR, _normG, _normB;  // bayt -> ImageNet normalize değer tablosu
        readonly System.Collections.Generic.Queue<float> _sonucZamanlari = new System.Collections.Generic.Queue<float>();

        /// <summary>Model yüklenip ilk kareyi işlemeye hazır mı (yükleniyor ekranı bunu bekler).</summary>
        public bool Hazir => _worker != null || (_lite != null && !_liteYukleniyor);
        public bool Mesgul => _bekliyor;
        /// <summary>Hangi motorla çalışıyor: "LiteRT GPU", "LiteRT CPU", "Inference Engine", "yükleniyor"...</summary>
        public string Motor { get; private set; } = "yok";
        public string Hata { get; private set; } = "";
        /// <summary>Son karede gönderimden sonuca kadar geçen süre (ms), GPU + geri okuma dâhil.</summary>
        public float SonSureMs { get; private set; }
        public event Action<float[], int, int> DerinlikHazir;
        /// <summary>Son 2 saniyede saniyede kaç derinlik sonucu geldi.</summary>
        public float SaniyedeSonuc
        {
            get
            {
                float t = Time.realtimeSinceStartup;
                while (_sonucZamanlari.Count > 0 && t - _sonucZamanlari.Peek() > 2f) _sonucZamanlari.Dequeue();
                return _sonucZamanlari.Count / 2f;
            }
        }

        public void Ayarla(ModelAsset m, float fov, float egimAsagi, float kamH)
        {
            model = m;
            yatayFovDerece = fov;
            egimAsagiDerece = egimAsagi;
            kameraYukseklikM = kamH;
        }

        float _enBoy = (float)Gen / Yuk;
        Pose _gonderimPozu = Pose.identity, _bekleyenPoz = Pose.identity;
        float _gonderimEnBoy = (float)Gen / Yuk;
        /// <summary>Son derinlik sonucunun ait olduğu karenin kamera pozu ve en-boy oranı.</summary>
        public Pose SonPoz { get; private set; } = Pose.identity;
        public float SonEnBoy { get; private set; } = (float)Gen / Yuk;

        /// <summary>Kare ile birlikte o karenin kamera pozunu verir. En-boy oranı değişirse zemin tablosu yeniden kurulur.</summary>
        public bool Isle(Texture kaynak, Pose poz)
        {
            if (kaynak != null)
            {
                float eb = (float)kaynak.width / Mathf.Max(1, kaynak.height);
                if (Mathf.Abs(eb - _enBoy) > 0.01f) { _enBoy = eb; ZeminTablosu(); _abVar = false; }
            }
            _bekleyenPoz = poz;
            if (_bekliyor) { Isle(kaynak); return false; }
            _gonderimPozu = poz;
            _gonderimEnBoy = _enBoy;
            return Isle(kaynak);
        }

        void Start()
        {
            ZeminTablosu();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var oyuncu = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                var etkinlik = oyuncu.GetStatic<AndroidJavaObject>("currentActivity");
                string tercih = Ayar.Oku("derinlik", "gpu"); // gpu | cpu (adb: am start ... --es derinlik cpu)
                int esCpu = int.TryParse(Ayar.Oku("cpu", "4"), out int c) ? c : 4;
                _lite = new AndroidJavaObject("com.bitirme.derinlik.MidasLiteRT", etkinlik, "asset:" + tfliteAdi, tercih, esCpu);
                _liteYukleniyor = true;
                _girisB = new NativeArray<byte>(M * M * 3 * 4, Allocator.Persistent);
                _cikisB = new NativeArray<byte>(M * M * 4, Allocator.Persistent);
                _girisF = _girisB.Reinterpret<float>(1);
                _cikisF = _cikisB.Reinterpret<float>(1);
                IntPtr gp = AndroidJNI.NewDirectByteBuffer(_girisB), cp = AndroidJNI.NewDirectByteBuffer(_cikisB);
                using (var go = new AndroidJavaObject(gp))
                using (var co = new AndroidJavaObject(cp))
                    _lite.Call("tamponlar", go, co);
                AndroidJNI.DeleteLocalRef(gp);
                AndroidJNI.DeleteLocalRef(cp);
                NormTablosu();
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
                bool calisiyor = _lite.Call<bool>("mesgulMu");
                _lite.Call("kapat");
                _lite.Dispose();
                _lite = null;
                // Java iş parçacığı hâlâ yazıyorsa belleği bırakma (yalnız uygulama kapanırken olur)
                if (!calisiyor && _girisB.IsCreated) { _girisB.Dispose(); _cikisB.Dispose(); }
            }
            if (_kucuk != null) _kucuk.Release();
        }

        void ZeminTablosu()
        {
            // Kare 128x76'ya sıkıştırılır: dikey odak ekranın gerçek en-boy oranından bulunur
            float f = Yuk * 0.5f * _enBoy / Mathf.Tan(yatayFovDerece * 0.5f * Mathf.Deg2Rad);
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
            _sirali = new float[_zeminIndeks.Length];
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

        static void NormTablosu()
        {
            if (_normR != null) return;
            _normR = new float[256]; _normG = new float[256]; _normB = new float[256];
            for (int i = 0; i < 256; i++)
            {
                _normR[i] = (i / 255f - 0.485f) / 0.229f;
                _normG[i] = (i / 255f - 0.456f) / 0.224f;
                _normB[i] = (i / 255f - 0.406f) / 0.225f;
            }
        }

        bool LiteIsle(Texture kaynak)
        {
            // Model meşgulken gelen kare atılmaz, "bekleyen" olarak işaretlenir: sonuç gelir gelmez en son kare
            // hemen gönderilir. Önceden sonraki kamera karesini (66 ms) beklediği için model 25-60 ms sürse de
            // saniyede ancak 7-8 derinlik çıkıyordu.
            if (_bekliyor && kaynak != null) { _bekleyen = kaynak; return false; }
            if (_liteYukleniyor || _bekliyor || kaynak == null) return false;
            _bekleyen = null;
            _bekliyor = true;
            _baslangic = Time.realtimeSinceStartup;
            // Kayıt karesi işlemcide okunabilir: doğrudan burada küçült (GPU'dan geri okuma 1-3 kare gecikme ekler)
            if (kaynak is Texture2D t2 && t2.isReadable && (t2.format == TextureFormat.RGB24 || t2.format == TextureFormat.RGBA32))
            {
                Kucult(t2);
                if (!_lite.Call<bool>("gonderOrtak")) _bekliyor = false;
                return true;
            }
            Graphics.Blit(kaynak, _kucuk);
            AsyncGPUReadback.Request(_kucuk, 0, TextureFormat.RGBA32, istek =>
            {
                if (istek.hasError || _lite == null)
                {
                    if (istek.hasError && !_readbackHataLoglandi)
                    {
                        _readbackHataLoglandi = true;
                        Debug.LogWarning("[MidasDerinlik] AsyncGPUReadback hatası");
                    }
                    _bekliyor = false;
                    return;
                }
                var v = istek.GetData<byte>();
                // Unity dokusu alttan üste, model üstten alta bekler
                int o = 0;
                for (int y = 0; y < M; y++)
                {
                    int s0 = (M - 1 - y) * M * 4;
                    for (int x = 0; x < M; x++, s0 += 4)
                    {
                        _girisF[o++] = _normR[v[s0]];
                        _girisF[o++] = _normG[v[s0 + 1]];
                        _girisF[o++] = _normB[v[s0 + 2]];
                    }
                }
                if (!_lite.Call<bool>("gonderOrtak")) _bekliyor = false;
            });
            return true;
        }

        /// <summary>Kareyi 256x256'ya 2x2 ortalamayla küçültür, normalize edip ortak giriş belleğine yazar.</summary>
        void Kucult(Texture2D t)
        {
            var v = t.GetRawTextureData<byte>();
            int w = t.width, h = t.height, k = t.format == TextureFormat.RGB24 ? 3 : 4;
            float sx = (float)w / M, sy = (float)h / M;
            int o = 0;
            for (int y = 0; y < M; y++)
            {
                // Unity dokusunda satır 0 en alttadır: model üstten başlar
                int ky = Mathf.Min(h - 2, (int)((M - 1 - y + 0.5f) * sy - 0.5f));
                if (ky < 0) ky = 0;
                int s0 = ky * w, s1 = (ky + 1) * w;
                for (int x = 0; x < M; x++)
                {
                    int kx = Mathf.Clamp((int)((x + 0.5f) * sx - 0.5f), 0, w - 2);
                    int a = (s0 + kx) * k, b = a + k, c = (s1 + kx) * k, d = c + k;
                    _girisF[o++] = _normR[(v[a] + v[b] + v[c] + v[d] + 2) >> 2];
                    _girisF[o++] = _normG[(v[a + 1] + v[b + 1] + v[c + 1] + v[d + 1] + 2) >> 2];
                    _girisF[o++] = _normB[(v[a + 2] + v[b + 2] + v[c + 2] + v[d + 2] + 2) >> 2];
                }
            }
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
            _cikisF.CopyTo(_ham);
            _lite.Call("alindi");
            _bekliyor = false;
            SonSureMs = (Time.realtimeSinceStartup - _baslangic) * 1000f;
            ModelSureMs = _lite.Call<float>("sonSureMs");
            _sonucZamanlari.Enqueue(Time.realtimeSinceStartup);
            Olcekle(_ham);
            SonucuBildir();
            if (_bekleyen != null) { _gonderimPozu = _bekleyenPoz; _gonderimEnBoy = _enBoy; LiteIsle(_bekleyen); }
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
            ModelSureMs = SonSureMs;
            _sonucZamanlari.Enqueue(Time.realtimeSinceStartup);
            Olcekle(p);
            SonucuBildir();
        }

        void SonucuBildir()
        {
            SonPoz = _gonderimPozu;
            SonEnBoy = _gonderimEnBoy;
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

            // 2) Zemine oturt: a*p + b = 1/z_zemin (duvara bakarken bozuk ölçekle _a/_b'yi ezme!)
            float a = _abVar ? _a : 0.01f;
            float b = _abVar ? _b : 1f;
            bool gecerli = false;
            int n = _zeminIndeks != null ? _zeminIndeks.Length : 0;
            if (n > 0)
            {
                Oturt(null, out a, out b);
                for (int k = 0; k < n; k++)
                {
                    int i = _zeminIndeks[k];
                    _artik[k] = Mathf.Abs(a * _metre[i] + b - _zeminTers[i]);
                }
                Array.Copy(_artik, _sirali, n);
                Array.Sort(_sirali, 0, n);
                float esik = _sirali[(int)(0.75f * (n - 1))];
                int icerde = 0;
                for (int k = 0; k < n; k++) if (_artik[k] < esik) icerde++;
                if (icerde > n / 5) Oturt(esik, out a, out b);

                int m = 0;
                for (int k = 0; k < n; k++)
                {
                    if (_artik[k] < esik)
                    {
                        int i = _zeminIndeks[k];
                        _sirali[m++] = Mathf.Abs((a * _metre[i] + b) - _zeminTers[i]) / Mathf.Max(_zeminTers[i], 0.1f);
                    }
                }
                float medRel = 1f;
                if (m > 0)
                {
                    Array.Sort(_sirali, 0, m);
                    medRel = _sirali[m / 2];
                }

                double topAlt = 0, topUst = 0;
                int sayAlt = 0, sayUst = 0;
                int vUst0 = (int)(Yuk * 0.62f), vUst1 = (int)(Yuk * 0.68f);
                for (int v = Yuk - 4; v < Yuk; v++)
                {
                    int row = v * Gen;
                    for (int u = 0; u < Gen; u++) { topAlt += _metre[row + u]; sayAlt++; }
                }
                for (int v = vUst0; v <= vUst1 && v < Yuk; v++)
                {
                    int row = v * Gen;
                    for (int u = 0; u < Gen; u++) { topUst += _metre[row + u]; sayUst++; }
                }
                float pAlt = sayAlt > 0 ? (float)(topAlt / sayAlt) : 0f;
                float pUst = sayUst > 0 ? (float)(topUst / sayUst) : 0f;

                gecerli = a > 1e-5f && medRel < 0.24f && (pAlt > pUst);
                if (_abVar)
                {
                    if (gecerli && a >= _a * 0.35f && a <= _a * 2.8f)
                    {
                        _a = 0.8f * _a + 0.2f * a;
                        _b = 0.8f * _b + 0.2f * b;
                    }
                    a = _a;
                    b = _b;
                }
                else
                {
                    if (a > 1e-5f && medRel < 0.35f)
                    {
                        _a = a;
                        _b = b;
                        _abVar = true;
                    }
                    else
                    {
                        a = Mathf.Max(a, 1e-4f);
                    }
                }
            }

            float dMin = 99f, dMax = 0f;
            for (int i = 0; i < _metre.Length; i++)
            {
                float d = 1f / Mathf.Clamp(a * _metre[i] + b, 0.14f, 4f);
                _metre[i] = d;
                if (d < dMin) dMin = d;
                if (d > dMax) dMax = d;
            }
            _logSayac++;
            if (_logSayac == 1 || _logSayac == 30)
                Debug.Log($"[MidasDerinlik] kare #{_logSayac}: motor={Motor} sure={SonSureMs:0.0}ms a={_a:0.0000} b={_b:0.00} min={dMin:0.00}m max={dMax:0.00}m gecerli={gecerli}");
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
