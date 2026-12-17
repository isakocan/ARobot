using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using ARaki.Net;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Gerçek 360° ArUco konumlayıcı ve otomatik oda kule haritası (motor komutundan konum tahmini YOK).
    /// Asıl yol yerel C++ eklentisidir (native/araki_konum): her karede işaret köşeleri + zemin odometrisi, tek süzgeç.
    /// Aşağıdaki GozlemleriIsle yolu yalnız simülasyon ve eklentisiz platform içindir.
    /// Jetson'un surus_koprusu.py'den UDP durum paketiyle gelen 18x18 cm DICT_4X4_50 ArUco gözlemlerini kullanır:
    ///   - ID 0 (Kapı) her zaman dünya başlangıcıdır: (0, 0), normal açısı 0 (+Z odaya bakar).
    ///   - ID 1..7 (Sinyal Kuleleri) Kapı veya bilinen bir kuleyle birlikte görülünce haritaya otomatik eklenir
    ///     ve stillhouse_oda.json'a kaydedilir.
    ///   - Kule iki yüzlü ayakla da kurulabilir (ortadan katlanmış mukavva, sırtı odaya bakar, yüzler arası 105°): sol yüz 10+k,
    ///     sağ yüz 30+k numaralı işarettir (k = 1..6). Yandan bakınca da yüzlerden biri okunur (tools/isaret_uret/okunurluk.py). Oyun ikisini tek kule görür.
    ///   - Birden fazla işaret görününce mesafe ağırlıklı poz birleşimi yapılır.
    ///   - ArUco görünmediğinde konum uydurulmaz, son geçerli ArUco pozunda kilitli kalır.
    /// </summary>
    public sealed class ArucoKonumlayici
    {
        [Serializable]
        public sealed class IsaretKaydi
        {
            public int id;
            public float x, y, z, aci;   // metre, radyan (y: zeminden yükseklik, aci: işaretten odaya bakan normal açısı)
            public int gozlem;
        }

        [Serializable]
        sealed class OdaHaritasi
        {
            public List<IsaretKaydi> isaretler = new List<IsaretKaydi>();
        }

        const string DosyaAdi = "stillhouse_oda.json";
        const int EnBuyukKuleId = 7;   // Yalnız bastırılan geçerli ID 0 (Kapı) ve ID 1..7 (Kuleler)

        readonly string _dosyaAdi;
        readonly bool _kaliciKayit;
        readonly Dictionary<int, IsaretKaydi> _harita = new Dictionary<int, IsaretKaydi>();
        readonly Dictionary<int, int> _adaySayac = new Dictionary<int, int>();
        readonly HashSet<int> _kilitAnimasyonuGosterildi = new HashSet<int>();
        Vector2 _hedefKonum;
        float _hedefYawRad;
        Vector2 _konum;
        float _yawRad;
        Vector2 _oncekiKonum;
        float _oncekiZaman = -1f;
        int _sonArucoKare = -1;
        bool _ilkKilit;
        bool _sonDurgun = true;

        [StructLayout(LayoutKind.Sequential)]
        internal struct ArakiPozSonuc
        {
            public float x, z, yaw_deg;
            public int inited, kapi_gorunuyor, goren_bilinen, goren_toplam, gap_frames, harita_sayisi;
            public float min_mesafe, islem_ms;
            public int gorunen_maske;
            public float poz_guven, egim_yan_deg, egim_ileri_deg;
            public int egim_kalibre;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct ArakiIsaret
        {
            public int id;
            public float x, y, z, aci;
            public int gozlem;
        }

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)]
        static extern void araki_sifirla();

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)]
        static extern int araki_harita_oku([Out] ArakiIsaret[] outList, int maxN);

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)]
        static extern int araki_adim(byte[] yData, int w, int h, int stride, int stationary, out ArakiPozSonuc sonuc);

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)]
        static extern void araki_egim_baslat(float yanDeg, float ileriDeg);

        [DllImport("araki_konum", CallingConvention = CallingConvention.Cdecl)]
        static extern float araki_egim_oku(out float yanDeg, out float ileriDeg);

        // Kameranın oturmuş eğimi turlar arasında aynı kalıyor (altı turda 0,3 derece içinde). Son turlarda öğrenilen
        // değer saklanır ve sonraki tur onunla başlar: kuleler ilk saniyelerde havada durmaz.
        const string EgimYanAnahtar = "kamera_egim_yan", EgimIleriAnahtar = "kamera_egim_ileri";
        const float EgimSapmaSiniri = 1.2f;
        const int EgimOturmaKaresi = 900;        // işaret görülen ~60 saniye
        int _egimKare;
        float _ogrenilenYan, _ogrenilenIleri;

        public static Vector2 KayitliEgim()
        {
            float yan0 = ARaki.Video.RobotCameraMount.VarsayilanYan, ileri0 = ARaki.Video.RobotCameraMount.VarsayilanIleri;
            return new Vector2(
                Mathf.Clamp(PlayerPrefs.GetFloat(EgimYanAnahtar, yan0), yan0 - EgimSapmaSiniri, yan0 + EgimSapmaSiniri),
                Mathf.Clamp(PlayerPrefs.GetFloat(EgimIleriAnahtar, ileri0), ileri0 - EgimSapmaSiniri, ileri0 + EgimSapmaSiniri));
        }

        /// <summary>Biten turda öğrenilen eğimi eskisiyle ortalayıp saklar (tek bozuk tur değeri savurmaz).</summary>
        public void EgimiSakla()
        {
            if (_egimKare < EgimOturmaKaresi) return;
            _egimKare = 0;
            var e = Vector2.Lerp(KayitliEgim(), new Vector2(_ogrenilenYan, _ogrenilenIleri), 0.5f);
            PlayerPrefs.SetFloat(EgimYanAnahtar, e.x);
            PlayerPrefs.SetFloat(EgimIleriAnahtar, e.y);
            PlayerPrefs.Save();
        }

        static bool _yerelDllBozuk;
        readonly float[] _sonIsaretZamani = { -999f, -999f, -999f, -999f, -999f, -999f, -999f, -999f };
        // Yerel motordaki bütün işaretler: 0-7 düz levha, 8-13 ayağın sol yüzü, 14-19 sağ yüzü (sıra motorla aynı)
        const int EnCokYuz = 20;
        readonly float[] _yuzZamani = new float[EnCokYuz];
        readonly Vector3[] _yuzYeri = new Vector3[EnCokYuz];
        readonly ArakiIsaret[] _kuleler = new ArakiIsaret[EnBuyukKuleId + 1];
        static int YuzSirasi(int id) => id >= 0 && id <= 7 ? id : id >= 11 && id <= 16 ? id - 3 : id >= 31 && id <= 36 ? id - 17 : -1;
        float _sonKapiZaman = -999f;

        /// <summary>15 fps yerel C++ OpenCV aynı-kare konum hattı aktif mi?</summary>
        public bool YerelAktif { get; private set; }
        /// <summary>Son 1,8 sn içinde Kapı (ID 0) ArUco işareti net olarak görüldü mü?</summary>
        public bool KapiGorunuyor => (Time.unscaledTime - _sonKapiZaman) <= 1.8f;
        /// <summary>Bu ID'li ArUco işareti şu an kameradan görünüyor mu (0,55 sn titreme toleransı)?</summary>
        public bool IsaretGorunuyor(int id) => id >= 0 && id < _sonIsaretZamani.Length && (Time.unscaledTime - _sonIsaretZamani[id]) <= 0.55f;
        /// <summary>Bu ID'li işaret kaç saniyedir görülmedi (hiç görülmediyse çok büyük). Son işlenen kareye göre sayılır: görüntü donunca kule kaybolmaz.</summary>
        public float IsaretYasi(int id) => id >= 0 && id < _sonIsaretZamani.Length ? Mathf.Max(0f, (YerelAktif ? _sonKareZamani : Time.unscaledTime) - _sonIsaretZamani[id]) : 999f;
        /// <summary>Son karelerde görülen işaret yüzlerinin merkezleri (ayaklı kulede kulenin ortası değil, kâğıdın kendisi): derinlik ölçeği bunlara bakar.</summary>
        public void GorunenYuzleriYaz(List<Vector3> liste, float enCokYas)
        {
            float simdi = YerelAktif ? _sonKareZamani : Time.unscaledTime;
            if (!YerelAktif)
            {
                foreach (var m in _harita.Values)
                    if (IsaretYasi(m.id) < enCokYas) liste.Add(new Vector3(m.x, m.y > 0.03f ? m.y : 0.13f, m.z));
                return;
            }
            for (int i = 0; i < EnCokYuz; i++)
                if (_yuzZamani[i] > 0f && simdi - _yuzZamani[i] < enCokYas && _yuzYeri[i].sqrMagnitude + (i == 0 ? 1f : 0f) > 1e-6f)
                    liste.Add(new Vector3(_yuzYeri[i].x, _yuzYeri[i].y > 0.03f ? _yuzYeri[i].y : 0.13f, _yuzYeri[i].z));
        }

        const float YuzEgimi = 37.5f * Mathf.Deg2Rad;   // ayağın yüzleri kulenin baktığı yönden ne kadar dönük
        const float YuzKayma = 0.105f * 0.79335f;       // kat yerinden işaretin ortasına 10,5 cm (A4'ün yarı eni), duvar boyunca payı

        /// <summary>
        /// İki yüzlü ayağın yüzlerini tek kuleye toplar. Tek yüz görüldüyse kulenin yeri ayağın ölçüsünden çıkar,
        /// ikinci yüz de öğrenilince ikisinin ortası alınır: kule yüzden yüze geçerken yerinden oynamaz.
        /// </summary>
        internal static int KuleleriTopla(ArakiIsaret[] yuz, int n, ArakiIsaret[] kule)
        {
            int adet = 0;
            for (int k = 0; k < kule.Length; k++)
            {
                float x = 0f, y = 0f, z = 0f, s = 0f, c = 0f;
                int kac = 0, gozlem = 0;
                bool duz = false;
                for (int i = 0; i < n && !duz; i++)
                {
                    var f = yuz[i];
                    if (f.id == k) { kule[adet++] = f; duz = true; continue; }
                    int yan = k == 0 ? 0 : f.id == 10 + k ? 1 : f.id == 30 + k ? -1 : 0;   // 1 sol yüz, -1 sağ yüz (karşıdan bakana göre)
                    if (yan == 0) continue;
                    float yon = f.aci - yan * YuzEgimi;
                    x += f.x - yan * Mathf.Cos(yon) * YuzKayma;
                    z += f.z + yan * Mathf.Sin(yon) * YuzKayma;
                    y += f.y;
                    s += Mathf.Sin(yon);
                    c += Mathf.Cos(yon);
                    gozlem = Mathf.Max(gozlem, f.gozlem);
                    kac++;
                }
                if (!duz && kac > 0)
                    kule[adet++] = new ArakiIsaret { id = k, x = x / kac, y = y / kac, z = z / kac, aci = Mathf.Atan2(s, c), gozlem = gozlem };
            }
            return adet;
        }

        float _sonKareZamani;
        public float SonIslemMs { get; private set; }

        public Vector2 Konum => _konum;
        public float YawDerece => _yawRad * Mathf.Rad2Deg;
        public float Hiz { get; private set; }
        /// <summary>En az bir kez gerçek ArUco'dan konum kilitlendi mi?</summary>
        public bool KonumKilitli { get; private set; }
        /// <summary>Bu anki taze ArUco gözlemlerinde görülen bilinen işaret sayısı.</summary>
        public int GorenBilinen { get; private set; }
        /// <summary>Bu anki taze ArUco gözlemlerinde görülen toplam işaret sayısı.</summary>
        public int GorenToplam { get; private set; }
        public int HaritaSayisi => _harita.Count;
        public float SonGozlemYasi => KonumKilitli ? Time.unscaledTime - _sonKilitZaman : 999f;
        float _yerelPozGuven = 1f;
        bool _egimKalibreBildirildi;
        float _sonEgimYan, _sonEgimIleri;
        /// <summary>Kapı (ID 0) işaretinden dinamik kamera eğimi ölçüldüğünde bir kez tetiklenir (yanDeg, ileriDeg).</summary>
        public event Action<float, float> EgimKalibreEdildi;
        /// <summary>Mevcut konumun kararlılık güveni (0..1): taze ArUco varken 1, kör bölgede silikleşir.</summary>
        public float PozGuveni01
        {
            get
            {
                if (!KonumKilitli) return 0f;
                if (YerelAktif) return Mathf.Clamp01(_yerelPozGuven);
                float yas = SonGozlemYasi;
                if (yas <= 1.8f) return 1f;
                if (yas >= 6.0f) return 0.25f;
                return Mathf.Lerp(1f, 0.25f, (yas - 1.8f) / 4.2f);
            }
        }
        public string SonGorulenOzet { get; private set; } = "";
        float _sonKilitZaman = -999f;

        /// <summary>Haritaya yeni bir kule (ID 1..7) eklendiğinde veya konumu inceldiğinde tetiklenir.</summary>
        public event Action<IsaretKaydi> HaritaDegisti;
        /// <summary>Bir Kapı/Kule oturumda ilk kez ArUco ile kilitlendiğinde (sinyal ışını animasyonu için) tetiklenir.</summary>
        public event Action<int> IsaretKilitlendi;

        string Yol => Path.Combine(Application.persistentDataPath, _dosyaAdi);

        public ArucoKonumlayici(string dosyaAdi = DosyaAdi, bool kaliciKayit = true)
        {
            _dosyaAdi = string.IsNullOrEmpty(dosyaAdi) ? DosyaAdi : dosyaAdi;
            _kaliciKayit = kaliciKayit;
            Yukle();
        }

        public IReadOnlyCollection<IsaretKaydi> Isaretler => _harita.Values;

        public void Yukle()
        {
            _harita.Clear();
            // ID 0 (Kapı) her zaman başlangıç referansıdır
            _harita[0] = new IsaretKaydi { id = 0, x = 0f, z = 0f, aci = 0f, gozlem = 100 };
            if (!_kaliciKayit) return;
            try
            {
                if (File.Exists(Yol))
                {
                    var veri = JsonUtility.FromJson<OdaHaritasi>(File.ReadAllText(Yol));
                    if (veri?.isaretler != null)
                        foreach (var k in veri.isaretler)
                            if (k != null && k.id > 0 && k.id <= EnBuyukKuleId) _harita[k.id] = k;
                }
            }
            catch (Exception e) { Debug.LogWarning("[ArucoKonum] harita okunamadı: " + e.Message); }
        }

        public void Kaydet()
        {
            if (!_kaliciKayit) return;
            try
            {
                var veri = new OdaHaritasi();
                foreach (var k in _harita.Values) veri.isaretler.Add(k);
                File.WriteAllText(Yol, JsonUtility.ToJson(veri, true));
            }
            catch (Exception e) { Debug.LogWarning("[ArucoKonum] harita yazılamadı: " + e.Message); }
        }

        /// <summary>Her tur başında anlık SLAM haritasını temizler (yalnız Kapı ID 0 kalır, kuleler gezerken öğrenilir).</summary>
        public void TurHaritasiniSifirla()
        {
            _nesil++;
            _harita.Clear();
            _harita[0] = new IsaretKaydi { id = 0, x = 0f, y = 0.48f, z = 0f, aci = 0f, gozlem = 100 };
            _kilitAnimasyonuGosterildi.Clear();
            _sonArucoKare = -1;
            KonumKilitli = false;
            _ilkKilit = false;
            _yerelPozGuven = 0f;
            _egimKalibreBildirildi = false;
            GorenBilinen = GorenToplam = 0;
            SonGorulenOzet = "";
            Array.Clear(_yuzZamani, 0, EnCokYuz);
            Array.Clear(_yuzYeri, 0, EnCokYuz);
            if (!_yerelDllBozuk)
            {
                EgimiSakla();
                _egimKare = 0;
                var egim = KayitliEgim();
                try { araki_egim_baslat(egim.x, egim.y); araki_sifirla(); _nesil++; }
                catch (Exception) { _yerelDllBozuk = true; }
            }
        }

        /// <summary>Bir karenin konum sonucu: arka planda hesaplanır, o kare ekrana konduğunda ana iş parçacığında uygulanır.</summary>
        public sealed class KareSonucu
        {
            internal ArakiPozSonuc S;
            internal ArakiIsaret[] Harita;
            internal int HaritaN, Nesil;
            internal bool Duruyor;
            internal float EgimYan, EgimIleri;
        }

        volatile int _nesil;
        /// <summary>Robotun motorları duruyor mu (ana iş parçacığı yazar, çözücü iş parçacığı okur).</summary>
        public volatile bool RobotDuruyor = true;

        /// <summary>
        /// Ham Y (gri) kare üzerinde ArUco ve 360° zemin odometrisi. Çözücü iş parçacığında çağrılır, oyunu bekletmez.
        /// Sonuç null ise kare işlenemedi.
        /// </summary>
        public object ArkaKareIsle(byte[] yData, int w, int h, int stride)
        {
            if (_yerelDllBozuk || yData == null || w != 1280 || h != 720) return null;
            try
            {
                int nesil = _nesil;
                bool duruyor = RobotDuruyor;
                if (araki_adim(yData, w, h, stride, duruyor ? 1 : 0, out var s) == 0) return null;
                var k = new KareSonucu { S = s, Nesil = nesil, Duruyor = duruyor, Harita = new ArakiIsaret[EnCokYuz] };
                k.HaritaN = araki_harita_oku(k.Harita, k.Harita.Length);
                araki_egim_oku(out k.EgimYan, out k.EgimIleri);
                return k;
            }
            catch (DllNotFoundException) { _yerelDllBozuk = true; return null; }
            catch (EntryPointNotFoundException) { _yerelDllBozuk = true; return null; }
        }

        /// <summary>ArkaKareIsle sonucunu oyuna uygular. Görüntünün kendisi ekrana konduğu anda çağrılır.</summary>
        public bool SonucUygula(object sonuc)
        {
            if (!(sonuc is KareSonucu k) || k.Nesil != _nesil) return false;   // harita bu arada sıfırlandı
            var s = k.S;
            bool duruyor = k.Duruyor;
            YerelAktif = true;
            SonIslemMs = s.islem_ms;
            GorenBilinen = s.goren_bilinen;
            GorenToplam = s.goren_toplam;
            _yerelPozGuven = Mathf.Clamp01(s.poz_guven);
            if (s.goren_bilinen > 0)
            {
                _egimKare++;
                float pay = Mathf.Max(1f / _egimKare, 0.003f);   // ~20 saniyelik ortalama
                _ogrenilenYan = Mathf.Lerp(_ogrenilenYan, k.EgimYan, pay);
                _ogrenilenIleri = Mathf.Lerp(_ogrenilenIleri, k.EgimIleri, pay);
            }
            // Kamera eğimi (anlık ileri/yan sarsıntı dahil) her karede küreye uygulanır
            if (s.egim_kalibre != 0 && (!_egimKalibreBildirildi
                || Mathf.Abs(s.egim_yan_deg - _sonEgimYan) > 0.004f || Mathf.Abs(s.egim_ileri_deg - _sonEgimIleri) > 0.004f))
            {
                _egimKalibreBildirildi = true;
                _sonEgimYan = s.egim_yan_deg;
                _sonEgimIleri = s.egim_ileri_deg;
                EgimKalibreEdildi?.Invoke(s.egim_yan_deg, s.egim_ileri_deg);
            }
            float simdi = Time.unscaledTime;
            _sonKareZamani = simdi;
            if (s.kapi_gorunuyor != 0) _sonKapiZaman = simdi;
            for (int i = 0; i < _sonIsaretZamani.Length; i++)
                if ((s.gorunen_maske & (1 << i)) != 0) _sonIsaretZamani[i] = simdi;
            for (int i = 0; i < EnCokYuz; i++)
                if ((s.gorunen_maske & (1 << i)) != 0) _yuzZamani[i] = simdi;
            for (int i = 0; i < k.HaritaN; i++)
            {
                int yuz = YuzSirasi(k.Harita[i].id);
                if (yuz >= 0) _yuzYeri[yuz] = new Vector3(k.Harita[i].x, k.Harita[i].y, k.Harita[i].z);
            }
            if (s.inited != 0)
            {
                var yeniKonum = new Vector2(s.x, s.z);
                float yeniYawRad = s.yaw_deg * Mathf.Deg2Rad;
                if (KonumKilitli && _oncekiZaman > 0f)
                {
                    float dtPoz = simdi - _oncekiZaman;
                    if (dtPoz > 0.03f && dtPoz < 1.0f)
                    {
                        var fark = yeniKonum - _oncekiKonum;
                        var ileri = new Vector2(Mathf.Sin(yeniYawRad), Mathf.Cos(yeniYawRad));
                        float anlikHiz = Mathf.Clamp(Vector2.Dot(fark, ileri) / dtPoz, -0.6f, 0.6f);
                        Hiz = Mathf.Lerp(Hiz, duruyor ? 0f : anlikHiz, 0.45f);
                    }
                }
                _oncekiKonum = yeniKonum;
                _oncekiZaman = simdi;
                _konum = _hedefKonum = yeniKonum;
                _yawRad = _hedefYawRad = yeniYawRad;
                KonumKilitli = true;
                _ilkKilit = true;
                if (s.goren_bilinen > 0) _sonKilitZaman = simdi;
            }
            else if (duruyor)
            {
                Hiz = 0f;
            }

            int kuleN = KuleleriTopla(k.Harita, k.HaritaN, _kuleler);
            for (int i = 0; i < kuleN; i++)
            {
                var r = _kuleler[i];
                if (!_harita.TryGetValue(r.id, out var mevcut) || !_kilitAnimasyonuGosterildi.Contains(r.id))
                {
                    if (mevcut == null) mevcut = _harita[r.id] = new IsaretKaydi { id = r.id };
                    mevcut.x = r.x; mevcut.y = r.y; mevcut.z = r.z; mevcut.aci = r.aci; mevcut.gozlem = r.gozlem;
                    HaritaDegisti?.Invoke(mevcut);
                    if (_kilitAnimasyonuGosterildi.Add(r.id)) IsaretKilitlendi?.Invoke(r.id);
                }
                else
                {
                    mevcut.gozlem = r.gozlem;
                    if (Mathf.Abs(r.x - mevcut.x) < 0.001f && Mathf.Abs(r.z - mevcut.z) < 0.001f
                        && Mathf.Abs(r.y - mevcut.y) < 0.002f && Mathf.Abs(WrapRad(r.aci - mevcut.aci)) < 0.002f) continue;
                    mevcut.x = r.x; mevcut.y = r.y; mevcut.z = r.z; mevcut.aci = r.aci;
                    HaritaDegisti?.Invoke(mevcut);
                }
            }
            return true;
        }

        public void HaritayiSifirla()
        {
            _harita.Clear();
            _harita[0] = new IsaretKaydi { id = 0, x = 0f, z = 0f, aci = 0f, gozlem = 100 };
            _kilitAnimasyonuGosterildi.Clear();
            KonumKilitli = false;
            _ilkKilit = false;
            _sonArucoKare = -1;
            GorenBilinen = GorenToplam = 0;
            SonGorulenOzet = "";
            try { if (File.Exists(Yol)) File.Delete(Yol); } catch (Exception) { }
        }

        public void OturumSifirla() => _kilitAnimasyonuGosterildi.Clear();

        /// <summary>
        /// ArUco boşluklarında ucuz görsel odometriden (GorselOdometri) gelen (Δileri m, Δyaw derece) adımını işler.
        /// Durgun kilitte (ZUPT) poz sıfır titremeyle kilitli kalır.
        /// </summary>
        public void GorselOdometriEkle(float deltaIleriM, float deltaYawDeg, bool durgun, float dt)
        {
            if (YerelAktif) return;
            _sonDurgun = durgun;
            if (!KonumKilitli) return;
            // Taze ArUco görünüyorsa görsel odometriye gerek yok (0 kayma)
            if (GorenBilinen > 0 && SonGozlemYasi < 0.25f) return;
            if (durgun && Mathf.Abs(deltaYawDeg) < 0.35f && Mathf.Abs(deltaIleriM) < 0.008f) return;

            float dyRad = deltaYawDeg * Mathf.Deg2Rad;
            float ortaYaw = _hedefYawRad + dyRad * 0.5f;
            _hedefKonum += new Vector2(Mathf.Sin(ortaYaw), Mathf.Cos(ortaYaw)) * deltaIleriM;
            _hedefYawRad = WrapRad(_hedefYawRad + dyRad);

            if (dt > 0.01f)
            {
                float anlik = Mathf.Clamp(deltaIleriM / dt, -0.6f, 0.6f);
                Hiz = Mathf.Lerp(Hiz, anlik, 0.4f);
            }
        }

        public void Guncelle(RobotStatus st, float dt)
        {
            if (YerelAktif) return;
            var alg = st?.algilama;
            var liste = alg?.aruco;
            bool duruyor = st?.motor == null || (st.motor.sol == 0 && st.motor.sag == 0);
            _sonDurgun = duruyor;
            bool taze = alg != null && liste != null && liste.Length > 0 && alg.aruco_yas_ms >= 0 && alg.aruco_yas_ms <= 1200;
            if (!taze)
            {
                GorenBilinen = 0;
                GorenToplam = 0;
                if (duruyor) Hiz = Mathf.Lerp(Hiz, 0f, 1f - Mathf.Exp(-8f * dt));
            }
            else
            {
                GorenToplam = liste.Length;
                bool yeniKare = alg.aruco_kare != _sonArucoKare;
                if (yeniKare)
                {
                    _sonArucoKare = alg.aruco_kare;
                    GozlemleriIsle(liste, st, duruyor);
                }
            }

            if (!KonumKilitli) return;

            // Dururken (ZUPT) küçük gürültüyü kilitle (0 titreşim), hareketliyken ~0.2 sn yumuşak geçiş
            float konumFark = Vector2.Distance(_konum, _hedefKonum);
            float aciFark = Mathf.Abs(Mathf.DeltaAngle(_yawRad * Mathf.Rad2Deg, _hedefYawRad * Mathf.Rad2Deg));
            if (!_ilkKilit)
            {
                _konum = _hedefKonum;
                _yawRad = _hedefYawRad;
                _oncekiKonum = _konum;
                _oncekiZaman = Time.unscaledTime;
                _ilkKilit = true;
            }
            else if (!(duruyor && konumFark < 0.03f && aciFark < 1.8f))
            {
                float k = 1f - Mathf.Exp(-(duruyor ? 10f : 14f) * dt);
                _konum = Vector2.Lerp(_konum, _hedefKonum, k);
                float yeniDerece = Mathf.LerpAngle(_yawRad * Mathf.Rad2Deg, _hedefYawRad * Mathf.Rad2Deg, k);
                _yawRad = yeniDerece * Mathf.Deg2Rad;
            }
        }

        void GozlemleriIsle(RobotStatus.ArucoGozlem[] liste, RobotStatus st, bool duruyor)
        {
            // 1) Bilinen işaretlerden robot pozunu mesafe-ağırlıklı hesapla
            float sumW = 0f, sumX = 0f, sumZ = 0f, sumSin = 0f, sumCos = 0f;
            int bilinen = 0;
            string ozet = "";

            // Kesin (belirsiz olmayan) bilinen işaret var mı?
            bool kesinVar = false;
            foreach (var g in liste)
                if (_harita.ContainsKey(g.id) && !g.belirsiz && g.mesafe <= 3.2f) { kesinVar = true; break; }

            foreach (var g in liste)
            {
                if (g.id == 0) _sonKapiZaman = Time.unscaledTime;
                if (g.id < 0 || g.id > EnBuyukKuleId || g.kenar_px < 16f) continue;
                if (ozet.Length > 0) ozet += ", ";
                ozet += $"ID {g.id} ({g.mesafe:0.0}m)";

                if (!_harita.TryGetValue(g.id, out var m)) continue;
                if (g.mesafe > 3.6f) continue;
                if (kesinVar && g.belirsiz) continue;
                if (KonumKilitli && g.belirsiz && g.mesafe > 2.2f) continue;

                float theta = WrapRad(m.aci - g.aci);
                float ct = Mathf.Cos(theta), stt = Mathf.Sin(theta);
                float rx = m.x - (g.x * ct + g.z * stt);
                float rz = m.z - (-g.x * stt + g.z * ct);

                // Mesafe küpü ağırlığı: yakın ve net işaret baskın
                float w = 1f / (g.mesafe * g.mesafe * g.mesafe + 0.04f);
                if (g.belirsiz) w *= 0.12f;

                sumW += w;
                sumX += rx * w;
                sumZ += rz * w;
                sumSin += Mathf.Sin(theta) * w;
                sumCos += Mathf.Cos(theta) * w;
                bilinen++;

                if (_kilitAnimasyonuGosterildi.Add(g.id))
                    IsaretKilitlendi?.Invoke(g.id);
            }

            GorenBilinen = bilinen;
            SonGorulenOzet = ozet;

            Vector2 yeniKonum;
            float yeniTheta;
            float simdi = Time.unscaledTime;

            if (bilinen > 0 && sumW > 0f)
            {
                yeniKonum = new Vector2(sumX / sumW, sumZ / sumW);
                yeniTheta = Mathf.Atan2(sumSin, sumCos);

                // Gerçek ArUco konum farkından hız ölç (motor komutundan değil)
                if (KonumKilitli && _oncekiZaman > 0f)
                {
                    float dtPoz = simdi - _oncekiZaman;
                    if (dtPoz > 0.05f && dtPoz < 1.5f)
                    {
                        var fark = yeniKonum - _oncekiKonum;
                        var ileri = new Vector2(Mathf.Sin(yeniTheta), Mathf.Cos(yeniTheta));
                        float anlikHiz = Mathf.Clamp(Vector2.Dot(fark, ileri) / dtPoz, -0.6f, 0.6f);
                        Hiz = Mathf.Lerp(Hiz, anlikHiz, 0.45f);
                    }
                }
                _oncekiKonum = yeniKonum;
                _oncekiZaman = simdi;

                // Hareket sonrası durunca büyük sapmayı hemen kapat, zaten kilitliyken küçük gürültüyü bastır
                if (!KonumKilitli)
                {
                    _hedefKonum = yeniKonum;
                    _hedefYawRad = yeniTheta;
                }
                else
                {
                    float sapmaKonum = Vector2.Distance(_hedefKonum, yeniKonum);
                    float sapmaAci = Mathf.Abs(Mathf.DeltaAngle(_hedefYawRad * Mathf.Rad2Deg, yeniTheta * Mathf.Rad2Deg));
                    bool buyukSapma = sapmaKonum > 0.06f || sapmaAci > 3.5f;
                    float kazanc = !duruyor ? (bilinen >= 2 ? 0.78f : 0.62f)
                        : buyukSapma ? 0.72f
                        : 0.08f;
                    _hedefKonum = Vector2.Lerp(_hedefKonum, yeniKonum, kazanc);
                    float dAci = WrapRad(yeniTheta - _hedefYawRad);
                    _hedefYawRad = WrapRad(_hedefYawRad + dAci * kazanc);
                }
                KonumKilitli = true;
                _sonKilitZaman = simdi;
            }
            else if (KonumKilitli)
            {
                // Arka odada yalnız yeni bir kule (ID 1..7) görünüyorsa mevcut kilitli/VO pozundan haritaya ekle
                yeniKonum = _konum;
                yeniTheta = _yawRad;
            }
            else
            {
                return;
            }

            // 2) Aynı karede görülen diğer ID 1..7 işaretlerini yalnız net ve yakın gözlemlerle haritaya ekle / incelt
            float cT = Mathf.Cos(yeniTheta), sT = Mathf.Sin(yeniTheta);
            bool degisti = false;
            foreach (var g in liste)
            {
                if (g.id <= 0 || g.id > EnBuyukKuleId || g.belirsiz || g.mesafe > 2.8f || g.kenar_px < 20f) continue;
                float mx = yeniKonum.x + (g.x * cT + g.z * sT);
                float my = Mathf.Clamp(CanliOnKamera.KameraYukseklik + g.y, 0.08f, 0.90f);
                float mz = yeniKonum.y + (-g.x * sT + g.z * cT);
                float ma = WrapRad(yeniTheta + g.aci);

                if (!_harita.TryGetValue(g.id, out var kayit))
                {
                    kayit = new IsaretKaydi { id = g.id, x = mx, y = my, z = mz, aci = ma, gozlem = 1 };
                    _harita[g.id] = kayit;
                    degisti = true;
                    Debug.Log($"[ArucoKonum] yeni kule keşfedildi: ID {g.id} ({mx:0.00}, {my:0.00}, {mz:0.00}), açı {ma * Mathf.Rad2Deg:0}°");
                    HaritaDegisti?.Invoke(kayit);
                }
                else if (kayit.gozlem < 25)
                {
                    kayit.gozlem++;
                    float a = 1f / kayit.gozlem;
                    kayit.x = Mathf.Lerp(kayit.x, mx, a);
                    kayit.y = kayit.y <= 0.01f ? my : Mathf.Lerp(kayit.y, my, a);
                    kayit.z = Mathf.Lerp(kayit.z, mz, a);
                    float dAci = WrapRad(ma - kayit.aci);
                    kayit.aci = WrapRad(kayit.aci + dAci * a);
                    degisti = true;
                    if (kayit.gozlem % 5 == 0) HaritaDegisti?.Invoke(kayit);
                }
                else if (kayit.y <= 0.01f)
                {
                    kayit.y = my;
                    degisti = true;
                    HaritaDegisti?.Invoke(kayit);
                }
            }
            if (degisti) Kaydet();
        }

        static float WrapRad(float r)
        {
            while (r > Mathf.PI) r -= 2f * Mathf.PI;
            while (r < -Mathf.PI) r += 2f * Mathf.PI;
            return r;
        }
    }
}
