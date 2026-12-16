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
        readonly DerinlikOlcegi _olcek = new DerinlikOlcegi();
        readonly ZeminSiniri _zemin = new ZeminSiniri();
        byte[] _renk;            // modele giden karenin 256x256 RGBA kopyası (zemin sınırı için)
        bool _renkGeldi, _renkBekliyor;
        int _sonucBekleme;

        /// <summary>Son sonucun karesinde her sütunda zeminin gözle bittiği uzaklık. Yöntem güvenilmezse null.</summary>
        public float[] SonSinir { get; private set; }
        /// <summary>O an görünen, dünyadaki yeri bilinen işaretler: kare gönderilmeden önce doldurulur, derinliğin ölçeğini bağlar.</summary>
        public readonly System.Collections.Generic.List<Vector3> GorunenIsaretler = new System.Collections.Generic.List<Vector3>(8);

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
        Pose _gonderimPozu = Pose.identity;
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
                if (Mathf.Abs(eb - _enBoy) > 0.01f) { _enBoy = eb; ZeminTablosu(); _olcek.Sifirla(); }
            }
            if (_bekliyor) return false;
            // Zemin tablosu bakışın gerçek eğimine göre kurulur: yukarı aşağı bakınca uzaklık ölçeği kaymaz
            float egim = -Mathf.Asin(Mathf.Clamp((poz.rotation * Vector3.forward).y, -0.9f, 0.9f)) * Mathf.Rad2Deg;
            if (Mathf.Abs(egim - egimAsagiDerece) > 0.25f) { egimAsagiDerece = egim; ZeminTablosu(); }
            _gonderimPozu = poz;
            _gonderimEnBoy = _enBoy;
            IsaretleriHazirla(poz);
            return Isle(kaynak);
        }

        /// <summary>Görünen işaretlerin ekrandaki yerini ve gerçek uzaklığını o karenin pozuyla bulur.</summary>
        void IsaretleriHazirla(Pose poz)
        {
            _olcek.Isaretler.Clear();
            float t = Mathf.Tan(yatayFovDerece * 0.5f * Mathf.Deg2Rad), fx = Gen * 0.5f / t, fy = Yuk * 0.5f * _enBoy / t;
            var ters = Quaternion.Inverse(poz.rotation);
            foreach (var d in GorunenIsaretler)
            {
                Vector3 l = ters * (d - poz.position);
                if (l.z < 0.45f || l.z > 2.4f) continue;
                float u = Gen * 0.5f + l.x / l.z * fx, v = Yuk * 0.5f - l.y / l.z * fy;
                if (u < 3f || u > Gen - 4f || v < 3f || v > Yuk - 4f) continue;
                _olcek.Isaretler.Add(new Vector3(u, v, l.z));
            }
        }

        /// <summary>Karenin küçük renkli hâlini derinlik sonucuyla birlikte kullanılmak üzere okur (PC yolu).</summary>
        void RenkOku(Texture kaynak)
        {
            _renkGeldi = false;
            if (_kucuk == null) _kucuk = new RenderTexture(M, M, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear };
            Graphics.Blit(kaynak, _kucuk);
            _renkBekliyor = true;
            AsyncGPUReadback.Request(_kucuk, 0, TextureFormat.RGBA32, istek =>
            {
                _renkBekliyor = false;
                if (istek.hasError || this == null) return;
                RenkAl(istek.GetData<byte>());
            });
        }

        void RenkAl(NativeArray<byte> v)
        {
            if (_renk == null || _renk.Length != v.Length) _renk = new byte[v.Length];
            v.CopyTo(_renk);
            _renkGeldi = true;
        }

        void SiniriBul()
        {
            SonSinir = null;
            if (!_renkGeldi || _renk == null) return;
            _zemin.Isle(_renk, M, M, _gonderimEnBoy, yatayFovDerece, egimAsagiDerece, kameraYukseklikM);
            if (_zemin.Guvenilir) SonSinir = _zemin.Uzaklik;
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

        void ZeminTablosu() => _olcek.ZeminKur(_enBoy, yatayFovDerece, egimAsagiDerece, kameraYukseklikM);

        /// <summary>Yeni ön kamera karesini işlemeye gönderir. Önceki kare bitmediyse false döner (kare atlanır).</summary>
        public bool Isle(Texture kaynak)
        {
            if (_lite != null) return LiteIsle(kaynak);
            if (_worker == null || _bekliyor || kaynak == null) return false;
            TextureConverter.ToTensor(kaynak, _giris); // boyut hedef tensörden (1x3x256x256) alınır
            _worker.Schedule(_giris);
            _cikis = _worker.PeekOutput() as Tensor<float>;
            _cikis.ReadbackRequest();
            RenkOku(kaynak);
            _sonucBekleme = 0;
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
            // Model meşgulken yeni kare gönderilmez: üst katmanın 3 Hz temposu korunur, GPU tıkanmaz
            if (_liteYukleniyor || _bekliyor || kaynak == null) return false;
            _bekliyor = true;
            _baslangic = Time.realtimeSinceStartup;
            // Kayıt karesi işlemcide okunabilir: doğrudan burada küçült (GPU'dan geri okuma 1-3 kare gecikme ekler)
            if (kaynak is Texture2D t2 && t2.isReadable && (t2.format == TextureFormat.RGB24 || t2.format == TextureFormat.RGBA32))
            {
                _renkGeldi = false;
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
                RenkAl(v);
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
            SiniriBul();
            Olcekle(_ham);
            SonucuBildir();
        }

        /// <summary>Yalnız modelin kendi süresi (LiteRT'de normalize + çıkarım), kopya ve bekleme hariç.</summary>
        public float ModelSureMs { get; private set; }

        void Update()
        {
            if (_lite != null) { LiteGuncelle(); return; }
            if (!_bekliyor || !_cikis.IsReadbackRequestDone()) return;
            if (_renkBekliyor && ++_sonucBekleme < 6) return;   // aynı karenin rengi birkaç kare sonra gelir
            _bekliyor = false;
            var p = _cikis.DownloadToArray();
            SonSureMs = (Time.realtimeSinceStartup - _baslangic) * 1000f;
            ModelSureMs = SonSureMs;
            _sonucZamanlari.Enqueue(Time.realtimeSinceStartup);
            SiniriBul();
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

            // 2) Metreye çevir: zemin kendi bilinen uzaklığına, dik yüzeyler görünen duvar diplerine ve işaretlere oturur
            _olcek.Cevir(_metre, SonSinir);

            float dMin = 99f, dMax = 0f;
            for (int i = 0; i < _metre.Length; i++)
            {
                float d = _metre[i];
                if (d < dMin) dMin = d;
                if (d > dMax) dMax = d;
            }
            _logSayac++;
            if (_logSayac == 1 || _logSayac == 30 || _logSayac == 90)
                Debug.Log($"[MidasDerinlik] kare #{_logSayac}: motor={Motor} model={ModelSureMs:0.0}ms toplam={SonSureMs:0.0}ms hz={SaniyedeSonuc:0.0} a={_olcek.A:0.0000} b={_olcek.B:0.00} dik={_olcek.Alfa:0.00}/{_olcek.Beta:0.00} sinir={(SonSinir != null ? 1 : 0)} min={dMin:0.00}m max={dMax:0.00}m gecerli={_olcek.Gecerli}");
        }

        /// <summary>Kayıt başa sarılınca ölçek süzgecini sıfırla.</summary>
        public void Sifirla()
        {
            _olcek.Sifirla();
            _zemin.Sifirla();
        }
    }
}
