# Robotu (Jetson) bulunduğu ağda bulur.
# Önce jetson.local adını dener; çalışmazsa (ör. okul ağı) bilgisayarın alt ağını tarar ve
# robot panelinin /api/durum cevabından robotu tanır. Bulduğu adresi ~/.ssh/config içindeki
# "Host jetson" kaydına yazar; böylece "ssh jetson" ve Jetson Ekranı her ağda çalışır.
#
#   robotu_bul.ps1          adresi bulur, SSH ayarını günceller, adresi yazar
#   robotu_bul.ps1 -Sur     ayrıca sürüş sayfasını tarayıcıda açar
param([switch]$Sur)

$ErrorActionPreference = "Stop"
$sshConfig = Join-Path $env:USERPROFILE ".ssh\config"

function Robot-mu($ip) {
    try {
        $d = Invoke-RestMethod "http://$ip/api/durum" -TimeoutSec 2
        return [bool]$d.kurulum_agi
    } catch { return $false }
}

function Ada-Gore-Bul {
    try {
        $ip = [System.Net.Dns]::GetHostAddresses("jetson.local") |
            Where-Object AddressFamily -eq "InterNetwork" | Select-Object -First 1
        if ($ip -and (Robot-mu $ip.IPAddressToString)) { return $ip.IPAddressToString }
    } catch {}
    return $null
}

function Kayitli-Adresi-Dene {
    if (-not (Test-Path $sshConfig)) { return $null }
    $icinde = $false
    foreach ($s in Get-Content $sshConfig) {
        if ($s -match "^\s*Host\s+") { $icinde = ($s -match "^\s*Host\s+jetson\s*$") }
        elseif ($icinde -and $s -match "^\s*HostName\s+(\d+\.\d+\.\d+\.\d+)\s*$") {
            if (Robot-mu $Matches[1]) { return $Matches[1] }
            return $null
        }
    }
    return $null
}

function Blok-Tara($onek, $kendiIp) {
    $denemeler = 1..254 | Where-Object { "$onek.$_" -ne $kendiIp } | ForEach-Object {
        $c = New-Object System.Net.Sockets.TcpClient
        [pscustomobject]@{ Ip = "$onek.$_"; Istemci = $c; Is = $c.ConnectAsync("$onek.$_", 80) }
    }
    Start-Sleep -Milliseconds 650
    $acik = $denemeler | Where-Object { $_.Is.Status -eq "RanToCompletion" -and $_.Istemci.Connected } | ForEach-Object Ip
    $denemeler | ForEach-Object { $_.Istemci.Dispose() }
    foreach ($ip in $acik) { if (Robot-mu $ip) { return $ip } }
    return $null
}

function Agi-Tara {
    $yerel = Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object { $_.PrefixOrigin -in "Dhcp", "Manual" -and $_.IPAddress -notlike "169.254.*" -and $_.InterfaceAlias -notlike "*vEthernet*" }
    foreach ($a in $yerel) {
        $p = ($a.IPAddress -split "\.") | ForEach-Object { [int]$_ }
        $kendiBlok = $p[2]
        # Ev agi (/24) icin tek blok, okul agi (/22, /21 vb.) icin tum /24 bloklari (en cok /20 = 16 blok)
        $prefix = [Math]::Max(20, [Math]::Min(24, [int]$a.PrefixLength))
        $blokSayisi = [Math]::Pow(2, 24 - $prefix)
        $basBlok = [int]([Math]::Floor($kendiBlok / $blokSayisi) * $blokSayisi)
        $sonBlok = $basBlok + $blokSayisi - 1
        # Once kendi /24 bloguna bak (ev aginda aninda biter), sonra komsu bloklara gec
        $bloklar = @($kendiBlok) + ($basBlok..$sonBlok | Where-Object { $_ -ne $kendiBlok })
        foreach ($b in $bloklar) {
            $bulunan = Blok-Tara "$($p[0]).$($p[1]).$b" $a.IPAddress
            if ($bulunan) { return $bulunan }
        }
    }
    return $null
}

function Ssh-Ayarini-Guncelle($ip) {
    if (-not (Test-Path $sshConfig)) { return }
    $satirlar = Get-Content $sshConfig
    $icinde = $false
    $yeni = foreach ($s in $satirlar) {
        if ($s -match "^\s*Host\s+") { $icinde = ($s -match "^\s*Host\s+jetson\s*$") }
        if ($icinde -and $s -match "^\s*HostName\s+") { "    HostName $ip" } else { $s }
    }
    Set-Content -Path $sshConfig -Value $yeni -Encoding ASCII
}

$ip = Kayitli-Adresi-Dene
if (-not $ip) { $ip = Ada-Gore-Bul }
if (-not $ip) { $ip = Agi-Tara }
if (-not $ip) {
    Write-Output "Robot bulunamadi."
    if ($Sur) {
        Add-Type -AssemblyName System.Windows.Forms
        [System.Windows.Forms.MessageBox]::Show("Robot bu ağda bulunamadı.`n`nBilgisayar ile robot aynı Wi-Fi ağında mı? Robot yeni açıldıysa 1-2 dakika bekleyip tekrar dene.", "Robot Paneli", "OK", "Warning") | Out-Null
    }
    exit 1
}
Ssh-Ayarini-Guncelle $ip
Write-Output $ip
if ($Sur) { Start-Process "http://${ip}:8080/" }
