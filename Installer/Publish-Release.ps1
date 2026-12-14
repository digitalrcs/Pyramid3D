# Called by build-installer.ps1 -SkipGame -Release after the signed game
# and Setup have been checked. A failed upload leaves the draft unpublished.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Commit,
    [Parameter(Mandatory)][string]$Setup,
    [Parameter(Mandatory)][string]$Trailer,
    [Parameter(Mandatory)][string]$Notes,
    [switch]$CheckOnly
)
$ErrorActionPreference='Stop'
$repo='digitalrcs/Pyramid3D'
$project=Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'signing.ps1')
. (Join-Path $project 'Tools/PlayerBuild.ps1')
. (Join-Path $project 'Tools/IntroTimeline.ps1')
if ($Version -notmatch '^\d+\.\d+\.\d+$' -or $Commit -notmatch '^[a-f0-9]{40}$') { throw 'Invalid release identity.' }
$tag='v'+$Version
$folder=Join-Path $project "Builds/Candidates/$Version"
$game=Join-Path $folder 'Windows/Pyramid3D.exe'
$assembly=Assert-PyramidPlayer -Player $game -Version $Version -Channel windows
Assert-GameSignature $game
Assert-GameSignature $Setup
$movie=Get-Item -LiteralPath $Trailer
$videoReceipt=Join-Path $movie.DirectoryName 'capture.json'
$camera=Get-Content -LiteralPath $videoReceipt -Raw | ConvertFrom-Json
if ($movie.Name -cne "pyramid-intro-$Version.mp4" -or $camera.version -cne $Version -or $camera.assembly -cne $assembly -or
    $camera.fps -ne 60 -or $camera.width -ne 1920 -or $camera.height -ne 1080 -or !$camera.captions -or
    $camera.score -cne (Get-FileHash -LiteralPath (Join-Path $project 'Assets/Resources/Music/threshold.ogg')).Hash -or
    $camera.ambience -cne (Get-FileHash -LiteralPath (Join-Path $project 'Assets/Resources/Sounds/arrival_air.ogg')).Hash) {
    throw 'Supply a verified, captioned 1080p60 export of this Windows player from Tools/record-intro.ps1.'
}
$installer=Get-Item -LiteralPath $Setup
if ($installer.FullName -ne (Join-Path $folder "Pyramid3D-Setup-$Version.exe")) { throw 'Unexpected Setup path.' }
foreach ($item in $installer,$movie) {
    if (((Get-FileHash -LiteralPath $item.FullName).Hash+'  '+$item.Name) -cne [IO.File]::ReadAllText($item.FullName+'.sha256').Trim()) {
        throw "Digest mismatch on $($item.Name)."
    }
}
Assert-IntroTimeline -Movie $movie.FullName -Fps 60
$guide=Join-Path $project 'docs/Pyramid3D-PlayerGuide.pdf'
$assets=@($installer.FullName,$movie.FullName,$guide)
$checks=Join-Path $folder 'SHA256SUMS.txt'
$hashes=[ordered]@{}
$lines=foreach ($file in $assets) {
    $name=[IO.Path]::GetFileName($file)
    $hashes[$name]=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    $hashes[$name]+'  '+$name
}
[IO.File]::WriteAllLines($checks,[string[]]$lines,[Text.Encoding]::ASCII)
$hashes['SHA256SUMS.txt']=(Get-FileHash -LiteralPath $checks).Hash.ToLowerInvariant()
$assets+=$checks
$body=Get-Item -LiteralPath $Notes
if (!$body.Length -or $body.Extension -ne '.md') { throw 'Supply the approved release notes as Markdown.' }
if ($CheckOnly) { Write-Host "Verified $($assets.Count) local release assets."; return }

function Assert-GitHubAssets([bool]$Draft) {
    $data=gh release view $tag --repo $repo --json tagName,isDraft,isPrerelease,targetCommitish,assets,url
    if ($LASTEXITCODE) { throw "Cannot read $tag from GitHub." }
    $release=$data | ConvertFrom-Json
    if ($release.tagName -cne $tag -or $release.targetCommitish -cne $Commit -or $release.isDraft -ne $Draft -or
        $release.isPrerelease -or $release.assets.Count -ne $hashes.Count) { throw 'Unexpected GitHub release metadata.' }
    foreach ($name in $hashes.Keys) {
        $found=@($release.assets | Where-Object { $_.name -ceq $name })
        if ($found.Count -ne 1 -or $found[0].state -ne 'uploaded' -or $found[0].digest -cne ('sha256:'+$hashes[$name])) {
            throw "Unverified upload of $name."
        }
    }
    Write-Host "All release digests match $($release.url)"
}

$head=gh api "repos/$repo/commits/main" --jq .sha
if ($LASTEXITCODE -or $head -cne $Commit) { throw "GitHub main must already point at $Commit." }
gh release create $tag --draft --target $Commit --repo $repo --title "Pyramid 3D $Version" --notes-file $body.FullName @assets
if ($LASTEXITCODE) { throw 'Draft upload failed. Check existing releases before retrying.' }
Assert-GitHubAssets $true
gh release edit $tag --repo $repo --draft=false --latest
if ($LASTEXITCODE) { throw "Could not publish draft $tag." }
Assert-GitHubAssets $false
$latest=gh api "repos/$repo/releases/latest" --jq .tag_name
if ($LASTEXITCODE -or $latest -cne $tag) { throw 'Check the latest release on GitHub.' }
