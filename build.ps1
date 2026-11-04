$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$game = 'D:\SteamLibrary\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll'
$dll = Join-Path $root 'MonsterLabZ.dll'
$version = '3.0.18'

if (-not (Test-Path $game)) {
    throw "Valheim assembly not found: $game"
}
if (-not (Test-Path $dll)) {
    throw "Base MonsterLabZ.dll not found at $dll"
}

Push-Location (Join-Path $root 'Patcher')
try {
    dotnet run -- $dll $game $dll $version
}
finally {
    Pop-Location
}

$dist = Join-Path $root 'dist'
$stage = Join-Path $dist 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage | Out-Null

Copy-Item $dll $stage
Copy-Item (Join-Path $root 'manifest.json') $stage
Copy-Item (Join-Path $root 'README.md') $stage
Copy-Item (Join-Path $root 'CHANGELOG.md') $stage
Copy-Item (Join-Path $root 'icon.png') $stage
if (Test-Path (Join-Path $root 'Package\LICENSE')) {
    Copy-Item (Join-Path $root 'Package\LICENSE') $stage
}

$zip = Join-Path $dist "MonsterLabZ_cjayfix-$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)

Write-Host ''
Write-Host "DLL:  $dll"
Write-Host "ZIP:  $zip"
Write-Host "Install BepInEx\plugins\MonsterLabZ.dll (not Cjayride.MonsterLabz_cjayfix.dll)."
