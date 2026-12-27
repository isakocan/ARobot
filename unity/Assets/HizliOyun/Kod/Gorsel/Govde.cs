using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Robotun üstünden bakarken görünen küçük dünya eksenli araba.
    /// Kameraya değil sürüş yönüne bağlıdır: 360° bakışta araba duvarlara dönmez, pistte kendi yönünde kalır.
    /// Özellikler: hacim koruyan Squash & Stretch, dünya içi AR zemin telemetri halkası, çift aero iz şeridi ve Safari topu.
    /// </summary>
    public sealed class Govde : MonoBehaviour
    {
        Transform _ic, _solTeker, _sagTeker, _isikDisk, _top, _tepkiBalon;
        Transform[] _egzozDis, _egzozIc;
        Material _isikMat, _egzozDisMat, _egzozIcMat, _tepkiMat;
        TrailRenderer[] _aeroIz;
        Material _aeroMat;
        float _yatma, _yatmaHiz, _burun, _burunHiz, _hiz, _zipla, _ziplaHiz, _don, _yon, _yonHiz;
        float _varil, _varilSure, _ezil, _ezilHiz, _temelOlcek = 0.045f, _tepkiSure, _surucuPop, _balonSure, _balonOmur = 1f;
        string _tepkiKlip, _neon = "";
        Material _neonMat, _maviMat; Transform _maviHale; float _mavi;
        Vector3 _surucuBazYer;
        const float TopCap = 0.62f;
        static Texture2D _haleDoku;
        static Texture2D[] _emoteDoku;
        static Mesh _egzozMesh, _dikKare;

        public YaratikModeli Surucu { get; private set; }
        /// <summary>Safari modunda topun elden çıktığı dünya noktası.</summary>
        public Vector3 TopUc => _top != null && _top.gameObject.activeSelf ? _top.position : transform.position + transform.forward * 0.09f + Vector3.up * 0.04f;

        public static Govde Kur(Varliklar v, Camera kam, Takili k, bool yakalaModu = false)
        {
            var g = new GameObject("Govde").AddComponent<Govde>();
            g.transform.SetParent(null, false);
            g._ic = new GameObject("Ic").transform;
            g._ic.SetParent(g.transform, false);
            var m = Arac.Kur(v, k.araba, g._ic);
            g.Surucu = YaratikModeli.Kur(v, k.surucu, g._ic, 1f);
            g._surucuBazYer = Arac.Koltuk(k.araba);
            g.Surucu.transform.localPosition = g._surucuBazYer;
            Sapka.Tak(v, g.Surucu, k.sapka, 1f);
            foreach (var t in m.GetComponentsInChildren<Transform>())
            {
                if (t.name == "wheel-front-left") g._solTeker = t;
                if (t.name == "wheel-front-right") g._sagTeker = t;
            }
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0018f);
            Bicim.Golge(v, g.transform, 0.15f, 0.21f);      // teker altı gölgesi: araba yere basıyor

            // Alt AR telemetri ve parlama halkası + ileri yön oku
            if (_haleDoku == null) _haleDoku = HaleDokusu();
            g._isikMat = new Material(v.parcacik) { renderQueue = 2996 };
            g._isikMat.SetTexture("_BaseMap", _haleDoku);
            g._isikMat.SetColor("_Renk", new Color(0f, 0f, 0f, 0f));
            var disk = Bicim.Nesne("AltIsik", g._ic, Bicim.Kare(), g._isikMat);
            disk.transform.localPosition = new Vector3(0f, 0.06f, 0.15f);
            disk.transform.localScale = new Vector3(3.8f, 1f, 5.8f);
            g._isikDisk = disk.transform;

            // Garajdan alınan neon: arabanın altından yere vuran sürekli ışık
            g._neon = k.neon;
            g._neonMat = new Material(v.parcacik) { renderQueue = 2997 };
            g._neonMat.SetTexture("_BaseMap", Arac.IsikDokusu());
            g._neonMat.SetColor("_Renk", Color.clear);
            if (k.neon != "")
            {
                var ne = Bicim.Nesne("Neon", g._ic, Bicim.Kare(), g._neonMat).transform;
                ne.localPosition = new Vector3(0f, 0.08f, 0f); ne.localScale = new Vector3(3.6f, 1f, 5.0f);
            }

            // Çift arka aero ışık şeridi (TrailRenderer): normal sürüşte zarif, nitro/drift/rüzgâr tüneli/varilde parlak geniş iz
            g._aeroMat = new Material(v.parcacik) { renderQueue = 3001 };
            g._aeroMat.SetColor("_Renk", Ayarlar.Nitro);
            g._aeroIz = new TrailRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var izGo = new GameObject("AeroIz_" + i);
                izGo.transform.SetParent(g._ic, false);
                izGo.transform.localPosition = new Vector3(i == 0 ? -0.92f : 0.92f, 0.52f, -1.55f);
                var tr = izGo.AddComponent<TrailRenderer>();
                tr.material = g._aeroMat;
                tr.time = 0.24f;
                tr.minVertexDistance = 0.015f;
                tr.widthMultiplier = Ayarlar.GovdeBuyut;
                tr.startWidth = 0.006f;
                tr.endWidth = 0.001f;
                tr.emitting = false;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
                g._aeroIz[i] = tr;
            }

            // Çift 3B hacimli egzoz jet alevi konileri (dış + beyaz iç plazma çekirdeği)
            if (_egzozMesh == null)
                _egzozMesh = Bicim.Dondur(new[] { new Vector2(0.001f, 0.92f), new Vector2(0.26f, 0.0f) }, 12);
            g._egzozDisMat = new Material(v.parcacik) { renderQueue = 3004 };
            g._egzozIcMat = new Material(v.parcacik) { renderQueue = 3005 };
            g._egzozDisMat.SetColor("_Renk", new Color(1f, 0.65f, 0.12f, 0.45f));
            g._egzozIcMat.SetColor("_Renk", new Color(1f, 1f, 1f, 0.55f));
            g._egzozDis = new Transform[2];
            g._egzozIc = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var dis = Bicim.Nesne("EgzozDis_" + i, g._ic, _egzozMesh, g._egzozDisMat).transform;
                dis.localPosition = new Vector3(i == 0 ? -0.52f : 0.52f, 0.36f, -1.62f);
                dis.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                g._egzozDis[i] = dis;
                var ic = Bicim.Nesne("EgzozIc_" + i, dis, _egzozMesh, g._egzozIcMat).transform;
                ic.localPosition = new Vector3(0f, 0.04f, 0f);
                ic.localScale = new Vector3(0.58f, 0.72f, 0.58f);
                g._egzozIc[i] = ic;
            }

            // Kafa üstü sürücü tepki balonu (altın +, nitro şimşek, çarpma !, lider taç, korna)
            if (_dikKare == null)
            {
                _dikKare = new Mesh
                {
                    vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                };
            }
            if (_emoteDoku == null) _emoteDoku = EmoteDokulari();
            g._tepkiMat = new Material(v.parcacik) { renderQueue = 3040 };
            g._tepkiMat.SetTexture("_BaseMap", _emoteDoku[0]);
            g._tepkiMat.SetColor("_Renk", Color.white);
            g._tepkiBalon = Bicim.Nesne("TepkiBalon", g._ic, _dikKare, g._tepkiMat).transform;
            g._tepkiBalon.localPosition = new Vector3(0f, 3.1f, -0.45f);
            g._tepkiBalon.gameObject.SetActive(false);

            // Hızlandırıcının mavi ışığı: arabanın arkasında kameraya dönük yumuşak hale
            g._maviMat = new Material(v.parcacik) { renderQueue = 2998 };
            g._maviMat.SetTexture("_BaseMap", Arac.IsikDokusu());
            g._maviHale = Bicim.Nesne("MaviHale", g.transform, _dikKare, g._maviMat).transform;
            g._maviHale.gameObject.SetActive(false);

            // Safari modunda kaputun üstünde atılmayı bekleyen top
            if (yakalaModu)
            {
                g._top = Top.Gorsel(v, g._ic, new Vector3(0f, 1.15f, 1.25f), TopCap, k.top);
            }

            g.Yerlestir(Ayarlar.GovdeOlcek, Vector3.zero);
            return g;
        }

        public void Yerlestir(float olcek, Vector3 yer)
        {
            _temelOlcek = olcek;
            _ic.localScale = Vector3.one * olcek;
            transform.localPosition = yer; transform.localScale = Vector3.one * Ayarlar.GovdeBuyut;
            transform.localRotation = Quaternion.identity;
        }

        /// <summary>Serbest sürüşte rampadan uçarken yerden yüksekliği (m) ve takla açısı. Gölge yerde kalır.</summary>
        public float Ucus, UcusDon;

        float _uc, _ucHiz, _kirma, _kirmaHiz, _serbest = 1f, _viraj, _virajHiz;
        /// <summary>
        /// Araba yerde, robotun ArabaIleri kadar önünde durur ve etrafa bakınca yerinden kıpırdamaz (eskiden ekrana asılıydı: yana bakınca pistten çıkıyor,
        /// çubukta olduğu yerde dönüp düz gidiyordu). Pist varsa hep pistin üstünde, tuttuğu şeritte ve yolun yönündedir. Burnu ancak gerçekten yana giderken
        /// o yana döner. Düz pistin ucunda robotla birlikte yayı çizer.
        /// </summary>
        /// <param name="yanHiz">pistte yana kayma hızı, m/sn</param>
        /// <param name="uc">düz pistin ucundaki dönüşün ne kadarı bitti, dönmüyorsa eksi</param>
        public void Konumlandir(Goz goz, Pist pist, float s, float d, float yanHiz, float hiz, float uc, float dt)
        {
            float viraj = 0f, a = goz.Yaw * Mathf.Deg2Rad; var on = goz.Konum + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Ayarlar.ArabaIleri; float yaw = goz.Yaw;
            _serbest = Mathf.MoveTowards(_serbest, pist == null || uc >= 0f ? 1f : 0f, dt * 3f);
            if (pist != null)
            {
                // bakılan yerin pistteki izdüşümü: göz her karede aktığı için araba da akar
                int i0 = Mathf.RoundToInt(s / pist.Adim), iyi = i0; float e = float.MaxValue;
                for (int k = -8; k <= 8; k++) { float m = (pist.Orta[pist.Sar(i0 + k)] - on).sqrMagnitude; if (m < e) { e = m; iyi = i0 + k; } }
                int j = pist.Sar(iyi); float ps = iyi * pist.Adim + Mathf.Clamp(Vector2.Dot(on - pist.Orta[j], pist.Teget[j]), -pist.Adim, pist.Adim);
                float w = Mathf.SmoothStep(0f, 1f, _serbest);
                on = Vector2.Lerp(pist.Yer(ps, d), on, w); yaw = Mathf.LerpAngle(pist.YawS(ps + Ayarlar.GovdeViraj), yaw, w);
                viraj = (1f - w) * Mathf.Clamp(Mathf.DeltaAngle(pist.YawS(ps - 0.1f), pist.YawS(ps + 0.3f)) / 30f, -1f, 1f);
            }
            float kirma = uc >= 0f ? 0f : Mathf.Clamp(Mathf.Atan2(yanHiz, Mathf.Max(0.2f, hiz)) * Mathf.Rad2Deg, -Ayarlar.GovdeKirma, Ayarlar.GovdeKirma);
            _kirma = Mathf.SmoothDamp(_kirma, kirma, ref _kirmaHiz, 0.07f, float.MaxValue, dt);
            if (uc >= 0f) viraj = 1f;      // düz pistin ucunda hep sağa dönülür
            _viraj = Mathf.SmoothDamp(_viraj, viraj, ref _virajHiz, 0.12f, float.MaxValue, dt);
            _uc = Mathf.SmoothDamp(_uc, uc >= 0f ? Ayarlar.GovdeUcYan * Mathf.Sin(Mathf.PI * Mathf.Clamp01(uc * 0.9f + 0.1f)) : 0f, ref _ucHiz, 0.14f, float.MaxValue, dt);
            transform.position = new Vector3(on.x, 0f, on.y);
            transform.rotation = Quaternion.Euler(0f, yaw + _kirma + _uc, 0f);
        }

        public void Sars(float guc) => _ziplaHiz += guc;

        /// <summary>Hacim koruyan Squash & Stretch (kalkış/nitroda uzama, çarpmada ezilme).</summary>
        public void VurguEzil(float guc = 0.22f) => _ezilHiz += guc * 12f;

        /// <summary>Kasadaki sürücünün canlı tepkisi (Jump, Yes, Dance, HitRecieve).</summary>
        public void SurucuTepki(string klip, float sure = 0.75f)
        {
            _tepkiKlip = klip;
            _tepkiSure = Mathf.Max(_tepkiSure, sure);
            _surucuPop = Mathf.Max(_surucuPop, 0.36f);
            if (Surucu != null) Surucu.Oynat(klip);
        }

        /// <summary>Sürücünün kafası üstünde belirgin simge balonu ve zıplama tepkisi çıkarır.</summary>
        public void TepkiGoster(string tur, float sure = 0.95f)
        {
            if (_tepkiMat == null || _emoteDoku == null) return;
            int idx = tur == "altin" ? 0 : tur == "nitro" ? 1 : tur == "hata" ? 2 : tur == "lider" ? 3 : 4;
            _tepkiMat.SetTexture("_BaseMap", _emoteDoku[idx]);
            _balonSure = _balonOmur = sure;
            _surucuPop = 0.45f;
            _ziplaHiz += tur == "hata" ? -0.18f : 0.22f;
            if (_tepkiBalon != null) _tepkiBalon.gameObject.SetActive(true);
        }

        /// <summary>Hava halka kapısından geçerken kamerayı sallamadan neşeli 360° varil dönüşü + zıplama.</summary>
        public void Varil()
        {
            _varilSure = 0.45f;
            _ziplaHiz += 0.35f;
            VurguEzil(0.24f);
        }

        /// <param name="cubuk">direksiyon: ön tekerler ve yana yatış. Burnun yönü Konumlandir'dan gelir</param>
        /// <param name="yon">robotun burnu ile bakış arasındaki açı, derece (pistte 0)</param>
        /// <param name="takla">kalan çarpma süresi</param>
        public void Guncelle(float cubuk, float yon, float hiz, bool nitro, float takla, float dt, float kivilcim = 0f, float ruzgar = 0f, float topHazir = 1f, float serit = 0f)
        {
            if (dt <= 0f) return;
            _mavi = Mathf.MoveTowards(_mavi, serit, dt / 0.25f);
            _maviHale.gameObject.SetActive(_mavi > 0.01f);
            if (_mavi > 0.01f)
            {
                var kam = Camera.main;
                _maviHale.position = transform.position + Vector3.up * 0.055f;
                if (kam != null) { var bak = _maviHale.position - kam.transform.position; _maviHale.rotation = Quaternion.LookRotation(bak); _maviHale.position += bak.normalized * 0.08f; }
                _maviHale.localScale = new Vector3(0.34f, 0.26f, 1f) * (0.92f + 0.06f * Mathf.Sin(Time.time * 5f)) * Mathf.Lerp(0.6f, 1f, _mavi);
                var mc = Ayarlar.SeritMavi; mc.a = 0.62f * _mavi; _maviMat.SetColor("_Renk", mc);
            }
            if (_neon != "") { var nc = Arac.Neon(_neon); nc.a = 0.80f; _neonMat.SetColor("_Renk", nc); }
            float ivme = Mathf.Clamp((hiz - _hiz) / dt, -1f, 1f);
            _hiz = Mathf.Lerp(_hiz, hiz, 1f - Mathf.Exp(-dt / 0.12f));
            _yatma = Mathf.SmoothDamp(_yatma, cubuk, ref _yatmaHiz, 0.08f, float.MaxValue, dt);
            _burun = Mathf.SmoothDamp(_burun, -ivme * 3f - (nitro ? 4f : 0f), ref _burunHiz, 0.12f, float.MaxValue, dt);
            _ziplaHiz += (-_zipla * 500f - _ziplaHiz * 10f) * dt; _zipla += _ziplaHiz * dt;
            _ezilHiz += (-_ezil * 420f - _ezilHiz * 15f) * dt; _ezil = Mathf.Clamp(_ezil + _ezilHiz * dt, -0.30f, 0.32f);

            float sY = 1f + _ezil;
            float sXZ = 1f / Mathf.Sqrt(Mathf.Max(0.55f, sY));
            _ic.localScale = new Vector3(sXZ, sY, sXZ) * _temelOlcek;

            float u = takla > 0f ? 1f - takla / Ayarlar.EngelSure : 0f;
            _don = u * u * (3f - 2f * u) * 360f;
            if (_varilSure > 0f)
            {
                _varilSure = Mathf.Max(0f, _varilSure - dt);
                float v = 1f - _varilSure / 0.45f;
                _varil = v * v * (3f - 2f * v) * 360f;
            }
            else _varil = 0f;
            _yon = Mathf.SmoothDamp(_yon, Mathf.Clamp(yon * Ayarlar.GovdeDonusPay, -Ayarlar.GovdeDonusEnCok, Ayarlar.GovdeDonusEnCok), ref _yonHiz, 0.10f, float.MaxValue, dt);
            _ic.localPosition = new Vector3(_yatma * 0.006f, Mathf.Clamp(_zipla, -0.01f, 0.04f) + Ucus / Ayarlar.GovdeBuyut, nitro ? 0.008f : 0f);
            _ic.localRotation = Quaternion.Euler(_burun + UcusDon, _yon + _don, -Mathf.Clamp(_yatma + _viraj * 0.5f, -1.2f, 1.2f) * 9f + _varil);
            var teker = Quaternion.Euler(0f, Mathf.Clamp(_yatma + _viraj * 0.7f, -1f, 1f) * Ayarlar.OnTeker, 0f);
            if (_solTeker != null) _solTeker.localRotation = teker;
            if (_sagTeker != null) _sagTeker.localRotation = teker;

            // Alt AR telemetri halkası rengi ve hafif dönüş açısı
            if (_isikDisk != null) _isikDisk.localRotation = Quaternion.Euler(0f, _yatma * 18f, 0f);
            if (_isikMat != null)
            {
                Color c = new Color(0f, 0f, 0f, 0f);
                if (nitro) { c = _mavi > 0f ? Ayarlar.SeritMavi : Ayarlar.Nitro; c.a = 0.65f; }
                else if (kivilcim >= 1f) { c = Ayarlar.Renk(0xC65BFF); c.a = 0.60f + 0.15f * Mathf.Sin(Time.time * 18f); }
                else if (kivilcim >= 0.52f) { c = Ayarlar.Kivilcim; c.a = 0.54f; }
                else if (kivilcim > 0.08f) { c = Ayarlar.Nitro; c.a = 0.38f; }
                else if (ruzgar > 0.15f) { c = Color.Lerp(Ayarlar.Nitro, Color.white, 0.4f); c.a = 0.28f + ruzgar * 0.34f; }
                else if (hiz > 0.05f) { c = new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.20f); }
                _isikMat.SetColor("_Renk", Color.Lerp(_isikMat.GetColor("_Renk"), c, 1f - Mathf.Exp(-dt * 12f)));
            }

            // Çift arka aero şeritleri: normal sürüşte ince parıltı, özel anlarda geniş parlak iz
            if (_aeroIz != null && _aeroMat != null)
            {
                bool guclu = nitro || kivilcim > 0.20f || ruzgar > 0.25f || _varilSure > 0f;
                bool normal = hiz > 0.15f;
                bool izAcik = guclu || normal;
                Color icRenk = _varilSure > 0f ? Ayarlar.Altin : kivilcim >= 1f ? Ayarlar.Renk(0xC65BFF) : kivilcim >= 0.52f ? Ayarlar.Kivilcim : nitro ? Ayarlar.Nitro : guclu ? Color.white : Ayarlar.Nitro;
                icRenk.a = guclu ? 0.85f : normal ? 0.38f : 0f;
                _aeroMat.SetColor("_Renk", icRenk);
                float genislik = guclu ? 0.011f : 0.006f;
                for (int i = 0; i < _aeroIz.Length; i++)
                {
                    _aeroIz[i].startWidth = genislik;
                    _aeroIz[i].emitting = izAcik;
                }
            }

            // Çift 3B egzoz jet alevleri (32 Hz titreşim)
            if (_egzozDis != null && _egzozDisMat != null && _egzozIcMat != null)
            {
                bool plazma = nitro || kivilcim >= 1f || _varilSure > 0f;
                float tit = 0.5f + 0.5f * Mathf.Sin(Time.time * 32f * Mathf.PI * 2f);
                float tit2 = 0.5f + 0.5f * Mathf.Sin(Time.time * 47f * Mathf.PI * 2f + 1.3f);
                float uz, en, alfa;
                Color disRenk, icRenk;
                if (plazma)
                {
                    uz = Mathf.Lerp(1.60f, 2.40f, tit);
                    en = Mathf.Lerp(1.05f, 1.28f, tit2);
                    alfa = 0.88f;
                    disRenk = _varilSure > 0f ? Ayarlar.Altin : kivilcim >= 1f ? Ayarlar.Renk(0xC65BFF) : Ayarlar.Nitro;
                    icRenk = Color.white;
                }
                else if (hiz > 0.15f)
                {
                    uz = Mathf.Lerp(0.70f, 1.05f, tit);
                    en = Mathf.Lerp(0.85f, 1.02f, tit2);
                    alfa = 0.68f;
                    disRenk = Color.Lerp(Ayarlar.Kivilcim, Ayarlar.Altin, tit2 * 0.6f);
                    icRenk = Ayarlar.Altin;
                }
                else
                {
                    uz = Mathf.Lerp(0.25f, 0.45f, tit);
                    en = 0.65f;
                    alfa = 0.35f;
                    disRenk = Ayarlar.Kivilcim;
                    icRenk = Ayarlar.Altin;
                }
                disRenk.a = alfa;
                icRenk.a = Mathf.Clamp01(alfa + 0.10f);
                _egzozDisMat.SetColor("_Renk", disRenk);
                _egzozIcMat.SetColor("_Renk", icRenk);
                for (int i = 0; i < _egzozDis.Length; i++)
                {
                    float sFark = i == 0 ? uz : Mathf.Lerp(uz * 0.90f, uz * 1.10f, tit2);
                    _egzozDis[i].localScale = new Vector3(en, sFark, en);
                }
            }

            // Kafa üstü tepki balonu animasyonu
            if (_tepkiBalon != null && _tepkiMat != null)
            {
                if (_balonSure > 0f)
                {
                    _balonSure -= dt;
                    float uB = 1f - Mathf.Clamp01(_balonSure / Mathf.Max(0.1f, _balonOmur));
                    float olcekB = (1.35f + 0.65f * Mathf.Exp(-uB * 14f)) * (1f - uB * 0.15f);
                    _tepkiBalon.localPosition = _surucuBazYer + new Vector3(0f, 1.9f + uB * 0.35f, 0.1f);
                    _tepkiBalon.localScale = Vector3.one * (olcekB * 0.55f);
                    var kam = Camera.main;
                    if (kam != null) _tepkiBalon.rotation = Quaternion.LookRotation(_tepkiBalon.position - kam.transform.position);
                    Color bc = Color.white;
                    bc.a = Mathf.Clamp01((1f - uB) * 3.5f);
                    _tepkiMat.SetColor("_Renk", bc);
                    if (_balonSure <= 0f) _tepkiBalon.gameObject.SetActive(false);
                }
            }

            if (_top != null)
            {
                // atıştan sonra yeni top taşarak dolar, beklerken hafif zıplar
                float t = Mathf.Clamp01((topHazir - 0.35f) / 0.65f), tas = t * (1f + 0.35f * Mathf.Sin(t * Mathf.PI));
                _top.localScale = Vector3.one * (TopCap * Mathf.Max(0.001f, tas));
                _top.localPosition = new Vector3(0f, 1.15f + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 3.4f)), 1.25f);
                _top.Rotate(0f, 40f * dt, 0f, Space.Self);
            }

            // Canlı sürücü hareketi: ritmik zıplama, belirgin tepki büyümesi, viraja yatma ve ifade döngüsü
            if (Surucu != null)
            {
                _surucuPop = Mathf.MoveTowards(_surucuPop, 0f, dt * 2.2f);
                float tempo = nitro ? 11f : hiz > 0.06f ? 7.2f : 4.2f;
                float amp = nitro ? 0.145f : hiz > 0.06f ? 0.095f : 0.042f;
                float zip = Mathf.Abs(Mathf.Sin(Time.time * tempo)) * amp + _surucuPop * 0.32f;
                Surucu.transform.localPosition = _surucuBazYer + Vector3.up * zip;
                Surucu.transform.localScale = Vector3.one * (1f + _surucuPop * 0.55f);
                Surucu.transform.localRotation = Quaternion.Euler(_burun * 0.5f, _yatma * 18f + Mathf.Sin(Time.time * 2.6f) * 6f, -_yatma * 14f + Mathf.Sin(Time.time * tempo * 0.5f) * (hiz > 0.04f ? 6f : 3f));
                if (_tepkiSure > 0f)
                {
                    _tepkiSure -= dt;
                    Surucu.Oynat(_tepkiKlip);
                }
                else
                {
                    int dilim = Mathf.FloorToInt(Time.time / 2.8f) % 3;
                    string klip = nitro || _varilSure > 0f ? "Dance" : hiz > 0.18f ? (dilim == 0 ? "Dance" : dilim == 1 ? "Yes" : "Jump") : (dilim == 0 ? "Dance" : "Idle");
                    Surucu.Oynat(klip);
                }
            }
        }

        static Texture2D[] EmoteDokulari()
        {
            // 0: altın (+), 1: nitro (şimşek), 2: hata (!), 3: lider (taç), 4: korna (dalga)
            Color[] bg = { Ayarlar.Altin, Ayarlar.Nitro, Ayarlar.AnaDugme, Ayarlar.Altin, Ayarlar.Renk(0xFFFFFF) };
            Color[] fg = { Color.white, Color.white, Color.white, Ayarlar.Kontur, Ayarlar.KenarTasi };
            var arr = new Texture2D[5];
            const int b = 96;
            for (int k = 0; k < 5; k++)
            {
                var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < b; y++)
                {
                    for (int x = 0; x < b; x++)
                    {
                        float dx = (x - 47.5f) / 42f, dy = (y - 47.5f) / 42f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r > 1.0f) { t.SetPixel(x, y, Color.clear); continue; }
                        Color c = r > 0.86f ? Ayarlar.Kontur : bg[k];
                        bool simge = false;
                        if (k == 0) simge = (Mathf.Abs(dx) < 0.16f && Mathf.Abs(dy) < 0.48f) || (Mathf.Abs(dy) < 0.16f && Mathf.Abs(dx) < 0.48f);
                        else if (k == 1) simge = (dy > 0f && Mathf.Abs(dx - (0.28f - dy * 0.55f)) < 0.17f && dy < 0.6f) || (dy <= 0.08f && Mathf.Abs(dx - (-0.08f + dy * 0.5f)) < 0.17f && dy > -0.6f);
                        else if (k == 2) simge = (Mathf.Abs(dx) < 0.15f && dy > -0.10f && dy < 0.52f) || (Mathf.Sqrt(dx * dx + (dy + 0.36f) * (dy + 0.36f)) < 0.15f);
                        else if (k == 3) simge = (dy > -0.35f && dy < 0.05f && Mathf.Abs(dx) < 0.52f) || (dy >= 0.05f && dy < 0.42f && (Mathf.Abs(dx) < 0.14f || Mathf.Abs(Mathf.Abs(dx) - 0.38f) < 0.12f));
                        else
                        {
                            float rr = Mathf.Sqrt((dx + 0.15f) * (dx + 0.15f) + dy * dy);
                            simge = (Mathf.Abs(rr - 0.35f) < 0.09f && dx > 0f) || (Mathf.Abs(rr - 0.62f) < 0.09f && dx > 0f) || (dx > -0.45f && dx < -0.05f && Mathf.Abs(dy) < 0.22f);
                        }
                        if (simge && r < 0.84f) c = fg[k];
                        c.a = Mathf.Clamp01((1.0f - r) * 14f);
                        t.SetPixel(x, y, c);
                    }
                }
                t.Apply();
                arr[k] = t;
            }
            return arr;
        }

        static Texture2D HaleDokusu()
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Vector2 q = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f);
                    float r = q.magnitude;
                    float yumusak = Mathf.Clamp01(1f - r * r);
                    float halka = Mathf.Clamp01(1f - Mathf.Abs(r - 0.68f) / 0.055f);
                    // Öne bakan keskin yön yayı (diegetic steering chevron)
                    float onOk = q.y > 0.35f ? Mathf.Clamp01(1f - Mathf.Abs(Mathf.Abs(q.x) * 1.45f + (q.y - 0.88f)) / 0.09f) * Mathf.Clamp01(0.45f - Mathf.Abs(q.x)) * 2.5f : 0f;
                    float a = Mathf.Clamp01(yumusak * yumusak * 0.48f + halka * 0.62f + onOk * 0.90f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            return t;
        }
    }
}
