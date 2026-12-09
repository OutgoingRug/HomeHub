# Instalace HomeHub Agenta jako služby Windows.
# Spusť v PowerShellu jako správce ve složce s publikovaným agentem:
#   powershell -ExecutionPolicy Bypass -File .\install-windows.ps1
#
# Odinstalace:
#   Stop-Service HomeHubAgent; sc.exe delete HomeHubAgent

$ErrorActionPreference = "Stop"
$serviceName = "HomeHubAgent"
$exe = Join-Path $PSScriptRoot "HomeHub.Agent.exe"

if (-not (Test-Path $exe)) { throw "Nenašel jsem $exe – spusť skript ve složce s publikovaným agentem." }

if (Get-Service $serviceName -ErrorAction SilentlyContinue) {
    Write-Host "Služba už existuje, zastavuji a mažu starou verzi..."
    Stop-Service $serviceName -ErrorAction SilentlyContinue
    sc.exe delete $serviceName | Out-Null
    Start-Sleep -Seconds 2
}

New-Service -Name $serviceName `
    -BinaryPathName "`"$exe`"" `
    -DisplayName "HomeHub Agent" `
    -Description "Posílá stav počítače (CPU, RAM, disky, síť) na server HomeHub." `
    -StartupType Automatic | Out-Null

# Když agent spadne, Windows ho po 5 s / 5 s / 60 s znovu spustí.
sc.exe failure $serviceName reset= 86400 actions= restart/5000/restart/5000/restart/60000 | Out-Null

Start-Service $serviceName
Get-Service $serviceName
