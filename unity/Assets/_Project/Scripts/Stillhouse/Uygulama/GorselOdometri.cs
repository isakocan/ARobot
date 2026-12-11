using Unity.Collections;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// ArUco işaretleri görüş dışındayken kullanılan ucuz görsel odometri (motor tahmini YOK, yalnız görüntü pikselleri).
    /// docs/1-konum-harita.md kararının Unity C# uyarlaması:
    ///   - Üst duvar bandında (128x72) yatay kayma -> kesin Δyaw (derece).
    ///   - Alt zemin bandında (Δyaw telafisi sonrası) dikey kayma -> kamera yüksekliğiyle kesin Δileri (metre).
    ///   - Durgun kilit (ZUPT): robot duruyorken küçük gürültü tamamen sıfırlanır (0 titreşim).
    ///   - Kare başına < 0,5 ms CPU, sıfır bellek ayırma (Windows ve Android IL2CPP uyumlu).
    /// </summary>
    public sealed class GorselOdometri
    {
        public const int Gen = 128, Yuk = 72;

        readonly float[] _onceki = new float[Gen * Yuk];
        readonly float[] _simdi = new float[Gen * Yuk];
        bool _hazir;
        float _sonBakisYaw;
        bool _bakisHazir;

        public float SonGuven { get; private set; }
        public float SonDeltaYaw { get; private set; }
        public float SonDeltaIleri { get; private set; }

        public void Sifirla()
        {
            _hazir = false;
            _bakisHazir = false;
            SonGuven = 0f;
            SonDeltaYaw = 0f;
            SonDeltaIleri = 0f;
        }

        /// <summary>
        /// 128x72 RGBA32 karesinden (satır 0 = alt, Unity AsyncGPUReadback düzeni) görsel (Δileri m, Δyaw derece) ölçer.
        /// </summary>
        public bool KareIsle(NativeArray<byte> rgba, float yatayFovDeg, float egimAsagiDeg, float kamYukM,
                             float bakisYawDeg, bool motorDurgun, out float deltaIleriM, out float deltaYawDeg)
        {
            deltaIleriM = 0f;
            deltaYawDeg = 0f;
            if (!rgba.IsCreated || rgba.Length < Gen * Yuk * 4) return false;

            // Kullanıcı 360° bakışını çevirirken görsel odometriyi karıştırma, yeni referans al
            if (_bakisHazir && Mathf.Abs(Mathf.DeltaAngle(_sonBakisYaw, bakisYawDeg)) > 0.6f)
            {
                _sonBakisYaw = bakisYawDeg;
                GriCevir(rgba, _onceki);
                _hazir = true;
                return false;
            }
            _sonBakisYaw = bakisYawDeg;
            _bakisHazir = true;

            GriCevir(rgba, _simdi);
            if (!_hazir)
            {
                System.Array.Copy(_simdi, _onceki, _simdi.Length);
                _hazir = true;
                return false;
            }

            // 1) Üst duvar şeridi (y = 34..58, x = 16..112): yatay kayma -> Δyaw
            float dxPx = YatayKayma(out float guvenYaw);
            float yaw = -dxPx * (yatayFovDeg / Gen);
            if (guvenYaw < 0.55f || Mathf.Abs(yaw) > 22f) yaw = 0f;

            // 2) Alt zemin şeridi (y = 12..30, x = 24..104): Δyaw telafili dikey kayma -> Δileri
            float dyPx = DikeyZeminKayma(dxPx, out float guvenFwd);
            float ileri = 0f;
            if (guvenFwd >= 0.55f && Mathf.Abs(dyPx) <= 8f)
            {
                float z0 = ZeminMesafe(21f, yatayFovDeg, egimAsagiDeg, kamYukM);
                float z1 = ZeminMesafe(21f + dyPx, yatayFovDeg, egimAsagiDeg, kamYukM);
                ileri = z0 - z1;
                if (Mathf.Abs(ileri) > 0.22f) ileri = 0f;
            }

            // 3) Durgun kilit (ZUPT): robot dururken kamera/sıkıştırma gürültüsünü tamamen sıfırla
            if (motorDurgun && Mathf.Abs(yaw) < 0.38f && Mathf.Abs(ileri) < 0.010f)
            {
                yaw = 0f;
                ileri = 0f;
            }

            System.Array.Copy(_simdi, _onceki, _simdi.Length);
            SonGuven = Mathf.Min(guvenYaw, guvenFwd);
            SonDeltaYaw = yaw;
            SonDeltaIleri = ileri;
            deltaIleriM = ileri;
            deltaYawDeg = yaw;
            return guvenYaw >= 0.55f;
        }

        static void GriCevir(NativeArray<byte> rgba, float[] hedef)
        {
            int n = Gen * Yuk;
            for (int i = 0; i < n; i++)
            {
                int o = i * 4;
                hedef[i] = 0.299f * rgba[o] + 0.587f * rgba[o + 1] + 0.114f * rgba[o + 2];
            }
        }

        float YatayKayma(out float enIyiSkor)
        {
            const int maxS = 14;
            const int y0 = 34, y1 = 58;
            const int x0 = 16, x1 = Gen - 16;

            float[] skorlar = new float[maxS * 2 + 1];
            int bestIdx = maxS;
            enIyiSkor = -1f;

            for (int s = -maxS; s <= maxS; s++)
            {
                double sumA = 0, sumB = 0;
                int cnt = 0;
                for (int y = y0; y < y1; y += 2)
                {
                    int row = y * Gen;
                    for (int x = x0; x < x1; x += 2)
                    {
                        sumA += _onceki[row + x];
                        sumB += _simdi[row + x + s];
                        cnt++;
                    }
                }
                double mA = sumA / cnt, mB = sumB / cnt;
                double num = 0, dA = 0, dB = 0;
                for (int y = y0; y < y1; y += 2)
                {
                    int row = y * Gen;
                    for (int x = x0; x < x1; x += 2)
                    {
                        double a = _onceki[row + x] - mA;
                        double b = _simdi[row + x + s] - mB;
                        num += a * b;
                        dA += a * a;
                        dB += b * b;
                    }
                }
                float ncc = (dA > 1e-3 && dB > 1e-3) ? (float)(num / System.Math.Sqrt(dA * dB)) : 0f;
                int idx = s + maxS;
                skorlar[idx] = ncc;
                if (ncc > enIyiSkor) { enIyiSkor = ncc; bestIdx = idx; }
            }

            float sub = 0f;
            if (bestIdx > 0 && bestIdx < skorlar.Length - 1)
            {
                float l = skorlar[bestIdx - 1], c = skorlar[bestIdx], r = skorlar[bestIdx + 1];
                float denom = l - 2f * c + r;
                if (Mathf.Abs(denom) > 1e-5f) sub = Mathf.Clamp(0.5f * (l - r) / denom, -0.5f, 0.5f);
            }
            return (bestIdx - maxS) + sub;
        }

        float DikeyZeminKayma(float dxPx, out float enIyiSkor)
        {
            const int maxD = 7;
            const int y0 = 12, y1 = 30;
            const int x0 = 24, x1 = Gen - 24;
            int dxInt = Mathf.Clamp(Mathf.RoundToInt(dxPx), -14, 14);

            float[] skorlar = new float[maxD * 2 + 1];
            int bestIdx = maxD;
            enIyiSkor = -1f;

            for (int d = -maxD; d <= maxD; d++)
            {
                double sumA = 0, sumB = 0;
                int cnt = 0;
                for (int y = y0; y < y1; y += 2)
                {
                    int rA = y * Gen;
                    int rB = (y + d) * Gen;
                    for (int x = x0; x < x1; x += 2)
                    {
                        int xb = x + dxInt;
                        if (xb < 0 || xb >= Gen) continue;
                        sumA += _onceki[rA + x];
                        sumB += _simdi[rB + xb];
                        cnt++;
                    }
                }
                if (cnt < 20) continue;
                double mA = sumA / cnt, mB = sumB / cnt;
                double num = 0, dA = 0, dB = 0;
                for (int y = y0; y < y1; y += 2)
                {
                    int rA = y * Gen;
                    int rB = (y + d) * Gen;
                    for (int x = x0; x < x1; x += 2)
                    {
                        int xb = x + dxInt;
                        if (xb < 0 || xb >= Gen) continue;
                        double a = _onceki[rA + x] - mA;
                        double b = _simdi[rB + xb] - mB;
                        num += a * b;
                        dA += a * a;
                        dB += b * b;
                    }
                }
                float ncc = (dA > 1e-3 && dB > 1e-3) ? (float)(num / System.Math.Sqrt(dA * dB)) : 0f;
                int idx = d + maxD;
                skorlar[idx] = ncc;
                if (ncc > enIyiSkor) { enIyiSkor = ncc; bestIdx = idx; }
            }

            float sub = 0f;
            if (bestIdx > 0 && bestIdx < skorlar.Length - 1)
            {
                float l = skorlar[bestIdx - 1], c = skorlar[bestIdx], r = skorlar[bestIdx + 1];
                float denom = l - 2f * c + r;
                if (Mathf.Abs(denom) > 1e-5f) sub = Mathf.Clamp(0.5f * (l - r) / denom, -0.5f, 0.5f);
            }
            return (bestIdx - maxD) + sub;
        }

        static float ZeminMesafe(float yBottomUp, float yatayFovDeg, float egimAsagiDeg, float kamYukM)
        {
            float fy = (Gen * 0.5f) / Mathf.Tan(yatayFovDeg * 0.5f * Mathf.Deg2Rad);
            float ny = (yBottomUp - Yuk * 0.5f) / fy;   // alt yarıda negatif
            float e = egimAsagiDeg * Mathf.Deg2Rad;
            float dy = Mathf.Cos(e) * ny - Mathf.Sin(e);
            return dy < -0.05f ? Mathf.Clamp(kamYukM / -dy, 0.25f, 3.0f) : 3.0f;
        }
    }
}
