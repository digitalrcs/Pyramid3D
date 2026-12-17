# Common checks for a Windows candidate, before signing, packaging and release.
# Package only the approved game files and explicitly selected documentation.
function Get-WindowsPayload {
    param([Parameter(Mandatory)][string]$Folder, [switch]$UnityOutput)
    $approved = @(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'windows-files.txt') |
        Where-Object { $_ -and !($_.StartsWith('#')) })
    if (!$approved.Count -or ($approved | Sort-Object -Unique).Count -ne $approved.Count) {
        throw 'Empty or duplicate entries in the Windows file list.'
    }
    $dir = Get-Item -LiteralPath $Folder
    if ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link at $Folder" }
    $prefix = $dir.FullName + '\'
    $found = foreach ($entry in Get-ChildItem -LiteralPath $Folder -Recurse -Force) {
        $name = $entry.FullName.Substring($prefix.Length).Replace('\','/')
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link at $name" }
        if ($entry.PSIsContainer) { continue }
        if ($UnityOutput -and $name -match '^Pyramid3D_(BackUpThisFolder_ButDontShipItWithYourGame|BurstDebugInformation_DoNotShip)/') { continue }
        $name
    }
    $diff = Compare-Object $approved @($found) -CaseSensitive
    if ($diff) { throw ('Review changed Windows files before packaging: ' + ($diff.InputObject -join ', ')) }
    foreach ($name in $approved) {
        if ($name -notmatch '^[a-zA-Z0-9_ +./-]+$' -or $name -match '(^/|\.\.|\.(log|pdb|pfx|key|pem|zip)$)') {
            throw "Unsafe file name in Windows list: $name"
        }
        $name
    }
}

function Get-CandidateManifest {
    param([string]$Folder, [string]$Version, [string]$Commit, [switch]$Signed)
    $files = Get-WindowsPayload -Folder $Folder
    $entry = Join-Path $Folder 'Pyramid3D.exe'
    $assembly = Assert-PyramidPlayer -Player $entry -Version $Version -Channel windows
    $ourFiles = @('Pyramid3D.exe','Pyramid3D_Data/Plugins/x86_64/lib_burst_generated.dll')
    $hashes = [ordered]@{}
    foreach ($name in $files) {
        $path = Join-Path $Folder $name
        if ($ourFiles -contains $name) {
            if ($Signed) { Assert-GameSignature -Path $path }
            elseif ((Get-AuthenticodeSignature -LiteralPath $path).Status -ne 'NotSigned') {
                throw "Expected an unsigned candidate at $path."
            }
        } elseif ($name -match '\.(exe|dll)$' -and $name -notmatch '/Managed/' -and
                  (Get-AuthenticodeSignature -LiteralPath $path).Status -ne 'Valid') {
            throw "Invalid third-party binary signature on $name."
        }
        $hashes[$name] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    }
    [ordered]@{ version=$Version; commit=$Commit; assembly=$assembly; signed=[bool]$Signed; files=$hashes } |
        ConvertTo-Json -Depth 4
}

function Get-InstallerSources {
    param([string]$Folder)
    $root = Split-Path -Parent $PSScriptRoot
    $sources = [ordered]@{}
    foreach ($file in Get-WindowsPayload -Folder $Folder) {
        $sources[$file] = Join-Path $Folder $file
    }
    $sources['Pyramid3D-PlayerGuide.pdf'] = Join-Path $root 'docs/Pyramid3D-PlayerGuide.pdf'
    $sources['Licenses/LICENSE.md'] = Join-Path $root 'LICENSE.md'
    foreach ($font in 'OFL.txt','OFL-CinzelDecorative.txt') {
        $sources["Licenses/$font"] = Join-Path $root "ArtSource/Fonts/$font"
    }
    foreach ($kind in 'cats','explorer','fonts','glyphs','music','sounds','sounds-v2','textures','voices','weapon-textures') {
        $sources["Licenses/LICENSES-$kind.md"] = Join-Path $root "ArtSource/LICENSES-$kind.md"
    }
    return $sources
}

function Write-InstallerFiles {
    param([string]$Folder, [string]$IncludePath)
    $sources = Get-InstallerSources -Folder $Folder
    $lines = foreach ($item in $sources.GetEnumerator()) {
        $file = Get-Item -LiteralPath $item.Value
        if (!$file.Length -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $file.FullName.IndexOfAny([char[]]'{}";') -ge 0) { throw "Invalid source file $file" }
        $folderName = [IO.Path]::GetDirectoryName($item.Key.Replace('/','\'))
        $dest = if ($folderName) { '{app}\' + $folderName } else { '{app}' }
        'Source: "' + $file.FullName + '"; DestDir: "' + $dest + '"; Flags: ignoreversion'
    }
    [IO.File]::WriteAllLines($IncludePath, [string[]]$lines, [Text.UTF8Encoding]::new($true))
    Write-Host "Approved $($lines.Count) files for Setup."
}
