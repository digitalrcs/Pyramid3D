# Render the same artwork for the smaller Inno Setup controls, up to about
# 250% display scaling. The full-size game textures stay untouched.
function New-WizardArtwork {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Folder, [Parameter(Mandatory)][string]$Commit)
    $project = Split-Path -Parent $PSScriptRoot
    $widths = [ordered]@{
        'Menu/Obsidian.png'       = 1400
        'Textures/TwinDoors.png'  = 560
        'Textures/Lotus.png'      = 160
        'Menu/Threshold.png'      = 960
        'Textures/Procession.png' = 960
        'Textures/SolarBarge.png' = 960
        'Textures/Weighing.png'   = 960
    }
    $sources = @($widths.Keys | ForEach-Object { "Assets/Resources/$_" })
    git -C $project diff --quiet $Commit -- @sources
    if ($LASTEXITCODE) { throw 'Commit the Setup artwork before building the installer.' }
    if (Test-Path -LiteralPath $Folder) { throw 'Use a fresh folder for Setup artwork.' }
    Add-Type -AssemblyName System.Drawing
    foreach ($name in $widths.Keys) {
        $item = Get-Item -LiteralPath (Join-Path $project "Assets/Resources/$name")
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link at $name" }
        $to = Join-Path $Folder $name
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($to))
        $src = [Drawing.Image]::FromFile($item.FullName)
        $bitmap = $graphics = $edges = $null
        try {
            $w = [math]::Min([int]$widths[$name], $src.Width)
            $h = [int][math]::Round($w * $src.Height / $src.Width)
            $bitmap = [Drawing.Bitmap]::new($w, $h, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
            $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $graphics.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $edges = [Drawing.Imaging.ImageAttributes]::new()
            $edges.SetWrapMode([Drawing.Drawing2D.WrapMode]::TileFlipXY)
            $graphics.DrawImage($src, [Drawing.Rectangle]::new(0,0,$w,$h), 0,0,$src.Width,$src.Height,
                                [Drawing.GraphicsUnit]::Pixel, $edges)
            $bitmap.Save($to, [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            if ($edges) { $edges.Dispose() }
            if ($graphics) { $graphics.Dispose() }
            if ($bitmap) { $bitmap.Dispose() }
            $src.Dispose()
        }
    }
}
