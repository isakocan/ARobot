using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Farın hüzmesi robotun önüne sabittir: oyuncu etrafa bakınca hüzme ekranda kayar, arkaya bakınca hiç görünmez.
    /// ARakiOrtam.hlsl her pikselin ışınını buradan gelen eksenlerle robotun düz ileri bakışına çevirir.
    /// </summary>
    public static class FarYonu
    {
        static readonly int PropX = Shader.PropertyToID("_ARakiFarX"), PropY = Shader.PropertyToID("_ARakiFarY"), PropZ = Shader.PropertyToID("_ARakiFarZ");

        public static void Gonder(Camera kam, float egim, float bakisYaw, float bakisPitch)
        {
            if (kam == null) return;
            float dikey = Mathf.Tan(kam.fieldOfView * 0.5f * Mathf.Deg2Rad), yatay = dikey * kam.aspect;
            var don = Quaternion.Inverse(Quaternion.Euler(egim, 0f, 0f)) * Quaternion.Euler(egim + bakisPitch, bakisYaw, 0f);
            Vector3 x = don * Vector3.right, y = don * Vector3.up, z = don * Vector3.forward;
            Shader.SetGlobalVector(PropX, new Vector4(x.x, x.y, x.z, yatay));
            Shader.SetGlobalVector(PropY, new Vector4(y.x, y.y, y.z, dikey));
            Shader.SetGlobalVector(PropZ, new Vector4(z.x, z.y, z.z, 0f));
        }
    }
}
