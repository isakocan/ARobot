"""İngilizce sözlüğü Unity açmadan denetler: koddaki her yazı için oyunun çeviri aramasını taklit eder,
çevirisi olmayanı, yer tutucusu uyuşmayanı ve Türkçe kalanı listeler.

  PYTHONIOENCODING=utf8 python tools/oyun_deneme/dil_kontrol.py
"""
import glob, os, re, sys

KOK = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'unity', 'Assets', '_Project')
TR = re.compile('[çğıöşüÇĞİÖŞÜ]')
# Ekrana çıkmayan yazılar: günlük satırları, sahne nesnesi adları
ATLA = re.compile(r'^\[|^(Hol|Salon|Mutfak|Koridor|Calisma|Yatak|Kapi)Loş$|^DİL  ·  LANGUAGE$|^TÜRKÇE  ›$|^Tur kaydı$')

# Ekrana birleşerek çıkan parçalar: birleşmiş hâlleri örnek olarak denenir
PARCA = ('SEVİYE|Seviye ', 'Aktif örnekler konusunda uzman bir operatör olarak ', 'Dikkatli ve güvenilir bir operatör olarak ',
         "size Kule Operasyonları'nda yeni", ' (-{0} SK · şirket avansı)', ' ({0}, yaklaşık {1} m)', 'Bir şey kıkırdayarak ', ' aletini kaptı!',
         'Yanıltma: ', ' boşuna tepki verdi')
ORNEK = ("Seviye 3  ·  120 TP", "Portal açıldı (-30 SK · şirket avansı)", "Batarya %20. Kapı'ya dönmeyi planla (arkanda, yaklaşık 4 m).",
         "Batarya kritik (%10)! Hemen Kapı'ya dön (solunda, yaklaşık 4 m).", "Bir şey kıkırdayarak TUZ aletini kaptı!", "Yanıltma: MUM boşuna tepki verdi",
         "02:14 · Sinyal Kulesi #3 yakını", "Sinyal Kulesi #2 bağlandı, ev haritasına işlendi.", "TERMOS kancada. Varlık göründüğünde basılı tut.",
         "Aktif örnekler konusunda uzman bir operatör olarak size Kule Operasyonları'nda yeni bir görev teklif ediyoruz. Kendi biriminizden doğrudan kule yönetimini üstleneceksiniz.",
         "Dikkatli ve güvenilir bir operatör olarak size Kule Operasyonları'nda yeni bir görev teklif ediyoruz. Kendi biriminizden doğrudan kule yönetimini üstleneceksiniz.")


def sozluk(yol):
    tam, kalip, tr, sorun = {}, [], None, []
    for s in open(yol, encoding='utf-8').read().replace('\r', '').split('\n'):
        if s.startswith('= '):
            tr = s[2:].replace('\\n', '\n')
        elif s.startswith('> ') and tr is not None:
            en = s[2:].replace('\\n', '\n')
            if sorted(re.findall(r'\{\d\}', tr)) != sorted(re.findall(r'\{\d\}', en)):
                sorun.append(('yer tutucu uyuşmuyor', tr, en))
            if '{0}' in tr:
                k = re.escape(tr)
                for i in range(6):
                    k = k.replace('\\{%d\\}' % i, '(?P<a%d>.*?)' % i, 1)
                kalip.append((len(re.sub(r'\{\d\}', '', tr)), re.compile('^' + k + '$', re.S), en))
            else:
                tam[tr] = en
            tr = None
    kalip.sort(key=lambda x: -x[0])
    return tam, kalip, sorun


class Dil:
    def __init__(self, yol):
        self.tam, self.kalip, self.sorun = sozluk(yol)
        self.eksik = []

    def cevir(self, s):
        if not s or not re.search(r'[^\W\d_]', s):
            return s
        if s in self.tam:
            return self.tam[s]
        t = s.strip()
        if t != s and t:
            i = s.index(t)
            return s[:i] + self.cevir(t) + s[i + len(t):]
        for _, k, en in self.kalip:
            m = k.match(s)
            if m:
                for ad, v in m.groupdict().items():
                    if v is not None:
                        en = en.replace('{' + ad[1:] + '}', self.cevir(v))
                return en
        if '\n' in s:
            return '\n'.join(self.cevir(x) for x in s.split('\n'))
        self.eksik.append(s)
        return s


def dizgiler(yol):
    """C# dosyasındaki metin sabitleri: (satır, yazı). Araya giren ifadeler {0}, {1} olur."""
    s = open(yol, encoding='utf-8-sig').read()
    i, satir, cik = 0, 1, []
    while i < len(s):
        c = s[i]
        if c == '\n':
            satir += 1; i += 1; continue
        if s.startswith('//', i):
            i = s.find('\n', i); continue
        if s.startswith('/*', i):
            j = s.index('*/', i + 2); satir += s.count('\n', i, j); i = j + 2; continue
        if c == "'":
            j = i + 1
            while s[j] != "'":
                j += 2 if s[j] == '\\' else 1
            i = j + 1; continue
        m = re.match(r'(\$@|@\$|\$|@)?"', s[i:i + 3]) if c in '"$@' else None
        if not m:
            i += 1; continue
        on, j, bas, buf, der = m.group(1) or '', i + m.end(), satir, [], 0
        while True:
            ch = s[j]
            if '$' in on and ch == '{' and s[j + 1] != '{':
                k, d = j + 1, 1
                while d:
                    if s[k] == '"':
                        k += 1
                        while s[k] != '"':
                            k += 2 if s[k] == '\\' else 1
                    elif s[k] == '{': d += 1
                    elif s[k] == '}': d -= 1
                    k += 1
                buf.append('{%d}' % der); der += 1; j = k; continue
            if '@' in on and ch == '"' and s[j + 1] == '"':
                buf.append('"'); j += 2; continue
            if '@' not in on and ch == '\\':
                buf.append({'n': '\n', '"': '"', '\\': '\\', 't': '\t'}.get(s[j + 1], s[j:j + 2])); j += 2; continue
            if ch == '"':
                j += 1; break
            if ch == '\n':
                satir += 1
            buf.append(ch); j += 1
        cik.append((bas, ''.join(buf)))
        i = j
    return cik


def main():
    dil = Dil(os.path.join(KOK, 'Resources', 'dil_en.txt'))
    for s in dil.sorun:
        print(*s, sep=' | ')
    toplam = kalan = 0
    for yol in sorted(glob.glob(os.path.join(KOK, 'Scripts', 'Stillhouse', '**', '*.cs'), recursive=True)):
        if yol.endswith('AletTepkiSistemi.cs'):
            continue   # notları yalnız geliştirici günlüğünde
        for satir, m in dizgiler(yol):
            if not TR.search(m) or ATLA.search(m) or m.startswith(PARCA):
                continue
            toplam += 1
            dene = re.sub(r'\{(\d)\}', lambda x: str(7 + int(x.group(1))), m)   # yer tutucuya sayı konup denenir
            dil.eksik.clear()
            # Baştan ya da sondan eklenen parça ("Saldırı: " + ad, ad + " geri alındı."), "|" ile ayrılan etiket
            parca = [x for x in dene.split('|') if x]
            secenek = [parca] if '|' in dene else [[dene], ['7' + dene], [dene + '7'], ['7' + dene + '7']]
            for p in secenek:
                dil.eksik.clear()
                en = '|'.join(dil.cevir(x) for x in p)
                if not dil.eksik and not TR.search(en):
                    break
            if dil.eksik or TR.search(en):
                kalan += 1
                print(f'{os.path.basename(yol)}:{satir}  {m!r}' + (f'  =>  {en!r}' if en != dene else ''))
    for m in ORNEK:
        toplam += 1
        dil.eksik.clear()
        en = dil.cevir(m)
        if dil.eksik or TR.search(en):
            kalan += 1
            print(f'birleşik  {m!r}  =>  {en!r}')
    print(f'{toplam} yazı denetlendi, {kalan} eksik')
    # Komut satırından örnek yazı: dil_kontrol.py "Saldırı: Kobold"
    for a in sys.argv[1:]:
        print(a, '=>', dil.cevir(a))


if __name__ == '__main__':
    main()
