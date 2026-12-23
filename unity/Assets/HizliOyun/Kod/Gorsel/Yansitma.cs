using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Son video karesinin kaplandığı gerçek ölçülü kutu: zemin, 2,5 m uzakta yuvarlak duvar, tavan. Merkezi kameradır.
    /// Kamera bunun içinde birkaç santim yürüyünce zemin doğru akar, böylece saniyede 15 gelen görüntü 60 kare gibi görünür.</summary>
    public static class Yansitma
    {
        public static Mesh Ag()
        {
            const int n = 64; const float y0 = -ARaki.Stillhouse.CanliOnKamera.KameraYukseklik, y1 = 2.3f, r = 2.5f;
            var v = new List<Vector3> { new Vector3(0, y0, 0), new Vector3(0, y1, 0) }; var u = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n, x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                v.Add(new Vector3(x, y0, z)); v.Add(new Vector3(x, y1, z));
                if (i == n) break;
                int q = 2 + i * 2;
                u.AddRange(new[] { 0, q, q + 2, 1, q + 1, q + 3, q, q + 1, q + 2, q + 2, q + 1, q + 3 });
            }
            var m = new Mesh { name = "EquirectSphere" };      // CanliOnKamera bu adı görünce ağı değiştirmez
            m.SetVertices(v); m.SetTriangles(u, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            return m;
        }
    }
}
