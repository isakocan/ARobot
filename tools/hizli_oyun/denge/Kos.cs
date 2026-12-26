// Oyun kurallarini Unity acmadan oynatir: 3 robot x 4 pist x 3 cizim x 3 oyuncu = 108 yaris
using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using UnityEngine; using HizliOyun;
static class Kos {
  static void Main(string[] a) {
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    if (a.Contains("akis")) { Akis.Kos(); return; }
    if (a.Contains("telefon")) { Telefon.Kos(); return; }
    if (a.Contains("durus")) { Durus.Kos(); return; }
    if (a.Contains("elle")) { Elle.Kos(); return; }
    if (a.Contains("serit")) { SeritSina.Kos(); return; }
    if (a.Contains("isaret")) { IsaretSina.Kos(); return; }
    if (a.Contains("duz")) { Deneme.DuzSina("."); return; }
    if (a.Contains("kesif")) {
      foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) foreach (var (ad, kose) in Deneme.Sekiller) {
        var yol = Deneme.CizTuru(kose, false); var (yer, yaw) = KesifOyuncusu.Baslangic(yol); var ro = new SanalRobot(tip, 1f); ro.Yerlestir(yer, yaw);
        var k = new Kesif(ro, new DonusTablosu()); var o = new KesifOyuncusu(yol); float t = 0f; const float dt = 1f/60f;
        for (; t < 200f && k.Durum != KesifDurumu.Hazir && k.Durum != KesifDurumu.Red; t += dt) { k.BuradanBasla(); k.Guncelle(dt, k.Durum == KesifDurumu.Surus ? o.Karar(ro, k) : default); }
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
    int kosTohum = int.TryParse(Environment.GetEnvironmentVariable("TOHUM"), out int kt) ? kt : 0;
    bool ayr = a.Contains("ayrinti"); var fark = new List<float>(); 
    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) {
      var top = new Dictionary<DenemeOyuncusu.Tip,List<(float s,int sira,int c,float tf,int al)>>();
      foreach (var (ad, kose) in Deneme.Sekiller) {
        var sat = ad.PadRight(12) + tip.ToString().PadRight(8);
        for (int toh = 7; toh < 10; toh++) {
        var pist = PistCikarici.Cikar(Deneme.CizTuru(kose, false, toh), out _); if (pist == null) { Console.WriteLine("pist yok " + ad + toh); continue; }
        foreach (DenemeOyuncusu.Tip kim in Enum.GetValues(typeof(DenemeOyuncusu.Tip))) {
          var ro = new SanalRobot(tip, 1f, toh); ro.Yerlestir(pist.Orta[0], pist.YawS(0f));
          var y = new YarisOyunu(pist, ro, new DonusTablosu(), null, toh * 31 + kosTohum); var o = new DenemeOyuncusu(kim); const float dt = 1f/60f;      // her cizimde ayri dizilis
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

/// Pist isarete cok yakin olamiyor mu: her pistte yolun cevresine tek tek ve ikiser isaret konur, bir de gercek pistler kendi isaretleriyle (gercek_pist_*.txt: P x z ve M x z satirlari).
static class IsaretSina {
  static float DarR(Pist p) { float r = 99f; for (int i = 0; i < p.N; i++) r = Mathf.Min(r, p.Yaricap[i]); return r; }
  public static void Kos() {
    foreach (var (ad, kose) in Deneme.Sekiller) {
      var yol = Deneme.CizTuru(kose, false); var p0 = PistCikarici.Cikar(yol, out _); if (p0 == null) continue;
      int say = 0, red = 0, ihlal = 0; float enAz = 99f, dar = 99f, dar0 = DarR(p0), boy = 0f; string h = "";
      for (int i = 0; i < p0.N; i += p0.N / 16) foreach (float d in new[] { -0.5f, -0.3f, -0.1f, 0.05f, 0.2f, 0.45f }) {
        var m = new List<Vector2> { p0.Orta[i] + p0.Normal[i] * d }; say++;
        var p = PistCikarici.Cikar(yol, out string hata, 0, m); if (p == null) { red++; h = hata; continue; }
        float u = PistCikarici.EnYakinIsaret(p.Duz != null ? p.Duz.Kol : p.Orta, m); enAz = Mathf.Min(enAz, u); if (u < Ayarlar.IsaretEnAz) ihlal++; dar = Mathf.Min(dar, DarR(p)); boy = Mathf.Max(boy, Mathf.Abs(p.Boy - p0.Boy));
      }
      Console.WriteLine($"{ad,-12} {say} isaret yeri, kabul {say - red}, ret {red} ({h}), kural disi {ihlal} | en yakin {enAz:0.00} m | en dar viraj {dar0:0.00} -> {dar:0.00} m | boy farki en cok {boy:0.0} m");
    }
    foreach (float uzun in new[] { 1.6f, 2.6f, 4f }) {
      var yol = Deneme.CizTuru(new[] { Vector2.zero, new Vector2(0f, uzun), new Vector2(0.15f, uzun), new Vector2(0.15f, 0f) }, false, 7);
      foreach (var (ad, m) in new[] { ("ucta 40 cm", new Vector2(0.05f, uzun + 0.4f)), ("ucta dayali", new Vector2(0f, uzun + 0.1f)), ("yanda 30 cm", new Vector2(-0.3f, uzun * 0.5f)), ("arkada", new Vector2(0f, -0.9f)) }) {
        var l = new List<Vector2> { m }; var p = PistCikarici.Cikar(yol, out string hata, 0, l);
        Console.WriteLine($"duz {uzun:0.0} m, isaret {ad,-12}: " + (p == null ? "RET " + hata : $"duz {p.Duz != null}, kol {p.Duz?.Uzun:0.00} m, isarete {(p.Duz != null ? PistCikarici.EnYakinIsaret(p.Duz.Kol, l) : PistCikarici.EnYakinIsaret(p.Orta, l)):0.00} m"));
      }
    }
    foreach (var d in System.IO.Directory.GetFiles(".", "gercek_pist_*.txt")) {
      var P = new List<Vector2>(); var M = new List<Vector2>();
      foreach (var s in System.IO.File.ReadAllLines(d)) { var q = s.Split(' '); (q[0] == "P" ? P : M).Add(new Vector2(float.Parse(q[1]), float.Parse(q[2]))); }
      for (int i = 0; i < 8; i++) P.Add(P[i]);
      var p0 = PistCikarici.Cikar(P, out string h0); var p = PistCikarici.Cikar(P, out string h, 0, M);
      Console.WriteLine($"{d}: once isarete {(p0 != null ? PistCikarici.EnYakinIsaret(p0.Orta, M).ToString("0.00") : h0)} m, simdi {(p != null ? $"{PistCikarici.EnYakinIsaret(p.Orta, M):0.00} m, boy {p0?.Boy:0.0} -> {p.Boy:0.0}, en dar {DarR(p):0.00}" : "RET " + h)}");
      if (p != null && p0 != null) { System.IO.File.WriteAllLines(d.Replace("gercek_pist_", "sonuc_"), p0.Orta.Select(q => $"A {q.x} {q.y}").Concat(p.Orta.Select(q => $"B {q.x} {q.y}")).Concat(M.Select(q => $"M {q.x} {q.y}"))); }
    }
  } }

/// Oval pistte cubuk bir yana sonuna kadar itilir, sonra birakilir: robotun gercek yeri istenen seritten ne kadar tasiyor (cm).
static class SeritSina {
  public static void Kos() {
    var ci = CultureInfo.InvariantCulture; const float dt = 1f / 60f;
    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) foreach (bool kalkis in new[] { true, false }) {
      var tasma = new List<float>(); var sure = new List<float>(); var araba = new List<float>();
      for (int toh = 1; toh <= 6; toh++) foreach (float yon in new[] { -1f, 1f }) {
        var pist = PistCikarici.Cikar(Deneme.CizTuru(Deneme.Sekiller[0].kose, false, toh), out _); if (pist == null) continue;
        var ro = new SanalRobot(tip, 0.3f, toh); ro.Yerlestir(pist.Orta[0], pist.YawS(0f)); var y = new YarisOyunu(pist, ro, new DonusTablosu());
        float bas = kalkis ? 0f : 6f, en = 0f, var_ = -1f, sap = 0f;
        for (float t = 0f; t < 60f && y.Saat < bas + 5f; t += dt) {
          bool it = y.Durum == YarisDurumu.Yaris && y.Saat >= bas && y.Saat < bas + 2f;
          y.Guncelle(dt, new Girdi { Gaz = true, Cubuk = it ? yon : 0f });
          if (y.Durum != YarisDurumu.Yaris || y.Saat < bas) continue;
          int i = pist.EnYakin(ro.GercekKonum); float yan = Vector2.Dot(ro.GercekKonum - pist.Orta[i], pist.Normal[i]) * yon;
          en = Mathf.Max(en, yan); if (var_ < 0f && yan > 0.12f) var_ = y.Saat - bas; sap = Mathf.Max(sap, Mathf.Abs(y.Oyuncu.D));
        }
        tasma.Add((en - Ayarlar.SeritEnCok) * 100f); sure.Add(var_); araba.Add(sap * 100f);
      }
      Console.WriteLine(string.Format(ci, "{0,-5} {1,-8} tasma ort {2:0.0} en cok {3:0.0} cm, serite varis {4:0.0} sn, araba en cok {5:0} cm yanda", tip, kalkis ? "kalkista" : "giderken", tasma.Average(), tasma.Max(), sure.Average(), araba.Max()));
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
      void Adim(bool gaz) { if (y != null) y.Guncelle(1f/60f, new Girdi { Gaz = gaz }); else { var g = o.Karar(k, f); g.Gaz = gaz; f.BuradanBasla(); f.Guncelle(1f/60f, g); } }
      bool geriDe = true; for (int i = 0; i < 360; i++) { Adim(true); bool basladi = y != null ? y.Durum == YarisDurumu.Yaris : f.Durum == KesifDurumu.Surus || f.Durum == KesifDurumu.Kapi; if (!basladi && k.Istek != Vector2.zero) geriDe = false; }
      var once = k.Istek; bool gazVar = true;
      switch (kosul) { case "gaz birakildi": gazVar = false; break; case "baglanti koptu": k.Bag = false; break; case "isaret kayboldu": k.Isaret = false; break; default: k.Kapali = true; break; }
      Adim(gazVar); var s = k.Istek; float ileri = (s.x + s.y) * 0.5f; bool iyi = once.magnitude > 0.1f && geriDe && (kosul == "on kapandi" ? ileri <= 0.001f : s == Vector2.zero); if (!iyi) hata++;
      Console.WriteLine($"{oyun} {kosul,-16} once {once.x:0.00} {once.y:0.00}, ayni karede {s.x:0.00} {s.y:0.00}, geri sayimda durdu {geriDe} -> {(iyi ? "TAMAM" : "HATA")}");
    }
    Console.WriteLine(hata == 0 ? "butun durus kosullari tamam" : hata + " HATA");
  }
}

/// 25 Ara telefon denemesi: kaydin gercek kesif yolundan pist (build/denge/yol.csv: "x z sn"), 42 cm yandan ve 49 derece yan bakarak baslayan yaris,
/// robotun istenenden fazla donmesi ve goruntu takilmasi. Cizgiden sapma, yerinde donus sayisi ve donus hizi yazilir.
class Takilan : ISurusKaynagi {
  public SanalRobot R; public bool Takil; float _t, _son; int _no; Vector2 _yer; float _yaw; public bool Dur;
  public bool Hazir => true; public string Durum => ""; public bool KonumVar => true; public float KonumYasi => 0f; public Vector2 Konum => _yer; public float YawDerece => _yaw; public float Hiz => R.Hiz;
  public bool OnKapali => false; public int PozNo => _no; public List<IsaretYeri> Isaretler => R.Isaretler; public void KesifBasla() { }
  public void Teker(float l, float r) { if (Dur) KorSurus.Uygula(_t - _son, ref l, ref r); R.Teker(l, r); } public void ElleTeker(float l, float r) => Teker(l, r); public string IsaretIpucu => ""; public void Durdur() => R.Teker(0f, 0f);
  public void Guncelle(float dt) { _t += dt; int o = R.PozNo; R.Guncelle(dt); if (Takil && _t % 6f > 5f) return; if (o != R.PozNo || _no == 0) { _no++; _yer = R.Konum; _yaw = R.YawDerece; _son = _t; } }
}
static class Telefon {
  public static void Kos() {
    var pistler = new List<(string, Pist)>();
    if (System.IO.File.Exists("yol.csv")) {
      var yol = System.IO.File.ReadAllLines("yol.csv").Select(l => l.Split(' ')).Select(q => new Vector2(float.Parse(q[0]), float.Parse(q[1]))).ToList();
      int bas = 0; Pist p = null; string h = "";
      for (; bas < yol.Count - 20 && p == null; bas += 10) p = PistCikarici.Cikar(yol.GetRange(bas, yol.Count - bas), out h);      // kapinin yeri kayitta yok, kapanan ilk baslangic
      Console.WriteLine(p == null ? "gercek yol: " + h : $"gercek yol: bas {bas}, boy {p.Boy:0.0} m, duz {p.Duz != null}, en dar {p.Yaricap.Min():0.00} m");
      if (p != null) { pistler.Add(("gercek", p)); System.IO.File.WriteAllLines("yol_pist.csv", p.Orta.Select(q => $"{q.x} {q.y}")); }
    }
    foreach (var (ad, kose) in Deneme.Sekiller) { var p = PistCikarici.Cikar(Deneme.CizTuru(kose, false), out _); if (p != null && p.Duz == null) { pistler.Add((ad, p)); Console.WriteLine($"{ad}: boy {p.Boy:0.0} m, en dar {p.Yaricap.Min():0.00} m"); } }
    foreach (var (ad, p) in pistler) foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) foreach (bool takil in new[] { false, true }) {
      var n = p.Normal[0]; var r = new SanalRobot(tip); r.Yerlestir(p.Orta[0] + n * 0.42f, p.YawS(0f) + 49f); var k = new Takilan { R = r, Takil = takil, Dur = true };
      k.Guncelle(1f/60f); var oto = new OtoPilot(p, new DonusTablosu()); oto.Basla(k.Konum, k.YawDerece); int no = -1; float sonT = 0f, katil = -1f; var sap = new List<float>(); var don = new List<float>(); int yer = 0; bool y0 = false; float oy = r.YawDerece;
      float t = 0f; for (; t < 120f && oto.S < p.Boy * 2f; t += 1f/60f) {
        k.Guncelle(1f/60f); if (k.PozNo != no) { no = k.PozNo; oto.Tablo.Izle(t, k.YawDerece, oto.Donus); oto.Guncelle(k.Konum, k.YawDerece, Ayarlar.HizNormal, 0f, t - sonT); sonT = t; if (oto.YerindeDonuyor && !y0) yer++; y0 = oto.YerindeDonuyor; don.Add(Mathf.Abs(oto.Donus)); }
        k.Teker(oto.Sol, oto.Sag); float e = Vector2.Distance(r.GercekKonum, p.Orta[p.EnYakin(r.GercekKonum)]); if (katil < 0f && e < 0.12f) katil = t; if (katil >= 0f && t > katil + 1f) sap.Add(e);
      }
      sap.Sort(); Console.WriteLine(sap.Count == 0 ? $"{ad,-11} {tip,-4} KATILAMADI" : $"{ad,-11} {tip,-4} {(takil ? "takilan" : "duzgun "),-7} katilma {katil:0.0} sn | sapma ort {sap.Average()*100:0} p95 {sap[(int)(sap.Count*.95f)]*100:0} en cok {sap[^1]*100:0} cm | yerinde donus {yer} | 2 tur {t:0} sn | kazanc {oto.Tablo.Kazanc:0.00}");
    }
  }
}

/// Kesifte elle surmenin kolayligi: insan ekrani gec gorur (0,3 sn), cubugu ya birakir ya sonuna kadar iter. 25 Ara kaydinda birakinca 20-44 derece daha donmustu.
static class Elle {
  static Kesif Basla(ISurusKaynagi r) { var k = new Kesif(r, new DonusTablosu()); for (int i = 0; i < 400 && k.Durum != KesifDurumu.Surus; i++) { k.BuradanBasla(); k.Guncelle(1f/60f, default); } return k; }
  public static void Kos() {
    const float dt = 1f/60f;
    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) {
      var r = new SanalRobot(tip); r.Yerlestir(Vector2.zero, 0f); var k = Basla(r); var fazla = new List<float>(); var kay = new List<float>();
      for (int tur = 0; tur < 8; tur++) {
        float c = tur % 2 == 0 ? 1f : -1f; for (int i = 0; i < 48; i++) k.Guncelle(dt, new Girdi { Gaz = true, Cubuk = c });
        float y0 = k.YonVar ? k.Yon : r.YawDerece; for (int i = 0; i < 54; i++) k.Guncelle(dt, new Girdi { Gaz = true }); fazla.Add(Mathf.DeltaAngle(y0, r.YawDerece) * c);
        float y1 = r.YawDerece; for (int i = 0; i < 90; i++) k.Guncelle(dt, new Girdi { Gaz = true }); kay.Add(Mathf.Abs(Mathf.DeltaAngle(y1, r.YawDerece)));
      }
      Console.WriteLine($"{tip,-5} birakinca fazla donme ort {fazla.Average():0} en cok {fazla.Max():0} derece, sonra 1,5 sn'de kayma {kay.Average():0.0}");
      foreach (var (ad, kose) in Deneme.Sekiller) {
        var yol = Deneme.CizTuru(kose, false); var (yer, yaw) = KesifOyuncusu.Baslangic(yol); r = new SanalRobot(tip); r.Yerlestir(yer, yaw); k = Basla(r); var o = new KesifOyuncusu(yol);
        var gec = new Queue<float>(); float cu = 0f, sonYon = 0f, t = 0f; int ters = 0, red = 0; var sap = new List<float>(); string son = "";
        for (; t < 200f && k.Durum != KesifDurumu.Hazir; t += dt) {
          if (k.Durum == KesifDurumu.Red) { red++; son = k.Hata; break; }
          if (k.Hata != son) { son = k.Hata; if (son != "") red++; }
          gec.Enqueue(o.Karar(r, k).Cubuk); float a = gec.Count > 18 ? gec.Dequeue() : 0f;
          cu = Mathf.Abs(a) > (cu == 0f ? 0.45f : 0.15f) ? Mathf.Sign(a) : 0f;      // 16 dereceden cok kayinca iter, 5 derecede birakir
          if (cu != 0f) { if (sonYon != 0f && cu != sonYon) ters++; sonYon = cu; }
          k.Guncelle(dt, new Girdi { Gaz = true, Cubuk = cu }); sap.Add(yol.Min(q => Vector2.Distance(q, r.GercekKonum)));
        }
        sap.Sort(); Console.WriteLine($"      {ad,-12} {k.Durum,-6} {t:0} sn, ters cevirme {ters}, cizmek istedigi yoldan sapma ort {sap.Average()*100:0} p95 {sap[(int)(sap.Count*.95f)]*100:0} cm, olmadi {red} {son}, pist {(k.Pist?.Boy ?? 0f):0.0} m");
      }
    }
  }
}
