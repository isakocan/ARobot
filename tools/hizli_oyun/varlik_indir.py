"""Hızlı oyunun ücretsiz varlıklarını resmî kaynaklarından indirir. Yalnız standart kütüphane, var olanı yeniden indirmez.
   python tools/hizli_oyun/varlik_indir.py unity/Assets/HizliOyun/Varlik     oyun için hepsi (~30 MB indirme)
   python tools/hizli_oyun/varlik_indir.py tools/hizli_oyun/onizleme/model --duz     önizleme sayfası için yalnız modeller
Lisans: yazı tipi OFL, gerisi CC0. Adresler ve sahipleri docs/hizli-oyun/6-kaynaklar.md içinde."""
import io, os, sys, urllib.request, zipfile
OGA = "https://opengameart.org/sites/default/files/"
KENNEY = "https://raw.githubusercontent.com/KenneyNL/Starter-Kit-Racing/HEAD/"
FONT = "https://raw.githubusercontent.com/google/fonts/main/ofl/kanit/"
MODEL = ["vehicle-truck-red.glb", "vehicle-truck-green.glb", "vehicle-truck-purple.glb", "vehicle-truck-yellow.glb", "vehicle-motorcycle.glb", "Textures/colormap.png"]
TEK = {f"Araclar/{m}": KENNEY + "models/" + m for m in MODEL} | {f"Ses/{s}.ogg": KENNEY + f"audio/{s}.ogg" for s in ("engine", "skid", "impact")} | {
    "Font/Kanit-BlackItalic.ttf": FONT + "Kanit-BlackItalic.ttf", "Font/Kanit-ExtraBold.ttf": FONT + "Kanit-ExtraBold.ttf", "Font/OFL.txt": FONT + "OFL.txt",
    "Muzik/yaris.ogg": OGA + "S31-Winning%20the%20Race.ogg", "Muzik/av.mp3": OGA + "happy_adveture.mp3", "Muzik/menu.mp3": OGA + "midnight_cruiser_0.mp3"}
PAKET = {"Yaratiklar": (OGA + "cute_animated_monsters_-_aug_2020.zip", lambda y: ("/FBX/" in y and y.endswith(".fbx")) or ("/Textures/" in y and y.endswith(".png"))),
         "Ses/dijital": (OGA + "Digital_SFX_Set.zip", lambda y: y.lower().endswith((".ogg", ".mp3", ".wav"))), "Ses/arayuz": (OGA + "UI_SFX_Set.zip", lambda y: y.lower().endswith((".ogg", ".mp3", ".wav"))),
         "Ses/fanfar": (OGA + "jingleSounds_Kenney.zip", lambda y: y.lower().endswith((".ogg", ".mp3", ".wav")))}
hedef, duz = sys.argv[1], "--duz" in sys.argv
def al(u): return urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "Mozilla/5.0"}), timeout=300).read()
def yaz(yol, v): os.makedirs(os.path.dirname(yol), exist_ok=True); open(yol, "wb").write(v)
for ad, u in TEK.items():
    if duz and not ad.startswith("Araclar/"): continue
    yol = os.path.join(hedef, ad.split("/", 1)[1] if duz else ad)
    if not os.path.exists(yol): yaz(yol, al(u)); print(ad, os.path.getsize(yol) // 1024, "KB")
for k, (u, tut) in PAKET.items():
    if duz and k != "Yaratiklar": continue
    yer = hedef if duz else os.path.join(hedef, k)
    if os.path.exists(os.path.join(yer, ".tamam")): continue
    z = zipfile.ZipFile(io.BytesIO(al(u))); n = 0
    for i in z.infolist():
        if not i.is_dir() and "__MACOSX" not in i.filename and tut(i.filename): yaz(os.path.join(yer, os.path.basename(i.filename)), z.read(i)); n += 1
    yaz(os.path.join(yer, ".tamam"), b"1"); print(k, n, "dosya")
