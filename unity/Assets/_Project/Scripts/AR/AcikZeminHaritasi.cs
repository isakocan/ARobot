using System;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// MiDaS-V2 derinliği + bilinen düz zemin geometrisinden 4 cm hücreli kuşbakışı açık zemin haritası kurar.
    /// Aynı haritadan üç iş birden çıkar:
    /// 1) Eşya arkası bütün hâlde gizlenme (ışın yürütme),
    /// 2) Robotun önündeki 28-58 cm şeritte çarpışma freni,
    /// 3) Yere eşya bırakırken "burası açık zemin mi" kontrolü.
    /// Kare başına bellek ayırmaz (zero-GC), 256x256 derinlik üstünde mobilde <1 ms hedefler.
    /// </summary>
    public sealed class AcikZeminHaritasi
    {
        public readonly float HucreBoyutu;
        public readonly float X0;
        public readonly float Z0;
        public readonly int Nx;
        public readonly int Nz;

        readonly float[] _lo;     // log-olasılık: negatif = açık zemin, pozitif = engel ayağı
        readonly float[] _hTop;   // gözlenen engel yükseklik toplamı
        readonly float[] _hSay;   // gözlenen engel sayacı
        readonly int[] _isaret;   // kare içi tekrar yazmayı önlemek için damga
        int _kareDamga;

        // Kamera geometrisi ön tabloları (derinlik dokusu boyutuna göre bir kez kurulur)
        int _gw;
        int _gh;
        float _kameraYukseklik;
        float _egimRad;
        float _dikeyFovRad;
        float _yatayFovRad;
        float _enBoy;
        /// <summary>Son karede her sütunun zemin sınırında dik bir yüzey var mı (duvar, dolap, eşya).</summary>
        public bool[] Dik { get; private set; } = new bool[0];
        float[] _zeminDerinlik;   // [satır]: o satırdaki düz zeminin kamera z derinliği (m)
        Vector3[] _isinlar;       // [satır * gw + sütun]: kamera ekseninde birim z=1 ışın yönü
        int _vUzak;               // harita menzili (2,5 m) içindeki en üst satır
        int _vUfuk;               // zeminin sonsuza gittiği satır (kamera yüksekliği)

        // Doğrulanmış parametreler (tools/sim_ortme/acik_zemin.py + harita.py)
        public float HaritaMenzili = 2.5f;
        public float ZeminToleransi = 0.20f;
        public float DoluKanit = 0.35f;
        public float BosKanit = 0.25f;   // yanlış engel daha çabuk silinir, açığa çıkan eşya beklemeden görünür
        public float DoluEsik = 0.50f;
        public float LoAltSinir = -3.0f;
        public float LoUstSinir = 4.0f;
        public float MerkezOrani = 0.90f;
        public float IsinBaslangic = 0.30f;
        public int AyakArdisikPiksel = 3;
        public float SicramaOrani = 1.60f;
        public int SutunAdimi = 2;

        // Işın yürütme için sabit 15 nokta (merkez + 4 yan, 3 yükseklik)
        static readonly Vector2[] NoktaOfset =
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(-1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, -1f),
        };

        static readonly float[] NoktaYukseklik = { 0.08f, 0.16f, 0.24f };

        public AcikZeminHaritasi(
            float genislikM = 18.0f,
            float derinlikM = 18.0f,
            float x0 = -9.0f,
            float z0 = -9.0f,
            float hucreBoyutu = 0.04f)
        {
            HucreBoyutu = hucreBoyutu;
            X0 = x0;
            Z0 = z0;
            Nx = Mathf.RoundToInt(genislikM / hucreBoyutu);
            Nz = Mathf.RoundToInt(derinlikM / hucreBoyutu);

            int toplam = Nx * Nz;
            _lo = new float[toplam];
            _hTop = new float[toplam];
            _hSay = new float[toplam];
            _isaret = new int[toplam];
        }

        public void Sifirla()
        {
            Array.Clear(_lo, 0, _lo.Length);
            Array.Clear(_hTop, 0, _hTop.Length);
            Array.Clear(_hSay, 0, _hSay.Length);
            Array.Clear(_isaret, 0, _isaret.Length);
            _kareDamga = 0;
        }

        /// <summary>
        /// Kamera yüksekliği, eğimi ve derinlik dokusu boyutu için ışın/zemin tablosunu kurar.
        /// Unity kamera ekseni: +X sağ, +Y yukarı, +Z ileri.
        /// </summary>
        public void KameraHazirla(int genislik, int yukseklik, float kameraYukseklikM, float egimDerece, float yatayFovDerece, float enBoy = 0f)
        {
            // Derinlik ızgarası ekran karesinin sıkıştırılmış hâli: dikey odak ızgaranın değil ekranın en-boyundan bulunur
            if (enBoy < 0.1f) enBoy = (float)genislik / yukseklik;
            if (_gw == genislik && _gh == yukseklik && Mathf.Approximately(_enBoy, enBoy)
                && Mathf.Approximately(_kameraYukseklik, kameraYukseklikM)
                && Mathf.Approximately(_egimRad, egimDerece * Mathf.Deg2Rad)
                && Mathf.Approximately(_yatayFovRad, yatayFovDerece * Mathf.Deg2Rad))
            {
                return;
            }

            _enBoy = enBoy;
            _gw = genislik;
            _gh = yukseklik;
            _kameraYukseklik = kameraYukseklikM;
            _egimRad = egimDerece * Mathf.Deg2Rad;
            _yatayFovRad = yatayFovDerece * Mathf.Deg2Rad;

            float fx = (genislik * 0.5f) / Mathf.Tan(_yatayFovRad * 0.5f);
            float fy = (yukseklik * 0.5f * enBoy) / Mathf.Tan(_yatayFovRad * 0.5f);
            _dikeyFovRad = 2f * Mathf.Atan((yukseklik * 0.5f) / fy);
            float cx = genislik * 0.5f;
            float cy = yukseklik * 0.5f;

            _zeminDerinlik = new float[yukseklik];
            _isinlar = new Vector3[genislik * yukseklik];

            float cosE = Mathf.Cos(_egimRad);
            float sinE = Mathf.Sin(_egimRad);

            _vUzak = yukseklik - 1;
            _vUfuk = 0;
            for (int v = 0; v < yukseklik; v++)
            {
                // Görüntü satırı v=0 üst kenar, v=yukseklik-1 alt kenar (Unity UV'den farklı, standart görüntü sırası)
                float ny = (cy - (v + 0.5f)) / fy;
                // Eğimli ışının dünya Y bileşeni (egimPozitif = aşağı eğik)
                float dy = cosE * ny - sinE;
                float zf = dy < -1e-4f ? kameraYukseklikM / (-dy) : float.PositiveInfinity;
                _zeminDerinlik[v] = zf;
                if (zf > 8f) _vUfuk = v;
                if (zf < HaritaMenzili && v < _vUzak)
                {
                    _vUzak = v;
                }

                int satirBas = v * genislik;
                for (int u = 0; u < genislik; u++)
                {
                    float nx = ((u + 0.5f) - cx) / fx;
                    _isinlar[satirBas + u] = new Vector3(nx, ny, 1f);
                }
            }
        }

        /// <summary>
        /// Zemin-kalibreli MiDaS derinlik dizisini (satır-öncelikli, üstten alta, metre) haritaya işler.
        /// kameraDonus: kameranın dünya yönelimi (ileri = +Z).
        /// zeminSiniri: her sütunda zeminin gözle görülen bitiş uzaklığı (ZeminSiniri). Varsa duvar dibi derinlikten
        /// değil buradan alınır, çünkü derinlik modeli yakın duvarın dibini çoğu bakışta kaçırır.
        /// </summary>
        public void KareIsle(float[] derinlikMetre, int genislik, int yukseklik, Vector3 kameraKonum, Quaternion kameraDonus, float[] zeminSiniri = null)
        {
            if (derinlikMetre == null || derinlikMetre.Length < genislik * yukseklik)
            {
                return;
            }
            if (_gw != genislik || _gh != yukseklik)
            {
                KameraHazirla(genislik, yukseklik, kameraKonum.y > 0.05f ? kameraKonum.y : 0.18f, 0f, 95f);
            }

            _kareDamga += 2;
            int damgaBos = _kareDamga - 1;
            int damgaDolu = _kareDamga;

            int yari = Mathf.RoundToInt(MerkezOrani * genislik * 0.5f);
            int uBas = Mathf.Max(0, (genislik / 2) - yari);
            int uSon = Mathf.Min(genislik, (genislik / 2) + yari);

            if (Dik.Length != genislik) Dik = new bool[genislik];
            for (int u = uBas; u < uSon; u += SutunAdimi)
            {
                int ardisikEngel = 0;
                int ayakSatir = -1;
                int sonSatir = yukseklik - 1;
                float sinir = zeminSiniri != null ? zeminSiniri[u] : float.PositiveInfinity;
                bool dik = false;
                if (!float.IsInfinity(sinir))
                {
                    int s = yukseklik - 1;
                    while (s > _vUzak && _zeminDerinlik[s - 1] < sinir) s--;
                    dik = DikYuzeyMi(derinlikMetre, genislik, u, s, sinir);
                    sonSatir = s;
                    // Yakında düz bir değişiklikse (halı kenarı, gölge) zemin devam ediyordur, uzakta emin olunamaz
                    if (!dik && sinir < 1.3f) sinir = float.PositiveInfinity;
                }
                for (int k = u; k < Mathf.Min(genislik, u + SutunAdimi); k++) Dik[k] = dik;

                // Aşağıdan yukarı tara: zemine değen ilk engel satırını (ayak) bul
                for (int v = yukseklik - 1; v >= _vUzak; v--)
                {
                    float zf = _zeminDerinlik[v];
                    if (float.IsInfinity(zf))
                    {
                        break;
                    }
                    // Zeminin görüntüsü burada bitti: ötesi duvarın ya da eşyanın kendisidir, açık zemin sayılmaz
                    if (zf >= sinir)
                    {
                        break;
                    }
                    float zm = derinlikMetre[v * genislik + u];
                    bool zeminMi = zm > 0.1f && zm >= zf * 0.80f && zm <= zf * 1.26f;

                    if (zeminMi)
                    {
                        ardisikEngel = 0;
                        // Boş kanıt: henüz engel ayağı görülmediyse bu zemin hücresi boştur
                        Vector3 dDunya = kameraDonus * _isinlar[v * genislik + u];
                        Vector3 p = kameraKonum + dDunya * zf;
                        if (HucreIndeks(p.x, p.z, out int idx) && _isaret[idx] < damgaBos)
                        {
                            _isaret[idx] = damgaBos;
                            _lo[idx] = Mathf.Max(LoAltSinir, _lo[idx] - BosKanit);
                        }
                    }
                    else
                    {
                        ardisikEngel++;
                        if (ardisikEngel >= AyakArdisikPiksel)
                        {
                            ayakSatir = v + AyakArdisikPiksel - 1;
                            break;
                        }
                    }
                }

                bool gorunenDip = false;
                if (dik && (ayakSatir < 0 || _zeminDerinlik[ayakSatir] > sinir * 0.60f))
                {
                    ayakSatir = sonSatir;
                    gorunenDip = true;
                }
                if (ayakSatir < 0)
                {
                    continue;
                }

                // Ayak noktası ve engelin yaklaşık yüksekliği (duvarın içine sızmamak için 3 hücre kalınlık işaretle)
                float zRef = derinlikMetre[ayakSatir * genislik + u];
                float zAyak = gorunenDip ? sinir
                    : (zRef > 0.12f && zRef < _zeminDerinlik[ayakSatir])
                    ? Mathf.Lerp(_zeminDerinlik[ayakSatir], zRef, 0.5f)
                    : _zeminDerinlik[ayakSatir];
                int tepeSatir = ayakSatir;
                for (int v = ayakSatir - 1; v >= 0; v--)
                {
                    float zm = derinlikMetre[v * genislik + u];
                    if (zm <= 0.1f || zm >= SicramaOrani * zRef)
                    {
                        break;
                    }
                    tepeSatir = v;
                }

                Vector3 dAyak = kameraDonus * _isinlar[ayakSatir * genislik + u];
                Vector3 pAyak = kameraKonum + dAyak * zAyak;

                Vector3 dTepe = kameraDonus * _isinlar[tepeSatir * genislik + u];
                float yatayAyak = Mathf.Sqrt((pAyak.x - kameraKonum.x) * (pAyak.x - kameraKonum.x)
                                           + (pAyak.z - kameraKonum.z) * (pAyak.z - kameraKonum.z));
                float yatayTepe = Mathf.Sqrt(dTepe.x * dTepe.x + dTepe.z * dTepe.z);
                float h = Mathf.Max(0.05f, kameraKonum.y + dTepe.y * (yatayAyak / Mathf.Max(yatayTepe, 1e-5f)));

                Vector2 dirXZ = new Vector2(dAyak.x, dAyak.z);
                float dirLen = dirXZ.magnitude;
                if (dirLen > 1e-4f) dirXZ /= dirLen;
                for (int kal = 0; kal < 3; kal++)
                {
                    float ek = kal * 0.04f;
                    if (HucreIndeks(pAyak.x + dirXZ.x * ek, pAyak.z + dirXZ.y * ek, out int idxDolu))
                    {
                        _hTop[idxDolu] += h;
                        _hSay[idxDolu] += 1f;
                        if (_isaret[idxDolu] != damgaDolu)
                        {
                            // 1-2 gürültülü halı karesi açık zemini bozmasın; gerçek duvar ~3 karede kararlıca kapanır
                            float taban = Mathf.Max(-0.45f, _lo[idxDolu]);
                            _isaret[idxDolu] = damgaDolu;
                            // Uzakta bir satır 12 cm'den fazla yer tutar: oradaki dip yarım sayılır, yaklaşınca kesinleşir
                            _lo[idxDolu] = Mathf.Min(LoUstSinir, taban + (gorunenDip && sinir > 1.4f ? DoluKanit * 0.5f : DoluKanit));
                        }
                    }
                }
                // Kameradan yüksek bir yüzeyin arkası görünmez: oraya yanlışlıkla yazılmış "açık" bilgisi yavaşça silinir
                if (gorunenDip && h > kameraKonum.y)
                {
                    for (int kal = 3; kal < 16; kal++)
                    {
                        float ek = kal * 0.04f;
                        if (HucreIndeks(pAyak.x + dirXZ.x * ek, pAyak.z + dirXZ.y * ek, out int ic) && _isaret[ic] < damgaBos && _lo[ic] < 0f)
                        {
                            _isaret[ic] = damgaBos;
                            _lo[ic] = Mathf.Min(0f, _lo[ic] + ArkaSilme);
                        }
                    }
                }
            }
        }

        public float ArkaSilme = 0.10f;

        /// <summary>
        /// Zeminin bittiği yerde gerçekten dik bir yüzey mi var, yoksa yerde düz bir değişiklik mi (halı kenarı, gölge).
        /// Zeminde uzaklık ufka doğru hızla artar, dik yüzeyde ise neredeyse aynı kalır. Modelin ölçeği duvarda
        /// 1,4-3 kat şaştığı için metre değil bu oran kullanılır (16 Ara ölçümü: 1 m içinde duvarların %95'i, açık zeminin %3'ü).
        /// Sınırın hemen üstü zeminden yakınsa alçak eşyadır.
        /// </summary>
        bool DikYuzeyMi(float[] m, int w, int u, int satir, float sinir)
        {
            float ust = 0f, dip = 0f;
            int n = 0;
            for (int v = Mathf.Max(0, _vUfuk - 3); v <= _vUfuk; v++) { ust += 1f / Mathf.Max(0.1f, m[v * w + u]); n++; }
            for (int v = Mathf.Max(0, satir - 1); v <= satir; v++) dip += 0.5f / Mathf.Max(0.1f, m[v * w + u]);
            if (n > 0 && ust / n > dip * Mathf.Lerp(0.36f, 0.28f, (sinir - 0.9f) / 0.7f)) return true;
            int a = satir - 2;
            return a > _vUfuk && m[a * w + u] < _zeminDerinlik[a] * 0.85f;
        }

        /// <summary>
        /// Nesnenin 15 noktasından kameraya ışın yürütür, eşya arkasında kalan payı [0..1] döndürür.
        /// </summary>
        public float EngelOrani(Vector3 nesneTabanKonum, Vector3 kameraKonum, float yaricap = 0.10f, float pay = 0.08f, float kanit = -1f)
        {
            int gizli = 0;
            int toplam = NoktaOfset.Length * NoktaYukseklik.Length;

            for (int o = 0; o < NoktaOfset.Length; o++)
            {
                float px = nesneTabanKonum.x + NoktaOfset[o].x * yaricap;
                float pz = nesneTabanKonum.z + NoktaOfset[o].y * yaricap;

                for (int h = 0; h < NoktaYukseklik.Length; h++)
                {
                    Vector3 hedef = new Vector3(px, NoktaYukseklik[h], pz);
                    Vector3 fark = hedef - kameraKonum;
                    float mesafe = fark.magnitude;
                    if (mesafe <= IsinBaslangic + pay)
                    {
                        continue;
                    }

                    Vector3 yon = fark / mesafe;
                    if (IsinEngelGorurMu(kameraKonum, yon, mesafe - pay, kanit > 0f ? kanit : DoluEsik))
                    {
                        gizli++;
                    }
                }
            }

            return (float)gizli / toplam;
        }

        /// <summary>
        /// Merkeze en yakın dolu engel hücresinin yatay uzaklığını (m) döndürür (yoksa aramaYaricapi).
        /// </summary>
        public float EnYakinEngelMesafesi(float x, float z, float aramaYaricapi = 0.40f)
        {
            if (!HucreKoordinat(x, z, out int ci, out int cj))
            {
                return aramaYaricapi;
            }

            int n = Mathf.CeilToInt(aramaYaricapi / HucreBoyutu);
            int i0 = Mathf.Max(0, ci - n);
            int i1 = Mathf.Min(Nz - 1, ci + n);
            int j0 = Mathf.Max(0, cj - n);
            int j1 = Mathf.Min(Nx - 1, cj + n);

            float enKucuk = aramaYaricapi;
            for (int i = i0; i <= i1; i++)
            {
                float cz = Z0 + (i + 0.5f) * HucreBoyutu;
                int satir = i * Nx;
                for (int j = j0; j <= j1; j++)
                {
                    if (_lo[satir + j] <= DoluEsik)
                    {
                        continue;
                    }
                    float cx = X0 + (j + 0.5f) * HucreBoyutu;
                    float d = Mathf.Max(0f, Mathf.Sqrt((cx - x) * (cx - x) + (cz - z) * (cz - z)) - HucreBoyutu * 0.5f);
                    if (d < enKucuk)
                    {
                        enKucuk = d;
                    }
                }
            }
            return enKucuk;
        }

        /// <summary>
        /// Robotun hemen önündeki şeritte engel ayağı var mı kontrol eder (çarpışma freni için).
        /// </summary>
        public bool OnFrenKontrol(
            Vector3 kameraKonum,
            Vector3 ileriYon,
            out float enYakinEngelM,
            float dMin = 0.28f,
            float dMax = 0.58f,
            float yariEn = 0.16f,
            int minHucre = 3)
        {
            enYakinEngelM = 9.9f;
            Vector2 f = new Vector2(ileriYon.x, ileriYon.z);
            float fLen = f.magnitude;
            if (fLen < 1e-5f)
            {
                return false;
            }
            f /= fLen;
            Vector2 s = new Vector2(f.y, -f.x);

            int dolu = 0;
            for (float d = dMin; d <= dMax + 1e-4f; d += HucreBoyutu)
            {
                for (float l = -yariEn; l <= yariEn + 1e-4f; l += HucreBoyutu)
                {
                    float wx = kameraKonum.x + d * f.x + l * s.x;
                    float wz = kameraKonum.z + d * f.y + l * s.y;
                    if (HucreIndeks(wx, wz, out int idx) && _lo[idx] > DoluEsik)
                    {
                        dolu++;
                        if (d < enYakinEngelM)
                        {
                            enYakinEngelM = d;
                        }
                    }
                }
            }

            return dolu >= minHucre;
        }

        /// <summary>
        /// Yere bırakılacak eşya için hedefin açık ve çevresinin temiz zemin olduğunu doğrular.
        /// </summary>
        public bool EsyaBirakilabilirMi(Vector3 hedefKonum, float temizYaricap = 0.16f)
        {
            if (!HucreKoordinat(hedefKonum.x, hedefKonum.z, out int ci, out int cj))
            {
                return false;
            }

            int n = Mathf.CeilToInt(temizYaricap / HucreBoyutu);
            int i0 = Mathf.Max(0, ci - n);
            int i1 = Mathf.Min(Nz - 1, ci + n);
            int j0 = Mathf.Max(0, cj - n);
            int j1 = Mathf.Min(Nx - 1, cj + n);

            int toplam = 0;
            int acik = 0;
            for (int i = i0; i <= i1; i++)
            {
                int satir = i * Nx;
                for (int j = j0; j <= j1; j++)
                {
                    float v = _lo[satir + j];
                    if (v > DoluEsik)
                    {
                        return false;
                    }
                    if (v < -0.10f)
                    {
                        acik++;
                    }
                    toplam++;
                }
            }
            return toplam > 0 && ((float)acik / toplam) > 0.55f;
        }

        /// <summary>Çevredeki hücrelerin ne kadarı açık zemin (0-1). Dolu hücreler açığı ayrıca düşürür.</summary>
        public float AcikOran(float x, float z, float yaricap)
        {
            int n = Mathf.CeilToInt(yaricap / HucreBoyutu), toplam = 0;
            float puan = 0f;
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                {
                    if (i * i + j * j > n * n) continue;
                    int d = HucreDurumu(x + i * HucreBoyutu, z + j * HucreBoyutu);
                    puan += d > 0 ? 1f : d < 0 ? -1f : 0f;
                    toplam++;
                }
            return toplam > 0 ? Mathf.Max(0f, puan / toplam) : 0f;
        }

        /// <summary>Çevredeki hücrelerin ne kadarı dolu engel (-1).</summary>
        public float DoluOran(float x, float z, float yaricap)
        {
            int n = Mathf.CeilToInt(yaricap / HucreBoyutu), toplam = 0, dolu = 0;
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                {
                    if (i * i + j * j > n * n) continue;
                    if (HucreDurumu(x + i * HucreBoyutu, z + j * HucreBoyutu) == -1) dolu++;
                    toplam++;
                }
            return toplam > 0 ? (float)dolu / toplam : 0f;
        }

        /// <summary>Başlangıç ile hedef arasındaki düz çizgide ardışık engel duvarı olmadığını doğrular.</summary>
        public bool YolAcikMi(Vector3 baslangic, Vector3 hedef, float adim = 0.04f, int minArdisikDolu = 2)
        {
            float dx = hedef.x - baslangic.x, dz = hedef.z - baslangic.z;
            float mesafe = Mathf.Sqrt(dx * dx + dz * dz);
            if (mesafe < 1e-4f) return true;
            float ux = dx / mesafe, uz = dz / mesafe;
            int ardisik = 0;
            for (float t = 0.22f; t <= mesafe + 0.04f; t += adim)
            {
                if (HucreDurumu(baslangic.x + ux * t, baslangic.z + uz * t) == -1)
                {
                    ardisik++;
                    if (ardisik >= minArdisikDolu) return false;
                }
                else
                {
                    ardisik = 0;
                }
            }
            return true;
        }

        /// <summary>0 = bilinmiyor, 1 = açık zemin görüldü, -1 = dolu (engel). Yaratıklar yalnız açık hücrede yürür.</summary>
        public int HucreDurumu(float x, float z)
        {
            if (!HucreIndeks(x, z, out int idx)) return 0;
            float v = _lo[idx];
            return v > DoluEsik ? -1 : v < -0.10f ? 1 : 0;
        }

        /// <summary>Hücrenin engel kanıtı birkaç kareyle sağlamlaşmış mı (tek karelik derinlik yanılması sayılmaz).</summary>
        public bool KesinEngel(float x, float z, float kanit = 1.2f) => HucreIndeks(x, z, out int idx) && _lo[idx] > kanit;

        bool IsinEngelGorurMu(Vector3 baslangic, Vector3 yon, float bitisMesafe, float esik, float adim = 0.02f)
        {
            for (float t = IsinBaslangic; t < bitisMesafe; t += adim)
            {
                float px = baslangic.x + yon.x * t;
                float py = baslangic.y + yon.y * t;
                float pz = baslangic.z + yon.z * t;

                if (!HucreIndeks(px, pz, out int idx))
                {
                    continue;
                }
                if (_lo[idx] > esik && _hSay[idx] > 0f)
                {
                    float yuk = _hTop[idx] / _hSay[idx];
                    if (py < yuk)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        bool HucreKoordinat(float x, float z, out int i, out int j)
        {
            i = Mathf.FloorToInt((z - Z0) / HucreBoyutu);
            j = Mathf.FloorToInt((x - X0) / HucreBoyutu);
            return i >= 0 && i < Nz && j >= 0 && j < Nx;
        }

        bool HucreIndeks(float x, float z, out int idx)
        {
            if (HucreKoordinat(x, z, out int i, out int j))
            {
                idx = i * Nx + j;
                return true;
            }
            idx = -1;
            return false;
        }
    }
}
