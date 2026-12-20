using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// 360° Kristal Safari ekranı:
    /// - Sol altta GAZ, sağ altta KEMENT + SONAR
    /// - Ortada zarif Kristal Nişangâh
    /// - Üstte 360° Safari Pusula Şeridi (-180°..+180° çevredeki tüm yaratıkları canlı gösterir)
    /// </summary>
    public sealed class YakalaEkrani : MonoBehaviour
    {
        public Kumanda Kumanda { get; private set; }
        Text _seri, _sure, _para, _ip, _kilitEtiket;
        RectTransform _pusula, _nisangah, _kementBarRt;
        Image _nisangahDis, _kementBar;
        GameObject _kementBarHap;
        readonly List<Image> _nokta = new List<Image>();
        readonly List<(Text t, float yas, Vector2 yer)> _ucan = new List<(Text, float, Vector2)>();
        float _paraGor, _zipla;
        bool _yakaladi;
        Varliklar _v;

        public static YakalaEkrani Kur(Varliklar v, bool isinma)
        {
            var k = Kumanda.Kur(v, false, false, true, !isinma);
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

            // 360° Safari Pusula Şeridi
            var pImg = Parca.Resim(k.Oyun, Parca.Hap, new Color(0, 0, 0, 0.56f), ust, new Vector2(0, -88), new Vector2(520, 32));
            e._pusula = pImg.rectTransform;
            Parca.Resim(e._pusula, null, new Color(1, 1, 1, 0.35f), Parca.Orta, Vector2.zero, new Vector2(2, 24));
            for (int i = 0; i < 8; i++)
            {
                var n = Parca.Resim(e._pusula, Parca.Daire, Color.white, Parca.Orta, Vector2.zero, new Vector2(14, 14));
                n.gameObject.SetActive(false);
                e._nokta.Add(n);
            }

            // Dinamik otomatik kilit nişangâhı
            e._nisangah = Parca.Bos(k.Oyun, "Nisangah", Parca.Orta, Vector2.zero, new Vector2(108, 108));
            e._nisangahDis = Parca.Resim(e._nisangah, Parca.Halka, new Color(1, 1, 1, 0.30f), Parca.Orta, Vector2.zero, new Vector2(96, 96));
            Parca.Resim(e._nisangah, Parca.Daire, new Color(1, 1, 1, 0.72f), Parca.Orta, Vector2.zero, new Vector2(8, 8));
            e._kilitEtiket = Parca.Yazi(e._nisangah, v.buyukYazi, 22, "", TextAnchor.MiddleCenter, Parca.Orta, new Vector2(0, -68), new Vector2(300, 32), 3);
            var keK = e._kilitEtiket.gameObject.AddComponent<Outline>();
            keK.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
            keK.effectDistance = new Vector2(2f, -2f);
            e._kilitEtiket.enabled = false;

            var barHap = Parca.Resim(k.Oyun, Parca.Hap, new Color(0, 0, 0, 0.62f), Parca.Orta, new Vector2(0, -96), new Vector2(180, 16));
            e._kementBarRt = barHap.rectTransform;
            e._kementBarHap = barHap.gameObject;
            e._kementBar = Parca.Resim(barHap.transform, Parca.Hap, Ayarlar.Nitro, new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(174, 10));
            e._kementBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            e._kementBar.rectTransform.anchoredPosition = new Vector2(3, 0);
            e._kementBarHap.SetActive(false);

            e._ip = Parca.Yazi(k.Oyun, v.kucukYazi, 24, "ETRAFI TARA, HEDEFTE KEMENTİ TUT", TextAnchor.MiddleCenter, ust, new Vector2(0, -196), new Vector2(640, 38), 3);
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

        /// <summary>Isınma ve dönüş ayarı: yalnız GAZ ve üstteki tek satır.</summary>
        public void Goster(Girdi g, string duraklama, string yazi, float dt) { Kumanda.Guncelle(g, 0f, duraklama, true, dt); Parca.Yaz(_sure, yazi); }

        public void Guncelle(YakalaOyunu y, Girdi g, List<AvGorsel> av, Camera kam, float bakisEkYaw, float bakisEkPitch, AvGorsel kilitli, float dt)
        {
            if (y.Isinma) { Goster(g, y.Duraklama, $"Isınma turu, GAZ'ı basılı tut. %{Mathf.RoundToInt(y.TurOrani * 100f)}", dt); return; }
            Kumanda.Guncelle(g, y.Depo, y.Duraklama, y.Basladi, dt);
            Kumanda.BakisGoster(bakisEkYaw, bakisEkPitch);
            Kumanda.SafariGoster(y.KementHedef != null, dt);

            Parca.Yaz(_sure, Mathf.CeilToInt(y.Kalan).ToString());
            _sure.color = y.Cilgin ? Ayarlar.Altin : Color.white;
            Parca.Yaz(_seri, y.Seri > 0 ? "x" + y.SeriKat.ToString("0.##", Hud.Tr) : "");
            if (Mathf.RoundToInt(_paraGor) != y.Para) _zipla = 1f;
            _paraGor = Mathf.MoveTowards(_paraGor, y.Para, dt * 400f);
            _zipla = Mathf.MoveTowards(_zipla, 0f, dt * 5f);
            Parca.Yaz(_para, Mathf.RoundToInt(_paraGor).ToString()); _para.transform.localScale = Vector3.one * (1f + 0.15f * _zipla);
            _yakaladi |= y.Yakalananlar.Count > 0; _ip.enabled = !_yakaladi && y.Basladi && !Kumanda.MesajVar;

            // Manyetik otomatik kilit nişangâhı: yaratığın ekran konumuna kayıp etrafında döner
            bool kementte = y.KementHedef != null;
            bool hedefVar = kilitli != null && kilitli.Av.Durum == AvDurumu.Var;
            Vector2 hedefYer = Vector2.zero;
            if (hedefVar)
            {
                var sp = kam.WorldToScreenPoint(kilitli.Merkez);
                if (sp.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)Kumanda.Oyun, sp, null, out var lp))
                    hedefYer = lp;
                else hedefVar = false;
            }
            _nisangah.anchoredPosition = Vector2.Lerp(_nisangah.anchoredPosition, hedefYer, 1f - Mathf.Exp(-dt * 16f));
            _nisangahDis.color = kementte ? Ayarlar.Altin : hedefVar ? Ayarlar.Nitro : new Color(1, 1, 1, 0.26f);
            _nisangahDis.transform.Rotate(0f, 0f, (kementte ? -210f : hedefVar ? -95f : 0f) * dt);
            float nScale = kementte ? 0.96f + 0.10f * Mathf.Sin(Time.time * 24f) : hedefVar ? 1.18f : 0.88f;
            _nisangah.localScale = Vector3.one * Mathf.Lerp(_nisangah.localScale.x, nScale, dt * 14f);
            _kilitEtiket.enabled = hedefVar;
            if (hedefVar)
            {
                string metin = kilitli.Av.Tur.TutmaSure > 1.6f ? kilitli.Av.Tur.Ad.ToUpper(Hud.Tr) + " · UZUN TUT" : kilitli.Av.Tur.Ad.ToUpper(Hud.Tr);
                Parca.Yaz(_kilitEtiket, metin);
                _kilitEtiket.color = kilitli.Av.Tur.Kisilik == AvKisilik.Ejder ? Ayarlar.Altin : kilitli.Av.Tur.TutmaSure > 1.6f ? Ayarlar.Nitro : Color.white;
            }

            if (_kementBarHap.activeSelf != kementte) _kementBarHap.SetActive(kementte);
            if (kementte)
            {
                _kementBarRt.anchoredPosition = _nisangah.anchoredPosition + new Vector2(0f, -96f);
                float d01 = Mathf.Clamp01(y.KementHedef.Yakalama01);
                _kementBar.rectTransform.sizeDelta = new Vector2(174f * d01, 10f);
                _kementBar.color = d01 > 0.65f ? Ayarlar.Altin : Ayarlar.Nitro;
            }

            // 360° Safari Pusula Şeridi
            float kamYaw = kam.transform.eulerAngles.y;
            int idx = 0;
            for (int i = 0; i < av.Count && idx < _nokta.Count; i++)
            {
                var a = av[i];
                if (a.Av.Durum > AvDurumu.Var) continue;
                Vector3 f = a.Merkez - kam.transform.position;
                float ang = Mathf.DeltaAngle(kamYaw, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg);
                var n = _nokta[idx++];
                n.gameObject.SetActive(true);
                float x = Mathf.Clamp(ang / 180f, -1f, 1f) * 244f;
                n.rectTransform.anchoredPosition = new Vector2(x, 0f);
                bool ejder = a.Av.Tur.Kisilik == AvKisilik.Ejder;
                n.rectTransform.sizeDelta = Vector2.one * (ejder ? 20f : a.Av.Kalkanli ? 16f : 12f);
                n.color = ejder ? Ayarlar.Altin : a.Av.Kalkanli ? Ayarlar.Nitro : Ayarlar.RakipRengi;
            }
            for (; idx < _nokta.Count; idx++) _nokta[idx].gameObject.SetActive(false);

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
