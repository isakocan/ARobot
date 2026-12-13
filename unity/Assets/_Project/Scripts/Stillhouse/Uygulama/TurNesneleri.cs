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
        public float Omur = 85f;
        public bool Sondu, Bitti, Calinti, YakinUyarildi, FarUyarildi, GercekTepkiAldi, Tasindi;
        public Slot CalintiSlot;
        public float Uzakta, YakinSure, FarsizSure;
        public readonly List<string> Denemeler = new List<string>();

        Transform _alev, _bant, _isik, _model, _duman, _halka;
        Transform _zeminIsik;
        Material _zeminIsikMat;
        Material _alevMat, _bantMat, _isikMat, _izMat, _dumanMat, _halkaMat;
        Renderer _iz;
        float _izAlfa = 0.80f, _izIsik = 0.3f;
        float _harla, _titre, _cinla, _bantGuc, _ampul, _dumanSure, _tuzParla;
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
                SonrakiDeneme = (t.Ayar != null && t.Ayar.Egitim ? 4.0f : 7.0f) + (float)t.Rng.NextDouble() * 4.0f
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
                    y._dumanMat = StillhouseGorsel.Efekt(new Color(0.70f, 0.88f, 1f, 0f), true, StillhouseGorsel.Yuvarlak, 0.4f);
                    y._duman = StillhouseGorsel.Parilti(k, "duman", new Vector3(0f, y._boy * 1.1f, 0f), 0f, y._dumanMat);
                    break;
                case TurAleti.Tuz:
                    // Tuz şişesi yere bırakılmaz, içindeki tuz yere genişçe saçılır (halının üstünde net görünür!)
                    y._model.gameObject.SetActive(false);
                    y._izMat = StillhouseGorsel.Efekt(Color.white, false, StillhouseGorsel.TuzIzi(null), 0.55f);
                    y._iz = StillhouseGorsel.YerDortgeni(k, "tuz", 0.40f, y._izMat, 0.015f);
                    break;
                case TurAleti.Prizma:
                    y._bantMat = StillhouseGorsel.Efekt(new Color(1, 1, 1, 0), true, StillhouseGorsel.Kivilcim);
                    y._bant = StillhouseGorsel.Parilti(k, "bant", new Vector3(0f, y._boy * 0.72f, 0f), 0f, y._bantMat);
                    break;
                case TurAleti.Diyapazon:
                    y._halkaMat = StillhouseGorsel.Efekt(new Color(0.88f, 0.92f, 1f, 0f), true, StillhouseGorsel.Halka);
                    y._halka = StillhouseGorsel.YerDortgeni(k, "sesHalka", 0.01f, y._halkaMat, 0.032f).transform;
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
            if (_iz != null) _iz.transform.localScale = Vector3.one * (kim.HasValue ? 0.56f : 0.50f);
            _tuzParla = kim.HasValue ? 1.5f : 0.7f;
        }

        public void Tasi(Vector3 fark)
        {
            Konum += fark;
            if (Kok != null) Kok.transform.position = Konum;
        }

        void ZeminIsigi(float guc, Color renk)
        {
            if (_zeminIsik == null) return;
            _zeminIsik.localScale = guc > 0.01f ? new Vector3(0.75f, 0.75f, 1f) : Vector3.zero;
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
            if (!_erimeKapali && Kok.TryGetComponent<DerinlikliARObjesi>(out var ob)) { ob.EsyayaGirinceErisin = false; ob.MenzilCarpani = 1.5f; _erimeKapali = true; }
            if (_kayiyor)
            {
                Konum = Vector3.Lerp(Konum, _hedefKonum, 1f - Mathf.Exp(-3f * dt));
                if ((Konum - _hedefKonum).sqrMagnitude < 1e-7f) { Konum = _hedefKonum; _kayiyor = false; }
                Kok.transform.position = Konum;
            }
            float z = Time.time;
            if (Calinti)
            {
                _isik.localScale = Vector3.one * (0.1f + 0.05f * Mathf.Sin(z * 6f));
                return;
            }
            if (Tur == TurAleti.Mum)
            {
                if (!Sondu) Omur -= dt;
                _harla = Mathf.MoveTowards(_harla, 0f, dt * 0.14f);
                _titre = Mathf.MoveTowards(_titre, 0f, dt);
                _dumanSure = Mathf.MoveTowards(_dumanSure, 0f, dt);
                float erime = Mathf.Clamp01(Omur / 85f);
                float s = Sondu ? 0f : (0.020f + 0.042f * _harla) * (1f + 0.15f * Mathf.PerlinNoise(z * 8f, 0f)) * (_titre > 0f ? (Mathf.PerlinNoise(z * 25f, 1f) > 0.5f ? 0.22f : 1.05f) : 1f);
                _alev.localScale = new Vector3(s * 0.78f, s * 1.48f, s);
                _alev.localPosition = new Vector3(0f, _boy * 1.04f, 0f);
                // ModelGorunum'un _model.localScale'ını ASLA ezme — erimeyi kök üzerinden uygula!
                Kok.transform.localScale = new Vector3(1f, Mathf.Lerp(0.55f, 1f, erime), 1f);
                _alevMat.SetColor("_BaseColor", Color.Lerp(new Color(1f, 0.62f, 0.22f), new Color(1f, 0.88f, 0.45f), _harla * 0.5f) * (1.25f + _harla * 1.2f));
                _isik.localScale = Vector3.one * (Sondu ? (_dumanSure > 0f && _sogukDuman ? 0.14f * (_dumanSure / 2.6f) : 0f) : 0.075f + 0.060f * _harla);
                _isikMat.SetColor("_BaseColor", Sondu && _sogukDuman ? new Color(0.55f, 0.85f, 1f, 0.55f) : new Color(1f, 0.62f, 0.24f, 0.36f + _harla * 0.18f));
                ZeminIsigi(Sondu ? 0f : (0.15f + 0.22f * _harla) * (0.86f + 0.14f * Mathf.PerlinNoise(z * 7f, 3f)) * (_titre > 0f ? 0.6f : 1f), new Color(1f, 0.55f, 0.22f));
                if (_duman != null && _dumanMat != null)
                {
                    float d01 = _dumanSure / 2.6f;
                    float yuksel = 1f - d01;
                    _duman.localPosition = new Vector3(Mathf.Sin(z * 3.5f) * 0.014f * yuksel, _boy * 1.05f + yuksel * 0.16f, 0f);
                    _duman.localScale = Vector3.one * (d01 > 0.01f ? Mathf.Lerp(0.04f, 0.14f, yuksel) : 0f);
                    Color dr = _sogukDuman ? new Color(0.68f, 0.90f, 1f, d01 * 0.72f) : new Color(0.75f, 0.74f, 0.72f, d01 * 0.45f);
                    _dumanMat.SetColor("_BaseColor", dr);
                }
            }
            else if (Tur == TurAleti.Tuz)
            {
                _tuzParla = Mathf.MoveTowards(_tuzParla, 0f, dt);
                // Tuz kendi ışık vermez: fener yanınca aydınlanır, sönünce zeminle birlikte kararır
                _izIsik = Mathf.MoveTowards(_izIsik, farIsigi ? 0.66f : 0.26f, dt * 2f);
                if (_izMat != null) _izMat.SetColor("_BaseColor", new Color(_izIsik, _izIsik * 0.99f, _izIsik * 0.95f, _izAlfa));
                _isik.localScale = Vector3.one * (_tuzParla > 0f ? 0.20f * Mathf.Clamp01(_tuzParla) : 0f);
                _isikMat.SetColor("_BaseColor", new Color(0.95f, 0.96f, 1f, 0.34f * Mathf.Clamp01(_tuzParla)));
            }
            else if (Tur == TurAleti.Diyapazon)
            {
                _cinla = Mathf.MoveTowards(_cinla, 0f, dt);
                float aktif = Mathf.Clamp01(_cinla);
                float t = _cinla > 0f ? Mathf.Sin(z * (_buz ? 16f : 52f)) * 0.012f * aktif : 0f;
                Kok.transform.position = Konum + new Vector3(t, 0f, 0f);
                _isik.localScale = Vector3.one * (_cinla > 0f ? (_cinlaGercek ? 0.18f : 0.10f) * aktif : 0f);
                _isikMat.SetColor("_BaseColor", _buz ? new Color(0.55f, 0.88f, 1f, 0.75f) : new Color(0.96f, 0.88f, 0.68f, _cinlaGercek ? 0.55f : 0.28f));
                if (_halka != null && _halkaMat != null)
                {
                    if (_cinla > 0f)
                    {
                        float dalga = Mathf.Repeat(z * (_buz ? 0.9f : 1.85f), 1f);
                        float maksCap = _cinlaGercek ? 0.54f : 0.24f;
                        _halka.localScale = Vector3.one * Mathf.Lerp(0.08f, maksCap, dalga);
                        Color hr = _buz ? new Color(0.52f, 0.88f, 1f, (1f - dalga) * 0.75f * aktif)
                                        : new Color(0.98f, 0.84f, 0.52f, (1f - dalga) * (_cinlaGercek ? 0.70f : 0.32f) * aktif);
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
                _ampul = Mathf.MoveTowards(_ampul, 0f, dt * 0.55f);
                float yan = _patladi && _ampul < 1.2f ? 0f : _ampul > 0f ? (Mathf.PerlinNoise(z * 14f, 2f) > 0.36f ? Mathf.Clamp01(_ampul) : 0.18f) : 0f;
                _isik.localScale = Vector3.one * 0.26f * yan;
                _isikMat.SetColor("_BaseColor", new Color(1f, 0.92f, 0.62f, 0.82f) * (1f + yan * 1.15f));
                ZeminIsigi(0.30f * yan, new Color(1f, 0.86f, 0.55f));
                if (_patladi && _ampul < 1.2f) Kok.transform.localScale = new Vector3(1f, 0.55f, 1f);
            }
        }
    }

    /// <summary>
    /// Yaratığın AR bedeni. Yalnız açık zeminde yürür, engele gelince mobilyanın içine girip erir. Belirir, gezinir,
    /// robota yaklaşır, saldırır, kaçar. Changeling'in kopyası gölgesizdir.
    /// </summary>
    public sealed class YaratikAktor
    {
        public enum Hal { Gizli, Geziyor, Yaklasiyor, Kaciyor }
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
        public void Don(float sure) => _donmaSure = Mathf.Max(_donmaSure, sure);
        public void Meraklan(float sure) => _merakSure = Mathf.Max(_merakSure, sure);

        /// <summary>Yakalama kilidinden kurtulan yaratık kısa bir sarsıntı/nefes payından sonra öfkeyle kovalar!</summary>
        public void OfkeyleKovala()
        {
            if (_yakalandi) return;
            Durum = Hal.Yaklasiyor;
            _hedefAlfa = 1f;
            _takili = 0f;
            // 0.85 sn başlangıç nefes payı: oyuncunun dönüp kuleye doğru kaçabilmesi için adil süre
            _donmaSure = Mathf.Max(_donmaSure, 0.85f);
        }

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
            int zorluk = t.Ayar != null ? Mathf.Clamp(t.Ayar.Zorluk, 1, 5) : 1;
            float zHiz = 0.90f + 0.095f * (zorluk - 1);
            var a = new YaratikAktor { _t = t, _id = id, _aile = AileGetir(id), Kopya = kopya, _uyanmaHiz = t.UyanikTur ? 1.24f : 1f, _zorlukHiz = zHiz };
            // Yaratık sesi TurOyunu'ndan uzamsal ve huya göre (Karakoncolos sessizliği, Kikimora taklidi) çalınır; ham 3B ses verilmez
            a._kok = StillhouseGorsel.ModelKoku(id.ToString() + (kopya ? "_kopya" : ""), V.yaratikModelleri[(int)id], tb.boy, tb.havada, null, tb.saydam, tb.yuru, t.EfektKok);
            a._mg = a._kok.GetComponent<ModelGorunum>();
            if (a._kok.transform.childCount > 0) a._gercekModelGo = a._kok.transform.GetChild(0).gameObject;

            // Örtülü hâl: üç aileden birinin ortak 3B bedeni, kopkoyu ve hafif saydam bir silüet olarak yürür.
            // Tür belli olmaz (10 yaratık yalnız 3 beden paylaşır), duman ya da bulut yok.
            var golgeModel = a._aile == Aile.Alcak ? YaratikId.Barghest : a._aile == Aile.Suzulen ? YaratikId.Ifrit : YaratikId.Changeling;
            float golgeBoy = a._aile == Aile.Alcak ? 0.24f : a._aile == Aile.Suzulen ? 0.33f : 0.30f;
            a._golgeKok = StillhouseGorsel.ModelKoku("Siluet_" + a._aile, V.yaratikModelleri[(int)golgeModel], golgeBoy,
                a._aile == Aile.Suzulen ? 0.06f : 0f, null, 1f, a._aile == Aile.Suzulen ? "Glide" : "Walk", a._kok.transform);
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
                a._karanlikIsik = StillhouseGorsel.Parilti(a._kok.transform, "KaranlikParilti", new Vector3(0f, 0.17f, 0f), 0f, a._karanlikIsikMat);
            }
            // Lampad: uzakta yanıp sönen yanıltıcı meşale ışığı, takip edeni bölgesinin dışına çeker (oyun-wiki.md)
            if (!kopya && id == YaratikId.Lampad)
            {
                a._yemKok = new GameObject("LampadYemIsik");
                a._yemKok.transform.SetParent(t.EfektKok, false);
                a._yemMat = StillhouseGorsel.Efekt(new Color(1f, 0.82f, 0.36f, 0f), true, StillhouseGorsel.Kivilcim, 0.6f);
                a._yemParilti = StillhouseGorsel.Parilti(a._yemKok.transform, "mesale", new Vector3(0f, 0.26f, 0f), 0.18f, a._yemMat);
                a._yemKonum = t.BolgeMerkezi;
                for (int i = 0; i < 12; i++)
                {
                    float ac = i * (Mathf.PI * 2f / 12f) + 0.4f;
                    var aday = t.BolgeMerkezi + new Vector2(Mathf.Cos(ac), Mathf.Sin(ac)) * 1.2f;
                    if (t.Ev == null || t.Ev.AcikZeminMi(aday)) { a._yemKonum = aday; break; }
                }
                a._yemKok.transform.position = new Vector3(a._yemKonum.x, 0f, a._yemKonum.y);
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
                _golgeMat.SetFloat("_FenerEtkisi", 0.35f);
                _golgeMat.SetFloat("_YumusakKenar", 0.55f);
                foreach (var rd in rendler)
                {
                    var dizi = new Material[Mathf.Max(1, rd.sharedMaterials.Length)];
                    for (int j = 0; j < dizi.Length; j++) dizi[j] = _golgeMat;
                    rd.sharedMaterials = dizi;
                }
                foreach (var tr in _golgeKok.GetComponentsInChildren<Transform>(true))
                    if (tr.name == "Head" || tr.name == "head") { _golgeBas = tr; break; }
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
        bool AcikYerMi(Vector2 c, Vector2 robot)
        {
            if (_t.Ev != null && !_t.Ev.AcikZeminMi(c)) return false;
            var harita = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            if (harita == null) return _t.Ev != null;
            if (!harita.EsyaBirakilabilirMi(new Vector3(c.x, 0f, c.y), 0.14f)) return false;
            if (harita.EnYakinEngelMesafesi(c.x, c.y, 0.30f) < 0.24f) return false;
            var d = c - robot;
            float uz = d.magnitude;
            d /= Mathf.Max(uz, 1e-4f);
            for (float m = 0.35f; m < uz; m += 0.06f)
            {
                var ara = robot + d * m;
                if (harita.HucreDurumu(ara.x, ara.y) == -1) return false;
            }
            return true;
        }

        public bool Belir(Vector2 robot, float robotYaw, Vector2 bolge, bool saldir)
        {
            if (_yakalandi) return false;
            Vector2? enIyi = null;
            float enIyiPuan = float.MinValue;
            for (int i = 0; i < 48; i++)
            {
                float sapma = ((float)_t.Rng.NextDouble() - 0.5f) * 76f;
                // 1.6-2.0 m AR derinlik bandı içinde net belirmesi için 1.10-1.75 m arası
                float d = (saldir ? 1.30f : 1.10f) + (float)_t.Rng.NextDouble() * 0.45f;
                float yr = (robotYaw + sapma) * Mathf.Deg2Rad;
                var c = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * d;
                if (!AcikYerMi(c, robot)) continue;
                float puan = -Mathf.Abs(sapma) * 0.01f;
                if (!saldir) puan -= Vector2.Distance(c, bolge) * 0.8f;
                if (puan > enIyiPuan) { enIyiPuan = puan; enIyi = c; }
            }
            if (!enIyi.HasValue) return false;
            _p = enIyi.Value;
            _yaw = Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg;
            Durum = saldir ? Hal.Yaklasiyor : Hal.Geziyor;
            _hedef = bolge;
            _gezSure = 9.5f;
            _hedefAlfa = 1f;
            _takili = 0f;
            Sondu = false;
            Yerlestir(0f);
            return true;
        }

        public void ArkadanGel(Vector2 robot, float robotYaw)
        {
            if (_yakalandi) return;
            for (int i = 0; i < 24; i++)
            {
                float yr = (robotYaw + 180f + ((float)_t.Rng.NextDouble() - 0.5f) * 90f) * Mathf.Deg2Rad;
                var aday = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 0.95f;
                if (!AcikYerMi(aday, robot)) continue;
                _p = aday;
                _yaw = Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg;
                Durum = Hal.Yaklasiyor;
                _hedefAlfa = 1f;
                _takili = 0f;
                Yerlestir(0f);
                return;
            }
        }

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
            _gizliSure = gizliSure;
            _hedefAlfa = 0f;
        }

        public void Yakalandi()
        {
            _yakalandi = true;
            Durum = Hal.Kaciyor;
            _hedefAlfa = 0f;
            _gizliSure = 99999f;
        }

        public void AlevDuvari(Vector2 robot, float robotYaw)
        {
            OlayTemizle();
            float yr = robotYaw * Mathf.Deg2Rad;
            _duvarIleri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            _duvarYan = new Vector2(_duvarIleri.y, -_duvarIleri.x);
            DuvarKonum = robot + _duvarIleri * 1.15f;
            _olayKok = new GameObject("AlevDuvari");
            _olayKok.transform.SetParent(_t.EfektKok, false);
            for (int i = -3; i <= 3; i++)
            {
                var c = DuvarKonum + _duvarYan * (i * 0.14f);
                bool zayif = i == 0;
                var m = StillhouseGorsel.Efekt(zayif ? new Color(1f, 0.45f, 0.15f, 0.45f) : new Color(1f, 0.5f, 0.15f, 1f), true, StillhouseGorsel.Yuvarlak, 1f);
                var t = StillhouseGorsel.Parilti(_olayKok.transform, "alev" + i, new Vector3(c.x, 0.1f, c.y), zayif ? 0.14f : 0.22f, m);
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
            if (_t.Ev != null && !_t.Ev.AcikZeminMi(aday)) aday = robot + ileri * 1.15f;
            BasKonum = aday;
            _olayKok = new GameObject("KesikBas");
            _olayKok.transform.SetParent(_t.EfektKok, false);
            _olayKok.transform.position = new Vector3(BasKonum.x, 0f, BasKonum.y);
            StillhouseGorsel.Parca(PrimitiveType.Sphere, _olayKok.transform, "bas", new Vector3(0, 0.04f, 0), Vector3.one * 0.08f, StillhouseGorsel.Hayalet(new Color(0.12f, 0.12f, 0.14f), new Color(0.5f, 0.7f, 1f), 1f, 0.9f));
            var goz = StillhouseGorsel.Efekt(new Color(0.6f, 0.85f, 1f, 1f), true, StillhouseGorsel.Yuvarlak);
            StillhouseGorsel.Parilti(_olayKok.transform, "goz", new Vector3(0, 0.05f, 0.03f), 0.05f, goz);
            StillhouseGorsel.YerDortgeni(_olayKok.transform, "alan", 2f, StillhouseGorsel.Efekt(new Color(0.4f, 0.6f, 1f, 0.12f), true, StillhouseGorsel.Halka));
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
                    _gezSure -= dt;
                    if (Vector2.Distance(_p, _hedef) < 0.2f)
                    {
                        float a = (float)_t.Rng.NextDouble() * Mathf.PI * 2f;
                        _hedef = _t.BolgeMerkezi + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
                    }
                    hiz = _donmaSure > 0f ? 0f : tb.hiz * _zorlukHiz * (_merakSure > 0f ? 0.35f : 0.6f);
                    if (hiz > 0f && Yuru(_merakSure > 0f ? robot : _hedef, hiz, dt) == false) _takili += dt;
                    if (_gezSure <= 0f || _takili > 1.8f) Kac(12f);
                    break;
                case Hal.Yaklasiyor:
                    hiz = tb.hiz * _uyanmaHiz * _zorlukHiz;
                    if (_donmaSure > 0f) hiz = 0f;                                        // Changeling aynada bir an donar
                    if (_id == YaratikId.Kikimora && hareket) hiz = 0f;                   // hareket edince donar
                    if (_id == YaratikId.Barghest) hiz *= 1.18f;
                    if (_id == YaratikId.Kobold && far && farAcikSure > 1.4f) { Kac(11f); break; } // sürekli far gözünü kamaştırır, kısa yanıp sönme meraklandırır
                    if (Kopya) hiz *= 0.5f;
                    if (YakalamaDirenci)
                    {
                        // Aktif yakalama kilidi yaratığı 0.85 m'de tutar: direnir ama kilitliyken gelip vuramaz
                        _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg, 260f * dt);
                        hiz = Mesafe <= 0.85f ? 0f : hiz * 0.20f;
                    }
                    if (!YakalamaDirenci && (Mesafe > 3.8f || (saklan && Mesafe > 1.1f))) { Kac(10f); break; }
                    if (hiz > 0f && !Yuru(robot, hiz, dt)) { _takili += dt; if (_takili > 1.8f) Kac(8f); }
                    else _takili = 0f;
                    break;
                case Hal.Kaciyor:
                    hiz = tb.hiz;
                    var uzak = _p + (_p - robot).normalized;
                    Yuru(uzak, hiz, dt);
                    _hedefAlfa = 0f;
                    if (_alfa < 0.02f) { Durum = Hal.Gizli; Sondu = true; }
                    break;
            }
            // Wisp yalnız far kapalıyken görünür; far açıkken yakınsa kaçar
            float gorunurluk = _hedefAlfa;
            if (_id == YaratikId.Wisp && far) gorunurluk = 0f;
            _alfa = Mathf.MoveTowards(_alfa, gorunurluk, dt / 0.6f);
            // 4 Kademeli doğal görünürlük (kızgınlığa ve yakalamaya bağlı — 3 ortak aile gölgesiyle!):
            // 1: Saklı aile gölgesi -> 2: Huzursuz gölge + parlayan gözler -> 3: Öfkeli saldırıda karanlık sisli 3B -> 4: Yakalama kilidinde %100 3B
            bool yakalamaAcik = !Kopya && _t.YakalamaBasili && _t.YakalamaDolum > 0.14f
                && (_t.YakalamaDurum == YakalamaDurumu.Aktif || _t.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi);
            bool ortusuz = !Kopya && (_t.YakalamaZayifladi || _yakalandi || yakalamaAcik);
            float kizginlik = _t.Ilgi01;
            GorunumKademe hedefKademe;
            if (AcikSergile || ortusuz)
                hedefKademe = GorunumKademe.Tam3B;
            else if (!Kopya && ((Durum == Hal.Yaklasiyor && Mesafe < 1.15f) || kizginlik >= 0.84f))
                hedefKademe = GorunumKademe.Ofke3B;
            else if (kizginlik >= 0.42f || Durum == Hal.Yaklasiyor)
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
            // Wisp karanlıkta soluk parlar (wiki huyu); Ifrit koru yalnız örtüsüzken seçilir ki gölgede türünü ele vermesin
            if (_karanlikIsik != null && _karanlikIsikMat != null)
            {
                bool goster = !_yakalandi && _alfa > 0.08f && !far && (_id == YaratikId.Wisp || hedefKademe == GorunumKademe.Tam3B);
                float guc = goster ? _alfa * (0.62f + 0.28f * Mathf.Sin(Time.time * (_id == YaratikId.Wisp ? 3.8f : 7.2f))) : 0f;
                _karanlikIsik.localScale = Vector3.one * (guc > 0.02f ? (_id == YaratikId.Wisp ? 0.16f : 0.20f) * (0.85f + 0.22f * guc) : 0f);
                Color kc = _id == YaratikId.Wisp ? new Color(0.55f, 0.85f, 1f, guc * 0.58f) : new Color(1f, 0.46f, 0.14f, guc * 0.56f);
                _karanlikIsikMat.SetColor("_BaseColor", kc);
            }
            // Lampad yanıltıcı meşalesi: robot peşinden geldikçe bölgesinin dışına doğru süzülür
            if (_yemKok != null && _yemMat != null)
            {
                bool yemAktif = !_yakalandi && Durum == Hal.Gizli && Vector2.Distance(robot, _t.BolgeMerkezi) < 3.8f;
                if (yemAktif)
                {
                    float yemD = Vector2.Distance(robot, _yemKonum);
                    if (yemD < 1.35f)
                    {
                        var kacYon = (_yemKonum - _t.BolgeMerkezi).normalized;
                        if (kacYon.sqrMagnitude < 0.01f) kacYon = (robot - _t.BolgeMerkezi).normalized;
                        var aday = _yemKonum + kacYon * (0.48f * dt);
                        if (_t.Ev == null || _t.Ev.AcikZeminMi(aday)) _yemKonum = aday;
                    }
                    float nabiz = Mathf.Clamp01(0.35f + 0.65f * Mathf.Sin(Time.time * 2.6f));
                    _yemKok.transform.position = new Vector3(_yemKonum.x, 0.04f * Mathf.Sin(Time.time * 2.1f), _yemKonum.y);
                    _yemParilti.localScale = Vector3.one * (0.14f + 0.08f * nabiz);
                    _yemMat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.38f, nabiz * 0.82f));
                }
                else
                {
                    _yemParilti.localScale = Vector3.zero;
                }
            }
            Yerlestir(hiz);
        }

        /// <summary>Silüetin koyuluğu ve gözleri. Kademeler arası renk ve saydamlık yumuşak geçer, ani değişim olmaz.</summary>
        void SiluetGuncelle(GorunumKademe hedef, float dt)
        {
            if (_golgeKok == null || !_golgeKok.activeSelf) return;
            bool ofke = hedef == GorunumKademe.Ofke3B;
            bool gozAcik = hedef == GorunumKademe.Huzursuz || ofke;
            _ofke01 = Mathf.MoveTowards(_ofke01, ofke ? 1f : 0f, dt * 1.6f);
            _huzur01 = Mathf.MoveTowards(_huzur01, gozAcik ? 1f : 0f, dt * 1.2f);
            if (_golgeMat != null)
            {
                // Sakinken zor seçilir, huzursuzlaşınca koyulaşır, öfkede kenarı hafif kızarır
                _golgeMat.SetFloat("_GovdeAlfa", Mathf.Lerp(Mathf.Lerp(0.46f, 0.66f, _huzur01), 0.86f, _ofke01));
                _golgeMat.SetColor("_BaseColor", Color.Lerp(new Color(0.010f, 0.012f, 0.016f, 1f), new Color(0.016f, 0.008f, 0.009f, 1f), _ofke01));
                _golgeMat.SetColor("_ShadeColor", new Color(0.4f, 0.4f, 0.45f, 1f));
                _golgeMat.SetColor("_RimColor", Color.Lerp(new Color(0.10f, 0.13f, 0.17f, 1f), new Color(0.62f, 0.13f, 0.08f, 1f), _ofke01));
                _golgeMat.SetFloat("_RimPower", 3.2f);
                _golgeMat.SetFloat("_RimStrength", Mathf.Lerp(0.22f, 0.60f, _ofke01));
            }
            if (_gozSol == null || _gozSag == null) return;
            var kam = Camera.main;
            bool yuzuDonuk = kam == null || Vector3.Dot(_kok.transform.forward, (kam.transform.position - _kok.transform.position).normalized) > -0.05f;
            float g = yuzuDonuk ? _huzur01 * _alfa * (_ob != null ? _ob.MevcutGorunurluk : 1f) : 0f;
            if (g < 0.02f) { _gozSol.localScale = _gozSag.localScale = Vector3.zero; return; }
            // Gözler baş kemiğine kilitlidir, yürürken yüzde kalır
            Vector3 bas = _golgeBas != null
                ? _kok.transform.InverseTransformPoint(_golgeBas.position)
                : new Vector3(0f, _aile == Aile.Alcak ? 0.165f : _aile == Aile.Suzulen ? 0.315f : 0.268f, 0f);
            float yukari = _aile == Aile.Alcak ? 0.018f : _aile == Aile.Suzulen ? 0.022f : 0.024f;
            float ileri = _aile == Aile.Alcak ? 0.048f : _aile == Aile.Suzulen ? 0.032f : 0.024f;
            float aralik = _aile == Aile.Dik ? 0.011f : _aile == Aile.Suzulen ? 0.013f : 0.015f;
            Vector3 merkez = bas + new Vector3(0f, yukari, ileri);
            _gozSol.localPosition = merkez + new Vector3(-aralik, 0f, 0f);
            _gozSag.localPosition = merkez + new Vector3(aralik, 0f, 0f);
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
            foreach (float sap in Sapmalar)
            {
                float yr = (istenen + sap) * Mathf.Deg2Rad;
                var yon = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
                var ileri = _p + yon * 0.10f;
                if (_t.Ev != null && !_t.Ev.AcikZeminMi(ileri)) continue;
                if (harita != null)
                {
                    int h = harita.HucreDurumu(ileri.x, ileri.y);
                    if (h == -1) continue;
                    // Mobilyanın içi haritada "bilinmiyor" kalır: oraya girilmez. Robotun dibi kameranın altında
                    // kaldığı için bilinmeyebilir, robot zaten oradan geçtiği için orası açıktır.
                    if (h == 0 && Durum != Hal.Kaciyor && Vector2.Distance(ileri, robot) > 0.50f) continue;
                }
                _p += yon * (hiz * dt);
                _yaw = Mathf.MoveTowardsAngle(_yaw, istenen + sap, 240f * dt);
                return true;
            }
            return false;
        }
        static readonly float[] Sapmalar = { 0f, 35f, -35f, 70f, -70f };

        void Yerlestir(float hiz)
        {
            _kok.transform.SetPositionAndRotation(new Vector3(_p.x, 0f, _p.y), Quaternion.Euler(0f, _yaw, 0f));
            bool kos = Durum == Hal.Yaklasiyor;
            _mg?.HareketAyarla(hiz, kos);
            _golgeMg?.HareketAyarla(hiz, kos);
            if (_ob != null) _ob.SenaryoAlfa = _alfa;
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
            transform.localScale = _o * s * (zayifAcik ? 0.28f : 1f);
        }
    }
}
