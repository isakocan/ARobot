"""Tılsım madalyonu hattının testleri. Çalıştırma (tools/gorsel_pilot içinden):
    .venv/bin/python -m pytest tilsim/test_tilsim.py -v
"""
import sys
from pathlib import Path

import cv2
import pytest

sys.path.insert(0, str(Path(__file__).parent))
import json  # noqa: E402

import numpy as np  # noqa: E402
from tilsim_hazirla import KONSEPT, ceyrek, hazirla, isima, renk_duraklari, siluet, yukseklik  # noqa: E402


@pytest.fixture(scope="module")
def img():
    return cv2.imread(str(KONSEPT))


@pytest.fixture(scope="module")
def c(img):
    return [ceyrek(img, i) for i in range(4)]


@pytest.fixture(scope="module")
def m(c):
    return siluet(c[0])


def test_ceyrekler_ayni_boyutta_kare(c):
    assert all(x.shape == c[0].shape for x in c) and c[0].shape[0] == c[0].shape[1]


def test_siluet_ortayi_kapsar_kenara_degmez(m):
    h, w = m.shape
    assert m[h // 2, w // 2]
    assert not m[0, :].any() and not m[-1, :].any() and not m[:, 0].any() and not m[:, -1].any()
    assert 0.25 < m.mean() < 0.70


# Dış alev çerçevesinin uçları (kırpılmış karede y, x; konseptte elle ölçüldü). Küçük boyutta
# en çok bu dış hat okunduğu için siluet bunları kapsamalı.
ALEV_UCLARI = {"alt": (600, 330), "sol": (340, 110), "sag": (320, 545), "ust": (75, 318)}


@pytest.mark.parametrize("ad", ALEV_UCLARI)
def test_siluet_dis_alev_cercevesini_kapsar(m, ad):
    y, x = ALEV_UCLARI[ad]
    assert m[y - 12:y + 13, x - 12:x + 13].any(), ad


def test_siluet_granit_kosesini_almaz(m):
    # Madalyonun sağ altında, çerçevenin dışında kalan granit
    assert not m[600:660, 560:660].any()


@pytest.fixture(scope="module")
def y(c, m):
    return yukseklik(c[0], m, 128)


def test_yukseklik_maske_disinda_sifir_icinde_aralikta(y, m):
    mk = cv2.resize(m.astype(np.uint8), y.shape[::-1], interpolation=cv2.INTER_NEAREST).astype(bool)
    assert y[~mk].max() == 0 and 0.0 <= y.min() and y.max() <= 1.0 and y[mk].std() > 0.05


def test_isima_mavi_ceyrekte_hayalet_bolgesinde_yuksek(c, m):
    i = isima(c[0], c[2], m)
    assert i[m].mean() > i[~m].mean() and i.max() > 0.5


def test_renk_duraklari_ton_sirasi(c, m):
    r = renk_duraklari(c, m)
    assert r["soluk_mavi"][2] > r["soluk_mavi"][0]        # mavi baskın
    assert r["mavi_mor"][2] > r["mavi_mor"][1]
    assert r["kizil"][0] > r["kizil"][2]                   # kırmızı baskın


def test_hazirla_dosyalari_yazar(tmp_path):
    hazirla(tmp_path)
    for ad in ("albedo.png", "normal.png", "isima.png", "maske.png", "yukseklik.npy", "renkler.json"):
        assert (tmp_path / ad).exists(), ad
    alb = cv2.imread(str(tmp_path / "albedo.png"), cv2.IMREAD_UNCHANGED)
    assert alb.shape == (512, 512, 4)
    mk = cv2.imread(str(tmp_path / "maske.png"), cv2.IMREAD_GRAYSCALE) > 127
    assert (alb[..., 3][~mk] == 0).all()
    # Alevler arasından giren pembe granit görünmesin: madalyon dokusu az doygun
    hsv = cv2.cvtColor(alb[..., :3], cv2.COLOR_BGR2HSV)
    assert hsv[..., 1][mk].mean() < 30
    assert set(json.loads((tmp_path / "renkler.json").read_text())) == {"soluk_mavi", "mavi_mor", "kizil"}


# --- Task 3: kabartma mesh ve GLB ---
import trimesh  # noqa: E402
from tilsim_mesh import glb_yaz, kabartma  # noqa: E402


@pytest.fixture(scope="module")
def haritalar(tmp_path_factory):
    d = tmp_path_factory.mktemp("haritalar")
    hazirla(d)
    return d


def test_kabartma_boyut_ve_ucgen(y, m):
    mesh = kabartma(y, m)
    assert 4000 <= len(mesh.faces) <= 9000
    assert abs(max(mesh.extents[:2]) - 0.19) < 1e-3 and mesh.extents[2] <= 0.021
    assert mesh.visual.uv.min() >= 0 and mesh.visual.uv.max() <= 1


def test_kabartma_on_yuz_kameraya_bakar(y, m):
    mesh = kabartma(y, m)
    # Ön yüz +Z: yüzlerin çoğu (kabartma) +Z yönüne bakan normallere sahip olmalı, merkez orijinde
    assert (mesh.face_normals[:, 2] > 0.5).sum() > (mesh.face_normals[:, 2] < -0.5).sum() * 0.8
    assert np.allclose(mesh.bounds.mean(axis=0)[:2], 0, atol=2e-3)


def test_glb_geri_okunur(tmp_path, y, m, haritalar):
    glb_yaz(kabartma(y, m), haritalar / "albedo.png", tmp_path / "t.glb")
    assert len(trimesh.load(tmp_path / "t.glb", force="mesh").faces) > 0


def test_glb_dis_hatti_doku_saydamligiyla_keser(tmp_path, y, m, haritalar):
    # Izgara mesh'in kenarı merdivenli; asıl keskin dış hat dokunun alfa kanalından gelmeli
    import json as _json
    import struct
    glb_yaz(kabartma(y, m), haritalar / "albedo.png", tmp_path / "t.glb")
    veri = (tmp_path / "t.glb").read_bytes()
    uzunluk = struct.unpack_from("<I", veri, 12)[0]
    gltf = _json.loads(veri[20:20 + uzunluk])
    mat = gltf["materials"][0]
    assert mat.get("alphaMode") == "MASK" and 0.3 <= mat.get("alphaCutoff", 0.5) <= 0.7
    doku = trimesh.load(tmp_path / "t.glb", force="mesh").visual.material.baseColorTexture
    assert doku.mode == "RGBA"


def test_kabartma_siluetin_tamamini_kaplar(y, m):
    # Mesh, siluetin dışına taşan pay bırakmalı ki alfa kesimi kenarı tamamen çizebilsin
    mesh = kabartma(y, m)
    on = mesh.faces[(mesh.vertices[mesh.faces][:, :, 2] > 0).all(axis=1)]   # ön yüz: köşeleri z > 0
    n = 256
    kapsam = np.zeros((n, n), np.uint8)
    for tri in mesh.visual.uv[on]:
        p = np.round(np.column_stack([tri[:, 0] * (n - 1), (1 - tri[:, 1]) * (n - 1)])).astype(np.int32)
        cv2.fillConvexPoly(kapsam, p, 1)
    mk = cv2.resize(m.astype(np.uint8), (n, n), interpolation=cv2.INTER_NEAREST).astype(bool)
    assert kapsam[mk].mean() > 0.995


def test_glb_yuzey_normallerini_icerir(tmp_path, y, m, haritalar):
    # Normal yoksa ışık sekmez, model siyah görünür (önizlemede yaşandı)
    import json as _json
    import struct
    glb_yaz(kabartma(y, m), haritalar / "albedo.png", tmp_path / "t.glb")
    veri = (tmp_path / "t.glb").read_bytes()
    gltf = _json.loads(veri[20:20 + struct.unpack_from("<I", veri, 12)[0]])
    assert "NORMAL" in gltf["meshes"][0]["primitives"][0]["attributes"]


# --- Kenar alevleri: siluet kenarından çıkan efektin verileri ---
from tilsim_efekt import hale_dokusu, isi_alani, kenar_noktalari, uv_model_donusumu  # noqa: E402


@pytest.fixture(scope="module")
def mesh(y, m):
    return kabartma(y, m)


def _uv_icinde(m, x, y_, don):
    # model XY -> maske pikseli
    (ax, bx), (ay, by) = don
    u, v = (x - bx) / ax, (y_ - by) / ay
    n = m.shape[0]
    j, i = int(round(u * (n - 1))), int(round((1 - v) * (n - 1)))
    return 0 <= i < n and 0 <= j < n and m[i, j]


def test_uv_model_donusumu_koseleri_tutar(mesh):
    (ax, bx), (ay, by) = uv_model_donusumu(mesh)
    tahmin = np.column_stack([mesh.visual.uv[:, 0] * ax + bx, mesh.visual.uv[:, 1] * ay + by])
    assert np.abs(tahmin - mesh.vertices[:, :2]).max() < 1e-6


def test_kenar_noktalari_siluet_cevresinde_ve_disa_bakar(m, mesh):
    k = kenar_noktalari(m, mesh, adet=96)
    assert k.shape == (96, 4)
    assert np.allclose(np.linalg.norm(k[:, 2:], axis=1), 1, atol=1e-3)
    don = uv_model_donusumu(mesh)
    # Noktalar çentikleri kapatan dış zarftadır: dışarı 4 mm hep boşluk, içeri 12 mm çoğunlukla madalyon
    dis = np.mean([not _uv_icinde(m, x + nx * 0.004, yy + ny * 0.004, don) for x, yy, nx, ny in k])
    ic = np.mean([_uv_icinde(m, x - nx * 0.012, yy - ny * 0.012, don) for x, yy, nx, ny in k])
    assert dis > 0.97 and ic > 0.9


def test_kenar_normalleri_komsuyla_uyumlu(m, mesh):
    # Çentiğe dalan, yana ya da içe dönen normal olmasın: komşu normaller 50 dereceden fazla ayrılmaz
    k = kenar_noktalari(m, mesh, adet=96)
    n = k[:, 2:]
    cos = np.sum(n * np.roll(n, 1, axis=0), axis=1)
    assert cos.min() > np.cos(np.radians(50))


def test_kenar_noktalari_cevreye_esit_yayilir(m, mesh):
    k = kenar_noktalari(m, mesh, adet=96)
    ara = np.linalg.norm(np.diff(np.vstack([k[:, :2], k[:1, :2]]), axis=0), axis=1)
    assert ara.max() < 3 * np.median(ara)


def test_hale_kenarda_parlak_uzakta_sonuk(m, mesh):
    doku, kutu = hale_dokusu(m, mesh, boyut=256)
    assert doku.shape == (256, 256) and doku.dtype == np.uint8
    x0, y0, x1, y1 = kutu
    assert x1 - x0 > mesh.extents[0] * 1.2 and y1 - y0 > mesh.extents[1] * 1.2
    assert doku[0, :].max() < 8 and doku[:, 0].max() < 8          # kenarlarda sıfıra iner
    assert doku[128, 128] > 150                                    # madalyonun arkası dolu


def test_isi_alani_hale_ile_ayni_kutuda(m, mesh):
    isi, kutu = isi_alani(m, mesh, boyut=256)
    _, hale_kutu = hale_dokusu(m, mesh, boyut=256)
    assert isi.shape == (256, 256) and isi.dtype == np.uint8
    assert np.allclose(kutu, hale_kutu)


def test_isi_alani_kenarlarda_sifir_iceride_dolu(m, mesh):
    isi, _ = isi_alani(m, mesh, boyut=256)
    assert max(isi[0].max(), isi[-1].max(), isi[:, 0].max(), isi[:, -1].max()) < 8
    assert isi[128, 128] > 240


def test_isi_alani_yukari_uzun_asagi_kisa(m, mesh):
    # Ateş yükselir: siluetin üstünde ısı aynı uzaklıkta altındakinden çok daha yüksek
    isi, _ = isi_alani(m, mesh, boyut=256)
    sutun = isi[:, 128].astype(float)
    dolu = np.nonzero(sutun > 240)[0]
    ust, alt = dolu.min(), dolu.max()
    r = 14
    assert sutun[ust - r] > 2.5 * max(sutun[alt + r], 1)
    assert sutun[ust - r] > 60


# --- Sadeleştirme: yan hayaletler kalkar, canavar ortalanıp büyür, çerçeve aynen kalır ---
from tilsim_hazirla import HAYALETLER, IC_ELIPS, CANAVAR_MERKEZ, YAKINLASTIRMA, sadelestir  # noqa: E402


@pytest.fixture(scope="module")
def sade(c):
    return sadelestir(c[0])


def _en_iyi_eslesme(goruntu, sablon):
    g = cv2.cvtColor(goruntu, cv2.COLOR_BGR2GRAY)
    s = cv2.cvtColor(sablon, cv2.COLOR_BGR2GRAY)
    r = cv2.matchTemplate(g, s, cv2.TM_CCOEFF_NORMED)
    _, enb, _, yer = cv2.minMaxLoc(r)
    return enb, (yer[0] + s.shape[1] / 2, yer[1] + s.shape[0] / 2)


@pytest.mark.parametrize("i", range(4))
def test_hayalet_ne_eski_ne_buyumus_boyutta_bulunur(c, sade, i):
    (x, y), (ax, ay) = HAYALETLER[i]
    sablon = c[0][y - ay:y + ay, x - ax:x + ax]
    assert _en_iyi_eslesme(c[0], sablon)[0] > 0.99          # şablon doğru yerden alınmış
    buyuk = cv2.resize(sablon, None, fx=YAKINLASTIRMA, fy=YAKINLASTIRMA, interpolation=cv2.INTER_CUBIC)
    # Yalnız madalyonun iç boşluğunda aranır (dışarıdaki granit deseni rastgele eşleşebilir)
    (cx, cy), (a, b) = IC_ELIPS
    ic = sade[cy - b:cy + b, cx - a:cx + a]
    assert _en_iyi_eslesme(ic, sablon)[0] < 0.55
    assert _en_iyi_eslesme(ic, buyuk)[0] < 0.55


def test_dis_cerceve_aynen_kalir(c, sade):
    (cx, cy), (a, b) = IC_ELIPS
    yy, xx = np.mgrid[:sade.shape[0], :sade.shape[1]]
    disari = ((xx - cx) / a) ** 2 + ((yy - cy) / b) ** 2 > 1.0
    fark = np.abs(sade.astype(int) - c[0].astype(int))[disari]
    assert fark.mean() < 1.0


def test_canavar_ortalanir_ve_buyur(c, sade):
    kafa = c[0][215:290, 238:298]                             # canavarın kafası
    buyuk = cv2.resize(kafa, None, fx=YAKINLASTIRMA, fy=YAKINLASTIRMA, interpolation=cv2.INTER_CUBIC)
    skor, yer = _en_iyi_eslesme(sade, buyuk)
    (cx, cy), _ = IC_ELIPS
    mx, my = CANAVAR_MERKEZ
    beklenen = (cx + YAKINLASTIRMA * (268 - mx), cy + YAKINLASTIRMA * (252.5 - my))
    assert skor > 0.8
    assert np.hypot(yer[0] - beklenen[0], yer[1] - beklenen[1]) < 6


def test_hazirla_sadelestirilmis_madalyonu_kullanir(tmp_path, c, m):
    hazirla(tmp_path)
    alb = cv2.imread(str(tmp_path / "albedo.png"), cv2.IMREAD_UNCHANGED)[..., :3]
    beklenen = cv2.resize(sadelestir(c[0]), (512, 512), interpolation=cv2.INTER_AREA)
    eski = cv2.resize(c[0], (512, 512), interpolation=cv2.INTER_AREA)
    gri = lambda x: cv2.cvtColor(x, cv2.COLOR_BGR2GRAY).astype(float)
    mk = cv2.resize(m.astype(np.uint8), (512, 512), interpolation=cv2.INTER_NEAREST).astype(bool)
    assert np.abs(gri(alb) - gri(beklenen))[mk].mean() < np.abs(gri(alb) - gri(eski))[mk].mean() / 2


def test_kenar_json_unity_icin_duz_dizi_icerir(tmp_path, m, mesh):
    # Unity'nin JsonUtility'si iç içe dizi okuyamaz: noktalar düz dizi olarak da yazılır
    from tilsim_efekt import efekt_yaz
    efekt_yaz(m, mesh, tmp_path)
    veri = json.loads((tmp_path / "kenar.json").read_text())
    assert len(veri["noktalar_duz"]) == 4 * len(veri["noktalar"])
    assert veri["noktalar_duz"][:4] == veri["noktalar"][0]
    assert len(veri["hale_kutu"]) == 4
