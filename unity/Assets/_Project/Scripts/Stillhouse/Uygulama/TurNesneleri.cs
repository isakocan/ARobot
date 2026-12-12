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
        Material _alevMat, _bantMat, _isikMat, _izMat, _dumanMat, _halkaMat;
        Renderer _iz;
        float _harla, _titre, _cinla, _bantGuc, _ampul, _dumanSure, _tuzParla;
        bool _buz, _patladi, _erimeKapali, _sogukDuman, _cinlaGercek;
        Color _bantRenk;
        float _boy;

        // Robota oranlı gerçekçi küçük alet boyutları (Tuz beğenildi — hepsi ona oranlı!)
        static float Boy(TurAleti t) => t switch { TurAleti.Tuz => 0.058f, TurAleti.Mum => 0.052f, TurAleti.Diyapazon => 0.068f, TurAleti.Prizma => 0.048f, _ => 0.054f };

        public static YerAleti Yap(TurOyunu t, TurAleti tur, Vector3 p, float yaw)
        {
            var V = StillhouseGorsel.V;
            var y = new YerAleti { Tur = tur, Konum = p, _boy = Boy(tur), SonrakiDeneme = 3.5f + (float)t.Rng.NextDouble() * 2.0f };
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
                    // Tuz şişesi yere bırakılmaz, içindeki tuz yere genişçe saçılır!
                    y._model.gameObject.SetActive(false);
                    y._izMat = StillhouseGorsel.Efekt(Color.white, false, StillhouseGorsel.TuzIzi(null), 0.55f);
                    y._iz = StillhouseGorsel.YerDortgeni(k, "tuz", 0.48f, y._izMat, 0.006f);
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
            _izMat.SetColor("_BaseColor", new Color(1, 1, 1, Mathf.Lerp(0.84f, 1f, guc)));
            if (_iz != null) _iz.transform.localScale = Vector3.one * (kim.HasValue ? 0.56f : 0.50f);
            _tuzParla = kim.HasValue ? 1.5f : 0.7f;
        }

        public void Tasi(Vector3 fark)
        {
            Konum += fark;
            if (Kok != null) Kok.transform.position = Konum;
        }

        public void Guncelle(float dt, bool farIsigi)
        {
            if (Kok == null) return;
            if (!_erimeKapali && Kok.TryGetComponent<DerinlikliARObjesi>(out var ob)) { ob.EsyayaGirinceErisin = false; _erimeKapali = true; }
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

        public Hal Durum { get; private set; } = Hal.Gizli;
        public bool Kopya { get; private set; }
        public bool Sondu { get; private set; }
        public float Mesafe { get; private set; } = 9f;
        public Vector2 Konum2 => _p;
        public Vector2 BasKonum { get; private set; } = new Vector2(999, 999);
        public Vector2 DuvarKonum { get; private set; } = new Vector2(999, 999);

        TurOyunu _t;
        YaratikId _id;
        GameObject _kok, _olayKok, _anomaliKok, _gercekModelGo, _yemKok;
        Transform _anomaliMerkez, _anomaliHalka, _karanlikIsik, _yemParilti;
        Transform[] _anomaliDuman = new Transform[3];
        Material _anomaliMerkezMat, _anomaliDumanMat, _anomaliHalkaMat, _karanlikIsikMat, _yemMat;
        Vector2 _yemKonum;
        bool _karaltiHazir, _karaltiAktif;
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

        public float GercekMesafe => Durum == Hal.Gizli ? Vector2.Distance(_t.BolgeMerkezi, KameraKonum) : Mesafe;
        public bool Gorunur => _ob != null ? _ob.MevcutGorunurluk > 0.3f : _alfa > 0.3f;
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
            var a = new YaratikAktor { _t = t, _id = id, Kopya = kopya, _uyanmaHiz = t.UyanikTur ? 1.24f : 1f, _zorlukHiz = zHiz };
            a._kok = StillhouseGorsel.ModelKoku(id.ToString() + (kopya ? "_kopya" : ""), V.yaratikModelleri[(int)id], tb.boy, tb.havada, kopya ? null : V.yaratikSesleri[(int)id], tb.saydam, tb.yuru, t.EfektKok);
            a._mg = a._kok.GetComponent<ModelGorunum>();
            if (a._kok.transform.childCount > 0) a._gercekModelGo = a._kok.transform.GetChild(0).gameObject;

            // Ortak, türünü ASLA ele vermeyen şekilsiz karaltı anomali formu (10 yaratığın hepsinde aynı nötr yükseklik ve duman!)
            // Gerçek 3B model yalnız doğru yakalama aleti kilitlendiğinde örtü yırtılarak ortaya çıkar.
            a._anomaliKok = new GameObject("KaraltiAnomali");
            a._anomaliKok.transform.SetParent(a._kok.transform, false);
            a._anomaliMerkezMat = StillhouseGorsel.Efekt(new Color(0.015f, 0.018f, 0.025f, 0.82f), false, StillhouseGorsel.Yuvarlak, 0.55f);
            a._anomaliMerkez = StillhouseGorsel.Parilti(a._anomaliKok.transform, "MerkezDuman", new Vector3(0f, 0.16f, 0f), 0.28f, a._anomaliMerkezMat);
            a._anomaliDumanMat = StillhouseGorsel.Efekt(new Color(0.04f, 0.05f, 0.07f, 0.62f), false, StillhouseGorsel.Yuvarlak, 0.70f);
            for (int i = 0; i < 3; i++)
                a._anomaliDuman[i] = StillhouseGorsel.Parilti(a._anomaliKok.transform, "Duman_" + i, new Vector3(0f, 0.12f + i * 0.06f, 0f), 0.19f, a._anomaliDumanMat);
            a._anomaliHalkaMat = StillhouseGorsel.Efekt(new Color(0.28f, 0.34f, 0.40f, 0.28f), true, StillhouseGorsel.Halka, 0.40f);
            a._anomaliHalka = StillhouseGorsel.Parilti(a._anomaliKok.transform, "SpektralHalka", new Vector3(0f, 0.16f, 0f), 0.26f, a._anomaliHalkaMat);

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
                a._yemKonum = t.BolgeMerkezi + new Vector2(1.1f, 0.9f);
                a._yemKok.transform.position = new Vector3(a._yemKonum.x, 0f, a._yemKonum.y);
            }
            a._kok.transform.position = new Vector3(0f, -50f, 0f);
            return a;
        }

        void KaraltiUygula(bool gizliTip)
        {
            if (_karaltiHazir && _karaltiAktif == gizliTip) return;
            _karaltiHazir = true;
            _karaltiAktif = gizliTip;
            if (_anomaliKok != null) _anomaliKok.SetActive(gizliTip);
            // Gerçek 3B model GameObject'i doğrudan kapatılır (DerinlikliARObjesi r.enabled yazsa bile silüet asla sızmaz!)
            if (_gercekModelGo != null) _gercekModelGo.SetActive(!gizliTip);
        }

        public bool Belir(Vector2 robot, float robotYaw, Vector2 bolge, bool saldir)
        {
            var harita = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            Vector2? enIyi = null;
            float enIyiPuan = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                float aci = robotYaw + ((float)_t.Rng.NextDouble() - 0.5f) * 100f;
                float d = 1.0f + (float)_t.Rng.NextDouble() * 0.9f;
                float yr = aci * Mathf.Deg2Rad;
                var c = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * d;
                if (_t.Ev != null && !_t.Ev.AcikZeminMi(c)) continue;
                int durum = harita != null ? harita.HucreDurumu(c.x, c.y) : 1;
                if (durum == -1) continue;
                float puan = durum == 1 ? 2f : 0f;
                if (!saldir) puan -= Vector2.Distance(c, bolge) * 1.5f;
                if (harita != null && harita.EnYakinEngelMesafesi(c.x, c.y, 0.3f) < 0.12f) puan -= 1f;
                if (puan > enIyiPuan) { enIyiPuan = puan; enIyi = c; }
            }
            if (!enIyi.HasValue) return false;
            _p = enIyi.Value;
            _yaw = Mathf.Atan2(robot.x - _p.x, robot.y - _p.y) * Mathf.Rad2Deg;
            Durum = saldir ? Hal.Yaklasiyor : Hal.Geziyor;
            _hedef = bolge;
            _gezSure = 7f;
            _hedefAlfa = 1f;
            _takili = 0f;
            Sondu = false;
            Yerlestir(0f);
            return true;
        }

        public void ArkadanGel(Vector2 robot, float robotYaw)
        {
            if (_yakalandi) return;
            float yr = (robotYaw + 180f + ((float)_t.Rng.NextDouble() - 0.5f) * 60f) * Mathf.Deg2Rad;
            _p = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 0.9f;
            Durum = Hal.Yaklasiyor;
            _hedefAlfa = 1f;
            _takili = 0f;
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
            var ileri = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr));
            var yan = new Vector2(ileri.y, -ileri.x);
            DuvarKonum = robot + ileri * 0.9f;
            _olayKok = new GameObject("AlevDuvari");
            _olayKok.transform.SetParent(_t.EfektKok, false);
            for (int i = -3; i <= 3; i++)
            {
                var c = DuvarKonum + yan * (i * 0.12f);
                bool zayif = i == 0;
                var m = StillhouseGorsel.Efekt(zayif ? new Color(1f, 0.45f, 0.15f, 0.35f) : new Color(1f, 0.5f, 0.15f, 1f), true, StillhouseGorsel.Yuvarlak, 1f);
                var t = StillhouseGorsel.Parilti(_olayKok.transform, "alev" + i, new Vector3(c.x, 0.1f, c.y), zayif ? 0.12f : 0.22f, m);
                t.gameObject.AddComponent<AlevTitresim>().Zayif = zayif;
            }
        }

        public void BasBirak(Vector2 robot, float robotYaw)
        {
            OlayTemizle();
            float yr = robotYaw * Mathf.Deg2Rad;
            BasKonum = robot + new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * 1.0f;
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
                    _gezSure -= dt;
                    if (Vector2.Distance(_p, _hedef) < 0.2f)
                    {
                        float a = (float)_t.Rng.NextDouble() * Mathf.PI * 2f;
                        _hedef = _t.BolgeMerkezi + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.8f;
                    }
                    hiz = _donmaSure > 0f ? 0f : tb.hiz * _zorlukHiz * (_merakSure > 0f ? 0.35f : 0.6f);
                    if (YakalamaDirenci) hiz *= 0.35f;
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
                    if (YakalamaDirenci) hiz *= 0.35f;                                    // yakalama aleti tutarken yaratık direnir, haksız anında vuruş olmaz
                    if (Mesafe > 3.8f || (saklan && Mesafe > 1.1f)) { Kac(10f); break; }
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
            // Türü alet kullanmadan silüetten anlaşılmasın: gerçek 3B yaratık yalnız doğru yakalama aleti kilitlenince (veya Oto-Tur'da) ortaya çıkar!
            bool yakalamaAcik = !Kopya && _t.YakalamaBasili && _t.YakalamaDolum > 0.14f
                && (_t.YakalamaDurum == YakalamaDurumu.Aktif || _t.YakalamaDurum == YakalamaDurumu.KapatmaPenceresi);
            bool gercekAcik = AcikSergile || _yakalandi || yakalamaAcik;
            KaraltiUygula(!gercekAcik);
            if (_anomaliKok != null && _anomaliKok.activeSelf)
            {
                float t = Time.time;
                float a = _alfa;
                float nefes = 1f + 0.10f * Mathf.Sin(t * 3.4f);
                if (_anomaliMerkez != null && _anomaliMerkezMat != null)
                {
                    _anomaliMerkez.localPosition = new Vector3(Mathf.Sin(t * 1.9f) * 0.018f, 0.16f + Mathf.Cos(t * 2.5f) * 0.015f, 0f);
                    _anomaliMerkez.localScale = new Vector3(0.24f * nefes, 0.33f * (2f - nefes * 0.92f), 1f);
                    _anomaliMerkezMat.SetColor("_BaseColor", new Color(0.012f, 0.015f, 0.022f, 0.86f * a));
                }
                if (_anomaliDumanMat != null)
                    _anomaliDumanMat.SetColor("_BaseColor", new Color(0.035f, 0.045f, 0.062f, 0.64f * a));
                for (int i = 0; i < 3; i++)
                {
                    if (_anomaliDuman[i] == null) continue;
                    float faz = t * (2.1f + i * 0.65f) + i * 2.09f;
                    _anomaliDuman[i].localPosition = new Vector3(Mathf.Cos(faz) * 0.075f, 0.10f + i * 0.065f + Mathf.Sin(faz * 1.4f) * 0.028f, Mathf.Sin(faz) * 0.075f);
                    _anomaliDuman[i].localScale = Vector3.one * (0.16f + 0.05f * Mathf.Sin(faz * 1.7f));
                }
                if (_anomaliHalka != null && _anomaliHalkaMat != null)
                {
                    float hNabiz = 0.88f + 0.22f * Mathf.Sin(t * 4.8f);
                    _anomaliHalka.localScale = Vector3.one * (0.25f * hNabiz);
                    _anomaliHalkaMat.SetColor("_BaseColor", new Color(0.32f, 0.38f, 0.46f, 0.26f * a * hNabiz));
                }
            }
            // Wisp ve Ifrit karanlık parıltısı (far kapalıyken karanlıkta hafifçe seçilir)
            if (_karanlikIsik != null && _karanlikIsikMat != null)
            {
                bool goster = !_yakalandi && _alfa > 0.08f && !far;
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

        bool Yuru(Vector2 hedef, float hiz, float dt)
        {
            var d = hedef - _p;
            if (d.magnitude < 0.02f || hiz <= 0f) return true;
            var harita = _t.Derinlik != null ? _t.Derinlik.Harita : null;
            float istenen = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
            foreach (float sap in new[] { 0f, 35f, -35f, 70f, -70f })
            {
                float yr = (istenen + sap) * Mathf.Deg2Rad;
                var adim = new Vector2(Mathf.Sin(yr), Mathf.Cos(yr)) * hiz * dt;
                var ileri = _p + adim * 6f;
                if (_t.Ev != null && !_t.Ev.AcikZeminMi(ileri)) continue;
                if (harita != null && harita.HucreDurumu(ileri.x, ileri.y) == -1) continue;
                _p += adim;
                _yaw = Mathf.MoveTowardsAngle(_yaw, istenen + sap, 240f * dt);
                return true;
            }
            return false;
        }

        void Yerlestir(float hiz)
        {
            _kok.transform.SetPositionAndRotation(new Vector3(_p.x, 0f, _p.y), Quaternion.Euler(0f, _yaw, 0f));
            _mg?.HareketAyarla(hiz);
            if (_ob != null) _ob.SenaryoAlfa = _alfa;
        }
    }

    /// <summary>Alev duvarının dilleri; zayıf yer far kapalıyken belirginleşir.</summary>
    public sealed class AlevTitresim : MonoBehaviour
    {
        public bool Zayif;
        Vector3 _o;
        void Start() => _o = transform.localScale;
        void Update()
        {
            float s = 0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 6f, transform.position.x * 10f);
            transform.localScale = _o * s;
        }
    }
}
