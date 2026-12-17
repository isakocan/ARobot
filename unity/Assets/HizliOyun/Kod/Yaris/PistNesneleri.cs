using UnityEngine;

namespace HizliOyun
{
    /// <summary>Altın, engel ve hız şeridinin görüntüsü. Kuralı YarisOyunu bilir.</summary>
    public sealed class PistNesneleri : MonoBehaviour
    {
        YarisOyunu _y;
        Transform[] _altin, _golge, _engel;
        float[] _boy;
        Transform[] _serit;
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
            int n = y.Altinlar.Length;
            p._altin = new Transform[n]; p._golge = new Transform[n]; p._boy = new float[n];
            for (int i = 0; i < n; i++)
            {
                p._altin[i] = Bicim.Nesne("Altin", p.transform, altin, sari).transform;
                p._altin[i].position = Yer(y.Pist, y.Altinlar[i], Ayarlar.AltinYukseklik);
                p._golge[i] = Bicim.Golge(v, p.transform, 0.06f, 0.06f);
                p._golge[i].position = Yer(y.Pist, y.Altinlar[i], 0.004f);
            }
            p._engel = new Transform[y.Engeller.Length];
            for (int i = 0; i < p._engel.Length; i++) p._engel[i] = i % 2 == 0 ? Koni(v, p.transform, y, i) : Yag(v, p.transform, y, i);
            var ok = SeritDokusu();
            p._serit = new Transform[y.Seritler.Length];
            int no = 0;
            foreach (var s in y.Seritler)
            {
                var t = Yerde(v, p.transform, ok, "HizSeridi", 1).transform;
                t.SetPositionAndRotation(Yer(y.Pist, s, 0.004f), Quaternion.Euler(0f, y.Pist.YawS(s.s), 0f));
                t.localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy);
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

        static Transform Koni(Varliklar v, Transform ust, YarisOyunu y, int i)
        {
            const float h = Ayarlar.KoniBoy;
            var kok = new GameObject("Koni").transform;
            kok.SetParent(ust, false);
            kok.position = Yer(y.Pist, y.Engeller[i], 0f);
            Vector2 C(float u, float fazla) => new Vector2(Mathf.Lerp(0.029f, 0.007f, u) + fazla, Mathf.Lerp(0.008f, h, u));
            Bicim.Nesne("Govde", kok, Bicim.Dondur(new[] { new Vector2(0.041f, 0f), new Vector2(0.041f, 0.008f), new Vector2(0.029f, 0.008f), C(1f, 0f), new Vector2(0f, h) }, 20), Bicim.Toon(v, Ayarlar.Renk(0xFF6A1F)));
            Bicim.Nesne("Serit", kok, Bicim.Dondur(new[] { C(0.36f, 0f), C(0.36f, 0.0012f), C(0.64f, 0.0012f), C(0.64f, 0f) }, 20), Bicim.Toon(v, Color.white));
            Bicim.Golge(v, kok, 0.12f, 0.12f);
            return kok;
        }

        static Transform Yag(Varliklar v, Transform ust, YarisOyunu y, int i)
        {
            const int b = 128;
            var d = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int py = 0; py < b; py++)
                for (int px = 0; px < b; px++)
                {
                    var q = new Vector2(px - 63.5f, py - 63.5f);
                    float o = Mathf.Atan2(q.y, q.x), r = 50f + 7f * Mathf.Sin(o * 3f + 1f) + 4f * Mathf.Sin(o * 5f);
                    // gökkuşağı parıltılı kenar ve iki eğik çizgi: yağ olduğu ilk bakışta belli olsun
                    float kenar = Mathf.Clamp01(1f - Mathf.Abs(r - q.magnitude - 9f) / 4f), u = (q.x + q.y) * 0.7f, w = (q.x - q.y) * 0.7f;
                    float cizgi = Mathf.Clamp01(3.5f - Mathf.Abs(u - 10f)) * Mathf.Clamp01(17f - Mathf.Abs(w + 4f)) + Mathf.Clamp01(2.5f - Mathf.Abs(u)) * Mathf.Clamp01(9f - Mathf.Abs(w + 8f));
                    Color c = Color.Lerp(Color.Lerp(Ayarlar.Renk(0x14101F), Color.HSVToRGB(Mathf.Repeat(o / 6.2832f, 1f), 0.55f, 0.9f), kenar * 0.8f), Color.white, cizgi * 0.85f);
                    c.a = Mathf.Clamp01(r - q.magnitude);
                    d.SetPixel(px, py, c);
                }
            d.Apply();
            var t = Yerde(v, ust, d, "Yag", 2).transform;
            t.position = Yer(y.Pist, y.Engeller[i], 0.005f);
            t.localScale = new Vector3(0.17f, 1f, 0.17f);
            return t;
        }

        /// <summary>Mavi zeminde ileri bakan beyaz oklar.</summary>
        static Texture2D SeritDokusu()
        {
            const int en = 96, boy = 192;
            var t = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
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

        public void Guncelle(Vector3 kamera, float dt)
        {
            float don = Time.time * 150f;
            for (int i = 0; i < _altin.Length; i++)
            {
                float s = _y.Altinlar[i].s, gor = Var(s);
                bool goster = _y.AltinVar(i) && gor > 0.3f;
                // toplanınca hemen küçülür, yeniden doğarken büyür
                _boy[i] = Mathf.MoveTowards(_boy[i], goster ? Uzak(_altin[i].position, kamera) : 0f, dt * (goster ? 4f : 12f));
                _altin[i].gameObject.SetActive(_boy[i] > 0.01f);
                _golge[i].gameObject.SetActive(_boy[i] > 0.4f);
                _altin[i].localScale = Vector3.one * _boy[i];
                if (Acilis < _y.Pist.Boy + 3f) _altin[i].position = Yer(_y.Pist, _y.Altinlar[i], Ayarlar.AltinYukseklik + 0.35f * (1f - Mathf.Clamp01((Acilis - s) / 1.2f)));
                _altin[i].rotation = Quaternion.Euler(0f, don + i * 24f, 0f) * Quaternion.Euler(90f, 0f, 0f);
            }
            for (int i = 0; i < _engel.Length; i++)
            {
                float g = Var(_y.Engeller[i].s);
                _engel[i].localScale = (i % 2 == 0 ? Vector3.one * Uzak(_engel[i].position, kamera) : new Vector3(0.17f, 1f, 0.17f)) * Mathf.Max(0.001f, g);
            }
            for (int i = 0; i < _serit.Length; i++) _serit[i].localScale = new Vector3(Ayarlar.SeritEn, 1f, Ayarlar.SeritBoy) * Mathf.Max(0.001f, Var(_y.Seritler[i].s));
        }

        float Var(float s) => s > Acilis ? 0f : Mathf.Clamp01((Acilis - s) / 0.4f) * (Gorunur != null ? Gorunur(s) : 1f);

        /// <summary>Yol solduğu uzaklıkta nesne de küçülüp kaybolur.</summary>
        public static float Uzak(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Mathf.Clamp01((Ayarlar.SolmaSon - 0.2f - Vector3.Distance(a, b)) / 0.6f);
        }
    }
}
