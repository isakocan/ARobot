using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Yakalama sırasında: seri, süre, para, ekran dışındaki yaratığı gösteren ok ve yükselen kısa yazılar. GAZ solda, sağ el dokunur.</summary>
    public sealed class YakalaEkrani : MonoBehaviour
    {
        public Kumanda Kumanda { get; private set; }
        Text _seri, _sure, _para, _ip;
        RectTransform _ok;
        float _okAlfa, _paraGor, _zipla;
        bool _dokundu;
        readonly List<(Text t, float yas, Vector2 yer)> _ucan = new List<(Text, float, Vector2)>();
        Varliklar _v;

        public static YakalaEkrani Kur(Varliklar v, bool isinma)
        {
            var k = Kumanda.Kur(v, false, false, true);
            var e = k.gameObject.AddComponent<YakalaEkrani>();
            e.Kumanda = k; e._v = v;
            Vector2 ust = new Vector2(0.5f, 1f);
            if (isinma)
            {
                var h = Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(680, 64));
                e._sure = Parca.Yazi(h.transform, v.kucukYazi, 30, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(680, 64), 0);
                return e;
            }
            e._seri = Parca.Yazi(k.Oyun, v.buyukYazi, 64, "", TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -18), new Vector2(400, 80), 5);
            e._sure = Parca.Yazi(k.Oyun, v.buyukYazi, 64, "", TextAnchor.MiddleCenter, ust, new Vector2(0, -14), new Vector2(240, 80), 5);
            Hud.Altin(k.Oyun, Vector2.one, new Vector2(-220, -34), 44);
            e._para = Parca.Yazi(k.Oyun, v.buyukYazi, 54, "0", TextAnchor.MiddleLeft, Vector2.one, new Vector2(-30, -20), new Vector2(180, 70), 5);
            e._ip = Parca.Yazi(k.Oyun, v.kucukYazi, 28, "HALKA KÜÇÜLÜNCE DOKUN", TextAnchor.MiddleCenter, ust, new Vector2(0, -104), new Vector2(600, 44), 3);
            e._ok = Parca.Resim(k.Oyun, Parca.Ok, Ayarlar.Altin, Parca.Orta, Vector2.zero, new Vector2(90, 90)).rectTransform;
            return e;
        }

        public void Ucan(string s, Vector3 ekran, Color c)
        {
            var t = Parca.Yazi(Kumanda.Tuval.transform, _v.buyukYazi, 40, s, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(500, 60), 4);
            t.rectTransform.pivot = Parca.Orta; t.color = c;
            float pay = 200f * Kumanda.Tuval.scaleFactor;
            _ucan.Add((t, 0f, new Vector2(Mathf.Clamp(ekran.x, pay, Screen.width - pay), ekran.y)));
        }

        /// <summary>Isınma ve dönüş ayarı: yalnız GAZ ve üstteki tek satır.</summary>
        public void Goster(Girdi g, string duraklama, string yazi, float dt) { Kumanda.Guncelle(g, 0f, duraklama, true, dt); Parca.Yaz(_sure, yazi); }

        public void Guncelle(YakalaOyunu y, Girdi g, List<AvGorsel> av, Camera kam, float dt)
        {
            if (y.Isinma) { Goster(g, y.Duraklama, $"Isınma turu, GAZ'ı basılı tut. %{Mathf.RoundToInt(y.TurOrani * 100f)}", dt); return; }
            Kumanda.Guncelle(g, 0f, y.Duraklama, y.Basladi, dt);
            Parca.Yaz(_sure, Mathf.CeilToInt(y.Kalan).ToString());
            _sure.color = y.Cilgin ? Ayarlar.Altin : Color.white;
            Parca.Yaz(_seri, y.Seri > 0 ? "x" + y.SeriKat.ToString("0.#", Hud.Tr) : "");
            if (Mathf.RoundToInt(_paraGor) != y.Para) _zipla = 1f;
            _paraGor = Mathf.MoveTowards(_paraGor, y.Para, dt * 400f);
            _zipla = Mathf.MoveTowards(_zipla, 0f, dt * 5f);
            Parca.Yaz(_para, Mathf.RoundToInt(_paraGor).ToString()); _para.transform.localScale = Vector3.one * (1f + 0.15f * _zipla);
            _dokundu |= y.Yakalananlar.Count > 0; _ip.enabled = !_dokundu && y.Basladi;

            // ekranda hiç yaratık yoksa en yakınını göster, ejder her zaman gösterilir
            AvGorsel iyi = null; float en = 99f; bool gorunen = false;
            foreach (var a in av)
            {
                if (a.Av.Durum > AvDurumu.Var) continue;
                var p = kam.WorldToViewportPoint(a.Merkez);
                if (p.z > 0f && p.x > 0.03f && p.x < 0.97f) { gorunen = true; continue; }
                if (Mathf.Abs(a.Av.S - y.Oto.S) < en) { en = Mathf.Abs(a.Av.S - y.Oto.S); iyi = a; }
            }
            _okAlfa = Mathf.MoveTowards(_okAlfa, iyi != null && (!gorunen || iyi.Av.Tur == AvTuru.Ejder) ? 1f : 0f, dt * 5f);
            _ok.gameObject.SetActive(_okAlfa > 0.01f);
            if (iyi != null)
            {
                bool sag = kam.transform.InverseTransformPoint(iyi.Merkez).x > 0f;
                _ok.anchoredPosition = new Vector2((sag ? 1f : -1f) * ((RectTransform)_ok.parent).rect.width * 0.46f, 60f);
                _ok.localRotation = Quaternion.Euler(0f, 0f, sag ? -90f : 90f);
            }
            _ok.localScale = Vector3.one * _okAlfa;

            for (int i = _ucan.Count - 1; i >= 0; i--)
            {
                var (t, yas, yer) = _ucan[i]; yas += dt / 0.9f;
                if (yas >= 1f) { Destroy(t.gameObject); _ucan.RemoveAt(i); continue; }
                _ucan[i] = (t, yas, yer);
                t.rectTransform.position = yer + Vector2.up * ((40f + 90f * yas) * Kumanda.Tuval.scaleFactor);
                t.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Exp(-yas * 12f));
                var c = t.color; c.a = Mathf.Clamp01((1f - yas) * 3f); t.color = c;
            }
        }
    }
}
