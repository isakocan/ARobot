using UnityEngine;

namespace HizliOyun
{
    /// <summary>İstenen dönüşü teker farkına, teker hızını motor komutuna çevirir.</summary>
    public sealed class DonusTablosu
    {
        public float K = Ayarlar.DonusK, E = Ayarlar.DonusE;
        /// <summary>Robotun bu zeminde istenene göre ne kadar fazla döndüğü. Kameradan ölçülen dönüşle sürerken kendiliğinden bulunur.</summary>
        public float Kazanc { get; private set; } = 1f;
        const float Gecikme = 0.24f, Pencere = 0.27f;      // komuttan görülen dönüşe geçen süre, ölçüm aralığı
        readonly System.Collections.Generic.List<(float t, float yaw, float w)> _iz = new System.Collections.Generic.List<(float, float, float)>();

        /// <summary>Her yeni konumda çağrılır. w: o an istenen dönüş, rad/sn.</summary>
        public void Izle(float t, float yawDerece, float w)
        {
            if (_iz.Count > 0 && (t <= _iz[_iz.Count - 1].t || t - _iz[_iz.Count - 1].t > 0.2f)) _iz.Clear();      // görüntü takıldıysa ölçme
            _iz.Add((t, yawDerece, w));
            while (_iz.Count > 0 && t - _iz[0].t > Gecikme + Pencere + 0.1f) _iz.RemoveAt(0);
            int b = _iz.FindIndex(q => t - q.t <= Pencere); if (b < 0 || _iz[b].t >= t - 0.15f) return;
            float top = 0f, enAz = float.MaxValue, enCok = float.MinValue; int n = 0;
            foreach (var q in _iz) if (t - q.t >= Gecikme * 0.6f && t - q.t <= Gecikme + Pencere) { top += q.w; n++; enAz = Mathf.Min(enAz, q.w); enCok = Mathf.Max(enCok, q.w); }
            if (n < 4 || enCok - enAz > 0.35f || Mathf.Abs(top / n) < 0.35f) return;      // yalnız düzgün süren dönüşten öğrenir
            float olculen = Mathf.DeltaAngle(_iz[b].yaw, yawDerece) * Mathf.Deg2Rad / (t - _iz[b].t), oran = olculen / (top / n);
            if (oran < 0.2f || oran > 3f) return;
            Kazanc = Mathf.Clamp(Kazanc * (1f + 0.06f * (oran - 1f)), 0.75f, 1.6f);
        }

        // 15 Ara kayıtlarında ölçülen teker hızı (m/sn) ve motor komutu (0-255)
        static readonly float[] Ms = { 0f, 0.17f, 0.24f, 0.28f, 0.32f, 0.42f, 0.44f };
        static readonly float[] Komutlar = { 0f, 45f, 100f, 120f, 160f, 200f, 255f };

        /// <summary>w rad/sn (sağa artı) için sol − sağ teker farkı, m/sn.</summary>
        public float Fark(float w)
        {
            float m = Mathf.Abs(w) / Kazanc;
            return Mathf.Sign(w) * (m / K + E * Mathf.Min(1f, m / 0.25f));
        }

        /// <summary>−1..1 motor komutu. 0,03 m/sn altı sıfırdır.</summary>
        public static float Komut(float ms)
        {
            float m = Mathf.Abs(ms);
            if (m < 0.03f) return 0f;
            for (int i = 1; i < Ms.Length; i++)
                if (m <= Ms[i]) return Mathf.Sign(ms) * Mathf.Lerp(Komutlar[i - 1], Komutlar[i], (m - Ms[i - 1]) / (Ms[i] - Ms[i - 1])) / 255f;
            return Mathf.Sign(ms);
        }
    }
}
