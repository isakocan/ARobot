"""İskeletli 3B yaratığı oda kaydının üstüne, animasyonuyla yerleştirir.

Robot konumu poz.json'dan (M0 işaretine göre). Yaratık M0 çerçevesinde bir çember üstünde önce bekler,
sonra yürür, sonra koşar. Sanal kamera yaratığa bakar. Yaratığı Blender (Cycles, gölge yakalayıcı)
çizer, bu betik kareleri kaydın üstüne bindirir.

Kullanım: tools/gorsel_pilot/.venv/bin/python yerlestir_3b.py <model.glb> [<model.glb> ...]
          -> cikti/3b_<adlar>.mp4 ve örnek kareler (modeller yan yana)
"""
import csv
import json
import math
import os
import subprocess
import sys
import tempfile

import cv2
import numpy as np

from yerlestir import (BURA, FOV, GEN, GOLGE, H_KAM, KAYIT, YARATIK_XZ, YUK, kamera, m0_den_robota,
                       pozlari_hazirla, projekte)

BOY = {"barghest": 0.25, "dullahan_at": 0.32}  # yaratığın ayakta boyu (m)
YARICAP = 0.30                                 # yürüme çemberi (m)
# (bitiş saniyesi, animasyon, hız m/s)
PLAN = [(3.0, "Idle", 0.0), (10.0, "Walk", 0.30), (14.0, "Run", 0.90), (99.0, "Idle", 0.0)]
BLENDER = "/opt/homebrew/bin/blender"
AGIR = ["agir"] if os.environ.get("AGIR") else []  # Cycles yalnız GPU makinesinde, Mac'te değil


def golge_ciz(arka, kam, cx, cz, yon, boy):
    """Zeminde yaratığın yönüne göre döndürülmüş yumuşak elips gölge (hafif çizimde)."""
    o = boy / 0.25
    F = np.array([math.sin(yon), math.cos(yon)]); S = np.array([F[1], -F[0]])
    t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
    pts = [(cx + GOLGE[0] * o * math.cos(a) * F[0] + GOLGE[1] * o * math.sin(a) * S[0], -H_KAM,
            cz + GOLGE[0] * o * math.cos(a) * F[1] + GOLGE[1] * o * math.sin(a) * S[1]) for a in t]
    uv, dz = projekte(kam, pts)
    if not (dz > 0.05).all():
        return arka
    m = np.zeros(arka.shape[:2], np.uint8)
    cv2.fillPoly(m, [np.round(uv).astype(np.int32)], 255)
    m = cv2.GaussianBlur(m, (0, 0), 4).astype(np.float32)[..., None] / 255 * 0.55
    return (arka * (1 - m)).astype(np.uint8)


def plan_at(t):
    for son, anim, hiz in PLAN:
        if t < son:
            return anim, hiz
    return PLAN[-1][1], PLAN[-1][2]


def robot_to_blender(v):
    """Robot çerçevesi (x sağ, y yukarı, z ileri) -> Blender (X sağ, Y ileri, Z yukarı)."""
    return [v[0], v[2], v[1]]


def main():
    modeller = [os.path.abspath(m) for m in sys.argv[1:]]
    adlar = [os.path.splitext(os.path.basename(m))[0] for m in modeller]
    idx, rx, rz, ryaw = pozlari_hazirla()
    if os.environ.get("ATLA"):  # deneme: her N. kare
        idx = idx[::int(os.environ["ATLA"])]; rx, rz, ryaw = rx[::int(os.environ["ATLA"])], rz[::int(os.environ["ATLA"])], ryaw[::int(os.environ["ATLA"])]
    kareler = list(csv.DictReader(open(os.path.join(KAYIT, "kareler.csv"))))
    t0 = int(kareler[idx[0]]["t_ms"])

    # 1) kare başına kamera ve yaratık konumu
    plan, arkalar, kameralar = [], [], []
    kam_yaw, aci, yol, anim_t = None, 0.0, 0.0, 0.0
    onceki_t = 0.0
    mjpg = open(os.path.join(KAYIT, "kareler.mjpg"), "rb")
    for j, i in enumerate(idx):
        k = kareler[i]
        t = (int(k["t_ms"]) - t0) / 1000.0
        dt = t - onceki_t; onceki_t = t
        anim, hiz = plan_at(t)
        aci += hiz * dt / YARICAP          # çember üstünde ilerleme (radyan)
        anim_t += dt
        # M0 çerçevesinde konum ve yüz yönü (F = (sin, cos) x-z'de)
        qx = YARATIK_XZ[0] + YARICAP * math.cos(aci)
        qz = YARATIK_XZ[1] + YARICAP * math.sin(aci)
        if hiz > 0:
            yuz_m0 = math.atan2(-math.sin(aci), math.cos(aci))  # teğet yönü (aci artarken)
        else:
            # beklerken robota dön
            yuz_m0 = math.atan2(rx[j] - qx, rz[j] - qz)
        cx, cz = m0_den_robota(qx, qz, rx[j], rz[j], ryaw[j])
        yuz_rob = yuz_m0 - ryaw[j]
        hedef = math.degrees(math.atan2(cx, cz))
        kam_yaw = hedef if kam_yaw is None else kam_yaw + ((hedef - kam_yaw + 180) % 360 - 180) * 0.35
        kam = kamera(kam_yaw)
        R = kam.R  # sütunlar: sağ, aşağı, ileri (robot çerçevesi)
        plan.append({
            "kam_sag": robot_to_blender(R[:, 0]), "kam_asagi": robot_to_blender(R[:, 1]),
            "kam_ileri": robot_to_blender(R[:, 2]),
            "konum": robot_to_blender([cx, -H_KAM, cz]),
            "donus": math.pi - yuz_rob,  # model -Y'ye bakar
            "anim": anim, "anim_t": anim_t, "golge": [cx, cz, yuz_rob],
        })
        kameralar.append(kam)
        mjpg.seek(int(k["ofset"]))
        bgr = cv2.imdecode(np.frombuffer(mjpg.read(int(k["bayt"])), np.uint8), cv2.IMREAD_COLOR)
        arkalar.append(cv2.remap(bgr, kam._m1, kam._m2, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT))

    gecici = tempfile.mkdtemp()
    json.dump({"kareler": plan, "gen": GEN, "yuk": YUK, "fov": FOV}, open(os.path.join(gecici, "plan.json"), "w"))

    # 2) Blender her model için RGBA kareler çizer
    for m, ad in zip(modeller, adlar):
        d = os.path.join(gecici, ad)
        os.makedirs(d)
        with open(os.path.join(gecici, ad + ".log"), "w") as log:
            r = subprocess.run([BLENDER, "-b", "-P", os.path.join(BURA, "blender_ciz.py"), "--",
                                m, os.path.join(gecici, "plan.json"), d, str(BOY.get(ad, 0.25))] + AGIR,
                               stdout=log, stderr=subprocess.STDOUT)
        if r.returncode or not os.path.exists(os.path.join(d, f"{len(plan) - 1:04d}.png")):
            print(open(os.path.join(gecici, ad + ".log")).read()[-3000:])
            raise SystemExit("Blender hata")
        print(ad, "çizildi")

    # 3) bindir
    os.makedirs(os.path.join(BURA, "cikti"), exist_ok=True)
    yol = os.path.join(BURA, "cikti", f"3b_{'_'.join(adlar)}.mp4")
    W = GEN * len(adlar)
    ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24",
                           "-s", f"{W}x{YUK}", "-r", "15", "-i", "-", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                           "-crf", "18", yol], stdin=subprocess.PIPE)
    for j, arka in enumerate(arkalar):
        paneller = []
        for ad in adlar:
            ust = cv2.imread(os.path.join(gecici, ad, f"{j:04d}.png"), cv2.IMREAD_UNCHANGED)
            a = ust[:, :, 3:4].astype(np.float32) / 255
            zemin = arka if AGIR else golge_ciz(arka, kameralar[j], *plan[j]["golge"], BOY.get(ad, 0.25))
            p = (ust[:, :, :3].astype(np.float32) * a + zemin.astype(np.float32) * (1 - a)).astype(np.uint8)
            cv2.rectangle(p, (0, 0), (GEN, 22), (20, 20, 20), -1)
            cv2.putText(p, f"{ad}  {plan[j]['anim']}", (8, 16), cv2.FONT_HERSHEY_SIMPLEX, 0.5,
                        (230, 230, 230), 1, cv2.LINE_AA)
            paneller.append(p)
        kare = np.hstack(paneller)
        ff.stdin.write(kare.tobytes())
        if j in (20, 90, 140, 190):
            cv2.imwrite(os.path.join(BURA, "cikti", f"3b_ornek_{j}.jpg"), kare)
    ff.stdin.close()
    ff.wait()
    print("yazıldı:", yol, len(arkalar), "kare", "gecici:", gecici)


if __name__ == "__main__":
    main()
