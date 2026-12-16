"""Tılsım yükseklik haritasından kabartma madalyon mesh'i ve GLB üretir.

Kullanım (tools/gorsel_pilot içinden):
    .venv/bin/python tilsim/tilsim_mesh.py
Çıktılar: unity/Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon.glb
          ve aynı klasöre tilsim_madalyon_{albedo,normal,isima,hale,isi}.png,
          tilsim_madalyon_kenar.json (kenar alevi verileri)
"""
from __future__ import annotations

import shutil
import sys
from pathlib import Path

import cv2
import numpy as np
import trimesh
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
from tilsim_efekt import efekt_yaz  # noqa: E402
from tilsim_hazirla import KONSEPT, ceyrek, hazirla, siluet  # noqa: E402

UNITY_ESYALAR = Path(__file__).resolve().parent / "cikti" / "eski_gumus"   # eski gümüş madalyon: oyundaki pirinç madalyonun (pirinc/) üstüne yazmaz


def kabartma(yuk: np.ndarray, maske: np.ndarray, izgara: int = 64, cap: float = 0.19,
             kabartma_m: float = 0.012, kalinlik: float = 0.008) -> trimesh.Trimesh:
    """Ön yüzü kabartmalı (+Z), arkası düz, kenarı kapalı madalyon. Merkez orijinde,
    en büyük XY boyutu `cap`. UV ızgaradan (doku kareyi tam kaplar)."""
    n = izgara
    # Siluete değen her hücre + bir hücre pay: keskin dış hattı dokunun alfa kesimi çizer
    ic = cv2.resize(maske.astype(np.float32), (n, n), interpolation=cv2.INTER_AREA) > 0.0
    ic = cv2.dilate(ic.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    h = cv2.resize(yuk.astype(np.float32), (n, n), interpolation=cv2.INTER_AREA)
    ii, jj = np.mgrid[:n, :n]
    on = (ii * n + jj)                       # ön köşe indisi
    arka_kayma = n * n
    xy = np.stack([jj / (n - 1), -ii / (n - 1)], axis=-1).reshape(-1, 2)
    z_on = (kalinlik / 2 + h * kabartma_m).reshape(-1)
    z_arka = np.full(n * n, -kalinlik / 2)
    v = np.vstack([np.column_stack([xy, z_on]), np.column_stack([xy, z_arka])])
    uv1 = np.column_stack([jj.reshape(-1) / (n - 1), 1 - ii.reshape(-1) / (n - 1)])
    uv = np.vstack([uv1, uv1])

    ucgen = []
    for a, b, c in (((0, 0), (1, 0), (0, 1)), ((1, 0), (1, 1), (0, 1))):
        i0, j0 = ii[:-1, :-1], jj[:-1, :-1]
        ka, kb, kc = [(i0 + d[0], j0 + d[1]) for d in (a, b, c)]
        tamam = ic[ka] & ic[kb] & ic[kc]
        ucgen.append(np.column_stack([on[ka][tamam], on[kb][tamam], on[kc][tamam]]))
    on_yuz = np.vstack(ucgen)                               # +Z'den bakınca saat yönü tersi
    arka_yuz = on_yuz[:, ::-1] + arka_kayma

    # Kenar duvarları: ön yüzde tek üçgene ait kenarlar (a→b, iç taraf solda)
    kenar = np.vstack([on_yuz[:, [0, 1]], on_yuz[:, [1, 2]], on_yuz[:, [2, 0]]])
    anahtar = np.sort(kenar, axis=1)
    _, ters, say = np.unique(anahtar, axis=0, return_inverse=True, return_counts=True)
    sinir = kenar[say[ters.reshape(-1)] == 1]
    a, b = sinir[:, 0], sinir[:, 1]
    duvar = np.vstack([np.column_stack([a, a + arka_kayma, b + arka_kayma]),
                       np.column_stack([a, b + arka_kayma, b])])

    yuzler = np.vstack([on_yuz, arka_yuz, duvar])
    kullanilan = np.unique(yuzler)
    yeni = -np.ones(len(v), int)
    yeni[kullanilan] = np.arange(len(kullanilan))
    v, uv, yuzler = v[kullanilan], uv[kullanilan], yeni[yuzler]

    alt, ust = v[:, :2].min(0), v[:, :2].max(0)
    olcek = cap / float((ust - alt).max())
    v[:, :2] = (v[:, :2] - (alt + ust) / 2) * olcek
    return trimesh.Trimesh(v, yuzler, visual=trimesh.visual.TextureVisuals(uv=uv), process=False)


def _kenari_doldur(rgba: np.ndarray, tur: int = 12) -> np.ndarray:
    """Saydam piksellere komşu rengi yayar (doku kenarında siyah sızmasın)."""
    rgb, a = rgba[..., :3].copy(), rgba[..., 3] > 0
    for _ in range(tur):
        genis = cv2.dilate(rgb, np.ones((3, 3), np.uint8))
        rgb[~a] = genis[~a]
        a = cv2.dilate(a.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
    return rgb


def glb_yaz(mesh: trimesh.Trimesh, albedo_png: Path, hedef: Path) -> None:
    """Albedoyu (alfa = siluet) base color dokusu olarak gömüp GLB yazar; alfa kesimli metal malzeme."""
    rgba = cv2.imread(str(albedo_png), cv2.IMREAD_UNCHANGED)
    rgb = cv2.cvtColor(_kenari_doldur(rgba), cv2.COLOR_BGR2RGB)
    doku = Image.fromarray(np.dstack([rgb, rgba[..., 3]]), "RGBA")
    malzeme = trimesh.visual.material.PBRMaterial(
        name="Tilsim_Madalyon", baseColorTexture=doku, alphaMode="MASK", alphaCutoff=0.5,
        metallicFactor=0.85, roughnessFactor=0.4)
    kopya = mesh.copy()
    kopya.visual = trimesh.visual.TextureVisuals(uv=mesh.visual.uv, material=malzeme)
    Path(hedef).parent.mkdir(parents=True, exist_ok=True)
    kopya.export(str(hedef), file_type="glb", include_normals=True)


if __name__ == "__main__":
    cikti = Path(__file__).resolve().parent / "cikti"
    hazirla(cikti)
    m = siluet(ceyrek(cv2.imread(str(KONSEPT)), 0))
    mesh = kabartma(np.load(cikti / "yukseklik.npy"), m)
    glb_yaz(mesh, cikti / "albedo.png", UNITY_ESYALAR / "tilsim_madalyon.glb")
    efekt_yaz(m, mesh, cikti)
    for ad in ("albedo", "normal", "isima", "hale", "isi"):
        shutil.copy(cikti / f"{ad}.png", UNITY_ESYALAR / f"tilsim_madalyon_{ad}.png")
    shutil.copy(cikti / "kenar.json", UNITY_ESYALAR / "tilsim_madalyon_kenar.json")
    shutil.copy(UNITY_ESYALAR / "tilsim_madalyon.glb", cikti / "tilsim_madalyon.glb")
    print(f"{len(mesh.faces)} üçgen, boyut {np.round(mesh.extents, 4)} -> {UNITY_ESYALAR}")
