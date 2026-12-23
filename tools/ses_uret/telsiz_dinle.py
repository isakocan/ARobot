"""Telsiz anonslarının anlaşılırlığını ölçer: sesi faster-whisper dinler, duyduğu yazıyı asıl sözle karşılaştırır (1 = birebir).
  PYTHONIOENCODING=utf8 python tools/ses_uret/telsiz_dinle.py [grup ...]      (gerekli: pip install faster-whisper, ilk çalışmada ~460 MB model iner)
17 Ara: Türkçe ortalama ~0,78, İngilizce 0,92. 0,5 altında kalan sözün yazısı değiştirilir (örnek: "Masa yedi" hep "masayı" duyuldu)."""
import sys, re, difflib, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import telsiz
from faster_whisper import WhisperModel
sade = lambda s: re.sub(r'[^\w ]', '', s.lower().replace('i̇', 'i')).split()
if __name__ == '__main__':
    m = WhisperModel('small', device='cpu', compute_type='int8'); tr, en = telsiz.sozler(); gr = sys.argv[1:]
    for dil in ('tr', 'en'):
        top = []
        for g, l in tr.items():
            if gr and g not in gr: continue
            for i, s in enumerate(l, 1):
                ref = s if dil == 'tr' else en[s]; seg, _ = m.transcribe(f'{telsiz.CIKTI}/{dil}/{g}_{i}.ogg', language=dil, beam_size=5, condition_on_previous_text=False)
                o = ' '.join(x.text.strip() for x in seg); top.append(difflib.SequenceMatcher(None, sade(ref), sade(o)).ratio()); print(f'{dil}/{g}_{i}  {top[-1]:.2f}  {ref}  ||  {o}', flush=True)
        print(dil, 'ortalama', round(sum(top) / len(top), 2), 'en düşük', round(min(top), 2), flush=True)
