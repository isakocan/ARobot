#!/bin/bash
# Hızlı oyunu pencere açmadan dener, görüntüleri klasöre yazar (kullanıcı PC'deyken de çalışır).
#   bash tools/hizli_oyun/gizli_dene.sh yakala|yaris|kesif|garaj [ek]          sanal robotla, ek: hizli0 gibi AROBOT_SHOT_TEK, İngilizcesi hizli0english
#   bash tools/hizli_oyun/gizli_dene.sh kayit <tur klasörü> [saniye] [baş kare]   kayıtlı gerçek turla, motor kilitli
#   IP=127.0.0.2 CIKTI_AD=x ... aynı anda ikinci kayıt. AROBOT_DENEME_SAFARI=1 kayıtta safari. AROBOT_DENEME_PIST=<olmayan dosya> pist robotun kendi yolundan
#   ON=542-1664 AROBOT_DENEME_ON=1: önce o kareler hızlı oynar, oda ve işaretler gerçekteki keşif turu gibi öğrenilmiş başlar
KOK="$(cd "$(dirname "$0")/../.." && pwd)"; MOD="$1"; OYUN="${OYUN:-$KOK/build/HizliOyun/HizliOyun.exe}"
CIKTI="$(cygpath -m "$KOK")/build/deneme_cikti/gizli_${CIKTI_AD:-$MOD}"; mkdir -p "$CIKTI"
EK="-batchmode -screen-fullscreen 0 -screen-width 1600 -screen-height 720 -logFile $CIKTI/oyun.log"
if [ "$MOD" = kayit ]; then
  python "$KOK/tools/sahte_robot.py" "$2" --bas "${4:-0}" --ip "${IP:-127.0.0.1}" ${ON:+--on "$ON"} > "$CIKTI/robot.txt" 2>&1 & ROBOT=$!
  sleep 3
  AROBOT_ROBOT="${IP:-127.0.0.1}" AROBOT_PANEL_PORT=8090 AROBOT_OTOTUR=1 AROBOT_OLUMSUZ=1 AROBOT_KAYIT_YERI="$CIKTI" timeout "${3:-60}" python "$(cygpath -m "$KOK/tools/gorunmez.py")" "$OYUN" $EK
  kill $ROBOT 2>/dev/null
else
  AROBOT_SHOT_DIR="$CIKTI" AROBOT_SHOT_MOD="$MOD" AROBOT_SHOT_TEK="${2:-hizli0}" timeout 170 python "$(cygpath -m "$KOK/tools/gorunmez.py")" "$OYUN" $EK
fi
grep -E "\[HizliOyun\]|Exception|rror" "$CIKTI/oyun.log" | sort -u | cut -c1-260 | tail -40
echo "cikti: $CIKTI"
