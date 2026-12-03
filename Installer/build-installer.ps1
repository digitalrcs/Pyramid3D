# build-installer.ps1
# Builds the Windows game with Unity, then the installer with Inno Setup.
# The version number comes from the VERSION file in the project folder.
#
#   .\Installer\build-installer.ps1            # build game + installer
#   .\Installer\build-installer.ps1 -Release   # also publish a GitHub release
#   .\Installer\build-installer.ps1 -NoSign    # skip code signing
#
# When Installer\signing.json exists (see docs\CODE-SIGNING.md) the game EXE,
# Setup.exe and the uninstaller are signed with Azure Artifact Signing, and a
# release is refused unsigned unless -AllowUnsigned is given.
#
# Publishing creates the tag v<version> on digitalrcs/Pyramid3D and attaches
# the installer, which is what the in-game updater looks for.

param([switch]$Release, [switch]$SkipGame, [switch]$NoSign, [switch]$AllowUnsigned)

$ErrorActionPreference = "Stop"
$project = Split-Path $PSScriptRoot -Parent
$version = (Get-Content (Join-Path $project "VERSION")).Trim()
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe"
. (Join-Path $PSScriptRoot "signing.ps1")
$sign = (-not $NoSign) -and (Test-SigningConfigured)
if ($Release -and -not $sign -and -not $AllowUnsigned) { throw "Refusing an unsigned release: set up Installer\signing.json, or pass -AllowUnsigned." }
if ($sign) { Test-CodeSigning }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "C:\Program Files (x86)\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $SkipGame) {
    Write-Host "Building Pyramid 3D $version with Unity..."
    & $unity -batchmode -quit -projectPath $project -executeMethod PyramidSetup.BuildWindows -logFile (Join-Path $project "Logs\build.log") | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Unity build failed; see Logs\build.log" }
}

if ($sign) {
    Write-Host "Signing the game..."
    Invoke-GameSigning (Join-Path $project "Builds\Windows")
}

Write-Host "Building the installer..."
$isccArgs = @("/DAppVersion=$version")
if ($sign) { $isccArgs += "/DUseCodeSigning"; $isccArgs += (Get-InnoSignToolArgument) }
& $iscc @isccArgs (Join-Path $PSScriptRoot "Pyramid3D.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed" }
$installer = Join-Path $project "Builds\Installer\Pyramid3D-Setup-$version.exe"
Write-Host "Installer: $installer"
if ($sign) {
    $sig = Get-AuthenticodeSignature $installer
    if ($sig.Status -ne "Valid") { throw "Installer signature is $($sig.Status): $($sig.StatusMessage)" }
    Write-Host "Installer signed by $($sig.SignerCertificate.Subject)"
}

if ($Release) {
    $notes = "Pyramid 3D $version. Download Pyramid3D-Setup-$version.exe and run it. Installed copies offer this update automatically."
    gh release create "v$version" $installer --repo digitalrcs/Pyramid3D --title "Pyramid 3D $version" --notes $notes
}
