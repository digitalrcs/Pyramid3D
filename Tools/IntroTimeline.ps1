# Timing checks for the opening film. Inspect decoded picture timestamps and
# changes, including silent decode failures that preserve the container length.
function Assert-IntroSamples {
    param([Parameter(Mandatory)][string[]]$Samples, [Parameter(Mandatory)][int]$Fps)
    $count = 63 * $Fps
    if ($Fps -lt 6 -or $Fps -gt 120 -or $Samples.Count -ne 3 * $count) {
        throw "Incomplete video diagnostics for $count frames."
    }
    $luma = [double[]]::new($count)
    $delta = [double[]]::new($count)
    for ($i=0; $i -lt $count; ++$i) {
        $line = $i * 3
        if ($Samples[$line] -notmatch '^frame:\s*(\d+)\s+pts:\s*\S+\s+pts_time:\s*([-+0-9.eE]+)\s*$' -or
            [int]$Matches[1] -ne $i -or [math]::Abs([double]$Matches[2] - $i / $Fps) -gt .0002) {
            throw "Unexpected frame number or display time at $i."
        }
        if ($Samples[$line+1] -notmatch '^lavfi\.signalstats\.YAVG=([0-9.eE+-]+)$') { throw "Missing luminance at $i." }
        $luma[$i] = [double]$Matches[1]
        if ($Samples[$line+2] -notmatch '^lavfi\.signalstats\.YDIF=([0-9.eE+-]+)$') { throw "Missing picture change at $i." }
        $delta[$i] = [double]$Matches[1]
    }

    $start = 0
    foreach ($seconds in 18,10,14,12,9) {
        $last = $start + $seconds * $Fps - 1
        # Limited-range H.264 has nominal black at 16. Two adjacent black
        # frames are intentional at a cut. Keep compression noise tolerances.
        if ($luma[$start] -gt 20 -or $luma[$last] -gt 20 -or
            $luma[$start+$Fps] -lt 28 -or $luma[$last-$Fps] -lt 28) {
            throw "Missing fade or picture in frames $start to $last."
        }
        $still = 0
        for ($i=$start+$Fps; $i -le $last-$Fps; ++$i) {
            if ($luma[$i] -le 20) { throw "Unexpected black frame at $i." }
            # A slow crane or dolly may have two nearly identical frames.
            # Flag sustained freezes well away from either fade.
            if ($delta[$i] -lt .025) { ++$still } else { $still = 0 }
            if ($still -ge [math]::Ceiling(.65 * $Fps)) { throw "Frozen picture ending at $i." }
        }
        $start = $last + 1
    }
}

function Assert-IntroTimeline {
    param([Parameter(Mandatory)][string]$Movie, [Parameter(Mandatory)][int]$Fps)
    $ffmpegPath = (Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop).Source
    $filter = 'scale=160:90:flags=area,format=yuv420p,signalstats,metadata=mode=print:file=-'
    $data = & $ffmpegPath -nostdin -v error -xerror -threads 6 -i $Movie -map 0:v:0 -map 0:a:0 -vf $filter -f null - |
        Where-Object { $_ -match '^(frame:|lavfi\.signalstats\.(YAVG|YDIF)=)' }
    if ($LASTEXITCODE) { throw "Movie decode failed ($LASTEXITCODE)." }
    Assert-IntroSamples -Samples $data -Fps $Fps
    Write-Host "Checked all $(63 * $Fps) frame times, five fades to and from black, and motion between cuts."
}
