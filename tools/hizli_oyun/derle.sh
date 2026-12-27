#!/bin/bash
# Hızlı oyunu derler. Kullanım: bash tools/hizli_oyun/derle.sh [windows|android]
KOK="$(cd "$(dirname "$0")/../.." && pwd)"
HEDEF=Windows; BT=Win64; [ "$1" = android ] && { HEDEF=Android; BT=Android; }
mkdir -p "$KOK/build"; GUNLUK="$KOK/build/hizli_$HEDEF.log"
UNITY="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Unity.exe}"
python "$(cygpath -m "$KOK/tools/gorunmez.py")" "$UNITY" -batchmode -quit -buildTarget $BT -projectPath "$(cygpath -w "$KOK/unity")" -executeMethod "HizliOyun.EditorTools.SahneKurucu.$HEDEF" -logFile "$(cygpath -w "$GUNLUK")"
KOD=$?
echo "cikis $KOD"; grep -E "error CS|Shader error|Build Finished|\[SahneKurucu\]|Exception:" "$GUNLUK" | sort -u | head -30
exit $KOD
