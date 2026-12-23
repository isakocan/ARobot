using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ARaki.EditorTools
{
    /// <summary>
    /// Art/Modeller altındaki GLB'leri (glTFast) denetler: üçgen sayısı, boyut, animasyon klipleri, malzeme gölgelendiricisi.
    /// Ayrıca hepsini tek bir PNG'de yan yana çizer (gözle kontrol için).
    /// Komut satırı: Unity -batchmode -quit -projectPath unity -executeMethod ARaki.EditorTools.ModelDenetimi.Rapor
    /// Resim yolu: ARAKI_SHOT ortam değişkeni (yoksa unity/Logs/model_denetimi.png).
    /// </summary>
    public static class ModelDenetimi
    {
        public const string Kok = "Assets/_Project/Art/Modeller";

        [MenuItem("ARaki/Denetle/3B modeller")]
        public static void Rapor()
        {
            AssetDatabase.Refresh();
            var yollar = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { Kok }))
            {
                string yol = AssetDatabase.GUIDToAssetPath(guid);
                if (yol.EndsWith(".glb")) yollar.Add(yol);
            }
            yollar.Sort();

            var sb = new StringBuilder();
            sb.AppendLine("[ModelDenetimi] " + yollar.Count + " model");
            var modeller = new List<(string ad, GameObject kok)>();
            foreach (var yol in yollar)
            {
                var kok = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
                if (kok == null) { sb.AppendLine("  YUKLENEMEDI " + yol); continue; }
                int ucgen = 0, deri = 0;
                var golgelendiriciler = new HashSet<string>();
                foreach (var mf in kok.GetComponentsInChildren<MeshFilter>(true))
                    if (mf.sharedMesh != null) ucgen += mf.sharedMesh.triangles.Length / 3;
                foreach (var smr in kok.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    deri++;
                    if (smr.sharedMesh != null) ucgen += smr.sharedMesh.triangles.Length / 3;
                }
                foreach (var r in kok.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.shader != null) golgelendiriciler.Add(m.shader.name);
                var klipler = new List<string>();
                foreach (var alt in AssetDatabase.LoadAllAssetsAtPath(yol))
                    if (alt is AnimationClip k && !k.name.StartsWith("__preview"))
                        klipler.Add(k.name + " " + k.length.ToString("0.0") + "sn" + (k.legacy ? " (legacy)" : ""));
                var b = Sinirlar(kok);
                sb.AppendLine($"  {Path.GetFileNameWithoutExtension(yol),-14} üçgen {ucgen,6}  deri {deri}  boyut {b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00}  taban y {b.min.y:0.00}  " +
                              $"anim {klipler.Count}: {string.Join(", ", klipler)}  shader: {string.Join(", ", golgelendiriciler)}");
                modeller.Add((Path.GetFileNameWithoutExtension(yol), kok));
            }
            Debug.Log(sb.ToString());
            Cizim(modeller);
        }

        static Bounds Sinirlar(GameObject kok)
        {
            var rs = kok.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(kok.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Her modeli boyu 1 birime ölçekleyip ızgaraya dizer, tek kamerayla PNG'ye çizer.</summary>
        static void Cizim(List<(string ad, GameObject kok)> modeller)
        {
            if (modeller.Count == 0) return;
            var sahne = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            int sutun = 8;
            int satir = (modeller.Count + sutun - 1) / sutun;
            for (int i = 0; i < modeller.Count; i++)
            {
                var o = (GameObject)PrefabUtility.InstantiatePrefab(modeller[i].kok);
                var b = Sinirlar(o);
                float olcek = 1f / Mathf.Max(b.size.y, b.size.x * 0.8f, b.size.z * 0.8f, 1e-3f);
                o.transform.localScale *= olcek;
                b = Sinirlar(o);
                float x = (i % sutun) * 1.4f, z = -(i / sutun) * 1.6f;
                o.transform.position += new Vector3(x - b.center.x, -b.min.y, z - b.center.z);
                // capraz 3/4 görünüm: kameraya doğru hafif döndür
                o.transform.RotateAround(new Vector3(x, 0, z), Vector3.up, 200f);
            }

            var isik = new GameObject("Isik").AddComponent<Light>();
            isik.type = LightType.Directional;
            isik.intensity = 1.3f;
            isik.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);

            var kam = new GameObject("Kamera").AddComponent<Camera>();
            kam.clearFlags = CameraClearFlags.SolidColor;
            kam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            kam.orthographic = true;
            float genis = sutun * 1.4f, yuksek = satir * 1.6f;
            kam.orthographicSize = Mathf.Max(yuksek * 0.62f, genis * 0.62f * 0.5f);
            kam.transform.position = new Vector3((sutun - 1) * 0.7f, 6f, -(satir - 1) * 0.8f - 6f);
            kam.transform.LookAt(new Vector3((sutun - 1) * 0.7f, 0.5f, -(satir - 1) * 0.8f));
            kam.nearClipPlane = 0.1f;
            kam.farClipPlane = 50f;

            int w = 2000, h = Mathf.RoundToInt(w * 0.5f);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            kam.targetTexture = rt;
            kam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string cikti = System.Environment.GetEnvironmentVariable("ARAKI_SHOT");
            if (string.IsNullOrEmpty(cikti)) cikti = Path.GetFullPath("Logs/model_denetimi.png");
            File.WriteAllBytes(cikti, tex.EncodeToPNG());
            Debug.Log("[ModelDenetimi] resim: " + cikti + "  sıra: " + string.Join(", ", modeller.ConvertAll(m => m.ad)));
        }
    }
}
