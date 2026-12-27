using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Oyuncunun arabasının ve gözünün o anki hâli.</summary>
    public struct ParkDurum { public Vector2 Araba, Robot, On; public float Yaw, Hiz; public Vector3 Kamera; }

    /// <summary>
    /// Serbest sürüşte açık zemine çıkan, arabayla değilince oynayan oyuncak. Yerden taşarak çıkar, işi bitince ya da kamera içine girmek üzereyken yere çekilir.
    /// </summary>
    public abstract class Oyuncak
    {
        protected readonly Park P;
        protected readonly Transform Kok;
        protected float Yas;
        float _bitis;
        public int AgId;
        public Vector2 Yer { get; protected set; }
        /// <summary>Bir kez dokunuldu mu: dokunulmayan uzaktaki oyuncak yenisine yer açar.</summary>
        public bool Degdi { get; protected set; }
        public bool Bitti { get; protected set; }
        /// <summary>Arabanın değmesi gereken yer (denemede oyuncu buraya sürer).</summary>
        public virtual Vector2 Hedef => Yer;

        protected Oyuncak(Park p, string ad, Vector2 yer, float yaw)
        {
            P = p; Yer = yer; Kok = new GameObject(ad).transform; Kok.SetParent(p.transform, false);
            Kok.SetPositionAndRotation(new Vector3(yer.x, 0f, yer.y), Quaternion.Euler(0f, yaw, 0f)); Kok.localScale = Vector3.one * 0.001f;
        }

        protected abstract void Ilerle(ParkDurum d, float dt);
        /// <summary>Kameraya ne kadar yakınsa o kadar çekilir (m).</summary>
        protected virtual float Uzak(ParkDurum d) => Vector2.Distance(Yer, new Vector2(d.Kamera.x, d.Kamera.z));

        /// <summary>false dönünce silinir.</summary>
        public bool Guncelle(ParkDurum d, float dt)
        {
            Yas += dt;
            if (Yas > 0.35f) Ilerle(d, dt);
            float yakin = Mathf.InverseLerp(0.20f, 0.42f, Uzak(d));
            if (yakin < 0.05f && Yas > 1f) Bitti = true;
            if (Bitti) _bitis += dt;
            float boy = Tas(Yas / 0.55f) * yakin * (1f - Mathf.Clamp01(_bitis / 0.35f)) * P.Cimen.Gor(Yer);
            Kok.localScale = Vector3.one * Mathf.Max(0.001f, boy); Boyut(boy);
            return _bitis < 0.4f;
        }
        protected virtual void Boyut(float boy) { }
        public virtual void Sil() { if (Kok != null) Object.Destroy(Kok.gameObject); }

        /// <summary>0'dan 1'e taşarak gelir.</summary>
        public static float Tas(float u) { if (u >= 1f) return 1f; u = Mathf.Max(0f, u) - 1f; return 1f + 2.4f * u * u * u + 1.4f * u * u; }
    }

    /// <summary>İpli balonlar. Araba değince patlar.</summary>
    public sealed class Balonlar : Oyuncak
    {
        static readonly Color[] Renk = { Ayarlar.Renk(0xE8412F), Ayarlar.Renk(0x29B6F6), Ayarlar.Renk(0xFFC933), Ayarlar.Renk(0xFF4B7A) };
        readonly Transform[] _b = new Transform[4]; int _kalan = 4;
        public System.Action<int, int> BalonPatladi;

        public void AgPatlat(int i)
        {
            if (i < 0 || i >= 4 || _b[i] == null) return;
            var y = _b[i].position; var c = y + Vector3.up * 0.17f; Degdi = true;
            P.E.Parca.Sac(Parcaciklar.KareBicim, 14, c, Vector3.up * 0.35f, 0.75f, Renk[i], 0.026f, 0.8f, 1.6f);
            P.E.Parca.Sac(Parcaciklar.YildizBicim, 5, c, Vector3.up * 0.2f, 0.6f, Color.white, 0.024f, 0.4f, 0.6f);
            P.E.Ses.Cal3B("pepSound" + (i % 5 + 1), y, 0.8f, 1.35f, 0.08f);
            Object.Destroy(_b[i].gameObject); _b[i] = null; _kalan--;
            if (_kalan == 0) Bitti = true;
        }

        public Balonlar(Park p, Vector2 yer, float yaw) : base(p, "Balonlar", yer, yaw)
        {
            for (int i = 0; i < 4; i++)
            {
                var t = _b[i] = new GameObject("Balon").transform; t.SetParent(Kok, false);
                t.localPosition = new Vector3((i - 1.5f) * 0.125f, 0f, i % 2 == 0 ? 0f : 0.10f);
                float h = 0.10f + 0.035f * ((i * 2) % 3);
                PistAgi.Parca(t, PrimitiveType.Cylinder, p.V, Color.white, null, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.0022f, h * 0.5f, 0.0022f)).GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.0006f);
                p.Model("balon" + (i + 1), t).localPosition = new Vector3(0f, h, 0f);
            }
        }

        protected override void Ilerle(ParkDurum d, float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_b[i] == null) continue;
                _b[i].localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f + i) * 5f, 0f, Mathf.Sin(Time.time * 2.1f + i * 2f) * 6f);
                var y = _b[i].position;
                if (Vector2.Distance(new Vector2(y.x, y.z), d.Araba) > 0.105f || d.Hiz < 0.04f) continue;
                var c = y + Vector3.up * 0.17f; Degdi = true;
                P.E.Parca.Sac(Parcaciklar.KareBicim, 14, c, Vector3.up * 0.35f, 0.75f, Renk[i], 0.026f, 0.8f, 1.6f);
                P.E.Parca.Sac(Parcaciklar.YildizBicim, 5, c, Vector3.up * 0.2f, 0.6f, Color.white, 0.024f, 0.4f, 0.6f);
                P.E.Ses.Cal3B("pepSound" + (i % 5 + 1), y, 0.8f, 1.35f, 0.08f); Titresim.Cal(Titresim.Doldu);
                Object.Destroy(_b[i].gameObject); _b[i] = null; _kalan--;
                BalonPatladi?.Invoke(AgId, i);
                P.Kazan(10, c);
                if (_kalan == 0) { Bitti = true; P.Oldu("HEPSİ PATLADI!", 20, c, 1); }
            }
        }
    }

    /// <summary>Altı bowling lobutu: araba çarpınca devrilir, devrilen yanındakini de devirir.</summary>
    public sealed class Lobutlar : Oyuncak
    {
        sealed class L { public Transform t; public Vector3 yer, eksen = Vector3.right; public Vector2 hiz; public float aci, aciHiz, yas, y, yHiz; public bool dustu; }
        readonly L[] _l = new L[6]; int _dusen; float _son;
        public System.Action<int, Vector2, Vector2> LobutVuruldu;

        public void AgVur(int idx, Vector2 yon)
        {
            if (idx < 0 || idx >= _l.Length || _l[idx].dustu) return;
            VurIc(_l[idx], yon.normalized, 0.8f, false);
        }

        public Lobutlar(Park p, Vector2 yer, float yaw) : base(p, "Lobutlar", yer, yaw)
        {
            int n = 0;
            for (int s = 0; s < 3; s++)
                for (int i = 0; i <= s; i++)
                {
                    var t = p.Model("labut", Kok); var q = new Vector3((i - s * 0.5f) * 0.10f, 0f, s * 0.088f - 0.06f);
                    t.localPosition = q; _l[n++] = new L { t = t, yer = q };
                }
        }

        protected override float Uzak(ParkDurum d) => base.Uzak(d) + 0.10f;

        void Vur(L l, Vector2 yon, float guc) => VurIc(l, yon, guc, true);
        void VurIc(L l, Vector2 yon, float guc, bool gonder)
        {
            if (l.dustu) return;
            l.dustu = true; _dusen++; _son = 0f; Degdi = true;
            yon = Quaternion.Euler(0f, 0f, Random.Range(-22f, 22f)) * yon;
            l.hiz = yon * guc; l.eksen = new Vector3(yon.y, 0f, -yon.x); l.aciHiz = 190f + 260f * guc; l.yHiz = 0.35f + 0.5f * guc;
            if (gonder) { int idx = System.Array.IndexOf(_l, l); if (idx >= 0) LobutVuruldu?.Invoke(AgId, new Vector2(idx, 0f), yon); }
            var y = Kok.TransformPoint(l.yer);
            P.E.Ses.Cal3B("impact", y, 0.42f, 1.7f, 0.14f); Titresim.Cal(Titresim.Carpisma);
            P.E.Parca.Sac(Parcaciklar.YildizBicim, 3, y + Vector3.up * 0.06f, Vector3.up * 0.3f, 0.4f, Ayarlar.Altin, 0.022f, 0.35f, 1f);
        }

        protected override void Ilerle(ParkDurum d, float dt)
        {
            var ar = Kok.InverseTransformPoint(new Vector3(d.Araba.x, 0f, d.Araba.y)); var on3 = Kok.InverseTransformDirection(new Vector3(d.On.x, 0f, d.On.y)); var on = new Vector2(on3.x, on3.z);
            foreach (var l in _l)
            {
                var f = new Vector2(l.yer.x - ar.x, l.yer.z - ar.z);
                if (!l.dustu) { if (f.magnitude < 0.10f && d.Hiz > 0.05f) Vur(l, (on + f.normalized * 0.7f).normalized, 0.45f + d.Hiz); continue; }
                l.yas += dt; l.hiz *= Mathf.Exp(-2.6f * dt); l.yer += new Vector3(l.hiz.x, 0f, l.hiz.y) * dt;
                l.yHiz -= 5f * dt; l.y += l.yHiz * dt; if (l.y < 0f) { l.y = 0f; l.yHiz = -l.yHiz * 0.35f; }
                l.aciHiz += 520f * Mathf.Sin(Mathf.Clamp(l.aci, 0f, 90f) * Mathf.Deg2Rad) * dt; l.aci += l.aciHiz * dt;
                if (l.aci > 90f) { l.aci = 90f; l.aciHiz = l.aciHiz > 60f ? -l.aciHiz * 0.28f : 0f; }
                l.t.localPosition = l.yer + Vector3.up * (l.y + 0.018f * Mathf.Sin(l.aci * Mathf.Deg2Rad)); l.t.localRotation = Quaternion.AngleAxis(l.aci, l.eksen);
                if (l.yas > 0.06f && l.yas < 0.5f)
                    foreach (var o in _l)
                    {
                        if (o.dustu) continue;
                        var a = new Vector2(o.yer.x - l.yer.x, o.yer.z - l.yer.z);
                        if (a.magnitude < 0.125f && Vector2.Dot(a.normalized, l.hiz.normalized) > 0.15f) Vur(o, (a.normalized + l.hiz.normalized).normalized, Mathf.Max(0.3f, l.hiz.magnitude * 0.85f));
                    }
            }
            if (_dusen == 0 || Bitti) return;
            if ((_son += dt) < (_dusen == 6 ? 0.55f : 1.4f)) return;
            if (_dusen == 6) P.Oldu("STRIKE!", 60, Kok.position + Vector3.up * 0.2f, 3); else P.Oldu(_dusen + " LOBUT", _dusen * 5, Kok.position + Vector3.up * 0.2f, 0);
            Bitti = true;
        }
    }

    /// <summary>Seçilen top ve kale. Araba topu iter, top biraz kaleye doğru çekilir.</summary>
    public sealed class TopKale : Oyuncak
    {
        const float R = 0.055f, Ara = 0.80f;
        readonly Transform _top, _kale, _topKok; readonly Vector2 _bas, _g; Vector2 _yer, _hiz; float _y, _yHiz, _vur, _donus, _gonderAra; bool _gol; readonly TopTuru _tur;
        public System.Action<int, Vector2, Vector2, float, float, bool> TopGuncelle;

        public void AgDurumAl(Vector2 yer, Vector2 hiz, float y, float yHiz, bool gol)
        {
            _yer = Vector2.Lerp(_yer, yer, 0.7f);
            _hiz = hiz; _y = y; _yHiz = yHiz;
            if (gol && !_gol)
            {
                _gol = true;
                var q = new Vector3(yer.x, 0.2f, yer.y);
                P.E.Ses.Cal("seyirci_cosku", 0.45f, 1f, 0.05f);
                P.Oldu("GOL!", 50, q, 3);
            }
        }

        public TopKale(Park p, Vector2 yer, float yaw) : base(p, "TopKale", yer, yaw)
        {
            _bas = _yer = yer; float a = yaw * Mathf.Deg2Rad; _g = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            _topKok = new GameObject("Top").transform; _topKok.SetParent(p.transform, false);
            _tur = TopTuru.Bul(p.TopId); _top = Top.Gorsel(p.V, _topKok, new Vector3(0f, R, 0f), R * 2f, p.TopId); Bicim.Golge(p.V, _topKok, R * 2.5f, R * 2.5f);
            _kale = p.Model("kale", Kok); _kale.localPosition = new Vector3(0f, 0f, Ara); _kale.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _topKok.position = new Vector3(yer.x, 0f, yer.y);
        }

        public override Vector2 Hedef => _yer;
        protected override float Uzak(ParkDurum d) => Vector2.Distance(_bas + _g * Ara, new Vector2(d.Kamera.x, d.Kamera.z)) - 0.12f;

        protected override void Ilerle(ParkDurum d, float dt)
        {
            _vur -= dt;
            var f = _yer - d.Araba; float u = f.magnitude; var hedef = _bas + _g * (Ara + 0.05f) - _yer;
            if (u < R + 0.085f && _vur <= 0f && d.Hiz > 0.04f && !_gol)
            {
                Degdi = true; _vur = 0.30f;
                var yon = (d.On * 0.7f + f.normalized * 0.6f).normalized;
                if (Vector2.Dot(yon, hedef.normalized) > 0.2f) yon = (yon + hedef.normalized * 0.8f).normalized;
                _hiz = yon * Mathf.Clamp(0.55f + d.Hiz * 1.9f, 0.7f, 1.5f); _yHiz = 0.75f;
                var q = new Vector3(_yer.x, R, _yer.y); P.E.Ses.Cal3B("top_vur", q, 0.8f, 1f, 0.06f); Titresim.Cal(Titresim.Atis);
                P.E.Parca.Sac(Parcaciklar.YildizBicim, 6, q, Vector3.up * 0.2f, 0.5f, _tur.Iz, 0.024f, 0.35f, 0.8f);
                TopGuncelle?.Invoke(AgId, _yer, _hiz, _y, _yHiz, _gol);
            }
            _hiz *= Mathf.Exp(-(_gol ? 5f : 0.75f) * dt); var yeni = _yer + _hiz * dt;
            if (P.Zemin(yeni) < 0) { _hiz *= -0.6f; yeni = _yer; }
            if (_y <= 0f && _yHiz <= 0f) _y = _yHiz = 0f;
            else { _yHiz -= 5f * dt; _y += _yHiz * dt; if (_y <= 0f) { _y = 0f; _yHiz = _yHiz < -0.35f ? -_yHiz * (_tur.Sekis - 0.05f) : 0f; if (_yHiz > 0f) P.E.Ses.Cal3B("top_sek", new Vector3(_yer.x, R, _yer.y), 0.3f, 1f, 0.08f); } }
            var k0 = yeni - (_bas + _g * Ara); float z = Vector2.Dot(k0, _g), x = Vector2.Dot(k0, new Vector2(_g.y, -_g.x));
            if (!_gol && z > 0.02f && z < 0.20f && Mathf.Abs(x) < 0.255f && Vector2.Dot(_hiz, _g) > 0f && _y < 0.22f)
            {
                _gol = true; var q = new Vector3(yeni.x, 0.2f, yeni.y); P.E.Ses.Cal("seyirci_cosku", 0.45f, 1f, 0.05f); P.Oldu("GOL!", 50, q, 3);
                TopGuncelle?.Invoke(AgId, yeni, _hiz, _y, _yHiz, true);
            }
            if (_hiz.sqrMagnitude > 0.002f && (_gonderAra -= dt) <= 0f)
            {
                _gonderAra = 0.08f;
                TopGuncelle?.Invoke(AgId, yeni, _hiz, _y, _yHiz, _gol);
            }
            if (_gol && z > 0.12f) { yeni -= _g * (z - 0.12f); _hiz *= 0.2f; }
            if (_gol && (_donus += dt) > 1.5f) Bitti = true;
            var git = yeni - _yer; _yer = yeni;
            if (git.sqrMagnitude > 1e-9f) _top.Rotate(new Vector3(git.y, 0f, -git.x).normalized, git.magnitude / R * Mathf.Rad2Deg, Space.World);
            _top.localPosition = new Vector3(0f, R + _y, 0f); _topKok.position = new Vector3(_yer.x, 0f, _yer.y);
            // kaçan top yerine döner
            if (!_gol && _hiz.magnitude < 0.05f && (z > 0.1f || Vector2.Distance(_yer, _bas) > 0.55f) && Vector2.Distance(_yer, d.Araba) > 0.35f && (_donus += dt) > 1.2f) { _yer = _bas; _hiz = Vector2.zero; _yHiz = 0.6f; _donus = 0f; }
        }

        protected override void Boyut(float boy)
        {
            // kale çekilse de kameranın üstünden geçmediği sürece top yerinde kalır
            var k = Camera.main.transform.position; float u = Mathf.InverseLerp(0.16f, 0.34f, Vector2.Distance(_yer, new Vector2(k.x, k.z)));
            _topKok.localScale = Vector3.one * Mathf.Max(0.001f, Mathf.Min(Bitti ? boy : Tas(Yas / 0.55f), u) * P.Cimen.Gor(_yer));
        }
        public override void Sil() { base.Sil(); if (_topKok != null) Object.Destroy(_topKok.gameObject); }
    }

    /// <summary>Rampa: robot düz gider, araba üstünden takla atarak uçar. Araba yaklaşana kadar rampa ona doğru döner, hep ağzından girilir.</summary>
    public sealed class Rampa : Oyuncak
    {
        const float Boy = 0.30f, H = 0.071f, Ucma = 0.85f;
        float _yaw, _uc = -1f; bool _ustunde;

        public Rampa(Park p, Vector2 yer, float yaw) : base(p, "Rampa", yer, yaw) { _yaw = yaw; p.Model("rampa", Kok).localRotation = Quaternion.Euler(0f, 180f, 0f); }

        protected override float Uzak(ParkDurum d) => Vector2.Distance(Yer, new Vector2(d.Kamera.x, d.Kamera.z)) + 0.12f;      // yerde ve alçak: araba uçana kadar tam boy kalır

        protected override void Ilerle(ParkDurum d, float dt)
        {
            var f = Yer - d.Araba; float u = f.magnitude;
            if (u > 0.40f && !_ustunde && !Bitti) { _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg, 50f * dt); Kok.rotation = Quaternion.Euler(0f, _yaw, 0f); }
            var q = Quaternion.Euler(0f, -_yaw, 0f) * new Vector3(-f.x, 0f, -f.y);
            if (_uc >= 0f)      // havada
            {
                _uc += dt; float t = Mathf.Clamp01(_uc / Ucma), don = t * t * (3f - 2f * t);
                P.Araba.Ucus = Mathf.Lerp(H, 0f, t) + 0.75f * t * (1f - t); P.Araba.UcusDon = -360f * don;
                if (t < 1f) return;
                P.Araba.Ucus = 0f; P.Araba.UcusDon = 0f; _uc = -1f; Bitti = true;
                P.Araba.VurguEzil(-0.28f); var y = new Vector3(d.Araba.x, 0.02f, d.Araba.y);
                P.E.Parca.Sac(Parcaciklar.Daire, 14, y, Vector3.up * 0.08f, 0.5f, new Color(1f, 1f, 1f, 0.8f), 0.045f, 0.45f, 0f);
                P.E.Ses.Cal("impact", 0.4f, 0.9f, 0.05f); P.Oldu("HOPPA!", 25, y + Vector3.up * 0.2f, 0); return;
            }
            bool ic = Mathf.Abs(q.x) < 0.15f && Mathf.Abs(q.z) < Boy * 0.5f + 0.02f && !Bitti;
            float v = Mathf.Clamp01(q.z / Boy + 0.5f);
            if (ic) { Degdi = _ustunde = true; P.Araba.Ucus = Mathf.MoveTowards(P.Araba.Ucus, 0.004f + H * Mathf.Pow(v, 1.6f), dt * 0.9f); P.Araba.UcusDon = -Mathf.Atan(H / Boy * 1.6f * Mathf.Pow(v, 0.6f)) * Mathf.Rad2Deg; }
            if (_ustunde && v > 0.90f && Mathf.Abs(Mathf.DeltaAngle(d.Yaw, _yaw)) < 60f && d.Hiz > 0.08f)
            {
                _uc = 0f; P.Araba.VurguEzil(0.3f); P.Araba.SurucuTepki("Jump", 0.9f);
                P.E.Ses.Cal("phaserUp3", 0.45f, 1.2f, 0.04f); P.E.Ses.Cal("maskot_sevin", 0.35f, 1.1f, 0.1f); Titresim.Cal(Titresim.Halka);
            }
            else if (_ustunde && !ic) { _ustunde = false; P.Araba.UcusDon = 0f; P.Araba.Ucus = 0f; }
        }

        public override void Sil() { base.Sil(); if (_uc >= 0f || _ustunde) { P.Araba.Ucus = 0f; P.Araba.UcusDon = 0f; } }
    }

    /// <summary>Hafif kıvrılan sekiz altınlık yol.</summary>
    public sealed class AltinYolu : Oyuncak
    {
        const int Say = 8;
        static Mesh _m;
        readonly Transform[] _a = new Transform[Say]; int _kalan = Say;

        public AltinYolu(Park p, Vector2 yer, float yaw) : base(p, "AltinYolu", yer, yaw)
        {
            const float r = 0.034f, h = r * 0.22f; float kivrim = Random.value < 0.5f ? -1f : 1f;
            if (_m == null) _m = Bicim.Dondur(new[] { new Vector2(0, -h * 0.6f), new Vector2(r * 0.72f, -h * 0.6f), new Vector2(r * 0.8f, -h), new Vector2(r * 0.94f, -h), new Vector2(r, -h * 0.4f), new Vector2(r, h * 0.4f), new Vector2(r * 0.94f, h), new Vector2(r * 0.8f, h), new Vector2(r * 0.72f, h * 0.6f), new Vector2(0, h * 0.6f) }, 24);
            for (int i = 0; i < Say; i++) { float u = i / (Say - 1f); _a[i] = Bicim.Nesne("Altin", Kok, _m, p.AltinMat).transform; _a[i].localPosition = new Vector3(kivrim * 0.26f * Mathf.Sin(u * Mathf.PI * 0.9f), 0f, u * 1.15f); }
        }

        public override Vector2 Hedef { get { foreach (var a in _a) if (a != null) return new Vector2(a.position.x, a.position.z); return Yer; } }
        protected override float Uzak(ParkDurum d) => 9f;      // altınlar tek tek toplanır, kalan kameraya yaklaşınca küçülür

        protected override void Ilerle(ParkDurum d, float dt)
        {
            float enUzak = 0f;
            for (int i = 0; i < Say; i++)
            {
                if (_a[i] == null) continue;
                var q = _a[i].localPosition; q.y = 0.062f + 0.014f * Mathf.Sin(Time.time * 4f - i * 0.6f); _a[i].localPosition = q; _a[i].localRotation = Quaternion.Euler(0f, Time.time * 150f + i * 25f, 0f) * Quaternion.Euler(90f, 0f, 0f);
                var y = _a[i].position; float ku = Vector2.Distance(new Vector2(y.x, y.z), new Vector2(d.Kamera.x, d.Kamera.z)); enUzak = Mathf.Max(enUzak, Vector2.Dot(new Vector2(y.x, y.z) - d.Robot, d.On));
                _a[i].localScale = Vector3.one * Mathf.Max(0.001f, Mathf.InverseLerp(0.12f, 0.30f, ku));
                if (Vector2.Distance(new Vector2(y.x, y.z), d.Araba) > 0.115f) continue;
                Degdi = true; P.E.Ver(Olay.Altin, y); P.Kazan(5, y, false); Object.Destroy(_a[i].gameObject); _a[i] = null; _kalan--;
                if (_kalan == 0) { Bitti = true; P.Oldu("HEPSİNİ TOPLADIN!", 20, y + Vector3.up * 0.1f, 1); }
            }
            if (Degdi && enUzak < -0.1f) Bitti = true;      // geçip gitti
        }
    }

    /// <summary>Sürpriz kutusu: araba değince açılır, içinden her seferinde başka bir şey çıkar.</summary>
    public sealed class SurprizKutu : Oyuncak
    {
        readonly Transform _k; readonly List<(Transform t, Vector3 hiz)> _cikan = new List<(Transform, Vector3)>(); float _acik = -1f; static int _son = -1;

        public SurprizKutu(Park p, Vector2 yer, float yaw) : base(p, "SurprizKutu", yer, yaw)
        {
            _k = PistNesneleri.KutuKur(p.V, Kok, 0.12f); Bicim.Golge(p.V, Kok, 0.14f, 0.14f);
        }

        protected override void Ilerle(ParkDurum d, float dt)
        {
            if (_acik < 0f)
            {
                _k.localPosition = new Vector3(0f, 0.10f + 0.012f * Mathf.Sin(Time.time * 2.6f), 0f); var f = d.Kamera - Kok.position;
                _k.rotation = Quaternion.Euler(-10f, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg + 28f * Mathf.Sin(Time.time * 1.2f), 0f);
                if (Vector2.Distance(Yer, d.Araba) < 0.15f) Ac(); return;
            }
            _acik += dt; _k.localScale = Vector3.one * Mathf.Max(0.0001f, 0.12f * (1f - Mathf.Clamp01(_acik / 0.12f)));
            for (int i = 0; i < _cikan.Count; i++) { var (t, h) = _cikan[i]; h.x += 0.25f * Mathf.Sin(Time.time * 2f + i * 1.7f) * dt; t.localPosition += h * dt; _cikan[i] = (t, h); t.localScale = Vector3.one * (Mathf.Clamp01(_acik * 4f) * Mathf.Clamp01((3f - _acik) * 2f) + 0.001f); }
            if (_acik > 3f) Bitti = true;
        }
        protected override float Uzak(ParkDurum d) => _acik >= 0f ? 9f : base.Uzak(d);      // açıldıktan sonra balonlar yanından geçerken kaybolmaz

        void Ac()
        {
            _acik = 0f; Degdi = true; var y = Kok.position + Vector3.up * 0.12f; P.E.Ver(Olay.Kutu, y);
            int n; do n = Random.Range(0, 4); while (n == _son); _son = n;
            if (n == 0) P.Oldu("HAVAİ FİŞEK!", 25, y, 6);
            else if (n == 1) { for (int i = 0; i < 3; i++) P.E.Parca.Sac(Parcaciklar.Daire, 14, y, Vector3.up * (0.7f + 0.25f * i), 0.55f, i == 1 ? Ayarlar.Renk(0xFFF099) : Ayarlar.Altin, 0.042f, 1.3f, 1.6f); P.Oldu("ALTIN PATLAMASI!", 75, y, 1); }
            else if (n == 2) { P.HepsiSevin(5f); P.E.Parca.Sac(Parcaciklar.NotaBicim, 18, y, Vector3.up * 0.35f, 0.4f, Ayarlar.Renk(0xFF7AD9), 0.045f, 1.8f, 0f); P.E.Ses.Cal("maskot_sevin", 0.5f, 1.05f, 0.05f); P.Oldu("DANS ZAMANI!", 30, y, 2); }
            else
            {
                for (int i = 0; i < 10; i++) { var t = P.Model("balon" + (1 + i % 4), Kok); t.localPosition = new Vector3(Random.Range(-0.16f, 0.16f), 0.05f, Random.Range(-0.12f, 0.12f)); t.localScale = Vector3.one * 0.001f; _cikan.Add((t, new Vector3(Random.Range(-0.05f, 0.05f), Random.Range(0.26f, 0.48f), Random.Range(-0.05f, 0.05f)))); }
                P.Oldu("BALONLAR!", 35, y, 1);
            }
        }
    }
}
