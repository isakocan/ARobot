using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Robotsuz özgür PC/mobil test için 3B oynanabilir karanlık Stillhouse evi (y = 0 dünya düzlemi):
    /// Salon + geçiş kapılı arka oda, gerçek duvar/mobilya çarpışması, dinamik robot farı ve atmosferik ışıklar.
    /// Tüm oyun mekanikleri (sürüş, 360° bakış, kule kurulumu, yer aletleri, karaltı yaratık, teşhis, yakalama) burada birebir çalışır.
    /// </summary>
    public sealed class SimulasyonEv : MonoBehaviour
    {
        readonly List<Rect> _engeller = new List<Rect>();
        Light _farIsik;
        Light _ortamIsik;
        Transform _kam;

        // Ev içi sınırları (salon + arka oda)
        const float MinX = -2.85f, MaxX = 2.85f, MinZ = -0.65f, MaxZ = 4.75f;
        const float RobotYaricap = 0.24f;

        public static readonly (string ad, float x, float z, float aci, bool kapi)[] EvIsaretleri =
        {
            ("Kapı",            0.00f, -0.58f,   0f, true),
            ("Sinyal Kulesi 1", 2.35f,  1.80f, -135f * Mathf.Deg2Rad, false),
            ("Sinyal Kulesi 2", -2.15f, 4.15f,  45f * Mathf.Deg2Rad, false),
        };

        public void Kur(StillhouseVarliklar v, Camera anaKamera)
        {
            _kam = anaKamera != null ? anaKamera.transform : null;
            var lit = v != null && v.lit != null ? v.lit : Shader.Find("Universal Render Pipeline/Lit");
            Material Mat(Color c, float p = 0.14f, float m = 0f)
            {
                var mat = new Material(lit);
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Smoothness", p);
                mat.SetFloat("_Metallic", m);
                return mat;
            }

            var zemin = Mat(new Color(0.16f, 0.13f, 0.10f), 0.22f);
            var hali = Mat(new Color(0.24f, 0.14f, 0.12f), 0.05f);
            var duvar = Mat(new Color(0.18f, 0.21f, 0.19f), 0.08f);
            var tavan = Mat(new Color(0.12f, 0.13f, 0.13f), 0.05f);
            var ahsap = Mat(new Color(0.22f, 0.15f, 0.10f), 0.28f);
            var koltuk = Mat(new Color(0.18f, 0.16f, 0.18f), 0.10f);
            var supurgelik = Mat(new Color(0.10f, 0.08f, 0.07f), 0.22f);
            var pirinc = Mat(new Color(0.65f, 0.50f, 0.26f), 0.55f, 0.65f);

            // Zemin ve tavan (6.2m x 6.0m)
            Kutu("Zemin", new Vector3(0f, -0.05f, 2.05f), new Vector3(6.2f, 0.1f, 6.0f), zemin);
            Kutu("Tavan", new Vector3(0f, 2.65f, 2.05f), new Vector3(6.2f, 0.1f, 6.0f), tavan);

            // Dış duvarlar
            Kutu("DuvarGuney", new Vector3(0f, 1.3f, -0.95f), new Vector3(6.2f, 2.7f, 0.12f), duvar);
            Kutu("DuvarKuzey", new Vector3(0f, 1.3f, 5.05f), new Vector3(6.2f, 2.7f, 0.12f), duvar);
            Kutu("DuvarBati",  new Vector3(-3.10f, 1.3f, 2.05f), new Vector3(0.12f, 2.7f, 6.0f), duvar);
            Kutu("DuvarDogu",  new Vector3(3.10f, 1.3f, 2.05f), new Vector3(0.12f, 2.7f, 6.0f), duvar);

            // Süpürgelikler (derinlik ve mekân algısını çok güçlendirir)
            Kutu("SupGuney", new Vector3(0f, 0.06f, -0.88f), new Vector3(6.0f, 0.12f, 0.04f), supurgelik);
            Kutu("SupKuzey", new Vector3(0f, 0.06f, 4.98f), new Vector3(6.0f, 0.12f, 0.04f), supurgelik);
            Kutu("SupBati",  new Vector3(-3.03f, 0.06f, 2.05f), new Vector3(0.04f, 0.12f, 5.8f), supurgelik);
            Kutu("SupDogu",  new Vector3(3.03f, 0.06f, 2.05f), new Vector3(0.04f, 0.12f, 5.8f), supurgelik);

            // Ara bölme duvarı (z = 2.65, ortada 1.50m genişliğinde açık geçiş kapısı!)
            DuvarEngel("BolmeSol", new Vector3(-1.92f, 1.3f, 2.65f), new Vector3(2.34f, 2.7f, 0.14f), duvar);
            DuvarEngel("BolmeSag", new Vector3(1.92f, 1.3f, 2.65f), new Vector3(2.34f, 2.7f, 0.14f), duvar);
            Kutu("KapiUstu", new Vector3(0f, 2.25f, 2.65f), new Vector3(1.52f, 0.80f, 0.16f), duvar);
            Kutu("PervazSol", new Vector3(-0.76f, 0.95f, 2.65f), new Vector3(0.06f, 1.90f, 0.18f), supurgelik);
            Kutu("PervazSag", new Vector3(0.76f, 0.95f, 2.65f), new Vector3(0.06f, 1.90f, 0.18f), supurgelik);

            // Salon dekorları: halı, koltuk, sehpa, dolap, lambader
            Kutu("SalonHali", new Vector3(0f, 0.004f, 1.10f), new Vector3(2.2f, 0.008f, 1.5f), hali);
            Mobilya("Koltuk", new Vector3(-2.35f, 0.34f, 1.10f), new Vector3(0.85f, 0.68f, 1.85f), koltuk);
            Mobilya("Sehpa",  new Vector3(-1.15f, 0.19f, 1.10f), new Vector3(0.55f, 0.38f, 0.92f), ahsap);
            Mobilya("Dolap",  new Vector3(2.55f, 0.52f, 0.35f), new Vector3(0.58f, 1.04f, 1.15f), ahsap);

            // Arka oda dekorları: çalışma masası + kitaplık + halı
            Kutu("ArkaHali", new Vector3(0.2f, 0.004f, 3.85f), new Vector3(2.0f, 0.008f, 1.4f), Mat(new Color(0.15f, 0.19f, 0.18f), 0.06f));
            Mobilya("ArkaMasa", new Vector3(2.15f, 0.38f, 4.15f), new Vector3(1.10f, 0.76f, 0.65f), ahsap);
            Mobilya("Kitaplik", new Vector3(-2.65f, 0.78f, 3.30f), new Vector3(0.45f, 1.56f, 1.05f), ahsap);
            Kutu("LambaDirek", new Vector3(2.45f, 0.72f, 4.55f), new Vector3(0.04f, 1.44f, 0.04f), pirinc);

            // Loş ev ışıkları (karanlık ama yön algısını kaybetmeden oynanabilir)
            Isik("SalonLoş", new Vector3(0f, 2.35f, 1.1f), new Color(0.58f, 0.65f, 0.72f), 1.35f, 7.5f);
            Isik("ArkaOdaLoş", new Vector3(0f, 2.35f, 3.9f), new Color(0.65f, 0.56f, 0.45f), 1.10f, 7.0f);

            // Robotun gerçek canlı SpotLight farı (FAR tuşuyla açılıp kapanır!)
            var farGo = new GameObject("SimulasyonFar");
            farGo.transform.SetParent(transform, false);
            _farIsik = farGo.AddComponent<Light>();
            _farIsik.type = LightType.Spot;
            _farIsik.color = new Color(1f, 0.90f, 0.72f);
            _farIsik.intensity = 5.5f;
            _farIsik.range = 9.5f;
            _farIsik.spotAngle = 68f;
            _farIsik.innerSpotAngle = 36f;
            _farIsik.shadows = LightShadows.None;

            _ortamIsik = Isik("KapiLoş", new Vector3(0f, 1.1f, -0.25f), new Color(0.42f, 0.64f, 0.85f), 0.85f, 3.2f);
            gameObject.SetActive(false);
        }

        public void FarGuncelle(bool acik, bool gucluFar)
        {
            if (_farIsik == null || _kam == null) return;
            _farIsik.enabled = acik;
            _farIsik.intensity = gucluFar ? 8.2f : 5.4f;
            _farIsik.range = gucluFar ? 13f : 9.0f;
            _farIsik.transform.SetPositionAndRotation(_kam.position + _kam.forward * 0.06f, _kam.rotation);
        }

        /// <summary>Duvar ve mobilya sınırlarına göre kayarak çarpışma çözümü.</summary>
        public Vector2 CarpismaCoz(Vector2 eski, Vector2 hedef)
        {
            var p = new Vector2(Mathf.Clamp(hedef.x, MinX, MaxX), Mathf.Clamp(hedef.y, MinZ, MaxZ));
            if (!EngeldeMi(p)) return p;
            var px = new Vector2(p.x, eski.y);
            if (!EngeldeMi(px)) return px;
            var pz = new Vector2(eski.x, p.y);
            if (!EngeldeMi(pz)) return pz;
            return eski;
        }

        public bool AcikZeminMi(Vector2 p)
        {
            if (p.x < MinX + 0.1f || p.x > MaxX - 0.1f || p.y < MinZ + 0.1f || p.y > MaxZ - 0.1f) return false;
            return !EngeldeMi(p);
        }

        bool EngeldeMi(Vector2 p)
        {
            for (int i = 0; i < _engeller.Count; i++)
                if (_engeller[i].Contains(p)) return true;
            return false;
        }

        void DuvarEngel(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            Kutu(ad, pos, olcek, m);
            _engeller.Add(new Rect(pos.x - olcek.x * 0.5f - RobotYaricap, pos.z - olcek.z * 0.5f - RobotYaricap,
                olcek.x + RobotYaricap * 2f, olcek.z + RobotYaricap * 2f));
        }

        void Mobilya(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            Kutu(ad, pos, olcek, m);
            _engeller.Add(new Rect(pos.x - olcek.x * 0.5f - RobotYaricap, pos.z - olcek.z * 0.5f - RobotYaricap,
                olcek.x + RobotYaricap * 2f, olcek.z + RobotYaricap * 2f));
        }

        void Kutu(string ad, Vector3 pos, Vector3 olcek, Material m)
        {
            var g = Ilkel.Yap(PrimitiveType.Cube, ad, transform);
            g.transform.localPosition = pos;
            g.transform.localScale = olcek;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        Light Isik(string ad, Vector3 pos, Color renk, float guc, float menzil)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = renk;
            l.intensity = guc;
            l.range = menzil;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
