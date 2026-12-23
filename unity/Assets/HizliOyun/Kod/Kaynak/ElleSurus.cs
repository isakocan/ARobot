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
            float v = Mathf.Abs(c) > 0.5f || k.OnKapali ? 0f : Ayarlar.KesifDarHiz, d = c * 0.30f;
            k.ElleTeker(v + d * 0.5f, v - d * 0.5f);
        }
    }
}
