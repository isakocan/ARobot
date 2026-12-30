# Çekim kipli oyunu bir sahne klasöründe görünmez çalıştırır.  bash cek.sh <gorunmez.py> <Stillhouse.exe> <sahne klasörü>
Y="$3"; export AROBOT_CEKIM="$Y" ARAKI_KAYIT="$Y" AROBOT_DIL=en AROBOT_MOBIL_ONIZLEME=1 AROBOT_TELSIZ=0
rm -f "$Y/oyun.mp4" "$Y/oyun.f32"
python "$1" "$2" -screen-width ${EN:-1920} -screen-height ${BOY:-1080} -screen-fullscreen 0 -popupwindow -logFile "$Y/oyun.log"
grep -E "\[Cekim\]|Exception|Error" "$Y/oyun.log" | sort | uniq -c | head -12
