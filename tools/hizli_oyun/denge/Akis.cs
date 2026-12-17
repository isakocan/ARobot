using System; using System.Collections.Generic; using System.Linq; using UnityEngine; using HizliOyun;
/// Kameranin akiciligi: ekran karesi basina hiz ve donus sicramasi
static class Akis {
  static float P(List<float> l, float q) { var a = l.OrderBy(x => x).ToArray(); return a[(int)(q * (a.Length - 1))]; }
  public static void Kos() {
    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip))) foreach (bool yeni in new[] { false, true }) {
      var ks = new List<float>(); var dh = new List<float>(); var ds = new List<float>(); var yol = new List<float>(); var bur = new List<float>(); int ters = 0;
      foreach (var (ad, kose) in Deneme.Sekiller) {
        var p = PistCikarici.Cikar(Deneme.CizTuru(kose, false), out _); var ro = new SanalRobot(tip, 0.3f); ro.Yerlestir(p.Orta[0], p.YawS(0f));
        var y = new YarisOyunu(p, ro, new DonusTablosu()); var o = new DenemeOyuncusu(DenemeOyuncusu.Tip.Iyi); var g = new Goz();
        int no = -1; const float dt = 1f / 60f; Vector2 ek = ro.Konum; float ey = ro.YawDerece, eh = 0, ed = 0;
        for (int k = 0; k < 150 * 60 && y.Durum != YarisDurumu.Bitti; k++) {
          y.Guncelle(dt, o.Karar(y, dt)); if (ro.PozNo != no) { no = ro.PozNo; g.Poz(ro.Konum, ro.YawDerece); }
          g.Guncelle(dt, p, y.Oto.S, y.Oto.Yan); Vector2 kk = yeni ? g.Konum : ro.Konum; float yy = yeni ? g.Yaw : ro.YawDerece;
          if (y.Saat > 1f) {
            float h = (kk - ek).magnitude / dt, d = Mathf.DeltaAngle(ey, yy) / dt; ks.Add(Mathf.Abs(h - eh) * 1000f); ds.Add(Mathf.Abs(d - ed)); dh.Add(Mathf.Abs(d)); if (d * ed < 0 && Mathf.Abs(d - ed) > 6f) ters++; eh = h; ed = d;
            var q = p.Yer(y.Oto.S + .40f, y.Oto.Yan) - kk; yol.Add(Mathf.Abs(Mathf.DeltaAngle(yy, Mathf.Atan2(q.x, q.y) * Mathf.Rad2Deg))); bur.Add(Mathf.Abs(Mathf.DeltaAngle(yy, ro.YawDerece)));
          }
          ek = kk; ey = yy;
        } }
      Console.WriteLine($"{tip,-5} {(yeni ? "goz " : "ham ")} hiz sicramasi ort {ks.Average():0} p95 {P(ks, .95f):0} mm/sn | donus p95 {P(dh, .95f):0} en cok {dh.Max():0} der/sn | donus sicramasi ort {ds.Average():0.0} p95 {P(ds, .95f):0.0} | ters donme {ters} | yol ekranda yanda p95 {P(yol, .95f):0} der | bakis-burun p95 {P(bur, .95f):0} en cok {bur.Max():0}");
    } } }
