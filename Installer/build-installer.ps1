# Build from HEAD in a fresh project so the editor cannot rewrite the working tree.
#   ./Installer/build-installer.ps1 -GameOnly    # unsigned, then test the exact files
#   ./Installer/build-installer.ps1 -SkipGame -NoSign  # rehearse Setup without Azure
#   ./Installer/build-installer.ps1 -SkipGame    # sign a verified candidate and Setup
#   ./Installer/build-installer.ps1 -SkipGame -Release -Trailer <mp4> -Notes <md>
[CmdletBinding()]
param(
    [switch]$GameOnly, [switch]$SkipGame, [switch]$NoSign, [switch]$Release,
    [string]$Trailer, [string]$Notes,
    [ValidatePattern('^[0-9a-f]{32}$')][string]$ShaderCacheFrom,
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe'
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'signing.ps1')
. (Join-Path $PSScriptRoot 'WindowsPackage.ps1')
. (Join-Path $PSScriptRoot 'WizardArtwork.ps1')
. (Join-Path $project 'Tools/PlayerBuild.ps1')

if ($GameOnly -and $SkipGame) { throw 'Choose either -GameOnly or -SkipGame.' }
if ($Release -and ($NoSign -or $GameOnly -or !$SkipGame -or !$Trailer -or !$Notes)) {
    throw 'Release requires the signed, tested -SkipGame candidate, its -Trailer and -Notes.'
}
$version = [IO.File]::ReadAllText((Join-Path $project 'VERSION')).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid VERSION.' }
$commit = git -C $project rev-parse --verify HEAD
if ($LASTEXITCODE -or $commit -notmatch '^[0-9a-f]{40}$') { throw 'Use a Git checkout of Pyramid3D.' }
$root = git -C $project rev-parse --show-toplevel
if ($LASTEXITCODE -or (Get-Item -LiteralPath $root).FullName -ne $project) { throw 'Wrong Git project.' }
git -C $project diff --quiet $commit -- VERSION Installer Tools/PlayerBuild.ps1 Tools/IntroTimeline.ps1 Tools/record-intro.ps1 LICENSE.md docs/Pyramid3D-PlayerGuide.pdf ArtSource/Branding ArtSource/Fonts 'ArtSource/LICENSES-*.md'
if ($LASTEXITCODE) { throw 'Commit the packaging inputs first.' }

$builds = Join-Path $project 'Builds'
$candidate = Join-Path $builds "Candidates/$version"
$trial = Join-Path $candidate 'Unsigned'
$source = Join-Path $trial 'Windows'
$receipt = Join-Path $trial 'player.json'
$final = Join-Path $candidate 'Windows'
$receiptSigned = Join-Path $candidate 'player.json'
$setupName = "Pyramid3D-Setup-$version.exe"

function Copy-Player([string]$From, [string]$To, [switch]$UnityOutput) {
    if (Test-Path -LiteralPath $To) { throw "Destination already exists: $To" }
    foreach ($file in Get-WindowsPayload -Folder $From -UnityOutput:$UnityOutput) {
        $dest = Join-Path $To $file
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
        [IO.File]::Copy((Join-Path $From $file),$dest)
    }
}

if (!$SkipGame) {
    if (Test-Path -LiteralPath $candidate) { throw "Archive the existing $candidate or use -SkipGame." }
    $work = Join-Path $builds ('Packaging/' + [guid]::NewGuid().ToString('N'))
    $clean = [IO.Directory]::CreateDirectory((Join-Path $work 'Project')).FullName
    $archive = Join-Path $work 'source.tar'
    $log = Join-Path $work 'build.log'
    # Unity packages everything under Resources. Keep the gallery files in
    # the source project only while redistribution permission is pending.
    $omit = @('Assets/Resources/Music/quest_gallery.ogg','Assets/Resources/RoomArt/QuestTribute.png')
    $paths = @('Assets','Packages','ProjectSettings','VERSION')
    foreach ($file in $omit) { $paths += @(":(exclude)$file",":(exclude)$file.meta") }
    git -C $project archive --format=tar -o $archive $commit -- @paths
    if ($LASTEXITCODE) { throw 'Cannot export the selected source revision.' }
    & tar.exe -xf $archive -C $clean
    if ($LASTEXITCODE) { throw 'Cannot extract the project.' }
    foreach ($file in $omit) {
        if ((Test-Path -LiteralPath "$clean/$file") -or (Test-Path -LiteralPath "$clean/$file.meta")) {
            throw "Unexpected gallery asset in Windows export: $file"
        }
    }
    # Optional for repeat builds on the same PC. Reuse only Unity's keyed
    # shader cache. Scenes, scripts and player data are always rebuilt.
    if ($ShaderCacheFrom) {
        $cache = Join-Path $builds "Packaging/$ShaderCacheFrom/Project/Library/ShaderCache"
        if (!(Test-Path -LiteralPath $cache -PathType Container)) { throw 'Missing local shader cache.' }
        & robocopy.exe $cache (Join-Path $clean 'Library/ShaderCache') /E /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -gt 7) { throw 'Cannot stage the local shader cache.' }
    }
    Write-Host "Building $version at $commit. Unity log $log"
    $arguments = '-batchmode -quit -projectPath "' + $clean + '" -executeMethod PyramidSetup.BuildWindows -logFile "' + $log + '"'
    $process = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Build result: Succeeded' -Quiet) -or
        (Select-String -LiteralPath $log -Pattern 'Script attached to .* is missing or no valid script|Shader error in |\berror CS\d{4}\b' -Quiet)) {
        throw "Unity build failed. See $log."
    }
    Copy-Player -From (Join-Path $clean 'Builds/Windows') -To $source -UnityOutput
    $manifest = Get-CandidateManifest -Folder $source -Version $version -Commit $commit
    [IO.File]::WriteAllText($receipt,$manifest)
    Write-Host "Verified unsigned player in $source"
    if ($GameOnly) { return }
} else {
    $manifest = Get-CandidateManifest -Folder $source -Version $version -Commit $commit
    if ($manifest -cne [IO.File]::ReadAllText($receipt)) { throw 'Candidate or Git revision changed since compilation.' }
}

$sign = !$NoSign -and (Test-SigningConfigured)
if ($Release -and !$sign) { throw 'A signed candidate is required.' }
if ($sign) {
    if (!(Test-Path -LiteralPath $receiptSigned)) {
        if ($Release) { throw 'Build and validate signed Setup before publishing.' }
        Test-CodeSigning
        $stage = Join-Path $candidate ('Signing-' + [guid]::NewGuid().ToString('N'))
        Copy-Player -From $source -To $stage
        if ((Get-CandidateManifest -Folder $stage -Version $version -Commit $commit) -cne $manifest) {
            throw 'The staging copy differs from the tested game.'
        }
        Invoke-GameSigning -BuildFolder $stage
        $signed = Get-CandidateManifest -Folder $stage -Version $version -Commit $commit -Signed
        if (!(($stage -like "$candidate\Signing-*") -and $final -eq (Join-Path $candidate 'Windows'))) {
            throw 'Unexpected signing paths.'
        }
        [IO.Directory]::Move($stage,$final)
        [IO.File]::WriteAllText($receiptSigned,$signed)
    }
    $signed = Get-CandidateManifest -Folder $final -Version $version -Commit $commit -Signed
    if ($signed -cne [IO.File]::ReadAllText($receiptSigned)) { throw 'Signed candidate has changed.' }
    $folder = $final
    $target = $candidate
} else {
    Write-Host 'Local rehearsal only. Player and installer are unsigned.'
    $folder = $source
    $target = $trial
}
$setup = Join-Path $target $setupName
$setupHash = "$setup.sha256"
if ($Release) {
    Assert-GameSignature -Path $setup
    if (((Get-FileHash -LiteralPath $setup).Hash + '  ' + $setupName) -cne [IO.File]::ReadAllText($setupHash).Trim()) {
        throw 'Installer changed since signing.'
    }
    & (Join-Path $PSScriptRoot 'Publish-Release.ps1') -Version $version -Commit $commit -Setup $setup -Trailer $Trailer -Notes $Notes
    return
}
if (Test-Path -LiteralPath $setup) { throw "Setup already exists at $setup." }
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
          "C:\Program Files (x86)\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$iscc) { throw 'Install Inno Setup 6.7 or later.' }
$artwork = Join-Path $target ('WizardArt-' + [guid]::NewGuid().ToString('N'))
New-WizardArtwork -Folder $artwork -Commit $commit
$include = Join-Path $target 'payload.iss'
Write-InstallerFiles -Folder $folder -IncludePath $include
$isccArgs = @('/Qp',"/DAppVersion=$version","/DTargetDir=$target","/DSourceFiles=$include","/DArtwork=$artwork")
if ($sign) { $isccArgs += '/DUseCodeSigning'; $isccArgs += (Get-InnoSignToolArgument) }
& $iscc @isccArgs (Join-Path $PSScriptRoot 'Pyramid3D.iss')
if ($LASTEXITCODE) { throw "Inno Setup failed ($LASTEXITCODE)." }
if ($sign) { Assert-GameSignature -Path $setup }
$after = Get-CandidateManifest -Folder $folder -Version $version -Commit $commit -Signed:$sign
if (($sign -and $after -cne $signed) -or (!$sign -and $after -cne $manifest)) { throw 'Game files changed during packaging.' }
[IO.File]::WriteAllText($setupHash, (Get-FileHash -LiteralPath $setup).Hash + '  ' + $setupName + [Environment]::NewLine)
Write-Host "Installer ready $setup"
