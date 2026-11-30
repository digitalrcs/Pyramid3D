# build-installer.ps1
# Builds the Windows game with Unity, then the installer with Inno Setup.
# The version number comes from the VERSION file in the project folder.
#
#   .\Installer\build-installer.ps1            # build game + installer
#   .\Installer\build-installer.ps1 -Release   # also publish a GitHub release
#
# Publishing creates the tag v<version> on digitalrcs/Pyramid3D and attaches
# the installer, which is what the in-game updater looks for.

param([switch]$Release, [switch]$SkipGame)

$ErrorActionPreference = "Stop"
$project = Split-Path $PSScriptRoot -Parent
$version = (Get-Content (Join-Path $project "VERSION")).Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "C:\Program Files (x86)\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $SkipGame) {
    Write-Host "Building Pyramid 3D $version with Unity..."
    & $unity -batchmode -quit -projectPath $project -executeMethod PyramidSetup.BuildWindows -logFile (Join-Path $project "Logs\build.log") | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Unity build failed; see Logs\build.log" }
}

Write-Host "Building the installer..."
& $iscc "/DAppVersion=$version" (Join-Path $PSScriptRoot "Pyramid3D.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }
$installer = Join-Path $project "Builds\Installer\Pyramid3D-Setup-$version.exe"
Write-Host "Installer: $installer"

if ($Release) {
    $notes = "Pyramid 3D $version. Download Pyramid3D-Setup-$version.exe and run it. Installed copies offer this update automatically."
    gh release create "v$version" $installer --repo digitalrcs/Pyramid3D --title "Pyramid 3D $version" --notes $notes
}
