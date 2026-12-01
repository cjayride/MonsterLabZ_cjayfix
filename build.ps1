$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$game = 'D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll'
$dll = Join-Path $root 'MonsterLabZ.dll'
$version = '3.0.20'

if (-not (Test-Path $game)) {
    throw "Valheim assembly not found: $game"
}
if (-not (Test-Path $dll)) {
    throw "Base MonsterLabZ.dll not found at $dll"
}

$heroicDll = Join-Path $root 'bin\Release\net480\Cjayride.MLZHeroicAltars.dll'
Push-Location $root
try {
    dotnet build (Join-Path $root 'Overlay.csproj') -c Release -v q
    if (-not (Test-Path $heroicDll)) {
        throw "Heroic altars plugin build failed: $heroicDll"
    }
}
finally {
    Pop-Location
}

Push-Location (Join-Path $root 'Patcher')
try {
    dotnet run -- $dll $game $dll $version
}
finally {
    Pop-Location
}

Write-Host ''
Write-Host "DLL:  $dll"
Write-Host "Heroic DLL: $heroicDll"
Write-Host '(No zip — copy these into your test profile BepInEx\plugins.)'
