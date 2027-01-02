using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using ARaki.AR;
using ARaki.Robot;
using ARaki.Stillhouse;
using ARaki.Video;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Gerçek robot. Konum yalnız ArUco'dan gelir, motor komutundan asla tahmin edilmez.
    /// Teker ancak GAZ basılı, konum taze, bağlantı sağlam ve deneme kilidi kapalıyken döner: bu denetim burada da vardır, oyun kuralına güvenilmez.
    /// </summary>
    public sealed class RobotSurus : ISurusKaynagi
    {
        static readonly bool Kilitli = Ayar.Ortam("OTOTUR") == "1";
        readonly RealRobotLink _link;
        readonly RobotVideo _video;
        readonly DerinlikGorunurlukSistemi _derinlik;
        readonly MidasDerinlik _midas;
        readonly CanliOnKamera _canli;
        readonly ArucoKonumlayici _aruco;
        readonly Goz _goz;
        readonly Transform _yakalama;
        readonly Renderer _kure;
        readonly Material _eskiKure;
        readonly MercekDikis _dikis;
        readonly (float t, Vector2 yer, float yaw)[] _son = new (float, Vector2, float)[4];
        readonly List<IsaretYeri> _isaret = new List<IsaretYeri>();
        int _n;
        Vector2 _kareYer, _hiz; float _kareYaw, _donus, _burunAra, _burunKapali, _sonBakisYaw;
        bool _tekerGeldi; float _sonPoz = -99f, _sonKare = -99f;

        /// <summary>Uygulama her karede doğrudan girdiden yazar.</summary>
        public bool GazBasili;
        /// <summary>Safari her karede yazar: robot dururken derinlik modeli bakılmayan yönleri de sırayla görür, yaratık arkadaki duvarın içine konmaz.</summary>
        public bool CevreTara;
        public int CevreKare { get; private set; }
        /// <summary>Ekrandaki 360 karenin çekildiği yer ve yön, ekrana kaçıncı kare kondu. Odanın ışığı ve dikiz aynası kullanır.</summary>
        public Vector2 KareYer => _kareYer; public float KareYaw => _kareYaw; public int KareSay { get; private set; }
        /// <summary>360 görüntüyü ekrana çeken kamera: telefon yatınca yalnız son çizimde birlikte yatar.</summary>
        public Transform Yakalama => _yakalama;
        Camera _tara; int _taraYon; float _taraAra;
        /// <summary>Son istenen teker (denemede duruş koşulları bununla sınanır).</summary>
        public Vector2 SonTeker { get; private set; }

        public RobotSurus(Varliklar varliklar, RealRobotLink link, RobotVideo video, Renderer kure, Camera kamera, Renderer arkaPlan, KameraUyumu uyum, MidasDerinlik midas, DerinlikGorunurlukSistemi derinlik, Goz goz)
        {
            _link = link; _video = video; _derinlik = derinlik; _midas = midas; _goz = goz;
            _aruco = new ArucoKonumlayici("hizli_oda.json", kaliciKayit: false);
            _aruco.EgimKalibreEdildi += Egim;
            // İki merceğin birleşme yeri: kürenin malzemesi düzelten gölgelendiriciye geçer, takılış açılarını RobotCameraMount yazmaya devam eder
            _kure = kure; _eskiKure = kure.sharedMaterial;
            kure.sharedMaterial = new Material(varliklar.ciftMercek) { name = "CiftMercek" };
            if (_eskiKure.HasProperty("_MainTex")) kure.sharedMaterial.SetTexture("_MainTex", _eskiKure.GetTexture("_MainTex"));
            foreach (var m in UnityEngine.Object.FindObjectsByType<RobotCameraMount>(FindObjectsInactive.Include, FindObjectsSortMode.None)) m.Apply();
            _dikis = new MercekDikis(kure.sharedMaterial.GetMatrix("_Lens2Rotation"));
            _video.ArkaKareIsleyici = KareIsle;
            _video.KareSunuldu += KareGeldi;
            _canli = new GameObject("CanliOnKamera").AddComponent<CanliOnKamera>();
            _canli.Kur(video, kure, kamera, arkaPlan, uyum, midas);
            _canli.IsaretleriYaz = l => _aruco.GorunenYuzleriYaz(l, 0.30f);
            kure.GetComponent<MeshFilter>().sharedMesh = Yansitma.Ag();
            kure.transform.localRotation = Quaternion.identity; kure.transform.localScale = Vector3.one;
            _yakalama = _canli.transform.Find("OnKameraYakalama");
            if (_midas != null) _midas.DerinlikHazir += Derinlik;
            _link.PwmLimit = 1f;
            _link.State.ReverseBeep = _link.State.EngineSound = _link.State.AutoEffects = false;
        }

        public void Kapat()
        {
            Durdur();
            _video.ArkaKareIsleyici = null; _video.KareSunuldu -= KareGeldi;
            _dikis.Sil();
            if (_tara != null) UnityEngine.Object.Destroy(_tara.targetTexture);
            if (_kure != null) { var m = _kure.sharedMaterial; _kure.sharedMaterial = _eskiKure; UnityEngine.Object.Destroy(m); }
            if (_midas != null) _midas.DerinlikHazir -= Derinlik;
            var kure = _canli.GetComponentInChildren<MeshFilter>(true);
            if (kure != null) kure.transform.SetParent(_link.transform, false);      // küre sahnenin nesnesi, canlı kamerayla silinmesin
            UnityEngine.Object.Destroy(_canli.gameObject);
        }

        void Derinlik(float[] z, int w, int h) => _derinlik.DerinlikKaresiIsle(z, w, h, _midas.SonPoz, _midas.SonEnBoy, _midas.SonSinir);
        static void Egim(float yan, float ileri) { foreach (var m in UnityEngine.Object.FindObjectsByType<RobotCameraMount>(FindObjectsInactive.Include, FindObjectsSortMode.None)) m.DinamikEgimAyarla(yan, ileri); }

        bool Bagli => _link.IsConnected && !_link.IsWeak;
        public bool Hazir => Bagli && _canli.KareVar;
        // Bir kez kilitlenince işaret görünmese de kamera odometrisiyle sürer (motor komutu kullanılmaz). Uzun körlükte oyun pisti gizleyip uyarır.
        public bool KonumVar => _aruco.KonumKilitli;
        public float KonumYasi => _aruco.SonGozlemYasi;
        public Vector2 Konum => _aruco.Konum;
        public float YawDerece => _aruco.YawDerece;
        public float Hiz => _hiz.magnitude;
        public int PozNo { get; private set; }
        public bool OnKapali
        {
            get
            {
                bool yanaBakiyor = Mathf.Abs(Mathf.DeltaAngle(_sonBakisYaw, YawDerece)) > 22f;
                return yanaBakiyor ? _burunKapali > 0.3f : (_derinlik.CarpismaFreniAktif || _burunKapali > 0.3f);
            }
        }
        public int Sinyal => _link.Status != null ? _link.Status.sinyal : 0;
        public string Durum => !_link.IsConnected ? (string.IsNullOrEmpty(_link.SearchText) ? "Robot aranıyor" : char.ToUpper(_link.SearchText[0], Hud.Tr) + _link.SearchText.Substring(1))
            : _link.IsWeak ? "Robot sinyali zayıf" : !_canli.KareVar ? "Robot bağlı, kamera açılıyor" : !_aruco.KonumKilitli ? "Robot bağlı, " + IsaretAdi + " bakmalı" : $"Robot hazır, {_aruco.HaritaSayisi} işaret biliniyor";

        public List<IsaretYeri> Isaretler
        {
            get
            {
                _isaret.Clear();
                foreach (var i in _aruco.Isaretler)
                    if (i.id != 0 || Kok == 0 || i.x != 0f || i.z != 0f)       // Stillhouse'un sabit 0 kaydı, başlangıç başka işaretse sahte
                        _isaret.Add(new IsaretYeri
                        {
                            id = i.id,
                            x = i.x,
                            y = i.y > 0.02f ? i.y : 0.18f,
                            z = i.z,
                            aci = i.aci,
                            taze = _aruco.IsaretYasi(i.id) < 1.5f
                        });
                return _isaret;
            }
        }

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)] static extern void araki_kok_iste(int istek);
        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)] static extern int araki_kok_oku();
        int _kokIstek = -1;

        /// <summary>Konumun başladığı işaret (-1: henüz yok). Pistle birlikte kaydedilir.</summary>
        public int Kok { get { try { return araki_kok_oku(); } catch (Exception) { return 0; } } }

        /// <summary>-1: ilk görülen düz işaret başlangıç olur (yeni pist). 0-7: kayıtlı pistin başlangıç işareti.</summary>
        public void KokIste(int istek) { _kokIstek = istek; try { araki_kok_iste(istek); } catch (Exception) { } }

        string IsaretAdi => _kokIstek < 0 ? "bir işarete" : _kokIstek + " numaralı işarete";
        public string IsaretIpucu => _aruco.KonumKilitli ? "İşaret aranıyor, gazla çevir" : "Gaza bas, çubukla " + IsaretAdi + " çevir";

        public void KesifBasla() { KokIste(-1); _aruco.TurHaritasiniSifirla(); _derinlik.HaritayiSifirla(); _n = 0; }

        /// <summary>Çözücü iş parçacığı: aynı kareden hem konum hem merceklerin birleşme kayması ölçülür.</summary>
        object KareIsle(byte[] y, int en, int boy, int stride) => new KareSonuc { konum = _aruco.ArkaKareIsle(y, en, boy, stride), dikis = _dikis.Olc(y, en, boy, stride) };
        sealed class KareSonuc { public object konum; public float[] dikis; }

        /// <summary>Yeni video karesi ekrana konacak: o karenin çekildiği yer saklanır.</summary>
        void KareGeldi(object gelen)
        {
            var kare = (KareSonuc)gelen; var sonuc = kare.konum;
            _dikis.Uygula(kare.dikis);
            _sonKare = Time.unscaledTime; KareSay++;
            if (sonuc == null) return;
            float t = Time.unscaledTime;
            if (_aruco.SonucUygula(sonuc))
            {
                Vector2 yer = _aruco.Konum; float yaw = _aruco.YawDerece;
                if (_n > 0) yaw = _son[0].yaw + Mathf.DeltaAngle(_son[0].yaw, yaw);
                for (int i = 3; i > 0; i--) _son[i] = _son[i - 1];
                _son[0] = (t, yer, yaw); _n = Mathf.Min(4, _n + 1);
                var e = _son[_n - 1]; float d = Mathf.Max(0.05f, t - e.t);
                _hiz = _n > 1 ? Vector2.ClampMagnitude((yer - e.yer) / d, 0.6f) : Vector2.zero;
                _donus = _n > 1 ? Mathf.Clamp((yaw - e.yaw) / d, -120f, 120f) : 0f;
                _kareYer = yer; _kareYaw = yaw; _sonPoz = t;
                PozNo++;
            }
            else if (_n > 0)      // konumu okunamayan kare: ölçülen son hızla en çok 0,10 sn ilerletilir
            {
                float u = Mathf.Min(0.10f, t - _son[0].t);
                _kareYer = _son[0].yer + _hiz * u; _kareYaw = _son[0].yaw + _donus * u;
            }
        }

        /// <summary>Göz ilerledikten sonra: son kare gözün bulunduğu yerden ve 360° bakış açısıyla çizilir. Pist ve görüntü birlikte kayar.</summary>
        public void GoruntuyuKaydir(float toplamBakisYaw, float toplamEgimDerece)
        {
            _sonBakisYaw = toplamBakisYaw;
            Vector2 f = _goz.Konum - _kareYer; float a = _kareYaw * Mathf.Deg2Rad;
            var yerel = new Vector3(f.x * Mathf.Cos(a) - f.y * Mathf.Sin(a), 0f, f.x * Mathf.Sin(a) + f.y * Mathf.Cos(a));
            _canli.BakisYaw = Mathf.DeltaAngle(_kareYaw, toplamBakisYaw);
            _canli.BakisPitch = toplamEgimDerece - ARaki.Stillhouse.CanliOnKamera.Egim;
            _canli.KonumAyarla(_goz.Konum, _kareYaw);
            _yakalama.localPosition = Vector3.ClampMagnitude(yerel, 0.25f);
        }

        public void Guncelle(float dt)
        {
            if (!_tekerGeldi) Yolla(0f, 0f);       // bu karede kimse teker istemediyse dur
            _tekerGeldi = false;
            var m = _link.Status?.motor;
            _aruco.RobotDuruyor = m == null || (m.sol == 0 && m.sag == 0);
            if (_link.IsConnected) _aruco.Guncelle(_link.Status, dt);

            if (CevreTara) Tara(dt); CevreTara = false;

            // bakış burundan ayrıldıysa burnun önü ayrıca yoklanır
            if ((_burunAra -= dt) > 0f) return;
            _burunAra = 0.1f;
            int kapali = 0;
            if (Mathf.Abs(Mathf.DeltaAngle(_sonBakisYaw, YawDerece)) > 15f)
            {
                float a = YawDerece * Mathf.Deg2Rad;
                foreach (float u in new[] { 0.35f, 0.45f, 0.55f })
                    if (!_derinlik.CanliDerinlikAcikMi(new Vector3(Konum.x + Mathf.Sin(a) * u, 0f, Konum.y + Mathf.Cos(a) * u), 0.14f)) kapali++;
            }
            _burunKapali = kapali >= 2 ? _burunKapali + 0.1f : 0f;
        }

        /// <summary>Bakılan yönün dışındaki yönlerden biri küçük bir kamerayla çizilip derinlik modeline verilir (ilk tur hızlı, sonra seyrek).</summary>
        void Tara(float dt)
        {
            if ((_taraAra -= dt) > 0f || _midas == null || _midas.Mesgul || !KonumVar || !_canli.KareVar) return;
            var ana = _yakalama.GetComponent<Camera>(); if (ana == null || ana.targetTexture == null) return;
            if (_tara == null)
            {
                var go = new GameObject("CevreTara"); go.transform.SetParent(_canli.transform, false);
                _tara = go.AddComponent<Camera>(); _tara.CopyFrom(ana); _tara.enabled = false;
                _tara.targetTexture = new RenderTexture(ana.targetTexture.width / 2, ana.targetTexture.height / 2, 16, RenderTextureFormat.ARGB32) { name = "CevreTara" };
                _tara.aspect = ana.aspect; _tara.fieldOfView = ana.fieldOfView;
            }
            float bakis = Mathf.DeltaAngle(_kareYaw, _sonBakisYaw), yon = 0f;
            for (int i = 0; i < 6; i++) { yon = 60f * _taraYon; _taraYon = (_taraYon + 1) % 6; if (Mathf.Abs(Mathf.DeltaAngle(yon, bakis)) > 35f) break; }
            float egim = BakisKontrol.EgimIcin(yon, _tara.fieldOfView);
            _tara.transform.localPosition = _yakalama.localPosition; _tara.transform.localRotation = Quaternion.Euler(egim, yon, 0f);
            _tara.Render();
            if (!_midas.Isle(_tara.targetTexture, new Pose(new Vector3(_goz.Konum.x, ARaki.Stillhouse.CanliOnKamera.KameraYukseklik, _goz.Konum.y), Quaternion.Euler(egim, _kareYaw + yon, 0f)))) return;
            CevreKare++;
            bool telefon = Application.isMobilePlatform;      // telefonda toplam model işi yarıştakini (saniyede ~5) geçmez, yalnız ilk 3-4 saniye hızlıdır
            _taraAra = CevreKare < 18 ? (telefon ? 0.16f : 0.08f) : (telefon ? 0.5f : 0.4f);
        }

        public void Teker(float solMs, float sagMs)
        {
            _tekerGeldi = true;
            if (Kilitli || !GazBasili || !Hazir || !KonumVar) { solMs = sagMs = 0f; }
            KorSurus.Uygula(Time.unscaledTime - _sonKare, ref solMs, ref sagMs);
            KorSurus.Uygula(_video.BirikmeMs * 0.001f, ref solMs, ref sagMs);      // görüntü geç geliyor: robot döndüğünü geç görüp fazla dönüyordu (26 Ara, 0,5 sn gecikmede 14 cm taştı), görüntü yetişene kadar yavaşlar
            KorSurus.Uygula(Time.unscaledTime - _sonPoz - 0.2f, ref solMs, ref sagMs);      // görüntü var, işaret okunamıyor: yavaşlayıp netleşmesini bekler
            Yolla(solMs, sagMs);
        }

        public void ElleTeker(float solMs, float sagMs)
        {
            _tekerGeldi = true;
            if (Kilitli || !GazBasili || !Hazir) { solMs = sagMs = 0f; }
            KorSurus.Uygula(Time.unscaledTime - _sonKare, ref solMs, ref sagMs);
            Yolla(solMs, sagMs);
        }

        public void Durdur() { _tekerGeldi = true; Yolla(0f, 0f); }

        void Yolla(float sol, float sag)
        {
            SonTeker = new Vector2(sol, sag);
            _link.SendDrive(sol == 0f && sag == 0f ? DriveCommand.Stop : new DriveCommand(DonusTablosu.Komut(sol), DonusTablosu.Komut(sag)));
        }

        public void Buzzer(string ad)
        {
            int n = FirmwareData.Load()[ad];
            _link.State.Effect = n; _link.State.EffectCount++;
        }

        public void Selektor() => _link.State.FlashCount++;
    }
}
