using UnityEngine;

namespace HizliOyun
{
    /// <summary>Yaratığın, halkasının ve atılan topun görüntüsü.</summary>
    public sealed class AvGorsel : MonoBehaviour
    {
        public Av Av;
        YaratikModeli _model;
        Transform _golge, _halka, _hedef, _top;
        Material _halkaMat;
        Vector3 _topBas;
        static Texture2D _halkaDoku;
        static Mesh _dik;

        public Vector3 Merkez { get; private set; }

        public static AvGorsel Kur(Varliklar v, Av a)
        {
            var g = new GameObject("Av " + a.Tur.Model).AddComponent<AvGorsel>();
            g.Av = a;
            g._model = YaratikModeli.Kur(v, a.Tur.Model, g.transform, Ayarlar.YaratikBoyu);
            g._golge = Bicim.Golge(v, g.transform, 0.20f, 0.20f);
            g._hedef = Halka(v, g.transform, new Color(1f, 1f, 1f, 0.55f), out _);
            g._halka = Halka(v, g.transform, Color.white, out g._halkaMat);
            g._top = new GameObject("Top").transform; g._top.SetParent(g.transform, false);
            PistAgi.Parca(g._top, PrimitiveType.Sphere, v, Ayarlar.Altin, null, Vector3.zero, Vector3.one * 0.07f);
            Bicim.Nesne("Kusak", g._top, Bicim.Dondur(new[] { new Vector2(0.0345f, -0.008f), new Vector2(0.0365f, -0.008f), new Vector2(0.0365f, 0.008f), new Vector2(0.0345f, 0.008f) }, 24), Bicim.Toon(v, Ayarlar.KartMavi));
            g._top.gameObject.SetActive(false);
            return g;
        }

        static Transform Halka(Varliklar v, Transform ust, Color renk, out Material m)
        {
            if (_halkaDoku == null)
            {
                const int b = 256;
                _halkaDoku = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < b; y++) for (int x = 0; x < b; x++)
                {
                    float r = new Vector2(x - 127.5f, y - 127.5f).magnitude;
                    _halkaDoku.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(126f - r) * Mathf.Clamp01(r - 112f)));
                }
                _halkaDoku.Apply();
                _dik = new Mesh
                {
                    vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                };
            }
            m = new Material(v.parcacik); m.SetTexture("_BaseMap", _halkaDoku); m.SetColor("_Renk", renk); m.renderQueue = 3020;
            return Bicim.Nesne("Halka", ust, _dik, m).transform;
        }

        public void Guncelle(Pist p, Camera kam, float gorunur, float dt)
        {
            var q = p.Yer(Av.S, Av.D); var k = kam.transform.position;
            bool kosuyor = Av.S != Av.HedefS;
            float y = Av.Y + (Av.Tur.Ucar ? Mathf.Sin(Av.Yas * 3f) * 0.015f : kosuyor ? Mathf.Abs(Mathf.Sin(Av.Yas * 14f)) * 0.05f : 0f);
            float boy = 1f, u;
            switch (Av.Durum)
            {
                case AvDurumu.Cikiyor: u = Av.DurumYasi / 0.35f; boy = Mathf.Clamp01(u * 1.6f); y += Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI) * 0.12f; break;
                case AvDurumu.Yakalandi: boy = 1f - Mathf.Clamp01(Av.DurumYasi / 0.18f); break;
                case AvDurumu.Gidiyor: boy = 1f - Mathf.Clamp01(Av.DurumYasi / 0.3f); break;
            }
            boy *= gorunur;
            transform.position = new Vector3(q.x, 0f, q.y);
            _model.transform.localPosition = new Vector3(0f, y, 0f);
            _model.transform.localScale = Vector3.one * Mathf.Max(0.001f, boy);
            float yuz = kosuyor ? p.YawS(Av.S) : Mathf.Atan2(k.x - q.x, k.z - q.y) * Mathf.Rad2Deg;
            _model.transform.rotation = Quaternion.Slerp(_model.transform.rotation, Quaternion.Euler(0f, yuz, 0f), 1f - Mathf.Exp(-dt / 0.1f));
            _model.Oynat(Av.Durum == AvDurumu.Topta ? "HitRecieve" : Av.Tur.Ucar ? "Flying" : kosuyor ? "Walk" : Av.Yas % 5f > 3f ? "Dance" : "Idle");
            _golge.localScale = Vector3.one * (0.20f * boy * (1f - Av.Y));

            Merkez = new Vector3(q.x, y + Ayarlar.YaratikBoyu * 0.5f, q.y);
            bool halka = Av.Durum == AvDurumu.Var && gorunur > 0.5f;
            _halka.gameObject.SetActive(halka); _hedef.gameObject.SetActive(halka);
            if (halka)
            {
                var don = Quaternion.LookRotation(Merkez - k);
                _halka.SetPositionAndRotation(Merkez, don); _hedef.SetPositionAndRotation(Merkez, don);
                float h = Av.Halka;
                _halka.localScale = Vector3.one * Mathf.Max(0.02f, Ayarlar.HalkaYaricap * 2f * h);
                _hedef.localScale = Vector3.one * Ayarlar.HalkaYaricap;       // yarısı: bunun içine girince mükemmel
                _halkaMat.SetColor("_Renk", h < 0.5f ? Ayarlar.RakipRengi : h < 0.75f ? Ayarlar.Altin : Color.white);
            }

            bool top = Av.Durum == AvDurumu.Topta || Av.Durum == AvDurumu.Yakalandi;
            if (top && !_top.gameObject.activeSelf) _topBas = k + kam.transform.forward * 0.25f + Vector3.down * 0.12f;
            _top.gameObject.SetActive(top);
            if (!top) return;
            if (Av.Durum == AvDurumu.Topta)
            {
                u = Mathf.Clamp01(Av.DurumYasi / Mathf.Max(0.01f, Av.TopSure));
                _top.position = Vector3.Lerp(_topBas, Merkez, u) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.16f);
                _top.localRotation = Quaternion.Euler(Av.DurumYasi * 700f, 0f, 20f);
                _top.localScale = Vector3.one;
            }
            else
            {
                u = Av.DurumYasi;
                _top.position = new Vector3(q.x, Mathf.Max(0.035f, Merkez.y - u * u * 3f), q.y);
                _top.localRotation = Quaternion.Euler(0f, yuz, Mathf.Sin(Mathf.Clamp01((u - 0.2f) / 0.4f) * Mathf.PI * 4f) * 22f);      // iki kez sallanır
                _top.localScale = Vector3.one * Mathf.Clamp01((0.7f - u) / 0.1f);
            }
        }
    }
}
