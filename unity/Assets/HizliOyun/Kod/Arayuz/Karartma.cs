using System;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Ekranlar arası yumuşak karartma. Karanlıkken verilen iş yapılır.</summary>
    public sealed class Karartma : MonoBehaviour
    {
        Image _p; float _a, _sure = 0.25f; Action _is; bool _kapaniyor;
        public bool Suruyor => _kapaniyor;

        public static Karartma Kur()
        {
            Parca.Ekran("Karartma", 100, out var t);
            var k = t.gameObject.AddComponent<Karartma>();
            t.GetComponent<GraphicRaycaster>().enabled = false;
            k._p = Parca.Resim(t.transform, null, Color.clear, Parca.Orta, Vector2.zero, Vector2.zero);
            Parca.Yay(k._p.rectTransform);
            return k;
        }

        public void Gec(Action yap, float sure = Ayarlar.GecisSure) { if (_kapaniyor) return; _is = yap; _sure = sure; _kapaniyor = true; }

        void Update()
        {
            _a = Mathf.MoveTowards(_a, _kapaniyor ? 1f : 0f, Time.unscaledDeltaTime / _sure);
            if (_kapaniyor && _a >= 1f) { _kapaniyor = false; var f = _is; _is = null; f?.Invoke(); }
            _p.enabled = _a > 0.001f; _p.color = new Color(0.02f, 0.03f, 0.07f, _a);
        }
    }
}
