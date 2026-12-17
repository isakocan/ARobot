using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Uygulamanın girişi. 2. aşama: sanal robotla yarış. Klavye: W gaz, Boşluk nitro, A ve D yön.
    /// Robot nesnesi sahnede kapalı durur (RealRobotLink açılınca robotu kendisi arar), 6. aşamada ekip menüsü açar.
    /// </summary>
    public sealed class Uygulama : MonoBehaviour
    {
        public Varliklar varliklar;
        public Camera kamera;
        public Renderer arkaPlan;
        public DerinlikGorunurlukSistemi derinlik;
        public KameraUyumu uyum;
        public MidasDerinlik midas;
        public RealRobotLink link;
        public RobotVideo video;
        public Renderer kure;

        SanalRobot _kaynak;
        Pist _pist;
        YarisOyunu _oyun;
        Govde _govde;
        Araba[] _rakip;
        PistNesneleri _nesneler;
        Parcaciklar _parca;
        Hud _hud;
        GameObject _sonuc;
        DenemeOyuncusu _deneme;
        Girdi _girdi;
        int _pozNo = -1;
        readonly Goz _goz = new Goz();
        readonly AkisOlcer _akisOlcer = new AkisOlcer();
        static readonly int AkisAdi = Shader.PropertyToID("_HizliAkis");
        float _gorus = Ayarlar.KameraGorus, _gorusHiz, _bitisYas, _tozAra, _akis, _akisParlak;

        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = Application.isMobilePlatform ? 0 : 1;
            Application.targetFrameRate = 60;
            string klasor = Ayar.Ortam("SHOT_DIR"), mod = Ayar.Ortam("SHOT_MOD"), tek = Ayar.Ortam("SHOT_TEK") ?? "";
            if (!string.IsNullOrEmpty(klasor) && (mod == "olc" || mod == "denge")) { if (mod == "olc") Deneme.Olc(klasor); else Deneme.Denge(klasor); Application.Quit(); return; }

            // Robotsuz: kamera görüntüsü ve derinlik kapalı, oda çizimdir
            arkaPlan.gameObject.SetActive(false);
            derinlik.gameObject.SetActive(false);
            uyum.gameObject.SetActive(false);
            kamera.backgroundColor = Ayarlar.Renk(0xC9CDD3);

            int sekil = 0;
            foreach (char c in tek) if (char.IsDigit(c)) sekil = Mathf.Min(c - '0', Deneme.Sekiller.Length - 1);
            _pist = PistCikarici.Cikar(Deneme.CizTuru(Deneme.Sekiller[sekil].kose, false), out string hata);
            if (_pist == null) { Debug.LogError("[HizliOyun] pist yok: " + hata); return; }
            SanalOda.Kur(varliklar, PistOrtasi(out var yarim), yarim);
            PistAgi.Kur(_pist, varliklar);
            _parca = Parcaciklar.Kur(varliklar, kamera);

            if (!Enum.TryParse(Ayar.Ortam("SANAL"), true, out SanalRobot.Tip tip)) tip = SanalRobot.Tip.Orta;
            _kaynak = new SanalRobot(tip, 0.3f);      // gerçek konum süzülmüş gelir
            _kaynak.Yerlestir(_pist.Orta[0], _pist.YawS(0f));

            _govde = Govde.Kur(varliklar, kamera, "Cactus");
            _rakip = new[] { Araba.Kur(varliklar, 1, "Panda"), Araba.Kur(varliklar, 3, "Mushroom") };
            _hud = Hud.Kur(varliklar, kamera, _pist, _rakip.Length);
            YarisBaslat();
            if (!string.IsNullOrEmpty(klasor))
            {
                _deneme = new DenemeOyuncusu(tek.Contains("gaz") ? DenemeOyuncusu.Tip.Gaz : tek.Contains("orta") ? DenemeOyuncusu.Tip.Orta : DenemeOyuncusu.Tip.Iyi);
                StartCoroutine(Goruntule(klasor));
            }
        }

        Vector2 PistOrtasi(out Vector2 yarim)
        {
            Vector2 a = _pist.Orta[0], b = a;
            foreach (var p in _pist.Orta) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
            yarim = (b - a) * 0.5f;
            return (a + b) * 0.5f;
        }

        void YarisBaslat()
        {
            if (_sonuc != null) Destroy(_sonuc);
            if (_nesneler != null) Destroy(_nesneler.gameObject);
            _oyun = new YarisOyunu(_pist, _kaynak, new DonusTablosu());
            _oyun.Oldu += OlayGeldi;
            _nesneler = PistNesneleri.Kur(_oyun, varliklar);
            _bitisYas = 0f; _pozNo = -1;
            _hud.OyunGoster(true);
            _govde.Surucu.Oynat("Idle");
        }

        void Update()
        {
            if (_oyun == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _girdi = _deneme != null ? _deneme.Karar(_oyun, dt) : _hud.Oku();
            _oyun.Guncelle(dt, _girdi);
            if (_kaynak.PozNo != _pozNo)
            {
                _pozNo = _kaynak.PozNo;
                _goz.Poz(_kaynak.Konum, _kaynak.YawDerece);
            }
            Bak(dt);
            _govde.Guncelle(_oyun.Cubuk, Mathf.DeltaAngle(_goz.Yaw, _goz.RobotYaw), _oyun.OyuncuHizi, _oyun.NitroAcik, _oyun.Takla, dt);
            RakipleriCiz(dt);
            _nesneler.Guncelle(kamera.transform.position, dt);
            Izler(dt);
            _hud.Guncelle(_oyun, _girdi, dt);
            if (_oyun.Durum == YarisDurumu.Bitti && (_bitisYas += dt) > 1.6f && _sonuc == null) SonucGoster();
        }

        /// <summary>Kamerayı yalnız göz oynatır. Hiçbir olay kamerayı sallamaz.</summary>
        void Bak(float dt)
        {
            _goz.Guncelle(dt, _pist, _oyun.Oto.S, _oyun.Oto.Yan);
            kamera.transform.SetPositionAndRotation(new Vector3(_goz.Konum.x, CanliOnKamera.KameraYukseklik, _goz.Konum.y), Quaternion.Euler(CanliOnKamera.Egim, _goz.Yaw, 0f));
            _gorus = Mathf.SmoothDamp(_gorus, _oyun.NitroAcik ? Ayarlar.NitroGorus : Ayarlar.KameraGorus, ref _gorusHiz, Ayarlar.GorusSure, float.MaxValue, dt);
            kamera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(_gorus, kamera.aspect);
            if (_oyun.Durum == YarisDurumu.Yaris) _akisOlcer.Ekle(_goz.Konum, _goz.Yaw, Time.unscaledDeltaTime);

            // yolda oyuncuya doğru akan ışık: yol burada biriktirilir, hız değişince sıçramaz
            float hiz = _oyun.NitroAcik ? Ayarlar.AkisNitro : Ayarlar.AkisHiz * Mathf.Clamp01(_oyun.OyuncuHizi / Ayarlar.HizNormal);
            _akis = Mathf.Repeat(_akis + hiz * dt, Mathf.PI * 2f / 4.2f * 100f);
            _akisParlak = Mathf.MoveTowards(_akisParlak, _oyun.NitroAcik ? Ayarlar.AkisNitroParlak : Ayarlar.AkisParlak, dt * 0.4f);
            Shader.SetGlobalVector(AkisAdi, new Vector4(_akis, _akisParlak));
        }

        void RakipleriCiz(float dt)
        {
            for (int i = 0; i < _rakip.Length; i++)
            {
                var r = _oyun.Rakipler[i];
                float s = r.S, d = r.D;
                _rakip[i].Guncelle(_pist.Yer(s, d), _pist.YawS(s), 0f, r.Hiz, false, 0f, dt);
                var t = _rakip[i].transform;
                float boy = PistNesneleri.Uzak(t.position, kamera.transform.position);
                t.localScale = Vector3.one * Mathf.Max(0.001f, boy);
                // kameranın dibindeki rakip noktalanıp kaybolur, ekranı kapatmaz
                float yakin = Mathf.InverseLerp(Ayarlar.RakipSolmaYakin, Ayarlar.RakipSolmaUzak, s - _oyun.Oto.S);
                _rakip[i].Saydam(1f - yakin);
                _hud.Etiket(i, r.Ad, t.position + Vector3.up * Ayarlar.EtiketYukseklik, boy > 0.5f && yakin > 0.6f && _oyun.Durum == YarisDurumu.Yaris);
                _rakip[i].Surucu.Oynat(s > _oyun.Oyuncu.S ? "Dance" : "Idle");
            }
        }

        // ---- 4. aşamada Efekt.Ver'e taşınacak: şimdilik yalnız görüntü ----
        void Izler(float dt)
        {
            _tozAra -= dt;
            if (_tozAra > 0f || _oyun.OyuncuHizi < 0.08f) return;
            _tozAra = _oyun.AltinHizi >= 1f ? 0.022f : 0.045f;
            var t = kamera.transform;
            foreach (int yan in new[] { -1, 1 })
            {
                var teker = t.position + t.forward * 0.26f + t.right * (yan * 0.10f);
                teker.y = 0.015f;
                if (_oyun.NitroAcik) _parca.Sac(Parcaciklar.Daire, 2, teker, t.right * (yan * 0.25f) + Vector3.up * 0.12f, 0.08f, yan > 0 ? Ayarlar.Nitro : Color.white, 0.02f, 0.3f, 0f);
                else _parca.Sac(Parcaciklar.Daire, 1, teker, t.right * (yan * 0.08f) + Vector3.up * 0.04f, 0.04f, Ayarlar.Yildiz, 0.011f, 0.35f, 0f);
                if (_oyun.Kivilcim > 0.05f) _parca.Sac(Parcaciklar.YildizBicim, 1, teker, Vector3.up * 0.35f - t.forward * 0.2f, 0.25f, _oyun.Kivilcim >= 1f ? Ayarlar.Kivilcim : Ayarlar.Nitro, 0.02f, 0.35f, 1.6f);
            }
        }

        void OlayGeldi(Olay o, float deger)
        {
            var yer = kamera.transform.position + kamera.transform.forward * 0.42f + Vector3.down * 0.1f;
            switch (o)
            {
                case Olay.Tik: _hud.Mesaj(((int)deger).ToString(), 0.95f, Color.white, 1.5f); break;
                case Olay.Basla: _hud.Mesaj("BAŞLA!", 0.9f, Ayarlar.Altin); break;
                case Olay.Roket: _hud.Mesaj("ROKET KALKIŞ!", 1f, Ayarlar.Nitro, 0.7f); break;
                case Olay.Altin: _parca.Sac(Parcaciklar.YildizBicim, 4, _nesneler.AltinYeri((int)deger), Vector3.up * 0.35f, 0.3f, Ayarlar.Altin, 0.028f, 0.45f, 1.2f); break;
                case Olay.KivilcimNitro: _hud.Mesaj("KIVILCIM!", 0.7f, Ayarlar.Kivilcim, 0.55f); break;
                case Olay.Engel:
                    _parca.Sac(Parcaciklar.Daire, 10, yer + Vector3.up * 0.04f, Vector3.up * 0.1f, 0.35f, Color.white, 0.05f, 0.5f, 0f);
                    _parca.Sac(Parcaciklar.Daire, Ayarlar.EngelAltin, yer + Vector3.up * 0.08f, Vector3.up, 0.5f, Ayarlar.Altin, 0.045f, 0.9f, 3f);
                    _govde.Surucu.Oynat("HitRecieve"); _govde.Sars(0.5f);
                    break;
                case Olay.Carpisma: _govde.Sars(0.2f); _parca.Sac(Parcaciklar.YildizBicim, 8, yer + Vector3.up * 0.05f, Vector3.up * 0.4f, 0.5f, Color.white, 0.025f, 0.4f, 1.5f); break;
                case Olay.Gecti: _hud.Mesaj(_oyun.Rakipler[(int)deger].Ad.ToUpper(Hud.Tr) + " GEÇİLDİ", 0.9f, Color.white, 0.55f); break;
                case Olay.Tur: _hud.Mesaj("TUR " + (int)deger, 1f, Color.white); break;
                case Olay.SonTur: _hud.Mesaj("SON TUR", 1.2f, Ayarlar.Altin); break;
                case Olay.Bitis:
                    _hud.Mesaj(deger < 1.5f ? "KAZANDIN!" : "BİTTİ!", 1.5f, Ayarlar.Altin);
                    _parca.KonfetiSac(yer + kamera.transform.forward * 0.1f + Vector3.up * 0.15f, 60);
                    _govde.Surucu.Oynat(deger < 1.5f ? "Dance" : "No");
                    break;
            }
        }

        // ---- 3. aşamada Ekranlar'a taşınacak: şimdilik sıra, süreler ve TEKRAR ----
        void SonucGoster()
        {
            _hud.OyunGoster(false);
            var k = Parca.Ekran("Sonuc", 2, out var tuval);
            _sonuc = tuval.gameObject;
            var orta = Parca.Orta;
            var kutu = Parca.Resim(k, Parca.Hap, new Color(0.04f, 0.06f, 0.11f, 0.95f), orta, Vector2.zero, new Vector2(760, 520));
            kutu.pixelsPerUnitMultiplier = 1.1f;
            Parca.Yazi(kutu.transform, varliklar.buyukYazi, 84, _oyun.Sira + ". OLDUN", TextAnchor.MiddleCenter, orta, new Vector2(0, 185), new Vector2(700, 100), 5).color = _oyun.Sira == 1 ? Ayarlar.Altin : Color.white;
            var l = new List<(string ad, float sn, bool ben)> { ("Sen", _oyun.Oyuncu.BitisSuresi, true) };
            foreach (var r in _oyun.Rakipler) l.Add((r.Ad, _oyun.TahminiBitis(r), false));
            l.Sort((a, b) => a.sn.CompareTo(b.sn));
            for (int i = 0; i < l.Count; i++)
            {
                var h = Parca.Resim(kutu.transform, Parca.Hap, l[i].ben ? Ayarlar.AnaDugme : new Color(1, 1, 1, 0.08f), orta, new Vector2(0, 92 - i * 66), new Vector2(620, 56));
                Parca.Yazi(h.transform, varliklar.kucukYazi, 28, $"{i + 1}.  {l[i].ad}", TextAnchor.MiddleLeft, orta, Vector2.zero, new Vector2(560, 56), 0);
                Parca.Yazi(h.transform, varliklar.kucukYazi, 28, Hud.Sure(l[i].sn), TextAnchor.MiddleRight, orta, Vector2.zero, new Vector2(560, 56), 0);
            }
            Parca.Yazi(kutu.transform, varliklar.kucukYazi, 26, $"{_oyun.ToplananAltin} altın topladın", TextAnchor.MiddleCenter, orta, new Vector2(0, -108), new Vector2(600, 40), 0);
            Parca.Dugme(kutu.transform, varliklar.buyukYazi, "TEKRAR", Ayarlar.AnaDugme, orta, new Vector2(0, -190), new Vector2(300, 92), YarisBaslat);
        }

        /// <summary>15 saniye, saniyede 60 kare jpg yazar ve kapanır. Akıcılık tools/hizli_oyun/video_akis.py ile ölçülür.</summary>
        IEnumerator Videola(string klasor)
        {
            string yer = Path.Combine(klasor, "kare"); Directory.CreateDirectory(yer);
            Time.captureFramerate = 60;
            for (int i = 0; i < 900; i++)
            {
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(yer, $"k{i:0000}.jpg"), t.EncodeToJPG(88));
                Destroy(t);
            }
            Application.Quit();
        }

        IEnumerator Goruntule(string klasor)
        {
            Directory.CreateDirectory(klasor);
            void Cek(string ad) => ScreenCapture.CaptureScreenshot(Path.Combine(klasor, ad + ".png"));
            bool video = Ayar.Ortam("SHOT_TEK").Contains("video");
            bool nitro = false, engel = false, gecti = false, kivilcim = false;
            _oyun.Oldu += (o, _) => { nitro |= o == Olay.Nitro; engel |= o == Olay.Engel; gecti |= o == Olay.Gecti; kivilcim |= o == Olay.KivilcimDoldu; };
            IEnumerator Bekle(Func<bool> f, float ek, string ad) { while (!f()) yield return null; yield return new WaitForSeconds(ek); Cek(ad); }
            StartCoroutine(Bekle(() => nitro, 0.35f, "e1_nitro"));
            StartCoroutine(Bekle(() => engel, 0.3f, "e2_engel"));
            StartCoroutine(Bekle(() => gecti, 0.2f, "e3_gecti"));
            StartCoroutine(Bekle(() => kivilcim, 0.05f, "e4_kivilcim"));
            yield return new WaitForSeconds(1.2f);
            Cek("y00");
            if (Ayar.Ortam("SHOT_TEK").Contains("govde"))      // gövdenin yerini seçmek için altı ölçü yan yana
            {
                int n = 0;
                foreach (float o in new[] { 0.045f, 0.052f, 0.06f })
                    foreach (var p in new[] { new Vector3(0f, -0.105f, 0.24f), new Vector3(0f, -0.12f, 0.24f) })
                    {
                        _govde.Yerlestir(o, p);
                        yield return new WaitForSeconds(0.3f);
                        Cek($"g{n++}");
                        yield return null;
                    }
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }
            foreach (int t in video ? new[] { 1, 3, 8 } : new[] { 1, 3, 8, 14, 20, 30, 45, 60 })
            {
                while (_oyun.Saat < t) yield return null;
                Cek($"y{t:00}");
            }
            if (video) yield return Videola(klasor);
            float enKotu = 0f, bas = Time.unscaledTime; int kare = 0;
            while (_oyun.Durum != YarisDurumu.Bitti) { enKotu = Mathf.Max(enKotu, Time.unscaledDeltaTime); kare++; yield return null; }
            Debug.Log($"[HizliOyun] sure {_oyun.Saat:0.0}, tur {_oyun.TurSayisi}, sira {_oyun.Sira}, altin {_oyun.ToplananAltin}, carpma {_oyun.CarpmaSayisi}, kare {kare / (Time.unscaledTime - bas):0}, en kotu kare {enKotu * 1000f:0} ms");
            Debug.Log("[HizliOyun] " + _akisOlcer.Yaz());
            yield return new WaitForSeconds(0.5f);
            Cek("z1_bitis");
            yield return new WaitForSeconds(2.5f);
            Cek("z2_sonuc");
            yield return new WaitForSeconds(2f);
            Debug.Log($"[HizliOyun] bitisten sonra robot cizgiden {(_oyun.Oto.S - _oyun.Toplam) * 100f:0} cm uzakta durdu");
            YarisBaslat();
            yield return new WaitForSeconds(5f);
            Cek("z3_tekrar");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }
    }
}
