using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotsuz denemenin odası: en az 5 × 4 m, aydınlık ve sade. Oda pistten her yana en az 1 m geniştir, eşyalar duvar dibindedir.</summary>
    public static class SanalOda
    {
        public static Rect Olcu(Vector2 orta, Vector2 pistYarim)
        {
            var y = new Vector2(Mathf.Max(2.5f, pistYarim.x + 1.05f), Mathf.Max(2f, pistYarim.y + 1.05f));
            return new Rect(orta - y, y * 2f);
        }

        /// <summary>Sanal odadaki 4 duvar işaretinin dünyadaki konumları ve odaya bakan normal açıları (radyan).</summary>
        public static System.Collections.Generic.List<IsaretYeri> IsaretYerleri(Vector2 orta, Vector2 pistYarim)
        {
            var ic = Olcu(orta, pistYarim);
            float x = ic.width * 0.5f, z = ic.height * 0.5f;
            return new System.Collections.Generic.List<IsaretYeri>
            {
                new IsaretYeri { id = 0, x = orta.x - 0.8f, y = 0.20f, z = orta.y + z - 0.03f, aci = Mathf.PI, taze = true },
                new IsaretYeri { id = 1, x = orta.x + x - 0.03f, y = 0.20f, z = orta.y - 0.6f, aci = -Mathf.PI * 0.5f, taze = true },
                new IsaretYeri { id = 2, x = orta.x + 0.6f, y = 0.20f, z = orta.y - z + 0.03f, aci = 0f, taze = true },
                new IsaretYeri { id = 3, x = orta.x - x + 0.03f, y = 0.20f, z = orta.y - 0.3f, aci = Mathf.PI * 0.5f, taze = true },
            };
        }

        public static Transform Kur(Varliklar v, Vector2 orta, Vector2 pistYarim)
        {
            var ic = Olcu(orta, pistYarim); float x = ic.width * 0.5f, z = ic.height * 0.5f;
            var k = new GameObject("SanalOda").transform;
            k.position = new Vector3(orta.x, 0f, orta.y);
            Color duvar = Ayarlar.Renk(0xB9BDC4), ahsap = Ayarlar.Renk(0x8C7A68), koltuk = Ayarlar.Renk(0x6F7C86), beyaz = Ayarlar.Renk(0xDAD8D2);
            Kutu(k, v, Color.white, new Vector3(0, -0.05f, 0), new Vector3(2f * x, 0.1f, 2f * z), Hali());
            foreach (int y in new[] { -1, 1 })
            {
                Kutu(k, v, duvar, new Vector3(0, 1.25f, y * (z + 0.05f)), new Vector3(2f * x + 0.2f, 2.5f, 0.1f));
                Kutu(k, v, duvar * 0.94f, new Vector3(y * (x + 0.05f), 1.25f, 0), new Vector3(0.1f, 2.5f, 2f * z));
                Kutu(k, v, beyaz, new Vector3(0, 0.04f, y * (z - 0.01f)), new Vector3(2f * x, 0.08f, 0.02f));
                Kutu(k, v, beyaz, new Vector3(y * (x - 0.01f), 0.04f, 0), new Vector3(0.02f, 0.08f, 2f * z));
            }
            // iki dolap, koltuk, masa
            Kutu(k, v, ahsap, new Vector3(0.3f - x, 0.9f, z - 0.25f), new Vector3(0.6f, 1.8f, 0.45f));
            Kutu(k, v, beyaz * 0.9f, new Vector3(x - 0.25f, 0.45f, 1.2f), new Vector3(0.45f, 0.9f, 0.9f));
            Kutu(k, v, koltuk, new Vector3(0.6f, 0.2f, z - 0.2f), new Vector3(1.5f, 0.4f, 0.4f));
            Kutu(k, v, koltuk * 0.9f, new Vector3(0.6f, 0.45f, z - 0.07f), new Vector3(1.5f, 0.6f, 0.14f));
            Kutu(k, v, ahsap, new Vector3(-1.2f, 0.72f, 0.2f - z), new Vector3(1.1f, 0.04f, 0.4f));
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                Kutu(k, v, ahsap * 0.8f, new Vector3(-1.2f + a * 0.5f, 0.35f, 0.2f - z + b * 0.16f), new Vector3(0.04f, 0.7f, 0.04f));
            // Çıplak siyah-beyaz işaretler artık çizilmez; yerlerini IsaretSahnesi 3B canlı yapılarla kapatır
            return k;
        }

        static void Kutu(Transform k, Varliklar v, Color renk, Vector3 yer, Vector3 olcek, Texture2D doku = null)
        {
            renk.a = 1f;
            var m = PistAgi.Parca(k, PrimitiveType.Cube, v, renk, doku, yer, olcek).GetComponent<Renderer>().sharedMaterial;
            Sade(m);
            if (doku != null) m.SetTextureScale("_BaseMap", new Vector2(10f, 8f));
        }

        static void Sade(Material m)
        {
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);      // oda konturlanmaz, göz AR nesnelerinde kalsın
            m.SetFloat("_Doygunluk", 1f);
            m.SetFloat("_KenarGucu", 0f);
            m.SetFloat("_Sinirsiz", 1f);      // oda gerçek dünyanın yerine geçer, 2 m sınırı yalnız AR nesneleri içindir
        }

        static void Isaret(Transform k, Varliklar v, int id, Vector3 yer, float yon)
        {
            var t = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var r = new System.Random(id + 11);
            for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++)
            {
                bool kenar = x == 0 || y == 0 || x == 7 || y == 7, ic = x > 1 && y > 1 && x < 6 && y < 6;
                t.SetPixel(x, y, kenar || (ic && r.Next(2) == 0) ? Color.white : Color.black);
            }
            t.Apply();
            var g = PistAgi.Parca(k, PrimitiveType.Quad, v, Color.white, t, yer, Vector3.one * 0.24f);
            g.transform.localRotation = Quaternion.Euler(0f, yon, 0f);
            Sade(g.GetComponent<Renderer>().sharedMaterial);
        }

        static Texture2D Hali()
        {
            var t = new Texture2D(128, 128, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var r = new System.Random(3);
            for (int x = 0; x < 128; x++) for (int y = 0; y < 128; y++)
            {
                float g = 0.40f + (float)r.NextDouble() * 0.10f;
                t.SetPixel(x, y, new Color(g, g * 0.99f, g * 0.97f));
            }
            t.Apply();
            return t;
        }
    }
}
