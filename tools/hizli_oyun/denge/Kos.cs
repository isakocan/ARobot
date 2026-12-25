// Oyun kurallarini Unity acmadan oynatir: 3 robot x 4 pist x 3 cizim x 3 oyuncu = 108 yaris
using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using UnityEngine; using HizliOyun;
static class Kos {
  static void Main(string[] a) {
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    if (a.Contains("akis")) { Akis.Kos(); return; }
    if (a.Contains("durus")) { Durus.Kos(); return; }
    if (a.Contains("duz")) { Deneme.DuzSina("."); return; }
    if (a.Contains("kesif")) {
      foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) foreach (var (ad, kose) in Deneme.Sekiller) {
        var yol = Deneme.CizTuru(kose, false); var (yer, yaw) = KesifOyuncusu.Baslangic(yol); var ro = new SanalRobot(tip, 1f); ro.Yerlestir(yer, yaw);
        var k = new Kesif(ro, new DonusTablosu()); var o = new KesifOyuncusu(yol); float t = 0f; const float dt = 1f/60f;
        for (; t < 200f && k.Durum != KesifDurumu.Hazir && k.Durum != KesifDurumu.Red; t += dt) { k.BuradanBasla(); k.Guncelle(dt, k.Durum == KesifDurumu.Surus ? o.Karar(ro) : default); }
        string s = $"{tip,-5} {ad,-12} {k.Durum} {k.Hata} {t:0} sn, yol {k.Boy:0.0} m";
        if (k.Pist != null) {
          var y = new YarisOyunu(k.Pist, ro, new DonusTablosu()); s += $" | pist {k.Pist.Boy:0.0} m, baslangic {y.Durum}"; var b = new DenemeOyuncusu(DenemeOyuncusu.Tip.Gaz); for (int i = 0; i < 200*60 && y.Durum != YarisDurumu.Bitti; i++) y.Guncelle(dt, b.Karar(y, dt));
          var y2 = new YarisOyunu(k.Pist, ro, new DonusTablosu(), new List<(Kosu, string)> { (y.Kayit, "Ahmet") }); s += $" | 1. yaris {y.Oyuncu.BitisSuresi:0.0} tamam {y.Tamamladi} kayit {y.Kayit.t.Count} | 2. baslangic {y2.Durum}"; var b2 = new DenemeOyuncusu(DenemeOyuncusu.Tip.Iyi); float sonFark = 0f;
          for (int i = 0; i < 200*60 && y2.Durum != YarisDurumu.Bitti; i++) { if (y2.Durum == YarisDurumu.Yaris) sonFark = y2.YakinFark().sn; y2.Guncelle(dt, b2.Karar(y2, dt)); }
          s += $" {y2.Oyuncu.BitisSuresi:0.0} sira {y2.Sira}/{y2.Herkes.Length + 1}, son fark {sonFark:0.0}, sure farki {y2.Oyuncu.BitisSuresi - y.Oyuncu.BitisSuresi:0.0}";
        }
        Console.WriteLine(s);
      }
      return; }
    bool ayr = a.Contains("ayrinti"); var fark = new List<float>(); 
    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) {
      var top = new Dictionary<DenemeOyuncusu.Tip,List<(float s,int sira,int c,float tf,int al)>>();
      foreach (var (ad, kose) in Deneme.Sekiller) {
        var sat = ad.PadRight(12) + tip.ToString().PadRight(8);
        for (int toh = 7; toh < 10; toh++) {
        var pist = PistCikarici.Cikar(Deneme.CizTuru(kose, false, toh), out _); if (pist == null) { Console.WriteLine("pist yok " + ad + toh); continue; }
        foreach (DenemeOyuncusu.Tip kim in Enum.GetValues(typeof(DenemeOyuncusu.Tip))) {
          var ro = new SanalRobot(tip, 1f, toh); ro.Yerlestir(pist.Orta[0], pist.YawS(0f));
          var y = new YarisOyunu(pist, ro, new DonusTablosu()); var o = new DenemeOyuncusu(kim); const float dt = 1f/60f;
          for (int k = 0; k < 200*60 && y.Durum != YarisDurumu.Bitti; k++) y.Guncelle(dt, o.Karar(y, dt));
          if (!top.ContainsKey(kim)) top[kim] = new List<(float,int,int,float,int)>();
          top[kim].Add((y.Saat, y.Sira, y.CarpmaSayisi, y.TahminiBitis(y.Rakipler[0]) - y.Saat, y.ToplananAltin));
          if (toh == 7) sat += $"| {kim} {y.Sira}. {y.Saat:0} t{y.TurSayisi} c{y.CarpmaSayisi} a{y.ToplananAltin} ({y.TahminiBitis(y.Rakipler[0]) - y.Saat:0.0}) ";
        } }
        if (ayr) Console.WriteLine(sat);
      }
      string S(DenemeOyuncusu.Tip k) { var l = top[k]; return $"{k}: sure {l.Average(q=>q.s):0.0} [{l.Min(q=>q.s):0}-{l.Max(q=>q.s):0}] sira1/2/3 {l.Count(q=>q.sira==1)}/{l.Count(q=>q.sira==2)}/{l.Count(q=>q.sira==3)} carpma {l.Average(q=>q.c):0.0} altin {l.Average(q=>q.al):0} turbo {l.Average(q=>q.tf):+0.0;-0.0}"; }
      Console.WriteLine($"{tip,-8} {S(DenemeOyuncusu.Tip.Gaz)}\n         {S(DenemeOyuncusu.Tip.Orta)}\n         {S(DenemeOyuncusu.Tip.Iyi)}");
      var g = top[DenemeOyuncusu.Tip.Gaz]; var i = top[DenemeOyuncusu.Tip.Iyi]; int kz = Enumerable.Range(0,g.Count).Count(n => i[n].s < g[n].s - 1f); Console.WriteLine($"         iyi, yalniz gazdan ort {g.Zip(i,(x,z)=>x.s-z.s).Average():+0.0;-0.0} sn hizli, {g.Count} yarisin {kz}'inde en az 1 sn onde");
    }
  } }

/// Kosul bozulunca ayni karede teker istegi sifir mi (2. belge, "guvenlik"). Once yurudugu dogrulanir.
class SahteKaynak : ISurusKaynagi {
  public SanalRobot R; public bool Bag = true, Isaret = true, Kapali; public Vector2 Istek;
  public bool Hazir => Bag; public string Durum => ""; public bool KonumVar => Isaret; public float KonumYasi => 0f; public Vector2 Konum => R.Konum; public float YawDerece => R.YawDerece; public float Hiz => R.Hiz;
  public bool OnKapali => Kapali; public int PozNo => R.PozNo; public List<IsaretYeri> Isaretler => R.Isaretler; public void KesifBasla() { }
  public void Teker(float l, float r) { Istek = new Vector2(l, r); R.Teker(l, r); } public void ElleTeker(float l, float r) => Teker(l, r); public string IsaretIpucu => ""; public void Durdur() => Teker(0f, 0f); public void Guncelle(float dt) => R.Guncelle(dt);
}
static class Durus {
  public static void Kos() {
    var yol = Deneme.CizTuru(Deneme.Sekiller[0].kose, false); var pist = PistCikarici.Cikar(yol, out _); int hata = 0;
    foreach (string oyun in new[] { "yaris", "kesif" }) foreach (string kosul in new[] { "gaz birakildi", "baglanti koptu", "isaret kayboldu", "on kapandi" }) {
      var k = new SahteKaynak { R = new SanalRobot(SanalRobot.Tip.Orta, 1f) }; var (yer, yaw) = KesifOyuncusu.Baslangic(yol); if (oyun == "yaris") k.R.Yerlestir(pist.Orta[0], pist.YawS(0f)); else k.R.Yerlestir(yer, yaw);
      var y = oyun == "yaris" ? new YarisOyunu(pist, k, new DonusTablosu()) : null; var f = oyun == "kesif" ? new Kesif(k, new DonusTablosu()) : null; var o = new KesifOyuncusu(yol);
      void Adim(bool gaz) { if (y != null) y.Guncelle(1f/60f, new Girdi { Gaz = gaz }); else { var g = o.Karar(k); g.Gaz = gaz; f.BuradanBasla(); f.Guncelle(1f/60f, g); } }
      bool geriDe = true; for (int i = 0; i < 360; i++) { Adim(true); bool basladi = y != null ? y.Durum == YarisDurumu.Yaris : f.Durum == KesifDurumu.Surus || f.Durum == KesifDurumu.Kapi; if (!basladi && k.Istek != Vector2.zero) geriDe = false; }
      var once = k.Istek; bool gazVar = true;
      switch (kosul) { case "gaz birakildi": gazVar = false; break; case "baglanti koptu": k.Bag = false; break; case "isaret kayboldu": k.Isaret = false; break; default: k.Kapali = true; break; }
      Adim(gazVar); var s = k.Istek; float ileri = (s.x + s.y) * 0.5f; bool iyi = once.magnitude > 0.1f && geriDe && (kosul == "on kapandi" ? ileri <= 0.001f : s == Vector2.zero); if (!iyi) hata++;
      Console.WriteLine($"{oyun} {kosul,-16} once {once.x:0.00} {once.y:0.00}, ayni karede {s.x:0.00} {s.y:0.00}, geri sayimda durdu {geriDe} -> {(iyi ? "TAMAM" : "HATA")}");
    }
    Console.WriteLine(hata == 0 ? "butun durus kosullari tamam" : hata + " HATA");
  }
}
