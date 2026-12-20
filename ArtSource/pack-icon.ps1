# Encode one transparent master into the Unity player, Windows shell and installer sizes.
# Use .\ArtSource\pack-icon.ps1 to update all derivatives after changing the master PNG.
[CmdletBinding()]
param([string]$Source = (Join-Path $PSScriptRoot 'Branding/icon-1024.png'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$branding = Join-Path $PSScriptRoot 'Branding'
$unity = Join-Path $PSScriptRoot '../Assets/Branding/icon-256.png'
$sizes = @(16,20,24,32,40,48,64,96,128,256)

function ConvertTo-PyramidPng([Drawing.Image]$Artwork,[int]$Size,[int]$Margin=0) {
    $bmp = [Drawing.Bitmap]::new($Size,$Size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $io = [IO.MemoryStream]::new()
    try {
        $g.InterpolationMode = 'HighQualityBicubic'
        $g.PixelOffsetMode = 'Half'
        $g.CompositingMode = 'SourceCopy'
        $g.DrawImage($Artwork,$Margin,$Margin,$Size-2*$Margin,$Size-2*$Margin)
        $bmp.Save($io,[Drawing.Imaging.ImageFormat]::Png)
        return ,$io.ToArray()
    } finally { $io.Dispose(); $g.Dispose(); $bmp.Dispose() }
}

$master = Join-Path $branding 'icon-1024.png'
$sourceImage = [Drawing.Bitmap]::FromFile((Resolve-Path -LiteralPath $Source).ProviderPath)
try {
    if ($sourceImage.Width -ne $sourceImage.Height -or $sourceImage.Width -lt 1024 -or $sourceImage.GetPixel(0,0).A) {
        throw 'Use a square, transparent master of at least 1024 pixels.'
    }
    if ($sourceImage.Width -ne 1024) {
        $pixels = ConvertTo-PyramidPng $sourceImage 1024 18
    } else { $pixels = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Source).ProviderPath) }
} finally { $sourceImage.Dispose() }
if ((Resolve-Path -LiteralPath $Source).ProviderPath -ine $master) { [IO.File]::WriteAllBytes($master,$pixels) }
$stream = [IO.MemoryStream]::new($pixels)
$image = [Drawing.Bitmap]::FromStream($stream)
try {
    $png = @{}
    foreach ($size in $sizes) { $png[$size] = ConvertTo-PyramidPng $image $size }
    [IO.File]::WriteAllBytes((Join-Path $branding 'icon-256.png'),$png[256])
    [IO.File]::WriteAllBytes($unity,$png[256])
    # ICO header, packed directory, then independent 32-bit RGBA PNG payloads.
    $buf = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($buf)
    try {
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]$sizes.Count)
        $offset = 6 + 16*$sizes.Count
        foreach ($size in $sizes) {
            $writer.Write([byte]($size%256))
            $writer.Write([byte]($size%256))
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([uint32]$png[$size].Length)
            $writer.Write([uint32]$offset)
            $offset += $png[$size].Length
        }
        foreach ($size in $sizes) { $writer.Write([byte[]]$png[$size]) }
        [IO.File]::WriteAllBytes((Join-Path $branding 'Pyramid3D.ico'),$buf.ToArray())
    } finally { $writer.Dispose(); $buf.Dispose() }
    $badge = [Drawing.Bitmap]::new(110,116,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [Drawing.Graphics]::FromImage($badge)
    try {
        $g.Clear([Drawing.Color]::White)
        $g.InterpolationMode = 'HighQualityBicubic'
        $g.PixelOffsetMode = 'Half'
        $g.DrawImage($image,5,8,100,100)
        $badge.Save((Join-Path $branding 'wizard-small.bmp'),[Drawing.Imaging.ImageFormat]::Bmp)
    } finally { $g.Dispose(); $badge.Dispose() }
} finally { $image.Dispose(); $stream.Dispose() }
"Packaged Windows icons ($($sizes -join ', ')), the Unity player icon and the installer badge."
