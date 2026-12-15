"""Telefondaki tur gunluklerini bilgisayara ceker ve her turun kisa ozetini yazar.

Oyun her turda gunlugu kendiliginden tutar (video yok, tur basina birkac MB). Telefonu USB ile bagla, sonra:
  python tools/kayit_cek.py              yeni turlari veri_setleri/turlar icine ceker, ozetler
  python tools/kayit_cek.py --ozet 5     cekmeden bilgisayardaki son 5 turu ozetler
Telefondan hicbir sey silmez (oyun en son 40 turu saklar).
"""
import argparse, json, os, shutil, subprocess, sys
PAKET = "com.bitirme.stillhouse"
UZAK = f"/sdcard/Android/data/{PAKET}/files/turlar"
UNITY_ADB = r"C:\Program Files\Unity\Hub\Editor\6000.3.26f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"


def kok():
    d = os.path.dirname(os.path.abspath(__file__))
    while d != os.path.dirname(d):
        if os.path.isdir(os.path.join(d, "veri_setleri")): return os.path.join(d, "veri_setleri", "turlar")
        d = os.path.dirname(d)
    sys.exit("veri_setleri klasoru bulunamadi")


def olaylar(klasor):
    r = []
    yol = os.path.join(klasor, "olaylar.jsonl")
    if not os.path.exists(yol): return r
    for s in open(yol, encoding="utf-8", errors="replace"):
        try: r.append(json.loads(s))
        except ValueError: pass
    return r


def ozetle(klasor):
    o = olaylar(klasor)
    if not o: print(f"{os.path.basename(klasor)}: gunluk bos"); return
    al = lambda ad: [x for x in o if x.get("olay") == ad]
    b, oz = (al("basla") or [{}])[0], (al("ozet") or [{}])[-1]
    sure = max((x.get("t", 0) for x in o if isinstance(x.get("t"), (int, float))), default=0)
    print(f"\n== {os.path.basename(klasor)}  {b.get('cihaz', '')}  {b.get('mod', '')} seviye {b.get('seviye', '?')} {b.get('yaratik', '')}  {sure / 60:.1f} dk")
    if oz: print(f"   kare suresi medyan {oz['kareMedyanMs']} / p95 {oz['kareP95Ms']} / en uzun {oz['kareEnUzunMs']} ms, 50 ms ustu takilma {oz['takilma50']}")
    bos = al("goruntu_boslugu")
    if oz or bos: print(f"   goruntu boslugu: 150 ms ustu {len(bos)}, 300 ms ustu {sum(x['sure_ms'] > 300 for x in bos)}")
    for x in sorted(bos, key=lambda x: -x["sure_ms"])[:3]: print(f"     {x['t']:.0f}. sn {x['sure_ms']} ms, sinyal {x['dbm']} dBm, gidis-gelis {x['rtt']} ms, oyun karesi {x['kareMs']} ms")
    print(f"   konum sicramasi {len(al('poz_sicrama'))}, uyari ve hata {len(al('hata'))}, en yuksek telefon isi durumu {max((x['isiDurumu'] for x in al('telefon')), default='-')}")
    for x in al("hata")[:3]: print("     ", x.get("mesaj", "")[:140])
    for x in al("oyun"): print(f"   {x['t']:6.0f} sn  {x['ne']}")


def cek(hedef):
    adb = shutil.which("adb") or UNITY_ADB
    calis = lambda *a: subprocess.run([adb, *a], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if "\tdevice" not in calis("devices").stdout: sys.exit("Telefon gorunmuyor: USB kablosu ve USB hata ayiklama izni acik mi?")
    liste = [x.strip() for x in calis("shell", "ls", UZAK).stdout.split() if x.strip().startswith("20")]
    yeni = []
    for t in liste:
        ad = os.path.join(hedef, "telefon_" + t)
        if os.path.isdir(ad): continue
        gecici = ad + ".yarim"
        shutil.rmtree(gecici, ignore_errors=True)
        s = calis("pull", f"{UZAK}/{t}", gecici)
        if s.returncode: print("cekilemedi:", t, s.stderr.strip()[-200:]); continue
        os.rename(gecici, ad); yeni.append(ad)
    print(f"telefonda {len(liste)} tur, {len(yeni)} yeni tur cekildi -> {hedef}")
    return yeni


if __name__ == "__main__":
    p = argparse.ArgumentParser(); p.add_argument("--ozet", type=int, default=0); p.add_argument("--klasor"); a = p.parse_args()
    if a.klasor: ozetle(a.klasor); sys.exit()
    hedef = kok(); os.makedirs(hedef, exist_ok=True)
    if a.ozet:
        hepsi = [d for d in os.listdir(hedef) if os.path.isdir(os.path.join(hedef, d))]
        hepsi.sort(key=lambda d: d.replace("telefon_", ""))
        for t in hepsi[-a.ozet:]: ozetle(os.path.join(hedef, t))
    else:
        for t in cek(hedef): ozetle(t)
