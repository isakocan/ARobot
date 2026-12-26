using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Safari ekranı: sağda yalnız TOP AT, üstte süre ve para, ortada nişan noktası, hedefteki yaratığın adı, kenarda ekran dışındaki
    /// yaratıkların yanını gösteren ok. Robot durduğu için çubuk, GAZ ve nitro yok.
    /// </summary>
    public sealed class YakalaEkrani : MonoBehaviour
    {
        public Kumanda Kumanda { get; private set; }
        Text _seri, _sure, _para, _ip, _kilitEtiket;
        RectTransform _nisangah;
        Image _nokta;
        readonly CanvasGroup[] _ok = new CanvasGroup[2]; readonly Image[] _okResim = new Image[2]; readonly bool[] _okVar = new bool[2];
        readonly List<(Text t, float yas, Vector2 yer)> _ucan = new List<(Text, float, Vector2)>();
        float _paraGor, _zipla;
        bool _yakaladi;
        Varliklar _v;

        public static YakalaEkrani Kur(Varliklar v, bool isinma)
        {
            var k = Kumanda.Kur(v, false, !isinma);
            var e = k.gameObject.AddComponent<YakalaEkrani>();
            e.Kumanda = k; e._v = v;
            Vector2 ust = new Vector2(0.5f, 1f);
            if (isinma)
            {
                var h = Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(680, 64));
                e._sure = Parca.Yazi(h.transform, v.kucukYazi, 30, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(680, 64), 0);
                return e;
            }
            e._seri = Parca.Yazi(k.Oyun, v.buyukYazi, 58, "", TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -18), new Vector2(300, 76), 5);
            e._sure = Parca.Yazi(k.Oyun, v.buyukYazi, 58, "", TextAnchor.MiddleCenter, ust, new Vector2(0, -12), new Vector2(220, 72), 5);
            Hud.Altin(k.Oyun, Vector2.one, new Vector2(-210, -32), 40);
            e._para = Parca.Yazi(k.Oyun, v.buyukYazi, 50, "0", TextAnchor.MiddleLeft, Vector2.one, new Vector2(-30, -18), new Vector2(170, 68), 5);

            // Top buraya gider
            e._nokta = Parca.Resim(k.Oyun, Parca.Halka, new Color(1f, 1f, 1f, 0.9f), Parca.Orta, Vector2.zero, new Vector2(44, 44));
            Parca.Resim(e._nokta.transform, Parca.Daire, Color.white, Parca.Orta, Vector2.zero, new Vector2(10, 10));
            for (int i = 0; i < 2; i++)
            {
                var o = Parca.Resim(k.Oyun, Parca.Daire, new Color(0.04f, 0.08f, 0.18f, 0.72f), new Vector2(i, 0.5f), new Vector2(i == 0 ? 26 : -26, 84), new Vector2(92, 92));
                var ok = Parca.Resim(o.transform, Parca.Ok, Color.white, Parca.Orta, Vector2.zero, new Vector2(46, 46));
                ok.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 90f : -90f);
                e._ok[i] = o.gameObject.AddComponent<CanvasGroup>(); e._ok[i].alpha = 0f; e._okResim[i] = ok;
            }

            // Seçili yaratığın adı, yaratığı izler
            e._nisangah = Parca.Bos(k.Oyun, "Nisangah", Parca.Orta, Vector2.zero, new Vector2(108, 108));
            e._kilitEtiket = Parca.Yazi(e._nisangah, v.buyukYazi, 22, "", TextAnchor.MiddleCenter, Parca.Orta, new Vector2(0, -68), new Vector2(300, 32), 3);
            var keK = e._kilitEtiket.gameObject.AddComponent<Outline>();
            keK.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
            keK.effectDistance = new Vector2(2f, -2f);
            e._kilitEtiket.enabled = false;

            e._ip = Parca.Yazi(k.Oyun, v.kucukYazi, 24, "ETRAFA BAK, HALKA KÜÇÜLÜNCE TOPU AT", TextAnchor.MiddleCenter, ust, new Vector2(0, -96), new Vector2(640, 38), 3);
            e._ip.enabled = false;
            return e;
        }

        public void Ucan(string s, Vector3 ekran, Color c)
        {
            var t = Parca.Yazi(Kumanda.Tuval.transform, _v.buyukYazi, 38, s, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(520, 56), 4);
            var kontur = t.gameObject.AddComponent<Outline>();
            kontur.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
            kontur.effectDistance = new Vector2(2f, -2f);
            t.rectTransform.pivot = Parca.Orta; t.color = c;
            float sf = Kumanda.Tuval.scaleFactor;
            float pay = 180f * sf;
            float ustY = Screen.height * (Kumanda.MesajVar ? 0.45f : 0.62f);
            float y = ekran.z > 0.05f ? Mathf.Clamp(ekran.y, 120f, ustY) : Screen.height * 0.44f;
            float x = ekran.z > 0.05f ? Mathf.Clamp(ekran.x, pay, Screen.width - pay) : Screen.width * 0.5f;
            var pos = new Vector2(x, y);
            for (int k = 0; k < _ucan.Count; k++)
            {
                if (Mathf.Abs(pos.x - _ucan[k].yer.x) < 260f * sf && Mathf.Abs(pos.y - _ucan[k].yer.y) < 52f * sf)
                    pos.y = Mathf.Max(96f * sf, pos.y - 52f * sf);
            }
            _ucan.Add((t, 0f, pos));
        }

        public void Yanlar(bool sol, bool solEjder, bool sag, bool sagEjder)
        {
            _okVar[0] = sol; _okVar[1] = sag;
            if (sol) _okResim[0].color = solEjder ? Ayarlar.Altin : Color.white;
            if (sag) _okResim[1].color = sagEjder ? Ayarlar.Altin : Color.white;
        }

        /// <summary>Isınma ve dönüş ayarı: yalnız GAZ ve üstteki tek satır.</summary>
        public void Goster(Girdi g, string duraklama, string yazi, float dt) { Kumanda.Guncelle(g, 0f, duraklama, true, dt); Parca.Yaz(_sure, yazi); }

        public void Guncelle(YakalaOyunu y, Girdi g, Camera kam, AvGorsel kilitli, float dt)
        {
            if (y.Isinma) { Goster(g, y.Duraklama, $"Isınma turu, GAZ'ı basılı tut. %{Mathf.RoundToInt(y.TurOrani * 100f)}", dt); return; }
            Kumanda.Guncelle(g, 0f, y.Duraklama, y.CevirGerek, dt);
            bool oyunda = y.Basladi && !y.Bitti && !y.CevirGerek;
            if (_nokta.gameObject.activeSelf != (oyunda && kilitli == null)) _nokta.gameObject.SetActive(oyunda && kilitli == null);      // hedefteyken yaratığın halkası yeter
            for (int i = 0; i < 2; i++) _ok[i].alpha = Mathf.MoveTowards(_ok[i].alpha, oyunda && _okVar[i] ? 1f : 0f, dt * 5f);
            Kumanda.SafariGoster(dt);

            Parca.Yaz(_sure, Mathf.CeilToInt(y.Kalan).ToString());
            _sure.color = y.Cilgin ? Ayarlar.Altin : Color.white;
            Parca.Yaz(_seri, y.Seri > 0 ? "x" + y.SeriKat.ToString("0.##", Hud.Tr) : "");
            if (Mathf.RoundToInt(_paraGor) != y.Para) _zipla = 1f;
            _paraGor = Mathf.MoveTowards(_paraGor, y.Para, dt * 400f);
            _zipla = Mathf.MoveTowards(_zipla, 0f, dt * 5f);
            Parca.Yaz(_para, Mathf.RoundToInt(_paraGor).ToString()); _para.transform.localScale = Vector3.one * (1f + 0.15f * _zipla);
            _yakaladi |= y.Yakalananlar.Count > 0; _ip.enabled = !_yakaladi && y.Basladi && !y.CevirGerek && !Kumanda.MesajVar;

            // Seçili yaratığın adı
            bool hedefVar = kilitli != null && kilitli.Av.Durum == AvDurumu.Var;
            Vector2 hedefYer = Vector2.zero;
            if (hedefVar)
            {
                var sp = kam.WorldToScreenPoint(kilitli.Merkez);
                if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)Kumanda.Oyun, sp, null, out var lp))
                    hedefYer = lp;
                else hedefVar = false;
            }
            _nisangah.anchoredPosition = _kilitEtiket.enabled && hedefVar ? Vector2.Lerp(_nisangah.anchoredPosition, hedefYer, 1f - Mathf.Exp(-dt * 16f)) : hedefYer;
            _kilitEtiket.enabled = hedefVar;
            if (hedefVar)
            {
                string metin = kilitli.Av.Can > 1 ? kilitli.Av.Tur.Ad.ToUpper(Hud.Tr) + " · 2 TOP" : kilitli.Av.Tur.Ad.ToUpper(Hud.Tr);
                Parca.Yaz(_kilitEtiket, metin);
                _kilitEtiket.color = kilitli.Av.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.Altin : kilitli.Av.Can > 1 ? Ayarlar.Nitro : Color.white;
            }

            // Uçan yazılar
            for (int i = _ucan.Count - 1; i >= 0; i--)
            {
                var (t, yas, yer) = _ucan[i]; yas += dt / 0.9f;
                if (yas >= 1f) { Destroy(t.gameObject); _ucan.RemoveAt(i); continue; }
                _ucan[i] = (t, yas, yer);
                t.rectTransform.position = yer + Vector2.up * ((36f + 82f * yas) * Kumanda.Tuval.scaleFactor);
                t.transform.localScale = Vector3.one * (1f + 0.55f * Mathf.Exp(-yas * 12f));
                var c = t.color; c.a = Mathf.Clamp01((1f - yas) * 3f); t.color = c;
            }
        }
    }
}
