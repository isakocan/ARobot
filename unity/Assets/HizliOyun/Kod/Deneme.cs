using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Robotsuz sınamalar: insan gibi çizilmiş dört pist ve hızlandırılmış sürüş ölçümü.</summary>
    public static class Deneme
    {
        public static readonly (string ad, Vector2[] kose)[] Sekiller =
        {
            ("dikdortgen", K(0, 0, 0, 1.8f, 2.4f, 1.8f, 2.4f, 0)),
            ("L odasi", K(0, 0, 0, 2.6f, 1.1f, 2.6f, 1.1f, 1.3f, 2.7f, 1.3f, 2.7f, 0)),
            ("dar koridor", K(0, 0, 0, 3.4f, 0.9f, 3.4f, 0.9f, 0)),
            ("fasulye", K(0, 0, -0.2f, 1.4f, 0.7f, 2.4f, 1.8f, 2.1f, 1.5f, 1.2f, 2.2f, 0.2f, 1.1f, -0.5f)),
        };

        static Vector2[] K(params float[] s)
        {
            var v = new Vector2[s.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector2(s[2 * i], s[2 * i + 1]);
            return v;
        }

        /// <summary>İnsan gibi çizme: köşeden köşeye git, köşede ya dur ya yuvarla, salınım ve gürültü ekle.</summary>
        public static List<Vector2> CizTuru(Vector2[] kose, bool durarak, int tohum = 7)
        {
            var r = new System.Random(tohum); var y = new List<Vector2>();
            for (int i = 0; i < kose.Length; i++)
            {
                Vector2 a = kose[i], b = kose[(i + 1) % kose.Length];
                int n = (int)(Vector2.Distance(a, b) / 0.02f);
                for (int k = 0; k < n; k++) y.Add(Vector2.Lerp(a, b, k / (n - 1f)));
                if (durarak) for (int k = 0; k < 12; k++) y.Add(b);
            }
            int m = y.Count;
            if (!durarak)
            {
                var d = new List<Vector2>();
                for (int i = 0; i < m; i++)
                {
                    var t = Vector2.zero;
                    for (int k = -12; k <= 12; k++) t += y[(i + k + m) % m];
                    d.Add(t / 25f);
                }
                y = d;
            }
            for (int i = 0; i < m; i++) y[i] += new Vector2(Mathf.Sin(i / 31f), Mathf.Cos(i / 43f)) * 0.03f + new Vector2(G(r), G(r)) * 0.015f;
            return y;
        }

        static float G(System.Random r) => (float)(Math.Sqrt(-2.0 * Math.Log(1.0 - r.NextDouble())) * Math.Cos(2.0 * Math.PI * r.NextDouble()));

        /// <summary>Dört şekil × iki çizim × üç robot, üçer tur. Beklemeden hesaplar, olc.csv yazar.</summary>
        public static void Olc(string klasor)
        {
            Directory.CreateDirectory(klasor);
            var c = new StringBuilder("sekil,cizim,boy_m,en_dar_m,tahmini_tur_sn,robot,tur1,tur2,tur3,hata_ort_cm,hata_p95_cm,yoldan_en_cok_cm\n");
            var tr = CultureInfo.InvariantCulture;
            foreach (var (ad, kose) in Sekiller)
                foreach (bool dur in new[] { true, false })
                {
                    var pist = PistCikarici.Cikar(CizTuru(kose, dur), out string hata);
                    if (pist == null) { c.Append(ad).Append(",PIST YOK: ").Append(hata).Append('\n'); continue; }
                    foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip)))
                    {
                        var (tur, sapma, uzak) = Sur(pist, tip);
                        sapma.Sort();
                        float ort = 0f; foreach (float s in sapma) ort += s;
                        c.AppendFormat(tr, "{0},{1},{2:0.0},{3:0.00},{4:0.0},{5},{6},{7:0.0},{8:0.0},{9:0.0}\n", ad, dur ? "durakli" : "akici", pist.Boy, Mathf.Min(pist.Yaricap),
                            pist.TahminiTur(Ayarlar.HizNormal), tip, string.Join(",", tur.ConvertAll(t => t.ToString("0.0", tr))), ort / sapma.Count * 100f, sapma[(int)(sapma.Count * 0.95f)] * 100f, uzak * 100f);
                    }
                }
            File.WriteAllText(Path.Combine(klasor, "olc.csv"), c.ToString(), new UTF8Encoding(false));
            Debug.Log("[HizliOyun] olc.csv yazildi");
        }

        /// <summary>Dört pist × üç robot × üç oyuncu tipi, baştan sona yarış. denge.csv yazar.</summary>
        public static void Denge(string klasor)
        {
            Directory.CreateDirectory(klasor);
            var tr = CultureInfo.InvariantCulture;
            var c = new StringBuilder("sekil,robot,oyuncu,tur,sure,sira,turbo_fark,fistik_fark,altin,carpma,verim,yoldan_en_cok_cm\n");
            foreach (var (ad, kose) in Sekiller)
            {
                var pist = PistCikarici.Cikar(CizTuru(kose, false), out _);
                foreach (SanalRobot.Tip tip in Enum.GetValues(typeof(SanalRobot.Tip)))
                    foreach (DenemeOyuncusu.Tip kim in Enum.GetValues(typeof(DenemeOyuncusu.Tip)))
                    {
                        var ro = new SanalRobot(tip); ro.Yerlestir(pist.Orta[0], pist.YawS(0f));
                        var y = new YarisOyunu(pist, ro, new DonusTablosu());
                        var o = new DenemeOyuncusu(kim);
                        const float dt = 1f / 60f; float uzak = 0f;
                        for (int k = 0; k < 200 * 60 && y.Durum != YarisDurumu.Bitti; k++) { y.Guncelle(dt, o.Karar(y, dt)); if (k % 6 == 0) uzak = Mathf.Max(uzak, Vector2.Distance(ro.GercekKonum, pist.Orta[pist.EnYakin(ro.GercekKonum)])); }
                        c.AppendFormat(tr, "{0},{1},{2},{3},{4:0.0},{5},{6:0.0},{7:0.0},{8},{9},{10:0.00},{11:0}\n", ad, tip, kim, y.TurSayisi, y.Saat, y.Sira,
                            y.TahminiBitis(y.Rakipler[0]) - y.Saat, y.TahminiBitis(y.Rakipler[1]) - y.Saat, y.ToplananAltin, y.CarpmaSayisi, y.Verim, uzak * 100f);
                    }
            }
            File.WriteAllText(Path.Combine(klasor, "denge.csv"), c.ToString(), new UTF8Encoding(false));
            Debug.Log("[HizliOyun] denge.csv yazildi");
        }

        static (List<float> tur, List<float> sapma, float uzak) Sur(Pist p, SanalRobot.Tip tip)
        {
            const float dt = 1f / 60f;
            var ro = new SanalRobot(tip); ro.Yerlestir(p.Orta[0], p.YawS(0f));
            var oto = new OtoPilot(p, new DonusTablosu()); oto.Basla(ro.Konum);
            var tur = new List<float>(); var sapma = new List<float>();
            int no = -1; float son = 0f, uzak = 0f;
            for (int k = 0; k * dt < 400f && tur.Count < 3; k++)
            {
                float t = k * dt, serit = 0.14f * Mathf.Sin(t * 0.5f);
                if (ro.PozNo != no)
                {
                    no = ro.PozNo;
                    oto.Guncelle(ro.Konum, ro.YawDerece, Ayarlar.HizNormal, serit, 1f / 15f);
                    ro.Teker(oto.Sol, oto.Sag);
                    sapma.Add(Mathf.Abs(oto.Yan - serit));
                    uzak = Mathf.Max(uzak, Vector2.Distance(ro.GercekKonum, p.Orta[p.EnYakin(ro.GercekKonum)]));
                    if (oto.S >= (tur.Count + 1) * p.Boy) { tur.Add(t - son); son = t; }
                }
                ro.Guncelle(dt);
            }
            while (tur.Count < 3) tur.Add(-1f);   // −1: turu bitiremedi
            return (tur, sapma, uzak);
        }
    }
}
