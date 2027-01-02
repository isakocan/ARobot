using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// 360° kameranın iki merceği birkaç santim ayrıdır, bu yüzden yakın cisimler birleşme yerinde (robotun iki yanı) iki kere görünürdü.
    /// Birleşme çemberinin her derecesinde iki görüntü arasındaki kaymayı bulur (tools/bitirme_videosu/arka.py dikis_bedel + dikis_coz'un hafif hâli).
    /// Ölçüm çözücü iş parçacığında gri kareden yapılır, sonuç aynı kareyle birlikte ekrana gelir.
    /// </summary>
    public sealed class MercekDikis
    {
        const int N = 360, Yon = 720, Kay = 31, U = 13, Sat = 79;      // Kay: -6..1,5° arası 0,25° adım, U: çemberin iki yanında ±3°, Sat: 0,125° satır
        const float KayBas = -6f, KayAdim = 0.25f, Ince = 0.125f;
        // Mercek ölçüleri DualFisheye ile aynı
        static readonly float[] L1 = { 318.20f, 316.51f, 189.07f, -0.0280f }, L2 = { 960.28f, 317.94f, 190.24f, -0.0256f };
        static readonly int DikisId = Shader.PropertyToID("_HizliDikis"), VarId = Shader.PropertyToID("_HizliDikisVar");

        readonly int[] _i1 = new int[Sat * Yon], _i2 = new int[Sat * Yon];      // piksel (y << 16 | x)
        readonly byte[] _f1 = new byte[Sat * Yon * 2], _f2 = new byte[Sat * Yon * 2];
        readonly float[] _a = new float[Sat * Yon], _b = new float[Sat * Yon];
        readonly float[] _ham = new float[Kay * N], _bedel = new float[Kay * N], _t = new float[Kay], _t2 = new float[Kay], _top = new float[N];
        readonly float[] _p1 = new float[N], _p2 = new float[N], _kayma = new float[N], _oran = new float[N], _gecici = new float[N];
        readonly byte[] _iz = new byte[Kay * N * 3], _gel = new byte[Kay];
        bool _ilk = true;
        Texture2D _doku;
        /// <summary>Son ölçümün süresi (ms).</summary>
        public float SonMs { get; private set; }

        public MercekDikis(Matrix4x4 mercek2)
        {
            for (int s = 0; s < Sat; s++)
                for (int j = 0; j < Yon; j++)
                {
                    float ps = (j + 0.5f) / Yon * Mathf.PI * 2f, f1 = (-3.75f + s * Ince) * Mathf.Deg2Rad, f2 = (-6f + s * Ince) * Mathf.Deg2Rad;
                    Yaz(new Vector3(Mathf.Cos(f1) * Mathf.Cos(ps), Mathf.Cos(f1) * Mathf.Sin(ps), Mathf.Sin(f1)), L1, _i1, _f1, s * Yon + j);
                    var e = new Vector3(Mathf.Cos(f2) * Mathf.Cos(ps), Mathf.Cos(f2) * Mathf.Sin(ps), Mathf.Sin(f2));
                    Yaz(mercek2.MultiplyVector(new Vector3(-e.x, e.y, -e.z)), L2, _i2, _f2, s * Yon + j);
                }
        }

        static void Yaz(Vector3 k, float[] l, int[] yer, byte[] pay, int i)
        {
            float th = Mathf.Acos(Mathf.Clamp(k.z, -1f, 1f)), n = Mathf.Max(1e-6f, Mathf.Sqrt(k.x * k.x + k.y * k.y)), r = th * (1f + l[3] * (th * th - 1f)) * l[2];
            float x = Mathf.Clamp(l[0] + k.x / n * r - 0.5f, 0f, 1278f), y = Mathf.Clamp(l[1] - k.y / n * r - 0.5f, 0f, 718f);
            int ix = (int)x, iy = (int)y;
            yer[i] = iy << 16 | ix; pay[i * 2] = (byte)((x - ix) * 255f); pay[i * 2 + 1] = (byte)((y - iy) * 255f);
        }

        static void Oku(byte[] y, int stride, int[] yer, byte[] pay, float[] cik)
        {
            for (int i = 0; i < yer.Length; i++)
            {
                int p = (yer[i] >> 16) * stride + (yer[i] & 0xFFFF), fx = pay[i * 2], fy = pay[i * 2 + 1];
                int ust = y[p] * (255 - fx) + y[p + 1] * fx, alt = y[p + stride] * (255 - fx) + y[p + stride + 1] * fx;
                cik[i] = (ust * (255 - fy) + alt * fy) * (1f / (255f * 255f * 219f));
            }
        }

        /// <summary>Çözücü iş parçacığında çağrılır. Dönen dizi: [kayma (radyan), ln oran] × 360.</summary>
        public float[] Olc(byte[] y, int en, int boy, int stride)
        {
            if (y == null || en != 1280 || boy != 720 || y.Length < stride * 720) return null;
            var saat = System.Diagnostics.Stopwatch.StartNew();
            Oku(y, stride, _i1, _f1, _a); Oku(y, stride, _i2, _f2, _b);

            // 1) her kayma için iki görüntünün farkı (ışık farkı sayılmasın diye sütun ortalaması düşülür)
            Array.Clear(_ham, 0, _ham.Length);
            for (int k = 0; k < Kay; k++)
            {
                int s1 = Kay - 1 - k, s2 = k;       // 1. mercek u - k/2, 2. mercek u + k/2: ikisi de 0,125°'lik satırlara denk gelir
                for (int j = 0; j < Yon; j++)
                {
                    float m = 0f;
                    for (int u = 0; u < U; u++) m += _a[(s1 + u * 4) * Yon + j] - _b[(s2 + u * 4) * Yon + j];
                    m /= U;
                    float t = 0f;
                    for (int u = 0; u < U; u++)
                    {
                        float f = _a[(s1 + u * 4) * Yon + j] - _b[(s2 + u * 4) * Yon + j] - m;
                        if (f < 0f) f = -f;
                        t += f < 0.25f ? f : 0.25f;
                    }
                    _ham[k * N + (j >> 1)] += t * (0.5f / U);
                }
            }
            float pay = _ilk ? 1f : 0.4f;       // komşu karelerle yumuşar, birleşme yeri kareden kareye oynamaz
            for (int k = 0; k < Kay; k++)
                for (int j = 0; j < N; j++)
                {
                    float o = (_ham[k * N + (j + N - 1) % N] + _ham[k * N + j] + _ham[k * N + (j + 1) % N]) / 3f + 1.2e-3f * Mathf.Abs(KayBas + k * KayAdim + 1.75f);
                    _bedel[k * N + j] += (o - _bedel[k * N + j]) * pay;
                }

            // 2) çember boyunca yumuşak kalan en ucuz kayma (dinamik programlama, çember üç kez dolanılır)
            const float ce = 0.002f * KayAdim;
            for (int k = 0; k < Kay; k++) _t[k] = _bedel[k * N];
            for (int i = 1; i < 3 * N; i++)
            {
                for (int k = 0; k < Kay; k++) { _t2[k] = _t[k]; _gel[k] = (byte)k; }
                for (int k = 1; k < Kay; k++) if (_t2[k - 1] + ce < _t2[k]) { _t2[k] = _t2[k - 1] + ce; _gel[k] = _gel[k - 1]; }
                for (int k = Kay - 2; k >= 0; k--) if (_t2[k + 1] + ce < _t2[k]) { _t2[k] = _t2[k + 1] + ce; _gel[k] = _gel[k + 1]; }
                int j = i % N;
                for (int k = 0; k < Kay; k++) { _t[k] = _t2[k] + _bedel[k * N + j]; _iz[i * Kay + k] = _gel[k]; }
            }
            int son = 0;
            for (int k = 1; k < Kay; k++) if (_t[k] < _t[son]) son = k;
            for (int i = 3 * N - 1; i >= N; i--) { if (i < 2 * N) _top[i - N] = KayBas + son * KayAdim; son = _iz[i * Kay + son]; }
            Yumusat(_top, 1.2f);

            // 3) iki merceğin parlaklık oranı
            for (int j = 0; j < N; j++)
            {
                float a = 0f, b = 0f;
                for (int u = 0; u < U; u++) { a += _a[(6 + u * 4) * Yon + j * 2]; b += _b[(24 + u * 4) * Yon + j * 2]; }
                _p1[j] = a / U; _p2[j] = b / U;
            }
            Yumusat(_p1, 5f); Yumusat(_p2, 5f);
            var c = new float[N * 2];
            for (int j = 0; j < N; j++)
            {
                float o = Mathf.Log(Mathf.Clamp((_p2[j] + 0.03f) / (_p1[j] + 0.03f), 0.75f, 1.33f));
                _kayma[j] += (_top[j] - _kayma[j]) * (_ilk ? 1f : 0.5f);
                _oran[j] += (o - _oran[j]) * pay;
                c[j * 2] = _kayma[j] * Mathf.Deg2Rad; c[j * 2 + 1] = _oran[j] * 2.2f;      // oran gama uzayında ölçüldü, çizim doğrusal ışıkta
            }
            _ilk = false;
            SonMs = (float)saat.Elapsed.TotalMilliseconds;
            return c;
        }

        void Yumusat(float[] v, float sigma)
        {
            int r = Mathf.CeilToInt(sigma * 2.5f);
            for (int j = 0; j < N; j++)
            {
                float t = 0f, w = 0f;
                for (int i = -r; i <= r; i++) { float g = Mathf.Exp(-i * i / (2f * sigma * sigma)); t += v[(j + i + N) % N] * g; w += g; }
                _gecici[j] = t / w;
            }
            Array.Copy(_gecici, v, N);
        }

        /// <summary>Kare ekrana konduğu anda (ana iş parçacığı).</summary>
        public void Uygula(float[] c)
        {
            if (c == null) return;
            if (_doku == null) _doku = new Texture2D(N, 1, TextureFormat.RGFloat, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "MercekDikis" };
            _doku.SetPixelData(c, 0); _doku.Apply(false);
            Shader.SetGlobalTexture(DikisId, _doku); Shader.SetGlobalFloat(VarId, 1f);
        }

        public void Sil() { if (_doku != null) UnityEngine.Object.Destroy(_doku); _doku = null; Shader.SetGlobalFloat(VarId, 0f); }
    }
}
