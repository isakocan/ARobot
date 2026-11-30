"""Sıkıştırılmamış ham Theta S görüntüsünde ArUco (18x18 cm, DICT_4X4_50) tespiti.

6 adet sanal düz kamera (60 derece arayla, 80 derece görüş, 400x300, +15 derece yukarı eğim)
üzerinde çalışır; SOLVEPNP_IPPE_SQUARE ile poz ve belirsizlik bayrağı üretir.
Python 3.6 + OpenCV 4.x (Jetson Nano 5W uyumlu).
"""

import math

import cv2
import numpy as np

import teta_geometri as teta

KENAR = 0.18  # metre (18x18 cm siyah kare kenarı)
YUZLER = [teta.SanalKamera(yaw, 80.0, 400, 300, 15.0) for yaw in range(0, 360, 60)]


def _sozluk_ve_bulucu():
    ar = cv2.aruco
    sozluk = ar.getPredefinedDictionary(ar.DICT_4X4_50)
    if hasattr(ar, "ArucoDetector"):  # OpenCV 4.7+
        p = ar.DetectorParameters()
        p.cornerRefinementMethod = ar.CORNER_REFINE_SUBPIX
        p.errorCorrectionRate = 0.0
        bul = ar.ArucoDetector(sozluk, p)
        return lambda g: bul.detectMarkers(g)
    p = ar.DetectorParameters_create()  # OpenCV 4.1-4.6 (Jetson)
    p.cornerRefinementMethod = ar.CORNER_REFINE_SUBPIX
    p.errorCorrectionRate = 0.0
    return lambda g: ar.detectMarkers(g, sozluk, parameters=p)


try:
    _BUL = _sozluk_ve_bulucu()
    ARUCO_VAR = True
except AttributeError:
    _BUL = None
    ARUCO_VAR = False


def homografi_poz(a, b, s=KENAR):
    """Yedek: köşelerden (TL, TR, BR, BL, normalleştirilmiş) homografi ile poz."""
    h = s * 0.5
    X = (-h, h, h, -h)
    Y = (h, h, -h, -h)
    M = np.zeros((8, 8))
    y = np.zeros(8)
    for i in range(4):
        M[2 * i] = [X[i], Y[i], 1, 0, 0, 0, -a[i] * X[i], -a[i] * Y[i]]
        y[2 * i] = a[i]
        M[2 * i + 1] = [0, 0, 0, X[i], Y[i], 1, -b[i] * X[i], -b[i] * Y[i]]
        y[2 * i + 1] = b[i]
    try:
        H = np.append(np.linalg.solve(M, y), 1.0).reshape(3, 3)
    except np.linalg.LinAlgError:
        return None
    h1, h2, h3 = H[:, 0], H[:, 1], H[:, 2]
    l = 2.0 / (np.linalg.norm(h1) + np.linalg.norm(h2))
    if h3[2] * l < 0:
        l = -l
    r1 = h1 * l
    t = h3 * l
    r1 = r1 / np.linalg.norm(r1)
    if t[2] < 0.05:
        return None
    return t, r1


_H = KENAR * 0.5
_NESNE = np.array([[-_H, _H, 0], [_H, _H, 0], [_H, -_H, 0], [-_H, -_H, 0]], np.float64)
IPPE_VAR = hasattr(cv2, "solvePnPGeneric") and hasattr(cv2, "SOLVEPNP_IPPE_SQUARE")


def _puan(o):
    """Yeniden yansıtma hatası (px) + diklik eğim cezası (düşük iyi)."""
    return o[2] + 0.1 * o[3]


def ippe_poz(k, yuz):
    Kc = np.array([[yuz.f, 0.0, yuz.cx], [0.0, yuz.f, yuz.cy], [0.0, 0.0, 1.0]])
    try:
        n, rv, tv, err = cv2.solvePnPGeneric(_NESNE, k.astype(np.float64), Kc, None, flags=cv2.SOLVEPNP_IPPE_SQUARE)
    except cv2.error:
        return []
    out = []
    for j in range(n):
        Rm, _ = cv2.Rodrigues(rv[j])
        nr = yuz.R @ Rm[:, 2]
        egim = math.degrees(math.asin(min(1.0, abs(float(nr[1])))))
        out.append((tv[j].ravel(), Rm[:, 2], float(np.ravel(err[j])[0]), egim))
    out.sort(key=_puan)
    return out


def bul(ham_gri):
    """Ham 1280x720 gri kare -> robot koordinatında ArUco listesi.

    Dönen her öğe:
      id, x, y, z (m), aci (rad), mesafe (m), yon (derece), kenar_px, belirsiz (bool).
    """
    if not ARUCO_VAR or ham_gri is None:
        return []
    sonuc = {}
    for yuz in YUZLER:
        g = yuz.goruntu(ham_gri)
        koseler, idler, _ = _BUL(g)
        if idler is None:
            continue
        for k, i in zip(koseler, idler.ravel()):
            k = k.reshape(4, 2)
            a = (k[:, 0] - yuz.cx) / yuz.f
            b = (k[:, 1] - yuz.cy) / yuz.f
            cozum = ippe_poz(k, yuz) if IPPE_VAR else []
            belirsiz = False
            if cozum:
                t, nk, err, egim = cozum[0]
                # Sahte 4x4 desenleri (ör. yer/kutu üzerinde M17: err ~3.7px vs gerçek M0/M2: ~0.1px) anında ele!
                if err > 1.2 or egim > 32.0:
                    continue
                tr = yuz.R @ t
                n3 = yuz.R @ nk
                n = np.array([n3[0], 0.0, n3[2]])
                belirsiz = len(cozum) > 1 and _puan(cozum[1]) < 1.3 * _puan(cozum[0]) + 0.1
            else:
                p = homografi_poz(a, b)
                if p is None:
                    continue
                t, r1 = p
                tr = yuz.R @ t
                sag = yuz.R @ r1
                n = np.array([-sag[2], 0.0, sag[0]])
                belirsiz = True
            nn = np.linalg.norm(n)
            if nn < 1e-6:
                continue
            n /= nn
            if n[0] * -tr[0] + n[2] * -tr[2] < 0:
                n = -n  # işaretten robota bakar
            merkez_uzak = float(abs(k[:, 0].mean() - yuz.cx) + abs(k[:, 1].mean() - yuz.cy))
            kenar_px = float(np.mean([np.linalg.norm(k[j] - k[(j + 1) % 4]) for j in range(4)]))
            iid = int(i)
            kayit = {
                "id": iid,
                "x": round(float(tr[0]), 4),
                "y": round(float(tr[1]), 4),
                "z": round(float(tr[2]), 4),
                "aci": round(float(math.atan2(n[0], n[2])), 4),
                "mesafe": round(float(math.hypot(tr[0], tr[2])), 3),
                "yon": round(float(math.degrees(math.atan2(tr[0], tr[2]))), 1),
                "kenar_px": round(kenar_px, 1),
                "belirsiz": bool(belirsiz),
                "_m": merkez_uzak,
            }
            if iid not in sonuc or merkez_uzak < sonuc[iid]["_m"]:
                sonuc[iid] = kayit
    cikti = []
    for v in sonuc.values():
        del v["_m"]
        cikti.append(v)
    cikti.sort(key=lambda r: r["mesafe"])
    return cikti
