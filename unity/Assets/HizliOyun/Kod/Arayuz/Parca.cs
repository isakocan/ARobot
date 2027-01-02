using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Arayüzün kodla kurulan parçaları: yazı, hap, daire, halka, düğme.</summary>
    public static class Parca
    {
        public static readonly Vector2 Orta = new Vector2(0.5f, 0.5f);
        static Sprite _hap, _daire, _halka, _ok;

        public static RectTransform Ekran(string ad, int sira, out Canvas tuval)
        {
            var g = new GameObject(ad, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            tuval = g.GetComponent<Canvas>();
            tuval.renderMode = RenderMode.ScreenSpaceOverlay;
            tuval.sortingOrder = sira;
            var s = g.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(Ayarlar.EkranEn, Ayarlar.EkranBoy);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;      // dar ekranda da hiçbir şey taşmaz
            if (EventSystem.current == null) new GameObject("OlaySistemi", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // çentik payı
            var k = Bos(g.transform, "Guvenli", Vector2.zero, Vector2.zero, Vector2.zero);
            var a = Screen.safeArea; if (Ayarlar.DenemeCentik > 0f) { a.xMin += Screen.width * Ayarlar.DenemeCentik; a.xMax -= Screen.width * Ayarlar.DenemeCentik; }
            k.anchorMin = new Vector2(a.xMin / Screen.width, a.yMin / Screen.height);
            k.anchorMax = new Vector2(a.xMax / Screen.width, a.yMax / Screen.height);
            k.sizeDelta = Vector2.zero;
            return k;
        }

        /// <param name="kose">bağlandığı köşe, 0..1 (tutma noktası da aynı)</param>
        public static RectTransform Bos(Transform ust, string ad, Vector2 kose, Vector2 yer, Vector2 boy)
        {
            var r = (RectTransform)new GameObject(ad, typeof(RectTransform)).transform;
            r.SetParent(ust, false);
            r.anchorMin = r.anchorMax = r.pivot = kose;
            r.anchoredPosition = yer; r.sizeDelta = boy;
            return r;
        }

        /// <summary>Bütün ekranı kaplatır.</summary>
        public static void Yay(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = r.anchoredPosition = Vector2.zero; }

        public static Image Resim(Transform ust, Sprite s, Color renk, Vector2 kose, Vector2 yer, Vector2 boy)
        {
            var i = Bos(ust, "Resim", kose, yer, boy).gameObject.AddComponent<Image>();
            i.sprite = s; i.color = renk; i.raycastTarget = false;
            if (s != null && s == Hap) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 64f / Mathf.Min(boy.x, boy.y); }
            return i;
        }

        public static Text Yazi(Transform ust, Font f, int punto, string yazi, TextAnchor hiza, Vector2 kose, Vector2 yer, Vector2 boy, int golge = 4)
        {
            var t = Bos(ust, "Yazi", kose, yer, boy).gameObject.AddComponent<Text>();
            t.font = f; t.fontSize = punto; t.text = Cevir(yazi); t.alignment = hiza; t.color = Color.white; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (golge > 0)
            {
                var g = t.gameObject.AddComponent<Shadow>();
                g.effectColor = new Color(0f, 0f, 0f, 0.4f); g.effectDistance = new Vector2(0f, -golge);
            }
            return t;
        }

        public static void Yaz(Text t, string s) { s = Cevir(s); if (t.text != s) t.text = s; }

        /// <summary>Seçili dile çevirir. Video çekiminin kendi kısa sözlüğü vardır.</summary>
        public static string Cevir(string s)
        {
            var d = Uygulama.CekimDili;
            if (d == null) return Dil.Cevir(s);
            if (string.IsNullOrEmpty(s)) return s;
            if (d.TryGetValue(s, out var y)) return y;
            var h = s.ToCharArray();
            for (int i = 1; i < h.Length - 1; i++) if (h[i] == ',' && char.IsDigit(h[i - 1]) && char.IsDigit(h[i + 1])) h[i] = '.';      // 0:17,0 yerine 0:17.0
            return new string(h).Replace("TUR ", "LAP ").Replace("Fıstık", "Peanut").Replace(" sn önde", " s ahead").Replace(" sn geride", " s behind");
        }

        public static RectTransform Dugme(Transform ust, Font f, string yazi, Color renk, Vector2 kose, Vector2 yer, Vector2 boy, Action basildi)
        {
            var kok = Bos(ust, "Dugme " + yazi, kose, yer, boy);
            Resim(kok, Hap, new Color(0f, 0f, 0f, 0.35f), Orta, new Vector2(0f, -7f), boy);
            var i = Resim(kok, Hap, renk, Orta, Vector2.zero, boy);
            i.raycastTarget = true;
            Yazi(i.transform, f, Mathf.RoundToInt(boy.y * 0.42f), yazi, TextAnchor.MiddleCenter, Orta, Vector2.zero, boy, 3);
            i.gameObject.AddComponent<BasmaTepkisi>().Basildi = basildi;
            return kok;
        }

        public static Sprite Hap => _hap != null ? _hap : _hap = Ciz(64, 32f, 0f, 31);
        public static Sprite Daire => _daire != null ? _daire : _daire = Ciz(256, 128f, 0f, 0);
        public static Sprite Halka => _halka != null ? _halka : _halka = Ciz(256, 128f, 118f, 0);

        /// <summary>Yukarı bakan kalın ok.</summary>
        public static Sprite Ok
        {
            get
            {
                if (_ok != null) return _ok;
                const int b = 128;
                var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < b; y++)
                    for (int x = 0; x < b; x++)
                    {
                        float u = Mathf.Abs(x - 63.5f), uc = Mathf.Min((122f - y) * 0.94f - u, y - 58f), sap = Mathf.Min(21f - u, Mathf.Min(y - 6f, 62f - y));
                        t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(uc, sap))));
                    }
                t.Apply();
                return _ok = Sprite.Create(t, new Rect(0, 0, b, b), Orta, 100f, 0, SpriteMeshType.FullRect);
            }
        }

        static Sprite Ciz(int b, float dis, float ic, int kenar)
        {
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
                for (int x = 0; x < b; x++)
                {
                    float r = new Vector2(x + 0.5f - b * 0.5f, y + 0.5f - b * 0.5f).magnitude;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(dis - r) * (ic > 0f ? Mathf.Clamp01(r - ic) : 1f)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, b, b), Orta, 100f, 0, SpriteMeshType.FullRect, Vector4.one * kenar);
        }
    }

    /// <summary>Basınca %94'e iner, bırakınca yaylanıp döner, parmak üstündeyken bırakılırsa çalışır.</summary>
    public sealed class BasmaTepkisi : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public Action Basildi;
        public static Action Ses;
        float _hedef = 1f, _simdi = 1f, _hiz;
        public void OnPointerDown(PointerEventData e) => _hedef = 0.94f;
        public void OnPointerUp(PointerEventData e) => _hedef = 1f;
        float Hedef => _hedef < 1f ? _hedef : Secili ? 1.06f : 1f;
        public void OnPointerClick(PointerEventData e) { Ses?.Invoke(); Basildi?.Invoke(); }
        /// <summary>Gamepad ile seçili (biraz büyük durur).</summary>
        public bool Secili;
        /// <summary>Gamepad A: dokunulmuş gibi basar.</summary>
        public void Bas() { Debug.Log("[HizliOyun] gamepad basti: " + name + " " + Time.frameCount); _simdi = 0.92f; _hiz = 0f; Ses?.Invoke(); Basildi?.Invoke(); }
        void OnDisable() { _hedef = _simdi = 1f; _hiz = 0f; transform.localScale = Vector3.one; }
        void Update()
        {
            float dt = Mathf.Min(0.03f, Time.unscaledDeltaTime);
            _hiz += ((Hedef - _simdi) * 600f - _hiz * 26f) * dt; _simdi += _hiz * dt;
            transform.localScale = Vector3.one * _simdi;
        }
    }
}
