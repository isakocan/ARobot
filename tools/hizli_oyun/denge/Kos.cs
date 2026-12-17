// Oyun kurallarini Unity acmadan oynatir: 3 robot x 4 pist x 3 cizim x 3 oyuncu = 108 yaris
using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using UnityEngine; using HizliOyun;
static class Kos {
  static void Main(string[] a) {
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    if (a.Contains("akis")) { Akis.Kos(); return; }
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
