"""Sayfayı ölçümlerle doldurur, görselleri cikti/sayfa altına toplar ve zip yapar."""
import json
import os
import shutil
import zipfile

B = os.path.dirname(os.path.abspath(__file__))
C = os.path.join(B, "cikti")
S = os.path.join(C, "sayfa")
os.makedirs(os.path.join(S, "img"), exist_ok=True)
os.makedirs(os.path.join(S, "video"), exist_ok=True)


def sy(v, n=1):
    return f"{v:.{n}f}".replace(".", ",")


o = json.load(open(os.path.join(C, "olcumler.json"), encoding="utf-8"))
xf = json.load(open(os.path.join(C, "xfeat_eslesme.json")))
h = open(os.path.join(B, "sayfa", "index.html"), encoding="utf-8").read()

# yer tanıma örnekleri
ornek = []
for n, e in enumerate(o["yer_tanima"]["ornekler"]):
    shutil.copy(os.path.join(C, f"yer_tanima_{n}.jpg"), os.path.join(S, "img", f"yer_tanima_{n}.jpg"))
    ornek.append(
        f'<figure><img src="img/yer_tanima_{n}.jpg" alt="Yer tanıma örneği {n + 1}" loading="lazy">'
        f'<figcaption>Üst: {sy(e["i"] / 15)}. sn. Alt: modelin bulduğu en benzer eski kare, {sy(e["j"] / 15)}. sn '
        f'({sy(e["dt"], 0)} sn önce). İki karenin konumu arası {sy(e["uzak_m"] * 100, 0)} cm.</figcaption></figure>')
h = h.replace("<!--YER_ORNEKLER-->", "\n".join(ornek))
h = h.replace("<!--YER_OZET-->", "Üst ve alt kareler arasında yarım dakikaya yakın zaman var, robot başka yönden ve başka yoldan gelmiş. Eşleşmede işaret ve konum bilgisi kullanılmadı, yalnız görüntünün parmak izi.")

h = h.replace("<!--XFEAT_ALT-->", f"Üst: {sy(xf['kare0'] / 15)}. sn, alt: {sy(xf['kare1'] / 15)}. sn. Arada robot {sy(abs(xf['donus_deg']), 0)}° döndü, {xf['eslesme']} nokta eşleşti. Her çizgi aynı noktanın iki karedeki yeri.")

d = o["duzeltmeler"]
satir = "".join(
    f'<tr><td class="veri">{sy(e["kare"] / 15)} sn</td><td>M{e["id"]}</td><td class="veri">{sy(e["isaretsiz_sn"])} sn</td>'
    f'<td class="veri">{sy(e["konum_farki_cm"], 0)} cm</td><td class="veri">{sy(e["aci_farki_deg"])}°</td></tr>' for e in d)
h = h.replace("<!--DUZELTME_TABLO-->",
              '<table><thead><tr><th>An</th><th>Görülen işaret</th><th>Öncesinde işaretsiz</th><th>Konum farkı</th><th>Yön farkı</th></tr></thead>'
              f"<tbody>{satir}</tbody></table>")
odo = o["odo_hibrit_fark_cm"]["son"]
h = h.replace("<!--KONUM_BAK-->",
              f"Robot 72 sn'de yaklaşık {sy(o['yol_m'])} m yol gitti. Kırmızı iz (hiç işaret kullanılmasa) kaydın sonunda maviden {sy(odo, 0)} cm uzakta. "
              f"Mavi iz işaret görülünce yerine oturuyor. Aşağıdaki tabloda her düzeltme anı: işaret görmeden geçen süre ve o anda biriken fark.")

t = {e["mesafe"]: e for e in o["isaret_titreme"]}
yakin = min(o["isaret_titreme"], key=lambda e: e["mesafe"])
uzak = max(o["isaret_titreme"], key=lambda e: e["mesafe"])
hb = o["hayalet_duran_oynama_px"]
h = h.replace("<!--HAYALET_BAK-->",
              f"Hayalet duvara ya da yere göre kaymıyor. Robot dururken hayaletin ekrandaki yeri kare başına ortanca {sy(hb['ortanca'], 2)} piksel oynuyor (1280×720 görüntüde). "
              f"Duran robotta işaretin ölçülen konumu {sy(yakin['mesafe'])} m'de {sy(yakin['konum_std_cm'])} cm, {sy(uzak['mesafe'])} m'de {sy(uzak['konum_std_cm'])} cm oynuyor.")

for kaynak, hedef in (("kare0000_ham.jpg", "img/ham.jpg"), ("kare0000_kup.jpg", "img/kup.jpg"), ("kare0000_dino.jpg", "img/dino.jpg"),
                      ("xfeat_eslesme.jpg", "img/xfeat_eslesme.jpg"), ("harita_son.png", "img/harita_son.png"),
                      ("gezi_360.mp4", "video/gezi_360.mp4"), ("derinlik.mp4", "video/derinlik.mp4"), ("yon_xfeat.mp4", "video/yon_xfeat.mp4"),
                      ("kusbakisi.mp4", "video/kusbakisi.mp4"), ("konum_harita.mp4", "video/konum_harita.mp4"), ("hayalet.mp4", "video/hayalet.mp4")):
    shutil.copy(os.path.join(C, kaynak), os.path.join(S, hedef))

# yerelde (dosyadan) açılınca da düzgün görünsün diye tam html iskeleti
yerel = "<!doctype html><html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" + h.replace("</style>", "</style></head><body>", 1) + "</body></html>"
open(os.path.join(S, "index.html"), "w", encoding="utf-8").write(h)
open(os.path.join(S, "yerel.html"), "w", encoding="utf-8").write(yerel)

zp = os.path.join(C, "ARobot_sunum.zip")
with zipfile.ZipFile(zp, "w", zipfile.ZIP_STORED) as z:
    z.write(os.path.join(S, "yerel.html"), "ARobot_sunum/index.html")
    for alt in ("img", "video"):
        for f in sorted(os.listdir(os.path.join(S, alt))):
            z.write(os.path.join(S, alt, f), f"ARobot_sunum/{alt}/{f}")
toplam = sum(os.path.getsize(os.path.join(S, a, f)) for a in ("img", "video") for f in os.listdir(os.path.join(S, a)))
print("tamam", round(toplam / 1e6, 1), "MB", {f: round(os.path.getsize(os.path.join(S, "video", f)) / 1e6, 1) for f in os.listdir(os.path.join(S, "video"))})
