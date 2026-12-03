"""2. geçiş: isle.py çıktılarından konum/harita videosu, AR hayalet videosu, yer tanıma örnekleri ve ölçümler.

AR hayalet kuralı: hayalet yalnız bir işaret görülürken çizilir. Yeri o karedeki işaret pozundan gelir,
kareler arasında görsel odometriyle (XFeat yön + zemin akışı) taşınır ve ölçümle harmanlanır.
İşaret ~0,3 sn görülmezse hayalet söner.
"""
import json
import math
import os
import sys

import cv2
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hat import hat  # noqa: E402
import teta_geometri as teta  # noqa: E402
from kayit import Kayit  # noqa: E402
from gorsel import CIKTI, Video, Anonim, esdik_lut, yon_esdik, yazi  # noqa: E402
from hayalet import hayalet_rgba  # noqa: E402
from isle import isaret_ciz  # noqa: E402

FPS = 15
H_KAM = 0.175
G_OFSET = 0.35      # hayalet işaretin önünde (robota doğru) kaç m
G_BOY = 0.30        # hayalet boyu (m)
G_TABAN = 0.05      # yerden yükseklik (m)
MAVI = (222, 111, 47)
KIRMIZI = (70, 80, 220)
YESIL = (90, 170, 60)


def gecerli_isaret(a):
    return (not a.get("belirsiz")) and 0.25 <= a["mesafe"] <= 2.2 and a.get("kenar_px", 0) >= 22


def tr(s):
    return s.replace(".", ",")


def sy(v, n=1):
    return f"{v:.{n}f}".replace(".", ",")


def yukle():
    d = json.load(open(os.path.join(CIKTI, "kareler.json"), encoding="utf-8"))
    v = np.load(os.path.join(CIKTI, "veriler.npz"))
    return d, v


# ------------------------------------------------------------------ ölçümler
def olcumler(K, ev):
    N = len(K)
    sonuc = {}
    # 1) duran robotta işaret pozunun titremesi
    gruplar, cur = [], []
    for r in K:
        dur = r["pwm"] == [0, 0] and not r["har"]
        if dur:
            cur.append(r)
        elif cur:
            gruplar.append(cur)
            cur = []
    if cur:
        gruplar.append(cur)
    titreme = []
    for g in gruplar:
        if len(g) < 10:
            continue
        ids = {a["id"] for r in g for a in r["aruco"] if gecerli_isaret(a)}
        for iid in ids:
            P = [(a["x"], a["z"], a["aci"], a["mesafe"]) for r in g for a in r["aruco"] if a["id"] == iid and gecerli_isaret(a)]
            if len(P) < 8:
                continue
            P = np.array(P)
            titreme.append({"id": iid, "n": len(P), "mesafe": float(np.median(P[:, 3])),
                            "konum_std_cm": float(np.hypot(P[:, 0].std(), P[:, 1].std()) * 100),
                            "aci_std_deg": float(np.degrees(np.std(np.unwrap(P[:, 2]))))})
    sonuc["isaret_titreme"] = titreme
    # 2) işaret görülme oranı
    gor = [any(gecerli_isaret(a) for a in r["aruco"]) for r in K]
    sonuc["isaret_gorulen_kare_orani"] = float(np.mean(gor))
    # 3) düzeltme olayları: işaretsiz >=1,5 sn sonra ilk görülüş
    olaylar = []
    son_gor = -999
    for i, r in enumerate(K):
        if r["duz"] is not None:
            if i - son_gor >= int(1.5 * FPS) and son_gor >= 0:
                j = min(N - 1, i + 20)
                kay = math.hypot(K[j]["x"] - K[i - 1]["x"], K[j]["z"] - K[i - 1]["z"])
                olaylar.append({"kare": i, "id": r["duz"]["id"], "isaretsiz_sn": (i - son_gor) / FPS,
                                "konum_farki_cm": r["duz"]["d_err"] * 100, "aci_farki_deg": r["duz"]["a_err"],
                                "sicrama_cm": kay * 100})
            son_gor = i
    sonuc["duzeltmeler"] = olaylar
    # 4) yalnız görsel odometri ile işaretli konum farkı (işaretli karelerde)
    fark = [math.hypot(r["x"] - r["xo"], r["z"] - r["zo"]) for r in K if r["duz"] is not None]
    if fark:
        sonuc["odo_hibrit_fark_cm"] = {"ortanca": float(np.median(fark) * 100), "son": float(fark[-1] * 100)}
    # 5) işaretli karelerde hibrit konumun işaretten çıkan konuma uzaklığı
    hb = [r["duz"]["d_err"] for r in K if r["duz"] is not None]
    sonuc["hibrit_isaret_farki_cm"] = {"ortanca": float(np.median(hb) * 100), "p90": float(np.percentile(hb, 90) * 100)} if hb else None
    sonuc["yol_m"] = float(sum(r["adim"] for r in K))
    sonuc["sure_sn"] = K[-1]["t"] / 1000.0
    return sonuc


# ------------------------------------------------------------------ harita çizimi
class HaritaCizici:
    def __init__(self, K, ev, boyut=720):
        xs = [r["x"] for r in K] + [r["xo"] for r in K] + [p[0] for p in ev.values()]
        zs = [r["z"] for r in K] + [r["zo"] for r in K] + [p[1] for p in ev.values()]
        self.ev = ev
        pay = 0.9
        x0, x1, z0, z1 = min(xs) - pay, max(xs) + pay, min(zs) - pay, max(zs) + pay
        kenar = max(x1 - x0, z1 - z0)
        cxm, czm = (x0 + x1) / 2, (z0 + z1) / 2
        self.x0, self.z1 = cxm - kenar / 2, czm + kenar / 2
        self.kenar = kenar
        self.S = boyut
        self.ppm = boyut / kenar

    def px(self, x, z):
        return int(round((x - self.x0) * self.ppm)), int(round((self.z1 - z) * self.ppm))

    def zemin(self, paket):
        N = hat.MAP_N
        b = np.unpackbits(paket)[:3 * N * N].reshape(3, N, N).astype(bool)
        img = np.full((self.S, self.S, 3), (240, 238, 235), np.uint8)
        # her ekran pikseli için hücre
        v, u = np.mgrid[0:self.S, 0:self.S]
        wx = self.x0 + (u + 0.5) / self.ppm
        wz = self.z1 - (v + 0.5) / self.ppm
        gx = np.round(wx / hat.MAP_HC).astype(int) + hat.HALF
        gz = np.round(wz / hat.MAP_HC).astype(int) + hat.HALF
        ok = (gx >= 0) & (gx < N) & (gz >= 0) & (gz < N)
        gx, gz = np.clip(gx, 0, N - 1), np.clip(gz, 0, N - 1)
        img[ok & b[0][gz, gx]] = (255, 255, 255)
        img[ok & b[2][gz, gx]] = (60, 150, 235)
        img[ok & b[1][gz, gx]] = (60, 52, 46)
        # 1 m ızgara
        for m in range(int(math.floor(self.x0)), int(math.ceil(self.x0 + self.kenar)) + 1):
            xp = self.px(m, 0)[0]
            cv2.line(img, (xp, 0), (xp, self.S), (225, 222, 218), 1)
        for m in range(int(math.floor(self.z1 - self.kenar)), int(math.ceil(self.z1)) + 1):
            zp = self.px(0, m)[1]
            cv2.line(img, (0, zp), (self.S, zp), (225, 222, 218), 1)
        return img

    def isaretler(self, img, gorulen_ids, bilinen):
        for iid, (mx, mz, ma) in self.ev.items():
            if int(iid) not in bilinen:
                continue
            p = self.px(mx, mz)
            # işaret yüzeyi: normale dik kısa çizgi
            nx, nz = math.sin(ma), math.cos(ma)
            a = self.px(mx - nz * 0.12, mz + nx * 0.12)
            b = self.px(mx + nz * 0.12, mz - nx * 0.12)
            renk = (40, 170, 70) if int(iid) in gorulen_ids else (40, 40, 40)
            cv2.line(img, a, b, renk, 5, cv2.LINE_AA)
            cv2.circle(img, p, 3, (255, 255, 255), -1, cv2.LINE_AA)

    def robot(self, img, x, z, yaw, renk, dolu=True):
        p = self.px(x, z)
        r = max(6, int(0.12 * self.ppm))
        if dolu:
            cv2.circle(img, p, r, renk, -1, cv2.LINE_AA)
            cv2.circle(img, p, r, (255, 255, 255), 2, cv2.LINE_AA)
        else:
            cv2.circle(img, p, r, renk, 2, cv2.LINE_AA)
        a = math.radians(yaw)
        q = (int(p[0] + 1.9 * r * math.sin(a)), int(p[1] - 1.9 * r * math.cos(a)))
        cv2.line(img, p, q, (255, 255, 255) if dolu else renk, 3 if dolu else 2, cv2.LINE_AA)

    def iz(self, img, pts, renk, kesikli=False, kal=3):
        if len(pts) < 2:
            return
        P = [self.px(x, z) for x, z in pts]
        for j in range(1, len(P)):
            if kesikli and (j // 4) % 2 == 1:
                continue
            cv2.line(img, P[j - 1], P[j], renk, kal, cv2.LINE_AA)


def konum_harita_videosu(k, K, V, ev, anon, pan_m):
    hc = HaritaCizici(K, ev, 720)
    vid = Video("konum_harita.mp4", 1280, 720)
    N = len(K)
    ilk_gorulus = {}
    for i, r in enumerate(K):
        for a in r["aruco"]:
            if gecerli_isaret(a) and a["mesafe"] <= 1.9 and str(a["id"]) in ev and a["id"] not in ilk_gorulus:
                ilk_gorulus[a["id"]] = i
    son_gor = -1
    olay_metin, olay_bitis = None, -1
    iz_h, iz_o = [], []
    for i in range(N):
        r = K[i]
        bgr = anon.uygula(k.bgr(i), cv2.resize(V["kisi"][i].astype(np.uint8), (anon.EG, anon.EY), interpolation=cv2.INTER_NEAREST))
        pan = cv2.remap(bgr, pan_m[0], pan_m[1], cv2.INTER_LINEAR)
        gorulen = [a for a in r["aruco"] if gecerli_isaret(a)]
        yz = []
        yz_p = isaret_ciz(pan, gorulen, pan.shape[1], pan.shape[0])
        pan = yazi(pan, yz_p)
        pan_k = cv2.resize(pan, (560, 187), interpolation=cv2.INTER_AREA)

        iz_h.append((r["x"], r["z"]))
        iz_o.append((r["xo"], r["zo"]))
        img = hc.zemin(V["harita"][i])
        bilinen = {iid for iid, j in ilk_gorulus.items() if j <= i}
        hc.isaretler(img, {a["id"] for a in gorulen}, bilinen)
        hc.iz(img, iz_o, KIRMIZI, kesikli=True, kal=2)
        hc.iz(img, iz_h, MAVI, kal=3)
        for a in gorulen:
            if str(a["id"]) in ev and a["id"] in bilinen:
                m = ev[str(a["id"])]
                cv2.line(img, hc.px(r["x"], r["z"]), hc.px(m[0], m[1]), YESIL, 2, cv2.LINE_AA)
        hc.robot(img, r["xo"], r["zo"], r["yawo"], KIRMIZI, dolu=False)
        hc.robot(img, r["x"], r["z"], r["yaw"], MAVI)

        if r["duz"] is not None:
            if son_gor >= 0 and i - son_gor >= int(1.5 * FPS):
                olay_metin = f"M{r['duz']['id']} göründü · {sy((i - son_gor) / FPS)} sn işaretsiz gidilmişti · fark {sy(r['duz']['d_err'] * 100, 0)} cm, düzeltiliyor"
                olay_bitis = i + int(2.5 * FPS)
            son_gor = i
        if i <= olay_bitis:
            c = hc.px(r["x"], r["z"])
            faz = (olay_bitis - i) / (2.5 * FPS)
            cv2.circle(img, c, int(18 + 30 * (1 - faz)), (60, 190, 90), 2, cv2.LINE_AA)

        sol = np.full((720, 560, 3), 250, np.uint8)
        sol[0:187] = pan_k
        isaretsiz_sn = (i - son_gor) / FPS if son_gor >= 0 else i / FPS
        if gorulen:
            en = min(gorulen, key=lambda a: a["mesafe"])
            durum = f"İşaret görülüyor: M{en['id']}, {sy(en['mesafe'], 2)} m"
            durum_renk = (40, 140, 50)
        else:
            durum = f"İşaret yok · {sy(isaretsiz_sn)} sn'dir yalnız kamerayla"
            durum_renk = (40, 90, 200)
        fark_cm = math.hypot(r["x"] - r["xo"], r["z"] - r["zo"]) * 100
        metin = [
            (20, 205, f"{sy(r['t'] / 1000)} sn", 18, (90, 90, 90), False, None),
            (20, 240, durum, 22, durum_renk, True, None),
            (20, 300, "Mavi: işaret + kamera (asıl konum)", 18, MAVI, True, None),
            (20, 330, "Kırmızı kesikli: hiç işaret kullanmasaydı", 18, KIRMIZI, True, None),
            (20, 360, f"İkisinin farkı şu an: {sy(fark_cm, 0)} cm", 18, (60, 60, 60), False, None),
            (20, 420, "Haritada koyu: duvar ve eşya (8-35 cm)", 16, (70, 70, 70), False, None),
            (20, 446, "Turuncu: yerdeki alçak engel (3-8 cm)", 16, (70, 70, 70), False, None),
            (20, 472, "Beyaz: boş zemin · gri: henüz görülmedi", 16, (70, 70, 70), False, None),
            (20, 498, "Yeşil çizgi: robotun o an gördüğü işaret", 16, (70, 70, 70), False, None),
        ]
        if i <= olay_bitis and olay_metin:
            metin.append((20, 560, olay_metin, 17, (255, 255, 255), True, (60, 150, 70)))
        sol = yazi(sol, metin)
        img = yazi(img, [(12, 690, "1 kare = 1 m", 14, (120, 120, 120), False, None)])
        vid.yaz(np.hstack([sol, img]))
        if i == N - 1:
            cv2.imwrite(os.path.join(CIKTI, "harita_son.png"), img)
    vid.kapat()


# ------------------------------------------------------------------ AR hayalet
def poz_yerel_dunya(x, z, yaw_deg, lx, lz):
    a = math.radians(yaw_deg)
    c, s = math.cos(a), math.sin(a)
    return x + lx * c + lz * s, z - lx * s + lz * c


def poz_dunya_yerel(x, z, yaw_deg, wx, wz):
    a = math.radians(yaw_deg)
    c, s = math.cos(a), math.sin(a)
    dx, dz = wx - x, wz - z
    return dx * c - dz * s, dx * s + dz * c


def hayalet_videosu(k, K, V, anon):
    GEN, YUK, FOV = 1280, 720, 92.0
    spr = hayalet_rgba(360, 440).astype(np.float32)
    vid = Video("hayalet.mp4", GEN, YUK, crf=26)
    N = len(K)
    capa = {}  # id -> {"g": (lx, lz) robot yerel, "son": kare, "alfa": 0..1}
    kam_dunya = None
    kayit_iz = []
    for i in range(N):
        r = K[i]
        xo, zo, yo = r["xo"], r["zo"], r["yawo"]
        # tahmin: önceki yerel konumu odometriyle taşı
        if i > 0:
            p = K[i - 1]
            for c in capa.values():
                wx, wz = poz_yerel_dunya(p["xo"], p["zo"], p["yawo"], *c["g"])
                c["g"] = poz_dunya_yerel(xo, zo, yo, wx, wz)
        for a in r["aruco"]:
            if not gecerli_isaret(a):
                continue
            nx, nz = math.sin(a["aci"]), math.cos(a["aci"])
            olc = (a["x"] + nx * G_OFSET, a["z"] + nz * G_OFSET)
            c = capa.get(a["id"])
            if c is None or i - c["son"] > 10 or math.hypot(olc[0] - c["g"][0], olc[1] - c["g"][1]) > 0.25:
                capa[a["id"]] = {"g": olc, "son": i, "alfa": c["alfa"] if c else 0.0}
            else:
                K_ = 0.3
                c["g"] = (c["g"][0] + K_ * (olc[0] - c["g"][0]), c["g"][1] + K_ * (olc[1] - c["g"][1]))
                c["son"] = i
        for iid, c in capa.items():
            hedef = 1.0 if i - c["son"] <= 4 else 0.0
            c["alfa"] = min(1.0, c["alfa"] + 0.2) if hedef > c["alfa"] else max(0.0, c["alfa"] - 0.2)
        gorunen = [(iid, c) for iid, c in capa.items() if c["alfa"] > 0.01]

        # sanal kamera: dünyada sabit kalacak şekilde yavaşça hayalete döner
        if gorunen:
            iid, c = max(gorunen, key=lambda t: t[1]["alfa"])
            hedef_d = yo + math.degrees(math.atan2(c["g"][0], c["g"][1]))
        else:
            hedef_d = yo
        if kam_dunya is None:
            kam_dunya = hedef_d
        kam_dunya += 0.06 * hat.aci_fark_deg(hedef_d, kam_dunya)
        kam_yerel = hat.aci_fark_deg(kam_dunya, yo)
        kam = teta.SanalKamera(kam_yerel, FOV, GEN, YUK, -4.0)

        mk = cv2.resize(V["kisi"][i].astype(np.uint8), (anon.EG, anon.EY), interpolation=cv2.INTER_NEAREST)
        img = cv2.remap(anon.uygula(k.bgr(i), mk), kam._m1, kam._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT)
        img = img.astype(np.float32)

        for iid, c in sorted(gorunen, key=lambda t: -math.hypot(*t[1]["g"])):
            gx, gz = c["g"]
            al = c["alfa"]

            def proj(P):
                cp = kam.R.T @ np.asarray(P, np.float64)
                if cp[2] < 0.12:
                    return None
                return kam.cx + kam.f * cp[0] / cp[2], kam.cy + kam.f * cp[1] / cp[2], cp[2]

            # gölge
            pts = []
            for t in np.linspace(0, 2 * math.pi, 28, endpoint=False):
                q = proj((gx + 0.11 * math.cos(t), -H_KAM, gz + 0.11 * math.sin(t)))
                if q is None:
                    pts = []
                    break
                pts.append((q[0], q[1]))
            if pts:
                gm = np.zeros((YUK, GEN), np.uint8)
                cv2.fillPoly(gm, [np.array(pts, np.int32)], 255, cv2.LINE_AA)
                gm = cv2.GaussianBlur(gm, (0, 0), 6).astype(np.float32)[..., None] / 255.0
                img *= (1 - 0.45 * al * gm)
            taban = proj((gx, -H_KAM + G_TABAN, gz))
            if taban is None:
                continue
            boy_px = kam.f * G_BOY / taban[2]
            if boy_px < 8 or boy_px > YUK * 1.6:
                continue
            gen_px = boy_px * spr.shape[1] / spr.shape[0]
            s = cv2.resize(spr, (max(2, int(gen_px)), max(2, int(boy_px))), interpolation=cv2.INTER_AREA)
            x0 = int(round(taban[0] - s.shape[1] / 2))
            y0 = int(round(taban[1] - s.shape[0]))
            xa, ya = max(0, x0), max(0, y0)
            xb, yb = min(GEN, x0 + s.shape[1]), min(YUK, y0 + s.shape[0])
            if xa >= xb or ya >= yb:
                continue
            sp = s[ya - y0:yb - y0, xa - x0:xb - x0]
            a_ = sp[..., 3:4] / 255.0 * al
            img[ya:yb, xa:xb] = img[ya:yb, xa:xb] * (1 - a_) + sp[..., [2, 1, 0]] * a_
            kayit_iz.append({"kare": i, "id": iid, "u": taban[0], "v": taban[1], "kam": kam_yerel})

        img = img.clip(0, 255).astype(np.uint8)
        gorulen = [a for a in r["aruco"] if gecerli_isaret(a)]
        if gorulen:
            en = min(gorulen, key=lambda a: a["mesafe"])
            d = (f"İşaret M{en['id']} görülüyor · {sy(en['mesafe'], 2)} m", (255, 255, 255), (50, 140, 60, 210))
        else:
            d = ("İşaret görünmüyor · hayalet gizli", (255, 255, 255), (40, 40, 40, 190))
        img = yazi(img, [(22, 18, d[0], 22, d[1], True, d[2]),
                         (22, YUK - 44, f"{sy(r['t'] / 1000)} sn · kayıttan işlendi", 16, (255, 255, 255), False, (30, 30, 30, 150))])
        vid.yaz(img)
    vid.kapat()
    return kayit_iz


# ------------------------------------------------------------------ yer tanıma
def yer_tanima(k, K, V, anon, pan_m):
    gem = V["gem"]
    N = len(K)
    T = np.array([r["t"] for r in K]) / 1000.0
    P = np.array([[r["x"], r["z"]] for r in K])
    ok = np.array([not r["bulanik"] and abs(r["dy"]) < 4.5 for r in K])
    sonuc = []
    for i in range(0, N, 3):
        if not ok[i]:
            continue
        aday = np.nonzero(ok & (np.abs(T - T[i]) > 15.0))[0]
        if len(aday) == 0:
            continue
        yakin_var = np.min(np.hypot(*(P[aday] - P[i]).T)) < 0.5
        if not yakin_var:
            continue
        s = gem[aday] @ gem[i]
        j = int(aday[np.argmax(s)])
        d = float(np.hypot(*(P[j] - P[i])))
        sonuc.append({"i": i, "j": j, "sim": float(s.max()), "uzak_m": d, "basari": d < 0.5,
                      "dt": float(abs(T[i] - T[j]))})
    oran = float(np.mean([s_["basari"] for s_ in sonuc])) if sonuc else 0.0
    # örnekler: başarılı, zaman farkı büyük, birbirinden uzak kareler
    secim = []
    for s_ in sorted([s_ for s_ in sonuc if s_["basari"]], key=lambda q: -q["dt"]):
        if all(abs(s_["i"] - q["i"]) > 120 for q in secim):
            secim.append(s_)
        if len(secim) == 3:
            break
    for n, s_ in enumerate(secim):
        ims = []
        for idx in (s_["i"], s_["j"]):
            mk = cv2.resize(V["kisi"][idx].astype(np.uint8), (anon.EG, anon.EY), interpolation=cv2.INTER_NEAREST)
            ims.append(cv2.remap(anon.uygula(k.bgr(idx), mk), pan_m[0], pan_m[1], cv2.INTER_LINEAR))
        st = np.vstack([ims[0], np.full((16, ims[0].shape[1], 3), 255, np.uint8), ims[1]])
        st = cv2.resize(st, (st.shape[1] * 2 // 3, st.shape[0] * 2 // 3), interpolation=cv2.INTER_AREA)
        cv2.imwrite(os.path.join(CIKTI, f"yer_tanima_{n}.jpg"), st, [cv2.IMWRITE_JPEG_QUALITY, 88])
    return {"oran": oran, "n": len(sonuc), "ornekler": secim}


def main():
    d, V = yukle()
    K, ev = d["kareler"], d["ev"]
    k = Kayit()
    anon = Anonim(None, model=False)
    pan_m = esdik_lut(1344, 448)
    sonuc = olcumler(K, ev)
    sonuc["ev"] = ev
    print(json.dumps({kk: vv for kk, vv in sonuc.items() if kk != "duzeltmeler"}, ensure_ascii=False, indent=1))
    print("duzeltmeler:", json.dumps(sonuc["duzeltmeler"], ensure_ascii=False))
    sonuc["yer_tanima"] = yer_tanima(k, K, V, anon, pan_m)
    print("yer tanima:", sonuc["yer_tanima"]["oran"], sonuc["yer_tanima"]["n"], flush=True)
    secim = os.environ.get("ADIM", "hepsi")
    if secim in ("hepsi", "hayalet"):
        iz = hayalet_videosu(k, K, V, anon)
        # hayaletin duran robotta ekranda oynaması (piksel)
        dur = {r["i"] for r in K if r["pwm"] == [0, 0] and not r["har"]}
        oyn = []
        for a, b in zip(iz, iz[1:]):
            if b["kare"] == a["kare"] + 1 and a["id"] == b["id"] and a["kare"] in dur and b["kare"] in dur and abs(a["kam"] - b["kam"]) < 0.05:
                oyn.append(math.hypot(b["u"] - a["u"], b["v"] - a["v"]))
        sonuc["hayalet_duran_oynama_px"] = {"ortanca": float(np.median(oyn)), "p90": float(np.percentile(oyn, 90)), "n": len(oyn)} if oyn else None
        sonuc["hayalet_kare"] = len({q["kare"] for q in iz})
        print("hayalet:", sonuc["hayalet_duran_oynama_px"], sonuc["hayalet_kare"], flush=True)
    if secim in ("hepsi", "harita"):
        konum_harita_videosu(k, K, V, ev, anon, pan_m)
    json.dump(sonuc, open(os.path.join(CIKTI, "olcumler.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("bitti", flush=True)


if __name__ == "__main__":
    main()
