# record-intro.ps1
# Version 2.10: records the opening film as a video for the Steam page or a trailer.
#
# The game plays the film at a steady frame rate and saves every frame as a picture
# (Pyramid3D.exe -recordintro), then ffmpeg joins the pictures and the film's music into
# an MP4 video. It takes a few minutes, because every frame is saved at full quality.
#
# Run from the Game3D folder, after building the game:
#   powershell -File Tools\record-intro.ps1                       (1920 x 1080, 60 frames a second)
#   powershell -File Tools\record-intro.ps1 -Width 3840 -Height 2160 -NoCaptions
#
# Needs ffmpeg on the PATH (winget install ffmpeg). The video is written to Builds\Trailer.

param(
    [int]$Width = 1920,
    [int]$Height = 1080,
    [int]$Fps = 60,
    [string]$Preset = "ultra",
    [switch]$NoCaptions
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$game = Join-Path $root "Builds\Windows\Pyramid3D.exe"
$out = Join-Path $root "Builds\Trailer"
$frames = Join-Path $out "frames"
$music = Join-Path $root "Assets\Resources\Music\music_intro.ogg"

if (-not (Test-Path $game)) { throw "Build the game first: $game is missing." }
if (Test-Path $frames) { Remove-Item -Recurse -Force $frames }
New-Item -ItemType Directory -Force $frames | Out-Null

# 1. Play the film and save every frame.
$arguments = @("-preset", $Preset, "-screen-fullscreen", "0", "-screen-width", $Width, "-screen-height", $Height,
               "-recordintro", $frames, "-fps", $Fps, "-logFile", (Join-Path $out "record.log"))
if ($NoCaptions) { $arguments += "-nocaptions" }
Write-Host "Recording the opening film at $Width x $Height, $Fps frames a second..."
Start-Process -Wait -FilePath $game -ArgumentList $arguments
$count = (Get-ChildItem $frames -Filter *.png).Count
Write-Host "$count frames saved."

# 2. Join the frames and the music into an MP4 (H.264, high quality, plays everywhere).
$name = if ($NoCaptions) { "pyramid-intro-clean.mp4" } else { "pyramid-intro.mp4" }
$video = Join-Path $out $name
ffmpeg -y -loglevel error -framerate $Fps -i (Join-Path $frames "frame_%05d.png") -i $music `
    -c:v libx264 -preset slow -crf 16 -pix_fmt yuv420p -c:a aac -b:a 192k -shortest -movflags +faststart $video
Write-Host "Video: $video"
