# Include this check in packaging and capture scripts. Unity's EXE version is
# the engine version. The game's bundleVersion is in the serialized player data.
function Assert-PyramidPlayer {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Player, [Parameter(Mandatory)][string]$Version,
        [ValidateSet('windows', 'qa', 'steam', 'any')][string]$Channel = 'any')
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version in VERSION.' }
    $exe = (Get-Item -LiteralPath $Player -ErrorAction Stop).FullName
    if ([IO.Path]::GetFileName($exe) -cne 'Pyramid3D.exe') { throw 'Choose a Pyramid3D Windows build.' }
    $data = Join-Path (Split-Path -Parent $exe) 'Pyramid3D_Data'
    $company, $title = [IO.File]::ReadAllLines((Join-Path $data 'app.info'))
    if ($company -cne 'DigitalRCS' -or $title -cne 'Pyramid 3D') { throw "Not a DigitalRCS Pyramid 3D player at $exe" }
    $encoding = [Text.Encoding]::GetEncoding(28591)
    $serialized = $encoding.GetString([IO.File]::ReadAllBytes((Join-Path $data 'globalgamemanagers')))
    $length = $encoding.GetString([BitConverter]::GetBytes([int]$Version.Length))
    if (!$serialized.Contains($length + $Version)) { throw "Player data does not match version $Version at $exe" }
    $assembly = Join-Path $data 'Managed/Assembly-CSharp.dll'
    if (!(Test-Path -LiteralPath $assembly -PathType Leaf)) { throw 'Missing the managed game assembly.' }
    if ($Channel -ne 'any') {
        $code = $encoding.GetString([IO.File]::ReadAllBytes($assembly))
        $ids = [regex]::Matches($code, 'Pyramid3D\.BuildChannel=([a-z]+)')
        if ($ids.Count -ne 1 -or $ids[0].Groups[1].Value -cne $Channel) {
            throw "Player assembly does not match the required '$Channel' build channel."
        }
    }
    return (Get-FileHash -Algorithm SHA256 -LiteralPath $assembly).Hash
}
