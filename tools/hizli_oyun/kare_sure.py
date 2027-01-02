"""Telefonun (ya da PC'nin) gerçek oyundaki kare süresi, ekran ekran.
    python tools/hizli_oyun/kare_sure.py <kayıt klasörü> [<kayıt klasörü> ...]
Kayıt klasöründe olaylar.jsonl olmalı (oyun her turda kendisi yazar). Ölçü: docs/hizli-oyun/7-seviye-atlama-plani.md bölüm 3."""
import collections
import json
import os
import sys


def oku(klasor):
    ekran, cihaz, sure, gpu = "?", "", collections.defaultdict(list), collections.defaultdict(list)
    with open(os.path.join(klasor, "olaylar.jsonl"), encoding="utf-8", errors="replace") as f:
        for satir in f:
            try:
                o = json.loads(satir)
            except ValueError:      # oyun kapanırken yarım kalan son satır
                continue
            tur = o.get("olay")
            if tur == "basla":
                cihaz = o.get("cihaz", "")
            elif tur == "ekran":
                ekran = o.get("ad", "?")
            elif tur == "kare" and "dt" in o:
                sure[ekran].append(o["dt"])
                if o.get("gpu", 0) > 0:
                    gpu[ekran].append(o["gpu"])
    return cihaz, sure, gpu


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    for klasor in sys.argv[1:]:
        cihaz, sure, gpu = oku(klasor)
        print(f"{os.path.basename(os.path.normpath(klasor))}  {cihaz}")
        for ekran, v in sorted(sure.items(), key=lambda x: -len(x[1])):
            if len(v) < 30:
                continue
            v.sort()
            n = len(v)
            ek = ""
            g = sorted(gpu.get(ekran, []))
            if g:
                gn = len(g)
                ek = f"  gpu ortanca {g[gn // 2]:5.1f}  gpu %90 {g[int(gn * .9)]:5.1f}"
            print(f"  {ekran:<9} {n:6d} kare  ortanca {v[n // 2]:5.1f} ms  en kötü %10 {v[int(n * .9)]:5.1f}  en kötü %1 {v[int(n * .99)]:5.1f}{ek}")


if __name__ == "__main__":
    main()
