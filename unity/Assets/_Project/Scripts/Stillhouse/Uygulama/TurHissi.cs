using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Turun hissi: aynı olay ekranda, seste, elde ve robotun kendisinde (gerçek LED ve buzzer) aynı anda duyulur.
    /// Ölçüler (game-juice ilkeleri): tepki 0,1 sn'den hızlı, bir olaya en çok üç kanal, olaylar arasında sakinlik,
    /// saniyede en çok üç parlama. Arkadan gelen tehlike ekranda gösterilmez (karar), yalnız ses ve titreşimle sezilir.
    /// </summary>
    public sealed partial class TurOyunu
    {
        /// <summary>Titreşim isteği: ağır motor, ince motor (0–1), süre (sn). Uygulama kola ya da telefona gönderir.</summary>
        public event Action<float, float, float> Titresim;
        /// <summary>Darbede kamera camında beliren çatlak: 1 yeni, yavaşça solar, hasar durdukça çok silik kalır.</summary>
        public float CamCatlak01 { get; private set; }
        public int CamCatlakTohumu { get; private set; }
        /// <summary>Tılsım bir eşiği geçtiğinde 1'e çıkıp söner (madalyonda genişleyen halka).</summary>
        public float TilsimNabzi { get; private set; }

        static readonly Color SisRengi = new Color(0.62f, 0.72f, 0.80f);
        static readonly Color SakinIsik = new Color(0.46f, 0.66f, 0.84f), HuzursuzIsik = new Color(0.96f, 0.62f, 0.28f), OfkeIsik = new Color(0.95f, 0.20f, 0.12f);
        static readonly Color KancaIsigi = new Color(1f, 0.80f, 0.42f);

        YolIsiklari _rehber, _hat;
        ArEfektleri _efekt;
        readonly List<Vector2> _yolNoktalar = new List<Vector2>(), _hatYolu = new List<Vector2>();
        Vector2? _yolHedef;
        float _yolSaat, _komutKis, _kivilcimBirikim, _yakalamaTitre, _esikSaat;
        int _tilsimEsigi;
        readonly Queue<Kule> _baglanan = new Queue<Kule>();
        readonly HashSet<string> _baglanmis = new HashSet<string>();
        Kule _baglananKule;
        bool _baglandi;
        float _baglanmaSure;
        int _baglananSayisi;

        sealed class VarlikIzi { public YaratikAktor A; public YaratikAktor.Hal Once; public Vector2 SonSis; }
        readonly List<VarlikIzi> _izler = new List<VarlikIzi>();

        void HisKur()
        {
            _efekt = ArEfektleri.Yap(_efektKok);
            _rehber = YolIsiklari.Yap(_efektKok, "YolIsiklari");
            _hat = YolIsiklari.Yap(_efektKok, "SinyalHatti");
            _rehber.Gorunur = _hat.Gorunur = Ev != null ? (Func<Vector2, bool>)null : YolNoktasiGorunur;
            _baglananSayisi = 0;
            _baglanmis.Clear();
            KasetKur();
            EvHaliKur();
            RicaKur();
            TelsizKur();
        }

        void HisTemizle()
        {
            _efekt = null;
            _rehber = _hat = null;   // nesneler _efektKok ile silinir
            _yolNoktalar.Clear();
            _yolHedef = null;
            _izler.Clear();
            _baglanan.Clear();
            _baglananKule = null;
            _komutKis = _kivilcimBirikim = 0f;
            CamCatlak01 = TilsimNabzi = 0f;
            _tilsimEsigi = 0;
            _telsizIstek = null;
            Ses?.TelsizSustur();
            Ses?.EvHaliAyarla(OrtamSarti.Sakin);
            EvGecesiSifirla();
        }

        /// <summary>Gerçek odada ışık yalnız kameranın o an açık gördüğü zeminde yanar, eşyanın üstüne düşmez.</summary>
        bool YolNoktasiGorunur(Vector2 c)
        {
            if (Derinlik == null) return true;
            var v = new Vector3(c.x, 0f, c.y);
            if (!Derinlik.CanliDerinlikAcikMi(v, 0.10f)) return false;
            return Derinlik.Harita == null || Derinlik.Harita.YolAcikMi(new Vector3(Kaynak.Konum.x, 0f, Kaynak.Konum.y), v);
        }

        Vector3 KancaYeri()
        {
            float yr = Kaynak.Yaw * Mathf.Deg2Rad;
            return new Vector3(Kaynak.Konum.x + Mathf.Sin(yr) * 0.22f, 0.10f, Kaynak.Konum.y + Mathf.Cos(yr) * 0.22f);
        }

        void HisGuncelle(Vector2 p, float dt)
        {
            if (_efekt == null) return;
            _komutKis = Mathf.Max(0f, _komutKis - dt);
            _esikSaat -= dt;
            CamCatlak01 = Mathf.MoveTowards(CamCatlak01, Robot.Hasar > 0 && !Robot.Bozuldu ? Mathf.Min(0.10f * Robot.Hasar, 0.2f) : 0f, dt / 6f);
            TilsimNabzi = Mathf.MoveTowards(TilsimNabzi, 0f, dt / 0.8f);
            _efekt.Kanca = KancaYeri();
            _efekt.Far01 = Robot.FarAcik && !Robot.Bozuldu && !Saklaniyor ? 1f - FarTitreme01 * 0.6f : 0f;
            BaglantiGuncelle(p, dt);
            EvIsigiGuncelle(dt);
            if (Ayar.KuleKurulum) return;
            KasetBak();
            VarlikHissi();
            KalpHissi();
            TilsimEsikleri();
            YakalamaHissi(dt);
            EvHaliGuncelle(dt);
            TelsizGuncelle(dt);
            RicaSay(dt);
        }

        // ------------------------------------------------------------ ışıklı yol
        /// <summary>Hedefe giden yol robotun önünden başlayıp yavaş yavaş açılır. Yol bilinmiyorsa hiçbir şey çizilmez.</summary>
        void YolGoster(Vector2? hedef, Color renk, float dt)
        {
            if (_rehber == null) return;
            if (!hedef.HasValue) { _rehber.Kapat(); _yolNoktalar.Clear(); _yolHedef = null; return; }
            _yolSaat -= dt;
            bool yeni = !_yolHedef.HasValue || Vector2.Distance(_yolHedef.Value, hedef.Value) > 0.35f;
            if (!yeni && _yolSaat > 0f) return;
            _yolSaat = 0.45f;
            _yolHedef = hedef;
            if (!YolHesapla(Kaynak.Konum, hedef.Value, _yolNoktalar)) { _rehber.Kapat(); return; }
            _rehber.Rehber(_yolNoktalar, renk, yeni);
        }

        /// <summary>Simülasyonda evin planından, gerçek odada yalnız robotun bu turda geçtiği yerlerden.</summary>
        bool YolHesapla(Vector2 bas, Vector2 son, List<Vector2> cikis)
        {
            if (Ev != null) return EvdeYolBul(bas, son, cikis);
            if (!Yol.YolBul(bas, son, cikis, 0.9f)) return false;
            if (Vector2.Distance(cikis[0], bas) > 0.10f) cikis.Insert(0, bas);
            return cikis.Count > 1;
        }

        /// <summary>İş bitince ya da pil azalınca Kapı'ya dönüş yolu mavi ışıklarla açılır.</summary>
        void DonusYolu(Vector2 p, float dt)
        {
            var kapi = Kuleler.Find(k => k.Kapi);
            bool goster = kapi != null && !Robot.Bozuldu && !Saklaniyor && !KapiAcik && (_yakalandi || _sonIsKalibre || Robot.Batarya <= 0.20f)
                && Vector2.Distance(p, kapi.Onu) > 0.7f;
            YolGoster(goster ? kapi.Onu : (Vector2?)null, YolIsiklari.KapiRengi, dt);
            if (kapi?.Gorsel != null) kapi.Gorsel.Cagri = goster || _yakalandi ? 1f : 0f;
        }

        // ------------------------------------------------------------ kuleye bağlanma anı
        /// <summary>
        /// Kule ilk kez görülünce: robotun önünden kuleye ışık akar, ulaşınca kulenin halkası tırmanır, tepesinden dalga yayılır,
        /// robotun kendi lambası iki kez kırpar, buzzer öter. Her yeni kulede ses bir perde yükselir.
        /// </summary>
        public void KuleBaglandi(Kule k)
        {
            if (!Aktif || k == null || k.Gorsel == null || !_baglanmis.Add(k.Ad)) return;
            _baglanan.Enqueue(k);
        }

        void BaglantiGuncelle(Vector2 p, float dt)
        {
            if (_baglananKule == null)
            {
                if (_baglanan.Count == 0) return;
                _baglananKule = _baglanan.Dequeue();
                _baglandi = false;
                _baglanmaSure = 0f;
                var son = _baglananKule.Konum + _baglananKule.Normal * 0.10f;
                _hatYolu.Clear();
                if (Vector2.Distance(p, son) > 0.75f && (Ev == null || EvdeDuzAcik(p, _baglananKule.Onu)))
                {
                    _hatYolu.Add(p);
                    _hatYolu.Add(son);
                    _hat.Hat(_hatYolu, _baglananKule.Kapi ? YolIsiklari.KapiRengi : YolIsiklari.BaglantiRengi);
                }
                return;
            }
            _baglanmaSure += dt;
            var k = _baglananKule;
            if (!_baglandi && (_hatYolu.Count == 0 || _hat.HatUlasti))
            {
                _baglandi = true;
                _baglanmaSure = 0f;
                if (!k.Kapi) _baglananSayisi++;
                if (k.Gorsel != null)
                {
                    k.Gorsel.BaglantiNabzi = 1f;
                    SinyalIsini.Baslat(k.Gorsel.transform);
                }
                Ses?.KuleBaglandiCal(k.Kapi ? 0 : _baglananSayisi);
                Buzzer("EF_BAGLANDI");
                bool far = Robot.FarAcik;
                LedOynat((!far, 0.10f), (far, 0.10f), (!far, 0.10f));
                Titresim?.Invoke(0.12f, 0.55f, 0.09f);
                if (!Ayar.SahaEgitimi) Bildir(k.Kapi ? "Kapı bulundu." : Ayar.KuleKurulum ? k.Ad + " bağlandı, ev haritasına işlendi." : k.Ad + " bağlandı.", 2.6f);
            }
            if (_baglandi && _baglanmaSure > 1.1f) _baglananKule = null;
        }

        // ------------------------------------------------------------ varlığın odadaki izi
        void VarlikHissi()
        {
            _efekt.IsiklariSil();
            int n = 0;
            VarlikIsle(Aktor, n++);
            foreach (var k in _kopyalar) VarlikIsle(k, n++);
            for (int i = _izler.Count - 1; i >= 0; i--) if (_izler[i].A != Aktor && !_kopyalar.Contains(_izler[i].A)) _izler.RemoveAt(i);
        }

        void VarlikIsle(YaratikAktor a, int sira)
        {
            if (a == null) return;
            var iz = _izler.Find(x => x.A == a);
            if (iz == null) { iz = new VarlikIzi { A = a, Once = a.Durum, SonSis = a.Konum2 }; _izler.Add(iz); }
            float g = a.Gorunurluk01;
            bool gizli = a.Durum == YaratikAktor.Hal.Gizli;
            if (iz.Once == YaratikAktor.Hal.Gizli && !gizli)
            {
                // Önce sis toplanır, varlık onun içinden belirir
                _efekt.SisPatlamasi(a.Konum2, 9, 0.34f, SisRengi, 0.30f);
                iz.SonSis = a.Konum2;
            }
            else if (iz.Once != YaratikAktor.Hal.Kaciyor && a.Durum == YaratikAktor.Hal.Kaciyor && !_yakalandi && g > 0.15f)
                _efekt.SisPatlamasi(a.Konum2, 7, 0.28f, SisRengi, 0.26f * g);
            iz.Once = a.Durum;
            if (gizli || g < 0.05f) return;
            // Geçtiği yerde birkaç saniye asılı kalan sis. Her türde aynıdır, enerjisini ele vermez
            if (Vector2.Distance(iz.SonSis, a.Konum2) > 0.15f)
            {
                iz.SonSis = a.Konum2;
                _efekt.Sis(a.Konum2 + UnityEngine.Random.insideUnitCircle * 0.04f, Vector2.zero, 0.16f, 0.34f, 2.8f, 0.20f * g, SisRengi);
            }
            // Altındaki ışık ruh hâlini anlatır: sakinken soğuk ve soluk, huzursuzken kehribar, saldırırken kızıl
            float huzur = a.Tehlikeli ? 1f : Mathf.Clamp01((_ilgi - 0.30f) / 0.50f);
            var renk = huzur < 0.6f ? Color.Lerp(SakinIsik, HuzursuzIsik, huzur / 0.6f) : Color.Lerp(HuzursuzIsik, OfkeIsik, (huzur - 0.6f) / 0.4f);
            float nefes = 0.85f + 0.15f * Mathf.Sin(Time.time * Mathf.Lerp(1.6f, 7f, huzur));
            _efekt.ZeminIsigi(sira, a.Konum2, renk, Mathf.Lerp(0.10f, 0.26f, huzur) * g * nefes, Mathf.Lerp(0.70f, 0.95f, huzur));
        }

        /// <summary>Üstüne gelen varlık yaklaştıkça kalp atışı elde duyulur. Sesle aynı vuruşta atar, hangi yönden geldiğini söylemez.</summary>
        void KalpHissi()
        {
            int vurus = Ses != null ? Ses.KalpVurusu() : 0;
            if (vurus == 0 || Aktor == null || !Aktor.Tehlikeli || Aktor.Mesafe > 2.6f || Guvende || Robot.Bozuldu) return;
            float g = Mathf.InverseLerp(2.6f, 0.6f, Aktor.Mesafe);
            if (vurus == 1) Titresim?.Invoke(0.20f + 0.55f * g, 0.05f, 0.075f);
            else Titresim?.Invoke(0.10f + 0.32f * g, 0f, 0.055f);
        }

        static readonly float[] TilsimEsikDegeri = { 0.33f, 0.66f, 0.90f };

        /// <summary>Madalyonun üç dalgası sırayla uyandığında kısa bir tık ve hafif bir dokunuş. Sürekli titremez.</summary>
        void TilsimEsikleri()
        {
            int e = 0;
            for (int i = 0; i < 3; i++) if (Tilsim01 >= TilsimEsikDegeri[i] - (_tilsimEsigi > i ? 0.10f : 0f)) e = i + 1;
            if (e > _tilsimEsigi && _esikSaat <= 0f && !Saklaniyor)
            {
                _esikSaat = 3.5f;
                TilsimNabzi = 1f;
                Ses?.TilsimEsigi(e);
                Titresim?.Invoke(0.05f * e, 0.18f + 0.12f * e, 0.04f + 0.015f * e);
            }
            _tilsimEsigi = e;
        }

        // ------------------------------------------------------------ yakalama ve darbe
        void YakalamaHissi(float dt)
        {
            bool doluyor = SeciliYakalama >= 0 && YakalamaBasili && YakalamaDoluyor && Aktor != null && Aktor.Gorunur
                && (YakalamaDurum == YakalamaDurumu.Aktif || YakalamaDurum == YakalamaDurumu.KapatmaPenceresi);
            if (!doluyor) { _kivilcimBirikim = 0f; return; }
            // Varlıktan kancaya akan ışık doldukça sıklaşır, elde de aynı tempoda güçlenir
            _kivilcimBirikim += dt * Mathf.Lerp(6f, 22f, YakalamaDolum);
            while (_kivilcimBirikim >= 1f)
            {
                _kivilcimBirikim -= 1f;
                var b = new Vector3(Aktor.Konum2.x, 0.14f, Aktor.Konum2.y) + UnityEngine.Random.insideUnitSphere * 0.08f;
                _efekt.Emilen(b, UnityEngine.Random.Range(0.45f, 0.70f), UnityEngine.Random.Range(0.018f, 0.030f), 0.85f, KancaIsigi);
            }
            _yakalamaTitre -= dt;
            if (_yakalamaTitre > 0f) return;
            _yakalamaTitre = Mathf.Lerp(0.42f, 0.16f, YakalamaDolum);
            Titresim?.Invoke(0.08f + 0.25f * YakalamaDolum, 0.14f + 0.22f * YakalamaDolum, 0.05f);
        }

        /// <summary>Varlık kancaya emilir: kıvılcımlar, küçülen beden, kancada parlayan halka, elde tek dolu vuruş.</summary>
        void YutulmaHissi()
        {
            Kaset?.An(4, "YAKALANDI", TurSuresi);
            if (_efekt == null || Aktor == null) return;
            var m = new Vector3(Aktor.Konum2.x, 0.15f, Aktor.Konum2.y);
            for (int i = 0; i < 26; i++)
                _efekt.Emilen(m + UnityEngine.Random.insideUnitSphere * 0.13f, UnityEngine.Random.Range(0.40f, 0.65f), UnityEngine.Random.Range(0.020f, 0.036f), 1f, KancaIsigi, i * 0.016f);
            _efekt.SisPatlamasi(Aktor.Konum2, 6, 0.24f, SisRengi, 0.22f);
            _efekt.HalkaAc(KancaYeri(), 0.03f, 0.26f, 0.55f, 0.9f, KancaIsigi, false, 0.55f);
            _efekt.HalkaAc(KancaYeri(), 0.02f, 0.15f, 0.40f, 0.8f, Color.white, false, 0.60f);
            Ses?.YutulmaCal();
            Titresim?.Invoke(0.70f, 0.85f, 0.22f);
            bool far = Robot.FarAcik;
            LedOynat((!far, 0.12f), (far, 0.10f), (!far, 0.12f), (far, 0.10f));
        }

        /// <summary>Darbe: robot bir an sendeler (yalnız komut kısılır), cam çatlar, lamba kırpar.</summary>
        void DarbeHissi(bool sert)
        {
            Kaset?.An(3, "DARBE", TurSuresi);
            _komutKis = 0.35f;
            if (sert) { CamCatlak01 = 1f; CamCatlakTohumu++; }
            bool far = Robot.FarAcik;
            LedOynat((!far, 0.08f), (far, 0.09f), (!far, 0.08f), (far, 0.12f), (!far, 0.08f));
        }

        // ------------------------------------------------------------ evin o geceki hâli (iş dosyasından)
        public TurAleti? SartAleti => Ayar?.Dosya?.YaniltanAlet;
        float RuhCarpani => Ayar?.Dosya == null ? 1f : Ayar.Dosya.Ruh == RuhHali.Sakin ? 0.85f : Ayar.Dosya.Ruh == RuhHali.Sinirli ? 1.20f : 1f;

        // Kanıt sayılmayan ev sesleri: her tur ikisi, sırası ve zamanı rastgele
        static readonly string[] EvSesleri = { "ev_saat", "ev_boru", "ev_telefon", "ev_radyo", "ev_kapi", "ev_ruzgar", "ev_buzdolabi" };
        readonly List<(float zaman, string ses)> _evPlani = new List<(float, string)>();
        float _sartSaati;

        void EvHaliKur()
        {
            _evPlani.Clear();
            _sartSaati = 14f + (float)_rng.NextDouble() * 10f;
            if (Ayar.SahaEgitimi || Ayar.KuleKurulum) return;
            int a = _rng.Next(EvSesleri.Length), b = (a + 1 + _rng.Next(EvSesleri.Length - 1)) % EvSesleri.Length;
            _evPlani.Add((50f + (float)_rng.NextDouble() * 60f, EvSesleri[a]));
            // Fırtınalı gecede ikinci ses yerine elektrik düşer, robotun lambası da kırpar
            _evPlani.Add((150f + (float)_rng.NextDouble() * 110f, Ayar.Dosya != null && Ayar.Dosya.Ortam == OrtamSarti.Firtina ? "ev_voltaj" : EvSesleri[b]));
            Ses?.EvHaliAyarla(Ayar.Dosya != null ? Ayar.Dosya.Ortam : OrtamSarti.Sakin);
        }

        bool Gergin => (Aktor != null && (Aktor.Tehlikeli || Aktor.Gorunur)) || YakalamaDurum == YakalamaDurumu.Aktif || YakalamaDurum == YakalamaDurumu.KapatmaPenceresi || Buz01 > 0.2f;

        void EvHaliGuncelle(float dt)
        {
            if (Robot.Bozuldu || KapiAcik) return;
            bool gergin = Gergin;
            if (_evPlani.Count > 0 && TurSuresi >= _evPlani[0].zaman)
            {
                // Gerilimli ana denk gelirse bekler: ev sesi varlığın sesini örtmez
                if (gergin) _evPlani[0] = (TurSuresi + 8f, _evPlani[0].ses);
                else
                {
                    EvSesiCal(_evPlani[0].ses, 0.55f);
                    if (_evPlani[0].ses == "ev_voltaj")
                    {
                        FarTitreme01 = 1f;
                        bool far = Robot.FarAcik;
                        LedOynat((!far, 0.10f), (far, 0.14f), (!far, 0.18f));
                    }
                    _evPlani.RemoveAt(0);
                }
            }
            if (Ayar.Dosya == null) return;
            _sartSaati -= dt;
            if (_sartSaati > 0f || gergin) return;
            switch (Ayar.Dosya.Ortam)
            {
                case OrtamSarti.Firtina: SimsekCak(); _sartSaati = 32f + (float)_rng.NextDouble() * 30f; break;
                case OrtamSarti.Tren: TrenGec(); _sartSaati = 70f + (float)_rng.NextDouble() * 40f; break;
                case OrtamSarti.Sokak: ArabaGec(); _sartSaati = 36f + (float)_rng.NextDouble() * 34f; break;
                case OrtamSarti.Doseme: EvSesiCal("sart_doseme", 0.45f); _sartSaati = 30f + (float)_rng.NextDouble() * 24f; break;
                default: _sartSaati = 60f; break;
            }
        }

        void EvSesiCal(string ad, float ses) => Ses?.EvSesi(ad, ses, ((float)_rng.NextDouble() - 0.5f) * 1.5f);

        // ------------------------------------------------------------ merkez telsizi
        // Kısa, seyrek ve yalnız telefondan. Pil ve donanım uyarısı söylemez (onlar kuru dijital sestir), varlığın türüne
        // dair hiçbir şey sezdirmez. Ses dosyaları Resources/Ses/telsiz/<dil>/<grup>_<sıra>, tools/ses_uret/telsiz.py üretir
        static readonly Dictionary<string, string[]> TelsizSozleri = new Dictionary<string, string[]>
        {
            { "bas", new[] { "Merkezden masa sekize. Görüntünüz geliyor. Başlayabilirsiniz.", "Masa sekiz, bağlantı temiz. Kapı hemen arkanızda.", "Merkez dinlemede. Acele etmeyin, ev sizden eski.",
                "Masa sekiz, kayıt başladı. Kolay gelsin.", "Ev sahipleri dışarıda. İçeride yalnız olmanız gerekiyor." } },
            { "ag", new[] { "Sinyal ağı kuruldu. Sizi net görüyoruz.", "Bütün kuleler hatta. Tılsıma güvenin." } },
            { "teshis", new[] { "Teşhisiniz kayda geçti.", "Teşhis alındı. Dosyaya işliyoruz.", "Anlaşıldı. Adını yazdık." } },
            { "yakalandi", new[] { "Kapak kapandı. Şimdi onu eve getirin.", "Muhafaza onaylandı. Kapıya dönün." } },
            { "kayip", new[] { "Masa sekiz, görüntünüz kesildi. Masa sekiz?", "Masa sekiz, cevap verin. Hattı kapatıyoruz." } },
            { "bitti", new[] { "Robot içeride. Kapı kapandı.", "Dönüşünüz kaydedildi. Fişiniz masada." } },
            { "tuhaf", new[] { "Masa sekiz, az önce siz mi konuştunuz?", "Ekranda iki robot görünüyor. Cihaz hatası olmalı.", "Dosyada bu evin boş olduğu yazıyor. Siz işinize bakın.", "Masa sekiz, burada kapı çalıyor. Siz misiniz?" } },
            { "yedi", new[] { "Operatör yedi, duyuyor musunuz? Affedersiniz, yanlış hat." } },
            { "egitim", new[] { "Merkezden yeni operatöre. Bu bir eğitim. Robot zarar görmez, hesabınızdan para kesilmez." } },
            { "egitimson", new[] { "Eğitim tamam. Gerçek evler bu kadar sabırlı değildir." } },
        };
        static readonly Dictionary<string, int> _telsizSonra = new Dictionary<string, int>();   // oturum boyunca sırayla: aynı söz üst üste gelmez
        string _telsizIstek;
        float _telsizSaat, _tuhafSaat;

        void TelsizKur()
        {
            _tuhafSaat = -1f;
            if (Ayar.KuleKurulum) return;
            TelsizIste(Ayar.SahaEgitimi ? "egitim" : "bas", Ayar.SahaEgitimi ? 1.2f : 5.2f);
            // İlk işlerden sonra, arada bir: merkezin hattına karışan tuhaf bir söz
            if (!Ayar.SahaEgitimi && Ayar.Asama >= OyunAsamasi.Yakalama && _rng.NextDouble() < 0.38) _tuhafSaat = 80f + (float)_rng.NextDouble() * 110f;
        }

        void TelsizIste(string grup, float gecikme) { _telsizIstek = grup; _telsizSaat = gecikme; }

        void TelsizGuncelle(float dt)
        {
            if (_tuhafSaat > 0f && TurSuresi > _tuhafSaat && _telsizIstek == null && !_yakalandi && !Robot.Bozuldu)
            {
                _tuhafSaat = -1f;
                TelsizIste(Ilerleme.V.Gelen.Contains("op7_yok") && _rng.NextDouble() < 0.4 ? "yedi" : "tuhaf", 0f);
            }
            if (_telsizIstek == null) return;
            _telsizSaat -= dt;
            if (_telsizSaat > 0f) return;
            // Varlık ortadayken söz kesilir, sakinleşince söylenir. Bu ikisi beklemez
            bool beklemez = _telsizIstek == "kayip" || _telsizIstek == "yakalandi";
            if (!beklemez && (Gergin || KapiAcik || Robot.Bozuldu || Saklaniyor)) { _telsizSaat = 2f; return; }
            string grup = _telsizIstek;
            _telsizIstek = null;
            TelsizSoyle(grup);
        }

        void TelsizSoyle(string grup)
        {
            var sozler = TelsizSozleri[grup];
            if (!_telsizSonra.TryGetValue(grup, out int i)) i = _rng.Next(sozler.Length);
            _telsizSonra[grup] = (i + 1) % sozler.Length;
            if (Ses == null || !Ses.TelsizSoyle(grup + "_" + (i + 1))) return;
            // Yazısı da geçer, ama o an duran bir uyarının yerini almaz
            if (Time.time > BildirimZamani && !Bitti) Bildir(Dil.Hazir("“" + Dil.Cevir(sozler[i]) + "”"), 4.5f);
        }

        // ------------------------------------------------------------ müşterinin ricası
        readonly int[] _kullanilan = new int[5];
        readonly HashSet<string> _gezilen = new HashSet<string>();
        float _hizliSure, _farSure;

        void RicaKur()
        {
            Array.Clear(_kullanilan, 0, _kullanilan.Length);
            _gezilen.Clear();
            _hizliSure = _farSure = 0f;
        }

        void RicaSay(float dt)
        {
            if (Hareket && Robot.AktifVites == Vites.Hizli) _hizliSure += dt;
            if (Robot.FarAcik) _farSure += dt;
            foreach (var k in Kuleler) if (!k.Kapi && Vector2.Distance(Kaynak.Konum, k.Konum) < 1.3f) _gezilen.Add(k.Ad);
        }

        /// <summary>Deftere ve rapora: rica şu ana kadar bozulmadı mı.</summary>
        public bool RicaBozuldu => Ayar?.Dosya != null && Ayar.Dosya.Rica switch
        {
            Rica.Sessiz => _hizliSure > IsDosyasi.SessizSinir,
            Rica.AzFar => _farSure > IsDosyasi.FarSinir,
            Rica.PortalYok => _portalSayisi > 0,
            Rica.TuzYok => _kullanilan[(int)TurAleti.Tuz] > 0,
            Rica.MumYok => _kullanilan[(int)TurAleti.Mum] > 0,
            _ => false,
        };

        bool RicaTuttuMu()
        {
            if (Ayar?.Dosya == null || Ayar.Dosya.Rica == Rica.Yok || Robot.Bozuldu || !Cekirdek.Defter.SeciliTeshis.HasValue || RicaBozuldu) return false;
            return Ayar.Dosya.Rica switch
            {
                Rica.Album => _fotoSayisi >= 2,
                Rica.ButunKuleler => _gezilen.Count >= 2 && _gezilen.Count >= Kuleler.FindAll(k => !k.Kapi).Count,
                _ => true,
            };
        }
    }
}
