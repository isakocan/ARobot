using UnityEngine;

namespace HizliOyun
{
    /// <summary>Konum yokken elle yavaş sürüş: çubuk çoğunlukla yerinde döndürür, ortada yavaş ileri gider.</summary>
    public static class ElleSurus
    {
        /// <summary>İşaret kaybolunca robot önce bu kadar durur, sonra elle sürülebilir.</summary>
        public const float Bekle = 1f;

        public static void Sur(ISurusKaynagi k, float cubuk)
        {
            float c = Mathf.Clamp(cubuk, -1f, 1f);
            float v = Mathf.Abs(c) > 0.5f || k.OnKapali ? 0f : 0.12f, d = c * 0.30f;
            k.ElleTeker(v + d * 0.5f, v - d * 0.5f);
        }
    }

    /// <summary>Görüntü takılınca son komutla dönmeye devam etmez: dönüş 0,2 sn'den sonra söner, 0,5 sn'de robot durur, görüntü gelince sürer.</summary>
    public static class KorSurus
    {
        public static void Uygula(float yas, ref float sol, ref float sag)
        {
            if (yas <= 0.2f) return;
            float v = (sol + sag) * 0.5f * Mathf.Clamp01((0.5f - yas) / 0.15f), f = (sol - sag) * 0.5f * Mathf.Clamp01((0.35f - yas) / 0.15f);
            sol = v + f; sag = v - f;
        }
    }
}
