using System;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Zeminin gerçek rengiyle duvar ve eşya dibini bulur. Derinlik modeli yakın duvarın dibini bakışların çoğunda
    /// kaçırıyor, arkasını açık zemin sanıyordu (docs/2-ar-sabitlik.md 2.7). Burada her sütun robotun önünden başlayıp
    /// yukarı taranır: zeminin rengi ve dokusu belirgin biçimde değiştiği satır duvarın ya da eşyanın dibidir.
    /// Zeminin uzaklığı kamera yüksekliğinden bilindiği için o satır doğrudan metreye çevrilir.
    /// Kare başına bellek ayırmaz.
    /// </summary>
    public sealed class ZeminSiniri
    {
        public const int Sutun = 128;               // çıktı sütunu (derinlik ızgarasıyla aynı)
        const int YatayYari = 6, KomsuYari = 8;     // 13 piksellik yatay ortalama, 17 sütunluk ortanca
        const float EnAzFark = 15f, SapmaKati = 3.3f, Ogrenme = 0.25f;
        const int UstUste = 2;
        const float Menzil = 2.7f;

        /// <summary>Her sütunda zeminin bittiği uzaklık (kamera ekseni boyunca, metre). Sınır görülmediyse sonsuz.</summary>
        public readonly float[] Uzaklik = new float[Sutun];
        /// <summary>Zemin çok desenliyse ya da görüntü uygun değilse kapanır, harita yalnız derinlikle çalışır.</summary>
        public bool Guvenilir { get; private set; }
        public float Guven { get; private set; } = 1f;

        int _w, _r;                       // genişlik ve yarıya indirilmiş satır sayısı
        float[] _zf, _kenar;              // satırın ve satır alt kenarının zemin uzaklığı
        float[] _a, _b, _muA, _muB, _sd;
        int[] _say, _sinir;
        readonly int[] _sirali = new int[KomsuYari * 2 + 1];
        float _enBoy, _egim, _kamY, _fov;

        void Hazirla(int w, int h, float enBoy, float yatayFov, float egim, float kamY)
        {
            int r = h / 2;
            if (_w == w && _r == r && Mathf.Abs(_enBoy - enBoy) < 1e-3f && Mathf.Abs(_egim - egim) < 0.2f && Mathf.Abs(_kamY - kamY) < 2e-3f && Mathf.Approximately(_fov, yatayFov)) return;
            if (_w != w || _r != r)
            {
                _a = new float[w]; _b = new float[w]; _muA = new float[w]; _muB = new float[w]; _sd = new float[w];
                _say = new int[w]; _sinir = new int[w];
                _zf = new float[r]; _kenar = new float[r];
            }
            _w = w; _r = r; _enBoy = enBoy; _egim = egim; _kamY = kamY; _fov = yatayFov;
            float fy = r * 0.5f * enBoy / Mathf.Tan(yatayFov * 0.5f * Mathf.Deg2Rad);
            float ce = Mathf.Cos(egim * Mathf.Deg2Rad), se = Mathf.Sin(egim * Mathf.Deg2Rad);
            for (int v = 0; v < r; v++)
            {
                float d0 = ce * (r * 0.5f - (v + 0.5f)) / fy - se, d1 = ce * (r * 0.5f - (v + 1f)) / fy - se;
                _zf[v] = d0 < -1e-4f ? kamY / -d0 : float.PositiveInfinity;
                _kenar[v] = d1 < -1e-4f ? kamY / -d1 : float.PositiveInfinity;
            }
        }

        /// <summary>RGBA32 kare (ilk satır en altta, Unity dokusu gibi), en-boyu sıkıştırılmış olabilir.</summary>
        public void Isle(byte[] px, int w, int h, float enBoy, float yatayFov, float egim, float kamY)
        {
            Hazirla(w, h, enBoy, yatayFov, egim, kamY);
            int r = _r, ilk = r - 6;
            Array.Clear(_muA, 0, w); Array.Clear(_muB, 0, w); Array.Clear(_say, 0, w);
            for (int x = 0; x < w; x++) { _sd[x] = 6f; _sinir[x] = -1; }
            for (int v = r - 1; v >= 0; v--)
            {
                if (_zf[v] > Menzil) break;
                SatirOku(px, w, h, v);
                if (v >= ilk)
                {
                    for (int x = 0; x < w; x++) { _muA[x] += _a[x] / 6f; _muB[x] += _b[x] / 6f; }
                    continue;
                }
                for (int x = 0; x < w; x++)
                {
                    if (_sinir[x] >= 0) continue;
                    float f = Mathf.Max(Mathf.Abs(_a[x] - _muA[x]), Mathf.Abs(_b[x] - _muB[x]));
                    if (f > Mathf.Max(EnAzFark, SapmaKati * _sd[x]))
                    {
                        if (++_say[x] >= UstUste) _sinir[x] = v + UstUste - 1;
                        continue;
                    }
                    _say[x] = 0;
                    _muA[x] += (_a[x] - _muA[x]) * Ogrenme;
                    _muB[x] += (_b[x] - _muB[x]) * Ogrenme;
                    _sd[x] = _sd[x] * 0.9f + f * 0.125f;
                }
            }
            // Komşu sütunların ortancası: tek tük hatalı nokta elenir, küçük boşluk dolar
            int yakin = 0;
            for (int u = 0; u < Sutun; u++)
            {
                int m = u * w / Sutun, n = 0;
                for (int k = Mathf.Max(0, m - KomsuYari); k <= Mathf.Min(w - 1, m + KomsuYari); k++)
                {
                    int s = _sinir[k], j = n++;
                    while (j > 0 && _sirali[j - 1] > s) { _sirali[j] = _sirali[j - 1]; j--; }
                    _sirali[j] = s;
                }
                int orta = _sirali[n / 2];
                float z = orta < 0 ? float.PositiveInfinity : _zf[orta];
                Uzaklik[u] = z;
                if (z < 0.42f) yakin++;
            }
            // Robotun burnunun dibinde sürekli "duvar" görülüyorsa zemin bu yönteme uygun değildir (iri desen, parlak fayans)
            Guven += ((yakin > Sutun * 2 / 5 ? 0f : 1f) - Guven) * 0.06f;
            Guvenilir = Guven > 0.55f;
        }

        void SatirOku(byte[] px, int w, int h, int v)
        {
            // İki resim satırı birlikte okunur, sonra 13 pikselde yatay ortalama alınır
            int s0 = (h - 1 - v * 2) * w * 4, s1 = s0 - w * 4;
            float ta = 0f, tb = 0f;
            for (int x = -YatayYari; x <= YatayYari; x++) { Al(px, s0, s1, Mathf.Clamp(x, 0, w - 1), out float a, out float b); ta += a; tb += b; }
            const float bol = 1f / (2 * YatayYari + 1);
            for (int x = 0; x < w; x++)
            {
                _a[x] = ta * bol; _b[x] = tb * bol;
                Al(px, s0, s1, Mathf.Min(w - 1, x + YatayYari + 1), out float a1, out float b1);
                Al(px, s0, s1, Mathf.Max(0, x - YatayYari), out float a0, out float b0);
                ta += a1 - a0; tb += b1 - b0;
            }
        }

        static void Al(byte[] px, int s0, int s1, int x, out float parlak, out float renk)
        {
            int i = s0 + x * 4, j = s1 + x * 4;
            int r = px[i] + px[j], g = px[i + 1] + px[j + 1], b = px[i + 2] + px[j + 2];
            parlak = 0.1495f * r + 0.2935f * g + 0.057f * b;
            renk = 0.4f * (r - b);
        }

        public void Sifirla()
        {
            Guven = 1f;
            Guvenilir = false;
            for (int u = 0; u < Sutun; u++) Uzaklik[u] = float.PositiveInfinity;
        }
    }
}
