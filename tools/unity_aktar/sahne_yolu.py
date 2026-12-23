"""Kayıt test sahnesi için yaratık yolları ve eşya yerleri (Unity'ye JSON).

Küp testindeki yol tasarımı (tools/hareketli_nesne/yaratik.py yol_tasarla) temel alınır: yaratık robotun önünde
gezen bir hedefi hız ve dönüş sınırıyla izler, MiDaS doluluk haritasındaki eşyaların içine girmez, robota 0,55 m'den
fazla yaklaşmaz. Buna eklenenler:
  - yürü / dur döngüsü (durunca yerinde bekler, Unity bekleme animasyonu oynatır)
  - bölümün sonunda gerçek bir engele (eşya/duvar) doğru yürüyüp içine girerek kaybolma
  - Barghest bölümü: kare 228'den sonra küp testindeki saklanma yolu (forkliftin 1 m arkası, robot 250-350 duruyor)
Eşyalar: kayıtta en çok görünen, çevresi 20 cm açık iki zemin noktasına.

Çıktı: unity/Assets/_Project/Data/sahne_yolu.json
    PYTHONUTF8=1 <venv>/python tools/unity_aktar/sahne_yolu.py
"""
import json
import math
import os
import sys

import numpy as np

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ANA = os.environ.get("ARAKI_ANA", r"C:\Users\PC\Desktop\ARobot")  # cikti/ yalnız ana kopyada (git dışı)
sys.path.insert(0, os.path.join(KOK, "tools", "hareketli_nesne"))
import hat  # noqa: E402
import yaratik as Y  # noqa: E402

FPS = 15.0
DT = 1.0 / FPS


def acı_sar(a):
    return (a + math.pi) % (2 * math.pi) - math.pi


def gorunur_mu(x, z, p, pay=20):
    Pc = hat.dunya_kamera(np.array([[x, 0.05, z]]), p[0], p[1], p[2])
    if Pc[0, 2] < 0.2:
        return False
    u, v = hat.kamera_piksel(Pc)[0]
    return pay <= u <= hat.PW - pay and pay <= v <= hat.PH - pay


def bolum(poz, occ, bas, bitis_bas, P0, psi0, hiz, yuru_sn, dur_sn, noktalar, en_cok=400):
    """bas karesinden başlayan yürü/dur yolu. bitis_bas karesinden sonra sırayla noktalar'a yürür, son noktaya
    (eşyanın içi) varınca 0,6 sn'de erir. Durum: 4 belir (ilk 0,6 sn), 1 yürü, 2 dur, 3 eri, 0 yok."""
    xs, zs = Y._yumusat(poz[:, 0], 9), Y._yumusat(poz[:, 1], 9)
    yw = Y._yumusat(np.unwrap(np.radians(poz[:, 2])), 12)
    P, psi, v, durum = [np.array(P0, float)], [psi0], [0.0], [4]
    mx = math.radians(120.0) * DT
    dongu = yuru_sn + dur_sn
    hedef_i = 0
    eriyor = None
    for k in range(1, en_cok):
        i = min(len(poz) - 1, bas + k)
        t = k * DT
        Pk, pk = P[-1], psi[-1]
        if eriyor is not None:
            if (k - eriyor) * DT >= 0.6:
                break
            ileri = np.array([math.sin(pk), math.cos(pk)])
            P.append(Pk + 0.06 * DT * ileri); psi.append(pk); v.append(0.06); durum.append(3)
            continue
        if bas + k >= bitis_bas:
            w = np.array(noktalar[hedef_i])
            hx, hz = w - Pk
            if math.hypot(hx, hz) < 0.08:
                hedef_i += 1
                if hedef_i == len(noktalar):
                    eriyor = k
                    P.append(Pk.copy()); psi.append(pk); v.append(0.0); durum.append(3)
                    continue
                hx, hz = np.array(noktalar[hedef_i]) - Pk
            h = math.atan2(hx, hz)
            err = acı_sar(h - pk)
            ps = pk + max(-mx, min(mx, err))
            hz_ = hiz if abs(err) < math.radians(50) else hiz * 0.3
            P.append(Pk + hz_ * DT * np.array([math.sin(ps), math.cos(ps)])); psi.append(ps); v.append(hz_)
            durum.append(4 if t < 0.6 else 1)
            continue
        u = t % dongu
        if u >= yuru_sn and t > 1.0:  # dur
            P.append(Pk.copy()); psi.append(pk); v.append(0.0); durum.append(2)
            continue
        D = 1.0 + 0.15 * math.sin(2 * math.pi * t / 13.0)
        lat = 0.40 * math.sin(2 * math.pi * t / 9.0)
        Tx = xs[i] + D * math.sin(yw[i]) + lat * math.cos(yw[i])
        Tz = zs[i] + D * math.cos(yw[i]) - lat * math.sin(yw[i])
        h = math.atan2(Tx - Pk[0], Tz - Pk[1])
        rx, rz = Pk[0] - xs[i], Pk[1] - zs[i]
        dr = math.hypot(rx, rz)
        if dr < 0.6:
            kac = math.atan2(rx, rz)
            w_ = min((0.6 - dr) / 0.2, 1.0)
            h = math.atan2((1 - w_) * math.sin(h) + w_ * math.sin(kac), (1 - w_) * math.cos(h) + w_ * math.cos(kac))
        # hedefe yakınsa yavaşla (yerinde dönüp durmasın), duraklamaya girişte ve çıkışta yumuşak
        uzak = math.hypot(Tx - Pk[0], Tz - Pk[1])
        yumus = min(1.0, u / 0.5, (yuru_sn - u) / 0.5, max(0.0, uzak - 0.1) / 0.3)
        hz_ = hiz * max(0.0, yumus)
        secim = None
        for sapma in (0, 15, -15, 30, -30, 50, -50, 75, -75, 105, -105, 140, -140, 180):
            hh = h + math.radians(sapma)
            err = acı_sar(hh - pk)
            ps = pk + max(-mx, min(mx, err))
            ileri = np.array([math.sin(ps), math.cos(ps)])
            if not Y._dolu_mu(occ, *(Pk + hz_ * DT * ileri)) and not Y._dolu_mu(occ, *(Pk + 0.2 * ileri)):
                secim = (ps, Pk + hz_ * DT * ileri)
                break
        if secim is None:
            secim, hz_ = (pk, Pk.copy()), 0.0
        if hz_ < 0.02:  # neredeyse durmuşsa ayakta dur (yerinde kayarak dönme yok)
            secim, hz_ = (pk, Pk.copy()), 0.0
        psi.append(secim[0]); P.append(secim[1]); v.append(hz_)
        durum.append(4 if t < 0.6 else (1 if hz_ > 0 else 2))
    P = np.array(P)
    return P, np.array(psi), np.array(v), np.array(durum)


def engel_noktasi(poz, engel, i, P, en_az=0.5, en_cok=1.4):
    """i. karede kadrajda, yaratığa yakın gerçek bir engel hücresinin yaratığa bakan kenarı."""
    p = poz[i]
    gz, gx = np.nonzero(engel)
    wx = Y.X0 + (gx + 0.5) * Y.HUCRE
    wz = Y.Z0 + (gz + 0.5) * Y.HUCRE
    en_iyi, puan = None, 1e9
    for x, z in zip(wx, wz):
        d_rob = math.hypot(x - p[0], z - p[1])
        if not (en_az < d_rob < en_cok) or not gorunur_mu(x, z, p, pay=60):
            continue
        d = math.hypot(x - P[0], z - P[1])
        if d < puan:
            en_iyi, puan = (x, z), d
    return en_iyi


def esya_yerleri(poz, occ, bos_say, adet=2, ayri=1.0, haric=()):
    """Kayıtta en çok kare boyunca 0,5-1,3 m'de görünen, 20 cm çevresi açık zemin noktaları."""
    adaylar = []
    ac = ~occ
    for gz in range(4, Y.GN - 4, 2):
        for gx in range(4, Y.GN - 4, 2):
            if not ac[gz - 4:gz + 5, gx - 4:gx + 5].all() or bos_say[gz, gx] < 20:
                continue
            x, z = Y.X0 + (gx + 0.5) * Y.HUCRE, Y.Z0 + (gz + 0.5) * Y.HUCRE
            if np.min(np.hypot(poz[:, 0] - x, poz[:, 1] - z)) < 0.40:  # robotun geçtiği yere konmaz
                continue
            say = 0
            for i in range(0, len(poz), 5):
                d = math.hypot(x - poz[i, 0], z - poz[i, 1])
                if 0.5 < d < 1.3 and gorunur_mu(x, z, poz[i], pay=40):
                    say += 1
            if say:
                adaylar.append((say, x, z))
    adaylar.sort(reverse=True)
    sec = []
    for say, x, z in adaylar:
        if all(math.hypot(x - a, z - b) > ayri for _, a, b in sec) and all(math.hypot(x - a, z - b) > 0.5 for a, b in haric):
            sec.append((say * 5, x, z))
        if len(sec) == adet:
            break
    return sec


def main():
    D = np.load(os.path.join(ANA, "tools", "hareketli_nesne", "cikti", "on_isle.npz"))
    poz, ham, ab = D["poz"], D["midas_ham"], D["ab"]
    N = len(poz)
    occ, engel = Y.doluluk_haritasi(poz, ham, ab)
    # zemin olarak görülme sayısı (eşya yeri için): doluluk_haritasi'nin 'bos' sayacı dışarı verilmiyor, yeniden say
    bos_say = np.zeros((Y.GN, Y.GN), np.float32)
    R = hat.RAYS_ROB[::4, ::4]
    for i in range(0, N, 2):
        z = hat.derinlik(ham[i], ab[i])[::4, ::4]
        Pp = z[..., None] * R
        y = hat.H_KAM + Pp[..., 1]
        th = math.radians(poz[i, 2])
        c, s_ = math.cos(th), math.sin(th)
        wx = poz[i, 0] + Pp[..., 0] * c + Pp[..., 2] * s_
        wz = poz[i, 1] - Pp[..., 0] * s_ + Pp[..., 2] * c
        gx = ((wx - Y.X0) / Y.HUCRE).astype(int)
        gz = ((wz - Y.Z0) / Y.HUCRE).astype(int)
        ic = (gx >= 0) & (gx < Y.GN) & (gz >= 0) & (gz < Y.GN) & (np.abs(y) < 0.04) & (np.hypot(Pp[..., 0], Pp[..., 2]) < 2.0)
        np.add.at(bos_say, (gz[ic], gx[ic]), 1.0)

    # Saklanma noktaları küp testinden (ortme_sirali.json): forkliftin solu W0, 1 m arkası W1
    sak = json.load(open(os.path.join(ANA, "tools", "hareketli_nesne", "cikti", "ortme_sirali.json"), encoding="utf-8"))["saklanma"]
    W0, W1, F = np.array(sak["W0"]), np.array(sak["W1"]), np.array(sak["F"])

    esyalar = esya_yerleri(poz, occ, bos_say, haric=[tuple(W0), tuple(F)])
    occ2 = occ.copy()
    for _, x, z in esyalar:  # yaratıklar eşyaların içinden geçmesin
        gx, gz = int((x - Y.X0) / Y.HUCRE), int((z - Y.Z0) / Y.HUCRE)
        occ2[max(0, gz - 3):gz + 4, max(0, gx - 3):gx + 4] = True

    yaratiklar = []

    def ekle(ad, bas, bitis_bas, ileri, yana, yon, hiz, yuru_sn, dur_sn, noktalar):
        p = poz[bas]
        yr = math.radians(p[2])
        P0 = (p[0] + ileri * math.sin(yr) + yana * math.cos(yr), p[1] + ileri * math.cos(yr) - yana * math.sin(yr))
        # başlangıç açık zeminde olmalı (yoksa ilk adımda sıkışır): en yakın açık hücreyi ara
        for r in np.arange(0.0, 0.6, 0.05):
            bulundu = None
            for a in np.linspace(0, 2 * math.pi, 16, endpoint=False):
                q = (P0[0] + r * math.sin(a), P0[1] + r * math.cos(a))
                if not Y._dolu_mu(occ2, *q) and gorunur_mu(q[0], q[1], p, pay=60):
                    bulundu = q
                    break
            if bulundu is not None:
                P0 = bulundu
                break
        P, ps, v, d = bolum(poz, occ2, bas, bitis_bas, P0, yr + math.radians(yon), hiz, yuru_sn, dur_sn, noktalar)
        yaratiklar.append(dict(ad=ad, bas=bas, P=P, psi=ps, v=v, durum=d))

    # 1) Barghest: robot dururken (kare 180-345) önünde gezer, durur; kare 285'ten sonra robotun 0,7-1,3 m
    #    önündeki gerçek bir eşyaya yürüyüp içine girerek erir.
    ekle("Barghest", 180, 9999, 0.85, 0.30, -90, 0.20, 3.5, 2.0, [])
    yB = yaratiklar.pop()
    hedefB = engel_noktasi(poz, engel, 300, yB["P"][min(105, len(yB["P"]) - 1)], en_az=0.7, en_cok=1.3)
    print("Barghest hedef eşya:", hedefB)
    ekle("Barghest", 180, 285, 0.85, 0.30, -90, 0.20, 3.5, 2.0, [hedefB])
    # 2) İfrit: robot düz giderken (kare 390-525) önünde süzülür, durur, sonra önündeki eşyaya girip erir
    ekle("Ifrit", 390, 9999, 0.95, -0.25, 90, 0.32, 3.0, 1.5, [])
    yI = yaratiklar[-1]
    k_bit = 92
    hedef = engel_noktasi(poz, engel, 390 + k_bit, yI["P"][min(k_bit, len(yI["P"]) - 1)])
    yaratiklar.pop()
    if hedef is not None:
        ekle("Ifrit", 390, 390 + k_bit, 0.95, -0.25, 90, 0.32, 3.0, 1.5, [hedef])
    else:
        print("İfrit için engel bulunamadı")

    # Rapor: kadrajda kalma oranı
    for y in yaratiklar:
        gor = sum(1 for k in range(len(y["P"])) if y["durum"][k] in (1, 2)
                  and gorunur_mu(y["P"][k][0], y["P"][k][1], poz[min(N - 1, y["bas"] + k)]))
        yuru = int(np.sum(y["durum"] == 1))
        dur = int(np.sum(y["durum"] == 2))
        son = y["bas"] + len(y["P"])
        print(f"{y['ad']}: kare {y['bas']}-{son}, kadrajda %{100 * gor / max(1, yuru + dur):.0f}, "
              f"yürü {yuru} dur {dur} kare, yol {np.sum(np.hypot(*np.diff(y['P'], axis=0).T)):.1f} m, "
              f"son durum {y['durum'][-1]} (3 = eşyaya girip eridi)")
    for say, x, z in esyalar:
        print(f"eşya ({x:.2f}, {z:.2f}): ~{say} karede 0,5-1,3 m'de görünür")

    cikti = dict(
        fps=FPS,
        yaratiklar=[dict(ad=y["ad"], bas=int(y["bas"]),
                         x=[round(float(a), 4) for a in y["P"][:, 0]], z=[round(float(a), 4) for a in y["P"][:, 1]],
                         yaw=[round(math.degrees(float(a)), 2) for a in y["psi"]], hiz=[round(float(a), 3) for a in y["v"]],
                         durum=[int(a) for a in y["durum"]]) for y in yaratiklar],
        esyalar=[dict(x=round(x, 4), z=round(z, 4)) for _, x, z in esyalar],
    )
    yol = os.path.join(KOK, "unity", "Assets", "_Project", "Data", "sahne_yolu.json")
    os.makedirs(os.path.dirname(yol), exist_ok=True)
    json.dump(cikti, open(yol, "w", encoding="utf-8"))
    print("yazıldı:", yol)


if __name__ == "__main__":
    main()
