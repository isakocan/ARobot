# Kayıtlı gerçek turu canlı robot gibi yayınlar, oyunu ona bağlar ve belirli aralıkla ekran görüntüsü alır. Robot gerekmez.
#   pwsh -NoProfile -File tools/oyun_deneme/tekrar.ps1 -kayit C:\...\veri_setleri\turlar\2026-12-15_22-49-15 -sure 110
#   -ortam Firtina|Cereyan|Tren|Doseme|Sokak: iş dosyasındaki ev hâlini zorlar
param([Parameter(Mandatory)][string]$kayit,[string]$cikti='',[int]$sure=110,[string]$far='1',[int]$bas=0,[string]$ortam='',[string]$oyun='')
$kok=(Resolve-Path "$PSScriptRoot\..\..").Path
if(!$cikti){$cikti="$kok\build\deneme_cikti\tekrar"}
if(!$oyun){$oyun="$kok\build\deneme\Stillhouse\Stillhouse.exe"; if(!(Test-Path $oyun)){$oyun="$kok\build\Stillhouse\Stillhouse.exe"}}
Get-ChildItem Env:AROBOT_*,Env:ARAKI_* -ErrorAction SilentlyContinue | Remove-Item
New-Item -ItemType Directory -Force $cikti | Out-Null
$r=Start-Process python -ArgumentList "`"$kok\tools\sahte_robot.py`" `"$kayit`" --bas $bas" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$cikti\robot.txt" -RedirectStandardError "$cikti\robot_hata.txt"
Start-Sleep 4
$env:AROBOT_ROBOT='127.0.0.1'; $env:AROBOT_PANEL_PORT='8090'; $env:AROBOT_OTOTUR='1'; $env:AROBOT_OLUMSUZ='1'; $env:AROBOT_KAYIT_YERI=$cikti; $env:AROBOT_EKRAN_ARALIK='2'; $env:AROBOT_SEVIYE='3'; $env:AROBOT_FAR=$far; if($ortam){$env:AROBOT_ORTAM=$ortam}
$p=Start-Process $oyun -ArgumentList "-screen-fullscreen 0 -screen-width 1600 -screen-height 720 -logFile `"$cikti\oyun.log`"" -PassThru
Start-Sleep $sure
$null=$p.CloseMainWindow(); Start-Sleep 4; Stop-Process -Id $p.Id,$r.Id -Force -ErrorAction SilentlyContinue
"cikti: $cikti"
