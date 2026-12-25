# PowerShell 7. Show the Windows player during tests. Only Unity batch runs have no window.
# No real saves, microphone, release downloads, port opening or LAN searches.
# -Suite Regression needs a player compiled with Unity's -qaChecks switch.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Player,
    [ValidateSet('Regression','Temple','Progression','Polish','Ammo','Watch','Festival','Encounters','Chambers','Halls','Arena','Ibis','IbisFeed','Companions','Cats','RoomCats','Surprises','Tools','Ascent','Mist','Haunt','FieldGear','Tribute','Campaign','Coop','Storage','Input','Audio','Updates','Intro','Bench','All')][string]$Suite='Campaign',
    [string]$Output, [string]$SignedFixture,
    [ValidateRange(1,999999)][int]$Seed=8963
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$Player=(Resolve-Path -LiteralPath $Player).Path
if ([IO.Path]::GetFileName($Player) -ne 'Pyramid3D.exe') { throw 'Choose a Pyramid3D Windows player.' }
$id=[Guid]::NewGuid().ToString('N')
if (!$Output) { $Output=Join-Path $root ('Builds/Checks/'+$id) }
$Output=[IO.Directory]::CreateDirectory($Output).FullName
if (Get-ChildItem -LiteralPath $Output -Force | Select-Object -First 1) {throw "Use a new empty output directory for this run."}
if (!('IsolatedPlayer' -as [type])) {
    Add-Type -Path (Join-Path $PSScriptRoot 'IsolatedPlayer.cs')
}

$results=[Collections.Generic.List[object]]::new()
function Start-PlayerCheck([string]$Name,[string]$Options,[string]$Slot=([Guid]::NewGuid().ToString('N')),[int]$Width=1280,[int]$Height=720) {
    $log = Join-Path $Output ($Name+'.log')
    $options = "-screen-fullscreen 0 -screen-width $Width -screen-height $Height -noaudio -nomic -noupdate -allowmultiple -testslot qa-$Slot -seed $Seed -logFile ""$log"" $Options"
    if ($Name -in 'audio','intro','ascent','tribute','polish') { $options=$options.Replace(' -noaudio ', ' ') }
    Write-Host "Starting $Name"
    [PSCustomObject]@{ Name=$Name; Log=$log; Slot=$Slot; Task=[IsolatedPlayer]::BeginRun($Player,$options,420000) }
}

function Complete-PlayerCheck($Check,[string]$Pass) {
    $name=$Check.Name
    $code=$Check.Task.GetAwaiter().GetResult()
    $log=Get-Content -LiteralPath $Check.Log -Raw
    $failures=@($log -split "\r?\n" | Where-Object {
        $_ -match '(?i)(exception:|error:|\bwarning:|PLAYTEST FAIL|\[QA\] FAIL|could not allocate|crash!!!|missingreference|has a null UnityEngine.Material|failed to load|failed to capture|is not allowed to be called)' -and
        $_ -notmatch '^d3d12: failed to query info queue interface' -and
        !($name -eq 'profiles' -and $_ -eq 'Could not read the save: JSON parse error: Invalid value.') -and
        !($name -eq 'saves' -and $_ -match '^Could not (read|load) the save: JSON parse error:')
    })
    if ($code -ne 0 -or $log -notmatch $Pass -or $failures.Count -gt 0) {
        $failures | Select-Object -Last 6 | ForEach-Object {Write-Warning $_}
        throw "$name failed with exit code $code. See $($Check.Log)"
    }
    if ($name -like 'campaign*') {
        foreach ($level in 1..6) {
            if ($log -notmatch "PLAYTEST level $level\D+16 rooms, \d+ puzzles solved") {throw "$name did not clear level $level"}
        }
    }
    $results.Add([PSCustomObject]@{name=$name; exitCode=$code; evidence=[regex]::Match($log,$Pass+'.*').Value; log=$Check.Log})
    Write-Host "Passed $name"
}

function Invoke-StorageChecks {
    foreach ($name in @('profiles','future','saves','reset','legacy215','upgrade')) {
        $token=[Guid]::NewGuid().ToString('N')
        if ($name -in @('profiles','future','legacy215')) {
            $testRoot=Join-Path $env:USERPROFILE 'AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest'
            $slot=Join-Path $testRoot ("slot-qa-"+$token)
            if (Test-Path -LiteralPath $slot) { throw 'Fixture directory already exists.' }
            $null=New-Item -ItemType Directory -Path $slot -Force
            $active=Join-Path $slot 'profiles.json'
            if ($name -eq 'legacy215') {
                # Serialized fields from SaveGame.cs in 0556315. No live profile data.
                [IO.File]::WriteAllText($active,'{"names":["Trial"],"current":"Trial"}')
                $old=[IO.Directory]::CreateDirectory((Join-Path $slot 'profiles/Trial'))
                [IO.File]::WriteAllText((Join-Path $old.FullName 'save.json'),'{"level":4,"lampOn":true,"inventory":["lamp"],"journal":["The river rises"],"weapons":["fists","pistol","khopesh"],"gods":["ISIS","THOTH","OSIRIS","RA","ANUBIS"],"weapon":"khopesh","arrows":7,"flasks":1,"potions":2,"score":1280,"mummiesDefeated":8,"hasShield":true,"layoutSeed":34710,"coins":14,"idols":1,"peekLevel":4,"armorFound":0,"armorCharges":0,"peekUsed":false,"difficulty":1,"peaceful":false,"treasures":[],"purse":50,"dynamite":2,"hasPurse":true}')
                [IO.File]::WriteAllText((Join-Path $old.FullName 'settings.json'),'{"preset":0,"filmEffects":false,"master":0.51}')
            } elseif($name -eq 'future') {
                [IO.File]::WriteAllText($active,'{"schema":99,"current":"Future","names":["Future"]}')
                [IO.File]::WriteAllText(($active+'.bak'),'{"current":"Other","names":["Other"]}')
            } else {
                [IO.File]::WriteAllText($active,'{"current":"Alex","names":["Alex","ALEX","Sky?Blue","Sky_Blue"]}')
                foreach($aliasName in @('Alex','Sky_Blue')){
                    $old=[IO.Directory]::CreateDirectory((Join-Path $slot ('profiles/'+$aliasName)))
                    [IO.File]::WriteAllText((Join-Path $old.FullName 'save.json'),$(if ($aliasName -eq 'Alex') {'first'} else {'second'}))
                }
            }
            $before=(Get-FileHash -LiteralPath $active).Hash
        }
        $preset=if ($name -eq 'legacy215') {''} else {'-preset low'}
        $check=Start-PlayerCheck $name "-localcoop $preset -force-d3d11 -savetest -regression $name" $token 1024 640
        Complete-PlayerCheck $check "\[QA\] PASS $name"
        if ($name -eq 'future' -and (Get-FileHash -LiteralPath $active).Hash -ne $before) {throw "Unsupported index changed."}
        if ($name -eq 'upgrade' -and @(Select-String -LiteralPath $check.Log -Pattern '^\[QA\] migration level [1-6]$').Count -ne 6) {throw 'Missing migration evidence.'}
    }
}

function Invoke-PartnerChecks {
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    try { $listener.Start(); $port=$listener.LocalEndpoint.Port } finally { $listener.Stop() }
    $params="-localcoop -qaPort $port -force-d3d11 -preset low -savetest -regression"
    $server=Start-PlayerCheck 'coop-host' "$params host" ($id+'-host') 1024 640
    $until=[DateTime]::UtcNow.AddSeconds(150)
    while (!$server.Task.IsCompleted -and [DateTime]::UtcNow -lt $until) {
        if ((Test-Path -LiteralPath $server.Log) -and (Select-String -LiteralPath $server.Log -SimpleMatch '[QA] Ready' -Quiet)) {break}
        Start-Sleep -Milliseconds 300
    }
    if ($server.Task.IsCompleted -or [DateTime]::UtcNow -ge $until) {throw "Host was not ready. See $($server.Log)"}
    $guest=Start-PlayerCheck 'coop-guest' "$params guest" ($id+'-guest') 1024 640
    try { Complete-PlayerCheck $guest '\[QA\] PASS guest' } finally { Complete-PlayerCheck $server '\[QA\] PASS host' }
    $fixture=Join-Path $env:USERPROFILE 'AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest'
    Copy-Item -LiteralPath (Join-Path $fixture "slot-qa-$id-host/trade.png") -Destination $Output
    Copy-Item -LiteralPath (Join-Path $fixture "slot-qa-$id-host/ammo-picker.png") -Destination $Output
    foreach ($file in 'ammo-trade.png','quantity.png','partner-khopesh.png','partner-fists.png') {
        Copy-Item -LiteralPath (Join-Path $fixture "slot-qa-$id-guest/$file") -Destination $Output
    }
}

if ($Suite -in @('Updates','Regression','All')) {
    $opt='-force-d3d11 -preset low -localcoop -savetest -regression updates'
    if ($SignedFixture) {
        $opt+=' -signedfixture "'+(Get-Item -LiteralPath $SignedFixture).FullName+'"'
    }
    $check=Start-PlayerCheck 'updates' $opt
    Complete-PlayerCheck $check '\[QA\] PASS updates'
    $fixture=Join-Path $env:USERPROFILE ('AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest/slot-qa-'+$check.Slot)
    foreach ($file in 'offer.png','install-choice.png') {
        Copy-Item -LiteralPath (Join-Path $fixture $file) -Destination $Output
    }
}
if ($Suite -in @('Audio','All')) {
    $check=Start-PlayerCheck 'audio' '-force-d3d12 -preset high -localcoop -savetest -regression audio' ([guid]::NewGuid().ToString('N')) 1600 900
    Complete-PlayerCheck $check '\[QA\] PASS audio'
    $testRoot=Join-Path $env:USERPROFILE 'AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest'
    $fixture=Join-Path $testRoot ("slot-qa-"+$check.Slot)
    foreach ($file in 'mix.wav','audio-page.png') {
        Copy-Item -LiteralPath (Join-Path $fixture $file) -Destination $Output
    }
}
if ($Suite -in @('Polish','Regression','All')) {
    $check=Start-PlayerCheck 'polish' '-force-d3d11 -preset high -localcoop -savetest -regression polish -capturechecks' ([guid]::NewGuid().ToString('N')) 1600 900
    Complete-PlayerCheck $check '\[QA\] PASS polish'
    $fixture=Join-Path $env:USERPROFILE ('AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest/slot-qa-'+$check.Slot)
    Copy-Item -LiteralPath (Join-Path $fixture 'mix.wav') -Destination (Join-Path $Output 'impacts.wav')
    foreach ($frame in (Get-ChildItem -LiteralPath $fixture -Filter 'review-*.png' -File)) {
        Copy-Item -LiteralPath $frame.FullName -Destination $Output
    }
}
if ($Suite -in @('Mist','Regression','All')) {
    $check=Start-PlayerCheck 'mist' '-force-d3d11 -preset high -localcoop -savetest -regression mist -capturechecks' ([guid]::NewGuid().ToString('N')) 1600 900
    Complete-PlayerCheck $check '\[QA\] PASS mist'
    $fixture=Join-Path $env:USERPROFILE ('AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest/slot-qa-'+$check.Slot)
    $shots = @('hall','cistern','vent','basin','walk','arch','clear','fall','ceiling','through','drain','settle')
    $shots += 'restart','descend','gap'
    foreach ($floor in 2..6) { $shots += "hall-$floor","room-$floor" }
    foreach ($shot in $shots) {
        Copy-Item -LiteralPath (Join-Path $fixture "mist-$shot.png") -Destination $Output
    }
}
if ($Suite -in @('Ascent','Regression','All')) {
    $check=Start-PlayerCheck 'ascent' '-force-d3d11 -preset high -localcoop -savetest -regression ascent -capturechecks' ([guid]::NewGuid().ToString('N')) 1600 900
    Complete-PlayerCheck $check '\[QA\] PASS ascent'
    $fixture=Join-Path $env:USERPROFILE ('AppData/LocalLow/DigitalRCS/Pyramid 3D/savetest/slot-qa-'+$check.Slot)
    Copy-Item -LiteralPath (Join-Path $fixture 'mix.wav') -Destination $Output
    foreach ($floor in 1..5) {
        foreach ($phase in 'gate','lift','crossing','arrival') {
            Copy-Item -LiteralPath (Join-Path $fixture "$phase-$floor.png") -Destination $Output
        }
    }
}
foreach ($scenario in 'temple','ammo','watch','festival','encounters','chambers','halls','arena','ibis','ibisfeed','companions','cats','roomcats','surprises','tools','haunt','fieldgear','tribute') {
    if ($Suite -in @('Regression',$scenario,'All')) {
        $check=Start-PlayerCheck $scenario "-force-d3d11 -preset low -localcoop -savetest -regression $scenario"
        Complete-PlayerCheck $check ("\[QA\] PASS " + $scenario)
    }
}
if ($Suite -in @('Regression','Progression','All')) {
    $check=Start-PlayerCheck 'progression' '-force-d3d11 -preset low -localcoop -savetest -regression progression'
    Complete-PlayerCheck $check '\[QA\] PASS progression'
    foreach ($level in 1..6) {
        if (!(Select-String -LiteralPath $check.Log -SimpleMatch "[Route] Cleared level $level including" -Quiet)) {
            throw "Missing puzzle and gate verification for level $level."
        }
    }
}
if ($Suite -in @('Regression','Input','All')) {
    $check=Start-PlayerCheck 'input' '-force-d3d11 -preset low -localcoop -savetest -regression input'
    Complete-PlayerCheck $check '\[QA\] PASS input'
}
if ($Suite -in @('Regression','Storage','All')) {Invoke-StorageChecks}
if ($Suite -in @('Regression','Coop','All')) {Invoke-PartnerChecks}
if ($Suite -in @('Campaign','All')) {
    foreach ($pair in @(
        @{Name='campaign-dx11'; Options='-force-d3d11 -preset low'},
        @{Name='campaign-dx11-batch'; Options='-batchmode -force-d3d11 -preset low'},
        @{Name='campaign-dx12-batch'; Options='-batchmode -force-d3d12 -preset high'},
        @{Name='campaign-dx12'; Options='-force-d3d12 -preset high'}
    )) {
        $check=Start-PlayerCheck $pair.Name ($pair.Options+' -playtest')
        Complete-PlayerCheck $check 'PLAYTEST PASS: all six levels'
    }
}
if ($Suite -in @('Intro','All')) {
    # Capture no stills. The player times all five shots, the black transition
    # and the beginning of play with both audio stems enabled.
    $report=Join-Path $Output 'intro.txt'
    $check=Start-PlayerCheck 'intro' "-force-d3d11 -preset high -playintro -perfbench ""$report"" -perfspin 0 -perfstart 0 -perflength 77" ([guid]::NewGuid().ToString('N')) 1920 1080
    Complete-PlayerCheck $check '\[PerfBench\]'
    $rows=Import-Csv -LiteralPath (Join-Path $Output 'intro.csv')
    $sequence=($rows.shot | Get-Unique) -join ','
    if ($sequence -cne '1-desert,2-camp,3-entrance,4-treasure,5-title,handoff,reveal,gameplay') {
        throw "Incomplete or out-of-order intro: $sequence"
    }
    $stats=foreach ($item in $rows | Group-Object -Property shot) {
        $ms=@($item.Group | ForEach-Object { [double]$_.frame_ms } | Sort-Object)
        $seconds=($ms | Measure-Object -Sum).Sum/1000
        if ($seconds -le 0) { throw "No timing data for $($item.Name)" }
        [PSCustomObject]@{shot=$item.Name; fps=[math]::Round($ms.Count/$seconds,2); frames=$ms.Count
            seconds=[math]::Round($seconds,3); p99=$ms[[math]::Ceiling($ms.Count*.99)-1]; worst=$ms[-1]
            overBudget=@($ms | Where-Object { $_ -gt 1000/30 }).Count}
    }
    $stats | Export-Csv -LiteralPath (Join-Path $Output 'shots.csv') -NoTypeInformation
    $stats | Format-Table | Out-Host
    $seconds=($stats | Where-Object { $_.shot -match '^[1-5]-' } | Measure-Object -Property seconds -Sum).Sum
    if ([math]::Abs($seconds-63) -gt .25) { throw "Intro timeline drifted ($seconds seconds)." }
}
if ($Suite -in @('Bench','All')) {
    foreach ($level in @(1,4,6)) {
        $report=Join-Path $Output "level-$level.txt"
        $check=Start-PlayerCheck "bench-$level" "-force-d3d12 -preset high -level $level -perfbench ""$report"" -perfstart 10 -perflength 30 -perfspin 45" ([guid]::NewGuid().ToString('N')) 1920 1080
        Complete-PlayerCheck $check '\[PerfBench\]'
        $summary=Get-Content -LiteralPath $report -Raw
        if ($summary -notmatch "Run: level $level, seed $Seed" -or $summary -notmatch 'GPU: [0-9]+\.[0-9]+ ms' -or
            $summary -match 'GPU: 0\.00 ms' -or $summary -notmatch 'Screen: 1920 x 1080') {throw "No usable graphics comparison. See $report"}
        Write-Host $summary
    }
}
[PSCustomObject]@{game=(Get-FileHash -LiteralPath $Player).Hash; assembly=(Get-FileHash -LiteralPath (Join-Path (Split-Path $Player) 'Pyramid3D_Data/Managed/Assembly-CSharp.dll')).Hash; seed=$Seed; results=$results} |
    ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $Output 'checks.json') -Encoding utf8NoBOM
Write-Host "Results in $Output"
