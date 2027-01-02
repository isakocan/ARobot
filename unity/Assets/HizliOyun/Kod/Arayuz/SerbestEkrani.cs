using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>Serbest sürüş ekranı: yarıştaki kumanda, sağ üstte para, ortada sürünün altı yeri. Sürüye katılanın yeri dolar. Süre yok.</summary>
    public sealed class SerbestEkrani : MonoBehaviour
    {
        public Kumanda Kumanda { get; private set; }
        Varliklar _v; Text _para, _ip, _temaYazi; Image[] _dost; RectTransform _bitir, _temaBtn;
        readonly List<(Text t, float yas, Vector2 yer)> _ucan = new List<(Text, float, Vector2)>();
        float _gor, _zipla, _ipYas; int _suru;
        static readonly string[] TemaAd = { "ÇAYIR", "ŞEHİR", "UZAY", "DENİZ", "LAV" };

        public static SerbestEkrani Kur(Varliklar v, Action bitir, Action temaDegis = null, int tema = 0)
        {
            var k = Kumanda.Kur(v, true); var e = k.gameObject.AddComponent<SerbestEkrani>(); e.Kumanda = k; e._v = v;
            Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, Vector2.one, new Vector2(-30, -20), new Vector2(270, 64));
            Hud.Altin(k.Oyun, Vector2.one, new Vector2(-244, -32), 40);
            e._para = Parca.Yazi(k.Oyun, v.buyukYazi, 50, "0", TextAnchor.MiddleLeft, Vector2.one, new Vector2(-30, -18), new Vector2(170, 68), 5);
            var ust = new Vector2(0.5f, 1f);
            var h = Parca.Resim(k.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(95, -32), new Vector2(Park.SuruTam * 38 + 208, 56)).transform;
            Parca.Yazi(h, v.buyukYazi, 23, "ARKADAŞLAR", TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(26, 0), new Vector2(170, 44), 0);
            e._dost = new Image[Park.SuruTam];
            for (int i = 0; i < Park.SuruTam; i++) e._dost[i] = Parca.Resim(h, Parca.Daire, new Color(1f, 1f, 1f, 0.20f), Parca.Orta, new Vector2((i - (Park.SuruTam - 1) * 0.5f) * 38 + 88, 0), new Vector2(30, 30));
            e._ip = Parca.Yazi(k.Oyun, v.kucukYazi, 28, "Yaratığa yaklaş, sana katılsın", TextAnchor.MiddleCenter, ust, new Vector2(0, -92), new Vector2(760, 44), 3);
            e._bitir = Parca.Dugme(k.Oyun, v.buyukYazi, "BİTİR", Ayarlar.KoyuDugme, new Vector2(0f, 1f), new Vector2(254, -30), new Vector2(128, 60), bitir);
            if (temaDegis != null)
            {
                e._temaBtn = Parca.Dugme(k.Oyun, v.buyukYazi, TemaAd[Mathf.Clamp(tema, 0, 4)], Ayarlar.KartMavi, new Vector2(0f, 1f), new Vector2(396, -30), new Vector2(140, 60), temaDegis);
                e._temaYazi = e._temaBtn.GetComponentInChildren<Text>();
            }
            return e;
        }

        public void TemaGoster(int tema) { if (_temaYazi != null) Parca.Yaz(_temaYazi, TemaAd[Mathf.Clamp(tema, 0, 4)]); }

        public void IpucuBitti() { _ipYas = Mathf.Max(_ipYas, 15f); }
        public void DostGeldi(int n) { _suru = n; _dost[n - 1].color = Ayarlar.Altin; _dost[n - 1].transform.localScale = Vector3.one * 1.8f; }
        public void Finalde() { _bitir.gameObject.SetActive(false); if (_temaBtn != null) _temaBtn.gameObject.SetActive(false); _ip.enabled = false; }

        public void Ucan(string s, Vector3 ekran, Color c)
        {
            if (ekran.z < 0.05f) return;
            var t = Parca.Yazi(Kumanda.Tuval.transform, _v.buyukYazi, 38, s, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, new Vector2(520, 56), 4);
            var kontur = t.gameObject.AddComponent<Outline>(); kontur.effectColor = new Color(0.04f, 0.06f, 0.12f, 0.88f); kontur.effectDistance = new Vector2(2f, -2f);
            t.rectTransform.pivot = Parca.Orta; t.color = c;
            float sf = Kumanda.Tuval.scaleFactor;
            var yer = new Vector2(Mathf.Clamp(ekran.x, 180f * sf, Screen.width - 180f * sf), Mathf.Clamp(ekran.y, 150f * sf, Screen.height * 0.46f));
            foreach (var u in _ucan) if (Mathf.Abs(yer.x - u.yer.x) < 150f * sf && Mathf.Abs(yer.y - u.yer.y) < 46f * sf && u.yas < 0.4f) yer.y += 46f * sf;
            _ucan.Add((t, 0f, yer));
        }

        public void Guncelle(SerbestOyun o, Girdi g, int para, bool surdu, float dt)
        {
            Kumanda.Guncelle(g, o.Depo, o.Duraklama, surdu, dt);
            if (para > Mathf.CeilToInt(_gor)) { if (_gor % 10 < 1f) _zipla = 1f; _gor = Mathf.MoveTowards(_gor, para, Mathf.Max(40f, (para - _gor) * 5f) * dt); }
            _zipla = Mathf.MoveTowards(_zipla, 0f, dt * 5f); _para.text = Mathf.CeilToInt(_gor).ToString(); _para.transform.localScale = Vector3.one * (1f + 0.12f * _zipla);
            for (int i = 0; i < _dost.Length; i++) _dost[i].transform.localScale = Vector3.one * Mathf.Lerp(_dost[i].transform.localScale.x, 1f, 1f - Mathf.Exp(-dt * 7f));
            // ipucu bir kez, sürmeye başladıktan sonra
            if (surdu) _ipYas += dt;
            var c = Color.white; c.a = Mathf.Clamp01(_ipYas * 2f - 2f) * Mathf.Clamp01((16f - _ipYas) * 1.5f) * Mathf.Clamp01(Mathf.Abs(_ipYas - 8f) * 2.5f); _ip.color = c;      // iki kısa ipucu, sırayla
            if (_ipYas > 8f) Parca.Yaz(_ip, "Yere dokun, orada çiçek açsın");
            for (int i = _ucan.Count - 1; i >= 0; i--)
            {
                var (t, yas, yer) = _ucan[i]; yas += dt; float u = yas / 0.95f;
                if (u >= 1f) { Destroy(t.gameObject); _ucan.RemoveAt(i); continue; }
                t.rectTransform.position = yer + Vector2.up * (70f * Kumanda.Tuval.scaleFactor * (1f - (1f - u) * (1f - u)));
                t.transform.localScale = Vector3.one * (1f + 0.6f * Mathf.Exp(-yas * 14f)); var r = t.color; r.a = Mathf.Clamp01((1f - u) * 3f); t.color = r;
                _ucan[i] = (t, yas, yer);
            }
        }
    }
}
