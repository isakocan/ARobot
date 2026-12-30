#!/bin/bash
# Oyunun katmanlarını plan.csv'ye göre penceresiz çizer. Kullanım: [OYUN=<derleme klasörü>] oyunu_ciz.sh <çekim klasörü (C:/... biçiminde)>
cd "${OYUN:-$(dirname "$0")/../../build/HizliOyun}" || exit 1
rm -rf "$1/kayit" "$1/ar" "$1/hud"      # önceki çizimin hayaleti ve kareleri karışmasın
W="${1//\//\\}"; AROBOT_SHOT_DIR="$W" AROBOT_SHOT_MOD=cekim ./HizliOyun.exe -batchmode -screen-width 1920 -screen-height 1080 -logFile "$W\\oyun.log" >/dev/null
grep -E "\[Cekim\]|Exception" "$1/oyun.log" | head -5
