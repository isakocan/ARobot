"""İskeletli 3B yaratığı oda kaydının üstüne, animasyonuyla yerleştirir.

Konum: küpün temiz oturduğu kararlı hat (`tools/hareketli_nesne/hat.py`: zamansal IPPE ArUco + ucuz VO
+ mesafe ağırlıklı birleştirici), `cikti/on_isle.npz` içinden. Görüntü: sabit ön kamera (95°, anten yok).
Yaratığın yolu `yaratik.yol_tasarla` ile dünyaya sabit ve eşyalara girmeden tasarlanır. Hızına göre
bekleme, yürüme ya da koşu animasyonu oynar. Blender yaratığı çizer (varsayılan hafif Workbench), bu betik
gölgeyle birlikte kaydın üstüne bindirir.

Kullanım: tools/gorsel_pilot/.venv/bin/python yerlestir_3b.py <model.glb> [<model.glb> ...]
          -> cikti/3b_<adlar>.mp4 (modeller yan yana)
Ortam: BAS, SON (kare aralığı, varsayılan 150-375: ArUco %80, yaratık %93 kadrajda), AGIR=1 (Cycles, Mac'te değil).
"""
import json
import math
import os
import subprocess
import sys
import tempfile

import cv2
import numpy as np

BURA = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(BURA, "..", "hareketli_nesne"))
import hat  # noqa: E402
import yaratik  # noqa: E402

BOY = {"barghest": 0.25, "dullahan_at": 0.32}  # ayakta boy (m)
BAS, SON = int(os.environ.get("BAS", 150)), int(os.environ.get("SON", 375))
BLENDER = "/opt/homebrew/bin/blender"
AGIR = ["agir"] if os.environ.get("AGIR") else []
GOLGE = (0.14, 0.08)  # 25 cm'lik yaratıkta gölge yarı eksenleri (m): ileri, yan


def blender_vec(v):
    """Dünya (x sağ, y yukarı, z ileri) -> Blender (X, Y=z, Z=y)."""
    return [float(v[0]), float(v[2]), float(v[1])]


def robottan_dunyaya(v, yaw_deg):
    th = math.radians(yaw_deg)
    c, s = math.cos(th), math.sin(th)
    return np.array([v[0] * c + v[2] * s, v[1], -v[0] * s + v[2] * c])


def golge_ciz(arka, px, pz, psi, boy, rx, rz, ryaw):
    o = boy / 0.25
    F = np.array([math.sin(psi), math.cos(psi)]); S = np.array([F[1], -F[0]])
    t = np.linspace(0, 2 * math.pi, 40, endpoint=False)
    P = [(px + GOLGE[0] * o * math.cos(a) * F[0] + GOLGE[1] * o * math.sin(a) * S[0], 0.0,
          pz + GOLGE[0] * o * math.cos(a) * F[1] + GOLGE[1] * o * math.sin(a) * S[1]) for a in t]
    Pc = hat.dunya_kamera(P, rx, rz, ryaw)
    if not (Pc[:, 2] > 0.05).all():
        return arka
    uv = hat.kamera_piksel(Pc)
    m = np.zeros(arka.shape[:2], np.uint8)
    cv2.fillPoly(m, [np.round(uv).astype(np.int32)], 255)
    m = cv2.GaussianBlur(m, (0, 0), 4).astype(np.float32)[..., None] / 255 * 0.55
    return (arka * (1 - m)).astype(np.uint8)


def anim_sec(v):
    return "Idle" if v < 0.05 else ("Walk" if v < 0.28 else "Run")


def main():
    modeller = [os.path.abspath(m) for m in sys.argv[1:]]
    adlar = [os.path.splitext(os.path.basename(m))[0] for m in modeller]
    d = np.load(os.path.join(BURA, "..", "hareketli_nesne", "cikti", "on_isle.npz"))
    poz = d["poz"]
    yol = yaratik.yol_tasarla(poz, d["midas_ham"], d["ab"])
    meta, _, _, kare = hat.kayit_oku()

    plan, anim_t = [], 0.0
    R = hat.FRONT_CAM.R
    for i in range(BAS, SON):
        rx, rz, ryaw = poz[i]
        v = float(yol["v"][i])
        anim = anim_sec(v)
        anim_t += (1.0 / yaratik.FPS) * (1.0 if anim == "Idle" else max(v, 0.1) / (0.2 if anim == "Walk" else 0.4))
        px, pz = yol["P"][i]
        plan.append({
            "kam_konum": blender_vec((rx, hat.H_KAM, rz)),
            "kam_sag": blender_vec(robottan_dunyaya(R[:, 0], ryaw)),
            "kam_asagi": blender_vec(robottan_dunyaya(R[:, 1], ryaw)),
            "kam_ileri": blender_vec(robottan_dunyaya(R[:, 2], ryaw)),
            "konum": blender_vec((px, 0.0, pz)),
            "donus": math.pi - float(yol["psi"][i]),  # model -Y'ye bakar
            "anim": anim, "anim_t": anim_t,
        })

    gecici = tempfile.mkdtemp()
    json.dump({"kareler": plan, "gen": hat.PW, "yuk": hat.PH, "fov": 95.0},
              open(os.path.join(gecici, "plan.json"), "w"))
    for m, ad in zip(modeller, adlar):
        k = os.path.join(gecici, ad)
        os.makedirs(k)
        with open(os.path.join(gecici, ad + ".log"), "w") as log:
            r = subprocess.run([BLENDER, "-b", "-P", os.path.join(BURA, "blender_ciz.py"), "--",
                                m, os.path.join(gecici, "plan.json"), k, str(BOY.get(ad, 0.25))] + AGIR,
                               stdout=log, stderr=subprocess.STDOUT)
        if r.returncode or not os.path.exists(os.path.join(k, f"{len(plan) - 1:04d}.png")):
            print(open(os.path.join(gecici, ad + ".log")).read()[-3000:])
            raise SystemExit("Blender hata")
        print(ad, "çizildi", flush=True)

    os.makedirs(os.path.join(BURA, "cikti"), exist_ok=True)
    cikti = os.path.join(BURA, "cikti", f"3b_{'_'.join(adlar)}.mp4")
    W = hat.PW * len(adlar)
    ff = subprocess.Popen(["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "bgr24",
                           "-s", f"{W}x{hat.PH}", "-r", "15", "-i", "-", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                           "-crf", "18", cikti], stdin=subprocess.PIPE)
    for j, i in enumerate(range(BAS, SON)):
        arka = hat.FRONT_CAM.goruntu(kare(i))
        rx, rz, ryaw = poz[i]
        paneller = []
        for ad in adlar:
            ust = cv2.imread(os.path.join(gecici, ad, f"{j:04d}.png"), cv2.IMREAD_UNCHANGED)
            a = ust[:, :, 3:4].astype(np.float32) / 255
            zemin = arka if AGIR else golge_ciz(arka, *yol["P"][i], yol["psi"][i], BOY.get(ad, 0.25), rx, rz, ryaw)
            p = (ust[:, :, :3].astype(np.float32) * a + zemin.astype(np.float32) * (1 - a)).astype(np.uint8)
            cv2.rectangle(p, (0, 0), (hat.PW, 22), (20, 20, 20), -1)
            cv2.putText(p, f"{ad}  {plan[j]['anim']}  kare {i}  {d['kaynak'][i]}", (8, 16),
                        cv2.FONT_HERSHEY_SIMPLEX, 0.5, (230, 230, 230), 1, cv2.LINE_AA)
            paneller.append(p)
        ff.stdin.write(np.hstack(paneller).tobytes())
    ff.stdin.close()
    ff.wait()
    subprocess.run(["rm", "-rf", gecici])
    print("yazıldı:", cikti, SON - BAS, "kare")


if __name__ == "__main__":
    main()
