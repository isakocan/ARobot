using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Menülerdeki canlı araba ve yaratık resimleri. Hepsi oyunun çok altında yan yana durur, tek kamera tek dokuya çizer.</summary>
    public sealed class Portre : MonoBehaviour
    {
        const float Ara = 1.2f, Derin = -100f;
        RenderTexture _rt;
        int _n;
        Varliklar _v;
        Transform[] _yer;
        Texture2D _kalici;
        readonly System.Collections.Generic.List<RawImage> _resimler = new System.Collections.Generic.List<RawImage>();

        public static Portre Kur(Varliklar v, int adet, int piksel = 320)
        {
            var p = new GameObject("Portre").AddComponent<Portre>();
            p._v = v; p._n = adet; p._yer = new Transform[adet];
            p.transform.position = new Vector3(0f, Derin, 0f);
            p._rt = new RenderTexture(piksel * adet, piksel, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var k = new GameObject("PortreKamera").AddComponent<Camera>();
            k.transform.SetParent(p.transform, false);
            k.transform.localPosition = new Vector3((adet - 1) * Ara * 0.5f, 0.5f, -3f);
            k.orthographic = true; k.orthographicSize = Ara * 0.5f; k.aspect = adet;
            k.nearClipPlane = 0.1f; k.farClipPlane = 8f;
            k.clearFlags = CameraClearFlags.SolidColor; k.backgroundColor = Color.clear;
            k.targetTexture = p._rt; k.depth = -20f;
            var u = k.gameObject.AddComponent<UniversalAdditionalCameraData>();
            u.renderPostProcessing = false; u.renderShadows = false;
            return p;
        }

        Transform Bos(int i)
        {
            if (_yer[i] != null) Destroy(_yer[i].gameObject);
            var t = new GameObject("P" + i).transform;
            t.SetParent(transform, false);
            t.localPosition = new Vector3(i * Ara, 0f, 0f);
            return _yer[i] = t;
        }

        static void Kontur(Component g, float kalin) { foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", kalin); }

        public YaratikModeli Yaratik(int i, string ad, string sapka = "", float boy = 0.86f)
        {
            var t = Bos(i);
            var y = YaratikModeli.Kur(_v, ad, t, boy);
            y.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            y.transform.localRotation = Quaternion.Euler(0f, 160f, 0f);
            Sapka.Tak(_v, y, sapka, boy);
            Kontur(t, 0.012f);
            return y;
        }

        /// <summary>Serbest sürüş kartı: çiçek ve ağaç arasında yürüyen yaratık.</summary>
        public YaratikModeli Bahce(int i, string ad)
        {
            var y = Yaratik(i, ad, "", 0.60f); y.transform.localPosition = new Vector3(0.06f, 0.08f, -0.2f); var t = _yer[i];
            var m = new Material(_v.toon); m.SetTexture("_BaseMap", _v.parkDokusu); m.SetFloat("_Doygunluk", 1.08f);
            void Koy(string model, Vector3 yer, float boy, float yaw)
            {
                var g = Instantiate(System.Array.Find(_v.park, x => x.name == model), t); g.transform.localPosition = yer; g.transform.localScale *= boy; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
            }
            Koy("agac1", new Vector3(-0.25f, 0.08f, 0.3f), 2.7f, 0f); Koy("cicek1", new Vector3(0.40f, 0.05f, 0f), 3.6f, 0f); Koy("cicek3", new Vector3(-0.27f, 0.03f, -0.4f), 3.0f, 0f); Koy("mantar", new Vector3(0.30f, 0.03f, -0.4f), 2.6f, 0f);
            Kontur(t, 0.012f);
            return y;
        }

        public void Araba(int i, Takili k, bool surucu = true)
        {
            var t = Bos(i);
            var a = HizliOyun.Araba.Kur(_v, k, surucu);
            a.transform.SetParent(t, false);
            a.transform.localScale = Vector3.one * (surucu && Arac.Yuksek(k.araba) ? 3.5f : 4.4f);      // sürücü tavanda ya da tahtaların üstünde
            a.transform.localPosition = new Vector3(0f, surucu ? 0.16f : 0.24f, 0f);
            a.transform.localRotation = Quaternion.Euler(0f, 145f, 0f) ;
            t.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            a.Saydam(0f); a.GolgeYok(); a.EgzozYok();
            Kontur(t, 0.012f);
        }

        /// <summary>Garajdaki top. Desenin güzel yanı görünsün diye biraz yatık durur.</summary>
        public void Top(int i, string tur, float cap)
        {
            var t = Bos(i); var g = HizliOyun.Top.Gorsel(_v, t, new Vector3(0f, 0.5f, 0f), cap, tur);
            g.localRotation = Quaternion.Euler(-18f, 112f, 0f) * (tur == "bilardo" ? Quaternion.identity : Quaternion.Euler(0f, 0f, 24f));
            Kontur(t, 0.012f);
        }

        /// <summary>Tek başına şapka ya da kodla kurulan başka bir parça.</summary>
        public Transform Parca(int i) => Bos(i);

        /// <summary>Duran resimler: bir kez çizilip kalıcı dokuya alınır, sonra kamera ve modeller kalkar. Telefonu yormaz, uygulama arka plana gidip gelince de silinmez (RenderTexture silinebilir).</summary>
        public void BirKezCiz() => StartCoroutine(Dondur());
        System.Collections.IEnumerator Dondur()
        {
            for (int i = 0; i < 3; i++) yield return null;      // duruş animasyonu otursun
            var k = GetComponentInChildren<Camera>(); k.Render(); k.enabled = false;
            var once = RenderTexture.active; RenderTexture.active = _rt;
            _kalici = new Texture2D(_rt.width, _rt.height, TextureFormat.RGBA32, false);
            _kalici.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0); _kalici.Apply(false);
            RenderTexture.active = once;
            foreach (var r in _resimler) if (r != null) r.texture = _kalici;
            _rt.Release();
            foreach (var t in _yer) if (t != null) Destroy(t.gameObject);
        }

        public RawImage Resim(Transform ust, int i, Vector2 kose, Vector2 yer, float boy)
        {
            var r = HizliOyun.Parca.Bos(ust, "Portre", kose, yer, Vector2.one * boy).gameObject.AddComponent<RawImage>();
            r.texture = _kalici != null ? (Texture)_kalici : _rt; r.raycastTarget = false;
            if (_kalici == null) _resimler.Add(r);
            r.uvRect = new Rect((i + 0.01f) / _n, 0f, 0.98f / _n, 1f);      // komşu resmin kenarı sızmasın
            return r;
        }

        void OnDestroy() { if (_rt != null) _rt.Release(); if (_kalici != null) Destroy(_kalici); }
    }
}
