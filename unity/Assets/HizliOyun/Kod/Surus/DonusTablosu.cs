using UnityEngine;

namespace HizliOyun
{
    /// <summary>İstenen dönüşü teker farkına, teker hızını motor komutuna çevirir.</summary>
    public sealed class DonusTablosu
    {
        public float K = Ayarlar.DonusK, E = Ayarlar.DonusE;

        // 15 Ara kayıtlarında ölçülen teker hızı (m/sn) ve motor komutu (0-255)
        static readonly float[] Ms = { 0f, 0.17f, 0.24f, 0.28f, 0.32f, 0.42f, 0.44f };
        static readonly float[] Komutlar = { 0f, 45f, 100f, 120f, 160f, 200f, 255f };

        /// <summary>w rad/sn (sağa artı) için sol − sağ teker farkı, m/sn.</summary>
        public float Fark(float w)
        {
            float m = Mathf.Abs(w);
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
