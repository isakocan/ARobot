using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Safari ekranı: solda NİTRO, sağda TOP AT, üstte süre ve para, altında yaratıkların yüzlerinin yönlerine göre kaydığı pusula, ortada nişan noktası, hedefteki yaratığın adı.
    /// </summary>
    public sealed class YakalaEkrani : MonoBehaviour
    {
        public Kumanda Kumanda { get; private set; }
        Text _seri, _sure, _para, _ip, _kilitEtiket;
        RectTransform _nisangah;
        Image _nokta;
        const float PusulaYari = 300f;
        CanvasGroup _pusula; Portre _portre;
        sealed class Yuz { public RectTransform Kok; public CanvasGroup Grup; public float Yas, X; public bool Var; }
        readonly Dictionary<Av, Yuz> _yuz = new Dictionary<Av, Yuz>(); readonly List<Av> _biten = new List<Av>();
        readonly List<(Text t, float yas, Vector2 yer)> _ucan = new List<(Text, float, Vector2)>();
        float _paraGor, _zipla;
        bool _yakaladi;
        Varliklar _v;

        public static YakalaEkrani Kur(Varliklar v, bool isinma)
        {
            var k = Kumanda.Kur(v, !isinma, !isinma);
            var e = k.gameObject.AddComponent<YakalaEkrani>();
            e.Kumanda = k; e._v = v;
            Vector2 ust = new Vector2(0.5f, 1f);
            if (isinma)
            {
                var h = Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(680, 64));
                e._sure = Parca.Yazi(h.transform, v.kucukYazi, 30, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(680, 64), 0);
                return e;
            }
            e._seri = Parca.Yazi(k.Oyun, v.buyukYazi, 58, "", TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(40, -18), new Vector2(300, 76), 5); var seriK = e._seri.gameObject.AddComponent<Outline>(); seriK.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f); seriK.effectDistance = new Vector2(2f, -2f);
            Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -16), new Vector2(150, 64));
            Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, Vector2.one, new Vector2(-30, -20), new Vector2(270, 64));
            e._sure = Parca.Yazi(k.Oyun, v.buyukYazi, 58, "", TextAnchor.MiddleCenter, ust, new Vector2(0, -12), new Vector2(220, 72), 5);
            Hud.Altin(k.Oyun, Vector2.one, new Vector2(-244, -32), 40);
            e._para = Parca.Yazi(k.Oyun, v.buyukYazi, 50, "0", TextAnchor.MiddleLeft, Vector2.one, new Vector2(-30, -18), new Vector2(170, 68), 5);

            // Top buraya gider
            e._nokta = Parca.Resim(k.Oyun, Parca.Halka, new Color(1f, 1f, 1f, 0.9f), Parca.Orta, Vector2.zero, new Vector2(44, 44));
            Parca.Resim(e._nokta.transform, Parca.Daire, Color.white, Parca.Orta, Vector2.zero, new Vector2(10, 10));
            e.PusulaKur(k.Oyun);

            // Seçili yaratığın adı, yaratığı izler
            e._nisangah = Parca.Bos(k.Oyun, "Nisangah", Parca.Orta, Vector2.zero, new Vector2(108, 108));
            e._kilitEtiket = Parca.Yazi(e._nisangah, v.buyukYazi, 22, "", TextAnchor.MiddleCenter, Parca.Orta, new Vector2(0, -68), new Vector2(300, 32), 3);
            var keK = e._kilitEtiket.gameObject.AddComponent<Outline>();
            keK.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f);
            keK.effectDistance = new Vector2(2f, -2f);
            e._kilitEtiket.enabled = false;

            e._ip = Parca.Yazi(k.Oyun, v.kucukYazi, 24, "HALKA KÜÇÜLÜNCE TOPU AT", TextAnchor.MiddleCenter, ust, new Vector2(0, -160), new Vector2(640, 38), 3);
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

        /// <summary>
        /// Yaratıklar hangi yanda: ince bir şerit bütün çevreyi gösterir, ortası bakılan yer. Yaratığın yüzü döndükçe kayar, ortadaki pencereye girince ekrandadır.
        /// Eskiden kenarlarda ok vardı, hep duruyor ve basılacak düğme sanılıyordu (kullanıcı, 26 Ara gece).
        /// </summary>
        void PusulaKur(Transform ust)
        {
            var kok = Parca.Resim(ust, Parca.Hap, new Color(0.03f, 0.05f, 0.11f, 0.50f), new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(PusulaYari * 2f + 60f, 46));
            _pusula = kok.gameObject.AddComponent<CanvasGroup>(); _pusula.alpha = 0f;
            Parca.Resim(kok.transform, Parca.Hap, new Color(1f, 1f, 1f, 0.17f), Parca.Orta, Vector2.zero, new Vector2(PusulaYari * Ayarlar.KameraGorus / 180f, 46));      // ekranda görünen bölüm
            foreach (int d in new[] { -135, -90, 90, 135 })
                Parca.Resim(kok.transform, null, new Color(1f, 1f, 1f, 0.28f), Parca.Orta, new Vector2(d / 180f * PusulaYari, 0), new Vector2(3, Mathf.Abs(d) == 90 ? 18 : 10));
            int n = AvTuru.Hepsi.Length;
            _portre = Portre.Kur(_v, n + 1, 128);
            for (int i = 0; i <= n; i++) _portre.Yaratik(i, (i < n ? AvTuru.Hepsi[i] : AvTuru.Ejder).Model);
            _portre.BirKezCiz();
        }

        void OnDestroy() { if (_portre != null) Destroy(_portre.gameObject); }

        Yuz YuzKur(Av a)
        {
            bool ejder = a.Tur.Kisilik == AvKisilik.Ejder; float boy = ejder ? 70f : 58f;
            var y = new Yuz { Kok = Parca.Bos(_pusula.transform, a.Tur.Model, Parca.Orta, Vector2.zero, Vector2.one * boy) };
            y.Grup = y.Kok.gameObject.AddComponent<CanvasGroup>();
            Parca.Resim(y.Kok, Parca.Daire, ejder ? Ayarlar.Altin : Color.white, Parca.Orta, Vector2.zero, Vector2.one * boy);
            Parca.Resim(y.Kok, Parca.Daire, Ayarlar.Renk(ejder ? 0x5A3A00 : 0x24407E), Parca.Orta, Vector2.zero, Vector2.one * (boy - 7f));
            _portre.Resim(y.Kok, ejder ? AvTuru.Hepsi.Length : Array.IndexOf(AvTuru.Hepsi, a.Tur), Parca.Orta, new Vector2(0f, 1f), boy - 12f);
            return y;
        }

        /// <param name="aci">yaratığın bakışın ortasına göre açısı, derece</param>
        public void Pusula(List<AvGorsel> avlar, Func<AvGorsel, float> aci, bool oyunda, float dt)
        {
            _pusula.alpha = Mathf.MoveTowards(_pusula.alpha, oyunda ? 1f : 0f, dt * 4f);
            foreach (var y in _yuz.Values) y.Var = false;
            foreach (var g in avlar)
            {
                if (g.Av.Durum > AvDurumu.Var) continue;
                if (!_yuz.TryGetValue(g.Av, out var y)) _yuz[g.Av] = y = YuzKur(g.Av);
                y.Var = true; y.X = aci(g) / 180f * PusulaYari;
            }
            _biten.Clear();
            foreach (var kv in _yuz)
            {
                var y = kv.Value;
                y.Yas = y.Var ? y.Yas + dt : Mathf.Min(y.Yas, 0.18f) - dt;
                if (y.Yas <= 0f) { Destroy(y.Kok.gameObject); _biten.Add(kv.Key); continue; }
                float u = Mathf.Clamp01(y.Yas / 0.35f), m = Mathf.Abs(y.X) / PusulaYari * 180f;
                y.Kok.anchoredPosition = new Vector2(y.X, 0f);
                y.Kok.localScale = Vector3.one * (y.Var ? Mathf.Max(0.01f, 1f + 2.7f * Mathf.Pow(u - 1f, 3f) + 1.7f * (u - 1f) * (u - 1f)) : y.Yas / 0.18f);      // yaylanarak çıkar
                y.Grup.alpha = Mathf.InverseLerp(180f, 172f, m);      // tam arkada bir uçtan öbürüne geçerken söner
            }
            foreach (var a in _biten) _yuz.Remove(a);
        }

        /// <summary>Isınma ve dönüş ayarı: yalnız GAZ ve üstteki tek satır.</summary>
        public void Goster(Girdi g, string duraklama, string yazi, float dt) { Kumanda.Guncelle(g, 0f, duraklama, true, dt); Parca.Yaz(_sure, yazi); }

        public void Guncelle(YakalaOyunu y, Girdi g, Camera kam, AvGorsel kilitli, float dt)
        {
            if (y.Isinma) { Goster(g, y.Duraklama, $"Isınma turu, GAZ'ı basılı tut. %{Mathf.RoundToInt(y.TurOrani * 100f)}", dt); return; }
            Kumanda.Guncelle(g, y.Depo, y.Duraklama, y.Basladi || y.Yanas != null, dt);
            bool oyunda = y.Basladi && !y.Bitti && y.Duraklama == null;
            if (_nokta.gameObject.activeSelf != (oyunda && kilitli == null)) _nokta.gameObject.SetActive(oyunda && kilitli == null);      // hedefteyken yaratığın halkası yeter
            Kumanda.SafariGoster(dt);

            Parca.Yaz(_sure, Mathf.CeilToInt(y.Kalan).ToString());
            if (y.Yanas != null) Hud.GirisYazi(_ip, y.Yanas); else Parca.Yaz(_ip, "HALKA KÜÇÜLÜNCE TOPU AT");
            _sure.color = y.Cilgin ? Ayarlar.Altin : Color.white;
            Parca.Yaz(_seri, y.Seri > 0 ? "x" + y.SeriKat.ToString("0.##", Hud.Tr) : "");
            if (Mathf.RoundToInt(_paraGor) != y.Para) _zipla = 1f;
            _paraGor = Mathf.MoveTowards(_paraGor, y.Para, dt * 400f);
            _zipla = Mathf.MoveTowards(_zipla, 0f, dt * 5f);
            Parca.Yaz(_para, Mathf.RoundToInt(_paraGor).ToString()); _para.transform.localScale = Vector3.one * (1f + 0.15f * _zipla);
            _yakaladi |= y.Yakalananlar.Count > 0; _ip.enabled = y.Yanas != null || !_yakaladi && y.Basladi && y.Duraklama == null && !Kumanda.MesajVar;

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
