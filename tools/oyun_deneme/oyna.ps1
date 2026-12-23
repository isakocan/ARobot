# Robotsuz deneme: oyunu ekran dışında açar, kendi kendine oynatır, görüntü ve ölçümleri klasöre yazar.
#   pwsh -NoProfile -File tools/oyun_deneme/oyna.ps1 -mod huylar -sure 300
#   mod: tur (bütün ekranlar, ~1,5 dk), huylar (türlere özel davranışlar ve madalyon, ~4 dk), yaratik (10 tür, ~8 dk),
#        egitim (saha eğitimini baştan sona oynar, ~6 dk)
#   -telefon: telefon düzeni ve ekran oranı (20:9). -dil en: İngilizce, çevirisi olmayan yazılar eksik.txt'ye düşer
param([string]$mod='huylar',[string]$cikti='',[int]$sure=600,[string]$tek='',[string]$oyun='',[switch]$telefon,[string]$dil='',[string]$sanal='')
$kok=(Resolve-Path "$PSScriptRoot\..\..").Path
if(!$cikti){$cikti="$kok\build\deneme_cikti\$mod" + $(if($telefon){'_telefon'}) + $(if($dil){"_$dil"})}
if(!$oyun){$oyun="$kok\build\deneme\Stillhouse\Stillhouse.exe"; if(!(Test-Path $oyun)){$oyun="$kok\build\Stillhouse\Stillhouse.exe"}}
Get-ChildItem Env:AROBOT_*,Env:ARAKI_* -ErrorAction SilentlyContinue | Remove-Item
New-Item -ItemType Directory -Force $cikti | Out-Null
$env:AROBOT_SHOT_DIR=$cikti; $env:AROBOT_SHOT_MOD=$mod; if($tek){$env:AROBOT_SHOT_TEK=$tek}; if($sanal){$env:AROBOT_SANAL=$sanal}
$en=1600; $boy=900
if($telefon){$env:AROBOT_MOBIL_ONIZLEME='1'; $boy=720}
$env:AROBOT_DIL=$(if($dil){$dil}else{'tr'})
if($dil){$env:AROBOT_DIL_EKSIK="$cikti\eksik.txt"; Remove-Item "$cikti\eksik.txt" -ErrorAction SilentlyContinue}
Add-Type -Name W -Namespace U -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetWindowPos(System.IntPtr h,System.IntPtr a,int x,int y,int cx,int cy,uint f);'
$p=Start-Process $oyun -ArgumentList "-screen-fullscreen 0 -screen-width $en -screen-height $boy -logFile `"$cikti\oyun.log`"" -PassThru
for($i=0;$i -lt 60;$i++){ Start-Sleep -Milliseconds 250; $p.Refresh(); if($p.MainWindowHandle -ne 0){ [void][U.W]::SetWindowPos($p.MainWindowHandle,[IntPtr]1,-4000,0,0,0,0x11); if($i -gt 24){break} } }
$p | Wait-Process -Timeout $sure -ErrorAction SilentlyContinue
if(!$p.HasExited){ "zaman doldu"; Stop-Process -Id $p.Id -Force }
"hata sayisi: $((Select-String -Path "$cikti\oyun.log" -Pattern 'Exception' -ErrorAction SilentlyContinue | Measure-Object).Count)  cikti: $cikti"
if($dil -and (Test-Path "$cikti\eksik.txt")){ "cevirisi eksik: $((Select-String -Path "$cikti\eksik.txt" -Pattern '^= ' | Measure-Object).Count)" }
