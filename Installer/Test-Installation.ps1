# Post-install acceptance check on the packaging PC. Reads the installed
# application and compares it with the signed candidate, leaving user data alone.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$InstallDir, [string]$SetupLog)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'signing.ps1')
. (Join-Path $PSScriptRoot 'WindowsPackage.ps1')
. (Join-Path $project 'Tools/PlayerBuild.ps1')

$version = [IO.File]::ReadAllText((Join-Path $project 'VERSION')).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version.' }
$commit = git -C $project rev-parse --verify HEAD
if ($LASTEXITCODE -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'Missing source revision.' }
$candidate = Join-Path $project "Builds/Candidates/$version"
$source = Join-Path $candidate 'Windows'
$receipt = Get-CandidateManifest -Folder $source -Version $version -Commit $commit -Signed
if ($receipt -cne [IO.File]::ReadAllText((Join-Path $candidate 'player.json'))) {
    throw 'The candidate or source revision has changed.'
}

$install = (Get-Item -LiteralPath $InstallDir).FullName
$exe = Join-Path $install 'Pyramid3D.exe'
$assembly = Assert-PyramidPlayer -Player $exe -Version $version -Channel windows
if ($assembly -cne ($receipt | ConvertFrom-Json).assembly) { throw 'Different game code installed.' }
$files = Get-InstallerSources -Folder $source
$differences = foreach ($item in $files.GetEnumerator()) {
    $installed = Join-Path $install $item.Key
    if (!(Test-Path -LiteralPath $installed -PathType Leaf) -or
        (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -cne
        (Get-FileHash -LiteralPath $item.Value -Algorithm SHA256).Hash) {
        $item.Key
    }
}
if ($differences) { throw ('Installed files missing or changed: ' + ($differences -join ', ')) }
Assert-GameSignature -Path $exe
Assert-GameSignature -Path (Join-Path $install 'Pyramid3D_Data/Plugins/x86_64/lib_burst_generated.dll')
$uninstallers = @(Get-ChildItem -LiteralPath $install -File -Filter 'unins*.exe' |
    Where-Object { $_.Name -match '^unins\d+\.exe$' })
if ($uninstallers.Count -ne 1) { throw 'Check the installed uninstaller count.' }
Assert-GameSignature -Path $uninstallers[0].FullName
Write-Host "Verified $($files.Count) installed files, $version game code and three timestamped signatures."

if ($SetupLog) {
    $log = Get-Content -LiteralPath $SetupLog -Raw
    $art = @('Threshold.png','Procession.png','SolarBarge.png','Weighing.png')
    $index = 0
    foreach ($file in $art) {
        $number = $art.IndexOf($file) + 1
        $marker = "Pyramid gallery $number of 4 ($file)"
        $index = $log.IndexOf($marker, $index, [StringComparison]::Ordinal)
        if ($index -lt 0) { throw "Missing or out of order in the visible Setup log: $file" }
        if (Test-Path -LiteralPath (Join-Path $install $file)) { throw "Unexpected gallery file at install root: $file" }
    }
    if ($log -match 'Skipping gallery\.|Gallery unavailable\.') { throw 'Check the gallery warnings.' }
    Write-Host "Verified four gallery entries in order and no loose artwork at the install root."
}
