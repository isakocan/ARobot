#!/bin/bash
# Unity'yi açmadan yalnız C# hatalarını gösterir (~10 sn). Unity'nin son derlemesinin ayarlarını kullanır, oyun üretmez.
#   bash tools/oyun_deneme/hizli_kontrol.sh [windows|android]
KOK="$(cd "$(dirname "$0")/../.." && pwd)"; cd "$KOK/unity" || exit 1
DAG=1900b0aP; [ "$1" = android ] && DAG=1300b0aP
ED="${UNITY_DATA:-/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Data}"
OUT="$KOK/build/hizli"; mkdir -p "$OUT"
grep -vE '^"?Assets/.*\.cs"?$|^-?/?-?(out|refout|doc|pdb|generatedfilesout)' "Library/Bee/artifacts/$DAG.dag/ARaki.Runtime.rsp" > "$OUT/k.rsp"
find Assets/_Project/Scripts -name '*.cs' -not -path '*/Editor/*' | sed 's/.*/"&"/' >> "$OUT/k.rsp"
echo "/out:\"$(cygpath -m "$OUT")/k.dll\"" >> "$OUT/k.rsp"
DOTNET=$(find "$ED/NetCoreRuntime" -maxdepth 1 -name 'dotnet.exe' | head -1); CSC="$ED/DotNetSdkRoslyn/csc.dll"
if [ -n "$DOTNET" ]; then "$DOTNET" "$(cygpath -w "$CSC")" @"$(cygpath -w "$OUT/k.rsp")"; else "$ED/netcorerun/netcorerun.exe" "$(cygpath -w "$CSC")" @"$(cygpath -w "$OUT/k.rsp")"; fi 2>&1 | grep -E "error|Error" | sort -u | head -40
echo "kontrol bitti"
