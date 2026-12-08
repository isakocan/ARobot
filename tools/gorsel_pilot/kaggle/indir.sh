#!/bin/bash
# Kaggle uretim isinin (arobot-trellis-uret) ciktilarini modeller/ klasorune indirir.
# Kullanim: bash kaggle/indir.sh   (tools/gorsel_pilot icinden)
set -e
cd "$(dirname "$0")/.."
.venv/bin/kaggle kernels status sakoan/arobot-trellis-uret
G=$(mktemp -d)
.venv/bin/kaggle kernels output sakoan/arobot-trellis-uret -p "$G" >/dev/null
cp "$G"/modeller/*.glb "$G"/modeller/*.log modeller/
grep -h "TAMAM\|HATA" "$G"/*.log | sed 's/.*"data":"//; s/\\n.*//' || true
ls modeller/*.glb
rm -rf "$G"
