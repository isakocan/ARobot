using ARaki.Stillhouse;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HizliOyun
{
    /// <summary>
    /// Odanın ışığı: robotun canlı 360 karesi her yeni karede bir kez küçük bir dokuya çizilir. Araba boyası, cam, ıslak yol ve deniz bunu yansıtır.
    /// Robot görüntüsü yokken (menü, sanal oda) düz bir stüdyo ışığı vardır.
    /// </summary>
    public sealed class OdaIsigi
    {
        static readonly int IsikAdi = Shader.PropertyToID("_DunyaIsik"), KareAdi = Shader.PropertyToID("_DunyaKare"), MountAdi = Shader.PropertyToID("_DunyaMount"), Lens2Adi = Shader.PropertyToID("_DunyaLens2"), OdaAdi = Shader.PropertyToID("_DunyaOda");
        readonly RenderTexture _rt; readonly Material _m; int _kare = -2;
        Texture2D _okuma;
        /// <summary>Canlı 360 kare var: küçük gezegen ve misafir odası gerçek odayı gösterebilir.</summary>
        public bool Canli => _kare >= 0;

        /// <summary>Son 360° oda görüntüsünü sıkıştırılmış 1280x1280 JPG olarak döndürür (yoksa null).</summary>
        public byte[] FotoJpg(int kalite = 84)
        {
            if (!Canli) return null;
            const int Boy = 1280;
            var buyuk = new RenderTexture(Boy, Boy, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "OdaFotoTmp", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            buyuk.Create();
            _m.SetFloat("_Var", 1f);
            Graphics.Blit(Texture2D.blackTexture, buyuk, _m);
            if (_okuma == null || _okuma.width != Boy)
            {
                if (_okuma != null) Object.Destroy(_okuma);
                _okuma = new Texture2D(Boy, Boy, TextureFormat.RGB24, false);
            }
            var eski = RenderTexture.active; RenderTexture.active = buyuk;
            _okuma.ReadPixels(new Rect(0, 0, Boy, Boy), 0, 0, false);
            RenderTexture.active = eski;
            buyuk.Release(); Object.Destroy(buyuk);
            return _okuma.EncodeToJPG(kalite);
        }

        public OdaIsigi(Varliklar v)
        {
            _rt = new RenderTexture(512, 512, 0, GraphicsFormat.R8G8B8A8_SRGB) { name = "OdaIsigi", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            _rt.Create(); _m = new Material(v.dunyaIsik); Shader.SetGlobalTexture(IsikAdi, _rt); Shader.SetGlobalTexture(KareAdi, Texture2D.blackTexture);
        }

        void Ciz(float var) { _m.SetFloat("_Var", var); Graphics.Blit(Texture2D.blackTexture, _rt, _m); _rt.GenerateMips(); }

        public void Guncelle(RobotSurus robot, Renderer kure, Vector2 konum)
        {
            if (robot == null || robot.KareSay == 0)
            {
                Shader.SetGlobalMatrix(OdaAdi, Matrix4x4.Translate(new Vector3(-konum.x, -CanliOnKamera.KameraYukseklik, -konum.y)));
                if (_kare != -1 || !_rt.IsCreated()) { _kare = -1; Ciz(0f); }
                return;
            }
            if (robot.KareSay == _kare) return;
            _kare = robot.KareSay; var k = kure.sharedMaterial;
            Shader.SetGlobalTexture(KareAdi, k.GetTexture("_MainTex")); Shader.SetGlobalMatrix(MountAdi, k.GetMatrix("_Mount")); Shader.SetGlobalMatrix(Lens2Adi, k.GetMatrix("_Lens2Rotation"));
            Shader.SetGlobalMatrix(OdaAdi, Matrix4x4.TRS(new Vector3(robot.KareYer.x, CanliOnKamera.KameraYukseklik, robot.KareYer.y), Quaternion.Euler(0f, robot.KareYaw, 0f), Vector3.one).inverse);
            Ciz(1f);
        }
    }
}
