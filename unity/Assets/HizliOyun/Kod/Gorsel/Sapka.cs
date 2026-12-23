using UnityEngine;

namespace HizliOyun
{
    /// <summary>Sürücünün şapkası: koni, parti, pervane, taç. Kodla kurulur, yaratığın kafasına bağlanır.</summary>
    public sealed class Sapka : MonoBehaviour
    {
        Transform _don;

        public static void Tak(Varliklar v, YaratikModeli y, string ad, float boy)
        {
            if (string.IsNullOrEmpty(ad)) return;
            Transform kafa = null;
            foreach (var t in y.GetComponentsInChildren<Transform>())
                if (t.name.ToLowerInvariant().Contains("head") && !t.name.ToLowerInvariant().Contains("end")) { kafa = t; break; }
            var s = Kur(v, ad, y.transform, boy * 0.42f);
            var yer = kafa != null ? y.transform.InverseTransformPoint(kafa.position) : Vector3.zero;
            s.transform.localPosition = new Vector3(yer.x, boy * 0.94f, yer.z);
            if (kafa != null) s.transform.SetParent(kafa, true);
        }

        /// <param name="en">tabanının genişliği</param>
        public static Sapka Kur(Varliklar v, string ad, Transform ust, float en)
        {
            var s = new GameObject("Sapka " + ad).AddComponent<Sapka>();
            s.transform.SetParent(ust, false);
            s.transform.localScale = Vector3.one * en;
            var k = s.transform;
            void D(Color c, params float[] p)
            {
                var n = new Vector2[p.Length / 2];
                for (int i = 0; i < n.Length; i++) n[i] = new Vector2(p[2 * i], p[2 * i + 1]);
                Bicim.Nesne("P", k, Bicim.Dondur(n, 20), Bicim.Toon(v, c));
            }
            switch (ad)
            {
                case "koni":
                    D(Ayarlar.Renk(0xFF6A1F), 0.56f, 0f, 0.56f, 0.08f, 0.40f, 0.08f, 0.08f, 1.05f, 0f, 1.05f);
                    D(Color.white, 0.29f, 0.40f, 0.305f, 0.40f, 0.215f, 0.68f, 0.20f, 0.68f);
                    break;
                case "parti":
                    D(Ayarlar.Nitro, 0.42f, 0f, 0.30f, 0.33f);
                    D(Ayarlar.Altin, 0.30f, 0.33f, 0.18f, 0.66f);
                    D(Ayarlar.KenarTasi, 0.18f, 0.66f, 0.03f, 1.05f);
                    PistAgi.Parca(k, PrimitiveType.Sphere, v, Color.white, null, new Vector3(0f, 1.1f, 0f), Vector3.one * 0.24f);
                    break;
                case "pervane":
                    D(Ayarlar.AnaDugme, 0.46f, 0f, 0.44f, 0.16f, 0.34f, 0.32f, 0.18f, 0.42f, 0f, 0.46f);
                    PistAgi.Parca(k, PrimitiveType.Cylinder, v, Color.white, null, new Vector3(0f, 0.54f, 0f), new Vector3(0.06f, 0.1f, 0.06f));
                    s._don = new GameObject("Pervane").transform;
                    s._don.SetParent(k, false); s._don.localPosition = new Vector3(0f, 0.66f, 0f);
                    PistAgi.Parca(s._don, PrimitiveType.Cube, v, Ayarlar.Altin, null, Vector3.zero, new Vector3(1.0f, 0.04f, 0.16f));
                    break;
                case "tac":
                    D(Ayarlar.Altin, 0.36f, 0f, 0.44f, 0f, 0.46f, 0.34f, 0.38f, 0.34f, 0.36f, 0f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        var q = new Vector3(Mathf.Sin(a) * 0.42f, 0.44f, Mathf.Cos(a) * 0.42f);
                        PistAgi.Parca(k, PrimitiveType.Cube, v, Ayarlar.Altin, null, q, new Vector3(0.16f, 0.26f, 0.08f)).transform.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
                        PistAgi.Parca(k, PrimitiveType.Sphere, v, i % 2 == 0 ? Ayarlar.AnaDugme : Ayarlar.Nitro, null, q + Vector3.up * 0.17f, Vector3.one * 0.13f);
                    }
                    break;
            }
            return s;
        }

        void Update() { if (_don != null) _don.Rotate(0f, 420f * Time.deltaTime, 0f); }
    }
}
