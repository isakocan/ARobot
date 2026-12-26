using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Pistsiz 360° Kristal Safari yakalama oyunu ve ekip ısınma turu.</summary>
    public sealed partial class Uygulama
    {
        YakalaOyunu _yakala;
        YakalaEkrani _yakalaEkran;
        readonly List<AvGorsel> _av = new List<AvGorsel>();
        float _yakalaSon;
        Action _isinmaBitti;
        /// <summary>Serbest Safari alanının yarıçapı: görünen 2 m'nin solma payı dışında kalan yeri.</summary>
        const float ArenaR = 2.32f;
        Transform _sonarHalka, _arenaHalka, _radarDisk;
        Material _sonarMat, _arenaMat, _radarMat;
        readonly List<(Transform kristal, Material sutunMat, Material kristalMat, float faz)> _arenaPilon = new List<(Transform, Material, Material, float)>();
        static readonly int RitimShaderId = Shader.PropertyToID("_HizliRitim");
        float _sonarYas = 99f, _pariltiAra;
        Av _kilitliAv;
        readonly List<Top> _toplar = new List<Top>();
        float _atisTampon;

        OtoPilot YakalaOto => _yakala != null && _yakala.Isinma ? _yakala.Oto : null;      // serbest safaride bakış piste çekilmez, araba gidilen yönü gösterir
        Kumanda YakalaKumandasi => _yakalaEkran != null ? _yakalaEkran.Kumanda : null;

        void YakalaTemizle()
        {
            if (_yakalaEkran != null) _yakalaEkran.Kumanda.Sil();
            foreach (var a in _av) if (a != null) Destroy(a.gameObject);
            if (_sonarHalka != null) Destroy(_sonarHalka.gameObject);
            if (_arenaHalka != null) Destroy(_arenaHalka.gameObject);
            if (_radarDisk != null) Destroy(_radarDisk.gameObject);
            _av.Clear(); _arenaPilon.Clear(); _yakala = null; _yakalaEkran = null; _sonarHalka = null; _sonarMat = null; _arenaHalka = null; _arenaMat = null; _radarDisk = null; _radarMat = null; _sonarYas = 99f; _kilitliAv = null;
            foreach (var t in _toplar) if (t != null) Destroy(t.gameObject);
            _toplar.Clear(); _atisTampon = 0f;
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(true);
            if (_nesneler != null) _nesneler.gameObject.SetActive(true);
        }

        void YakalaBaslat()
        {
            _ekranlar.Kapat(); DunyaTemizle();
            // Pist varsa pistli Safari, yoksa serbest odada Safari
            bool pistli = _pist != null;
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(pistli);
            if (_nesneler != null) _nesneler.gameObject.SetActive(false);
            Ac(Ekran.Yakala);
            Ayarlar.ArkaAyarla(true);
            _bakis.Sifirla();
            _bakis.SensorleriAc();
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus, false);
            if (_robot != null) _yakala.Acik = q => derinlik.CanliDerinlikAcikMi(new Vector3(q.x, 0f, q.y), 0.14f);
            else if (_sanal != null) _yakala.OdaSiniri = _sanal.Oda;
            if (_isaretSahnesi != null)
            {
                _isaretSahnesi.ModAyarla(SahneModu.Yakala);
                _yakala.PortalIste = (out Vector2 yer) => _isaretSahnesi.RastgelePortal(out yer, out _);
            }
            _yakala.Oldu += AvOlayi;
            _yakalaEkran = YakalaEkrani.Kur(varliklar, false);
            _yakalaEkran.Kumanda.MerkezleBas = () => _bakis.Merkezle();
            _yakalaEkran.Kumanda.AyarKur(-110f, OyunAyarIste);
            _govde = Govde.Kur(varliklar, kamera, _kisi.takili, true);
            _efekt.Korna = _kisi.takili.korna;
            _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikKisik);
            _yakalaSon = 0f;

            // Sadece pistsiz serbest modda 6 pilonlu çevre halkası ve zemin radarı
            if (!pistli)
            {
                _arenaMat = new Material(varliklar.parcacik) { renderQueue = 2992 };
                _arenaMat.SetTexture("_BaseMap", ArenaKesikliDoku());
                _arenaMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.34f));
                var aAg = Bicim.Dondur(new[] { new Vector2(ArenaR - 0.06f, 0.008f), new Vector2(ArenaR + 0.06f, 0.008f), new Vector2(ArenaR + 0.06f, 0.018f), new Vector2(ArenaR - 0.06f, 0.018f) }, 48);
                _arenaHalka = Bicim.Nesne("ArenaSinirHalkasi", null, aAg, _arenaMat).transform;
                _arenaHalka.position = new Vector3(_goz.Konum.x, 0f, _goz.Konum.y);

                var pilonSutunMesh = Bicim.Dondur(new[] { new Vector2(0.042f, 0.0f), new Vector2(0.072f, 0.65f) }, 12);
                var pilonKristalMesh = Bicim.Dondur(new[] { new Vector2(0.001f, -0.068f), new Vector2(0.036f, 0f), new Vector2(0.001f, 0.068f) }, 6);
                var pilonDoku = PilonSutunDokusu();
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI * 2f / 6f;
                    var kok = new GameObject("ArenaPilon_" + i).transform;
                    kok.SetParent(_arenaHalka, false);
                    kok.localPosition = new Vector3(Mathf.Cos(a) * ArenaR, 0f, Mathf.Sin(a) * ArenaR);
                    var sMat = new Material(varliklar.parcacik) { renderQueue = 2994 };
                    sMat.SetTexture("_BaseMap", pilonDoku);
                    sMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.24f));
                    Bicim.Nesne("Sutun", kok, pilonSutunMesh, sMat);
                    var kMat = Bicim.Toon(varliklar, i % 2 == 0 ? Ayarlar.Nitro : Ayarlar.Altin);
                    kMat.SetFloat("_KonturKalinlik", 0.0010f);
                    var kristal = Bicim.Nesne("Kristal", kok, pilonKristalMesh, kMat).transform;
                    kristal.localPosition = new Vector3(0f, 0.50f, 0f);
                    _arenaPilon.Add((kristal, sMat, kMat, i * 1.05f));
                }

                _radarMat = new Material(varliklar.parcacik) { renderQueue = 2991 };
                _radarMat.SetTexture("_BaseMap", RadarDokusu());
                _radarMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.24f));
                _radarDisk = Bicim.Nesne("SafariRadar", null, Bicim.Kare(), _radarMat).transform;
                _radarDisk.position = new Vector3(_goz.Konum.x, 0.006f, _goz.Konum.y);
                _radarDisk.localScale = new Vector3(ArenaR * 2f, 1f, ArenaR * 2f);
            }
        }

        static Texture2D PilonSutunDokusu()
        {
            var t = new Texture2D(4, 32, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float v = y / 31f;
                float a = Mathf.Sin(Mathf.Clamp01(v * 2.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - v, 1.7f);
                var c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D RadarDokusu()
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Vector2 q = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f);
                    float r = q.magnitude;
                    if (r > 1f) { t.SetPixel(x, y, Color.clear); continue; }
                    float ang = Mathf.Repeat(Mathf.Atan2(q.y, q.x), Mathf.PI * 2f);
                    float dilim = Mathf.Clamp01(1f - ang / (Mathf.PI * 0.42f));
                    float cizgi = Mathf.Clamp01(1f - Mathf.Abs(r - 0.55f) / 0.025f) * 0.25f;
                    float a = (dilim * dilim * 0.72f + cizgi) * (1f - r * 0.25f) * Mathf.Clamp01((1f - r) * 8f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            t.Apply();
            return t;
        }

        static Texture2D ArenaKesikliDoku()
        {
            var t = new Texture2D(128, 4, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int x = 0; x < 128; x++)
            {
                bool acik = (x % 16) < 10;
                var c = new Color(1f, 1f, 1f, acik ? 1f : 0.12f);
                for (int y = 0; y < 4; y++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        /// <summary>Ekip için yavaş tek tur: robot pisti gezer, işaretler yeniden öğrenilir.</summary>
        void IsinmaBaslat(Action bitti)
        {
            _ekranlar.Kapat(); DunyaTemizle();
            Ac(Ekran.Yakala);
            if (_nesneler != null) { Destroy(_nesneler.gameObject); _nesneler = null; }
            if (_pistAgi != null) _pistAgi.gameObject.SetActive(true);
            _bakis.Sifirla();
            _yakala = new YakalaOyunu(_pist, _kaynak, _donus, true);
            _yakalaEkran = YakalaEkrani.Kur(varliklar, true);
            _govde = Govde.Kur(varliklar, kamera, new Takili());
            _isinmaBitti = bitti; _yakalaSon = 0f;
            _yakalaEkran.Kumanda.AyarKur(-30f, OyunAyarIste);
        }

        void AvOlayi(Olay o, Av a, int deger)
        {
            AvGorsel ag = null;
            if (o == Olay.YaratikCikti && a != null) { ag = AvGorsel.Kur(varliklar, a); _av.Add(ag); }
            else if (a != null) { for (int i = 0; i < _av.Count; i++) if (_av[i].Av == a) { ag = _av[i]; break; } }

            var k = _yakalaEkran.Kumanda;
            Vector3 yer = kamera.transform.position + kamera.transform.forward * 0.8f;
            if (a != null) yer = new Vector3(a.Yer.x, a.Y + (o == Olay.YaratikCikti ? 0.04f : 0.14f), a.Yer.y);
            _efekt.Ver(o, yer, o == Olay.Bitis ? 2f : (o == Olay.Yakalandi || o == Olay.Mukemmel) ? _yakala.Seri : deger);
            var e = kamera.WorldToScreenPoint(yer);
            switch (o)
            {
                case Olay.Tik:
                    k.Mesaj(deger.ToString(), 0.95f, Color.white, 1.5f);
                    if (deger >= 1 && deger <= 3) _efekt.Anons(deger == 3 ? "uc" : deger == 2 ? "iki" : "bir", true);
                    break;
                case Olay.Basla:
                    k.Mesaj("BAŞLA!", 0.9f, Ayarlar.Altin);
                    _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes);
                    _efekt.Anons("av_basla", true);
                    break;
                case Olay.SonTur:
                    k.Mesaj("SON 15 SANİYE!", 1.3f, Ayarlar.Altin, 0.7f);
                    _efekt.Ses.Muzik(varliklar.muzikYakala, Ayarlar.MuzikSes, 1.1f);
                    _efekt.Anons("son_15", true);
                    break;
                case Olay.YaratikCikti:
                    if (a != null && a.Tur.Kisilik == AvKisilik.Ejder)
                    {
                        k.Mesaj("ALTIN EJDER SAHADA!", 1.4f, Ayarlar.Altin, 0.66f);
                        _efekt.Ses.Cal("ejder_uyari", 0.82f);
                        _efekt.Anons("ejder", true);
                        _robot?.Buzzer("EF_ZIL");
                    }
                    break;
                case Olay.Sonar:
                    _sonarYas = 0f;
                    _govde?.SurucuTepki("Jump", 0.65f);
                    if (_sonarHalka != null) _sonarHalka.position = new Vector3(_goz.Konum.x, 0.01f, _goz.Konum.y);
                    break;
                case Olay.KalkanKirildi:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Jump", 0.65f);
                    _yakalaEkran.Ucan(deger == 1 ? "KALKAN KIRILDI!" : "AŞIRI YÜK!", e, Ayarlar.Nitro);
                    _efekt.Anons("kalkan", false, 5.2f);
                    break;
                case Olay.Yakalandi:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Dance", 0.8f);
                    _govde?.TepkiGoster("altin", 0.85f);
                    _yakalaEkran.Ucan("+" + deger, e, Ayarlar.Altin);
                    if (_yakala.Seri >= 3) _efekt.Anons("seri", false, 5.5f);
                    break;
                case Olay.Nitro:
                    _govde?.VurguEzil(0.16f);
                    _govde?.SurucuTepki("Dance", 0.8f);
                    _govde?.TepkiGoster("nitro", 0.8f);
                    break;
                case Olay.Mukemmel:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _govde?.SurucuTepki("Jump", 0.85f);
                    _govde?.TepkiGoster("lider", 0.95f);
                    _yakalaEkran.Ucan("MÜKEMMEL +" + deger, e, Ayarlar.RakipRengi);
                    _efekt.Anons(_yakala.Seri >= 3 ? "seri" : "yakalandi", false, 5.2f);
                    break;
                case Olay.Atis: _govde?.SurucuTepki("Jump", 0.45f); break;
                case Olay.Carpisma:
                    ag?.Vurgu(true, _efekt.FlasIzin());
                    _yakalaEkran.Ucan("BİR DAHA!", e, Color.white);
                    break;
                case Olay.Kacti: _yakalaEkran.Ucan("KAÇTI", e, Color.white); break;
                case Olay.Bitis:
                    k.Mesaj("SÜRE DOLDU", 1.5f, Ayarlar.Altin, 0.8f);
                    _efekt.Anons("sure_doldu", true);
                    break;
            }
        }

        void YakalaGuncelle(float dt)
        {
            if (_yakala.Isinma)
            {
                _yakala.Guncelle(dt, _girdi.Gaz, _goz.Yaw);
                if (_yakala.Bitti && (_yakalaSon += dt) > 0.2f && !_karartma.Suruyor)
                {
                    var f = _isinmaBitti; _isinmaBitti = null; if (f != null) Gec(f);
                }
                return;
            }

            _yakala.Guncelle(dt, _girdi.Gaz, _goz.Yaw + _bakis.EkYaw, _girdi.Cubuk, _girdi.Nitro);

            // 1) Ekranda yaratığın üstüne dokunmak ona top atar
            Av secili = null;
            bool at = _girdi.AtBasti;
            foreach (var p in _yakalaEkran.Kumanda.Dokunus)
            {
                float enU = 1f;
                foreach (var g in _av)
                {
                    if (g.Av.Durum != AvDurumu.Var || (g.Merkez - kamera.transform.position).magnitude > Ayarlar.AtisMenzil) continue;
                    var sp = kamera.WorldToScreenPoint(g.Merkez);
                    if (sp.z < 0.1f) continue;
                    float r = Ayarlar.YaratikBoyu * 0.58f / sp.z * Screen.height * 0.5f / Mathf.Tan(kamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                    float u = Vector2.Distance(p, sp) / Mathf.Max(r * 1.5f, Screen.height * 0.08f);
                    if (u < enU) { enU = u; secili = g.Av; at = true; }
                }
            }
            // 2) Yoksa bakılan yöne en yakın yaratık kendiliğinden kilitlenir, kilit kolay kolay kaymaz
            if (secili == null)
            {
                float enSkor = 999f;
                foreach (var g in _av)
                {
                    if (g.Av.Durum != AvDurumu.Var) continue;
                    var f = g.Merkez - kamera.transform.position;
                    if (f.magnitude > Ayarlar.AtisMenzil) continue;
                    float ang = Vector3.Angle(kamera.transform.forward, f);
                    bool eskiMi = g.Av == _kilitliAv;
                    if (ang >= Ayarlar.AtisAci + (eskiMi ? 10f : 0f)) continue;
                    float skor = ang - (eskiMi ? 12f : 0f);
                    if (skor < enSkor) { enSkor = skor; secili = g.Av; }
                }
            }
            if (secili != _kilitliAv && secili != null)
                _efekt.Ses.Cal("switch14", 0.28f, 1.38f, 0.04f);
            _kilitliAv = secili;
            // Biraz erken basılan atış unutulmaz, top dolunca çıkar
            _atisTampon = at ? 0.22f : Mathf.Max(0f, _atisTampon - dt);
            if (_atisTampon > 0f && _yakala.AtisHazir && !_karartma.Suruyor) { _atisTampon = 0f; TopAt(secili); }

            if (!_yakala.Bitti || (_yakalaSon += dt) < 1.8f || _karartma.Suruyor) return;
            YakalaSonucu();
        }

        void TopAt(Av hedef)
        {
            AvGorsel hg = null;
            foreach (var g in _av) if (g.Av == hedef) hg = g;
            if (hg == null) hedef = null;
            var bas = _govde != null ? _govde.TopUc : kamera.transform.position + kamera.transform.forward * 0.25f;
            Vector3 nokta;
            if (hg != null) nokta = hg.Merkez;
            else
            {
                // hedefsiz atış: bakılan yönde 1,4 m ileriye düşer
                var ileri = kamera.transform.forward; ileri.y = 0f;
                nokta = kamera.transform.position + ileri.normalized * 1.4f; nokta.y = Top.Yaricap;
            }
            bool tutar = _yakala.At(hedef, out bool mukemmel);
            if (!tutar) { _yakalaEkran.Ucan("ERKEN ATTIN", kamera.WorldToScreenPoint(nokta + Vector3.up * 0.12f), Color.white); _efekt.Ses.Cal3B("phaseJump2", nokta, 0.38f, 1.35f); }
            var top = Top.At(varliklar, bas, tutar ? hg : null, nokta, Mathf.Lerp(0.34f, 0.72f, Mathf.InverseLerp(0.5f, Ayarlar.AtisMenzil, Vector3.Distance(bas, nokta))), mukemmel);
            top.Carpti = (g, m) =>
            {
                _efekt.Ses.Cal3B("top_vur", g.Merkez, m ? 0.95f : 0.8f, m ? 1.08f : 1f, 0.05f);
                _efekt.Parca.Sac(Parcaciklar.YildizBicim, m ? 12 : 7, g.Merkez, Vector3.up * 0.25f, 0.55f, m ? Ayarlar.Altin : Color.white, 0.026f, 0.35f, 0.8f);
                _yakala?.Isabet(g.Av, m);
            };
            top.Sekti = (yer, guc) =>
            {
                _efekt.Ses.Cal3B("top_sek", yer, 0.25f + 0.45f * guc, 1f, 0.07f);
                if (guc > 0.35f) _efekt.Parca.Sac(Parcaciklar.Daire, 4, yer + Vector3.down * 0.03f, Vector3.up * 0.06f, 0.16f, new Color(1f, 1f, 1f, 0.5f), 0.022f, 0.28f, 0f);
            };
            _toplar.Add(top);
        }

        void YakalaCiz(float dt)
        {
            if (_yakala == null) return;
            AvGorsel kilitliGorsel = null;
            for (int i = _av.Count - 1; i >= 0; i--)
            {
                var g = _av[i];
                if (g.Av.Durum == AvDurumu.Bitti) { Destroy(g.gameObject); _av.RemoveAt(i); continue; }
                g.Guncelle(kamera, g.Av == _kilitliAv && !_yakala.Bitti, dt);
                if (g.Av == _kilitliAv && g.Av.Durum == AvDurumu.Var) kilitliGorsel = g;
            }
            for (int i = _toplar.Count - 1; i >= 0; i--)
                if (!_toplar[i].Guncelle(_av, dt)) { Destroy(_toplar[i].gameObject); _toplar.RemoveAt(i); }
            if ((_pariltiAra -= dt) <= 0f)
            {
                _pariltiAra = 0.13f;
                float ang = UnityEngine.Random.Range(0f, 6.283f), dist = UnityEngine.Random.Range(0.75f, 2.35f);
                Vector3 py = new Vector3(_goz.Konum.x + Mathf.Sin(ang) * dist, UnityEngine.Random.Range(0.16f, 0.85f), _goz.Konum.y + Mathf.Cos(ang) * dist);
                Color pRenk = UnityEngine.Random.value < 0.33f ? Ayarlar.Altin : UnityEngine.Random.value < 0.5f ? Ayarlar.Nitro : Ayarlar.Renk(0xC69CFF);
                _efekt.Parca.Sac(Parcaciklar.Daire, 1, py, Vector3.up * 0.07f + UnityEngine.Random.insideUnitSphere * 0.04f, 0.04f, pRenk, 0.022f, 1.8f, 0f);
            }
            if (_sonarHalka != null)
            {
                _sonarYas += dt;
                bool g = _sonarYas < 0.75f;
                if (_sonarHalka.gameObject.activeSelf != g) _sonarHalka.gameObject.SetActive(g);
                if (g)
                {
                    float u = _sonarYas / 0.75f;
                    float r = Mathf.Lerp(0.15f, Ayarlar.SonarMenzil, 1f - (1f - u) * (1f - u));
                    _sonarHalka.localScale = new Vector3(r, 1f, r);
                    var c = Ayarlar.Nitro; c.a = (1f - u) * 0.85f;
                    _sonarMat.SetColor("_Renk", c);
                }
            }
            if (_arenaHalka != null && _arenaMat != null)
            {
                float ritim = Shader.GetGlobalFloat(RitimShaderId);
                _arenaHalka.Rotate(Vector3.up, 7f * dt, Space.World);
                Color bazRenk = _yakala.Cilgin ? Color.Lerp(Ayarlar.AnaDugme, Ayarlar.Altin, 0.45f) : Ayarlar.Nitro;
                Color ac = bazRenk;
                ac.a = 0.24f + 0.14f * Mathf.Sin(Time.time * (_yakala.Cilgin ? 6f : 2.2f)) + ritim * 0.08f;
                _arenaMat.SetColor("_Renk", ac);
                for (int i = 0; i < _arenaPilon.Count; i++)
                {
                    var p = _arenaPilon[i];
                    float nabiz = 0.5f + 0.5f * Mathf.Sin(Time.time * (_yakala.Cilgin ? 5.2f : 2.6f) + p.faz);
                    p.kristal.Rotate(Vector3.up, (_yakala.Cilgin ? 160f : 80f) * dt, Space.World);
                    p.kristal.localPosition = new Vector3(0f, 0.50f + Mathf.Sin(Time.time * 2.4f + p.faz) * 0.038f, 0f);
                    Color sc = bazRenk;
                    sc.a = 0.15f + 0.14f * nabiz + ritim * 0.10f;
                    p.sutunMat.SetColor("_Renk", sc);
                    p.kristalMat.SetColor("_Renk", _yakala.Cilgin ? Color.Lerp(Ayarlar.AnaDugme, Ayarlar.Altin, nabiz) : (i % 2 == 0 ? Ayarlar.Nitro : Ayarlar.Altin));
                    p.kristalMat.SetFloat("_Parlama", 0.14f + nabiz * 0.28f + ritim * 0.16f);
                }
            }
            if (_radarDisk != null && _radarMat != null)
            {
                _radarDisk.Rotate(Vector3.up, (_yakala.Cilgin ? 46f : 28f) * dt, Space.World);
                Color rc = _yakala.Cilgin ? Ayarlar.Altin : Ayarlar.Nitro;
                rc.a = 0.18f + 0.08f * Mathf.Sin(Time.time * 3f);
                _radarMat.SetColor("_Renk", rc);
            }
            _govde.Guncelle(_girdi.Cubuk, Mathf.DeltaAngle(_goz.Yaw, _goz.RobotYaw), _kaynak.Hiz, _yakala.NitroAcik, 0f, dt, 0f, 0f, _yakala.AtisDoluluk);
            _efekt.Ses.Motor(_yakala.Basladi && !_oyunAyar, Mathf.Clamp01(_kaynak.Hiz / Ayarlar.HizNormal), _yakala.NitroAcik, 0f);
            _yakalaEkran.Guncelle(_yakala, _girdi, _av, kamera, _bakis.EkYaw, _bakis.EkPitch, kilitliGorsel, dt);
        }

        void YakalaSonucu()
        {
            Ac(Ekran.Sonuc);
            _kisi.para += _yakala.Para; _kisi.yaris++;
            foreach (var t in _yakala.Yakalananlar) if (!_kisi.yakalanan.Contains(t.Model)) _kisi.yakalanan.Add(t.Model);
            _kayit.YakalaEkle(_kisi.ad, _yakala.Para, _yakala.Yakalananlar.Count);
            _kayit.KisileriYaz();
            _efekt.Ses.Muzik(varliklar.muzikMenu, Ayarlar.MuzikSes);
            var l = new List<AvTuru>(_yakala.Yakalananlar); int para = _yakala.Para;
            DunyaTemizle();
            _ekranlar.YakalaSonuc(l, para, _kayit.YakalaSkorlari(3), _ => _efekt.Ver(Olay.Altin, Vector3.down * 5f), () => Gec(() => OdulGoster(YakalaBaslat)));
        }
    }
}
