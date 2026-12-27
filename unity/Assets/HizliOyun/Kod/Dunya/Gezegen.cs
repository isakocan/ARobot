using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Yarışın bitişi: kamera yükselir, gerçek oda ve pist küçük bir gezegene dönüşür, yanında sıra, ad ve süre durur. Sonuç listesi gelince arkada döner.
    /// Oda canlı 360 kareden, oyun nesneleri küp dokudan gelir. Ana kamera bu sırada bir şey çizmez.
    /// </summary>
    public sealed class Gezegen
    {
        public const float Sure = 4.6f;
        static readonly int KupAdi = Shader.PropertyToID("_Kup"), DonAdi = Shader.PropertyToID("_Don"), GozAdi = Shader.PropertyToID("_Goz"), KAdi = Shader.PropertyToID("_K"), FovAdi = Shader.PropertyToID("_Fov"), OranAdi = Shader.PropertyToID("_Oran"), GokAdi = Shader.PropertyToID("_Gok"), KayAdi = Shader.PropertyToID("_Kay2");
        readonly Camera _kam, _kup; readonly Renderer _arka; readonly RenderTexture _rt; readonly Material _m; readonly GameObject _tuval; readonly CanvasGroup _yazi; readonly Quaternion _bas; readonly Vector3 _yer, _hedef; readonly float _yaw, _fov; readonly int _maske; float _sonuk; bool _liste;
        public float Yas { get; private set; }

        public Gezegen(Varliklar v, Camera kam, Renderer arka, Vector3 araba, Transform yaziUst, string sira, string ad, string sure)
        {
            _kam = kam; _arka = arka; _bas = kam.transform.rotation; _yer = kam.transform.position; _hedef = new Vector3(araba.x, 0.78f, araba.z); _yaw = kam.transform.eulerAngles.y; _fov = kam.fieldOfView; _maske = kam.cullingMask;
            _rt = new RenderTexture(512, 512, 24, GraphicsFormat.R8G8B8A8_SRGB) { name = "GezegenKup", dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = true }; _rt.Create();
            _kup = new GameObject("GezegenKam").AddComponent<Camera>(); _kup.CopyFrom(kam); _kup.enabled = false; _kup.allowHDR = false; _kup.allowMSAA = false; _kup.clearFlags = CameraClearFlags.SolidColor; _kup.backgroundColor = Color.clear; _kup.nearClipPlane = 0.02f; _kup.farClipPlane = 30f; _kup.targetTexture = null; _kup.cullingMask = _maske & ~(1 << 5);
            _m = new Material(v.dunyaGezegen); _tuval = new GameObject("Gezegen", typeof(Canvas)); var c = _tuval.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = -20;
            var r = new GameObject("Goruntu", typeof(RectTransform)).AddComponent<RawImage>(); r.transform.SetParent(_tuval.transform, false); var rt = r.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; r.material = _m; r.raycastTarget = false;
            var k = Parca.Bos(yaziUst, "GezegenYazi", Parca.Orta, Vector2.zero, new Vector2(100f, 100f)); _yazi = k.gameObject.AddComponent<CanvasGroup>(); _yazi.alpha = 0f; _yazi.blocksRaycasts = false;
            Parca.Yazi(k, v.buyukYazi, 190, sira, TextAnchor.MiddleLeft, Parca.Orta, new Vector2(492f, 150f), new Vector2(400f, 200f), 6); Parca.Yazi(k, v.buyukYazi, 84, ad, TextAnchor.MiddleLeft, Parca.Orta, new Vector2(492f, 20f), new Vector2(400f, 100f), 5); Parca.Yazi(k, v.kucukYazi, 54, sure, TextAnchor.MiddleLeft, Parca.Orta, new Vector2(492f, -62f), new Vector2(400f, 70f), 4);
            Guncelle(0f); kam.cullingMask = 0; arka.enabled = false;
        }

        /// <summary>Sonuç listesi geldi: yazılar söner, gezegen ortaya kayıp arkada dönmeye devam eder.</summary>
        public void Liste() => _liste = true;

        public void Guncelle(float dt)
        {
            Yas += dt; float t = Yas, u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.9f)), v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 1.75f)); if (_liste) _sonuk = Mathf.MoveTowards(_sonuk, 1f, dt * 2f); var yer = Vector3.Lerp(_yer, _hedef, u);
            _kup.transform.position = yer; _kup.RenderToCubemap(_rt, dt <= 0f ? 63 : t < 2f ? Time.frameCount % 2 == 0 ? 0b010101 : 0b101010 : 1 << Time.frameCount % 6 | 1 << (Time.frameCount + 3) % 6);
            _m.SetTexture(KupAdi, _rt); _m.SetMatrix(DonAdi, Matrix4x4.Rotate(Quaternion.Slerp(_bas, Quaternion.Euler(90f, _yaw + 11f * Mathf.Max(0f, t - 0.6f), 0f), v))); _m.SetVector(GozAdi, yer);
            _m.SetFloat(KAdi, Mathf.Lerp(1f, 2f, u)); _m.SetFloat(FovAdi, Mathf.Lerp(_fov, 226f, u) * Mathf.Deg2Rad); _m.SetFloat(OranAdi, Screen.width / (float)Screen.height); _m.SetFloat(GokAdi, u); _m.SetFloat(KayAdi, 0.50f * v * (1f - Mathf.SmoothStep(0f, 1f, _sonuk)));
            _yazi.alpha = Mathf.Clamp01((t - 1.7f) / 0.4f) * (1f - _sonuk); _yazi.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, DunyaOrtak.Tasan((t - 1.7f) / 0.45f));
        }

        public void Sil()
        {
            if (_kam != null) _kam.cullingMask = _maske; if (_arka != null) _arka.enabled = true;
            if (_kup != null) Object.Destroy(_kup.gameObject); Object.Destroy(_tuval); if (_yazi != null) Object.Destroy(_yazi.gameObject); _rt.Release(); Object.Destroy(_rt); Object.Destroy(_m);
        }
    }
}
