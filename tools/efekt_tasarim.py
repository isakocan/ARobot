"""Buzzer efektlerini üretir: kayan tonlar (sweep) küçük adımlarla, notalar legato. Çıktı: Arduino dizileri."""
import re, sys

ino = sys.argv[1]


def kay(f0, f1, ms, adim=12):
    """f0'dan f1'e logaritmik kayış (kulak için düzgün), adim ms'lik parçalar."""
    n = max(2, ms // adim)
    out = []
    for i in range(n):
        f = f0 * (f1 / f0) ** (i / (n - 1))
        out += [int(round(f)), adim]
    return out


def nota(f, ms):
    return [f, ms]


def sus(ms):
    return [0, ms]


NOTA = {"C": 523, "D": 587, "E": 659, "F": 698, "G": 784, "A": 880, "B": 988}


def havali(ms):
    out = []
    t = 0
    while t < ms:
        bas = t < 40   # açılırken biraz alçaktan
        out += [415 if bas else 440, 4, 523 if bas else 554, 4]
        t += 8
    return out


def dizi_cal(notalar, ms, son_ms):
    """"F G G F ..." (5. oktav): her nota ms çalar, 25 ms susar (aynı nota art arda ayrı duyulsun); sonuncusu son_ms."""
    adlar = notalar.split()
    out = []
    for i, ad in enumerate(adlar):
        out += nota(NOTA[ad], son_ms if i == len(adlar) - 1 else ms) + sus(25)
    return out


E = {
    # açılış: 4 notalı temiz saha cihazı açılış tınısı (Mi5 -> Si5 -> Mi6 -> Si6)
    "E_ACILIS": nota(659, 65) + sus(20) + nota(988, 65) + sus(20) + nota(1319, 85) + sus(25) + nota(1976, 170),
    # bağlandı: 3 adımlı keskin sinyal kilitlenme tınısı (Re6 -> Sol6 -> Do7)
    "E_BAGLANDI": nota(1175, 55) + sus(28) + nota(1568, 55) + sus(28) + nota(2093, 130),
    # koptu: keskin düşen bağlantı/güç kaybı uyarısı
    "E_KOPTU": nota(1319, 85) + sus(25) + nota(988, 95) + sus(30) + kay(880, 494, 210) + sus(25) + nota(494, 150),
    # kapanış: açılışın tersi, sakin 3 notalı kapanış (Mi6 -> Si5 -> Mi5)
    "E_KAPANIS": nota(1319, 80) + sus(22) + nota(988, 90) + sus(24) + nota(659, 210),
    # vites: kalın, tok, arka planda kalan tek "tok" (kavrama oturuyor gibi kısa kalın ses + daha kalın vuruş)
    "E_VITES": nota(392, 18) + nota(262, 34),
    # alarm: keskin üçlü acil durum darbesi (Si6 -> Mi6 x3)
    "E_ALARM": (nota(1976, 85) + sus(35) + nota(1319, 85) + sus(65)) * 3,
    # foto: gür deklanşör "çık-ÇAK": piezonun en gür çaldığı 2-2,5 kHz'te, duyulacak kadar uzun
    "E_FOTO": nota(2489, 35) + sus(45) + nota(1865, 70),
    # kayıt başladı / bitti: keskin yukarı / aşağı onay tonu (Do6 -> Sol6 / Sol6 -> Do6)
    "E_KAYIT_BASLA": nota(1047, 55) + sus(22) + nota(1568, 110),
    "E_KAYIT_BITTI": nota(1568, 55) + sus(22) + nota(1047, 110),
    # zil: kısa net çift ping (La6 -> Re7)
    "E_ZIL": nota(1760, 45) + sus(35) + nota(2349, 65),
    # La Cucaracha kornası (sol sol sol do mi, iki kez)
    "E_CUCARACHA": (nota(784, 120) + sus(25) + nota(784, 120) + sus(25) + nota(784, 120) + sus(25) + nota(1047, 260)
                    + sus(30) + nota(1319, 360) + sus(120)) * 2,
    # Dixie (General Lee kornası): sol mi do do do re mi fa sol sol sol mi
    "E_DIXIE": nota(784, 160) + nota(659, 80) + nota(523, 280) + sus(20) + nota(523, 130) + sus(15) + nota(523, 80)
               + nota(587, 80) + nota(659, 80) + nota(698, 80) + nota(784, 260) + sus(20) + nota(784, 260) + sus(20)
               + nota(784, 160) + nota(659, 420),
    # Baba (The Godfather aşk teması): sol do mib re do mib do re do lab sib sol
    "E_BABA": nota(784, 180) + nota(1047, 180) + nota(1245, 180) + nota(1175, 180) + nota(1047, 520) + nota(1245, 180)
              + nota(1047, 180) + nota(1175, 180) + nota(1047, 180) + nota(831, 180) + nota(932, 180) + nota(784, 800),
    "E_TRAS": nota(1047, 260) + sus(20) + nota(784, 120) + sus(15) + nota(784, 120) + nota(880, 260) + sus(20)
              + nota(784, 260) + sus(280) + nota(988, 260) + sus(20) + nota(1047, 300),
}

s = open(ino, encoding="utf-8").read()
for ad, dizi in E.items():
    deger = ", ".join(str(v) for v in dizi + [0, 0])
    s, n = re.subn(r"const uint16_t %s\[\] PROGMEM = \{[^}]*\};" % ad, "const uint16_t %s[] PROGMEM = { %s };" % (ad, deger), s)
    assert n == 1, ad
s = s.replace("const uint16_t DUDUT_HZ = 415;                       // 4: dü-düt",
              "const uint16_t DUDUT_HZ = 740;                       // 4: dü-düt")
s = s.replace("// Kısa ses efektleri (şarkı listesinde görünmez). Biçim melodilerle aynı: hz, ms çiftleri; hz 0 = sessizlik.",
              "// Kısa ses efektleri (şarkı listesinde görünmez). Biçim melodilerle aynı: hz, ms çiftleri; hz 0 = sessizlik.\n"
              "// Piezo kalın seste cılız, çok kısa seste anlaşılmaz: efektler 500-2200 Hz'te, kayan tonlar 12 ms'lik adımlarla.\n"
              "// tools/efekt_tasarim.py ile üretildi.")
open(ino, "w", encoding="utf-8").write(s)
print("ok", {k: len(v) // 2 for k, v in E.items()})
