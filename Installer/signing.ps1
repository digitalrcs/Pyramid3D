# signing.ps1
# Code signing for Pyramid 3D with Azure Artifact Signing (formerly Trusted
# Signing). Dot-source it, then call the functions:
#
#   . .\Installer\signing.ps1
#   Test-CodeSigning                        # is everything installed and set up?
#   Invoke-GameSigning   .\Builds\Windows   # sign the game EXE and our DLLs
#   Invoke-GameSigning   .\Builds\Steam     # same for the Steam build
#   Invoke-CodeSign      .\some.exe         # sign any file(s)
#   Get-InnoSignToolArgument                # the ISCC /S switch Inno Setup uses
#
# Needs (see docs\CODE-SIGNING.md):
#   - Installer\signing.json  (copy signing.example.json; account, profile, endpoint)
#   - Windows SDK signtool 10.0.22621.755 or newer
#   - Artifact Signing client tools (the Azure.CodeSigning.Dlib.dll)
#   - an Azure sign-in, e.g. "az login", for an account holding the
#     "Artifact Signing Certificate Profile Signer" role
#
# The signing certificates live only three days, so every signature is
# timestamped; a timestamped signature stays valid after the certificate expires.

$script:SigningConfig    = Join-Path $PSScriptRoot "signing.json"
$script:TimestampUrl     = "http://timestamp.acs.microsoft.com"
$script:MinSignToolVer   = [version]"10.0.22621.755"

# Returns $true when Installer\signing.json exists, i.e. signing is set up on this PC.
function Test-SigningConfigured {
    Test-Path $script:SigningConfig
}

# Newest x64 signtool.exe from the Windows SDK that is new enough for the dlib.
function Find-SignTool {
    if ($env:PYRAMID_SIGNTOOL) { return $env:PYRAMID_SIGNTOOL }
    $kits = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    $tool = Get-ChildItem $kits -Directory -Filter "10.*" -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName "x64\signtool.exe" } |
        Where-Object { (Test-Path $_) -and ([version](Get-Item $_).VersionInfo.ProductVersion -ge $script:MinSignToolVer) } |
        Select-Object -First 1
    if (-not $tool) { throw "No signtool.exe $script:MinSignToolVer or newer found. Install the Windows 11 SDK (winget install -e --id Microsoft.WindowsSDK.10.0.26100)." }
    $tool
}

# The x64 Azure.CodeSigning.Dlib.dll from the Artifact Signing client tools.
# Set PYRAMID_SIGNING_DLIB to point at it if it is somewhere unusual.
function Find-SigningDlib {
    if ($env:PYRAMID_SIGNING_DLIB) { return $env:PYRAMID_SIGNING_DLIB }
    $roots = @(
        (Join-Path $env:LOCALAPPDATA "Microsoft"),
        (Join-Path $env:ProgramFiles "Microsoft"),
        $env:ProgramFiles,
        ${env:ProgramFiles(x86)}
    ) | Where-Object { $_ -and (Test-Path $_) }
    foreach ($root in $roots) {
        $dirs = Get-ChildItem $root -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match "Sign" }
        foreach ($dir in $dirs) {
            $dll = Get-ChildItem $dir.FullName -Recurse -Depth 4 -Filter "Azure.CodeSigning.Dlib.dll" -ErrorAction SilentlyContinue |
                Sort-Object { if ($_.DirectoryName -match "x64$") { 0 } elseif ($_.DirectoryName -match "x86$") { 2 } else { 1 } } |
                Select-Object -First 1
            if ($dll) { return $dll.FullName }
        }
    }
    throw "Azure.CodeSigning.Dlib.dll not found. Install it (winget install -e --id Microsoft.Azure.ArtifactSigningClientTools) or set PYRAMID_SIGNING_DLIB to its x64 path."
}

# Checks the whole setup and prints what it found. Throws on the first problem.
function Test-CodeSigning {
    if (-not (Test-SigningConfigured)) { throw "Missing $script:SigningConfig. Copy Installer\signing.example.json to signing.json and fill it in." }
    $cfg = Get-Content $script:SigningConfig -Raw | ConvertFrom-Json
    foreach ($key in "Endpoint", "CodeSigningAccountName", "CertificateProfileName") {
        if (-not $cfg.$key -or $cfg.$key -match "<") { throw "signing.json: set $key." }
    }
    Write-Host "Account : $($cfg.CodeSigningAccountName) / $($cfg.CertificateProfileName) at $($cfg.Endpoint)"
    Write-Host "SignTool: $(Find-SignTool)"
    Write-Host "Dlib    : $(Find-SigningDlib)"
}

# Signs one or more files in a single signtool call, then checks each signature.
function Invoke-CodeSign {
    param([Parameter(Mandatory, ValueFromRemainingArguments)][string[]]$Path)
    $files = $Path | ForEach-Object { (Resolve-Path $_).Path }
    $signtool = Find-SignTool
    $dlib = Find-SigningDlib
    & $signtool sign /v /fd SHA256 /tr $script:TimestampUrl /td SHA256 /dlib $dlib /dmdf $script:SigningConfig $files
    if ($LASTEXITCODE -ne 0) { throw "signtool failed ($LASTEXITCODE). Run 'az login' and check the Certificate Profile Signer role." }
    foreach ($f in $files) {
        $sig = Get-AuthenticodeSignature $f
        if ($sig.Status -ne "Valid" -or -not $sig.TimeStamperCertificate) { throw "Signature check failed for ${f}: $($sig.Status) $($sig.StatusMessage)" }
        Write-Host "Signed  : $f  ($($sig.SignerCertificate.Subject))"
    }
}

# Signs the files in a Unity Windows build that are ours and unsigned: the
# game EXE and native DLLs outside Pyramid3D_Data\Managed (for example
# lib_burst_generated.dll, or GameAssembly.dll in an IL2CPP build).
# Unity's and NVIDIA's own binaries are already signed and are left alone.
# -IncludeManaged also signs the unsigned managed DLLs (about 60 more
# signatures per build, out of the 5,000 a month in the Basic plan).
function Invoke-GameSigning {
    param([Parameter(Mandatory)][string]$BuildFolder, [switch]$IncludeManaged)
    $files = Get-ChildItem $BuildFolder -Recurse -File -Include *.exe, *.dll |
        Where-Object { $_.FullName -notmatch "DoNotShip|DontShip" } |
        Where-Object { $IncludeManaged -or $_.FullName -notmatch "\\Managed\\" } |
        Where-Object { (Get-AuthenticodeSignature $_.FullName).Status -ne "Valid" } |
        ForEach-Object { $_.FullName }
    if (-not $files) { Write-Host "Nothing to sign in $BuildFolder."; return }
    Invoke-CodeSign $files
}

# The ISCC switch that defines the "pyramid" sign tool used by Pyramid3D.iss
# (SignTool=pyramid). Inno Setup runs it for Setup.exe and the uninstaller;
# $q is a quote and $f the quoted file name, both expanded by Inno Setup.
function Get-InnoSignToolArgument {
    $cmd = '$q' + (Find-SignTool) + '$q sign /fd SHA256 /tr ' + $script:TimestampUrl +
        ' /td SHA256 /dlib $q' + (Find-SigningDlib) + '$q /dmdf $q' + $script:SigningConfig + '$q $f'
    "/Spyramid=$cmd"
}
