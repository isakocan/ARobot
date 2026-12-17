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

        public void Araba(int i, Takili k, bool surucu = true)
        {
            var t = Bos(i);
            var a = HizliOyun.Araba.Kur(_v, k, surucu);
            a.transform.SetParent(t, false);
            a.transform.localScale = Vector3.one * (surucu && k.araba == 2 ? 3.6f : 4.4f);      // mor arabada sürücü tavanda oturur
            a.transform.localPosition = new Vector3(0f, surucu ? 0.16f : 0.24f, 0f);
            a.transform.localRotation = Quaternion.Euler(0f, 145f, 0f) ;
            t.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            a.Saydam(0f); a.GolgeYok();
            Kontur(t, 0.012f);
        }

        /// <summary>Tek başına şapka ya da kodla kurulan başka bir parça.</summary>
        public Transform Parca(int i) => Bos(i);

        public RawImage Resim(Transform ust, int i, Vector2 kose, Vector2 yer, float boy)
        {
            var r = HizliOyun.Parca.Bos(ust, "Portre", kose, yer, Vector2.one * boy).gameObject.AddComponent<RawImage>();
            r.texture = _rt; r.raycastTarget = false;
            r.uvRect = new Rect((float)i / _n, 0f, 1f / _n, 1f);
            return r;
        }

        void OnDestroy() { if (_rt != null) _rt.Release(); }
    }
}
