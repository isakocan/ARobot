using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace HizliOyun
{
    /// <summary>
    /// Serbest sürüşün dünyası: robot gezdikçe odanın açık zemini çimene döner, içinden çiçek, çalı ve ağaç çıkar, önüne oyuncaklar gelir, bulunan yaratıklar arabaya katılıp yanında koşar.
    /// Çıkan hiçbir şey kendiliğinden kaybolmaz, yalnız çok uzakta ve görülmeyen oyuncak yer değiştirir. Hepsi açık bilinen zemine konur, işaretlerden uzak durur.
    /// </summary>
    public sealed class Park : MonoBehaviour
    {
        public const int SuruTam = 6;
        const int BitkiEnCok = 84;
        const float YayRobot = 0.26f, DostBoy = 0.100f;

        sealed class Bitki { public Transform t; public Vector2 yer; public float yas, boy, ez, ezHiz, yaw, r, faz; public Vector2 yon; public bool buyuk, cekil, degdi; }
        sealed class Dost { public string ad; public YaratikModeli m; public Transform kok; public Vector2 yer; public float yaw, yas, y, yHiz, sevinc, faz; public int slot = -1; }
        sealed class Kelebek { public Transform kok, sol, sag; public Vector3 yer, hedef; public float ara, faz; }
        static readonly Vector2[] Slot = { new Vector2(-0.32f, 0.78f), new Vector2(0.32f, 0.78f), new Vector2(-0.58f, 1.00f), new Vector2(0.58f, 1.00f), new Vector2(-0.30f, 1.22f), new Vector2(0.30f, 1.22f) };
        static readonly string[] DostAd = { "Panda", "Chicken", "Pig", "Penguin", "Mushroom", "Crab", "Cactus", "Alien", "Yeti", "Deer" };

        public string TopId { get; private set; }
        public Varliklar V { get; private set; }
        public Efekt E { get; private set; }
        public Govde Araba { get; private set; }
        public Cimen Cimen { get; private set; }
        public Material AltinMat { get; private set; }
        /// <summary>Zemin: 1 açık, -1 dolu, 0 bilinmiyor.</summary>
        public Func<Vector2, int> Zemin { get; private set; }
        public Func<List<IsaretYeri>> Isaretler;
        /// <summary>Kazanılan para ve yeri. Yazı boşsa yalnız para uçar. Son sayı havai fişek adedi.</summary>
        public Action<int, Vector3, string, int> Kazandi;
        public Action<int> DostKatildi;
        public int Suru { get; private set; }
        public int OyuncakSayisi => _oyuncak.Count;
        public int BitkiSayisi => _bitki.Count;
        public bool AgMisafir;
        public int Tema { get; private set; }
        public event Action<int, int, Vector2, float> OyuncakCikti;      // id, tur, yer, yaw
        public event Action<int, int, float, float, float, float> ParkOlayi;      // id, tur(1 balon,2 lobut,3 cicek), x, z, vx, vz
        public event Action<int, Vector2, Vector2, float, float, bool> TopHareket;
        int _sonOyuncakId = 1;
        GameObject _temaZemin; Material _temaMat; Vector2 _orta;

        public void TemaAyarla(int tema, Camera kam = null)
        {
            Tema = ((tema % 5) + 5) % 5;
            if (Tema == 0)
            {
                if (_temaZemin != null) _temaZemin.SetActive(false);
                SonDunya.Sifirla();
                if (kam != null) kam.backgroundColor = Ayarlar.Renk(0xC9CDD3);
                return;
            }
            var tur = (DunyaTuru)(Tema - 1);
            if (_temaMat != null) Destroy(_temaMat);
            _temaMat = new Material(V.dunyaZemin) { renderQueue = 2971 };
            if (tur != DunyaTuru.Sehir) _temaMat.EnableKeyword(tur == DunyaTuru.Lav ? "LAV" : tur == DunyaTuru.Uzay ? "UZAY" : "DENIZ");
            if (_temaZemin == null)
            {
                _temaZemin = Bicim.Nesne("TemaZemin", transform, Bicim.Kare(), _temaMat);
                _temaZemin.transform.position = new Vector3(_orta.x, 0.0014f, _orta.y);
                _temaZemin.transform.localScale = new Vector3(Cimen.N * Cimen.Hucre, 1f, Cimen.N * Cimen.Hucre);
            }
            else { _temaZemin.GetComponent<Renderer>().sharedMaterial = _temaMat; _temaZemin.SetActive(true); }
            Shader.SetGlobalVector("_DunyaGecis", new Vector4(_orta.x, _orta.y, 99f, 1f));
            Shader.SetGlobalFloat("_DunyaYas", 5f);
            Shader.SetGlobalFloat("_DunyaYolTuru", tur == DunyaTuru.Uzay ? 1f : tur == DunyaTuru.Sehir ? 2f : 0f);
            if (kam != null) kam.backgroundColor = tur == DunyaTuru.Lav ? new Color(0.18f, 0.07f, 0.04f) : tur == DunyaTuru.Uzay ? new Color(0.04f, 0.04f, 0.12f) : tur == DunyaTuru.Deniz ? new Color(0.05f, 0.18f, 0.28f) : new Color(0.08f, 0.07f, 0.16f);
        }

        public void AgOyuncakEkle(int id, int tur, Vector2 yer, float yaw)
        {
            if (_oyuncak.Exists(x => x.AgId == id)) return;
            Oyuncak o = OyuncakKur(tur, yer, yaw);
            o.AgId = id;
            _oyuncak.Add(o);
            E.Ses.Cal3B("highUp", new Vector3(yer.x, 0f, yer.y), 0.30f, 1.15f, 0.08f);
        }

        Oyuncak OyuncakKur(int tur, Vector2 q, float a)
        {
            Oyuncak o = tur == 0 ? new AltinYolu(this, q, a) : tur == 1 ? new Balonlar(this, q, a) : tur == 2 ? new Lobutlar(this, q, a) : tur == 3 ? new TopKale(this, q, a) : tur == 4 ? new Rampa(this, q, a) : (Oyuncak)new SurprizKutu(this, q, a);
            if (o is Balonlar bal) bal.BalonPatladi += (id, i) => ParkOlayi?.Invoke(id, 1, i, 0f, 0f, 0f);
            else if (o is Lobutlar lob) lob.LobutVuruldu += (id, idx, yon) => ParkOlayi?.Invoke(id, 2, idx.x, 0f, yon.x, yon.y);
            else if (o is TopKale tk) tk.TopGuncelle += (id, y, h, yy, yh, g) => TopHareket?.Invoke(id, y, h, yy, yh, g);
            return o;
        }

        public void AgParkOlayAl(int id, int tur, float x, float z, float vx, float vz)
        {
            if (tur == 1) { var o = _oyuncak.Find(k => k.AgId == id) as Balonlar; o?.AgPatlat(Mathf.RoundToInt(x)); }
            else if (tur == 2) { var o = _oyuncak.Find(k => k.AgId == id) as Lobutlar; o?.AgVur(Mathf.RoundToInt(x), new Vector2(vx, vz)); }
            else if (tur == 3) { DokunIc(new Vector3(x, 0f, z), false); }
        }

        public void AgTopDurumAl(int id, Vector2 yer, Vector2 hiz, float y, float yHiz, bool gol)
        {
            var tk = _oyuncak.Find(k => k.AgId == id) as TopKale;
            tk?.AgDurumAl(yer, hiz, y, yHiz, gol);
        }

        Material _mat; Camera _kam;
        readonly List<Bitki> _bitki = new List<Bitki>();
        readonly List<Oyuncak> _oyuncak = new List<Oyuncak>();
        readonly List<Dost> _dost = new List<Dost>();
        readonly List<Kelebek> _kelebek = new List<Kelebek>();
        readonly List<Vector2> _yeni = new List<Vector2>();
        readonly List<int> _torba = new List<int>(); readonly List<string> _adlar = new List<string>();
        float _yayil, _oyuncakAra = 0.9f, _dostAra = 1.6f; int _dik;

        public static Park Kur(Varliklar v, Efekt e, Camera kam, Govde araba, Vector2 orta, Func<Vector2, int> zemin, Func<Vector2, bool> duvar, string surucu, string top)
        {
            var p = new GameObject("Park").AddComponent<Park>(); p.TopId = top; p._orta = orta;
            p.V = v; p.E = e; p._kam = kam; p.Araba = araba; p.Zemin = zemin;
            p._mat = new Material(v.toon); p._mat.SetTexture("_BaseMap", v.parkDokusu); p._mat.SetFloat("_Doygunluk", 1.08f); p._mat.SetFloat("_KonturKalinlik", 0.0016f);
            p.AltinMat = Bicim.Toon(v, Ayarlar.Altin); p.AltinMat.SetFloat("_KonturKalinlik", 0.0010f); p.AltinMat.SetFloat("_Parlama", 0.08f);
            p.Cimen = Cimen.Kur(v, p.transform, orta); p.Cimen.Zemin = zemin; p.Cimen.Duvar = duvar;
            foreach (var a in DostAd) if (a != surucu) p._adlar.Insert(Random.Range(0, p._adlar.Count + 1), a);
            for (int i = 0; i < 3; i++) p.KelebekKur(i);
            return p;
        }

        /// <summary>Park modelini kurar. Hepsi tek malzeme kullanır.</summary>
        public Transform Model(string ad, Transform ust)
        {
            var m = Array.Find(V.park, x => x != null && x.name == ad);
            var g = Instantiate(m, ust); g.name = ad;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = _mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return g.transform;
        }

        public void Kazan(int para, Vector3 yer, bool yazi = true) => Kazandi?.Invoke(para, yer, yazi ? "" : null, 0);
        public void Oldu(string yazi, int para, Vector3 yer, int fisek) { foreach (var d in _dost) if (d.slot >= 0) { d.sevinc = 1.4f; d.yHiz = 0.8f; } Kazandi?.Invoke(para, yer, yazi, fisek); }

        // ================================================================ her kare
        public void Guncelle(ParkDurum d, float dt)
        {
            // çimen: önce arabanın çevresinde halka halka açılır, sonra robotla birlikte ilerler
            _yayil = Mathf.MoveTowards(_yayil, Ayarlar.SerbestYayil, dt * Mathf.Lerp(1.3f, 0.5f, _yayil / Ayarlar.SerbestYayil));
            _yeni.Clear();
            Cimen.Yay(d.Robot, YayRobot, true, _yeni);
            Cimen.Yay(d.Araba, _yayil, false, _yeni);
            foreach (var q in _yeni) Filizle(q, d);
            Cimen.Guncelle(_kam.transform, d.Araba, dt);
            Bitkiler(d, dt); Oyuncaklar(d, dt); Dostlar(d, dt); Kelebekler(d, dt);
        }

        bool Gorunur(Vector2 q) { var e = _kam.WorldToViewportPoint(new Vector3(q.x, 0.08f, q.y)); return e.z > 0f && e.x > -0.08f && e.x < 1.08f; }
        bool AcikMi(Vector2 q, float r)
        {
            if (!Cimen.Ekili(q)) return false;
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3f; var p = q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; if (Zemin(p) != 1) return false; }
            return true;
        }
        bool IsaretUzak(Vector2 q, float u) { var l = Isaretler?.Invoke(); if (l != null) foreach (var i in l) if (Vector2.Distance(q, new Vector2(i.x, i.z)) < u) return false; return true; }

        // ---------------------------------------------------------------- bitkiler
        void Filizle(Vector2 q, ParkDurum d)
        {
            float z = Random.value;
            if (z < 0.055f) { int n = Random.Range(1, 4), tur = Random.Range(1, 5); for (int i = 0; i < n; i++) Dik("cicek" + tur, q + Random.insideUnitCircle * 0.06f, Random.Range(0.85f, 1.25f), false); }
            else if (z < 0.067f) Dik("mantar", q, Random.Range(0.8f, 1.15f), false);
            else if (z < 0.090f)
            {
                // çalı ve ağaç robotun gittiği çizgiye çıkmaz
                var f = q - d.Robot; float yan = Mathf.Abs(f.x * d.On.y - f.y * d.On.x);
                if (yan < 0.42f || f.magnitude < 0.6f || !AcikMi(q, 0.12f) || !IsaretUzak(q, 0.45f)) return;
                foreach (var b in _bitki) if (b.buyuk && Vector2.Distance(b.yer, q) < 0.55f) return;
                foreach (var o in _oyuncak) if (Vector2.Distance(o.Yer, q) < 0.5f) return;
                Dik(z < 0.075f ? "cali" : z < 0.083f ? "agac1" : "agac2", q, Random.Range(0.9f, 1.2f), true);
            }
        }

        void Dik(string ad, Vector2 q, float boy, bool buyuk, float gecikme = -1f)
        {
            if (_bitki.Count >= BitkiEnCok)      // en uzaktaki ve görünmeyen yer açar
            {
                int uzak = -1; float e = 1.8f; var k = new Vector2(_kam.transform.position.x, _kam.transform.position.z);
                for (int i = 0; i < _bitki.Count; i++) { float u = Vector2.Distance(_bitki[i].yer, k); if (u > e && !Gorunur(_bitki[i].yer)) { e = u; uzak = i; } }
                if (uzak < 0) return;
                Destroy(_bitki[uzak].t.gameObject); _bitki.RemoveAt(uzak);
            }
            var t = Model(ad, transform); t.position = new Vector3(q.x, 0f, q.y); t.localScale = Vector3.one * 0.001f;
            float yaw = _kam.transform.eulerAngles.y + Random.Range(-60f, 60f);
            if (buyuk) Bicim.Golge(V, t, 0.17f, 0.17f);
            _bitki.Add(new Bitki { t = t, yer = q, boy = boy, buyuk = buyuk, yaw = yaw, r = buyuk ? 0.07f : 0.02f, faz = Random.value * 6f, yas = gecikme < 0f ? -Random.Range(0.15f, 0.55f) : -gecikme });
        }

        void Bitkiler(ParkDurum d, float dt)
        {
            var k = new Vector2(d.Kamera.x, d.Kamera.z);
            for (int i = _bitki.Count - 1; i >= 0; i--)
            {
                var b = _bitki[i]; bool yeni = b.yas < 0f; b.yas += dt;
                if (b.cekil) { b.boy -= dt * 4f; if (b.boy <= 0f) { Destroy(b.t.gameObject); _bitki.RemoveAt(i); continue; } }
                if (b.yas < 0f) continue;
                if (yeni && b.buyuk && Gorunur(b.yer)) { E.Ses.Cal3B("pepSound" + Random.Range(1, 6), b.t.position, 0.28f, 0.8f, 0.1f); E.Parca.Sac(Parcaciklar.Daire, 6, b.t.position + Vector3.up * 0.02f, Vector3.up * 0.1f, 0.25f, Ayarlar.Renk(0xBCE88A), 0.03f, 0.4f, 0f); }
                float ka = Vector2.Distance(b.yer, k);
                if (ka > 3.5f && b.yas > 2f) continue;      // uzaktaki durur, işlemciyi yormaz
                // araba değince yatar, geçince yaylanıp kalkar
                var f = b.yer - d.Araba; float u = f.magnitude, hedef = Mathf.InverseLerp(b.r + 0.11f, b.r + 0.03f, u);
                if (hedef > 0.05f) b.yon = u > 0.01f ? f / u : d.On;
                if (hedef > 0.3f && !b.degdi)
                {
                    b.degdi = true; var y = b.t.position + Vector3.up * (b.buyuk ? 0.14f : 0.05f);
                    E.Parca.Sac(b.buyuk ? Parcaciklar.Daire : Parcaciklar.YildizBicim, b.buyuk ? 10 : 4, y, Vector3.up * 0.25f, 0.35f, b.buyuk ? Ayarlar.Renk(0x6CCB3F) : Ayarlar.Renk(0xFF9FC4), 0.022f, 0.6f, 0.7f);
                    E.Ses.Cal3B("switch14", y, 0.18f, 1.7f, 0.12f);
                }
                else if (hedef <= 0f) b.degdi = false;
                b.ezHiz += ((hedef - b.ez) * 190f - b.ezHiz * 11f) * dt; b.ez = Mathf.Clamp(b.ez + b.ezHiz * dt, -0.35f, 1f);
                float r = Mathf.Sin(Time.time * 1.9f + b.faz) * (b.buyuk ? 1.4f : 3.5f), yat = b.ez * (b.buyuk ? 28f : 68f);
                b.t.localRotation = Quaternion.AngleAxis(yat, new Vector3(b.yon.y, 0f, -b.yon.x)) * Quaternion.Euler(0f, b.yaw, r);
                float gor = Mathf.InverseLerp(b.r + 0.13f, b.r + 0.34f, ka) * Cimen.Gor(b.yer);
                b.t.localScale = Vector3.one * Mathf.Max(0.001f, b.boy * Oyuncak.Tas(b.yas / 0.5f) * gor);
            }
        }

        /// <summary>Oyuncu yere dokundu: oraya ağaç ya da çiçek öbeği dikilir.</summary>
        public bool Dokun(Vector3 yer) => DokunIc(yer, true);
        bool DokunIc(Vector3 yer, bool gonder)
        {
            var q = new Vector2(yer.x, yer.z); float u = Vector2.Distance(q, new Vector2(_kam.transform.position.x, _kam.transform.position.z));
            foreach (var s in _dost) if (Vector2.Distance(s.yer, q) < 0.16f) { Sevin(s); return true; }
            if (u < 0.40f || u > 4f || Zemin(q) < 0 || Cimen.Gor(q) < 0.5f) return false;
            _yeni.Clear(); Cimen.Yay(q, 0.34f, false, _yeni);
            if (!Cimen.Ekili(q)) return false;
            foreach (var b in _bitki) if (b.buyuk && Vector2.Distance(b.yer, q) < 0.2f) { b.ezHiz += 6f; b.yon = Random.insideUnitCircle.normalized; return true; }
            string ad = new[] { "agac1", "cali", "agac2", "mantar" }[_dik++ % 4];
            Dik(ad, q, ad == "mantar" ? 1.7f : 1.15f, ad != "mantar", 0f);
            int tur = Random.Range(1, 5);
            for (int i = 0; i < 4; i++) { float a = i * 1.57f + Random.value; Dik("cicek" + (i % 2 == 0 ? tur : tur % 4 + 1), q + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.13f, 0.20f), Random.Range(0.9f, 1.2f), false, 0.08f + i * 0.07f); }
            E.Parca.KonfetiSac(new Vector3(q.x, 0.08f, q.y), 14); E.Ses.Cal3B("pepSound" + Random.Range(1, 6), yer, 0.7f, 1f, 0.08f); Titresim.Cal(Titresim.Dokunus);
            if (gonder) ParkOlayi?.Invoke(0, 3, q.x, q.y, 0f, 0f);
            return true;
        }

        // ---------------------------------------------------------------- oyuncaklar
        /// <summary>Oyuncağın kapladığı daireler: x ileri uzaklık, y yarıçap.</summary>
        static readonly Vector2[][] Kapla =
        {
            new[] { new Vector2(0f, 0.12f), new Vector2(0.40f, 0.26f), new Vector2(0.80f, 0.26f), new Vector2(1.15f, 0.12f) },
            new[] { new Vector2(0.05f, 0.28f) },
            new[] { new Vector2(0.05f, 0.26f), new Vector2(0.35f, 0.18f) },
            new[] { new Vector2(0f, 0.16f), new Vector2(0.45f, 0.18f), new Vector2(0.86f, 0.33f) },
            new[] { new Vector2(0f, 0.22f), new Vector2(0.45f, 0.16f) },
            new[] { new Vector2(0f, 0.20f) },
        };
        readonly List<(Vector2 q, float r)> _dolu = new List<(Vector2, float)>();
        readonly Dictionary<Oyuncak, List<(Vector2 q, float r)>> _yerler = new Dictionary<Oyuncak, List<(Vector2, float)>>();

        void Oyuncaklar(ParkDurum d, float dt)
        {
            for (int i = _oyuncak.Count - 1; i >= 0; i--)
            {
                var o = _oyuncak[i];
                if (o.Guncelle(d, dt) && (Vector2.Distance(o.Yer, d.Robot) < 3f || Gorunur(o.Yer) || o.Degdi && !o.Bitti && Vector2.Distance(o.Yer, d.Robot) < 5f)) continue;
                o.Sil(); _yerler.Remove(o); _oyuncak.RemoveAt(i);
            }
            if (AgMisafir || _oyuncak.Count >= 4 || (_oyuncakAra -= dt) > 0f) return;
            _oyuncakAra = 0.35f;
            if (_torba.Count == 0) for (int i = 0; i < Kapla.Length; i++) _torba.Insert(Random.Range(0, _torba.Count + 1), i);
            for (int dene = 0; dene < 10; dene++)
            {
                int sira = dene % _torba.Count, tur = _torba[sira];
                float a = d.Yaw + Random.Range(-46f, 46f), u = Random.Range(1.05f, 1.95f), ar = a * Mathf.Deg2Rad; var yon = new Vector2(Mathf.Sin(ar), Mathf.Cos(ar)); var q = d.Robot + yon * u;
                bool olur = true; _dolu.Clear();
                foreach (var k in Kapla[tur])
                {
                    var p = q + yon * k.x; _dolu.Add((p, k.y));
                    if (!Yeter(p, k.y)) { olur = false; break; }
                }
                if (!olur) continue;
                _torba.RemoveAt(sira);
                Oyuncak o = OyuncakKur(tur, q, a);
                o.AgId = _sonOyuncakId++;
                _oyuncak.Add(o); _yerler[o] = new List<(Vector2, float)>(_dolu);
                OyuncakCikti?.Invoke(o.AgId, tur, q, a);
                if (tur != 0) foreach (var b in _bitki) foreach (var (p, r) in _dolu) if (Vector2.Distance(b.yer, p) < r + b.r) b.cekil = true;
                E.Ses.Cal3B("highUp", new Vector3(q.x, 0f, q.y), 0.30f, 1.15f, 0.08f);
                E.Parca.Sac(Parcaciklar.YildizBicim, 8, new Vector3(q.x, 0.05f, q.y), Vector3.up * 0.35f, 0.4f, Ayarlar.Altin, 0.026f, 0.5f, 0.9f);
                _oyuncakAra = Random.Range(1.6f, 3.0f); return;
            }
        }

        bool Yeter(Vector2 p, float r)
        {
            if (!AcikMi(p, r) || !IsaretUzak(p, 0.45f + r)) return false;
            foreach (var l in _yerler.Values) foreach (var (q, r2) in l) if (Vector2.Distance(p, q) < r + r2 + 0.10f) return false;
            foreach (var b in _bitki) if (b.buyuk && b.yas > 0.3f && Vector2.Distance(b.yer, p) < r + 0.05f) return false;
            foreach (var s in _dost) if (s.slot < 0 && Vector2.Distance(s.yer, p) < r + 0.2f) return false;
            return true;
        }

        // ---------------------------------------------------------------- sürü
        void Dostlar(ParkDurum d, float dt)
        {
            bool bekleyen = false; foreach (var s in _dost) bekleyen |= s.slot < 0;
            if (!bekleyen && _dost.Count < SuruTam && _adlar.Count > 0 && (_dostAra -= dt) <= 0f)
            {
                _dostAra = 0.4f;
                for (int i = 0; i < 8; i++)
                {
                    float a = (d.Yaw + Random.Range(-48f, 48f)) * Mathf.Deg2Rad; var q = d.Robot + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Random.Range(1.0f, 1.75f);
                    if (Yeter(q, 0.13f)) { DostKur(q); break; }
                }
            }
            for (int i = _dost.Count - 1; i >= 0; i--)
            {
                var s = _dost[i]; s.yas += dt; s.sevinc = Mathf.Max(0f, s.sevinc - dt);
                float hizi = 0f, uz = Vector2.Distance(s.yer, d.Robot);
                if (s.slot < 0)
                {
                    if (uz > 3f && !Gorunur(s.yer)) { _adlar.Add(s.ad); Destroy(s.kok.gameObject); _dost.RemoveAt(i); continue; }
                    s.yaw = Mathf.MoveTowardsAngle(s.yaw, Mathf.Atan2(d.Kamera.x - s.yer.x, d.Kamera.z - s.yer.y) * Mathf.Rad2Deg, 260f * dt);
                    if (s.yas > 0.5f && Vector2.Distance(s.yer, d.Araba) < 0.40f) Katil(s);
                }
                else
                {
                    var o = Slot[s.slot]; o.x += 0.035f * Mathf.Sin(Time.time * 0.9f + s.faz); o.y += 0.05f * Mathf.Sin(Time.time * 0.7f + s.faz * 2f);
                    var sag = new Vector2(d.On.y, -d.On.x); var h = d.Robot + d.On * o.y + sag * o.x;
                    for (int k = 0; k < 4 && Zemin(h) < 0; k++) { o.x *= 0.7f; o.y *= 0.88f; h = d.Robot + d.On * o.y + sag * o.x; }      // duvar varsa arabaya sokulur
                    var f = h - s.yer; float u = f.magnitude;
                    if (uz > 3.5f) { s.yer = h - d.On * 0.8f; f = h - s.yer; u = f.magnitude; }
                    float v = Mathf.Min(u * 3.2f, 1.1f); if (u < 0.03f) v = 0f; hizi = v;
                    if (u > 1e-3f) s.yer += f / u * (v * dt);
                    float hy = v > 0.10f ? Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg : Mathf.Atan2(d.Kamera.x - s.yer.x, d.Kamera.z - s.yer.y) * Mathf.Rad2Deg;
                    s.yaw = Mathf.MoveTowardsAngle(s.yaw, hy, 420f * dt);
                }
                s.yHiz -= 5f * dt; s.y += s.yHiz * dt; if (s.y <= 0f) { s.y = 0f; s.yHiz = s.sevinc > 0f ? 0.75f : 0f; }
                float sek = hizi > 0.08f && s.y <= 0f ? 0.014f * Mathf.Abs(Mathf.Sin(Time.time * 11f + s.faz)) : 0f;
                s.kok.SetPositionAndRotation(new Vector3(s.yer.x, 0f, s.yer.y), Quaternion.Euler(0f, s.yaw, 0f));
                s.m.transform.localPosition = new Vector3(0f, s.y + sek, 0f);
                s.m.Oynat(s.sevinc > 0f ? "Dance" : hizi > 0.08f ? "Walk" : s.slot < 0 ? "Jump" : "Idle");
                float ka = Vector2.Distance(s.yer, new Vector2(d.Kamera.x, d.Kamera.z));
                s.kok.localScale = Vector3.one * Mathf.Max(0.001f, Oyuncak.Tas(s.yas / 0.5f) * Mathf.InverseLerp(0.20f, 0.42f, ka) * Cimen.Gor(s.yer));
            }
        }

        void DostKur(Vector2 q)
        {
            var s = new Dost { ad = _adlar[0], yer = q, faz = Random.value * 6f, kok = new GameObject("Dost").transform }; _adlar.RemoveAt(0);
            s.kok.SetParent(transform, false); s.kok.position = new Vector3(q.x, 0f, q.y); s.yaw = _kam.transform.eulerAngles.y + 180f;
            s.m = YaratikModeli.Kur(V, s.ad, s.kok, DostBoy);
            foreach (var r in s.kok.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0018f);
            Bicim.Golge(V, s.kok, 0.10f, 0.10f); _dost.Add(s);
            E.Ver(Olay.YaratikCikti, new Vector3(q.x, 0.05f, q.y));
        }

        void Sevin(Dost s) { s.sevinc = 1.2f; s.yHiz = 0.9f; E.Parca.Sac(Parcaciklar.KalpBicim, 5, s.kok.position + Vector3.up * 0.13f, Vector3.up * 0.3f, 0.18f, Ayarlar.Renk(0xFF5C8A), 0.032f, 0.8f, 0f); E.Ses.Cal3B("maskot_sevin", s.kok.position, 0.45f, Random.Range(0.95f, 1.25f)); }

        void Katil(Dost s)
        {
            s.slot = Suru++; Sevin(s); Titresim.Cal(Titresim.Yakalandi); _dostAra = Random.Range(3f, 5f);
            Kazandi?.Invoke(25, s.kok.position + Vector3.up * 0.16f, "", 0); DostKatildi?.Invoke(Suru);
            if (Suru == SuruTam) foreach (var o in _dost) o.sevinc = 4f;
        }

        /// <summary>Korna ya da final: bütün sürü sevinir.</summary>
        public void HepsiSevin(float sure) { foreach (var s in _dost) if (s.slot >= 0) { s.sevinc = Mathf.Max(s.sevinc, sure); s.yHiz = 0.9f; } }

        /// <summary>Yalnız denemede: önündeki en yakın yaratık ya da dokunulmamış oyuncak, yoksa sıfır.</summary>
        public Vector2 DenemeHedefi(Vector2 robot, float yaw)
        {
            var h = Vector2.zero; float e = 9f;
            void Bak(Vector2 q) { var f = q - robot; float u = f.magnitude + Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg)) / 60f; if (u < e && f.magnitude > 0.3f) { e = u; h = q; } }
            foreach (var s in _dost) if (s.slot < 0) Bak(s.yer);
            foreach (var o in _oyuncak) if (!o.Bitti) Bak(o.Hedef);
            return h;
        }

        // ---------------------------------------------------------------- kelebekler
        void KelebekKur(int i)
        {
            var k = new Kelebek { kok = new GameObject("Kelebek").transform, faz = i * 2f }; k.kok.SetParent(transform, false);
            k.sag = Model("kelebek", k.kok); k.sol = Model("kelebek", k.kok); k.sol.localScale = new Vector3(-1f, 1f, 1f);
            k.kok.localScale = Vector3.one * 0.001f; _kelebek.Add(k);
        }

        void Kelebekler(ParkDurum d, float dt)
        {
            foreach (var k in _kelebek)
            {
                var dunya = new Vector3(d.Robot.x, 0f, d.Robot.y); bool uzak = (k.yer - dunya).magnitude > 2.6f;
                if ((k.ara -= dt) <= 0f || uzak)
                {
                    k.ara = Random.Range(2.5f, 4.5f); var q = d.Araba + d.On * Random.Range(0.35f, 1.1f) + new Vector2(d.On.y, -d.On.x) * Random.Range(-0.6f, 0.6f);
                    k.hedef = new Vector3(q.x, Random.Range(0.10f, 0.26f), q.y); if (uzak || k.yer == Vector3.zero) k.yer = k.hedef + new Vector3(d.On.x, 0.25f, d.On.y) * 1.2f;
                }
                var h = k.hedef + new Vector3(Mathf.Sin(Time.time * 1.7f + k.faz) * 0.10f, Mathf.Sin(Time.time * 2.9f + k.faz) * 0.035f, Mathf.Cos(Time.time * 1.3f + k.faz) * 0.10f); var f = h - k.yer;
                k.yer += Vector3.ClampMagnitude(f * 1.6f, 0.55f) * dt; f.y = 0f;
                if (f.sqrMagnitude > 1e-4f) k.kok.rotation = Quaternion.Slerp(k.kok.rotation, Quaternion.LookRotation(f), 1f - Mathf.Exp(-dt * 4f));
                k.kok.position = k.yer; float kanat = 18f + 52f * Mathf.Abs(Mathf.Sin(Time.time * 13f + k.faz));
                k.sag.localRotation = Quaternion.Euler(0f, 0f, kanat); k.sol.localRotation = Quaternion.Euler(0f, 0f, -kanat);
                float ka = Vector3.Distance(k.yer, d.Kamera); k.kok.localScale = Vector3.one * Mathf.Max(0.001f, 0.85f * Mathf.InverseLerp(0.30f, 0.55f, ka) * Mathf.Clamp01(_yayil - 0.6f));
            }
        }

        void OnDestroy()
        {
            foreach (var o in _oyuncak) o.Sil();
            Destroy(_mat); Destroy(AltinMat); if (_temaMat != null) Destroy(_temaMat);
        }
    }
}
