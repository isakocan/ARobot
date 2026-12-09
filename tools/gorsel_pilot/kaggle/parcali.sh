#!/bin/bash
# uret.py'deki ISLER'i N'lik parcalara bolup sirayla calistirir, her parca bitince indirir.
# Bir parca cokerse yalniz o parca kaybolur. Kullanim: bash kaggle/parcali.sh [N=8]  (tools/gorsel_pilot icinden)
set -e
cd "$(dirname "$0")/.."
N=${1:-8}
U=kaggle/uret/uret.py
ADLAR=$(python3 -c "
s=open('$U').read(); s=s[:s.index('# --- ISLER SONU ---')]
s=s[s.index('ISLER'):]; exec(s); print(' '.join(i[0] for i in ISLER))")
set -- $ADLAR
echo "toplam $# is, parca boyu $N"
geri_al() { sed -i '' 's/^PARCA = .*/PARCA = None/' $U; }
trap geri_al EXIT
while [ $# -gt 0 ]; do
  P=(); for _ in $(seq 1 $N); do [ $# -gt 0 ] && { P+=("$1"); shift; }; done
  LISTE=$(printf '"%s", ' "${P[@]}")
  sed -i '' "s/^PARCA = .*/PARCA = [${LISTE%, }]/" $U
  echo "== parca: ${P[*]}"
  .venv/bin/kaggle kernels push -p kaggle/uret >/dev/null
  sleep 30; bas=$(date +%s)
  while true; do
    d=$(.venv/bin/kaggle kernels status sakoan/arobot-trellis-uret 2>&1 || true)  # gecici ag hatasi betigi oldurmesin
    case "$d" in
      *COMPLETE*) break;;
      *ERROR*|*CANCEL*) echo "HATA: $d"; exit 1;;
      *QUEUED*) [ $(( $(date +%s) - bas )) -gt 900 ] && echo "SIRADA_15DK" && bas=$(date +%s);;
    esac
    sleep 60
  done
  bash kaggle/indir.sh | grep -E "TAMAM|HATA" || true
done
echo "BITTI"
