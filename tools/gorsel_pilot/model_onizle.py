"""GLB modellerinden önizleme sayfası çizer (pencere/GPU gerekmez).

Her yüze dokudan renk örneklenir, basit ışıkla gölgelenir, iki açıdan (3/4 ön ve 3/4 arka) çizilir.
Kullanım: .venv/bin/python model_onizle.py [model adları...]   -> modeller/onizleme.jpg
"""
import os
import sys

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import trimesh
from mpl_toolkits.mplot3d.art3d import Poly3DCollection

KLASOR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "modeller")
ACILAR = [(-60, "3/4 ön"), (150, "3/4 arka")]  # azimut, derece


def yukle(yol):
    sahne = trimesh.load(yol, force="scene")
    m = trimesh.util.concatenate(list(sahne.dump()))
    v = m.vertices - m.bounds.mean(axis=0)
    v /= np.ptp(m.vertices, axis=0).max()
    yuz = m.faces
    renk = np.full((len(yuz), 3), 0.6)
    gorsel = m.visual
    if isinstance(gorsel, trimesh.visual.TextureVisuals) and gorsel.uv is not None:
        mat = gorsel.material
        doku = getattr(mat, "baseColorTexture", None) or getattr(mat, "image", None)
        if doku is not None:
            d = np.asarray(doku.convert("RGB"), dtype=float) / 255
            uv = gorsel.uv[yuz].mean(axis=1) % 1
            x = (uv[:, 0] * (d.shape[1] - 1)).astype(int)
            y = ((1 - uv[:, 1]) * (d.shape[0] - 1)).astype(int)
            renk = d[y, x]
    return v, yuz, renk


def ciz(ax, v, yuz, renk, azim):
    # glTF Y-yukarı -> matplotlib Z-yukarı
    p = v[:, [0, 2, 1]] * [1, -1, 1]
    tri = p[yuz]
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9
    a = np.radians(azim)
    isik = np.array([np.cos(a) * 0.6, np.sin(a) * 0.6, 0.8])
    isik /= np.linalg.norm(isik)
    golge = 0.45 + 0.55 * np.clip(np.abs(n @ isik), 0, 1)
    ax.add_collection3d(Poly3DCollection(tri, facecolors=np.clip(renk * golge[:, None], 0, 1),
                                         edgecolors="none"))
    ax.set_xlim(-0.5, 0.5); ax.set_ylim(-0.5, 0.5); ax.set_zlim(-0.5, 0.5)
    ax.set_box_aspect((1, 1, 1))
    ax.view_init(elev=12, azim=azim)
    ax.set_axis_off()


def main():
    adlar = sys.argv[1:] or sorted(f[:-4] for f in os.listdir(KLASOR) if f.endswith(".glb"))
    fig = plt.figure(figsize=(len(ACILAR) * 2.6 * 2, 2.8 * -(-len(adlar) // 2)), facecolor="#2a2d35")
    for i, ad in enumerate(adlar):
        v, yuz, renk = yukle(os.path.join(KLASOR, ad + ".glb"))
        for j, (azim, etiket) in enumerate(ACILAR):
            ax = fig.add_subplot(-(-len(adlar) // 2), len(ACILAR) * 2, i * len(ACILAR) + j + 1,
                                 projection="3d", facecolor="#2a2d35")
            ciz(ax, v, yuz, renk, azim)
            ax.set_title(f"{ad} ({len(yuz)} üçgen)" if j == 0 else etiket, color="#ddd", fontsize=9)
    plt.subplots_adjust(0, 0, 1, 0.97, 0, 0.12)
    cikti = os.path.join(KLASOR, "onizleme.jpg")
    fig.savefig(cikti, dpi=110, facecolor=fig.get_facecolor())
    print(cikti)


if __name__ == "__main__":
    main()
