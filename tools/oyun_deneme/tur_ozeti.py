"""Bir turun günlüğünü özetler. Kullanım: python tools/oyun_deneme/tur_ozeti.py <kayıt klasörü>"""
import collections, json, os, sys

olay = []
for satir in open(os.path.join(sys.argv[1], 'olaylar.jsonl'), encoding='utf8'):
    try:
        olay.append(json.loads(satir))
    except ValueError:
        pass
kare = [o for o in olay if o['olay'] == 'kare']
print('olaylar:', dict(collections.Counter(o['olay'] for o in olay)), 'süre', olay[-1].get('t'), 'sn')
for ad in ('fps', 'rtt', 'dbm', 'kareMs', 'yas'):
    d = sorted(o[ad] for o in kare if ad in o)
    if d:
        print(f'{ad:7} en az %5 {d[int(.05 * (len(d) - 1))]}  ortanca {d[len(d) // 2]}  %95 {d[int(.95 * (len(d) - 1))]}  en çok {d[-1]}')
if kare:
    print('işaret görülen kare %', round(100 * sum(o.get('gb', 0) > 0 for o in kare) / len(kare), 1),
          ' yaratık görünen %', round(100 * sum(o.get('yar', 0) > 0 for o in kare) / len(kare), 1))
for o in olay:
    if o['olay'] in ('yaratik', 'oyun', 'ozet'):
        print(json.dumps(o, ensure_ascii=False)[:200])
