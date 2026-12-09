"""GLB modelleri Mixamo'nun kabul ettiği biçime çevirir: .obj + .mtl + doku, tek .zip.

Mixamo GLB almıyor (FBX, OBJ, ZIP). OBJ dokusuz gelirse gri görünür, o yüzden üçü bir zipte.
Kullanım: .venv/bin/python iskelet/mixamo_hazirla.py <model adları...>  -> iskelet/mixamo_girdi/<ad>.zip
"""
import io
import os
import sys
import zipfile

import trimesh
from trimesh.exchange.obj import export_obj

KOK = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CIKTI = os.path.join(KOK, "iskelet", "mixamo_girdi")
os.makedirs(CIKTI, exist_ok=True)

for ad in sys.argv[1:]:
    sahne = trimesh.load(os.path.join(KOK, "modeller", ad + ".glb"), force="scene")
    mesh = trimesh.util.concatenate(list(sahne.dump()))
    mesh.apply_scale(1.0 / mesh.extents[1])  # boy 1 birim, Mixamo ölçeği kendisi ayarlıyor
    obj, dosyalar = export_obj(mesh, include_texture=True, return_texture=True, mtl_name=ad + ".mtl")
    yol = os.path.join(CIKTI, ad + ".zip")
    with zipfile.ZipFile(yol, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr(ad + ".obj", obj)
        for isim, veri in dosyalar.items():
            if isim.endswith(".mtl"):  # trimesh Kd 0.4 yazıyor, doku karanlık görünmesin
                veri = veri.replace(b"Kd 0.40000000 0.40000000 0.40000000", b"Kd 1.0 1.0 1.0")
            z.writestr(isim, veri)
    print(ad, sorted([ad + ".obj"] + list(dosyalar)), os.path.getsize(yol) // 1024, "KB")
