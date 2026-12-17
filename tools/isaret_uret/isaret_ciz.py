"""Evdeki Kapı ve Sinyal Kulesi işaretleri: şirket levhası görünümünde, A4'e birebir basılan PDF'ler çizer.

  python tools/isaret_uret/isaret_ciz.py [çıktı klasörü]      (varsayılan: docs/isaretler)

Çıktı:
  levhalar.pdf       düz levha: Kapı (0) ve kule 1-7, duvara asılır
  ayakli_kule.pdf    kurulum sayfası + kule 1-6 için sol ve sağ yüz, kitap gibi katlanan mukavvaya yapıştırılır
  onizleme.png       ikisinden örnek

Ölçüler oyunun konum motoruyla aynıdır: siyah kare 18 x 18 cm, DICT_4X4_50. Numaralar: düz levha k, sol yüz 10+k, sağ yüz 30+k.
Karenin içindeki desen okumayı bozmaz (tools/isaret_uret/okunurluk.py ile ölçüldü).
"""
import math
import os
import sys

import cv2
import pymupdf as fitz

BURASI = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURASI, '..', '..'))
MM = 72 / 25.4
EN, BOY = 210.0, 297.0
KARE, HUCRE = 180.0, 30.0
KX, KY = 15.0, 70.0                      # siyah karenin sol üst köşesi (mm): ortası yerden 13,7 cm. Üstündeki 29 mm boşluk şart:
                                         # koyu bant daha yakınken 2,8 m'den uzakta işaretle birleşip okunmuyordu (okunurluk.py)

SOZLUK = cv2.aruco.getPredefinedDictionary(cv2.aruco.DICT_4X4_50)
BASLIK = fitz.Font(fontfile=os.path.join(BURASI, 'yazi', 'LeagueGothic.ttf'))
KALIN = fitz.Font(fontfile=os.path.join(BURASI, 'yazi', 'BarlowCondensed-SemiBold.ttf'))
ORTA = fitz.Font(fontfile=os.path.join(BURASI, 'yazi', 'BarlowCondensed-Medium.ttf'))


def renk(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


SIYAH, KREM, KAGIT = renk('#14100B'), renk('#F4ECDA'), renk('#FFFFFF')
PIRINC, PIRINC_KOYU, SOLUK = renk('#C19A4B'), renk('#8A6A2E'), renk('#6E6353')
GECE, BUZ = renk('#0F2029'), renk('#8FC0D3')
DALGA_SIYAHTA, DALGA_BEYAZDA = renk('#2F261B'), renk('#EFE8DB')


class Sayfa:
    """Milimetreyle çizim: sol üst köşe (0, 0)."""

    def __init__(self, belge):
        self.s = belge.new_page(width=EN * MM, height=BOY * MM)

    def _bitir(self, sh, dolgu=None, cizgi=None, kalinlik=0.3, kapali=True, uc=1):
        sh.finish(color=cizgi, fill=dolgu, width=kalinlik * MM if cizgi else 0, closePath=kapali, lineCap=uc, lineJoin=1)
        sh.commit()

    def kutu(self, x, y, w, h, dolgu=None, cizgi=None, kalinlik=0.3, r=0.0):
        sh = self.s.new_shape()
        rc = fitz.Rect(x * MM, y * MM, (x + w) * MM, (y + h) * MM)
        sh.draw_rect(rc, radius=min(0.5, r / min(w, h))) if r > 0 else sh.draw_rect(rc)
        self._bitir(sh, dolgu, cizgi, kalinlik)

    def daire(self, x, y, r, dolgu=None, cizgi=None, kalinlik=0.3):
        sh = self.s.new_shape()
        sh.draw_circle(fitz.Point(x * MM, y * MM), r * MM)
        self._bitir(sh, dolgu, cizgi, kalinlik)

    def yol(self, noktalar, dolgu=None, cizgi=None, kalinlik=0.3, kapali=False):
        sh = self.s.new_shape()
        sh.draw_polyline([fitz.Point(x * MM, y * MM) for x, y in noktalar])
        self._bitir(sh, dolgu, cizgi, kalinlik, kapali)

    def yollar(self, liste, cizgi, kalinlik):
        """Aynı renkte çok sayıda açık çizgi tek seferde."""
        if not liste:
            return
        sh = self.s.new_shape()
        for p in liste:
            sh.draw_polyline([fitz.Point(x * MM, y * MM) for x, y in p])
        self._bitir(sh, None, cizgi, kalinlik, False)

    def yazi_eni(self, s, boy, font, aralik=0.0):
        return sum(font.text_length(c, boy) / MM + aralik for c in s) - aralik

    def yazi(self, x, y, s, boy, font, c, hiza=0.0, aralik=0.0, don=0):
        """y: taban çizgisi (mm). boy: punto. hiza 0 sol, 0.5 orta, 1 sağ. aralik: harf arası ek boşluk (mm)."""
        en = self.yazi_eni(s, boy, font, aralik)
        tw = fitz.TextWriter(self.s.rect, color=c)
        px = x - en * hiza
        for ch in s:
            tw.append(fitz.Point(px * MM, y * MM), ch, font=font, fontsize=boy)
            px += font.text_length(ch, boy) / MM + aralik
        if don:
            tw.write_text(self.s, morph=(fitz.Point(x * MM, y * MM), fitz.Matrix(don)))
        else:
            tw.write_text(self.s)
        return en


# ------------------------------------------------------------------ kare işaret
def hucreler(no):
    """6x6 hücre (kenar çerçevesi dahil): True siyah."""
    im = cv2.aruco.generateImageMarker(SOZLUK, no, 6)
    return [[im[r, k] < 128 for k in range(6)] for r in range(6)]


def kare_isaret(s, no, x=KX, y=KY, desen=True):
    h = hucreler(no)
    s.kutu(x, y, KARE, KARE, dolgu=SIYAH)
    for r in range(6):
        k = 0
        while k < 6:
            if h[r][k]:
                k += 1
                continue
            b = k
            while k < 6 and not h[r][k]:
                k += 1
            alt = HUCRE + (0.15 if r < 5 and any(not h[r + 1][q] for q in range(b, k)) else 0)
            s.kutu(x + b * HUCRE, y + r * HUCRE, (k - b) * HUCRE, alt, dolgu=KAGIT)
    if not desen:
        return
    # Kulenin tepesinden yayılan sinyal dalgaları: siyahta biraz açık, beyazda çok silik. Uzaktan ikisi de düz görünür
    mx, my = x + KARE * 0.5, y - 14.0
    siyah, beyaz = [], []
    R = 24.0
    while R < 230.0:
        adim = 1.2 / R
        a, parca, son = 0.0, [], None
        while a <= math.pi:
            px, py = mx + R * math.cos(a), my + R * math.sin(a)
            k, r = math.floor((px - x) / HUCRE), math.floor((py - y) / HUCRE)
            ic = 1.6 < px - x < KARE - 1.6 and 1.6 < py - y < KARE - 1.6
            tur = None if not ic else h[r][k]
            if tur is not None:
                # Hücre kenarına değmez: kenar keskin kalır
                fx, fy = (px - x) % HUCRE, (py - y) % HUCRE
                if min(fx, HUCRE - fx) < 0.9 and 0 < k + (fx > HUCRE / 2) < 6 and h[r][min(5, max(0, k + (1 if fx > HUCRE / 2 else -1)))] != tur:
                    tur = None
                elif min(fy, HUCRE - fy) < 0.9 and h[min(5, max(0, r + (1 if fy > HUCRE / 2 else -1)))][k] != tur:
                    tur = None
            if tur != son:
                if son is not None and len(parca) > 2:
                    (siyah if son else beyaz).append(parca)
                parca, son = [], tur
            if tur is not None:
                parca.append((px, py))
            a += adim
        if son is not None and len(parca) > 2:
            (siyah if son else beyaz).append(parca)
        R += 7.5
    s.yollar(siyah, DALGA_SIYAHTA, 0.55)
    s.yollar(beyaz, DALGA_BEYAZDA, 0.55)
    # Siyah çerçevede perçinler ve ince iç çizgi: dökme levha
    s.kutu(x + 4.2, y + 4.2, KARE - 8.4, KARE - 8.4, cizgi=renk('#3A2F20'), kalinlik=0.45, r=2.0)
    for i in range(5):
        for j in range(5):
            if i not in (0, 4) and j not in (0, 4):
                continue
            px, py = x + 12 + (KARE - 24) * i / 4, y + 12 + (KARE - 24) * j / 4
            s.daire(px, py, 2.5, dolgu=renk('#231B12'), cizgi=renk('#43361F'), kalinlik=0.4)
            s.daire(px - 0.6, py - 0.6, 0.7, dolgu=renk('#4C3E26'))


# ------------------------------------------------------------------ armalar
def yay(mx, my, r, a0, a1, n=28):
    return [(mx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)), my + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def arma_kule(s, mx, my, r, c, zemin):
    """Yuvarlak şirket damgası: kafes direk, tepe ışığı, iki yana sinyal yayları."""
    o = r / 16.0
    s.daire(mx, my, r, dolgu=zemin, cizgi=c, kalinlik=0.9 * o)
    s.daire(mx, my, r - 1.7 * o, cizgi=c, kalinlik=0.3 * o)
    ust, alt = my - 6.0 * o, my + 10.2 * o
    ky = lambda t: 1.1 * o + (5.4 - 1.1) * o * t ** 1.15          # direğin yarı eni, tepeden tabana genişler
    sol = [(mx - ky(i / 12), ust + (alt - ust) * i / 12) for i in range(13)]
    sag = [(mx + ky(i / 12), ust + (alt - ust) * i / 12) for i in range(13)]
    capraz = []
    kat = [0.0, 0.2, 0.42, 0.68, 1.0]
    for a, b in zip(kat, kat[1:]):
        ya, yb = ust + (alt - ust) * a, ust + (alt - ust) * b
        capraz += [[(mx - ky(a), ya), (mx + ky(b), yb)], [(mx + ky(a), ya), (mx - ky(b), yb)], [(mx - ky(b), yb), (mx + ky(b), yb)]]
    s.yollar([sol, sag], c, 0.75 * o)
    s.yollar(capraz, c, 0.42 * o)
    s.yollar([[(mx - 7.4 * o, alt), (mx + 7.4 * o, alt)]], c, 0.9 * o)
    s.daire(mx, ust - 1.7 * o, 1.5 * o, dolgu=c)
    for rr in (4.2, 6.6, 9.0):
        s.yollar([yay(mx, ust - 1.7 * o, rr * o, -32, 32), yay(mx, ust - 1.7 * o, rr * o, 148, 212)], c, 0.62 * o)


def arma_kapi(s, mx, my, r, c, zemin):
    """Yuvarlak damga: kemerli kapı, aralığından sızan ışık."""
    o = r / 16.0
    s.daire(mx, my, r, dolgu=zemin, cizgi=c, kalinlik=0.9 * o)
    s.daire(mx, my, r - 1.7 * o, cizgi=c, kalinlik=0.3 * o)
    alt = my + 9.2 * o

    def kemer(yari, tepe):
        return [(mx - yari, alt)] + yay(mx, tepe + yari, yari, 180, 360) + [(mx + yari, alt)]
    s.yol(kemer(7.2 * o, my - 10.2 * o), cizgi=c, kalinlik=0.85 * o)
    s.yol(kemer(5.2 * o, my - 8.0 * o), dolgu=c, kapali=True)
    s.yol([(mx - 5.2 * o, alt), (mx - 5.2 * o, my - 2.8 * o), (mx + 1.2 * o, my - 5.6 * o), (mx + 1.2 * o, alt - 1.5 * o)], dolgu=zemin, kapali=True)
    s.daire(mx - 0.4 * o, my + 2.2 * o, 0.65 * o, dolgu=c)
    s.yollar([[(mx - 9.2 * o, alt), (mx + 9.2 * o, alt)]], c, 0.9 * o)


def uyari_ucgeni(s, x, y, b, c):
    s.yol([(x, y), (x + b, y), (x + b / 2, y - b * 0.87)], cizgi=c, kalinlik=0.8, kapali=True)
    s.yollar([[(x + b / 2, y - b * 0.56), (x + b / 2, y - b * 0.30)]], c, 0.95)
    s.daire(x + b / 2, y - b * 0.145, 0.55, dolgu=c)


# ------------------------------------------------------------------ levha
def levha(belge, no, yuz=''):
    """yuz: '' düz levha, 'sol' / 'sag' iki yüzlü ayağın yüzü."""
    kapi = no == 0
    s = Sayfa(belge)
    isaret = no if not yuz else (10 if yuz == 'sol' else 30) + no
    zemin, vurgu = (GECE, BUZ) if kapi else (SIYAH, PIRINC)

    # Üst bant
    bx, by, bw, bh = 8.0, 7.0, EN - 16.0, 34.0
    s.kutu(bx, by, bw, bh, dolgu=zemin, r=3.6)
    s.kutu(bx + 1.6, by + 1.6, bw - 3.2, bh - 3.2, cizgi=vurgu, kalinlik=0.35, r=2.5)
    (arma_kapi if kapi else arma_kule)(s, bx + 19.5, by + bh / 2, 13.2, vurgu, zemin)
    s.yazi(bx + 38.5, by + 21.6, 'KAPI' if kapi else 'SİNYAL KULESİ', 56, BASLIK, KREM, aralik=1.8 if kapi else 0.9)
    alt_yazi = 'GATE  ·  YALNIZ ROBOT GEÇER' if kapi else 'SIGNAL TOWER' + ('' if not yuz else '  ·  ' + ('SOL YÜZ  LEFT' if yuz == 'sol' else 'SAĞ YÜZ  RIGHT'))
    s.yazi(bx + 38.8, by + 28.6, alt_yazi, 13.0, KALIN, vurgu, aralik=0.75)
    if not kapi:
        nx, ny, nb = bx + bw - 30.0, by + 4.5, 25.0
        s.kutu(nx, ny, nb, nb, dolgu=vurgu, r=2.4)
        s.kutu(nx + 1.2, ny + 1.2, nb - 2.4, nb - 2.4, cizgi=zemin, kalinlik=0.35, r=1.6)
        s.yazi(nx + nb / 2, ny + nb - 3.7, str(no), 74, BASLIK, zemin, hiza=0.5)
    # Boşluktaki ince yazı: uzaktan kaybolur, yakından kullanım uyarısıdır
    s.yazi(EN / 2, 57.6, 'ÖNÜNÜ KAPATMAYIN   ·   KEEP CLEAR', 9.6, KALIN, vurgu if not kapi else renk('#6FA3B8'), hiza=0.5, aralik=1.1)
    for k in (-1, 1):
        s.yollar([[(EN / 2 + k * 42.0, 56.4), (EN / 2 + k * 96.0, 56.4)]], renk('#D9C9A4') if not kapi else renk('#BFD3DA'), 0.3)

    # Yanlarda ince çizgi: siyah kareye 10 mm uzak, uzaktan kaybolur
    s.yollar([[(5.0, 62.0), (5.0, 255.0)], [(EN - 5.0, 62.0), (EN - 5.0, 255.0)]], renk('#CDBB97') if not kapi else renk('#B5CBD3'), 0.35)

    kare_isaret(s, isaret)

    # Alt künye
    ay = 262.0
    s.yollar([[(8.0, ay), (EN - 8.0, ay)]], zemin, 0.9)
    s.yollar([[(8.0, ay + 1.5), (EN - 8.0, ay + 1.5)]], vurgu, 0.35)
    s.yazi(8.0, ay + 13.0, 'STILLHOUSE INC.', 31, BASLIK, SIYAH, aralik=0.55)
    s.yazi(8.2, ay + 18.6, 'SESSİZ EVLER. BERRAK ZİHİNLER.', 10.4, KALIN, PIRINC_KOYU if not kapi else renk('#3F6F82'), aralik=0.42)
    uyari_ucgeni(s, 79.0, ay + 14.4, 10.5, SIYAH)
    s.yazi(93.0, ay + 9.6, 'YERİNDEN OYNATMAYIN', 15.5, KALIN, SIYAH, aralik=0.28)
    s.yazi(93.0, ay + 14.6, 'DO NOT MOVE THIS UNIT', 10.4, ORTA, SOLUK, aralik=0.3)
    alan = [('İSTASYON', 'KP-00' if kapi else f'SK-{no:02d}'), ('MONTAJ', 'DUVAR' if not yuz else 'AYAK'), ('HAT', '8')]
    x = EN - 8.0 - 56.0
    for (ad, deger), w in zip(alan, (22.0, 21.0, 13.0)):
        s.kutu(x, ay + 4.8, w, 13.6, cizgi=SOLUK, kalinlik=0.3)
        s.yazi(x + 1.6, ay + 8.6, ad, 6.8, KALIN, SOLUK, aralik=0.18)
        s.yazi(x + 1.6, ay + 16.4, deger, 19, BASLIK, SIYAH, aralik=0.35)
        x += w
    # Baskı denetimi: ilk basılan levhada cetvelle bakılır
    cy = 289.0
    s.yollar([[(8.0, cy), (58.0, cy)]] + [[(8.0 + i * 10, cy - (1.6 if i % 5 == 0 else 0.9)), (8.0 + i * 10, cy)] for i in range(6)], SOLUK, 0.25)
    s.yazi(61.0, cy, '5 cm. Yazdırırken ölçek %100 ("Gerçek boyut"), siyah kare 18 cm çıkmalı.', 8.2, ORTA, SOLUK, aralik=0.06)
    s.yazi(EN - 8.0, cy, f'No {isaret}', 8.2, ORTA, SOLUK, hiza=1.0)

    # Ayağın kat yeri: hangi kenarın ortaya geleceği
    if yuz:
        yon = 1 if yuz == 'sol' else -1
        kx = EN - 2.6 if yuz == 'sol' else 2.6
        for i in range(9):
            yy = 66.0 + i * 22.5
            s.yol([(kx - yon * 1.1, yy - 1.7), (kx + yon * 1.1, yy), (kx - yon * 1.1, yy + 1.7)], cizgi=SOLUK, kalinlik=0.4)
        s.yazi(EN - 8.0 if yuz == 'sol' else 8.0, 47.0, 'KAT YERİ  ›' if yuz == 'sol' else '‹  KAT YERİ', 8.2, KALIN, SOLUK, hiza=1.0 if yuz == 'sol' else 0.0, aralik=0.2)
    return s


# ------------------------------------------------------------------ kurulum sayfası
def kurulum(belge):
    s = Sayfa(belge)
    s.kutu(8, 8, EN - 16, 30, dolgu=SIYAH, r=4)
    s.kutu(9.8, 9.8, EN - 19.6, 26.4, cizgi=PIRINC, kalinlik=0.35, r=2.8)
    arma_kule(s, 26, 23, 11.5, PIRINC, SIYAH)
    s.yazi(43, 25.6, 'AYAKLI SİNYAL KULESİ', 40, BASLIK, KREM, aralik=0.6)
    s.yazi(43.4, 32.2, 'KURULUM  ·  İKİ YÜZ, TEK KULE', 12.5, KALIN, PIRINC, aralik=0.7)

    def adim(n, x, y, baslik, satirlar):
        s.daire(x + 4.2, y - 2.6, 4.2, dolgu=PIRINC)
        s.yazi(x + 4.2, y + 0.5, str(n), 22, BASLIK, SIYAH, hiza=0.5)
        s.yazi(x + 11.5, y, baslik, 18.5, KALIN, SIYAH, aralik=0.1)
        for i, t in enumerate(satirlar):
            s.yazi(x + 11.5, y + 6.4 + i * 5.4, t, 12.2, ORTA, SOLUK, aralik=0.05)

    def mini(poly, no):
        """Dört köşesi verilen yüze küçük levha çizer (sol üst, sağ üst, sağ alt, sol alt)."""
        def p(u, v):
            (x0, y0), (x1, y1), (x2, y2), (x3, y3) = poly
            return ((x0 * (1 - u) + x1 * u) * (1 - v) + (x3 * (1 - u) + x2 * u) * v, (y0 * (1 - u) + y1 * u) * (1 - v) + (y3 * (1 - u) + y2 * u) * v)
        s.yol([p(0, 0), p(1, 0), p(1, 1), p(0, 1)], dolgu=KAGIT, cizgi=SOLUK, kalinlik=0.35, kapali=True)
        s.yol([p(.04, .024), p(.96, .024), p(.96, .138), p(.04, .138)], dolgu=SIYAH, kapali=True)
        s.yol([p(.82, .038), p(.93, .038), p(.93, .124), p(.82, .124)], dolgu=PIRINC, kapali=True)
        s.yol([p(KX / EN, KY / BOY), p((KX + KARE) / EN, KY / BOY), p((KX + KARE) / EN, (KY + KARE) / BOY), p(KX / EN, (KY + KARE) / BOY)], dolgu=SIYAH, kapali=True)
        h = hucreler(no)
        for r in range(6):
            for k in range(6):
                if not h[r][k]:
                    a, b = (KX + k * HUCRE) / EN, (KY + r * HUCRE) / BOY
                    c, d = (KX + (k + 1) * HUCRE) / EN, (KY + (r + 1) * HUCRE) / BOY
                    s.yol([p(a, b), p(c, b), p(c, d), p(a, d)], dolgu=KAGIT, cizgi=KAGIT, kalinlik=0.08, kapali=True)
        s.yollar([[p(.04, .88), p(.96, .88)]], SIYAH, 0.4)

    adim(1, 12, 54, 'Bas', ['Aynı numaranın SOL ve SAĞ yüzünü', 'A4 kâğıda %100 ölçekte bas.'])
    mini([(30, 72), (52, 72), (52, 103), (30, 103)], 11)
    mini([(57, 72), (79, 72), (79, 103), (57, 103)], 31)
    s.yazi(41, 108.5, 'SOL', 10.5, KALIN, SOLUK, hiza=0.5)
    s.yazi(68, 108.5, 'SAĞ', 10.5, KALIN, SOLUK, hiza=0.5)

    adim(2, 112, 54, 'Yapıştır', ['42 x 30 cm sert mukavvaya yan yana,', 'aralarında boşluk bırakmadan.'])
    s.kutu(125, 71, 48, 33, dolgu=renk('#D9C8A4'), cizgi=PIRINC_KOYU, kalinlik=0.35)
    mini([(126, 72), (149, 72), (149, 103), (126, 103)], 11)
    mini([(149, 72), (172, 72), (172, 103), (149, 103)], 31)
    for i in range(8):
        s.yollar([[(149, 69.5 + i * 4.8), (149, 72.0 + i * 4.8)]], renk('#B03A2E'), 0.5)
    s.yazi(149, 109.5, 'kat yeri', 10.5, ORTA, renk('#B03A2E'), hiza=0.5)

    adim(3, 12, 128, 'Ortadan katla', ['Baskılı yüz dışta. Arkasına, iki kenarın arasına', '33 cm mukavva şerit yapıştır, açısı hiç değişmez.'])
    # Öne bakan sırt: iki yüz geriye açılır
    mini([(22, 152), (56, 146), (56, 196), (22, 190)], 11)
    mini([(56, 146), (90, 152), (90, 190), (56, 196)], 31)
    s.yollar([[(56, 146), (56, 196)]], PIRINC_KOYU, 0.8)
    s.yazi(56, 203.5, 'sırtı odaya bakar', 11, ORTA, SOLUK, hiza=0.5)

    adim(4, 112, 128, 'Duvar dibine koy', ['Sırtı odaya baksın, açık tarafı duvara.', 'Duvara ya da yere yapıştırmak gerekmez.'])
    # Kuşbakışı: duvar, ayak, robotun görebildiği yönler
    wy = 150.0
    s.kutu(116, wy - 5, 78, 5, dolgu=renk('#CFC7B8'))
    s.yazi(155, wy - 1.3, 'DUVAR', 9.5, KALIN, SOLUK, hiza=0.5, aralik=0.5)
    tx, ty = 155.0, wy + 12.2
    s.yol([(tx, ty)] + yay(tx, ty, 38, 4, 176) + [(tx, ty)], dolgu=renk('#F6EFDD'), kapali=True)
    s.yollar([[(tx - 12.6, wy + 2.4), (tx + 12.6, wy + 2.4)]], PIRINC, 1.1)
    s.yollar([[(tx - 12.6, wy + 2.4), (tx, ty), (tx + 12.6, wy + 2.4)]], SIYAH, 1.5)
    s.yazi(tx, wy + 6.6, '33 cm', 8.2, KALIN, PIRINC_KOYU, hiza=0.5)
    s.daire(tx, ty, 1.3, dolgu=PIRINC)
    for a in (25, 90, 155):
        rx, ry = tx + 30 * math.cos(math.radians(a)), ty + 30 * math.sin(math.radians(a))
        s.kutu(rx - 4, ry - 3.2, 8, 6.4, dolgu=SOLUK, r=1.4)
        s.daire(rx, ry, 1.4, dolgu=KREM)
        ux, uy = (tx - rx) / 30, (ty - ry) / 30
        s.yollar([[(rx + ux * 6, ry + uy * 6), (rx + ux * 22, ry + uy * 22)]], PIRINC_KOYU, 0.45)
    s.yazi(tx, 208.5, 'Robot yandan da gelse yüzlerden birini okur.', 10.5, ORTA, SOLUK, hiza=0.5)

    s.yollar([[(12, 217), (EN - 12, 217)]], PIRINC, 0.35)
    s.yazi(12, 226, 'Nereye, kaç tane?', 18.5, KALIN, SIYAH, aralik=0.1)
    for i, t in enumerate([
        'Kuleler arası 3,5 - 4,5 m iyidir. Robot yolun ortasındayken ikisini birden görmeli.',
        'Yeni kule, daha önce görülmüş bir işaretle aynı anda görününce haritaya girer. İlk kule Kapı ile birlikte görünsün.',
        'Kapı düz levhadır (levhalar.pdf, ilk sayfa). Ortası yerden 14 - 30 cm yukarıda, robotun başladığı duvarda olsun.',
        'Aynı numaranın düz levhasını ve ayaklısını birlikte kullanma. Parlak kâğıt ve parlak bant ışıkta parlar, mat bas.',
    ]):
        s.daire(14, 233.4 + i * 6.6, 0.8, dolgu=PIRINC_KOYU)
        s.yazi(17.5, 234.6 + i * 6.6, t, 12.0, ORTA, SOLUK, aralik=0.04)
    s.yollar([[(8.0, 272), (EN - 8.0, 272)]], SIYAH, 0.9)
    s.yollar([[(8.0, 273.5), (EN - 8.0, 273.5)]], PIRINC, 0.35)
    s.yazi(8.0, 284, 'STILLHOUSE INC.', 27, BASLIK, SIYAH, aralik=0.5)
    s.yazi(EN - 8.0, 284, 'SESSİZ EVLER. BERRAK ZİHİNLER.', 11, KALIN, PIRINC_KOYU, hiza=1.0, aralik=0.42)


def resim(belge, i, dpi):
    p = belge[i].get_pixmap(dpi=dpi)
    import numpy as np
    return np.frombuffer(p.samples, np.uint8).reshape(p.height, p.width, p.n)[:, :, :3]


def main():
    cikti = sys.argv[1] if len(sys.argv) > 1 else os.path.join(KOK, 'docs', 'isaretler')
    os.makedirs(cikti, exist_ok=True)
    d = fitz.open()
    for no in range(8):
        levha(d, no)
    a = fitz.open()
    kurulum(a)
    for no in range(1, 7):
        levha(a, no, 'sol')
        levha(a, no, 'sag')
    for b, ad in ((d, 'levhalar.pdf'), (a, 'ayakli_kule.pdf')):
        b.set_metadata({'title': 'Stillhouse işaretleri', 'author': 'Stillhouse Inc.'})
        b.subset_fonts()
        b.save(os.path.join(cikti, ad), garbage=4, deflate=True)
        print(ad, len(b), 'sayfa', os.path.getsize(os.path.join(cikti, ad)) // 1024, 'KB')
    import numpy as np
    kareler = [resim(d, 0, 60), resim(d, 1, 60), resim(a, 1, 60), resim(a, 2, 60), resim(a, 0, 60)]
    h, w = kareler[0].shape[:2]
    tuval = np.full((h + 40, (w + 20) * 5 + 20, 3), 92, np.uint8)
    for i, k in enumerate(kareler):
        tuval[20:20 + h, 20 + i * (w + 20):20 + i * (w + 20) + w] = k
    cv2.imencode('.png', tuval[:, :, ::-1])[1].tofile(os.path.join(cikti, 'onizleme.png'))


if __name__ == '__main__':
    main()
