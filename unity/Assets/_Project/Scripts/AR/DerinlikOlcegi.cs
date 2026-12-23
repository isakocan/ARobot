using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Derinlik modelinin göreli (ters) çıktısını metreye çevirir. İki ölçek birlikte tutulur:
    /// - Zemin ölçeği: robotun önündeki zeminin bilinen uzaklığına oturur. Zemin pikselleri bununla çevrilir.
    /// - Dik yüzey ölçeği: görünen duvar dipleri (ZeminSiniri) ve yeri bilinen işaretlerle oturur. Duvar, dolap ve eşya
    ///   bununla çevrilir. Yalnız zemin ölçeğiyle duvarlar ortanca 1,6, en kötü anlarda 4 kat uzak ölçülüyordu,
    ///   bu ölçekle 1,15 ve 1,3 kat (16 Ara, üç gerçek tur, işaretlerin bilinen yerine göre).
    /// </summary>
    public sealed class DerinlikOlcegi
    {
        public const int Gen = 128, Yuk = 76;
        // Dik yüzey düzeltmesi: 1/z = Alfa * (zemin ölçeğindeki 1/z) + Beta. Başlangıç değeri kayıtların ortalaması
        const float AlfaIlk = 0.93f, BetaIlk = 0.21f;

        float[] _zeminTers, _zf;  // zemin pikselinin beklenen ters derinliği, satırın zemin uzaklığı
        int[] _zeminIndeks;
        float[] _artik, _sirali;
        bool _abVar;
        float _a, _b;
        int _ufuk;
        float _alfa = AlfaIlk, _beta = BetaIlk;

        public float A => _a;
        public float B => _b;
        public float Alfa => _alfa;
        public float Beta => _beta;
        public bool Gecerli { get; private set; }

        /// <summary>Ölçeği yeri bilinen bir noktaya bağlar: x sütun, y satır (128x76 ızgara), z gerçek uzaklık (m).</summary>
        public readonly List<Vector3> Isaretler = new List<Vector3>(8);

        readonly List<int> _liste = new List<int>(Gen * Yuk);

        public void ZeminKur(float enBoy, float yatayFov, float egim, float kamY)
        {
            float f = Yuk * 0.5f * enBoy / Mathf.Tan(yatayFov * 0.5f * Mathf.Deg2Rad);
            float cy = Yuk * 0.5f, e = egim * Mathf.Deg2Rad;
            if (_zeminTers == null) { _zeminTers = new float[Gen * Yuk]; _zf = new float[Yuk]; }
            else Array.Clear(_zeminTers, 0, _zeminTers.Length);
            _ufuk = 0;
            _liste.Clear();
            for (int v = 0; v < Yuk; v++)
            {
                float ny = (cy - (v + 0.5f)) / f;
                float dy = Mathf.Cos(e) * ny - Mathf.Sin(e);
                _zf[v] = dy < -1e-4f ? kamY / -dy : float.PositiveInfinity;
                if (_zf[v] > 8f) _ufuk = v;
                if (dy >= -0.12f || v <= (int)(Yuk * 0.60f)) continue;
                float zf = Mathf.Clamp(kamY / -dy, 0.3f, 3f);
                for (int u = 0; u < Gen; u++)
                {
                    _zeminTers[v * Gen + u] = 1f / zf;
                    _liste.Add(v * Gen + u);
                }
            }
            if (_zeminIndeks == null || _zeminIndeks.Length != _liste.Count)
            {
                _zeminIndeks = new int[_liste.Count];
                _artik = new float[_liste.Count];
                _sirali = new float[_liste.Count];
            }
            _liste.CopyTo(_zeminIndeks);
        }

        public void Sifirla()
        {
            _abVar = false;
            _alfa = AlfaIlk;
            _beta = BetaIlk;
        }

        /// <summary>128x76 ham model çıktısını yerinde metreye çevirir. sinir: sütun başına zeminin bittiği uzaklık ya da null.</summary>
        public void Cevir(float[] m, float[] sinir)
        {
            ZemineOturt(m);
            for (int i = 0; i < m.Length; i++) m[i] = _sonA * m[i] + _sonB;      // zemin ölçeğinde 1/z
            DikeOturt(m, sinir);
            for (int v = 0; v < Yuk; v++)
            {
                int s = v * Gen;
                float zf = _zf[v];
                for (int u = 0; u < Gen; u++)
                {
                    bool zemin = zf < 2.7f && (sinir == null || zf < sinir[u] * 0.97f);
                    float t = zemin ? m[s + u] : _alfa * m[s + u] + _beta;
                    m[s + u] = 1f / Mathf.Clamp(t, 0.14f, 4f);
                }
            }
        }

        float _sonA, _sonB;

        void ZemineOturt(float[] m)
        {
            float a = _abVar ? _a : 0.01f, b = _abVar ? _b : 1f;
            Gecerli = false;
            int n = _zeminIndeks != null ? _zeminIndeks.Length : 0;
            if (n > 0)
            {
                Oturt(m, null, out a, out b);
                for (int k = 0; k < n; k++)
                {
                    int i = _zeminIndeks[k];
                    _artik[k] = Mathf.Abs(a * m[i] + b - _zeminTers[i]);
                }
                Array.Copy(_artik, _sirali, n);
                Array.Sort(_sirali, 0, n);
                float esik = _sirali[(int)(0.75f * (n - 1))];
                int icerde = 0;
                for (int k = 0; k < n; k++) if (_artik[k] < esik) icerde++;
                if (icerde > n / 5) Oturt(m, esik, out a, out b);

                int say = 0;
                for (int k = 0; k < n; k++)
                    if (_artik[k] < esik)
                    {
                        int i = _zeminIndeks[k];
                        _sirali[say++] = Mathf.Abs((a * m[i] + b) - _zeminTers[i]) / Mathf.Max(_zeminTers[i], 0.1f);
                    }
                float medRel = 1f;
                if (say > 0)
                {
                    Array.Sort(_sirali, 0, say);
                    medRel = _sirali[say / 2];
                }

                double topAlt = 0, topUst = 0;
                int sayAlt = 0, sayUst = 0;
                int vUst0 = (int)(Yuk * 0.62f), vUst1 = (int)(Yuk * 0.68f);
                for (int v = Yuk - 4; v < Yuk; v++)
                    for (int u = 0; u < Gen; u++) { topAlt += m[v * Gen + u]; sayAlt++; }
                for (int v = vUst0; v <= vUst1 && v < Yuk; v++)
                    for (int u = 0; u < Gen; u++) { topUst += m[v * Gen + u]; sayUst++; }
                float pAlt = sayAlt > 0 ? (float)(topAlt / sayAlt) : 0f;
                float pUst = sayUst > 0 ? (float)(topUst / sayUst) : 0f;

                // Duvara bakarken bozuk ölçek eskisini ezmez
                Gecerli = a > 1e-5f && medRel < 0.24f && pAlt > pUst;
                if (_abVar)
                {
                    if (Gecerli && a >= _a * 0.35f && a <= _a * 2.8f)
                    {
                        _a = 0.8f * _a + 0.2f * a;
                        _b = 0.8f * _b + 0.2f * b;
                    }
                    a = _a;
                    b = _b;
                }
                else if (a > 1e-5f && medRel < 0.35f)
                {
                    _a = a;
                    _b = b;
                    _abVar = true;
                }
                else a = Mathf.Max(a, 1e-4f);
            }
            _sonA = a;
            _sonB = b;
        }

        /// <summary>Duvar dipleri ve işaretlerle 1/z doğrusunu oturtur. t: zemin ölçeğindeki 1/z.</summary>
        void DikeOturt(float[] t, float[] sinir)
        {
            double zs = 0, zx = 0, zy = 0, zxx = 0, zxy = 0;     // zemin (bağıl hata ağırlığıyla)
            double ds = 0, dx = 0, dy = 0, dxx = 0, dxy = 0;     // duvar dibi
            double ks = 0, kx = 0, ky = 0, kxx = 0, kxy = 0;     // işaret
            int duvarSay = 0;
            for (int u = 2; u < Gen - 2; u += 2)
            {
                float s = sinir != null ? sinir[u] : float.PositiveInfinity;
                bool var_ = !float.IsInfinity(s);
                for (int v = Yuk - 1; v > _ufuk && _zf[v] < 2.4f; v--)
                {
                    if (var_ ? _zf[v] > s * 0.96f : _zf[v] > 0.85f) break;
                    double x = t[v * Gen + u], y = 1.0 / _zf[v], w = _zf[v] * _zf[v];
                    zs += w; zx += w * x; zy += w * y; zxx += w * x * x; zxy += w * x * y;
                }
                if (!var_) continue;
                int dip = Yuk - 1;
                while (dip > _ufuk && _zf[dip - 1] < s) dip--;
                // Dik yüzeyde ters derinlik ufka kadar düşmez, zeminde hızla düşer
                float ust = 0f, alt = 0f;
                for (int v = Mathf.Max(0, _ufuk - 3); v <= _ufuk; v++) ust += 0.25f * t[v * Gen + u];
                for (int v = Mathf.Max(0, dip - 1); v <= dip; v++) alt += 0.5f * t[v * Gen + u];
                if (ust < alt * Mathf.Lerp(0.36f, 0.28f, (s - 0.9f) / 0.7f)) continue;
                double dw = s * s;
                for (int v = dip - 2; v > dip - 8 && v > _ufuk - 4 && v >= 0; v--)
                {
                    double x = t[v * Gen + u], y = 1.0 / s;
                    ds += dw; dx += dw * x; dy += dw * y; dxx += dw * x * x; dxy += dw * x * y;
                    duvarSay++;
                }
            }
            for (int i = 0; i < Isaretler.Count; i++)
            {
                var p = Isaretler[i];
                int u0 = (int)p.x, v0 = (int)p.y;
                double y = 1.0 / p.z, w = p.z * p.z;
                for (int v = v0 - 2; v <= v0 + 2; v++)
                    for (int u = u0 - 2; u <= u0 + 2; u++)
                    {
                        if (u < 1 || u > Gen - 2 || v < 1 || v > Yuk - 2) continue;
                        double x = t[v * Gen + u];
                        ks += w; kx += w * x; ky += w * y; kxx += w * x * x; kxy += w * x * y;
                    }
            }
            bool oturdu = false;
            if (zs > 0 && (ds > 0 || ks > 0))
            {
                // Duvar dipleri ve işaretler zemin kadar ağırlık alır, az nokta varsa daha az
                double wd = ds > 0 ? zs / ds * Math.Min(1.0, duvarSay / 120.0) : 0, wk = ks > 0 ? zs / ks : 0;
                double s = zs + wd * ds + wk * ks, sx = zx + wd * dx + wk * kx, sy = zy + wd * dy + wk * ky;
                double sxx = zxx + wd * dxx + wk * kxx, sxy = zxy + wd * dxy + wk * kxy, d = s * sxx - sx * sx;
                if (Math.Abs(d) > 1e-9)
                {
                    float alfa = (float)((s * sxy - sx * sy) / d), beta = (float)((sy - alfa * sx) / s);
                    if (alfa > 0.3f && alfa < 2f && beta > -0.6f && beta < 1.2f)
                    {
                        _alfa += (alfa - _alfa) * 0.35f;
                        _beta += (beta - _beta) * 0.35f;
                        oturdu = true;
                    }
                }
            }
            if (!oturdu)
            {
                _alfa += (AlfaIlk - _alfa) * 0.02f;
                _beta += (BetaIlk - _beta) * 0.02f;
            }
        }

        void Oturt(float[] m, float? esik, out float a, out float b)
        {
            double sx = 0, sy = 0, sxx = 0, sxy = 0;
            int c = 0;
            for (int k = 0; k < _zeminIndeks.Length; k++)
            {
                if (esik.HasValue && !(_artik[k] < esik.Value)) continue;
                int i = _zeminIndeks[k];
                double x = m[i], y = _zeminTers[i];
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
    }
}
