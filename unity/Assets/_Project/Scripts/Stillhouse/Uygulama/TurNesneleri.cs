using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Yere bırakılan tür aleti ve tepki efektleri (alev, tuz izi, çınlama, prizma bandı, ampul ışığı).</summary>
    public sealed class YerAleti
    {
        public TurAleti Tur;
        public GameObject Kok;
        public Vector3 Konum;
        public float SonrakiDeneme = 4.5f;
        public float Omur = MumOmru;
        /// <summary>Uzun fitilli mum yükseltmesi ömrü uzatır.</summary>
        public static float MumOmru => Ilerleme.Var("mum_uzun") ? 150f : 85f;
        readonly float _omurTam = MumOmru;
        readonly bool _parlakAmpul = Ilerleme.Var("ampul_parlak");
        public bool Dustu;
        Vector3 _dusBas;
        float _dusT = 1f;
        public bool Sondu, Bitti, Calinti, YakinUyarildi, FarUyarildi, GercekTepkiAldi, Tasindi;
        public Slot CalintiSlot;
        public float Uzakta, YakinSure, FarsizSure;
        public readonly List<string> Denemeler = new List<string>();

        /// <summary>Evdeki cereyan (m/sn, dünya): mumun alevi bu yöne yatar.</summary>
        public static Vector3 Esinti;
        KameraYuzu _alevYuz;
        Transform _alev, _bant, _isik, _model, _duman, _halka;
        Transform _zeminIsik;
        Material _zeminIsikMat;
        Material _alevMat, _bantMat, _isikMat, _izMat, _dumanMat, _halkaMat;
        Renderer _iz;
        float _izAlfa = 0.80f;
        float _harla, _titre, _cinla, _bantGuc, _ampul, _dumanSure;
        bool _buz, _patladi, _erimeKapali, _sogukDuman, _cinlaGercek;
        Color _bantRenk;
        float _boy;

        // Yerden net okunan, robota orantılı alet boyutları
        static float Boy(TurAleti t) => t switch { TurAleti.Tuz => 0.070f, TurAleti.Mum => 0.085f, TurAleti.Diyapazon => 0.095f, TurAleti.Prizma => 0.072f, _ => 0.082f };

        public static YerAleti Yap(TurOyunu t, TurAleti tur, Vector3 p, float yaw)
        {
            var V = StillhouseGorsel.V;
            var y = new YerAleti
            {
                Tur = tur,
                Konum = p,
                _boy = Boy(tur),
                SonrakiDeneme = (t.Ayar != null && t.Ayar.Egitim ? 3.5f : 5.0f) + (float)t.Rng.NextDouble() * 2.5f
            };
            y.Kok = StillhouseGorsel.ModelKoku(TurOyunu.TurAdi(tur), V.turAletiModelleri[(int)tur], y._boy, 0f, null, 1f, null, t.EfektKok);
            y.Kok.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
            y._model = y.Kok.transform.GetChild(0);
            var k = y.Kok.transform;
            switch (tur)
            {
                case TurAleti.Mum:
                    y._alevMat = StillhouseGorsel.Efekt(new Color(1f, 0.62f, 0.22f, 1f), true, StillhouseGorsel.Yuvarlak, 0.6f);
                    y._alev = StillhouseGorsel.Parilti(k, "alev", new Vector3(0f, y._boy * 1.04f, 0f), 0.020f, y._alevMat);
                    y._dumanMat = StillhouseGorsel.Efekt(new Color(0.46f, 0.45f, 0.44f, 0f), false, StillhouseGorsel.Yuvarlak);
                    y._dumanMat.SetFloat("_OrtamIsigi", 1f);
                    y._duman = StillhouseGorsel.Parilti(k, "duman", new Vector3(0f, y._boy * 1.1f, 0f), 0f, y._dumanMat);
                    break;
                case TurAleti.Tuz:
                    // Tuz şişesi yere bırakılmaz, içindeki tuz yere genişçe saçılır (halının üstünde net görünür!)
                    y._model.gameObject.SetActive(false);
                    y._izMat = StillhouseGorsel.Efekt(Color.white, false, StillhouseGorsel.TuzIzi(null), 0.55f);
                    y._izMat.SetFloat("_OrtamIsigi", 1f);
                    y._iz = StillhouseGorsel.YerDortgeni(k, "tuz", 0.32f, y._izMat, 0.002f);
                    break;
                case TurAleti.Prizma:
                    y._bantMat = StillhouseGorsel.Efekt(new Color(1, 1, 1, 0), true, StillhouseGorsel.Kivilcim);
                    y._bant = StillhouseGorsel.Parilti(k, "bant", new Vector3(0f, y._boy * 0.72f, 0f), 0f, y._bantMat);
                    break;
                case TurAleti.Diyapazon:
                    y._halkaMat = StillhouseGorsel.Efekt(new Color(0.88f, 0.92f, 1f, 0f), true, StillhouseGorsel.Halka);
                    y._halka = StillhouseGorsel.YerDortgeni(k, "sesHalka", 0.01f, y._halkaMat, 0.005f).transform;
                    break;
                case TurAleti.Ampul:
                    break;
            }
            if (tur == TurAleti.Mum || tur == TurAleti.Ampul)
            {
                // Alev ve ampul gerçek zemine de ışık düşürür: nesne odaya ait görünür
                y._zeminIsikMat = StillhouseGorsel.Efekt(new Color(1f, 0.55f, 0.22f, 0f), true, StillhouseGorsel.Yuvarlak);
                y._zeminIsik = StillhouseGorsel.YerDortgeni(k, "zeminIsik", 0.01f, y._zeminIsikMat, 0.006f).transform;
            }
            y._isikMat = StillhouseGorsel.Efekt(new Color(1f, 0.9f, 0.6f, 0f), true, StillhouseGorsel.Yuvarlak);
            y._isik = StillhouseGorsel.Parilti(k, "isik", new Vector3(0f, y._boy * 0.75f, 0f), 0f, y._isikMat);
            return y;
        }

        /// <summary>Kobold'un kaptığı alet: bölgede parıldayarak durur, yanına gelince AL ile alınır.</summary>
        public static YerAleti Calintiyap(TurOyunu t, Slot s, Vector3 p)
        {
            var V = StillhouseGorsel.V;
            var model = s.Yakalama ? V.yakalamaModelleri[s.Alet] : V.turAletiModelleri[s.Alet];
            var y = new YerAleti { Tur = s.Yakalama ? TurAleti.Tuz : (TurAleti)s.Alet, Konum = p, Calinti = true, CalintiSlot = s, _boy = 0.12f };
            y.Kok = StillhouseGorsel.ModelKoku("calinti", model, 0.12f, 0f, null, 1f, null, t.EfektKok);
            y.Kok.transform.position = p;
            y._isikMat = StillhouseGorsel.Efekt(new Color(1f, 0.85f, 0.4f, 0.8f), true, StillhouseGorsel.Kivilcim, 1f);
            y._isik = StillhouseGorsel.Parilti(y.Kok.transform, "parilti", new Vector3(0f, 0.08f, 0f), 0.14f, y._isikMat);
            return y;
        }

        /// <summary>Elden fırlayan yakalama aleti: robotun önünden yay çizip yere düşer, AL ile geri alınır.</summary>
        public static YerAleti Dusen(TurOyunu t, Slot s, Vector3 elden, Vector3 yer)
        {
            var y = Calintiyap(t, s, yer);
            y.Dustu = true;
            y._dusBas = elden;
            y._dusT = 0f;
            y.Kok.transform.position = elden;
            return y;
        }

        Renderer _fitilR;
        Vector3 _fitilYerel;
        /// <summary>Mumun parıltısı, modelin kendi alev parçasının ortasında durur (şamdanın kulpu yüzünden fitil modelin ortasında değildir).</summary>
        Vector3 FitilUcu()
        {
            if (_fitilR == null && _model != null)
                foreach (var f in _model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var r = f.GetComponent<Renderer>();
                    if (r == null || f.sharedMesh == null) continue;
                    var ms = r.sharedMaterials;
                    for (int i = 0; i < ms.Length && i < f.sharedMesh.subMeshCount; i++)
                        if (ms[i] != null && ms[i].name.Contains("Alev")) { _fitilR = r; _fitilYerel = f.sharedMesh.GetSubMesh(i).bounds.center; }
                }
            return _fitilR != null ? Kok.transform.InverseTransformPoint(_fitilR.transform.TransformPoint(_fitilYerel)) : new Vector3(0f, _boy * 1.04f, 0f);
        }

        readonly List<Material> _telMat = new List<Material>(), _camMat = new List<Material>();
        Color _camRenk = Color.white;
        /// <summary>Ampulün teli yalnız tepki verirken kızarır. Sönükken koyu durur, patlayınca camı ve teli çizilmez.</summary>
        void AmpulModeli(float yanma, bool kirik)
        {
            if (_telMat.Count == 0 && _model != null)
                foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !m.HasProperty("_KesYukseklik")) continue;
                        if (m.name.Contains("Filaman")) _telMat.Add(m);
                        else if (m.name.Contains("Ampul_Cam")) { _camMat.Add(m); _camRenk = m.GetColor("_BaseColor"); }
                    }
            foreach (var m in _telMat)
            {
                m.SetColor("_BaseColor", Color.Lerp(new Color(0.16f, 0.12f, 0.09f), new Color(1.6f, 1.05f, 0.45f), yanma));
                m.SetFloat("_FenerEtkisi", 1f - 0.9f * yanma);
                if (kirik) m.SetFloat("_KesYukseklik", -1f);
            }
            foreach (var m in _camMat)
            {
                if (kirik) { m.SetFloat("_KesYukseklik", -1f); continue; }
                // Yanarken cam da içinden aydınlanır, parıltının önünde koyu leke gibi durmaz
                if (!m.HasProperty("_FenerEtkisi")) continue;
                m.SetFloat("_FenerEtkisi", 1f - yanma);
                m.SetColor("_BaseColor", Color.Lerp(_camRenk, new Color(2.6f, 2.15f, 1.4f, 1f), yanma));
            }
        }

        bool _modelAlevSondu;
        /// <summary>Mum modelinin kendi içinde de küçük bir alev parçası var: sönünce o da çizilmez.</summary>
        void ModelAleviniSondur()
        {
            if (_modelAlevSondu || _model == null) return;
            foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.name.Contains("Alev") && m.HasProperty("_KesYukseklik")) { m.SetFloat("_KesYukseklik", -1f); _modelAlevSondu = true; }
        }

        public void Harla(float guc) { _harla = 1.2f + guc; }
        public void Titret(float s) { _titre = s; }
        public void Sondur(bool soguk = false) { Sondu = true; _harla = 0f; _dumanSure = 2.6f; _sogukDuman = soguk; if (Tur == TurAleti.Mum) Bitti = true; }
        public void Cinla(float s, bool buz, bool gercek = true) { _cinla = s; _buz = buz; _cinlaGercek = gercek; }
        public void Bant(Color c, float guc) { _bantRenk = c; _bantGuc = Mathf.Clamp(guc, 0.28f, 1f); }
        public void Ampul(float guc, bool patla) { _ampul = 2.0f + guc; if (patla) _patladi = true; }

        public void TuzIzi(YaratikId? kim, float guc)
        {
            if (_izMat == null) return;
            _izMat.SetTexture("_BaseMap", StillhouseGorsel.TuzIzi(kim));
            _izAlfa = Mathf.Lerp(0.84f, 1f, guc);
            if (_iz != null) _iz.transform.localScale = Vector3.one * (kim.HasValue ? 0.38f : 0.34f);
        }

        public void Tasi(Vector3 fark)
        {
            Konum += fark;
            if (Kok != null) Kok.transform.position = Konum;
        }

        void ZeminIsigi(float guc, Color renk, float genislik = 1f)
        {
            if (_zeminIsik == null) return;
            _zeminIsik.localScale = guc > 0.01f ? new Vector3(0.75f, 0.75f, 1f) * genislik : Vector3.zero;
            renk.a = guc;
            _zeminIsikMat.SetColor("_BaseColor", renk);
        }

        /// <summary>Yanındaki kulenin konumu ince ayar görünce eşya da onunla birlikte, göze çarpmadan taşınır.</summary>
        public string BagliKule;
        Vector3 _hedefKonum;
        bool _kayiyor;
        public void HaritaylaTasi(Vector2 fark)
        {
            if (!_kayiyor) _hedefKonum = Konum;
            _hedefKonum += new Vector3(fark.x, 0f, fark.y);
            _kayiyor = true;
        }

        public void Guncelle(float dt, bool farIsigi)
        {
            if (Kok == null) return;
            if (!_erimeKapali && Kok.TryGetComponent<DerinlikliARObjesi>(out var ob)) { ob.EsyayaGirinceErisin = false; ob.ZemindeDogrulandi = true; ob.MenzilCarpani = 1.5f; _erimeKapali = true; }
            if (_kayiyor)
            {
                Konum = Vector3.Lerp(Konum, _hedefKonum, 1f - Mathf.Exp(-3f * dt));
                if ((Konum - _hedefKonum).sqrMagnitude < 1e-7f) { Konum = _hedefKonum; _kayiyor = false; }
                Kok.transform.position = Konum;
            }
            float z = Time.time;
            if (Calinti)
            {
                _isik.localScale = Vector3.one * (Dustu ? 0.06f + 0.02f * Mathf.Sin(z * 4f) : 0.1f + 0.05f * Mathf.Sin(z * 6f));
                if (_dusT < 1f)
                {
                    _dusT = Mathf.Min(1f, _dusT + dt / 0.6f);
                    float sek = _dusT < 0.72f ? Mathf.Sin(_dusT / 0.72f * Mathf.PI) * 0.16f : Mathf.Sin((_dusT - 0.72f) / 0.28f * Mathf.PI) * 0.03f;
                    var yol = Vector3.Lerp(_dusBas, Konum, Mathf.Clamp01(_dusT / 0.85f));
                    yol.y = Mathf.Lerp(_dusBas.y, Konum.y, Mathf.Clamp01(_dusT / 0.72f)) + sek;
                    Kok.transform.SetPositionAndRotation(yol, Quaternion.Euler(0f, _dusT * 200f, (1f - _dusT) * 160f));
                }
                return;
            }
            if (Tur == TurAleti.Mum)
            {
                if (!Sondu) Omur -= dt;
                _harla = Mathf.MoveTowards(_harla, 0f, dt * 0.14f);
                _titre = Mathf.MoveTowards(_titre, 0f, dt);
                _dumanSure = Mathf.MoveTowards(_dumanSure, 0f, dt);
                float erime = Mathf.Clamp01(Omur / _omurTam);
                float s = Sondu ? 0f : (0.020f + 0.042f * _harla) * (1f + 0.15f * Mathf.PerlinNoise(z * 8f, 0f)) * (_titre > 0f ? (Mathf.PerlinNoise(z * 25f, 1f) > 0.5f ? 0.22f : 1.05f) : 1f);
                _alev.localScale = new Vector3(s * 0.78f, s * 1.48f, s);
                _alev.localPosition = FitilUcu();
                // Cereyanda alev rüzgârın estiği yöne yatar, dibi fitilde kalır
                var cam = Camera.main;
                float yon = cam != null ? Mathf.Clamp(Vector3.Dot(cam.transform.right, Esinti) / 0.16f, -1f, 1f) : 0f;
                if (_alevYuz == null) _alevYuz = _alev.GetComponent<KameraYuzu>();
                if (_alevYuz != null) _alevYuz.Yatis = -14f * yon;
                if (cam != null) _alev.position += cam.transform.right * (yon * s * 1.48f * 0.5f * 0.242f);
                if (Sondu) ModelAleviniSondur();
                // ModelGorunum'un _model.localScale'ını ASLA ezme — erimeyi kök üzerinden uygula!
                Kok.transform.localScale = new Vector3(1f, Mathf.Lerp(0.55f, 1f, erime), 1f);
                _alevMat.SetColor("_BaseColor", Color.Lerp(new Color(1f, 0.62f, 0.22f), new Color(1f, 0.88f, 0.45f), _harla * 0.5f) * (1.25f + _harla * 1.2f));
                _isik.localScale = Vector3.one * (Sondu ? 0f : 0.075f + 0.060f * _harla);
                _isikMat.SetColor("_BaseColor", new Color(1f, 0.62f, 0.24f, 0.36f + _harla * 0.18f));
                ZeminIsigi(Sondu ? 0f : (0.15f + 0.22f * _harla) * (0.86f + 0.14f * Mathf.PerlinNoise(z * 7f, 3f)) * (_titre > 0f ? 0.6f : 1f), new Color(1f, 0.55f, 0.22f));
                if (_duman != null && _dumanMat != null)
                {
                    float d01 = _dumanSure / 2.6f;
                    float yuksel = 1f - d01;
                    _duman.localPosition = new Vector3(Mathf.Sin(z * 3.5f) * 0.014f * yuksel, _boy * 1.05f + yuksel * 0.16f, 0f);
                    _duman.localScale = Vector3.one * (d01 > 0.01f ? Mathf.Lerp(0.04f, 0.14f, yuksel) : 0f);
                    // Duman ışık saçmaz: sönmüş mum yeniden yanıyor gibi görünmesin
                    Color dr = _sogukDuman ? new Color(0.46f, 0.56f, 0.62f, d01 * 0.34f) : new Color(0.46f, 0.45f, 0.44f, d01 * 0.28f);
                    _dumanMat.SetColor("_BaseColor", dr);
                }
            }
            else if (Tur == TurAleti.Tuz)
            {
                // Tuz ışık vermez, basılınca da parlamaz (14 Ara isteği): yalnız izi değişir. Odanın ışığını shader uygular
                if (_izMat != null) _izMat.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.82f, _izAlfa));
            }
            else if (Tur == TurAleti.Diyapazon)
            {
                _cinla = Mathf.MoveTowards(_cinla, 0f, dt);
                float aktif = Mathf.Clamp01(_cinla);
                float t = _cinla > 0f ? Mathf.Sin(z * (_buz ? 16f : 52f)) * 0.012f * aktif : 0f;
                Kok.transform.position = Konum + new Vector3(t, 0f, 0f);
                // Çınlama ses ve titremedir, ışık çıkmaz: yalnız yerde çok hafif bir ses halkası
                if (_halka != null && _halkaMat != null)
                {
                    if (_cinla > 0f)
                    {
                        float dalga = Mathf.Repeat(z * (_buz ? 0.9f : 1.85f), 1f);
                        float maksCap = _cinlaGercek ? 0.54f : 0.24f;
                        _halka.localScale = Vector3.one * Mathf.Lerp(0.08f, maksCap, dalga);
                        Color hr = _buz ? new Color(0.52f, 0.88f, 1f, (1f - dalga) * 0.22f * aktif)
                                        : new Color(0.98f, 0.84f, 0.52f, (1f - dalga) * (_cinlaGercek ? 0.20f : 0.10f) * aktif);
                        _halkaMat.SetColor("_BaseColor", hr);
                    }
                    else
                    {
                        _halka.localScale = Vector3.zero;
                    }
                }
            }
            else if (Tur == TurAleti.Prizma)
            {
                // Prizma far ister: tepki bandı far açıkken belirgin görünür, karanlıkta solar
                _bantGuc = Mathf.MoveTowards(_bantGuc, 0f, dt * 0.09f);
                float g = farIsigi ? _bantGuc : _bantGuc * 0.18f;
                _bant.localScale = new Vector3(0.30f, 0.085f, 1f) * (g > 0.01f ? 1f : 0f);
                _bantMat.SetColor("_BaseColor", new Color(_bantRenk.r, _bantRenk.g, _bantRenk.b, 1f) * (g * 2.4f));
                _isik.localScale = Vector3.one * (farIsigi ? (0.12f + g * 0.08f) : 0f);
                _isikMat.SetColor("_BaseColor", new Color(1f, 0.98f, 0.92f, 0.30f));
            }
            else if (Tur == TurAleti.Ampul)
            {
                _ampul = Mathf.MoveTowards(_ampul, 0f, dt * (_parlakAmpul ? 0.38f : 0.55f));
                float ampulGuc = _parlakAmpul ? 1.7f : 1f;
                float yan = _patladi && _ampul < 1.2f ? 0f : _ampul > 0f ? (Mathf.PerlinNoise(z * 14f, 2f) > 0.36f ? Mathf.Clamp01(_ampul) : 0.18f) : 0f;
                // Hale ampulün etrafında kalır: yere değip düz bir çizgiyle kesilmez
                _isik.localPosition = new Vector3(0f, _boy * 0.85f, 0f);
                _isik.localScale = Vector3.one * (_boy * 1.9f * yan * (_parlakAmpul ? 1.12f : 1f));
                _isikMat.SetColor("_BaseColor", new Color(1f, 0.86f, 0.52f, 0.62f) * (1f + yan * (_parlakAmpul ? 0.7f : 0.25f)));
                ZeminIsigi(Mathf.Min(0.30f * yan * ampulGuc, 0.6f), new Color(1f, 0.86f, 0.55f), ampulGuc);
                AmpulModeli(Mathf.Clamp01(yan), _patladi && _ampul < 1.2f);
            }
        }
    }

    /// <summary>
    /// Yaratığın AR bedeni. Yalnız açık zeminde yürür, engele gelince mobilyanın içine girip erir. Belirir, gezinir,
    /// huyuna göre kovalar, gerilip vurur, geri çekilir, kaçar. Changeling'in kopyası gölgesizdir.
    /// </summary>
    public sealed class YaratikAktor
    {
        public enum Hal { Gizli, Geziyor, Yaklasiyor, Vuruyor, Cekiliyor, Kaciyor }
        public enum Vurus { Yok, Isabet, Iska }

        /// <summary>
        /// Kovalama ve vuruş huyu (15 Ara). Hiz: kovalama hızı (robotun vitesleri 0,15 / 0,30 / 0,45 m/sn), Sabir: kaç saniye
        /// kovalar, Hazirlik: vurmadan önce gerildiği süre (oyuncunun kaçma payı), Klip: vuruş hareketi,
        /// Kacak: elden kurtulunca kovalamak yerine uzaklaşır, VurKac: vurduktan sonra hemen kaybolur.
        /// </summary>
        static readonly (float hiz, float sabir, float hazirlik, string klip, bool kacak, bool vurKac)[] Huylar =
        {
            (0.21f, 13f, 1.35f, "Pull", false, false),      // Karakoncolos: ağır ama inatçı
            (0.31f,  8f, 1.05f, "Giggle", true, true),      // Kobold: koşar, dokunur, kıkırdayıp kaçar
            (0.29f, 10f, 1.15f, "Jump", false, true),       // Gremlin: motor sesine atlar, duran robottan sıkılır
            (0.23f, 11f, 1.30f, "Push", false, false),      // Ifrit: far üstündeyken hızlanır
            (0.33f, 12f, 1.15f, "Pounce", false, false),    // Barghest: dosdoğru üstüne koşar
            (0.25f, 10f, 1.20f, "Backstab", false, true),   // Changeling: arkadan gelir
            (0.19f,  9f, 1.35f, "Beckon", true, true),      // Lampad: süzülerek, fardan çekinerek
            (0.26f, 12f, 1.25f, "Rear", false, false),      // Dullahan: motor sesinin yüksekliğine göre
            (0.26f, 14f, 1.20f, "Spin", false, true),       // Kikimora: yalnız robot dururken
            (0.25f,  8f, 1.10f, null, true, true),          // Wisp: pile dokunup kaçar
        };
        const float VurMesafe = 0.56f, HamleSuresi = 0.22f, HamleBoyu = 0.42f, IsabetMesafe = 0.38f, EnYakin = 0.30f;

        enum Aile { Alcak, Dik, Suzulen }
        enum GorunumKademe { Yok, Sakli, Huzursuz, Ofke3B, Tam3B }

        static readonly (float boy, float havada, string yuru, float hiz, float saydam)[] Tablo =
        {
            (0.30f, 0f, "Walk", 0.16f, 0.85f),   // Karakoncolos
            (0.20f, 0f, "Walk", 0.34f, 0.85f),   // Kobold
            (0.22f, 0f, "Walk", 0.26f, 0.85f),   // Gremlin
            (0.38f, 0.05f, "Glide", 0.20f, 0.75f), // Ifrit
            (0.24f, 0f, "Walk", 0.34f, 0.82f),   // Barghest
            (0.28f, 0f, "Walk", 0.22f, 0.80f),   // Changeling
            (0.32f, 0.06f, "Glide", 0.18f, 0.75f), // Lampad
            (0.36f, 0f, "Walk", 0.28f, 0.80f),   // Dullahan
            (0.24f, 0f, "Walk", 0.22f, 0.80f),   // Kikimora
            (0.16f, 0.20f, null, 0.24f, 0.60f),  // Wisp
        };

        /// <summary>Robotun peşinde mi (kovalıyor, vuruyor ya da vurmak için geri çekilmiş).</summary>
        public bool Tehlikeli => Durum == Hal.Yaklasiyor || Durum == Hal.Vuruyor || (Durum == Hal.Cekiliyor && _sonraKovala);
        /// <summary>Vuruş hazırlığında (geriliyor) mı ve ne kadar doldu (AR uyarı halkası için).</summary>
        public bool Geriliyor => Durum == Hal.Vuruyor && !_hamleBitti;
        public float Gerilme01
        {
            get
            {
                if (!Geriliyor) return 0f;
                float hazirlik = Huylar[(int)_id].hazirlik / Mathf.Sqrt(_zorlukHiz * _uyanmaHiz);
                return Mathf.Clamp01(_vurT / Mathf.Max(0.1f, hazirlik));
            }
        }
        /// <summary>Vuruşa hazırlanma başladı (tek okuma): TurOyunu uyarı sesini çalar.</summary>
        public bool VurusBasladi { get { bool b = _vurusBasladi; _vurusBasladi = false; return b; } }
        public Vurus VurusSonucu { get { var s = _vurusSonucu; _vurusSonucu = Vurus.Yok; return s; } }
        public bool VurKacHuylu => Huylar[(int)_id].vurKac;
        public bool KacakHuylu => Huylar[(int)_id].kacak;
        bool _vurusBasladi, _hamleBitti, _sonraKovala, _isabetOldu;
        Vurus _vurusSonucu;
        float _vurT, _vurBekle, _cekilSure, _sabir, _sonraGizli, _duvarda, _egim, _ziplama;
        Vector2 _hamleBas, _hamleSon;

        static Aile AileGetir(YaratikId id) => id switch
        {
            YaratikId.Barghest or YaratikId.Kobold or YaratikId.Gremlin => Aile.Alcak,
            YaratikId.Ifrit or YaratikId.Lampad or YaratikId.Wisp => Aile.Suzulen,
            _ => Aile.Dik,
        };

        public Hal Durum { get; private set; } = Hal.Gizli;
        public bool Kopya { get; private set; }
        public bool Sondu { get; private set; }
        public float Mesafe { get; private set; } = 9f;
        public Vector2 Konum2 => _p;
        public Vector2 BasKonum { get; private set; } = new Vector2(999, 999);
        public Vector2 DuvarKonum { get; private set; } = new Vector2(999, 999);
        Vector2 _duvarIleri, _duvarYan;

        TurOyunu _t;
        YaratikId _id;
        Aile _aile;
        GameObject _kok, _olayKok, _golgeKok, _gozKok, _gercekModelGo, _yemKok;
        bool _yemYerVar;
        float _yemKontrol, _yemGuc, _karanlikSure, _tuzSure, _tuzKikirdama;
        float _donusHizi, _oncekiYaw;
        YerAleti _tuz;
        /// <summary>Lampad meşalesinin ya da Ifrit korunun o anki parlaklığı (0–1) ve yeri.</summary>
        public float YemGucu => _yemGuc;
        public Vector2 YemKonumu => _yemKonum;
        /// <summary>Kobold tuzun başında oyalanıyor: robotun biraz daha yaklaşmasına izin verir.</summary>
        public bool TuzBasinda { get; private set; }
        /// <summary>Kobold'un bir tuz yığınında en çok oyalandığı süre (sn).</summary>
        const float TuzOyalanma = 11f;
        Transform _yakalamaHalka, _karanlikIsik, _yemParilti, _golgeBas;
        Transform _gozSol, _gozSag;
        Material _gozMat, _yakalamaHalkaMat, _karanlikIsikMat, _yemMat, _golgeMat;
        Renderer[] _golgeRendler;
        ModelGorunum _golgeMg;
        bool _matHazir, _golgeHazir;
        float _ofke01, _huzur01;
        GorunumKademe _kademe = GorunumKademe.Yok;
        Vector2 _yemKonum;
        ModelGorunum _mg;
        DerinlikliARObjesi _ob;
        Vector2 _p, _hedef;
        float _yaw, _alfa, _hedefAlfa, _gizliSure, _gezSure, _takili, _hiz, _uyanmaHiz = 1f, _zorlukHiz = 1f;
        float _donmaSure, _merakSure;
        bool _yakalandi, _golgeGizli;

        public bool YakalamaDirenci { get; set; }
        public bool AcikSergile { get; set; }
        /// <summary>Saha eğitiminde varlık kendiliğinden kaybolmaz, oyuncu adımı bitirene kadar ortalıkta kalır.</summary>
        public bool Kalici { get; set; }
        /// <summary>Ekranda gerçekten ne kadar seçildiği (0–1): belirme, örtülme ve uzaklık birlikte.</summary>
        public float Gorunurluk01 => _ob != null ? _ob.MevcutGorunurluk : _alfa;
        float _yutT, _yutOlcek = 1f;
        Vector2 _yutBas;
        bool _gecis;
        const float YutulmaSuresi = 0.62f;
        public void Don(float sure) => _donmaSure = Mathf.Max(_donmaSure, sure);
        public void Meraklan(float sure) => _merakSure = Mathf.Max(_merakSure, sure);

        /// <summary>
        /// Aletten sıyrılan ya da vuran yaratık önce geri çekilir. Sonra huyuna göre ya kovalar ya da gözden kaybolur.
        /// Çekilme oyuncunun düşünme, aleti yerden alma ve kaçma payıdır.
        /// </summary>
        public void GeriCekil(float sure, bool sonraKovala, float gizliSure = 12f)
        {
            if (_yakalandi || Durum == Hal.Gizli || Durum == Hal.Kaciyor) return;
            _gecis = false;
            Durum = Hal.Cekiliyor;
            _cekilSure = sure;
            _sonraKovala = sonraKovala;
            _sonraGizli = gizliSure;
            _hedefAlfa = 1f;
            _takili = 0f;
            _egim = _ziplama = 0f;
        }

        void KovalamayaBasla()
        {
            Durum = Hal.Yaklasiyor;
            _gecis = false;
            _sabir = Huylar[(int)_id].sabir * Mathf.Lerp(1f, 1.25f, _zorlukHiz - 0.9f);
            _hedefAlfa = 1f;
            _takili = 0f;
            _vurBekle = Mathf.Max(_vurBekle, 0.5f);
        }

        /// <summary>Gezinen yaratık kışkırtılınca (dibine girilince) saldırıya geçer.</summary>
        public void Kiskirt() { if (Durum == Hal.Geziyor && !_yakalandi) KovalamayaBasla(); }

        public float GercekMesafe => Durum == Hal.Gizli ? Vector2.Distance(_t.BolgeMerkezi, KameraKonum) : Mesafe;
        public bool Gorunur => _alfa > 0.3f && (_ob == null || _ob.MevcutGorunurluk > 0.15f);
        Vector2 KameraKonum => _t.Kaynak != null ? _t.Kaynak.Konum : Vector2.zero;

        public bool EkranIcinde
        {
            get
            {
                var k = Camera.main;
                if (k == null || _kok == null) return false;
                var v = k.WorldToViewportPoint(_kok.transform.position + Vector3.up * 0.1f);
                return v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.02f && v.y < 0.98f;
            }
        }

        public static YaratikAktor Yap(TurOyunu t, YaratikId id, bool kopya)
        {
            var V = StillhouseGorsel.V;
            var tb = Tablo[(int)id];
            int zorluk = t.Ayar != null ? Mathf.Clamp(t.Ayar.Zorluk, 1, 3) : 2;
            float zHiz = zorluk <= 1 ? 0.80f : zorluk == 2 ? 0.94f : 1.10f;
            var a = new YaratikAktor { _t = t, _id = id, _aile = AileGetir(id), Kopya = kopya, _uyanmaHiz = t.UyanikTur ? 1.24f : 1f, _zorlukHiz = zHiz };
            // Yaratık sesi TurOyunu'ndan uzamsal ve huya göre (Karakoncolos sessizliği, Kikimora taklidi) çalınır; ham 3B ses verilmez
            a._kok = StillhouseGorsel.ModelKoku(id.ToString() + (kopya ? "_kopya" : ""), V.yaratikModelleri[(int)id], tb.boy, tb.havada, null, tb.saydam, tb.yuru, t.EfektKok);
            a._mg = a._kok.GetComponent<ModelGorunum>();
            if (a._kok.transform.childCount > 0) a._gercekModelGo = a._kok.transform.GetChild(0).gameObject;

            // Örtülü hâl (15 Ara): her yaratığın kendi bedeninin dokusuz, soluk hayaleti. Sakinken yarı erimiş ve belli
            // belirsizdir, biçimi ancak dikkatle seçilir. Kızdıkça toparlanır ve netleşir.
            a._golgeKok = StillhouseGorsel.ModelKoku("Siluet", V.yaratikModelleri[(int)id], tb.boy, tb.havada, null, 1f, tb.yuru, a._kok.transform);
            a._golgeMg = a._golgeKok.GetComponent<ModelGorunum>();
            if (a._golgeMg != null) { a._golgeMg.Golgesiz = true; a._golgeMg.Derinliksiz = true; }
            a._gozKok = new GameObject("SiluetGozler");
            a._gozKok.transform.SetParent(a._kok.transform, false);
            a._gozMat = StillhouseGorsel.Efekt(new Color(0.88f, 0.96f, 1f, 0f), true, StillhouseGorsel.Yuvarlak, 0.15f);
            a._gozSol = StillhouseGorsel.Parilti(a._gozKok.transform, "GozSol", Vector3.zero, 0f, a._gozMat);
            a._gozSag = StillhouseGorsel.Parilti(a._gozKok.transform, "GozSag", Vector3.zero, 0f, a._gozMat);
            a._yakalamaHalkaMat = StillhouseGorsel.Efekt(new Color(0.96f, 0.76f, 0.34f, 0f), true, StillhouseGorsel.Halka, 0.25f);
            a._yakalamaHalka = StillhouseGorsel.Parilti(a._kok.transform, "YakalamaHalka", new Vector3(0f, 0.18f, 0f), 0f, a._yakalamaHalkaMat);

            // Wisp & Ifrit: far kapalıyken karanlıkta seçilen çok ince davranışsal parıltı (silüet/tür vermez, wiki ipucu)
            if (!kopya && (id == YaratikId.Wisp || id == YaratikId.Ifrit))
            {
                Color kc = id == YaratikId.Wisp ? new Color(0.55f, 0.85f, 1f, 0f) : new Color(1f, 0.48f, 0.14f, 0f);
                a._karanlikIsikMat = StillhouseGorsel.Efekt(kc, true, StillhouseGorsel.Yuvarlak, 0.45f);
                a._karanlikIsik = StillhouseGorsel.Parilti(a._kok.transform, "KaranlikParilti", new Vector3(0f, id == YaratikId.Wisp ? 0.29f : 0.17f, 0f), 0f, a._karanlikIsikMat);
            }
            // Lampad: uzakta yanıp sönen yanıltıcı meşale ışığı, takip edeni bölgesinin dışına çeker (oyun-wiki.md)
            // Ifrit: far kapalıyken karanlıkta uzaktan seçilen soluk kor (oyun-wiki.md)
            if (!kopya && (id == YaratikId.Lampad || id == YaratikId.Ifrit))
            {
                bool lampad = id == YaratikId.Lampad;
                a._yemKok = new GameObject(lampad ? "LampadYemIsik" : "IfritKoru");
                a._yemKok.transform.SetParent(t.EfektKok, false);
                a._yemMat = lampad ? StillhouseGorsel.Efekt(new Color(1f, 0.82f, 0.36f, 0f), true, StillhouseGorsel.Kivilcim, 0.6f)
                                   : StillhouseGorsel.Efekt(new Color(1f, 0.34f, 0.08f, 0f), true, StillhouseGorsel.Yuvarlak, 0.25f);
                a._yemParilti = StillhouseGorsel.Parilti(a._yemKok.transform, lampad ? "mesale" : "kor", new Vector3(0f, lampad ? 0.26f : 0.16f, 0f), 0f, a._yemMat);
                a._yemKonum = t.BolgeMerkezi;
            }
            a._kok.transform.position = new Vector3(0f, -50f, 0f);
            return a;
        }

        void MalzemeleriHazirla()
        {
            var sh = StillhouseGorsel.V?.hayalet;
            if (!_matHazir && _gercekModelGo != null)
            {
                var rendler = _gercekModelGo.GetComponentsInChildren<Renderer>(true);
                if (rendler != null && rendler.Length > 0 && rendler[0].sharedMaterial != null && rendler[0].sharedMaterial.shader == sh)
                    _matHazir = true;
            }
            if (!_golgeHazir && _golgeKok != null)
            {
                // ModelGorunum.Start bedeni ölçüp zemine oturttuktan sonra tek, ortak silüet malzemesi takılır
                var rendler = _golgeKok.GetComponentsInChildren<Renderer>(true);
                if (rendler.Length == 0 || rendler[0].sharedMaterial == null || rendler[0].sharedMaterial.shader != sh) return;
                _golgeRendler = rendler;
                _golgeMat = new Material(sh);
                // Hayalet kendi soluk ışığıyla görünür: karanlıkta da seçilir, farın altında odaya karışmaz
                _golgeMat.SetFloat("_FenerEtkisi", 0.25f);
                foreach (var rd in rendler)
                {
                    var dizi = new Material[Mathf.Max(1, rd.sharedMaterials.Length)];
                    for (int j = 0; j < dizi.Length; j++) dizi[j] = _golgeMat;
                    rd.sharedMaterials = dizi;
                }
                foreach (var tr in _golgeKok.GetComponentsInChildren<Transform>(true))
                    if (_id == YaratikId.Dullahan ? tr.name == "Dullahan_Bas" : tr.name == "Head" || tr.name == "head") { _golgeBas = tr; break; }
                _golgeHazir = true;
            }
        }

        void KademeUygula(GorunumKademe yeni)
        {
            MalzemeleriHazirla();
            // Gerçek 3B model ModelGorunum.Start()'ı bitirmeden pasifleştirme (animasyon donmaz!)
            if (!_matHazir || !_golgeHazir) return;
            if (_kademe == yeni) return;
            _kademe = yeni;
            bool gercekAcik = yeni == GorunumKademe.Tam3B;
            if (_gercekModelGo != null) _gercekModelGo.SetActive(gercekAcik);
            if (_golgeKok != null) _golgeKok.SetActive(!gercekAcik);
            if (_gozKok != null) _gozKok.SetActive(!gercekAcik);
        }

        /// <summary>
        /// Yaratık yalnız kameranın gerçekten açık zemin olarak gördüğü yerde belirebilir: hücre "açık" olmalı,
        /// çevresinde 24 cm engel olmamalı ve robotla arasında engel bulunmamalı. Bilinmeyen yer (mobilya içi) sayılmaz.
        /// </summary>
        bool KuleyeYakin(Vector2 c, Vector2 robot, float yakin = 0.45f)
        {
            foreach (var k in _t.Kuleler)
            {
                var f = c - k.Konum;
                if (f.sqrMagnitude < yakin * yakin) return true;
                // İşaret bir duvara ya da dik bir yüzeye asılıdır: robotun gördüğü işaretin arkasında duracak yer yoktur
                float on = Vector2.Dot(f, k.Normal), robotOn = Vector2.Dot(robot - k.Konum, k.Normal);
                if (on > 0.05f || robotOn < 0.05f) continue;
                var kesisme = Vector2.Lerp(robot, c, robotOn / Mathf.Max(0.01f, robotOn - on)) - k.Konum;
                if (Mathf.Abs(kesisme.x * k.Normal.y - kesisme.y * k.Normal.x) < 0.75f) return true;
            }
            return false;
        }

        bool AcikYerMi(Vector2 c, Vector2 robot, bool gorusDisi = false, float bosluk = 0.30f)
        {
            if (_t.Ev != null && !_t.Ev.AcikZeminMi(c)) return false;
            if (_t.Derinlik != null && !_t.Derinlik.CanliDerinlikAcikMi(new Vector3(c.x, 0f, c.y), 0.16f)) return false;
            var harita = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            if (harita == null) return _t.Ev != null;
            if (!harita.EsyaBirakilabilirMi(new Vector3(c.x, 0f, c.y), 0.14f)) return false;
            if (harita.EnYakinEngelMesafesi(c.x, c.y, 0.36f) < bosluk) return false;
            var d = c - robot;
            float uz = d.magnitude;
            d /= Mathf.Max(uz, 1e-4f);
            for (float m = 0.35f; m < uz; m += 0.06f)
            {
                var ara = robot + d * m;
                if (harita.HucreDurumu(ara.x, ara.y) == -1) return false;
                // Kameranın o an görmediği yönde yol da daha önce açık zemin olarak görülmüş olmalı
                if (gorusDisi && m > 0.5f && harita.AcikOran(ara.x, ara.y, 0.12f) < 0.35f) return false;
            }
            return true;
        }

        /// <summary>
        /// Yaratığı açık zeminde belirtir. Yön serbesttir: merkez robotun bakışına göre açı (180 = tam arka), yelpaze
        /// aranan toplam genişlik. Görüş dışındaki yerler yalnız haritada daha önce açık zemin olarak görüldüyse kullanılır.
        /// </summary>
        public bool Belir(Vector2 robot, float robotYaw, Vector2 bolge, bool saldir, float merkez = 0f, float yelpaze = 76f) =>
            BelirAra(robot, robotYaw, bolge, saldir, merkez, yelpaze, false) || BelirAra(robot, robotYaw, bolge, saldir, merkez, yelpaze, true);

        /// <summary>genis: olağan halkada yer çıkmadıysa biraz daha yakın, biraz daha uzak ve daha dar açıklıklar da denenir.</summary>
        bool BelirAra(Vector2 robot, float robotYaw, Vector2 bolge, bool saldir, float merkez, float yelpaze, bool genis)
        {
            if (_yakalandi) return false;
            // Robot bölgenin içindeyse yaratık bölgenin ortasına çekilmez, dışına biraz taşabilir
            float bolgeCekimi = 0.8f * Mathf.InverseLerp(0.8f, 1.8f, Vector2.Distance(robot, bolge));
            Vector2? enIyi = null;
            float enIyiPuan = float.MinValue;
            for (int i = 0; i < 48; i++)
            {
                float sapma = ((float)_t.Rng.NextDouble() - 0.5f) * yelpaze;
                float mutlakAci = Mathf.Abs(Mathf.DeltaAngle(0f, merkez + sapma));
                bool disarida = mutlakAci > 45f;
                bool tamArka = mutlakAci > 110f;
                // 1.6-2.0 m AR derinlik bandı içinde net belirmesi için 1.10-1.75 m arası; arkadaysa dönme/kaçma payı için daha uzak
                float d = tamArka
                    ? (saldir ? 1.75f : 1.50f) + (float)_t.Rng.NextDouble() * 0.45f
                    : genis ? 0.90f + (float)_t.Rng.NextDouble() * 1.00f : (saldir ? 1.30f : 1.10f) + (float)_t.Rng.NextDouble() * 0.45f;
                float yr = (robotYaw + merkez + sapma) * Mathf.Deg2Rad;
                var c = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * d;
                if (KuleyeYakin(c, robot) || (_t.Derinlik != null && !_t.Derinlik.UstuAcikMi(new Vector3(c.x, 0f, c.y)))) continue;
                if (!AcikYerMi(c, robot, disarida, genis ? 0.22f : 0.30f)) continue;
                float puan = merkez == 0f && yelpaze < 90f ? -Mathf.Abs(sapma) * 0.01f : (float)_t.Rng.NextDouble() * 0.6f;
                if (!saldir) puan -= Vector2.Distance(c, bolge) * bolgeCekimi;
                // Robotun geçtiği yerin yanı kesinlikle açıktır, ölçüm orada yanılmaz
                puan -= Mathf.Clamp(_t.Yol.Uzaklik(c) - 0.30f, 0f, 0.9f) * 0.40f;
                if (puan > enIyiPuan) { enIyiPuan = puan; enIyi = c; }
            }
            if (!enIyi.HasValue) return false;
            _p = enIyi.Value;
            _yaw = Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg;
            Durum = Hal.Geziyor;
            _gecis = false;
            _egim = _ziplama = _duvarda = 0f;
            if (saldir) KovalamayaBasla();
            _hedef = GezmeHedefi(robot, bolge);
            _gezSure = 9.5f;
            _hedefAlfa = 1f;
            _takili = 0f;
            Sondu = false;
            Yerlestir(0f);
            return true;
        }

        /// <summary>Saha eğitimi: varlık plandaki açık noktada belirir (yer, eğitimin kendisi tarafından denetlenmiştir).</summary>
        public void EgitimdeBelir(Vector2 yer, Vector2 robot, bool saldir)
        {
            _p = yer;
            _yaw = Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg;
            Durum = Hal.Geziyor;
            _gecis = false;
            _egim = _ziplama = _duvarda = 0f;
            if (saldir) KovalamayaBasla();
            _hedef = GezmeHedefi(robot, _t.BolgeMerkezi);
            _gezSure = 9.5f;
            _hedefAlfa = 1f;
            _takili = 0f;
            Sondu = false;
            Yerlestir(0f);
        }

        /// <summary>
        /// Oyalanmadan görüşün bir yanından öbür yanına geçer ve gözden kaybolur. Karşı yanda açık zemin yoksa olağan
        /// gezinmesine devam eder. Yerinde duran ya da üstüne yürüyen huydakiler (Barghest, Kikimora) böyle geçmez.
        /// </summary>
        public bool GecipGit(Vector2 robot, float robotYaw)
        {
            if (Durum != Hal.Geziyor || _yakalandi || Kopya || _id == YaratikId.Barghest || _id == YaratikId.Kikimora || MerakliTuz(_p, 2.4f) != null) return false;
            var d = _p - robot;
            float uz = Mathf.Max(d.magnitude, 1.15f);
            float yan = Mathf.DeltaAngle(robotYaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg) >= 0f ? -1f : 1f;
            for (float a = 58f; a >= 26f; a -= 8f)
            {
                float yr = (robotYaw + yan * a) * Mathf.Deg2Rad;
                var c = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * uz;
                if (KuleyeYakin(c, robot) || !AcikYerMi(c, robot, true, 0.22f)) continue;
                _hedef = c;
                _gecis = true;
                _gezSure = Vector2.Distance(_p, c) / (GecisHizi * _zorlukHiz) + 0.8f;
                return true;
            }
            return false;
        }
        const float GecisHizi = 0.46f;

        /// <summary>
        /// Gezinirken robotun üstüne yürümez: hedef robota 1 m'den yakınsa robotun çevresinde, yaratığın bulunduğu tarafta
        /// bir noktaya kayar. Robot bölgenin tam ortasında dursa da yaratık çevresinde dolanır.
        /// </summary>
        Vector2 GezmeHedefi(Vector2 robot, Vector2 istenen)
        {
            if (Vector2.Distance(istenen, robot) >= 1.0f) return istenen;
            var d = _p - robot;
            float aci = Mathf.Atan2(d.x, d.y) + ((float)_t.Rng.NextDouble() - 0.5f) * 1.4f;
            return robot + new Vector2(Mathf.Sin(aci), Mathf.Cos(aci)) * (1.05f + 0.35f * (float)_t.Rng.NextDouble());
        }

        /// <summary>Kobold'un merak ettiği, henüz başında yeterince oyalanmadığı en yakın tuz. Yoksa null.</summary>
        public YerAleti MerakliTuz(Vector2 nereden, float menzil)
        {
            if (_id != YaratikId.Kobold || Kopya) return null;
            YerAleti en = null;
            foreach (var y in _t.Yerdekiler)
            {
                if (y.Tur != TurAleti.Tuz || y.Calinti || y.Bitti || (y == _tuz && _tuzSure >= TuzOyalanma)) continue;
                float d = Vector2.Distance(nereden, new Vector2(y.Konum.x, y.Konum.z));
                if (d < menzil) { menzil = d; en = y; }
            }
            return en;
        }

        /// <summary>Kobold yeni dökülmüş tuzun başına gider, kıkırdayarak bir süre oyalanır (oyun-wiki.md). Yakalamak için iyi andır.</summary>
        void TuzaGit(ref float hiz, float dt)
        {
            var tuz = MerakliTuz(_p, 2.4f);
            if (tuz == null) return;
            if (tuz != _tuz) { _tuz = tuz; _tuzSure = 0f; _tuzKikirdama = 0.4f; }
            var yer = new Vector2(tuz.Konum.x, tuz.Konum.z);
            _hedef = yer;
            _merakSure = 0f;
            _gezSure = Mathf.Max(_gezSure, 1.5f);
            if (Vector2.Distance(_p, yer) > 0.20f) { hiz = Mathf.Max(hiz, 0.26f * _zorlukHiz); return; }
            TuzBasinda = true;
            hiz = 0f;
            _takili = 0f;
            _tuzSure += dt;
            _tuzKikirdama -= dt;
            if (_tuzKikirdama <= 0f)
            {
                _tuzKikirdama = 3.2f;
                _mg?.KlipOynat("Giggle", 1.5f);
                _golgeMg?.KlipOynat("Giggle", 1.5f);
            }
            if (_tuzSure >= TuzOyalanma) { _hedef = GezmeHedefi(KameraKonum, _t.BolgeMerkezi); _gezSure = 3f; }
        }

        /// <summary>Yem ışığı ya da kor yalnız gerçekten açık görülen zeminde durur, mobilyanın ya da duvarın içinde parlamaz.</summary>
        bool YemYeriUygun(Vector2 c)
        {
            if (_t.Ev != null) return _t.Ev.AcikZeminMi(c);
            var h = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            return h == null || (h.HucreDurumu(c.x, c.y) == 1 && h.EnYakinEngelMesafesi(c.x, c.y, 0.20f) >= 0.12f);
        }

        void YemYeriBul()
        {
            if (_yemYerVar && YemYeriUygun(_yemKonum)) return;
            _yemYerVar = false;
            float bas = (float)_t.Rng.NextDouble() * Mathf.PI * 2f;
            foreach (float r in _id == YaratikId.Ifrit ? KorHalkalari : YemHalkalari)
                for (int i = 0; i < 12; i++)
                {
                    float ac = bas + i * (Mathf.PI * 2f / 12f);
                    var aday = _t.BolgeMerkezi + new Vector2(Mathf.Cos(ac), Mathf.Sin(ac)) * r;
                    if (!YemYeriUygun(aday)) continue;
                    _yemKonum = aday;
                    _yemYerVar = true;
                    return;
                }
        }
        static readonly float[] YemHalkalari = { 1.2f, 0.9f, 0.6f }, KorHalkalari = { 0.3f, 0.6f, 0.9f };

        public bool ArkadanGel(Vector2 robot, float robotYaw) => Belir(robot, robotYaw, robot, true, 180f, 170f);

        public void GizliTakip(Vector2 robot, float robotYaw)
        {
            Durum = Hal.Gizli;
            _gizliSure = 30f;
            _hedefAlfa = 0f;
        }

        public void Kac(float gizliSure)
        {
            if (Durum == Hal.Gizli) { _gizliSure = Mathf.Max(_gizliSure, gizliSure); return; }
            Durum = Hal.Kaciyor;
            _gecis = false;
            _gizliSure = gizliSure;
            _hedefAlfa = 0f;
        }

        public void Yakalandi()
        {
            _yakalandi = true;
            Durum = Hal.Kaciyor;
            _gecis = false;
            _yutT = 0f;
            _yutBas = _p;
            _gizliSure = 99999f;
        }

        /// <summary>Yakalanan varlık küçülerek robotun önündeki kancaya çekilir.</summary>
        void Yutul(float dt, Vector2 robot, float robotYaw)
        {
            _yutT = Mathf.Min(1f, _yutT + dt / YutulmaSuresi);
            float e = _yutT * _yutT * (3f - 2f * _yutT) * Mathf.Lerp(0.6f, 1f, _yutT);   // önce direnir, sonra hızlanır
            float yr = robotYaw * Mathf.Deg2Rad;
            var kanca = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 0.22f;
            _p = Vector2.Lerp(_yutBas, kanca, e);
            _ziplama = 0.08f * e;
            _egim = 18f * Mathf.Sin(_yutT * Mathf.PI);
            _yaw += 420f * e * dt;
            _yutOlcek = Mathf.Lerp(1f, 0.10f, e);
            _hedefAlfa = _alfa = _yutT < 0.80f ? Mathf.Max(_alfa, 0.85f) : Mathf.Clamp01((1f - _yutT) / 0.20f);
            if (_yutT >= 1f) { _alfa = _hedefAlfa = 0f; _egim = _ziplama = 0f; Durum = Hal.Gizli; Sondu = true; }
        }

        public void AlevDuvari(Vector2 robot, float robotYaw)
        {
            OlayTemizle();
            float yr = robotYaw * Mathf.Deg2Rad;
            _duvarIleri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            _duvarYan = new Vector2(_duvarIleri.y, -_duvarIleri.x);
            float uzak = 1.15f;
            while (uzak > 0.80f && !YemYeriUygun(robot + _duvarIleri * uzak)) uzak -= 0.10f;
            DuvarKonum = robot + _duvarIleri * uzak;
            _olayKok = new GameObject("AlevDuvari");
            _olayKok.transform.SetParent(_t.EfektKok, false);
            for (int i = -3; i <= 3; i++)
            {
                var c = DuvarKonum + _duvarYan * (i * 0.14f);
                bool zayif = i == 0;
                // Alev dili duvarın ya da mobilyanın içinden çıkmaz
                var hz = _t.Derinlik != null ? _t.Derinlik.Harita : null;
                if (_t.Ev != null ? !_t.Ev.AcikZeminMi(c) : hz != null && hz.KesinEngel(c.x, c.y)) continue;
                var m = StillhouseGorsel.Efekt(zayif ? new Color(1f, 0.45f, 0.15f, 0.45f) : new Color(1f, 0.52f, 0.16f, 0.95f), true, StillhouseGorsel.AlevDili, 0.35f);
                var t = StillhouseGorsel.Parilti(_olayKok.transform, "alev" + i, new Vector3(c.x, 0f, c.y), 1f, m);
                // Diller birbirine geçer, boyları ve yönleri farklıdır: kopya kopya dizilmiş görünmez
                float fark = Mathf.PerlinNoise(i * 3.71f + 0.4f, 5.3f);
                float en = zayif ? 0.14f : 0.24f + 0.10f * fark;
                t.localScale = new Vector3(i % 2 == 0 ? en : -en, en * (zayif ? 1.4f : 1.25f + 0.75f * fark), 1f);
                StillhouseGorsel.YerDortgeni(_olayKok.transform, "isik" + i, 0.42f, StillhouseGorsel.Efekt(new Color(1f, 0.42f, 0.12f, zayif ? 0.10f : 0.22f), true, StillhouseGorsel.Yuvarlak, 0.5f), 0.006f)
                    .transform.position = new Vector3(c.x, 0.006f, c.y);
                var tit = t.gameObject.AddComponent<AlevTitresim>();
                tit.Zayif = zayif;
                tit.Tur = _t;
            }
        }

        public bool AlevDuvariCarptiMi(Vector2 p, bool farAcik)
        {
            if (DuvarKonum.x > 500f) return false;
            var fark = p - DuvarKonum;
            float derin = Mathf.Abs(Vector2.Dot(fark, _duvarIleri));
            float enine = Mathf.Abs(Vector2.Dot(fark, _duvarYan));
            if (derin > 0.22f || enine > 0.48f) return false;
            // Far kapalıyken ortadaki zayıf boşluktan (< 0.15 m) hasarsız geçilir!
            if (!farAcik && enine < 0.16f) return false;
            return true;
        }

        public void BasBirak(Vector2 robot, float robotYaw)
        {
            OlayTemizle();
            float yr = robotYaw * Mathf.Deg2Rad;
            var ileri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            var aday = robot + ileri * 1.55f;
            for (float u = 1.55f; u > 0.9f; u -= 0.1f)
            {
                aday = robot + ileri * u;
                if (YemYeriUygun(aday)) break;
            }
            BasKonum = aday;
            _olayKok = new GameObject("KesikBas");
            _olayKok.transform.SetParent(_t.EfektKok, false);
            _olayKok.transform.position = new Vector3(BasKonum.x, 0f, BasKonum.y);
            // Yerdeki baş, süvarinin kucağında taşıdığı başın ta kendisidir ve robota bakar
            _olayKok.transform.rotation = Quaternion.Euler(0f, robotYaw + 180f, 0f);
            var kaynakBas = BasMesh(out var basDoku);
            var goz = StillhouseGorsel.Efekt(new Color(0.6f, 0.85f, 1f, 0.9f), true, StillhouseGorsel.Yuvarlak);
            if (kaynakBas != null)
            {
                const float s = 0.135f;
                var bg = new GameObject("bas");
                bg.transform.SetParent(_olayKok.transform, false);
                bg.transform.localScale = Vector3.one * s;
                bg.transform.localPosition = new Vector3(0f, -kaynakBas.bounds.min.y * s, 0f);
                bg.AddComponent<MeshFilter>().sharedMesh = kaynakBas;
                var bm = StillhouseGorsel.Hayalet(Color.white, new Color(0.5f, 0.7f, 1f), 0.8f, 0.96f);
                if (basDoku != null) bm.SetTexture("_BaseMap", basDoku);
                bg.AddComponent<MeshRenderer>().sharedMaterial = bm;
                foreach (float x in new[] { -0.10f, 0.10f })
                    StillhouseGorsel.Parilti(bg.transform, "goz", new Vector3(x, 0.07f, 0.40f), 0.13f, goz);
            }
            else
            {
                StillhouseGorsel.Parca(PrimitiveType.Sphere, _olayKok.transform, "bas", new Vector3(0, 0.04f, 0), Vector3.one * 0.08f, StillhouseGorsel.Hayalet(new Color(0.12f, 0.12f, 0.14f), new Color(0.5f, 0.7f, 1f), 1f, 0.9f));
                StillhouseGorsel.Parilti(_olayKok.transform, "goz", new Vector3(0, 0.05f, 0.03f), 0.05f, goz);
            }
            StillhouseGorsel.YerDortgeni(_olayKok.transform, "alan", 2f, StillhouseGorsel.Efekt(new Color(0.4f, 0.6f, 1f, 0.12f), true, StillhouseGorsel.Halka));
        }

        /// <summary>Dullahan modelindeki kesik başın ağı ve dokusu.</summary>
        static Mesh BasMesh(out Texture doku)
        {
            doku = null;
            var model = StillhouseGorsel.V.yaratikModelleri[(int)YaratikId.Dullahan];
            if (model == null) return null;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.name != "Dullahan_Bas") continue;
                var mr = f.GetComponent<MeshRenderer>();
                var m = mr != null ? mr.sharedMaterial : null;
                if (m != null)
                    foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                        if (m.HasProperty(ad) && (doku = m.GetTexture(ad)) != null) break;
                return f.sharedMesh;
            }
            return null;
        }

        public void OlayTemizle()
        {
            if (_olayKok != null) Object.Destroy(_olayKok);
            _olayKok = null;
            BasKonum = DuvarKonum = new Vector2(999, 999);
        }

        public void Yok()
        {
            OlayTemizle();
            if (_yemKok != null) Object.Destroy(_yemKok);
            if (_kok != null) Object.Destroy(_kok);
        }

        public void Guncelle(float dt, Vector2 robot, float robotYaw, bool hareket, bool far, bool saklan, float farAcikSure = 0f)
        {
            if (_kok == null) return;
            if (_ob == null) _ob = _kok.GetComponent<DerinlikliARObjesi>();
            if (Kopya && !_golgeGizli)
            {
                var g = _kok.transform.Find("TemasGolgesi");
                if (g != null) { g.localScale = Vector3.zero; _golgeGizli = true; }
            }
            Mesafe = Vector2.Distance(_p, robot);
            _karanlikSure = far ? 0f : _karanlikSure + dt;
            TuzBasinda = false;
            // Kikimora robot ilerlerken olduğu yerde taş kesilir, tekerlekler durunca çözülür
            // Yerinde dönmek de tekerlek hareketidir
            if (dt > 0f) _donusHizi = Mathf.Lerp(_donusHizi, Mathf.Abs(Mathf.DeltaAngle(_oncekiYaw, robotYaw)) / dt, 1f - Mathf.Exp(-8f * dt));
            _oncekiYaw = robotYaw;
            bool tas = _id == YaratikId.Kikimora && (hareket || _donusHizi > 14f) && !YakalamaDirenci && (Durum == Hal.Geziyor || Durum == Hal.Yaklasiyor);
            if (_mg != null) _mg.Donuk = tas;
            if (_golgeMg != null) _golgeMg.Donuk = tas;
            if (_donmaSure > 0f) _donmaSure = Mathf.Max(0f, _donmaSure - dt);
            if (_merakSure > 0f) _merakSure = Mathf.Max(0f, _merakSure - dt);
            var tb = Tablo[(int)_id];
            float hiz = 0f;
            switch (Durum)
            {
                case Hal.Gizli:
                    _hedefAlfa = 0f;
                    _gizliSure -= dt;
                    break;
                case Hal.Geziyor:
                    if (YakalamaDirenci)
                    {
                        // Yakalama kilidi altındayken yaratık kaybolup kaçmaz, robotun önünde direnir
                        _gezSure = Mathf.Max(_gezSure, 2.0f);
                        _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg, 260f * dt);
                        hiz = 0f;
                        break;
                    }
                    if (_id == YaratikId.Wisp && far && Mesafe < 1.6f) { Kac(12f); break; }
                    if (Kalici) { _gezSure = Mathf.Max(_gezSure, 3f); _takili = Mathf.Min(_takili, 0.5f); }
                    _gezSure -= dt;
                    if (_gecis)
                    {
                        // Geçip gider: hedefe varınca ya da yolu kapanınca kaybolur
                        hiz = _donmaSure > 0f ? 0f : GecisHizi * _zorlukHiz;
                        if (hiz > 0f && !Yuru(_hedef, hiz, dt)) _takili += dt;
                        if (_gezSure <= 0f || _takili > 0.6f || Vector2.Distance(_p, _hedef) < 0.2f) Kac(12f);
                        break;
                    }
                    if (Vector2.Distance(_p, _hedef) < 0.2f)
                    {
                        float a = (float)_t.Rng.NextDouble() * Mathf.PI * 2f;
                        _hedef = GezmeHedefi(robot, _t.BolgeMerkezi + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f);
                    }
                    hiz = _donmaSure > 0f || tas ? 0f : tb.hiz * _zorlukHiz * (_merakSure > 0f ? 0.35f : 0.6f);
                    if (_id == YaratikId.Kikimora)
                    {
                        // Robot durunca sessizce ona doğru süzülür, dibine kadar girmez
                        _hedef = robot;
                        if (Mesafe < 0.95f) hiz = 0f;
                    }
                    else if (_id == YaratikId.Kobold && !Kopya) TuzaGit(ref hiz, dt);
                    if (hiz > 0f && Yuru(_merakSure > 0f ? robot : _hedef, hiz, dt) == false) _takili += dt;
                    if (_gezSure <= 0f || _takili > 1.8f) Kac(12f);
                    break;
                case Hal.Yaklasiyor:
                    _vurBekle = Mathf.Max(0f, _vurBekle - dt);
                    if (YakalamaDirenci)
                    {
                        // Aktif yakalama kilidi yaratığı 0.85 m'de tutar: direnir ama kilitliyken gelip vuramaz
                        _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg, 260f * dt);
                        hiz = Mesafe <= 0.85f ? 0f : KovalamaHizi(hareket, far) * 0.20f;
                        if (hiz > 0f) Yuru(robot, hiz, dt);
                        break;
                    }
                    if (_id == YaratikId.Kobold && far && farAcikSure > 1.4f) { Kac(11f); break; } // sürekli far gözünü kamaştırır, kısa yanıp sönme meraklandırır
                    if (_id == YaratikId.Wisp && far) { Kac(12f); break; }
                    _sabir -= dt;
                    if (saklan || Mesafe > 2.45f || _sabir <= 0f) { Kac(10f); break; }
                    hiz = _donmaSure > 0f || tas ? 0f : KovalamaHizi(hareket, far);                // Changeling aynada bir an donar
                    if (!Kopya && Mesafe < VurMesafe && _vurBekle <= 0f && _donmaSure <= 0f && !tas)
                    {
                        var h = Huylar[(int)_id];
                        Durum = Hal.Vuruyor;
                        _vurT = 0f;
                        _hamleBitti = _isabetOldu = false;
                        _vurusBasladi = true;
                        float toplam = h.hazirlik / Mathf.Sqrt(_zorlukHiz * _uyanmaHiz) + HamleSuresi + 0.5f;
                        _mg?.KlipOynat(h.klip, toplam);
                        _golgeMg?.KlipOynat(h.klip, toplam);
                        hiz = 0f;
                        break;
                    }
                    if (Mesafe <= VurMesafe * 0.85f) hiz = 0f;
                    if (hiz > 0f && !Yuru(robot, hiz, dt)) { _takili += dt; if (_takili > 3f) Kac(8f); }
                    else _takili = 0f;
                    break;
                case Hal.Vuruyor:
                    if (YakalamaDirenci) { _egim = _ziplama = 0f; Durum = Hal.Yaklasiyor; break; }
                    if (saklan || (_id == YaratikId.Wisp && far)) { _egim = _ziplama = 0f; Kac(10f); break; }
                    VurusAdimi(dt, robot);
                    break;
                case Hal.Cekiliyor:
                    _egim = Mathf.MoveTowards(_egim, 0f, dt * 90f);
                    _ziplama = Mathf.MoveTowards(_ziplama, 0f, dt * 0.4f);
                    _cekilSure -= dt;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg, 200f * dt);
                    if (Mesafe < 1.45f && _cekilSure > 0.25f)
                    {
                        float bakis = _yaw;
                        hiz = 0.48f;
                        Yuru(_p + (_p - robot).normalized, hiz, dt);
                        _yaw = bakis;      // robota bakarak geri geri çekilir
                    }
                    if (_cekilSure <= 0f) { if (_sonraKovala && !saklan) KovalamayaBasla(); else Kac(_sonraGizli); }
                    break;
                case Hal.Kaciyor:
                    if (_yakalandi) { Yutul(dt, robot, robotYaw); break; }
                    hiz = Mathf.Max(tb.hiz, 0.30f);
                    _egim = _ziplama = 0f;
                    var uzak = _p + (_p - robot).normalized;
                    Yuru(uzak, hiz, dt);
                    _hedefAlfa = 0f;
                    if (_alfa < 0.02f) { Durum = Hal.Gizli; Sondu = true; }
                    break;
            }
            // Robotun içinde durmaz: hamle dışında en az 30 cm uzakta kalır
            var ayri = _p - robot;
            if (Durum != Hal.Gizli && Durum != Hal.Vuruyor && !_yakalandi && ayri.sqrMagnitude < EnYakin * EnYakin)
            {
                if (ayri.sqrMagnitude < 1e-4f) ayri = new Vector2(Mathf.Sin(robotYaw * Mathf.Deg2Rad), Mathf.Cos(robotYaw * Mathf.Deg2Rad));
                _p = robot + ayri.normalized * EnYakin;
            }
            // Harita sonradan orada duvar ya da mobilya olduğunu kesinleştirirse içinde beklemez, hemen silinir
            var hrt = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            bool icinde = hrt != null && Durum != Hal.Gizli && Durum != Hal.Kaciyor && Mesafe > 0.45f && hrt.KesinEngel(_p.x, _p.y);
            _duvarda = icinde ? _duvarda + dt : 0f;
            if (_duvarda > 0.35f && !YakalamaDirenci) { _duvarda = 0f; Kac(5f); }
            bool direnis = YakalamaDirenci && !Kopya && Durum != Hal.Gizli;
            _mg?.DirenisAyarla(direnis);
            _golgeMg?.DirenisAyarla(direnis);
            // Wisp yalnız far kapalıyken görünür; far açıkken yakınsa kaçar
            float gorunurluk = _hedefAlfa;
            if (_id == YaratikId.Wisp && far && !_yakalandi) gorunurluk = 0f;
            _alfa = Mathf.MoveTowards(_alfa, gorunurluk, dt / 0.6f);
            // 4 Kademeli doğal görünürlük (kızgınlığa ve yakalamaya bağlı — her yaratık kendi bedeninin soluk hayaletiyle):
            // 1: Yarı erimiş soluk hayalet -> 2: Toparlanan hayalet + parlayan gözler -> 3: Öfkeli saldırıda karanlık sisli 3B -> 4: Yakalama kilidinde %100 3B
            bool yakalamaAcik = !Kopya && _t.YakalamaBasili && _t.YakalamaDolum > 0.14f
                && (_t.YakalamaDurum == YakalamaDurumu.Aktif || _t.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi);
            bool ortusuz = !Kopya && (_t.YakalamaZayifladi || _yakalandi || yakalamaAcik);
            float kizginlik = _t.Ilgi01;
            GorunumKademe hedefKademe;
            if (AcikSergile || ortusuz)
                hedefKademe = GorunumKademe.Tam3B;
            else if (!Kopya && ((Tehlikeli && Mesafe < 1.15f) || Durum == Hal.Vuruyor || kizginlik >= 0.84f))
                hedefKademe = GorunumKademe.Ofke3B;
            else if (kizginlik >= 0.42f || Tehlikeli)
                hedefKademe = GorunumKademe.Huzursuz;
            else
                hedefKademe = GorunumKademe.Sakli;

            KademeUygula(hedefKademe);
            SiluetGuncelle(hedefKademe, dt);
            // Kademe 4 (Yakalama Kilidi): altın enerji halkası etrafında parlar
            if (_yakalamaHalka != null && _yakalamaHalkaMat != null)
            {
                if (hedefKademe == GorunumKademe.Tam3B && yakalamaAcik)
                {
                    float yNabiz = 0.92f + 0.14f * Mathf.Sin(Time.time * 7f);
                    _yakalamaHalka.localPosition = new Vector3(0f, tb.boy * 0.55f + tb.havada, 0f);
                    _yakalamaHalka.localScale = Vector3.one * (Mathf.Max(0.28f, tb.boy * 1.35f) * yNabiz);
                    _yakalamaHalkaMat.SetColor("_BaseColor", new Color(0.98f, 0.78f, 0.36f, 0.62f * _alfa));
                }
                else
                {
                    _yakalamaHalka.localScale = Vector3.zero;
                }
            }
            // Wisp ve Ifrit karanlıkta soluk parlar (wiki huyu). Ifrit'in koru hayaletken sönük, örtüsüzken belirgindir
            if (_karanlikIsik != null && _karanlikIsikMat != null)
            {
                bool goster = !_yakalandi && _alfa > 0.08f && !far;
                float guc = goster ? _alfa * (0.62f + 0.28f * Mathf.Sin(Time.time * (_id == YaratikId.Wisp ? 3.8f : 7.2f))) : 0f;
                if (_id == YaratikId.Ifrit && hedefKademe != GorunumKademe.Tam3B) guc *= 0.55f;
                _karanlikIsik.localScale = Vector3.one * (guc > 0.02f ? (_id == YaratikId.Wisp ? 0.16f : 0.20f) * (0.85f + 0.22f * guc) : 0f);
                Color kc = _id == YaratikId.Wisp ? new Color(0.55f, 0.85f, 1f, guc * 0.58f) : new Color(1f, 0.46f, 0.14f, guc * 0.56f);
                _karanlikIsikMat.SetColor("_BaseColor", kc);
            }
            // Lampad'ın yanıltıcı meşalesi robot peşinden geldikçe bölgesinin dışına doğru süzülür.
            // Ifrit'in koru yerinde durur, yalnız far bir süredir kapalıyken uzaktan seçilir, yanına gelince söner.
            if (_yemKok != null && _yemMat != null)
            {
                bool kor = _id == YaratikId.Ifrit;
                float yemD = Vector2.Distance(robot, _yemKonum);
                bool yemAktif = !saklan && !_yakalandi && Durum == Hal.Gizli && Vector2.Distance(robot, _t.BolgeMerkezi) < (kor ? 6f : 3.8f) && (!kor || _karanlikSure > 1.2f);
                _yemKontrol -= dt;
                if (yemAktif && _yemKontrol <= 0f) { _yemKontrol = 1f; YemYeriBul(); yemD = Vector2.Distance(robot, _yemKonum); }
                yemAktif &= _yemYerVar && (!kor || yemD > 0.95f);
                _yemGuc = Mathf.MoveTowards(_yemGuc, yemAktif ? 1f : 0f, dt / (kor ? 1.4f : 0.5f));
                if (!kor && yemAktif && yemD < 1.35f)
                {
                    var kacYon = (_yemKonum - _t.BolgeMerkezi).normalized;
                    if (kacYon.sqrMagnitude < 0.01f) kacYon = (robot - _t.BolgeMerkezi).normalized;
                    var aday = _yemKonum + kacYon * (0.48f * dt);
                    if (YemYeriUygun(aday)) _yemKonum = aday;
                }
                if (_yemGuc <= 0.01f) _yemParilti.localScale = Vector3.zero;
                else if (kor)
                {
                    float nabiz = 0.45f + 0.55f * Mathf.PerlinNoise(Time.time * 1.7f, 4.2f);
                    _yemKok.transform.position = new Vector3(_yemKonum.x, 0f, _yemKonum.y);
                    _yemParilti.localScale = Vector3.one * (0.10f + 0.05f * nabiz);
                    _yemMat.SetColor("_BaseColor", new Color(1f, 0.34f, 0.08f, nabiz * 0.62f * _yemGuc));
                }
                else
                {
                    float nabiz = Mathf.Clamp01(0.35f + 0.65f * Mathf.Sin(Time.time * 2.6f));
                    _yemKok.transform.position = new Vector3(_yemKonum.x, 0.04f * Mathf.Sin(Time.time * 2.1f), _yemKonum.y);
                    _yemParilti.localScale = Vector3.one * (0.14f + 0.08f * nabiz);
                    _yemMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.38f, nabiz * 0.82f * _yemGuc));
                }
            }
            Yerlestir(hiz);
        }

        /// <summary>Huya göre kovalama hızı: Dullahan motor sesine, Ifrit fara, Kikimora hareketsizliğe, Gremlin harekete bakar.</summary>
        float KovalamaHizi(bool hareket, bool far)
        {
            float v = Huylar[(int)_id].hiz * _uyanmaHiz * _zorlukHiz;
            switch (_id)
            {
                case YaratikId.Kikimora: if (hareket) v = 0f; break;
                case YaratikId.Dullahan:
                    var r = _t.Robot;
                    v *= !hareket ? 0.35f : r.AktifVites == Vites.Yavas ? 0.55f : r.AktifVites == Vites.Hizli ? 1.30f : 1f;
                    break;
                case YaratikId.Ifrit: if (far) v *= 1.30f; break;
                case YaratikId.Lampad: if (far) v *= 0.45f; break;
                case YaratikId.Gremlin: if (!hareket) { v *= 0.45f; _sabir -= Time.deltaTime * 2f; } break;
            }
            return Kopya ? v * 0.5f : v;
        }

        /// <summary>
        /// Vuruş: gerilir (geri yaylanır, kaçma payı), sonra öne atılır. Atıldığı anda robot hâlâ menzildeyse isabet eder,
        /// geri çekilmişse ıskalar ve bir an açıkta kalır.
        /// </summary>
        void VurusAdimi(float dt, Vector2 robot)
        {
            var h = Huylar[(int)_id];
            float hazirlik = h.hazirlik / Mathf.Sqrt(_zorlukHiz * _uyanmaHiz);
            _vurT += dt;
            var yon = robot - _p;
            float uz = yon.magnitude;
            yon = uz > 1e-3f ? yon / uz : new Vector2(Mathf.Sin(_yaw * Mathf.Deg2Rad), Mathf.Cos(_yaw * Mathf.Deg2Rad));
            if (_vurT < hazirlik)
            {
                float k = _vurT / hazirlik;
                _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(yon.x, yon.y) * Mathf.Rad2Deg, 220f * dt);
                _egim = Mathf.Lerp(0f, -14f, Mathf.SmoothStep(0f, 1f, k));
                _hamleBas = _p;
                _hamleSon = _p + yon * Mathf.Clamp(uz - 0.20f, 0f, HamleBoyu);
                return;
            }
            float hk = Mathf.Clamp01((_vurT - hazirlik) / HamleSuresi);
            if (!_hamleBitti)
            {
                _p = Vector2.Lerp(_hamleBas, _hamleSon, 1f - (1f - hk) * (1f - hk));
                _ziplama = Mathf.Sin(hk * Mathf.PI) * 0.07f;
                _egim = Mathf.Lerp(-14f, 20f, hk);
                if (hk < 1f) return;
                _hamleBitti = true;
                _isabetOldu = Vector2.Distance(_p, robot) < IsabetMesafe;
                _vurusSonucu = _isabetOldu ? Vurus.Isabet : Vurus.Iska;
                _vurBekle = 1.8f;
                return;
            }
            _ziplama = 0f;
            _egim = Mathf.MoveTowards(_egim, 0f, dt * 60f);
            // Iskalayınca bir an dengesini toplar, sonra kovalamaya döner (isabette TurOyunu geri çeker)
            if (_vurT > hazirlik + HamleSuresi + 0.9f) { Durum = Hal.Yaklasiyor; _egim = 0f; }
        }

        /// <summary>Hayaletin solukluğu ve gözleri. Kademeler arası renk ve saydamlık yumuşak geçer, ani değişim olmaz.</summary>
        void SiluetGuncelle(GorunumKademe hedef, float dt)
        {
            if (_golgeKok == null || !_golgeKok.activeSelf) return;
            bool ofke = hedef == GorunumKademe.Ofke3B;
            bool gozAcik = hedef == GorunumKademe.Huzursuz || ofke;
            _ofke01 = Mathf.MoveTowards(_ofke01, ofke ? 1f : 0f, dt * 1.6f);
            _huzur01 = Mathf.MoveTowards(_huzur01, gozAcik ? 1f : 0f, dt * 1.2f);
            if (_golgeMat != null)
            {
                // Sakinken soluk ve yarı erimiş, huzursuzlaşınca toparlanır, öfkede kenarı kızarır
                _golgeMat.SetFloat("_GovdeAlfa", Mathf.Lerp(Mathf.Lerp(0.40f, 0.58f, _huzur01), 0.84f, _ofke01));
                _golgeMat.SetFloat("_YumusakKenar", Mathf.Lerp(Mathf.Lerp(0.80f, 0.45f, _huzur01), 0.15f, _ofke01));
                _golgeMat.SetColor("_BaseColor", Color.Lerp(new Color(0.15f, 0.19f, 0.23f, 1f), new Color(0.085f, 0.075f, 0.085f, 1f), _ofke01));
                _golgeMat.SetColor("_ShadeColor", new Color(0.35f, 0.38f, 0.45f, 1f));
                _golgeMat.SetColor("_RimColor", Color.Lerp(new Color(0.42f, 0.55f, 0.66f, 1f), new Color(0.85f, 0.22f, 0.12f, 1f), _ofke01));
                _golgeMat.SetFloat("_RimPower", 2.4f);
                _golgeMat.SetFloat("_RimStrength", Mathf.Lerp(Mathf.Lerp(0.40f, 0.65f, _huzur01), 0.85f, _ofke01));
            }
            if (_gozSol == null || _gozSag == null) return;
            var kam = Camera.main;
            bool yuzuDonuk = kam == null || Vector3.Dot(_kok.transform.forward, (kam.transform.position - _kok.transform.position).normalized) > -0.05f;
            float g = yuzuDonuk ? _huzur01 * _alfa * (_ob != null ? _ob.MevcutGorunurluk : 1f) : 0f;
            if (g < 0.02f) { _gozSol.localScale = _gozSag.localScale = Vector3.zero; return; }
            // Gözler baş kemiğine kilitlidir, yürürken yüzde kalır. Başı olmayan Wisp'te göz yoktur
            if (_golgeBas == null) { _gozSol.localScale = _gozSag.localScale = Vector3.zero; return; }
            Vector3 bas = _kok.transform.InverseTransformPoint(_golgeBas.position);
            float olcek = Tablo[(int)_id].boy / (_aile == Aile.Alcak ? 0.24f : _aile == Aile.Suzulen ? 0.33f : 0.30f);
            float yukari = (_aile == Aile.Alcak ? 0.018f : _aile == Aile.Suzulen ? 0.022f : 0.024f) * olcek;
            float ileri = (_aile == Aile.Alcak ? 0.048f : _aile == Aile.Suzulen ? 0.032f : 0.024f) * olcek;
            float aralik = (_aile == Aile.Dik ? 0.011f : _aile == Aile.Suzulen ? 0.013f : 0.015f) * olcek;
            // Başı alın hizasında modellenmiş türlerde gözler aşağı, yüzün ortasına iner
            if (_id == YaratikId.Ifrit) yukari = -0.010f;
            Vector3 merkez = bas + new Vector3(0f, yukari, ileri);
            _gozSol.localPosition = merkez + new Vector3(-aralik, 0f, 0f);
            _gozSag.localPosition = merkez + new Vector3(aralik, 0f, 0f);
            if (_id == YaratikId.Dullahan)
            {
                // Gözler atta ya da boş yakada değil, kucaktaki kesik başın yüzündedir ve başla birlikte döner
                _gozSol.position = _golgeBas.TransformPoint(new Vector3(-0.10f, 0.07f, 0.37f));
                _gozSag.position = _golgeBas.TransformPoint(new Vector3(0.10f, 0.07f, 0.37f));
            }
            // Arada bir göz kırpar
            float kirp = Mathf.Repeat(Time.time + _p.x * 3f, 4.3f) < 0.13f ? 0.15f : 1f;
            float boyut = Mathf.Lerp(0.014f, 0.018f, _ofke01);
            _gozSol.localScale = _gozSag.localScale = new Vector3(boyut, boyut * kirp, boyut);
            _gozMat.SetColor("_BaseColor", Color.Lerp(new Color(0.80f, 0.96f, 1.12f, g), new Color(1.35f, 0.32f, 0.18f, g), _ofke01));
        }

        bool Yuru(Vector2 hedef, float hiz, float dt)
        {
            var d = hedef - _p;
            if (d.magnitude < 0.02f || hiz <= 0f) return true;
            var harita = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            var robot = KameraKonum;
            float istenen = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            // Kikimora gezinirken de robota süzülür, o yüzden yolu kovalama gibi aranır
            bool pesinde = Durum == Hal.Yaklasiyor || (_id == YaratikId.Kikimora && Durum == Hal.Geziyor);
            foreach (float sap in pesinde || Durum == Hal.Cekiliyor ? GenisSapmalar : Sapmalar)
            {
                float yr = (istenen + sap) * Mathf.Deg2Rad;
                var yon = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
                var ileri = _p + yon * 0.10f;
                if (_t.Ev != null && !_t.Ev.AcikZeminMi(ileri)) continue;
                if (!pesinde && KuleyeYakin(ileri, robot, 0.26f)) continue;
                if (harita != null)
                {
                    int h = harita.HucreDurumu(ileri.x, ileri.y);
                    // Kovalarken tek karelik derinlik yanılması yolu kesmez, yalnız kesinleşmiş engel durdurur
                    if (pesinde ? harita.KesinEngel(ileri.x, ileri.y) : h == -1) continue;
                    if (!pesinde && harita.EnYakinEngelMesafesi(ileri.x, ileri.y, 0.22f) < 0.16f) continue;
                    // Mobilyanın içi haritada "bilinmiyor" kalır: oraya girilmez. Robotun dibi kameranın altında
                    // kaldığı için bilinmeyebilir, robot zaten oradan geçtiği için orası açıktır.
                    // Açık zeminin ortasındaki tek tük ölçülmemiş hücre yolu kesmez (yaratık yerinde takılıp vazgeçiyordu).
                    if (h == 0 && _t.Ev == null && Vector2.Distance(ileri, robot) > 0.50f && harita.AcikOran(ileri.x, ileri.y, 0.12f) < 0.35f) continue;
                }
                _p += yon * (hiz * dt);
                _yaw = Mathf.MoveTowardsAngle(_yaw, istenen + sap, 240f * dt);
                return true;
            }
            return false;
        }
        static readonly float[] Sapmalar = { 0f, 35f, -35f, 70f, -70f };
        static readonly float[] GenisSapmalar = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 110f, -110f };

        void Yerlestir(float hiz)
        {
            float titre = YakalamaDirenci ? 0.010f * Mathf.Sin(Time.time * 31f) : 0f;
            _kok.transform.SetPositionAndRotation(new Vector3(_p.x + titre, _ziplama, _p.y), Quaternion.Euler(_egim, _yaw, 0f));
            if (_yakalandi) _kok.transform.localScale = Vector3.one * _yutOlcek;
            bool kos = (Durum == Hal.Yaklasiyor || _gecis) && hiz > 0.22f;
            _mg?.HareketAyarla(hiz, kos);
            _golgeMg?.HareketAyarla(hiz, kos);
            // Sakin hayalet yarı erimiş durur, kızdıkça bütünleşir
            if (_ob != null) _ob.SenaryoAlfa = _alfa * (_kademe == GorunumKademe.Tam3B ? 1f : Mathf.Lerp(0.80f, 1f, Mathf.Max(_huzur01, _ofke01)));
        }
    }

    /// <summary>Alev duvarının dilleri; zayıf yer far kapalıyken sönükleşip geçiş boşluğunu gösterir.</summary>
    public sealed class AlevTitresim : MonoBehaviour
    {
        public bool Zayif;
        public TurOyunu Tur;
        Vector3 _o;
        void Start() => _o = transform.localScale;
        void Update()
        {
            float s = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 6f, transform.position.x * 10f);
            bool zayifAcik = Zayif && Tur != null && Tur.Robot != null && !Tur.Robot.FarAcik;
            s *= zayifAcik ? 0.28f : 1f;
            // Yalnız boyu oynar, tabanı zeminde kalır
            transform.localScale = new Vector3(_o.x * Mathf.Lerp(1f, s, 0.35f), _o.y * s, 1f);
            var p = transform.position;
            transform.position = new Vector3(p.x, _o.y * s * 0.48f, p.z);
        }
    }
}
