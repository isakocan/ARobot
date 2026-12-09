"""Simülasyon kayıtlarını analiz eder: MiDaS derinlik hatası ve örtme kurallarının gerçek örtmeyle kıyası.

Girdi (sunucu.py yazar): cikti/<senaryo>/meta.json, cikti/<senaryo>/kareler/NNNN_{rgb,sahne_z,sahne_kim,sanal_rgba,sanal_z,sanal_kim}.bin
- rgb: tarayıcının kamera görüntüsü (JPEG). Theta'ya benzesin diye bulanıklık + gürültü + JPEG 70 uygulanır.
- *_z: kamera derinliği (mm, uint16), *_kim: nesne kimliği (uint8). Render hedefinden okundukları için ters satır.

Kurallar (hareketli_nesne ile aynı kod):
- Hat: MiDaS 0,24-0,84 m zemine oturtulur (0,8/0,2 süzgeç), y > 9 cm ve 10 cm pay (2.4 kuralı).
- Sıralama, piksel: zemin doğrusu cetveli (0,25-2,2 m), piksel yaratıktan %10 açıkça öndeyse örter.
- Sıralama, bütün: aynı kural, 3 kare >%50 gizlenirse 0,33 sn'de kaybolur, 3 kare <%20 olunca belirir.
- Yol 1 (yol1.py): JBU + taşınan EMA + histerezis.
- Harita (harita.py): zemin ayağından kurulan yükseklik haritası, sınır şeridinde ve bilinmeyen yerde Yol 1.
Gerçek: sahne derinliği < sanal derinlik olan sanal pikseller gizlidir.

Çıktı: cikti/<senaryo>/sonuc.json, cikti/<senaryo>/sim_karsilastirma.mp4

    <venv>/bin/python tools/sim_ortme/analiz.py [ilk|donbak]
"""
import json
import os
import subprocess
import sys

import cv2
import numpy as np

BURASI = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURASI, "..", ".."))
sys.path.insert(0, os.path.join(KOK, "tools", "hareketli_nesne"))
import hat  # noqa: E402
import yaratik as Y  # noqa: E402
import ortme_sirali as O  # noqa: E402
import yol1  # noqa: E402
import harita as HR  # noqa: E402

SENARYO = sys.argv[1] if len(sys.argv) > 1 else "ilk"
CIKTI = os.path.join(BURASI, "cikti", SENARYO)
KARELER = os.path.join(CIKTI, "kareler")
PW, PH = hat.PW, hat.PH
PAY = 0.10
ESIK = 0.10  # kare sayımı: nesne piksellerinin %10'undan fazlası yanlışsa
NESNE = {1: "Yaratık", 2: "Küp 1 (sandık önünde)", 3: "Küp 2 (açık alanda)"}
KURALLAR = ["Hat kuralı", "Sıralama, piksel", "Sıralama, bütün", "Yol 1", "Harita"]
BANTLAR = [("0-1", 0.25, 1.0), ("1-2", 1.0, 2.0), ("2-3", 2.0, 3.0)]


def oku(i, tur):
    b = open(os.path.join(KARELER, f"{i:04d}_{tur}.bin"), "rb").read()
    if tur == "rgb":
        return cv2.imdecode(np.frombuffer(b, np.uint8), cv2.IMREAD_COLOR)
    if tur.endswith("_z"):
        z = np.frombuffer(b, "<u2").reshape(PH, PW)[::-1].astype(np.float32) / 1000.0
        return np.where(z > 0, z, np.inf).astype(np.float32)
    if tur.endswith("_kim"):
        return np.frombuffer(b, np.uint8).reshape(PH, PW)[::-1].copy()
    return np.frombuffer(b, np.uint8).reshape(PH, PW, 4)[::-1].copy()  # sanal_rgba


def theta_gibi(bgr, rs):
    b = cv2.GaussianBlur(bgr, (0, 0), 1.0).astype(np.float32) + rs.normal(0, 3.0, bgr.shape)
    ok, j = cv2.imencode(".jpg", np.clip(b, 0, 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 70])
    return cv2.imdecode(j, cv2.IMREAD_COLOR)


def bindir(front, rgba, vis):
    a = (rgba[..., 3:4].astype(np.float32) / 255.0) * vis[..., None]
    renk = rgba[..., :3][..., ::-1].astype(np.float32)
    return np.clip(front * (1 - a) + renk * a, 0, 255).astype(np.uint8)


def renkli_derinlik(z, kontur):
    """0,25–4 m arası derinliği renklendirir (yakın sıcak, uzak soğuk), sanal nesnelerin dış hattını beyaz çizer."""
    zz = np.clip(np.nan_to_num(z, nan=4.0, posinf=4.0), 0.25, 4.0)
    u = (255 * (1 - (np.log(zz) - np.log(0.25)) / (np.log(4.0) - np.log(0.25)))).astype(np.uint8)
    r = cv2.applyColorMap(u, cv2.COLORMAP_TURBO)
    cs, _ = cv2.findContours(kontur.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cv2.drawContours(r, cs, -1, (255, 255, 255), 1)
    return r


ESYALAR_EK = {"esya": [(-0.2, 0.925, 1.6, 0.75, 0)], "acik": [(-0.2, 0.925, 1.6, 0.75, 0)]}
KUS_SINIR = {"esya": (-2.0, 2.6, -0.4, 3.2), "acik": (-1.6, 2.8, -1.0, 3.0)}  # kuşbakışı pencere (x0, x1, z0, z1), yoksa varsayılan
ESYALAR = [(1.5, 0.9, 0.6, 0.45, 0), (0, -2.5, 1.8, 1.0, 0), (1.3, -2.25, 0.55, 0.5, 0), (1.95, -2.1, 0.34, 0.34, 0),
           (-2.3, -0.4, 0.75, 1.3, 0.35), (3.0, 0.6, 0.95, 0.7, -0.5), (-2.4, -4.2, 1.2, 0.5, 0)]  # sahne.js engelleri (x, z, en, derinlik, dönüş)


def kusbakisi(hr, poz, pw, ph, x0=-1.0, x1=3.6, z0=-1.0, z1=3.0):
    """Haritanın robot çevresindeki kısmı, gerçek eşya hatları, robot ve yaratık."""
    r = hr.resim(1)
    j0, j1 = int((x0 - HR.X0) / HR.HUCRE), int((x1 - HR.X0) / HR.HUCRE)
    i0, i1 = int((z0 - HR.Z0) / HR.HUCRE), int((z1 - HR.Z0) / HR.HUCRE)
    k = min(pw / (j1 - j0), ph / (i1 - i0))
    img = cv2.resize(r[i0:i1, j0:j1], (int((j1 - j0) * k), int((i1 - i0) * k)), interpolation=cv2.INTER_NEAREST)
    pk = lambda x, z: (int((x - x0) / HR.HUCRE * k), int((z - z0) / HR.HUCRE * k))
    for x, z, w, d, ry in ESYALAR + ESYALAR_EK.get(SENARYO, []):
        c, s_ = np.cos(ry), np.sin(ry)
        kos = [(x + c * a + s_ * b, z - s_ * a + c * b) for a, b in [(-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2)]]
        cv2.polylines(img, [np.array([pk(*q) for q in kos], np.int32)], True, (235, 235, 235), 1, cv2.LINE_AA)
    rb, ya = poz["robot"], poz["yaratik"]
    cv2.circle(img, pk(ya["x"], ya["z"]), 4, (180, 120, 255), -1, cv2.LINE_AA)
    if "kedi" in poz:  # hareketli gerçek eşya
        cv2.circle(img, pk(poz["kedi"]["x"], poz["kedi"]["z"]), 4, (60, 140, 240), -1, cv2.LINE_AA)
    p = pk(rb["x"], rb["z"])
    cv2.circle(img, p, 5, (40, 210, 250), -1, cv2.LINE_AA)
    cv2.line(img, p, (int(p[0] - 14 * np.sin(rb["th"])), int(p[1] - 14 * np.cos(rb["th"]))), (40, 210, 250), 2, cv2.LINE_AA)
    out = np.full((ph, pw, 3), (24, 22, 21), np.uint8)
    out[:img.shape[0], :img.shape[1]] = img
    return out


def main():
    meta = json.load(open(os.path.join(CIKTI, "meta.json")))
    N = meta["N"]
    assert (meta["W"], meta["H"]) == (PW, PH)
    kim_ad = {v: k for k, v in meta["KIM"].items()}
    midas = hat.Midas()
    rs = np.random.default_rng(0)
    prev_ab = None
    butun = {k: O.Butun() for k in NESNE}
    poz = (float(os.environ.get("POZ_CM", 0)) / 100, float(os.environ.get("POZ_DER", 0)))
    y1 = yol1.Yol1(poz_gurultu=poz, duzelt=lambda z: HR.ayak_duzelt(z, ayak_carpan=1.0, sadece_uzat=True, menzil=4.0, yay=True))
    hr = HR.Harita(t0=0.3, temizle_n=3)
    onceki_vis, onceki_vk = None, None
    titreme = {r: [] for r in ["Gerçek"] + KURALLAR}
    sayac = {k: {"cizilen_kare": 0, "gercek_gizli_kare": 0, "kurallar": {r: dict(yanlis_gizli_kare=0, kacan_kare=0, _yg=[], _kc=[]) for r in KURALLAR}} for k in NESNE}
    derin = {}
    seri = []

    from olc_ve_ciz import Yazici, font  # noqa: E402
    s = 0.6
    pw, ph = int(PW * s), int(PH * s)
    OW, OH = 8 + 4 * (pw + 8), 44 + 2 * (ph + 8) + 26
    ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24", "-s", f"{OW}x{OH}", "-r", "15",
                           "-i", "-", "-c:v", "libx264", "-preset", "slow", "-crf", "23", "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                           os.path.join(CIKTI, "sim_karsilastirma.mp4")], stdin=subprocess.PIPE)

    for i in range(N):
        front = theta_gibi(oku(i, "rgb"), rs)
        sz, sk = oku(i, "sahne_z"), oku(i, "sahne_kim")
        vr, vz, vk = oku(i, "sanal_rgba"), oku(i, "sanal_z"), oku(i, "sanal_kim")
        ham = midas.ham(front)
        _, prev_ab = hat.midas_metrik(ham, prev_ab)
        z_hat = hat.derinlik(ham, prev_ab)
        p_full = cv2.resize(ham, (PW, PH), interpolation=cv2.INTER_LINEAR)
        ab = O.cetvel_dogru(p_full)
        z_dog = O.esdeger_dogru(p_full, ab)

        # MiDaS derinlik hatası, yüzey türü ve uzaklık bandına göre (seyrek örnek)
        if i % 3 == 0:
            ss = (slice(4, PH, 6), slice(4, PW, 6))
            g, k_, a1, a2 = sz[ss], sk[ss], z_hat[ss], z_dog[ss]
            for kim in np.unique(k_):
                if kim == 0 or kim not in kim_ad:
                    continue
                for bad, lo, hi in BANTLAR:
                    m = (k_ == kim) & (g >= lo) & (g < hi)
                    if m.sum() >= 3:
                        d = derin.setdefault(kim_ad[kim], {}).setdefault(bad, {"hat": [], "dogru": []})
                        d["hat"] += list((a1[m] / g[m]).astype(float))
                        d["dogru"] += list((a2[m] / g[m]).astype(float))

        gercek_gizli = sz < vz - 0.005
        vis = {"Gerçek": np.where(gercek_gizli, 0.0, 1.0).astype(np.float32),
               "Hat kuralı": Y.gorunurluk(z_hat, vz), "Sıralama, piksel": O.gor_sirali(z_dog, vz, PAY),
               "Yol 1": y1.adim(cv2.cvtColor(front, cv2.COLOR_BGR2GRAY).astype(np.float32) / 255.0, p_full, ab, vz,
                                meta["pozlar"][i]["robot"])}
        hr.isle(y1.z_ham, kam=y1.kam)  # Yol 1 ile aynı (gürültülü) poz
        vis["Harita"], _ = hr.ortme(vz, vis["Yol 1"], yalniz_gizle=True)
        vis_butun = np.ones((PH, PW), np.float32)
        kare_kayit = {"kare": i}
        for kim, ad in NESNE.items():
            m = vk == kim
            n = int(m.sum())
            gizli_pix = (vis["Sıralama, piksel"][m] < 0.5).mean() if n > 40 else None
            alfa = butun[kim].guncelle(gizli_pix)
            vis_butun[m] = alfa
            if n <= 40:
                continue
            c = sayac[kim]
            c["cizilen_kare"] += 1
            gg = gercek_gizli[m]
            gfrac = float(gg.mean())
            c["gercek_gizli_kare"] += int(gfrac > 0.5)
            tahmin = {"Hat kuralı": vis["Hat kuralı"][m] < 0.5, "Sıralama, piksel": vis["Sıralama, piksel"][m] < 0.5,
                      "Sıralama, bütün": np.full(n, alfa < 0.5), "Yol 1": vis["Yol 1"][m] < 0.5,
                      "Harita": vis["Harita"][m] < 0.5}
            kare_kayit[ad] = {"gercek": round(gfrac, 3)}
            for r, t in tahmin.items():
                yg = float((t & ~gg).mean())
                kc = float((~t & gg).mean())
                o = c["kurallar"][r]
                o["yanlis_gizli_kare"] += int(yg > ESIK)
                o["kacan_kare"] += int(kc > ESIK)
                o["_yg"].append(yg)
                o["_kc"].append(kc)
                kare_kayit[ad][r] = round(float(t.mean()), 3)
        seri.append(kare_kayit)
        vis["Sıralama, bütün"] = vis_butun
        # titreme: yaratığın iki karede de çizilen piksellerinde görünür/gizli değişimi
        ym = vk == 1
        if onceki_vk is not None:
            ortak = ym & (onceki_vk == 1)
            if ortak.sum() > 40:
                # yersiz titreme: gerçekte durumu değişmeyen pikselde kuralın durumu değişiyor mu
                gd = ((vis["Gerçek"] < 0.5) != (onceki_vis["Gerçek"] < 0.5))[ortak]
                kare_tit = {}
                for r in titreme:
                    d = ((vis[r] < 0.5) != (onceki_vis[r] < 0.5))[ortak]
                    kare_tit[r] = float(d.mean()) if r == "Gerçek" else float((d & ~gd).mean())
                    titreme[r].append(kare_tit[r])
                kare_kayit["titreme"] = kare_tit
        onceki_vis, onceki_vk = {r: vis[r].copy() for r in titreme}, vk.copy()

        # video: üst sıra gerçek örtme, iki derinlik, kuşbakışı harita. Alt sıra dört kural
        paneller = [("Gerçek örtme (z-tampon)", bindir(front.astype(np.float32), vr, vis["Gerçek"])),
                    ("MiDaS derinliği (cetvelle metre)", renkli_derinlik(z_dog, vk > 0)),
                    ("Gerçek derinlik", renkli_derinlik(sz, vk > 0)),
                    ("Harita, kuşbakışı (MiDaS'tan)", kusbakisi(hr, meta["pozlar"][i], pw, ph, *KUS_SINIR.get(SENARYO, ()))),
                    ("Sıralama, piksel (%10 pay)", bindir(front.astype(np.float32), vr, vis["Sıralama, piksel"])),
                    ("Sıralama, bütün + geçiş", bindir(front.astype(np.float32), vr, vis["Sıralama, bütün"])),
                    ("Yol 1 + ayaktan derinlik", bindir(front.astype(np.float32), vr, vis["Yol 1"])),
                    ("Harita yalnız gizler, gerisi Yol 1", bindir(front.astype(np.float32), vr, vis["Harita"]))]
        tuval = np.full((OH, OW, 3), (24, 22, 21), np.uint8)
        for k, (_, img) in enumerate(paneller):
            x, y = 8 + (k % 4) * (pw + 8), 44 + (k // 4) * (ph + 8)
            tuval[y:y + ph, x:x + pw] = cv2.resize(img, (pw, ph), interpolation=cv2.INTER_AREA)
        yz = Yazici(tuval)
        yz.yaz((8, 10), "Örtme simülasyonu · kurallar ve gerçek", font(16, True))
        asama = next((a["ad"] for a in meta["asamalar"] if a["t0"] <= i / 15 < a["t1"]), meta["asamalar"][-1]["ad"])
        yz.yaz((OW - 8, 12), f"{asama} · kare {i} · {i / 15:.1f} sn", font(12), (190, 190, 190), "ra")
        for k, (ad, _) in enumerate(paneller):
            x, y = 8 + (k % 4) * (pw + 8), 44 + (k // 4) * (ph + 8)
            yz.rozet((x + 8, y + 10), ad, font(12), (0, 0, 0, 170), (239, 239, 239))
        yz.yaz((8, OH - 20), "Görüntüye Theta benzeri bulanıklık, gürültü ve JPEG uygulandı, MiDaS bu görüntüde çalıştı. Derinlik: kırmızı yakın, mavi uzak (0,25–4 m), beyaz hat sanal nesneler. Harita: renk eşya yüksekliği, koyu boş, gri bilinmiyor, ince çizgi gerçek eşya, sarı robot.", font(11), (160, 160, 160))
        ff.stdin.write(yz.bgr().tobytes())
        if i % 25 == 0:
            print(f"kare {i}/{N}", flush=True)
    ff.stdin.close()
    ff.wait()

    ortme = {}
    for kim, ad in NESNE.items():
        c = sayac[kim]
        kur = {}
        for r, o in c["kurallar"].items():
            kur[r] = dict(yanlis_gizli_kare=o["yanlis_gizli_kare"], kacan_kare=o["kacan_kare"],
                          yanlis_gizli_piksel=round(float(np.mean(o["_yg"])), 4) if o["_yg"] else None,
                          kacan_piksel=round(float(np.mean(o["_kc"])), 4) if o["_kc"] else None)
        ortme[ad] = dict(cizilen_kare=c["cizilen_kare"], gercek_gizli_kare=c["gercek_gizli_kare"], kurallar=kur)
    adlar = {"zemin": "Zemin", "duvar": "Oda duvarı", "sandik": "Sandık (büyük düz yüz)", "koli": "Koli", "kova": "Kova",
             "forklift": "Forklift", "araba": "Araba", "masa": "Masa (ince bacak)", "dolap": "Dolap", "tavan": "Tavan", "kasa": "Kasa"}
    derinlik = {}
    for k, bantlar in derin.items():
        derinlik[adlar.get(k, k)] = {b: {"hat": round(float(np.median(v["hat"])), 2), "dogru": round(float(np.median(v["dogru"])), 2),
                                         "n": len(v["hat"])} for b, v in bantlar.items() if len(v["hat"]) >= 20}
    # aşama özeti: her nesnenin gizli payı (gerçek ve kurallar), aşamadaki çizilen karelerin ortalaması
    asama_ozet = {}
    for a in meta["asamalar"]:
        kk = [s_ for s_ in seri if a["t0"] <= s_["kare"] / 15 < a["t1"]]
        oz = {}
        for ad in NESNE.values():
            v = [s_[ad] for s_ in kk if ad in s_]
            if v:
                oz[ad] = {r: round(float(np.mean([x[r] for x in v])), 2) for r in ["gercek"] + KURALLAR} | {"kare": len(v)}
        tt = [s_["titreme"] for s_ in kk if "titreme" in s_]
        if tt:
            oz["titreme"] = {r: round(float(np.mean([x[r] for x in tt])), 4) for r in tt[0]}
        asama_ozet[a["ad"]] = oz
    titreme_ozet = {r: round(float(np.mean(v)), 4) if v else None for r, v in titreme.items()}
    print("titreme", titreme_ozet, flush=True)
    sonuc = dict(ortme=ortme, derinlik=derinlik, asama_ozet=asama_ozet, titreme=titreme_ozet, pay=PAY, N=N, seri=seri,
                 not_="Gerçek: z-tampon. Kare sayımı: nesne piksellerinin %10'undan fazlası yanlış olan kareler.")
    sonuc["not"] = sonuc.pop("not_")
    json.dump(sonuc, open(os.path.join(CIKTI, "sonuc.json"), "w"), ensure_ascii=False, indent=1)
    print(json.dumps({"ortme": ortme, "derinlik": derinlik}, ensure_ascii=False, indent=1))
    print("bitti", flush=True)


if __name__ == "__main__":
    main()
