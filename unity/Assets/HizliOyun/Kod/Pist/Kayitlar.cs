using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace HizliOyun
{
    [Serializable] public sealed class PistKaydi { public int surum = 1; public string pistId, tarih; public List<Vector2> noktalar = new List<Vector2>(), kol = new List<Vector2>(); public List<IsaretYeri> isaretler = new List<IsaretYeri>(); public int kok; }
    [Serializable] public sealed class OdaFotoKaydi { public float x, z, yaw; public string dosya; }
    [Serializable] sealed class OdaFotoListesi { public List<OdaFotoKaydi> liste = new List<OdaFotoKaydi>(); }
    [Serializable] public sealed class DonusKaydi { public float k, e; public string tarih; }
    [Serializable] public sealed class YakalaSkoru { public string ad, tarih; public int para, adet; }

    [Serializable]
    public sealed class Kisi
    {
        public string ad;
        public int para, yaris;
        public long son;      // son oynadığı an (unix sn)
        public List<string> acik = new List<string>(), yakalanan = new List<string>();
        public Takili takili = new Takili();
    }

    /// <summary>Bütün kayıtlar: pist, kişiler, koşular, skorlar. Veri cihazdan çıkmaz. Önce ".yeni" yazılır, yarım dosya kalmaz.</summary>
    public sealed class Kayitlar
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        readonly string _kok;
        [Serializable] sealed class KisiListesi { public List<Kisi> liste = new List<Kisi>(); }
        [Serializable] sealed class YakalaListesi { public List<YakalaSkoru> liste = new List<YakalaSkoru>(); }
        readonly KisiListesi _kisiler;
        readonly YakalaListesi _yakala;

        public Kayitlar(string kok)
        {
            _kok = kok; Directory.CreateDirectory(kok);
            _kisiler = Oku<KisiListesi>("oyuncular.json") ?? new KisiListesi();
            _yakala = Oku<YakalaListesi>("yakala.json") ?? new YakalaListesi();
        }

        static string Simdi => DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        static string Bugun => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        T Oku<T>(string ad) where T : class
        {
            string y = Path.Combine(_kok, ad);
            if (!File.Exists(y)) return null;
            try { return JsonUtility.FromJson<T>(File.ReadAllText(y, Encoding.UTF8)); }
            catch (Exception e) { Debug.LogWarning("[HizliOyun] kayit okunamadi: " + ad + " " + e.Message); return null; }
        }

        void Yaz(string ad, object o)
        {
            string y = Path.Combine(_kok, ad);
            Directory.CreateDirectory(Path.GetDirectoryName(y));
            File.WriteAllText(y + ".yeni", JsonUtility.ToJson(o), new UTF8Encoding(false));
            if (File.Exists(y)) File.Delete(y);
            File.Move(y + ".yeni", y);
        }

        // ---- pist ----
        /// <summary>Sanal robotun pisti ayrı dosyada durur, gerçek odanın pistine dokunmaz.</summary>
        public bool Sanal;
        string PistDosyasi => Sanal ? "pist_sanal.json" : "pist.json";
        public PistKaydi PistOku() { var p = Oku<PistKaydi>(PistDosyasi); return p != null && p.noktalar.Count > 8 ? p : null; }
        /// <summary>kok: pistin çizildiği başlangıç işareti. Konum her açılışta ona göre kurulur.</summary>
        public void PistYaz(Pist p, List<IsaretYeri> isaretler, int kok = 0) =>
            Yaz(PistDosyasi, new PistKaydi { pistId = p.Id, tarih = Simdi, noktalar = new List<Vector2>(p.Orta), kol = p.Duz != null ? new List<Vector2>(p.Duz.Kol) : new List<Vector2>(), isaretler = isaretler ?? new List<IsaretYeri>(), kok = kok });
        public void PistSil() { string y = Path.Combine(_kok, PistDosyasi); if (File.Exists(y)) File.Delete(y); }

        /// <summary>Gerçek ve sanal pist, pistlerin oda fotoğraflarıyla birlikte.</summary>
        public void PistleriSil()
        {
            foreach (string ad in new[] { "pist.json", "pist_sanal.json" }) { string y = Path.Combine(_kok, ad); if (File.Exists(y)) File.Delete(y); }
            string foto = Path.Combine(_kok, "oda_foto"); if (Directory.Exists(foto)) Directory.Delete(foto, true);
        }

        // ---- oda fotoğrafları ----
        public void OdaFotoKaydet(string pistId, List<(Vector2 yer, float yaw, byte[] jpg)> fotolar)
        {
            if (Sanal || string.IsNullOrEmpty(pistId) || fotolar == null || fotolar.Count == 0) return;
            string dir = Path.Combine(_kok, "oda_foto", pistId);
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                var list = new OdaFotoListesi();
                for (int i = 0; i < fotolar.Count; i++)
                {
                    var f = fotolar[i];
                    if (f.jpg == null || f.jpg.Length < 64) continue;
                    string ad = $"f{i:00}.jpg";
                    File.WriteAllBytes(Path.Combine(dir, ad), f.jpg);
                    list.liste.Add(new OdaFotoKaydi { x = f.yer.x, z = f.yer.y, yaw = f.yaw, dosya = ad });
                }
                Yaz(Path.Combine("oda_foto", pistId, "index.json"), list);
            }
            catch (Exception e) { Debug.LogWarning("[HizliOyun] oda foto kaydedilemedi: " + e.Message); }
        }

        public List<(Vector2 yer, float yaw, byte[] jpg)> OdaFotoOku(string pistId)
        {
            var sonuc = new List<(Vector2, float, byte[])>();
            if (string.IsNullOrEmpty(pistId)) return sonuc;
            var list = Oku<OdaFotoListesi>(Path.Combine("oda_foto", pistId, "index.json"));
            if (list == null || list.liste == null) return sonuc;
            string dir = Path.Combine(_kok, "oda_foto", pistId);
            foreach (var k in list.liste)
            {
                string yol = Path.Combine(dir, k.dosya);
                if (!File.Exists(yol)) continue;
                try { var b = File.ReadAllBytes(yol); if (b != null && b.Length >= 64) sonuc.Add((new Vector2(k.x, k.z), k.yaw, b)); } catch { }
            }
            return sonuc;
        }

        public DonusTablosu Donus() { var d = Oku<DonusKaydi>("donus.json"); return d != null && d.k > 1f ? new DonusTablosu { K = d.k, E = d.e } : new DonusTablosu(); }
        public void DonusYaz(float k, float e) => Yaz("donus.json", new DonusKaydi { k = k, e = e, tarih = Simdi });

        // ---- kişiler ----
        public static string Anahtar(string ad) => (ad ?? "").Trim().ToLower(Tr);

        public Kisi Bul(string ad)
        {
            ad = (ad ?? "").Trim();
            if (ad == "") { int n = 1; while (_kisiler.liste.Exists(x => Anahtar(x.ad) == "misafir " + n)) n++; ad = "Misafir " + n; }
            string a = Anahtar(ad);
            var k = _kisiler.liste.Find(x => Anahtar(x.ad) == a);
            if (k == null) { k = new Kisi { ad = ad }; _kisiler.liste.Add(k); }
            return k;
        }

        /// <summary>Bu adla daha önce oynayan, yoksa null.</summary>
        public Kisi Varsa(string ad) { string a = Anahtar(ad); return _kisiler.liste.Find(x => Anahtar(x.ad) == a); }

        /// <summary>En son oynayanın adı başta. Ad yazmadan oynayanlar listeye girmez.</summary>
        public List<string> SonOynayanlar(int enCok)
        {
            var l = new List<Kisi>(); for (int i = _kisiler.liste.Count - 1; i >= 0; i--) if (!Anahtar(_kisiler.liste[i].ad).StartsWith("misafir ")) l.Add(_kisiler.liste[i]);
            var sira = new List<string>(); foreach (var k in System.Linq.Enumerable.OrderByDescending(l, x => x.son)) if (sira.Count < enCok) sira.Add(k.ad);
            return sira;
        }

        public void KisileriYaz() => Yaz("oyuncular.json", _kisiler);
        /// <summary>Bütün oyuncuları paraları ve eşyalarıyla siler.</summary>
        public void OyunculariSil() { _kisiler.liste.Clear(); KisileriYaz(); }

        // ---- koşular ----
        string KosuYeri(string pist) => Path.Combine("kosular", pist);

        List<(string dosya, Kosu k)> Kosular(string pist)
        {
            var l = new List<(string, Kosu)>();
            string y = Path.Combine(_kok, KosuYeri(pist));
            if (!Directory.Exists(y)) return l;
            foreach (string f in Directory.GetFiles(y, "*.json"))
            {
                var k = Oku<Kosu>(Path.Combine(KosuYeri(pist), Path.GetFileName(f)));
                if (k != null && k.kural == Ayarlar.KuralSurumu && k.s.Count > 2 && k.s.Count == k.t.Count && k.d.Count == k.t.Count && k.b.Count == k.t.Count) l.Add((f, k));
            }
            l.Sort((a, b) => string.CompareOrdinal(b.Item2.tarih, a.Item2.tarih));      // en yeni önce
            return l;
        }

        public void KosuEkle(Kosu k)
        {
            k.tarih = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff", CultureInfo.InvariantCulture);
            var ad = new StringBuilder();
            foreach (char c in k.ad) if (char.IsLetterOrDigit(c)) ad.Append(c);
            Yaz(Path.Combine(KosuYeri(k.pist), $"{k.tarih}_{ad}.json"), k);
            // en yeni 20 ve en iyi koşu kalır
            var l = Kosular(k.pist); int iyi = EnIyi(l, k.turSayisi);
            for (int i = 20; i < l.Count; i++) if (i != iyi) File.Delete(l[i].dosya);
        }

        static int EnIyi(List<(string dosya, Kosu k)> l, int tur)
        {
            int iyi = -1;
            for (int i = 0; i < l.Count; i++) if (l[i].k.turSayisi == tur && (iyi < 0 || l[i].k.sure < l[iyi].k.sure)) iyi = i;
            return iyi;
        }

        /// <summary>Pistin en iyisi ve son oynayanı (aynı koşuysa bir tane).</summary>
        public List<Kosu> Hayaletler(string pist, int tur)
        {
            var l = Kosular(pist); var h = new List<Kosu>();
            int iyi = EnIyi(l, tur), son = l.FindIndex(x => x.k.turSayisi == tur);
            if (iyi >= 0) h.Add(l[iyi].k);
            if (son >= 0 && son != iyi) h.Add(l[son].k);
            return h;
        }

        /// <summary>Kişi başına en iyi süre. Bugün hiç koşu yoksa bütün günler.</summary>
        public List<(string ad, float sure)> Skorlar(string pist, int tur, int adet)
        {
            var l = Kosular(pist).FindAll(x => x.k.turSayisi == tur);
            var bugun = l.FindAll(x => x.k.tarih.StartsWith(Bugun, StringComparison.Ordinal));
            if (bugun.Count > 0) l = bugun;
            l.Sort((a, b) => a.k.sure.CompareTo(b.k.sure));
            var s = new List<(string, float)>(); var gorulen = new HashSet<string>();
            foreach (var (_, k) in l) if (s.Count < adet && gorulen.Add(Anahtar(k.ad))) s.Add((k.ad, k.sure));
            return s;
        }

        /// <summary>Pist rekorunun sahibi (bütün günler), yoksa null.</summary>
        public string Rekortmen(string pist, int tur) { var l = Kosular(pist); int i = EnIyi(l, tur); return i >= 0 ? l[i].k.ad : null; }

        // ---- yakala ----
        /// <returns>listedeki sırası (0 en iyi), ilk 20 dışındaysa 20</returns>
        public int YakalaEkle(string ad, int para, int adet)
        {
            var yeni = new YakalaSkoru { ad = ad, para = para, adet = adet, tarih = Simdi };
            _yakala.liste.Add(yeni);
            _yakala.liste.Sort((a, b) => b.para.CompareTo(a.para));
            if (_yakala.liste.Count > 20) _yakala.liste.RemoveRange(20, _yakala.liste.Count - 20);
            Yaz("yakala.json", _yakala);
            int sira = _yakala.liste.IndexOf(yeni); return sira < 0 ? 20 : sira;
        }

        public List<YakalaSkoru> YakalaSkorlari(int adet) => _yakala.liste.GetRange(0, Mathf.Min(adet, _yakala.liste.Count));

        /// <summary>Koşuları ve skorları siler, kişilerin parası ve eşyaları kalır.</summary>
        public void SkorlariSil()
        {
            string y = Path.Combine(_kok, "kosular");
            if (Directory.Exists(y)) Directory.Delete(y, true);
            _yakala.liste.Clear(); Yaz("yakala.json", _yakala);
        }
    }
}
