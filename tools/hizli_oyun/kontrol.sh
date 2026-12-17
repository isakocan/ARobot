#!/bin/bash
# Unity'yi açmadan hızlı oyunun C# hatalarını gösterir (~10 sn). En az bir derleme yapılmış olmalı.
KOK="$(cd "$(dirname "$0")/../.." && pwd)"; cd "$KOK/unity" || exit 1
DAG=1900b0aP; [ "$1" = android ] && DAG=1300b0aP
ED="${UNITY_DATA:-/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Data}"
OUT="$KOK/build/hizli"; mkdir -p "$OUT"
grep -vE '^"?Assets/.*\.cs"?$|^-?/?-?(out|refout|doc|pdb|generatedfilesout)' "Library/Bee/artifacts/$DAG.dag/HizliOyun.Runtime.rsp" > "$OUT/h.rsp" || { echo "once bir kez derle"; exit 1; }
find Assets/HizliOyun/Kod -name '*.cs' | sed 's/.*/"&"/' >> "$OUT/h.rsp"
echo "/out:\"$(cygpath -m "$OUT")/h.dll\"" >> "$OUT/h.rsp"
DOTNET=$(find "$ED/NetCoreRuntime" -maxdepth 1 -name 'dotnet.exe' | head -1); CSC="$ED/DotNetSdkRoslyn/csc.dll"
if [ -n "$DOTNET" ]; then "$DOTNET" "$(cygpath -w "$CSC")" @"$(cygpath -w "$OUT/h.rsp")"; else "$ED/netcorerun/netcorerun.exe" "$(cygpath -w "$CSC")" @"$(cygpath -w "$OUT/h.rsp")"; fi 2>&1 | grep -E "error|Error" | sort -u | head -40
echo "kontrol bitti"
