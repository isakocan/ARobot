using UnityEngine;

namespace HizliOyun
{
    /// <summary>Altın, hız şeridi ve engeller.</summary>
    public sealed partial class PistNesneleri : MonoBehaviour
    {
        YarisOyunu _y;
        Transform[] _altin, _golge, _serit;
        Material[] _seritMat;
        Material _altinMat;
        float[] _boy;
        /// <summary>Pist yerden kalkarken nereye kadar nesne var (m). Altınlar sırayla düşer.</summary>
        public float Acilis = 999f;
        /// <summary>Pist kesitinin görünürlüğü, 0..1. Boşsa hep 1.</summary>
        public System.Func<float, float> Gorunur;

        public static PistNesneleri Kur(YarisOyunu y, Varliklar v)
        {
            var p = new GameObject("PistNesneleri").AddComponent<PistNesneleri>();
            p._y = y;
            const float r = Ayarlar.AltinYaricap, h = r * 0.22f;
            var altin = Bicim.Dondur(new[] { new Vector2(0, -h * 0.6f), new Vector2(r * 0.72f, -h * 0.6f), new Vector2(r * 0.8f, -h), new Vector2(r * 0.94f, -h), new Vector2(r, -h * 0.4f),
                new Vector2(r, h * 0.4f), new Vector2(r * 0.94f, h), new Vector2(r * 0.8f, h), new Vector2(r * 0.72f, h * 0.6f), new Vector2(0, h * 0.6f) }, 24);
            var sari = Bicim.Toon(v, Ayarlar.Altin);
            sari.SetFloat("_KonturKalinlik", 0.0010f);      // kenardan bakınca siyah yırtılma olmasın
            sari.SetFloat("_Parlama", 0.08f);
            p._altinMat = sari;
            var icDisk = Bicim.Dondur(new[] { new Vector2(0, -h * 0.68f), new Vector2(r * 0.46f, -h * 0.68f), new Vector2(r * 0.46f, h * 0.68f), new Vector2(0, h * 0.68f) }, 12);
            var acikSari = Bicim.Toon(v, Ayarlar.Renk(0xFFF099));
            acikSari.SetFloat("_KonturKalinlik", 0f);
            p._altinAg = altin; p._altinIcAg = icDisk; p._altinIcMat = acikSari;
            int n = y.Altinlar.Length;
            p._altin = new Transform[n]; p._golge = new Transform[n]; p._boy = new float[n];
            for (int i = 0; i < n; i++)
            {
                var go = Bicim.Nesne("Altin", p.transform, altin, sari);
                Bicim.Nesne("ParlakIc", go.transform, icDisk, acikSari);
                p._altin[i] = go.transform;
                p._altin[i].position = Yer(y.Pist, y.Altinlar[i], Ayarlar.AltinYukseklik + y.RampaYuksek(y.Altinlar[i].s));
                p._golge[i] = Bicim.Golge(v, p.transform, 0.06f, 0.06f);
                p._golge[i].position = Yer(y.Pist, y.Altinlar[i], 0.004f);
            }
            p.SurprizKur(v);
            var ok = SeritDokusu();
            var rayDoku = RayDokusu();
            var rayAg = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 1f, 0f), new Vector3(0.5f, 1f, 0f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 1, 2, 3 },
            };
            p._serit = new Transform[y.Seritler.Length];
            p._seritMat = new Material[y.Seritler.Length];
            int no = 0;
            foreach (var s in y.Seritler)
            {
                var go = Yerde(v, p.transform, ok, "HizSeridi", 1);
                var t = go.transform;
                t.SetPositionAndRotation(Yer(y.Pist, s, 0.004f), Quaternion.Euler(0f, y.Pist.YawS(s.s), 0f));
                t.localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy);
                // İki yanda yukarı doğru parlayan ince neon enerji rayları
                var rayMat = new Material(v.parcacik) { renderQueue = 3003 };
                rayMat.SetTexture("_BaseMap", rayDoku);
                rayMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.65f));
                foreach (int yan in new[] { -1, 1 })
                {
                    var ray = Bicim.Nesne("SeritRay", t, rayAg, rayMat).transform;
                    ray.localPosition = new Vector3(yan * 0.49f, 0f, 0f);
                    ray.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    ray.localScale = new Vector3(1f, 0.036f, 1f);
                }
                p._seritMat[no] = go.GetComponent<Renderer>().sharedMaterial;
                p._serit[no++] = t;
            }

            return p;
        }

        static Vector3 Yer(Pist p, (float s, float d) n, float y) { var q = p.Yer(n.s, n.d); return new Vector3(q.x, y, q.y); }

        static GameObject Yerde(Varliklar v, Transform ust, Texture2D doku, string ad, int sira)
        {
            var m = new Material(v.pist) { renderQueue = v.pist.renderQueue + sira };
            m.SetTexture("_BaseMap", doku); m.SetFloat("_Serbest", 1f);
            return Bicim.Nesne(ad, ust, Bicim.Kare(), m);
        }

        static Texture2D SeritDokusu()
        {
            const int en = 96, boy = 192;
            var t = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < boy; y++)
                for (int x = 0; x < en; x++)
                {
                    float f = Mathf.Repeat(y + Mathf.Abs(x - 47.5f) * 0.55f - 4f, 48f), ok = Mathf.Clamp01(f - 12f) * Mathf.Clamp01(28f - f);
                    if (Mathf.Abs(x - 47.5f) > 36f) ok = 0f;
                    t.SetPixel(x, y, Color.Lerp(Ayarlar.Nitro, Color.white, ok));
                }
            t.Apply();
            return t;
        }

        public Vector3 AltinYeri(int i) => _altin[i].position;

        static Texture2D RayDokusu()
        {
            var t = new Texture2D(4, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float v = y / 31f;
                float a = Mathf.Pow(1f - v, 1.8f);
                var c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        public void Guncelle(Vector3 kamera, float dt)
        {
            float don = Time.time * 150f;
            if (_altinMat != null)
                _altinMat.SetFloat("_Parlama", 0.08f + 0.16f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f)));
            for (int i = 0; i < _altin.Length; i++)
            {
                float s = _y.Altinlar[i].s, gor = Var(s);
                bool goster = _y.AltinVar(i) && gor > 0.3f;
                _boy[i] = Mathf.MoveTowards(_boy[i], goster ? Uzak(_altin[i].position, kamera) : 0f, dt * (goster ? 4f : 12f));
                _altin[i].gameObject.SetActive(_boy[i] > 0.01f);
                _golge[i].gameObject.SetActive(_boy[i] > 0.4f);
                float pirilti = 1f + 0.05f * Mathf.Sin(Time.time * 6.5f + i * 0.8f);
                _altin[i].localScale = Vector3.one * (_boy[i] * pirilti);
                if (Acilis < _y.Pist.Boy + 3f) _altin[i].position = Yer(_y.Pist, _y.Altinlar[i], Ayarlar.AltinYukseklik + _y.RampaYuksek(s) + 0.35f * (1f - Mathf.Clamp01((Acilis - s) / 1.2f)));
                else _altin[i].position = Cekilen(i, Yer(_y.Pist, _y.Altinlar[i], Ayarlar.AltinYukseklik + _y.RampaYuksek(s) + Mathf.Sin(Time.time * 4.5f + i * 0.55f) * 0.015f));
                _altin[i].rotation = Quaternion.Euler(0f, don + i * 24f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            }
            SurprizGuncelle(kamera, dt);
            for (int i = 0; i < _serit.Length; i++)
            {
                _serit[i].localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy) * Mathf.Max(0.001f, Var(_y.Seritler[i].s));
                if (_seritMat != null && _seritMat[i] != null) _seritMat[i].SetTextureOffset("_BaseMap", new Vector2(0f, -Time.time * 2.2f));
            }

        }

        float Var(float s) => s > Acilis ? 0f : Mathf.Clamp01((Acilis - s) / 0.4f) * _y.ParcaVar(s) * (Gorunur != null ? Gorunur(s) : 1f);

        /// <summary>0'dan büyükse bu uzaklıktan (m) ötesi çizilmez. Şimdilik yalnız çekimde kullanılır.</summary>
        public static float UzakSon;

        /// <summary>Uzaklık nesneyi gizlemez, yalnız çekim modunda sınır konabilir.</summary>
        public static float Uzak(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            if (UzakSon > 0f) return Mathf.Clamp01((UzakSon + 0.15f - Vector3.Distance(a, b)) / 0.25f);
            return 1f;
        }
    }
}
