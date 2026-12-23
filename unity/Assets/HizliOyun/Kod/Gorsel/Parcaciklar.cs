using UnityEngine;

namespace HizliOyun
{
    /// <summary>Tek ağda 400 parçacığa kadar: duman, kıvılcım, yıldız, konfeti. Hepsi kameraya dönük, düz renkli.</summary>
    public sealed class Parcaciklar : MonoBehaviour
    {
        const int Cok = 400;
        struct Tane { public Vector3 yer, hiz; public Color32 renk; public float boy, omur, yas, cekim, don, donHiz; public int tur; }
        readonly Tane[] _t = new Tane[Cok];
        readonly Vector3[] _v = new Vector3[Cok * 4];
        readonly Color32[] _c = new Color32[Cok * 4];
        readonly Vector2[] _uv = new Vector2[Cok * 4];
        Mesh _m;
        Camera _kam;
        int _son;
        public const int Daire = 0, YildizBicim = 1, KareBicim = 2, KalpBicim = 3;

        public static Parcaciklar Kur(Varliklar v, Camera kam)
        {
            var mat = new Material(v.parcacik);
            mat.SetTexture("_BaseMap", Doku());
            var p = Bicim.Nesne("Parcaciklar", null, new Mesh(), mat).AddComponent<Parcaciklar>();
            p._kam = kam; p._m = p.GetComponent<MeshFilter>().sharedMesh;
            p._m.MarkDynamic();
            var u = new int[Cok * 6];
            for (int i = 0; i < Cok; i++) { int q = i * 4, k = i * 6; u[k] = q; u[k + 1] = q + 2; u[k + 2] = q + 1; u[k + 3] = q + 1; u[k + 4] = q + 2; u[k + 5] = q + 3; }
            p._m.vertices = p._v; p._m.triangles = u;
            p._m.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
            return p;
        }

        /// <param name="sac">hızın rastgele kısmı, m/sn</param>
        public void Sac(int tur, int adet, Vector3 yer, Vector3 hiz, float sac, Color renk, float boy, float omur, float cekim)
        {
            for (int i = 0; i < adet; i++)
            {
                _son = (_son + 1) % Cok;
                _t[_son] = new Tane
                {
                    yer = yer + Random.insideUnitSphere * boy * 0.5f, hiz = hiz + Random.insideUnitSphere * sac, renk = renk, boy = boy * Random.Range(0.6f, 1.25f),
                    omur = omur * Random.Range(0.7f, 1.2f), cekim = cekim, don = Random.Range(0f, 6.28f), donHiz = tur == Daire ? 0f : Random.Range(-7f, 7f), tur = tur,
                };
            }
        }

        public static readonly Color[] Konfeti = { Ayarlar.Renk(0xFF5A36), Ayarlar.Renk(0x29C7FF), Ayarlar.Altin, Ayarlar.RakipRengi, Color.white };
        public void KonfetiSac(Vector3 yer, int adet)
        {
            for (int i = 0; i < adet; i++) Sac(KareBicim, 1, yer, Vector3.up * 1.1f, 0.75f, Konfeti[i % Konfeti.Length], 0.022f, 1.8f, 1.3f);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Vector3 sag = _kam.transform.right, yukari = _kam.transform.up;
            for (int i = 0; i < Cok; i++)
            {
                ref var t = ref _t[i];
                int q = i * 4;
                if (t.omur <= 0f) { _v[q] = _v[q + 1] = _v[q + 2] = _v[q + 3] = Vector3.zero; continue; }
                t.yas += dt;
                if (t.yas >= t.omur) { t.omur = 0f; continue; }
                t.hiz.y -= t.cekim * dt;
                t.hiz *= 1f - Mathf.Min(0.9f, 1.4f * dt);
                t.yer += t.hiz * dt;
                if (t.yer.y < 0.006f) { t.yer.y = 0.006f; t.hiz *= 0.5f; t.hiz.y = Mathf.Abs(t.hiz.y); }
                t.don += t.donHiz * dt;
                float u = t.yas / t.omur, boy = t.boy * (t.tur == Daire ? (0.5f + u) * (u > 0.6f ? (1f - u) / 0.4f : 1f) : 1f - u * u) * 0.5f;
                float c = Mathf.Cos(t.don) * boy, s = Mathf.Sin(t.don) * boy;
                Vector3 a = sag * c + yukari * s, b = yukari * c - sag * s;
                if (t.tur == KareBicim) b *= Mathf.Cos(t.don * 1.7f);
                _v[q] = t.yer - a - b; _v[q + 1] = t.yer + a - b; _v[q + 2] = t.yer - a + b; _v[q + 3] = t.yer + a + b;
                _c[q] = _c[q + 1] = _c[q + 2] = _c[q + 3] = t.renk;
                float x = t.tur / 4f + 0.004f, x2 = (t.tur + 1) / 4f - 0.004f;
                _uv[q] = new Vector2(x, 0f); _uv[q + 1] = new Vector2(x2, 0f); _uv[q + 2] = new Vector2(x, 1f); _uv[q + 3] = new Vector2(x2, 1f);
            }
            _m.vertices = _v; _m.colors32 = _c; _m.uv = _uv;
        }

        public static Texture2D Doku()
        {
            const int b = 64;
            var t = new Texture2D(b * 4, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    var q = new Vector2(x - 31.5f, y - 31.5f);
                    float o = Mathf.Repeat(Mathf.Atan2(q.x, q.y) / (Mathf.PI * 2f) * 5f, 1f), yildiz = Mathf.Lerp(30f, 13f, 1f - Mathf.Abs(o * 2f - 1f));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(29.5f - q.magnitude)));
                    t.SetPixel(x + b, y, new Color(1, 1, 1, Mathf.Clamp01(yildiz - q.magnitude)));
                    float hx = Mathf.Abs(q.x) / 25f, hy = (q.y + 2f) / 25f, kalp = hx * hx + hy * hy - 1f;
                    t.SetPixel(x + 3 * b, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - (kalp * kalp * kalp - hx * hx * hy * hy * hy) * 12f)));
                    t.SetPixel(x + 2 * b, y, new Color(1, 1, 1, Mathf.Clamp01(27.5f - Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)))));
                }
            t.Apply();
            return t;
        }
    }
}
