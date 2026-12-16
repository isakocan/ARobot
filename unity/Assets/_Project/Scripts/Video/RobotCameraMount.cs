using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace ARaki.Video
{
    /// <summary>
    /// 360° kameranın robota takılış açısını (yön / eğim / yatma) DualFisheye malzemesine verir.
    /// Açılar sürüş sayfasının ayarlar panelinde ayarlanıp köprüde saklanır (/api/kamera-ayari);
    /// burada oradan okunur, böylece iki uygulama aynı kalibrasyonu kullanır.
    /// </summary>
    public class RobotCameraMount : MonoBehaviour
    {
        [System.Serializable]
        class Saved { public float yon = 0f, egim = 0f, yatma = 90f; }

        [SerializeField] ARaki.Robot.RealRobotLink robot;
        [SerializeField] Renderer sphere;
        [SerializeField] float yaw;          // yon
        [SerializeField] float pitch;        // egim
        [SerializeField] float roll = 90f;   // yatma (kamera robota yan yatırılmış takılı)

        // 2. lensin 1. lense göre dönmesi (derece, x/y/z), araki_konum.cpp LENS2_DON ile aynı
        static readonly Vector3 Lens2Rotation = new Vector3(0.949f, -0.578f, 0.639f);
        // Kamera eğimi: işaretlerden topluca çözüldü (tools/konum_olcum/altin.py), araki_konum.cpp ile aynı
        // olmalı. Tur sırasında konum motoru artık eğimi işaretlerden ölçüp düzeltir.
        public const float VarsayilanYan = 2.12f, VarsayilanIleri = -0.36f;
        float _egimIleri = VarsayilanIleri;
        float _egimYan = VarsayilanYan;

        /// <summary>Tur başı: son turlarda öğrenilen eğim (yoksa fabrika değeri).</summary>
        public void VarsayilanEgim()
        {
            var e = ARaki.Stillhouse.ArucoKonumlayici.KayitliEgim();
            DinamikEgimAyarla(e.x, e.y);
        }

        /// <summary>Native konum motorunun Kapı (ID 0) işaretinden ölçtüğü gerçek kamera eğimini 360° küreye uygular.</summary>
        public void DinamikEgimAyarla(float yanDeg, float ileriDeg)
        {
            _egimYan = Mathf.Clamp(yanDeg, -10f, 10f);
            _egimIleri = Mathf.Clamp(ileriDeg, -10f, 10f);
            Apply();
        }

        string loadedFrom;

        void Start() => Apply();

        void Update()
        {
            if (robot != null && !robot.Demo && robot.IsConnected && robot.Host != loadedFrom)
            {
                loadedFrom = robot.Host;
                StartCoroutine(Load(robot.Host));
            }
        }

        IEnumerator Load(string host)
        {
            using (var req = UnityWebRequest.Get("http://" + host + ":" + ARaki.Net.UdpRobotConnection.HttpPort + "/api/kamera-ayari"))
            {
                req.timeout = 4;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success || req.downloadHandler.text.Length < 3) yield break;
                var s = JsonUtility.FromJson<Saved>(req.downloadHandler.text);
                yaw = s.yon; pitch = s.egim; roll = s.yatma;
                Apply();
            }
        }

        public void Apply()
        {
            if (sphere == null) return;
            var mat = sphere.sharedMaterial;
            // teta_geometri.py ile birebir aynı dönüşüm: önce EGIM (düz robot -> eğik kamera), sonra Rz(90°) (lens ekseni)
            var egim = Mul(Rz(_egimYan), Rx(-_egimIleri));
            var mount = Mul(Mul(Mul(Rz(roll), Rx(pitch)), Ry(yaw)), egim);
            mat.SetMatrix("_Mount", mount);
            mat.SetMatrix("_Lens2Rotation", Mul(Mul(Rz(Lens2Rotation.z), Ry(Lens2Rotation.y)), Rx(Lens2Rotation.x)));
        }

        // Sürüş sayfasındaki satır düzeni döndürme matrisleriyle birebir aynı (açılar derece)
        static Matrix4x4 Rx(float a)
        {
            float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad);
            return Rows(1, 0, 0, 0, c, -s, 0, s, c);
        }

        static Matrix4x4 Ry(float a)
        {
            float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad);
            return Rows(c, 0, s, 0, 1, 0, -s, 0, c);
        }

        static Matrix4x4 Rz(float a)
        {
            float c = Mathf.Cos(a * Mathf.Deg2Rad), s = Mathf.Sin(a * Mathf.Deg2Rad);
            return Rows(c, -s, 0, s, c, 0, 0, 0, 1);
        }

        static Matrix4x4 Rows(float a, float b, float c, float d, float e, float f, float g, float h, float i)
        {
            var m = Matrix4x4.identity;
            m.SetRow(0, new Vector4(a, b, c, 0));
            m.SetRow(1, new Vector4(d, e, f, 0));
            m.SetRow(2, new Vector4(g, h, i, 0));
            return m;
        }

        static Matrix4x4 Mul(Matrix4x4 a, Matrix4x4 b) => a * b;
    }
}
