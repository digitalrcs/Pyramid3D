# Run from Game3D. Capture frames in a new folder. Existing movies and
# recordings are preserved, including on failed or interrupted exports.
#   ./Tools/record-intro.ps1 -Player <Pyramid3D.exe> -Preview
#   ./Tools/record-intro.ps1 -Player <Pyramid3D.exe> -Output Builds/Trailer/2.17.13
#   ./Tools/record-intro.ps1 -Player <Pyramid3D.exe> -Output <capture> -EncodeOnly
[CmdletBinding()]
param(
    [string]$Player, [string]$Output,
    [ValidateRange(640,7680)][int]$Width=1920,
    [ValidateRange(360,4320)][int]$Height=1080,
    [ValidateRange(6,120)][int]$Fps=60,
    [ValidateSet('low','medium','high','ultra')][string]$Preset='ultra',
    [ValidateSet('d3d11','d3d12')][string]$Renderer='d3d12',
    [switch]$NoCaptions, [switch]$Preview, [switch]$EncodeOnly
)

$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$version=([IO.File]::ReadAllText((Join-Path $root 'VERSION'))).Trim()
. (Join-Path $PSScriptRoot 'PlayerBuild.ps1')
. (Join-Path $PSScriptRoot 'IntroTimeline.ps1')
if (!$Player) {
    $Player=Join-Path $root "Builds/Candidates/$version/Windows/Pyramid3D.exe"
    if (!(Test-Path -LiteralPath $Player)) { $Player=Join-Path $root 'Builds/Windows/Pyramid3D.exe' }
}
$Player=(Get-Item -LiteralPath $Player).FullName
$assembly=Assert-PyramidPlayer -Player $Player -Version $version
if ($Preview) { $Width=854; $Height=480; $Fps=8; $Preset='high'; $Renderer='d3d11' }
if ($Width%2 -or $Height%2) { throw 'An H.264 export requires even dimensions.' }
$ffmpeg=(Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop).Source
$ffprobe=(Get-Command ffprobe.exe -CommandType Application -ErrorAction Stop).Source
$music=Join-Path $root 'Assets/Resources/Music/threshold.ogg'
$air=Join-Path $root 'Assets/Resources/Sounds/arrival_air.ogg'
$expected=63*$Fps
$name='pyramid-intro-'+$version
if ($Preview) { $name+='-preview' }
if ($NoCaptions) { $name+='-clean' }
if (!$Output) {
    if ($EncodeOnly) { throw 'Give the existing capture directory with -Output.' }
    $Output=Join-Path $root ('Builds/Trailer/'+$name+'-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
}
if (!$EncodeOnly) {
    $Output=[IO.Directory]::CreateDirectory($Output).FullName
    if (Get-ChildItem -LiteralPath $Output -Force | Select-Object -First 1) { throw "Capture needs a new, empty folder. Found files in $Output" }
}
$Output=(Get-Item -LiteralPath $Output).FullName
$frames=Join-Path $Output 'frames'
$video=Join-Path $Output ($name+'.mp4')
$log=Join-Path $Output 'record.log'
$identity=Join-Path $Output 'capture.json'
if (Test-Path -LiteralPath $video) { throw "Already recorded $video" }
$description=[ordered]@{
    version=$version; assembly=$assembly; width=$Width; height=$Height; fps=$Fps
    renderer=$Renderer; preset=$Preset; captions=(!$NoCaptions)
    score=(Get-FileHash -LiteralPath $music).Hash; ambience=(Get-FileHash -LiteralPath $air).Hash
} | ConvertTo-Json -Compress
if ($EncodeOnly) {
    if ([IO.File]::ReadAllText($identity) -cne $description) { throw 'The selected player, audio or options differ from this capture.' }
} else {
    [IO.File]::WriteAllText($identity, $description)
    if (!('IsolatedPlayer' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'IsolatedPlayer.cs') }
    $slot='film-'+[Guid]::NewGuid().ToString('N')
    $arguments="-force-$Renderer -preset $Preset -screen-fullscreen 0 -screen-width $Width -screen-height $Height -recordintro ""$frames"" -fps $Fps -testslot $slot -allowmultiple -seed 8963 -noaudio -nomic -noupdate -logFile ""$log"""
    if ($NoCaptions) { $arguments+=' -nocaptions' }
    Write-Host "Recording $expected frames at $Width x $Height in $Output"
    $code=[IsolatedPlayer]::BeginRun($Player, $arguments, 14400000).GetAwaiter().GetResult()
    if ($code -ne 0) { throw "Recorder exited with $code. See $log" }
}
$report=[IO.File]::ReadAllText($log)
if ($report -notmatch "(?m)^\[Intro\] finished; frames saved $expected\s*$" -or $report -match '(?i)Exception:|Capture failed|Crash!!!') {
    throw "Missing or incomplete film capture. See $log"
}
$shots=@(Get-ChildItem -LiteralPath $frames -File -Filter '*.png' | Sort-Object Name)
if ($shots.Count -ne $expected) { throw "Expected $expected frames, found $($shots.Count)" }
for ($i=0; $i -lt $expected; ++$i) {
    if ($shots[$i].Name -cne ('frame_{0:D5}.png' -f $i) -or $shots[$i].Length -lt 32) { throw "Missing or damaged frame $i" }
}

# The fixed picture length owns the cut. Each stem is independently padded
# and trimmed. Never let a shorter clip remove the closing title.
$mix='[1:a]volume=0.86,apad,atrim=duration=63[score];[2:a]volume=0.88,apad,atrim=duration=63[air];[score][air]amix=inputs=2:normalize=0,alimiter=limit=0.88:level=false:latency=true,apad,atrim=duration=63[sound]'
$temp=Join-Path $Output ('pending-'+[guid]::NewGuid().ToString('N')+'.mp4')
$profile=if ($Preview) { 'veryfast' } else { 'slow' }
Write-Host "Encoding $expected frames and two audio stems"
& $ffmpeg -nostdin -n -v error -xerror -framerate $Fps -start_number 0 -i (Join-Path $frames 'frame_%05d.png') `
    -i $music -i $air -filter_complex $mix -map 0:v:0 -map '[sound]' `
    -c:v libx264 -threads 12 -preset $profile -crf 16 -pix_fmt yuv420p -c:a aac -ar 48000 -ac 2 -b:a 224k -movflags +faststart $temp
if ($LASTEXITCODE -ne 0) { throw "Encoder failed ($LASTEXITCODE)." }
$detail=& $ffprobe -v error -count_frames -show_streams -of json $temp
if ($LASTEXITCODE -ne 0) { throw 'Cannot decode movie.' }
$streams=($detail | ConvertFrom-Json).streams
$picture=@($streams | Where-Object codec_type -eq 'video')
$sound=@($streams | Where-Object codec_type -eq 'audio')
if ($picture.Count -ne 1 -or $sound.Count -ne 1 -or $streams.Count -ne 2) { throw 'Unexpected stream count.' }
$pic=$picture[0]
$aud=$sound[0]
if ($pic.codec_name -ne 'h264' -or $pic.width -ne $Width -or $pic.height -ne $Height -or $pic.r_frame_rate -ne "$Fps/1" -or
    [int]$pic.nb_read_frames -ne $expected -or [math]::Abs([double]$pic.duration-63) -gt .001 -or
    $aud.codec_name -ne 'aac' -or $aud.channels -ne 2 -or [math]::Abs([double]$aud.duration-63) -gt .025) {
    throw "Movie format or duration mismatch. Inspect $temp"
}
Assert-IntroTimeline -Movie $temp -Fps $Fps
[IO.File]::Move($temp, $video)
$detail | Set-Content -LiteralPath (Join-Path $Output 'movie.json') -Encoding UTF8
$hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $video).Hash
[IO.File]::WriteAllText(($video+'.sha256'), $hash+'  '+[IO.Path]::GetFileName($video)+[Environment]::NewLine)
Write-Host "Verified $video, $expected frames, $($aud.duration) seconds of stereo audio, SHA-256 $hash"
