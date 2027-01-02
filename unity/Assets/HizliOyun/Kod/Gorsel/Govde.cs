using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Robotun üstünden bakarken görünen küçük dünya eksenli araba.
    /// Kameraya değil sürüş yönüne bağlıdır: 360° bakışta araba duvarlara dönmez, pistte kendi yönünde kalır.
    /// Hacim koruyan esneme, altında yön halkası, iki ışık izi, egzoz alevi ve safaride kaputun üstündeki top.
    /// </summary>
    public sealed class Govde : MonoBehaviour
    {
        Transform _ic, _isikDisk, _top; Transform[] _alev; Material _isikMat, _alevMat;
        readonly System.Collections.Generic.List<(Transform t, bool on, Quaternion bas)> _teker = new System.Collections.Generic.List<(Transform, bool, Quaternion)>(); readonly System.Collections.Generic.List<Material> _boya = new System.Collections.Generic.List<Material>();
        TrailRenderer[] _aeroIz;
        Material _aeroMat;
        float _yatma, _yatmaHiz, _burun, _burunHiz, _hiz, _zipla, _ziplaHiz, _don, _yon, _yonHiz;
        float _ezil, _ezilHiz, _temelOlcek = 0.045f, _tepkiSure, _surucuPop, _alevGuc, _teker360, _yuk, _ucBurun, _ucTakla;
        string _tepkiKlip, _neon = "";
        Material _neonMat, _maviMat; Transform _maviHale; float _mavi;
        Vector3 _surucuBazYer;
        const float TopCap = 0.62f, TopY = 0.95f, TopZ = 1.05f;
        static Texture2D _haleDoku;
        static Mesh _dikKare;

        public YaratikModeli Surucu { get; private set; }
        /// <summary>Safari modunda topun elden çıktığı dünya noktası.</summary>
        public Vector3 TopUc => _top != null && _top.gameObject.activeSelf ? _top.position : transform.position + transform.forward * 0.09f + Vector3.up * 0.04f;

        public static Govde Kur(Varliklar v, Camera kam, Takili k, bool yakalaModu = false)
        {
            var g = new GameObject("Govde").AddComponent<Govde>();
            g.transform.SetParent(null, false);
            g._ic = new GameObject("Ic").transform;
            g._ic.SetParent(g.transform, false);
            var m = Arac.Kur(v, k.araba, g._ic, g._boya); float boy = Arac.SurucuBoy(k.araba);
            g.Surucu = YaratikModeli.Kur(v, k.surucu, g._ic, boy);
            g._surucuBazYer = Arac.Koltuk(k.araba);
            g.Surucu.transform.localPosition = g._surucuBazYer;
            Sapka.Tak(v, g.Surucu, k.sapka, boy);
            foreach (var t in m.GetComponentsInChildren<Transform>())
            {
                if (t.name.StartsWith("wheel-", System.StringComparison.Ordinal)) g._teker.Add((t, t.name.Contains("front"), t.localRotation));
            }
            foreach (var r in g.GetComponentsInChildren<Renderer>()) if (r.sharedMaterial.HasProperty("_KonturKalinlik")) r.sharedMaterial.SetFloat("_KonturKalinlik", 0.0018f);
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

            // Çift arka aero ışık şeridi (TrailRenderer): normal sürüşte ince, nitro ve kıvılcımda parlak geniş iz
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

            g._alev = Arac.AlevKur(v, g._ic, k.araba, out g._alevMat);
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

            // Hızlandırıcının mavi ışığı: arabanın arkasında kameraya dönük yumuşak hale
            g._maviMat = new Material(v.parcacik) { renderQueue = 2998 };
            g._maviMat.SetTexture("_BaseMap", Arac.IsikDokusu());
            g._maviHale = Bicim.Nesne("MaviHale", g.transform, _dikKare, g._maviMat).transform;
            g._maviHale.gameObject.SetActive(false);

            // Safari modunda kaputun üstünde atılmayı bekleyen top
            if (yakalaModu)
            {
                g._top = Top.Gorsel(v, g._ic, new Vector3(0f, TopY, TopZ), TopCap, k.top);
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
        /// <summary>Yarıştaki rampadan uçuş: yükseklik, burun ve yan takla. Bir sonraki <see cref="Guncelle"/> çizer.</summary>
        public void Rampada(float yuk, float burun, float takla) { _yuk = yuk; _ucBurun = burun; _ucTakla = takla; }
        /// <summary>Çizilen arabanın gövdesi (rampada havada).</summary>
        public Transform Ic => _ic;
        /// <summary>Islak yolda baş aşağı görüntüsü çizilir.</summary>
        public void AynaAc() => Arac.AynaKur(_ic, _boya);
        /// <summary>Direksiyon başında bakarken arabanın dışı çizilmez.</summary>
        public void Gizle(bool gizli) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !gizli; }
        bool _izKapali;
        /// <summary>Rampada ve takla atarken ışık izleri kesilir, yoksa havada düğüm olur.</summary>
        public void IzKes(bool kes) { if (kes == _izKapali) return; _izKapali = kes; foreach (var z in _aeroIz) z.Clear(); }
        void OnDestroy() { foreach (var m in _boya) Destroy(m); foreach (var m in new[] { _isikMat, _alevMat, _aeroMat, _neonMat, _maviMat }) Destroy(m); }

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

        /// <param name="cubuk">direksiyon: ön tekerler ve yana yatış. Burnun yönü Konumlandir'dan gelir</param>
        /// <param name="yon">robotun burnu ile bakış arasındaki açı, derece (pistte 0)</param>
        /// <param name="takla">kalan çarpma süresi</param>
        public void Guncelle(float cubuk, float yon, float hiz, bool nitro, float takla, float dt, float kivilcim = 0f, float topHazir = 1f, float serit = 0f)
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
            _yon = Mathf.SmoothDamp(_yon, Mathf.Clamp(yon * Ayarlar.GovdeDonusPay, -Ayarlar.GovdeDonusEnCok, Ayarlar.GovdeDonusEnCok), ref _yonHiz, 0.10f, float.MaxValue, dt);
            _ic.localPosition = new Vector3(_yatma * 0.006f, Mathf.Clamp(_zipla, -0.01f, 0.04f) + Ucus / Ayarlar.GovdeBuyut, nitro ? 0.008f : 0f);
            _ic.localRotation = Quaternion.Euler(_burun + UcusDon, _yon + _don, -Mathf.Clamp(_yatma + _viraj * 0.5f, -1.2f, 1.2f) * 9f);
            Arac.Ucur(_ic, _yuk, _ucBurun, _ucTakla);
            var kir = Quaternion.Euler(0f, Mathf.Clamp(_yatma + _viraj * 0.7f, -1f, 1f) * Ayarlar.OnTeker, 0f);
            _teker360 = Mathf.Repeat(_teker360 + hiz * dt / (0.3f * _temelOlcek * Ayarlar.GovdeBuyut) * Mathf.Rad2Deg, 360f);
            foreach (var (t, on, bas) in _teker) t.localRotation = bas * (on ? kir : Quaternion.identity) * Quaternion.Euler(_teker360, 0f, 0f);

            // Alt AR telemetri halkası rengi ve hafif dönüş açısı
            if (_isikDisk != null) _isikDisk.localRotation = Quaternion.Euler(0f, _yatma * 18f, 0f);
            if (_isikMat != null)
            {
                Color c = new Color(0f, 0f, 0f, 0f);
                if (nitro) { c = _mavi > 0f ? Ayarlar.SeritMavi : Ayarlar.Nitro; c.a = 0.65f; }
                else if (kivilcim >= 1f) { c = Ayarlar.Renk(0xC65BFF); c.a = 0.60f + 0.15f * Mathf.Sin(Time.time * 18f); }
                else if (kivilcim >= 0.52f) { c = Ayarlar.Kivilcim; c.a = 0.54f; }
                else if (kivilcim > 0.08f) { c = Ayarlar.Nitro; c.a = 0.38f; }
                else if (hiz > 0.05f) { c = new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.20f); }
                _isikMat.SetColor("_Renk", Color.Lerp(_isikMat.GetColor("_Renk"), c, 1f - Mathf.Exp(-dt * 12f)));
            }

            // Çift arka aero şeritleri: normal sürüşte ince parıltı, özel anlarda geniş parlak iz
            if (_aeroIz != null && _aeroMat != null)
            {
                bool guclu = nitro || kivilcim > 0.20f;
                bool normal = hiz > 0.15f;
                bool izAcik = (guclu || normal) && !_izKapali;
                Color icRenk = kivilcim >= 1f ? Ayarlar.Renk(0xC65BFF) : kivilcim >= 0.52f ? Ayarlar.Kivilcim : nitro ? Ayarlar.Nitro : guclu ? Color.white : Ayarlar.Nitro;
                icRenk.a = guclu ? 0.85f : normal ? 0.38f : 0f;
                _aeroMat.SetColor("_Renk", icRenk);
                float genislik = guclu ? 0.011f : 0.006f;
                for (int i = 0; i < _aeroIz.Length; i++)
                {
                    _aeroIz[i].startWidth = genislik;
                    _aeroIz[i].emitting = izAcik;
                }
            }

            _alevGuc = Mathf.MoveTowards(_alevGuc, nitro || kivilcim >= 1f ? 1f : hiz > 0.12f ? 0.16f : 0.05f, dt * 5f); Arac.AlevCiz(_alev, _alevMat, _alevGuc);

            if (_top != null)
            {
                // atıştan sonra yeni top taşarak dolar, beklerken hafif zıplar
                float t = Mathf.Clamp01((topHazir - 0.35f) / 0.65f), tas = t * (1f + 0.35f * Mathf.Sin(t * Mathf.PI));
                _top.localScale = Vector3.one * (TopCap * Mathf.Max(0.001f, tas));
                _top.localPosition = new Vector3(0f, TopY + 0.08f * Mathf.Abs(Mathf.Sin(Time.time * 3.4f)), TopZ);
                _top.Rotate(0f, 40f * dt, 0f, Space.Self);
            }

            // Canlı sürücü hareketi: ritmik zıplama, belirgin tepki büyümesi, viraja yatma ve ifade döngüsü
            if (Surucu != null)
            {
                _surucuPop = Mathf.MoveTowards(_surucuPop, 0f, dt * 2.2f);
                float tempo = nitro ? 11f : hiz > 0.06f ? 7.2f : 4.2f;
                float amp = nitro ? 0.110f : hiz > 0.06f ? 0.070f : 0.030f;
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
                    string klip = nitro ? "Dance" : hiz > 0.18f ? (dilim == 0 ? "Dance" : dilim == 1 ? "Yes" : "Jump") : (dilim == 0 ? "Dance" : "Idle");
                    Surucu.Oynat(klip);
                }
            }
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
