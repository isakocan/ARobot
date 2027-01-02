using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HizliOyun
{
    /// <summary>Son dünyanın dostu: şehirde helikopter, uzayda uçan daire önden gidip yola altın atar. Lavda ve denizde yerden dost bir dev çıkar.</summary>
    public sealed class DunyaYildizi
    {
        const float UcanSure = 13f, DevBoy = 0.62f;
        readonly Varliklar _v; readonly SonDunya _d; readonly YarisOyunu _y; readonly Pist _p; readonly Cayir _c; readonly Efekt _e; readonly Transform _kok; readonly Func<List<IsaretYeri>> _isaret; readonly List<Material> _mat = new List<Material>();

        public DunyaYildizi(Varliklar v, SonDunya d, YarisOyunu y, Pist p, Cayir c, Efekt e, Func<List<IsaretYeri>> isaret, Transform ust) { _v = v; _d = d; _y = y; _p = p; _c = c; _e = e; _isaret = isaret; _kok = new GameObject("DunyaYildizi").transform; _kok.SetParent(ust, false); }

        public void Guncelle(Camera kam, float dt)
        {
            if (_y.Duraklama != null) return;
            if (_d.Tur == DunyaTuru.Sehir || _d.Tur == DunyaTuru.Uzay) { if (_d.Yas > 2.2f) Ucan(dt); } else if (_d.Yas > 1.6f) Dev(kam, dt);
        }

        T Al<T>(T m) where T : Material { _mat.Add(m); return m; }
        Material Boya(Color c, float yansi, float isik = 0f) => Al(DunyaOrtak.Boya(c, yansi, isik));

        // ---------------------------------------------------------------- helikopter ve uçan daire
        Transform _ucan, _pervane, _leke; float _t, _at, _yan, _son; int _say;

        Transform HeliKur()
        {
            var g = new GameObject("Helikopter").transform; g.SetParent(_kok, false); Material boya = Boya(new Color(0.07f, 0.09f, 0.16f), 0.5f), cam = Boya(new Color(0.03f, 0.05f, 0.08f), 0.95f), koyu = Boya(new Color(0.10f, 0.10f, 0.11f), 0.2f), neon = Boya(new Color(1f, 0.20f, 0.72f), 0f, 1.6f), mavi = Boya(new Color(0.10f, 0.85f, 1f), 0f, 1.6f);
            var y = new Yapi(); Mesh kup = DunyaOrtak.Kup, top = DunyaOrtak.Top; void P(Mesh m, Material x, Vector3 yer, Vector3 o, Vector3 d = default) => y.Ekle(m, x, yer, o, Quaternion.Euler(d));
            P(top, boya, Vector3.zero, new Vector3(0.105f, 0.100f, 0.185f)); P(top, cam, new Vector3(0f, 0.008f, 0.040f), new Vector3(0.098f, 0.088f, 0.125f)); P(Bicim.Dondur(new[] { new Vector2(0.030f, 0f), new Vector2(0.020f, 0.06f), new Vector2(0.009f, 0.20f), new Vector2(0.001f, 0.205f) }, 14), boya, new Vector3(0f, 0.016f, -0.055f), Vector3.one, new Vector3(-90f, 0f, 0f));
            P(kup, boya, new Vector3(0f, 0.045f, -0.245f), new Vector3(0.006f, 0.062f, 0.032f), new Vector3(-22f, 0f, 0f)); P(kup, boya, new Vector3(0f, 0.018f, -0.225f), new Vector3(0.075f, 0.004f, 0.022f)); P(kup, neon, new Vector3(0f, 0.077f, -0.258f), new Vector3(0.008f, 0.006f, 0.010f)); P(kup, koyu, new Vector3(0f, 0.058f, 0f), new Vector3(0.014f, 0.030f, 0.014f));
            for (int k = -1; k <= 1; k += 2) { P(kup, koyu, new Vector3(k * 0.050f, -0.070f, 0.005f), new Vector3(0.007f, 0.007f, 0.170f)); P(kup, koyu, new Vector3(k * 0.044f, -0.055f, 0.045f), new Vector3(0.005f, 0.034f, 0.005f), new Vector3(0f, 0f, k * 18f)); P(kup, koyu, new Vector3(k * 0.044f, -0.055f, -0.035f), new Vector3(0.005f, 0.034f, 0.005f), new Vector3(0f, 0f, k * 18f)); P(kup, k < 0 ? neon : mavi, new Vector3(k * 0.052f, 0.000f, -0.020f), new Vector3(0.004f, 0.007f, 0.070f)); }
            y.Bitir("Govde", g); var pe = new Yapi(); for (int i = 0; i < 2; i++) pe.Ekle(kup, koyu, Vector3.zero, new Vector3(0.37f, 0.003f, 0.015f), Quaternion.Euler(0f, i * 90f, 0f)); _pervane = pe.Bitir("Pervane", g).transform; _pervane.localPosition = new Vector3(0f, 0.074f, 0f); return g;
        }

        Transform DaireKur()
        {
            var g = new GameObject("UcanDaire").transform; g.SetParent(_kok, false);
            Bicim.Nesne("Tabak", g, Bicim.Dondur(new[] { new Vector2(0.001f, -0.030f), new Vector2(0.045f, -0.028f), new Vector2(0.110f, -0.012f), new Vector2(0.150f, 0.002f), new Vector2(0.148f, 0.008f), new Vector2(0.090f, 0.026f), new Vector2(0.062f, 0.032f), new Vector2(0.001f, 0.033f) }, 36), Boya(new Color(0.62f, 0.66f, 0.74f), 0.7f));
            var yolcu = YaratikModeli.Kur(_v, "Alien", g, 0.075f); yolcu.transform.localPosition = new Vector3(0f, 0.022f, 0f); yolcu.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); yolcu.Oynat("Dance");
            var km = Al(new Material(_v.parcacik) { renderQueue = 2998 }); km.SetColor("_Renk", new Color(0.55f, 0.95f, 1f, 0.28f)); Bicim.Nesne("Kubbe", g, Bicim.Dondur(new[] { new Vector2(0.060f, 0f), new Vector2(0.058f, 0.028f), new Vector2(0.044f, 0.056f), new Vector2(0.022f, 0.071f), new Vector2(0.001f, 0.075f) }, 24), km).transform.localPosition = Vector3.up * 0.030f;
            var y = new Yapi(); for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5f; y.Ekle(DunyaOrtak.Top, Boya(Color.HSVToRGB(i / 10f, 0.75f, 1f), 0f, 1.6f), new Vector3(Mathf.Sin(a) * 0.137f, 0.010f, Mathf.Cos(a) * 0.137f), Vector3.one * 0.019f); } _pervane = y.Bitir("Isiklar", g).transform; return g;
        }

        void Ucan(float dt)
        {
            bool heli = _d.Tur == DunyaTuru.Sehir; _t += dt; if (_t > UcanSure + 2f) { if (_ucan != null && _ucan.gameObject.activeSelf) { _ucan.gameObject.SetActive(false); _leke.gameObject.SetActive(false); } return; }
            if (_ucan == null)
            {
                _ucan = heli ? HeliKur() : DaireKur(); var hm = Al(new Material(_v.dunyaAlev)); hm.SetFloat("_Tit", 0f); hm.SetFloat("_Guc", 0.42f); hm.SetColor("_Ic", heli ? new Color(0.85f, 0.93f, 1f) : new Color(0.55f, 1f, 0.75f)); hm.SetColor("_Renk", heli ? new Color(0.55f, 0.75f, 1f) : new Color(0.25f, 1f, 0.6f));
                var h = Bicim.Nesne("Huzme", _ucan, Bicim.Dondur(new[] { new Vector2(0.05f, 0f), new Vector2(0.24f, 0.5f), new Vector2(0.42f, 1f) }, 28), hm).transform; h.localRotation = Quaternion.Euler(180f, 0f, 0f); h.localScale = new Vector3(0.42f, 0.46f, 0.42f); h.localPosition = new Vector3(0f, -0.04f, 0f);
                _leke = Bicim.Nesne("HuzmeYer", _kok, Bicim.Kare(), Al(DunyaOrtak.Isilti(heli ? new Color(0.85f, 0.93f, 1f) : new Color(0.4f, 1f, 0.7f), 0.55f, 2995))).transform;
            }
            float gir = Mathf.SmoothStep(0f, 1f, _t / 1.8f), cik = Mathf.Clamp01((_t - UcanSure) / 2f); cik *= cik; float s = _y.Oyuncu.S + 1.10f + 0.16f * Mathf.Sin(_t * 0.7f) + 2.6f * cik, yan = 0.17f * Mathf.Sin(_t * 1.05f), y = 0.44f + 0.018f * Mathf.Sin(_t * 2.3f) + (1f - gir) * 1.1f + cik * 1.5f;
            var p = _p.Yer(s, yan + (1f - gir) * 0.9f); float dh = (yan - _yan) / Mathf.Max(dt, 0.001f), yw = _p.YawS(s); _yan = yan; _ucan.position = Vector3.Lerp(_ucan.position, new Vector3(p.x, y, p.y), _t < 0.1f ? 1f : 1f - Mathf.Exp(-dt * 7f));
            _ucan.rotation = Quaternion.Slerp(_ucan.rotation, heli ? Quaternion.Euler(9f, yw + dh * 20f, -dh * 70f) : Quaternion.Euler(4f * Mathf.Sin(_t * 1.7f), yw, -dh * 60f), 1f - Mathf.Exp(-dt * 5f)); _pervane.Rotate(0f, dt * (heli ? 1900f : 90f), 0f, Space.Self);
            _leke.position = new Vector3(_ucan.position.x, 0.0062f, _ucan.position.z); _leke.localScale = Vector3.one * 0.48f * gir * (1f - cik);
            if (_t > 2f && _t < UcanSure && (_at -= dt) <= 0f && s > _son + 0.17f) { _at = 0.2f; _son = s; if (_say++ % 7 < 5) _y.AltinAt(s, _say / 7 % 2 == 0 ? -1 : 1, 0f); }
        }

        // ---------------------------------------------------------------- dost dev
        YaratikModeli _dev; Transform _halka, _dalga; Material _halkaMat, _dalgaMat; Texture2D _doku; int _hal; float _devT, _ara, _devAt; Vector2 _yer;

        /// <summary>İlerideki virajın dışında, yoldan ve işaretten uzak, birkaç saniye boyunca karşıdan görünecek açık yer.</summary>
        bool YerBul(out Vector2 iyi)
        {
            iyi = default; int en = 5; float s = _y.Oyuncu.S; var l = _c.Ekili;
            for (int i = 0; i < 90 && l.Count > 0; i++)
            {
                var q = l[Random.Range(0, l.Count)]; if (_c.UzTam(q) < 0.66f || !_c.Acik(q, 0.24f) || _c.Gor(q) < 0.9f) continue; bool yakin = false; foreach (var x in _isaret()) yakin |= Vector2.Distance(new Vector2(x.x, x.z), q) < 0.45f; if (yakin) continue; int p = 0;
                for (int k = 0; k < 14; k++) { float sk = s - Ayarlar.ArabaIleri + k * 0.2f; var f = q - _p.Yer(sk, 0f); float u = f.magnitude, a = Mathf.Abs(Mathf.DeltaAngle(_p.YawS(sk + 0.25f), Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg)); if (u > 1.35f && u < 3.3f && a < 30f) p += k < 4 ? 2 : 1; else if (k < 3) p -= 4; }
                if (p > en) { en = p; iyi = q; }
            }
            return en > 5;
        }

        void Dev(Camera kam, float dt)
        {
            bool lav = _d.Tur == DunyaTuru.Lav; var renk = lav ? new Color(1f, 0.45f, 0.08f) : new Color(0.85f, 1f, 1f); _devT += dt; Vector3 V(float y) => new Vector3(_yer.x, y, _yer.y); void Sac(int n, float hiz, float sac, Color c, float boy) => _e.Parca.Sac(Parcaciklar.Daire, n, V(0.02f), Vector3.up * hiz, sac, c, boy, 0.9f, 1.6f);
            if (_dev == null)
            {
                _dev = YaratikModeli.Kur(_v, lav ? "Demon" : "Cthulhu", _kok, DevBoy); foreach (var r in _dev.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0045f); _doku = DunyaOrtak.Halka();
                _halkaMat = Al(DunyaOrtak.Isilti(lav ? new Color(1f, 0.75f, 0.25f) : new Color(0.92f, 1f, 1f), 0.95f, 2979)); _dalgaMat = Al(DunyaOrtak.Isilti(renk, 0.5f, 2978)); _halkaMat.SetTexture("_BaseMap", _doku); _dalgaMat.SetTexture("_BaseMap", _doku);
                _halka = Bicim.Nesne("DevHalka", _kok, Bicim.Kare(), _halkaMat).transform; _dalga = Bicim.Nesne("DevDalga", _kok, Bicim.Kare(), _dalgaMat).transform; Goster(false);
            }
            if (_hal == 0)
            {
                if ((_ara -= dt) > 0f || _y.Durum != YarisDurumu.Yaris) return; _ara = 0.25f; if (!YerBul(out _yer)) return;
                _hal = 1; _devT = 0f; _devAt = 0.9f; Goster(true); _dev.Oynat("Jump"); _e.Ses.Cal("impact", 0.55f, 0.50f); _e.Ses.Cal("maskot_sevin", 0.45f, 0.70f); Sac(26, 0.8f, 0.55f, _d.Renk1, 0.055f); Sac(14, 1.0f, 0.5f, _d.Renk2, 0.04f);
            }
            var f = new Vector2(kam.transform.position.x, kam.transform.position.z) - _yer; float u = f.magnitude, aci = Mathf.Abs(Mathf.DeltaAngle(kam.transform.eulerAngles.y, Mathf.Atan2(-f.x, -f.y) * Mathf.Rad2Deg));
            if (_hal == 1 && _devT > 1.0f && (u < 1.22f || aci > 55f || _c.Gor(_yer) < 0.5f)) { _hal = 2; _devT = 0f; _dev.Oynat("Jump"); Sac(18, 0.7f, 0.45f, _d.Renk1, 0.05f); }      // yaklaşınca dalar, ekranı kapatmaz
            const float bat = DevBoy * 0.20f; if (Random.value < dt * 9f) _e.Parca.Sac(Parcaciklar.Daire, 1, V(0.01f) + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * DevBoy * 0.34f, Vector3.up * 0.35f, 0.10f, Random.value < 0.5f ? _d.Renk1 : _d.Renk2, 0.022f, 0.8f, 0.9f);
            float hb = DevBoy * 1.18f * (_hal == 1 ? DunyaOrtak.Tasan(_devT / 0.5f) : Mathf.Clamp01(1f - _devT / 0.45f)), da = Mathf.Repeat(Time.time * 0.55f, 1f); _halka.position = V(0.006f); _halka.localScale = Vector3.one * hb * (1f + 0.03f * Mathf.Sin(Time.time * 3.1f)); _halka.Rotate(0f, dt * 14f, 0f); _dalga.position = V(0.005f); _dalga.localScale = Vector3.one * hb * (1f + 0.75f * da); renk.a = 0.55f * (1f - da); _dalgaMat.SetColor("_Renk", renk);
            if (_hal == 2 && _devT > 0.45f) { _hal = 0; _ara = 0.6f; Goster(false); return; }
            _dev.transform.SetPositionAndRotation(V(_hal == 1 ? Mathf.LerpUnclamped(-DevBoy * 1.05f, -bat, DunyaOrtak.Tasan(_devT / 0.75f)) : Mathf.Lerp(-bat, -DevBoy * 1.1f, Mathf.Pow(_devT / 0.45f, 2f))), Quaternion.Euler(0f, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg, 0f));
            if (_hal == 1 && _devT > 0.9f) _dev.Oynat(_y.NitroAcik ? "Yes" : _y.Durum == YarisDurumu.Bitti || Mathf.Repeat(_devT, 4f) < 2f ? "Dance" : "Idle");
            if (_hal == 1 && _devAt > 0f && (_devAt -= dt) <= 0f) for (int k = 0; k < 7; k++) _y.AltinAt(_y.Oyuncu.S + 0.75f + k * 0.19f, k / 3 % 2 == 0 ? -1 : 1, k * 0.10f);
        }
        void Goster(bool g) { _dev.gameObject.SetActive(g); _halka.gameObject.SetActive(g); _dalga.gameObject.SetActive(g); }

        public void Sil() { foreach (var m in _mat) UnityEngine.Object.Destroy(m); if (_doku != null) UnityEngine.Object.Destroy(_doku); }
    }
}
