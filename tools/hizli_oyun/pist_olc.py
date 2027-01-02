"""Pist gerçek kayıtta siliniyor mu, titriyor mu: DENEME_PIST dökümünü ölçer. AR çiziminde değişiklik olunca çalıştırılır.

  AROBOT_DENEME_PIST=build/p19.txt bash tools/hizli_oyun/gizli_dene.sh kayit <tur klasörü> 170 <baş kare>
  python tools/hizli_oyun/pist_olc.py build/p19.txt ...
Pist dosyası yoksa oyun robotun kayıtta dolaştığı yolu pist yapar. "anlık" satırı tek karelik derinliğe güvenen eski kuraldır, aynı koşuda ölçülür.
Yanıp sönme: kesit ekrandayken gizlenip 3 sn içinde geri geliyor. Duvarın arkasında kalan pistin gizlenmesi hata değildir.
Geçme: 2 m içinde gizli %0,5'in, yanıp sönen kesit dakikada 10'un (237 kesitlik pistte) altında.
"""
import re, sys
import numpy as np
sys.stdout.reconfigure(encoding="utf-8")
kotu = 0
for ad in sys.argv[1:]:
    P = np.loadtxt(ad); grup = {}; yer = {len(P): P}
    for l in open(ad + ".dokum").read().split("\n"):
        p = l.split(" ")
        if p[0] == "#pist": q = np.array(p[1:], float).reshape(-1, 2); yer[len(q)] = q; continue
        if len(p) > 5 and len(p[4]) == len(p[5]) > 20: grup.setdefault(len(p[4]), []).append((float(p[0]), float(p[1]), float(p[2]), p[4], p[5]))
    for N, r in grup.items():
        P = yer.get(N, P)
        sn = r[-1][0] - r[0][0]
        if sn < 15: continue
        print(f"{ad}: pist {N * .05:.1f} m, {sn:.0f} sn, robot {sum(min(.6, np.hypot(b[1] - a[1], b[2] - a[2])) for a, b in zip(r, r[1:])):.0f} m gitti")
        for ad2, bit in (("anlık", 4), ("şimdi", 1)):
            top = giz = yt = yg = deg = delik = son = 0; on = None; kap = np.full(N, -99.0)
            for t, x, z, h, n in r:
                c = np.frombuffer(h.encode(), np.uint8).astype(int); g = c != 46; v = g & (((c - 97) & bit) > 0)
                top += g.sum(); giz += (g & ~v).sum()
                if len(P) == N: y = g & (np.hypot(P[:, 0] - x, P[:, 1] - z) < 2); yt += y.sum(); yg += (y & ~v).sum()
                delik += len(re.findall("1(?=0+1)", "".join("." if not a else str(int(b)) for a, b in zip(g, v))))
                if on is not None:
                    f = g & on[0] & (v != on[1]); deg += f.sum()
                    don = f & v; son += (don & (t - kap < 3)).sum(); kap[f & ~v] = t
                kap[~g] = -99.0; on = (g, v)
            y2 = 100 * yg / max(1, yt); d = son / sn * 60; dl = delik / len(r)
            print(f"   {ad2}: gizli %{100 * giz / max(1, top):.1f}" + (f", 2 m içinde %{y2:.1f}" if yt else "") + f", dakikada {deg / sn * 60:.0f} değişim, {d:.0f} yanıp sönme, kare başına {dl:.2f} delik")
            if bit == 1 and (y2 > .5 or d > 10): kotu += 1; print("   KALDI")
sys.exit(1 if kotu else 0)
