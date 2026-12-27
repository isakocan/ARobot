#!/bin/bash
# Yaris kurallarini Unity'siz, ~5 saniyede 108 yarisla olcer. Oyunun kendi kodunu kullanir, dosyalari degistirmez.
#   bash tools/hizli_oyun/denge/denge.sh                              simdiki ayar
#   bash tools/hizli_oyun/denge/denge.sh HizNormal=0.33 AltinDizi=7   Ayarlar.cs sayilarini yalniz bu kosuda ezer
#   bash tools/hizli_oyun/denge/denge.sh ayrinti                      her pist ayri satir
#   bash tools/hizli_oyun/denge/denge.sh kesif                        kesif turu, ardindan iki yaris (ikincisi hayaletli)
#   bash tools/hizli_oyun/denge/denge.sh duz                          duz pist: kesiften bitise, dar oda dahil (duz.csv)
#   bash tools/hizli_oyun/denge/denge.sh akis                         kameranin akiciligi
#   bash tools/hizli_oyun/denge/denge.sh durus                        kosul bozulunca teker ayni karede duruyor mu
#   bash tools/hizli_oyun/denge/denge.sh serit                        cubukla serit degistirince robot ne kadar tasar
# DENGE_EK=2 gibi bir ek ayri klasorde calistirir, modlar ayni anda kosabilir.
B="$(cd "$(dirname "$0")" && pwd)"; KOK="$(cd "$B/../../.." && pwd)"; K="$KOK/unity/Assets/HizliOyun/Kod"; C="$KOK/build/denge$DENGE_EK"
ED="/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Data"; NET="$ED/NetCoreRuntime"; M="$ED/Managed/UnityEngine"
mkdir -p "$C"; rm -f "$C"/*.cs; cd "$C" || exit 1
cp -n "$M/UnityEngine.CoreModule.dll" "$M/UnityEngine.SharedInternalsModule.dll" "$M/UnityEngine.AudioModule.dll" . 2>/dev/null
cp "$K"/{Ayarlar,Deneme}.cs "$K"/Pist/{Pist,DuzPist,PistCikarici,Kesif}.cs "$K"/Surus/*.cs "$K"/Kaynak/{ISurusKaynagi,SanalRobot,ElleSurus}.cs "$K"/Yaris/{YarisOyunu,YarisSurpriz,Rakip,DenemeOyuncusu}.cs "$B"/{Kos,Akis}.cs .
[ -f "$K/Yaris/Hayalet.cs" ] && cp "$K/Yaris/Hayalet.cs" .
if [ -f "$K/Gorsel/Goz.cs" ]; then cp "$K/Gorsel/Goz.cs" .; else cp "$B/Goz.cs" .; fi
MOD=""; for a in "$@"; do case "$a" in *=*) k=${a%%=*}; v=${a#*=}; grep -qE "\b$k = -?[0-9.]+f?" Ayarlar.cs || echo "BOYLE BIR AYAR YOK: $k"; sed -i -E "s/\b$k = -?[0-9.]+(f?)/$k = $v\1/" Ayarlar.cs;; *) MOD="$a";; esac; done
{ echo '/nologo /nostdlib+ /noconfig /optimize+ /langversion:9 /target:exe /out:kos.dll /nowarn:CS1701,CS1702,CS0649,CS0414'
  for f in "$NET/shared/Microsoft.NETCore.App/6.0.21/"{System.*,mscorlib,netstandard}.dll; do case "$f" in *Native*) ;; *) echo "/r:\"C:/${f#/c/}\"";; esac; done
  echo '/r:UnityEngine.CoreModule.dll /r:UnityEngine.SharedInternalsModule.dll /r:UnityEngine.AudioModule.dll'; ls *.cs; } > k.rsp
echo '{"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":"6.0.21"}}}' > kos.runtimeconfig.json
rm -f kos.dll; "$NET/dotnet.exe" "$(cygpath -w "$ED/DotNetSdkRoslyn/csc.dll")" @k.rsp 2>&1 | grep error | head -12
[ -f kos.dll ] && "$NET/dotnet.exe" kos.dll $MOD
