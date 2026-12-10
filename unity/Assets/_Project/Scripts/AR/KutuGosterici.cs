using System.Collections.Generic;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Geliştirici görünümü: bir AR nesnesinin o anki sınır kutusunu (nesnenin kendi yönünde, animasyonla birlikte
    /// güncellenir) yarı saydam çizer, yere değdiği kök noktasına bir artı koyar. Böylece nesnenin zemine oturup
    /// oturmadığı ve dünyada sabit durup durmadığı gözle görülür. Kutu nesnenin dışında ayrı bir nesnedir:
    /// nesne eşya arkasında eriyince kutu görünür kalır (örtmenin doğru çalıştığı da böyle görülür).
    /// </summary>
    public sealed class KutuGosterici : MonoBehaviour
    {
        public static bool Acik;
        static readonly List<KutuGosterici> Hepsi = new List<KutuGosterici>();

        Transform _hedef;
        Renderer[] _govde;
        DerinlikliARObjesi _obje;
        Transform _kutu, _dolgu, _arti;
        readonly Transform[] _kenar = new Transform[12];
        const float Kalin = 0.004f;

        public static KutuGosterici Kur(Transform hedef, Color renk, Shader sh)
        {
            var go = new GameObject("Kutu_" + hedef.name);
            var k = go.AddComponent<KutuGosterici>();
            k._hedef = hedef;
            k._obje = hedef.GetComponent<DerinlikliARObjesi>();
            var kenarM = new Material(sh) { name = "kutu_kenar" };
            kenarM.SetColor("_Renk", new Color(renk.r, renk.g, renk.b, 0.9f));
            kenarM.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            var dolguM = new Material(sh) { name = "kutu_dolgu" };
            dolguM.SetColor("_Renk", new Color(renk.r, renk.g, renk.b, 0.10f));
            dolguM.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            dolguM.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front); // yalnız arka duvarlar: nesnenin arkasında kalır, üstünü boyamaz
            k._kutu = new GameObject("kutu").transform;
            k._kutu.SetParent(go.transform, false);
            k._dolgu = Kup(k._kutu, dolguM);
            for (int i = 0; i < 12; i++) k._kenar[i] = Kup(k._kutu, kenarM);
            k._arti = new GameObject("arti").transform;
            k._arti.SetParent(go.transform, false);
            var a1 = Kup(k._arti, kenarM); a1.localScale = new Vector3(0.10f, 0.003f, 0.008f);
            var a2 = Kup(k._arti, kenarM); a2.localScale = new Vector3(0.008f, 0.003f, 0.10f);
            Hepsi.Add(k);
            return k;
        }

        static Transform Kup(Transform ebeveyn, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(ebeveyn, false);
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        void OnDestroy() => Hepsi.Remove(this);

        void LateUpdate()
        {
            if (_obje == null && _hedef != null) _obje = _hedef.GetComponent<DerinlikliARObjesi>();
            bool goster = Acik && _hedef != null && (_obje == null || _obje.SenaryoAlfa > 0.01f);
            if (_kutu.gameObject.activeSelf != goster)
            {
                _kutu.gameObject.SetActive(goster);
                _arti.gameObject.SetActive(goster);
            }
            if (!goster) return;
            if (_govde == null || _govde.Length == 0)
            {
                var l = new List<Renderer>();
                foreach (var r in _hedef.GetComponentsInChildren<Renderer>(true))
                    if (r.name != "TemasGolgesi") l.Add(r);
                _govde = l.ToArray();
            }

            // Sınırlar nesnenin kendi çerçevesinde (yaw ile döner): dünya kutusu dönünce şişer, bu şişmez
            Vector3 mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue;
            foreach (var r in _govde)
            {
                Bounds b;
                Transform t;
                if (r is SkinnedMeshRenderer smr)
                {
                    b = smr.localBounds;
                    t = smr.rootBone != null ? smr.rootBone : smr.transform;
                }
                else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    b = mf.sharedMesh.bounds;
                    t = r.transform;
                }
                else continue;
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = _hedef.InverseTransformPoint(t.TransformPoint(c));
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
            }
            if (mn.x > mx.x) return;
            transform.SetPositionAndRotation(_hedef.position, Quaternion.Euler(0f, _hedef.eulerAngles.y, 0f));
            _arti.localPosition = new Vector3(0f, 0.0015f, 0f);
            Vector3 boy = mx - mn, mer = (mn + mx) * 0.5f;
            _dolgu.localPosition = mer;
            _dolgu.localScale = boy;
            // 12 kenar: 4 x yönünde, 4 y yönünde, 4 z yönünde
            int k = 0;
            for (int a = 0; a < 3; a++)
                for (int s1 = -1; s1 <= 1; s1 += 2)
                    for (int s2 = -1; s2 <= 1; s2 += 2)
                    {
                        var e = _kenar[k++];
                        Vector3 p = mer, sc = Vector3.one * Kalin;
                        if (a == 0) { p.y += s1 * boy.y * 0.5f; p.z += s2 * boy.z * 0.5f; sc.x = boy.x + Kalin; }
                        if (a == 1) { p.x += s1 * boy.x * 0.5f; p.z += s2 * boy.z * 0.5f; sc.y = boy.y + Kalin; }
                        if (a == 2) { p.x += s1 * boy.x * 0.5f; p.y += s2 * boy.y * 0.5f; sc.z = boy.z + Kalin; }
                        e.localPosition = p;
                        e.localScale = sc;
                    }
        }
    }
}
