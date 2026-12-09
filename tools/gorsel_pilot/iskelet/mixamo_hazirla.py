"""GLB modelleri Mixamo'nun kabul ettiği biçime çevirir: .obj + .mtl + doku, tek .zip.

Mixamo GLB almıyor (FBX, OBJ, ZIP). OBJ dokusuz gelirse gri görünür, o yüzden üçü bir zipte.
Kullanım: .venv/bin/python iskelet/mixamo_hazirla.py <model adları...>  -> iskelet/mixamo_girdi/<ad>.zip
"""
import io
import os
import sys
import zipfile

import numpy as np
import trimesh
from trimesh.exchange.obj import export_obj

KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CIKTI = os.path.join(KOK, "iskelet", "mixamo_girdi")
os.makedirs(CIKTI, exist_ok=True)


def kirintilari_at(mesh, oran=0.02):
    """Ana gövdeden kopuk küçük parçaları siler (TRELLIS kırıntıları rig'i bozuyor).

    Bağlılık konuma göre bulunur, UV dikişleri parça saydırmasın. Doku/UV korunur.
    """
    g = trimesh.Trimesh(mesh.vertices, mesh.faces, process=False)
    g.merge_vertices(digits_vertex=5)
    etiket = trimesh.graph.connected_component_labels(g.face_adjacency, node_count=len(g.faces))
    sayi = np.bincount(etiket)
    tut = sayi[etiket] >= oran * len(g.faces)
    mesh.update_faces(tut)
    mesh.remove_unreferenced_vertices()
    print(f"  kırıntı: {(~tut).sum()} yüz silindi, {len(sayi)} parçadan {(sayi >= oran * len(g.faces)).sum()} kaldı")
    return mesh


def dikissiz_obj(mesh, ad):
    """OBJ'yi konumları paylaşarak yazar, UV ayrı indisle (v/vt).

    trimesh doku dikişinde köşeyi kopyalayıp ayrı 'v' yazıyor, Mixamo modeli yüzlerce kopuk
    parça görüp rig'de "Unknown error while generating motion" veriyor.
    """
    _, ters = np.unique(np.round(mesh.vertices, 5), axis=0, return_inverse=True)
    ters = ters.ravel()
    konum = np.zeros((ters.max() + 1, 3))
    konum[ters] = mesh.vertices
    uv = mesh.visual.uv
    satir = [f"mtllib {ad}.mtl", "usemtl material_0"]
    satir += [f"v {x:.6f} {y:.6f} {z:.6f}" for x, y, z in konum]
    satir += [f"vt {u:.6f} {v:.6f}" for u, v in uv]
    satir += ["f " + " ".join(f"{ters[i] + 1}/{i + 1}" for i in yuz) for yuz in mesh.faces]
    return "\n".join(satir) + "\n"


for ad in sys.argv[1:]:
    sahne = trimesh.load(os.path.join(KOK, "modeller", ad + ".glb"), force="scene")
    mesh = trimesh.util.concatenate(list(sahne.dump()))
    mesh = kirintilari_at(mesh)
    mesh.apply_scale(1.0 / mesh.extents[1])  # boy 1 birim. 170 yapınca Mixamo kamerası modeli kırpıyor
    _, dosyalar = export_obj(mesh, include_texture=True, return_texture=True, mtl_name=ad + ".mtl")
    obj = dikissiz_obj(mesh, ad)
    yol = os.path.join(CIKTI, ad + ".zip")
    with zipfile.ZipFile(yol, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr(ad + ".obj", obj)
        for isim, veri in dosyalar.items():
            if isim.endswith(".mtl"):  # trimesh Kd 0.4 yazıyor, doku karanlık görünmesin
                veri = veri.replace(b"Kd 0.40000000 0.40000000 0.40000000", b"Kd 1.0 1.0 1.0")
            z.writestr(isim, veri)
    print(ad, sorted([ad + ".obj"] + list(dosyalar)), os.path.getsize(yol) // 1024, "KB")
