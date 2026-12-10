"""tools/gorsel_pilot'taki son hâl GLB'leri Unity projesine aktarır.

glTFast WebP dokuları (EXT_texture_webp) açamıyor: bu betik WebP dokuları PNG'ye çevirip GLB'yi yeniden yazar.
Hangi kaynağın hangi Unity modeline gittiği aşağıdaki listelerde. Model değişince listeyi güncelleyip yeniden çalıştır:

    python tools/unity_aktar/modelleri_aktar.py

Gerekenler: numpy, opencv-python-headless.
"""
import json
import os
import struct
import sys

import cv2
import numpy as np

KOK = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
GP = os.path.join(KOK, "tools", "gorsel_pilot")
HEDEF = os.path.join(KOK, "unity", "Assets", "_Project", "Art", "Modeller")

# Yaratık adı -> kodla animasyonlu son hâl (tools/gorsel_pilot/DURUM.md)
YARATIKLAR = {
    "Karakoncolos": "iskelet/insansi_cikti/karakoncolos_kod.glb",
    "Kobold": "iskelet/insansi_cikti/kobold_kod.glb",
    "Gremlin": "iskelet/insansi_cikti/gremlin_kod.glb",  # gremlin_kod_v2 iskeletsiz, animasyonsuz
    "Ifrit": "iskelet/insansi_cikti/ifrit_v2_kod.glb",
    "Barghest": "iskelet/m2m_cikti/barghest_yatay_kod.glb",
    "Changeling": "iskelet/insansi_cikti/changeling_kod.glb",
    "Lampad": "iskelet/insansi_cikti/lampad_kod.glb",
    "Dullahan": "iskelet/insansi_cikti/dullahan_binmis.glb",
    "Kikimora": "iskelet/insansi_cikti/kikimora_kod.glb",
    "Wisp": "modeller/wisp_v2.glb",  # iskeletsiz, süzülme Unity'de kodla
}
ESYA_KLASORU = "modeller_kod"  # 21 alet ve eşya, hepsi aynı adla


def glb_oku(yol):
    b = open(yol, "rb").read()
    sihir, surum, _ = struct.unpack_from("<III", b, 0)
    assert sihir == 0x46546C67 and surum == 2, f"{yol}: GLB 2.0 değil"
    i, js, bin_ = 12, None, b""
    while i < len(b):
        n, tur = struct.unpack_from("<II", b, i)
        parca = b[i + 8:i + 8 + n]
        if tur == 0x4E4F534A:
            js = json.loads(parca)
        elif tur == 0x004E4942:
            bin_ = parca
        i += 8 + n
    return js, bin_


def glb_yaz(yol, js, bin_):
    j = json.dumps(js, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    j += b" " * (-len(j) % 4)
    bin_ += b"\0" * (-len(bin_) % 4)
    toplam = 12 + 8 + len(j) + (8 + len(bin_) if bin_ else 0)
    with open(yol, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, toplam))
        f.write(struct.pack("<II", len(j), 0x4E4F534A) + j)
        if bin_:
            f.write(struct.pack("<II", len(bin_), 0x004E4942) + bin_)


def webp_png(js, bin_):
    """WebP görüntüleri PNG'ye çevirir, bufferView'ları yeniden dizer. Değişiklik sayısını döndürür."""
    goruntuler = js.get("images", [])
    yeni_veri = {}
    for g in goruntuler:
        if g.get("mimeType") == "image/webp" and "bufferView" in g:
            bv = js["bufferViews"][g["bufferView"]]
            ham = bin_[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]
            im = cv2.imdecode(np.frombuffer(ham, np.uint8), cv2.IMREAD_UNCHANGED)
            if im is None:
                raise RuntimeError("WebP çözülemedi")
            ok, png = cv2.imencode(".png", im)
            assert ok
            yeni_veri[g["bufferView"]] = png.tobytes()
            g["mimeType"] = "image/png"
    for t in js.get("textures", []):
        ek = t.get("extensions", {}).pop("EXT_texture_webp", None)
        if ek is not None:
            t["source"] = ek["source"]
        if "extensions" in t and not t["extensions"]:
            del t["extensions"]
    for k in ("extensionsUsed", "extensionsRequired"):
        if k in js:
            js[k] = [e for e in js[k] if e != "EXT_texture_webp"]
            if not js[k]:
                del js[k]
    if not yeni_veri:
        return 0, bin_
    parcalar, ofset = [], 0
    for i, bv in enumerate(js["bufferViews"]):
        veri = yeni_veri.get(i)
        if veri is None:
            veri = bin_[bv.get("byteOffset", 0):bv.get("byteOffset", 0) + bv["byteLength"]]
        dolgu = -ofset % 4
        parcalar.append(b"\0" * dolgu + veri)
        ofset += dolgu
        bv["byteOffset"] = ofset
        bv["byteLength"] = len(veri)
        ofset += len(veri)
    yeni = b"".join(parcalar)
    js["buffers"][0]["byteLength"] = len(yeni)
    return len(yeni_veri), yeni


def aktar(kaynak, hedef):
    js, bin_ = glb_oku(kaynak)
    n, bin_ = webp_png(js, bin_)
    os.makedirs(os.path.dirname(hedef), exist_ok=True)
    glb_yaz(hedef, js, bin_)
    print(f"{os.path.relpath(hedef, KOK)}  <- {os.path.relpath(kaynak, KOK)}"
          f"  anim {len(js.get('animations', []))}, deri {len(js.get('skins', []))}, webp->png {n}")


def main():
    for ad, yol in YARATIKLAR.items():
        aktar(os.path.join(GP, yol), os.path.join(HEDEF, "Yaratiklar", ad + ".glb"))
    esyalar = sorted(f for f in os.listdir(os.path.join(GP, ESYA_KLASORU)) if f.endswith(".glb"))
    for f in esyalar:
        aktar(os.path.join(GP, ESYA_KLASORU, f), os.path.join(HEDEF, "Esyalar", f))
    print(f"{len(YARATIKLAR)} yaratık, {len(esyalar)} eşya aktarıldı")


if __name__ == "__main__":
    sys.exit(main())
