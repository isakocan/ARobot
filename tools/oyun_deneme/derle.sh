#!/bin/bash
# Oyunu derler. Kullanım: bash tools/oyun_deneme/derle.sh [windows|android] [deneme]
#   deneme: kullanıcının açık oyununa dokunmadan build/deneme içine derler (yalnız windows)
KOK="$(cd "$(dirname "$0")/../.." && pwd)"
HEDEF=Windows; [ "$1" = android ] && HEDEF=Android
unset AROBOT_DERLEME_KLASORU
[ "$2" = deneme ] && export AROBOT_DERLEME_KLASORU="$(cygpath -m "$KOK/build/deneme")"
mkdir -p "$KOK/build"; GUNLUK="$KOK/build/derle_$HEDEF.log"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Unity.exe}"
python "$(cygpath -m "$KOK/tools/gorunmez.py")" "$UNITY" -batchmode -quit -projectPath "$(cygpath -w "$KOK/unity")" -executeMethod "ARaki.EditorTools.StillhouseSahneKurucu.$HEDEF" -logFile "$(cygpath -w "$GUNLUK")"
KOD=$?
echo "cikis $KOD"; grep -E "error CS|Shader error|Build Finished" "$GUNLUK" | sort -u | head -20
exit $KOD
