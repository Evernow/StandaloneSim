# Runs one CI job's share of the tests, each group in a test process of its own, side by side.
# A test process runs its tests one at a time (they share the game's process-wide services), so
# the slow classes get a process each. Every test lands in exactly one group: the last group of
# each kind takes whatever the named ones leave.
param([Parameter(Mandatory)] [string] $Job, [string] $Configuration = 'Release')

$tests = 'tests/AnoMech.Tests/AnoMech.Tests.csproj'
$relay = 'tests/AnoMech.Relay.Tests/AnoMech.Relay.Tests.csproj'
$out = 'TestResults'
$null = New-Item -ItemType Directory -Force $out

# The multiplayer tests are the files under tests/AnoMech.Tests/Multiplayer, each class named after its file.
$multiplayer = Get-ChildItem tests/AnoMech.Tests/Multiplayer/*.cs | ForEach-Object { $_.BaseName }
$link = @('LinkInterruptionTests')
$motion = @('RemotePlayerMotionTests')
$bots = @('DebugBotReplayTests')
# RunClockTests plays every fight twice: too long for other multiplayer, already the slowest group.
$peers = @('PeerCleanupTests', 'PeerParityTests', 'RunClockTests')
$catalog = @('ScenarioCatalogTests')
$windows = @('EveryWindowTests', 'EveryScenarioOnScreenTests', 'SessionOnScreenTests')
$players = @('OwnActionsTests', 'PlayerAfterARunTests', 'EveryJobTogetherTests')
# Every tank buster of every fight, once for each tank and pair of tanks: split by fight.
$busters = @('TankBusterTests')
# The classes about one fight, by how their names start.
$fights = '(' + ((@('Fru', 'Tea', 'Top', 'Umad') | ForEach-Object { "FullyQualifiedName~AnoMech.Tests.$_" }) -join '|') + ')'
$notFights = $fights.Trim('(', ')').Replace('~', '!~').Replace('|', '&')
$aac = 'FullyQualifiedName~Heavyweight'
$fruTea = '(FullyQualifiedName~Futures|FullyQualifiedName~Alexander)'
# A whole eighteen-minute fight with a dozen starts: a job of its own.
$m12s = 'FullyQualifiedName~AnoMech.Tests.M12s'
$m12sGuests = 'AnoMech.Tests.M12sTogetherTests.EverySeatOnItsOwnClientLives'
$m12sRestart = 'AnoMech.Tests.M12sTogetherTests.SoDoTheyAfterARestart'
$m12sFirst = @('M12sMortalSlayerTests', 'M12sAct1Tests', 'M12sAct2Tests', 'M12sAct3Tests', 'M12sCurtainCallTests', 'M12sSlaughtershedTests')

function In($classes) { '(' + (($classes | ForEach-Object { "FullyQualifiedName~AnoMech.Tests.$_." }) -join '|') + ')' }
function NotIn($classes) { ($classes | ForEach-Object { "FullyQualifiedName!~AnoMech.Tests.$_." }) -join '&' }
$notReal = 'TestCategory!=RealConnection'

# The real-connection fights play in real time, one at a time: a fight starting beside another
# stalls its frames, and a stalled frame leaves the bots off their spots. real-list splits them into
# parts of at most $realPerRunner, a family's fights together, one runner each, a new fight
# included; real plays the part in REAL_CONNECTION_TESTS, one fight after another.
$realPerRunner = 5
if ($Job -eq 'real-list') {
  $dll = Get-ChildItem tests/AnoMech.Tests/bin -Recurse -Filter AnoMech.Tests.dll | Where-Object { $_.FullName -match "[\\/]$Configuration[\\/]" } | Select-Object -First 1
  if (-not $dll) { throw "No $Configuration build of AnoMech.Tests." }
  # dotnet test --list-tests ignores --filter; vstest's own listing takes it.
  $vstest = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk/$(dotnet --version)/vstest.console.dll"
  dotnet $vstest $dll.FullName --ListFullyQualifiedTests "--ListTestsTargetPath:$out/real.txt" '--TestCaseFilter:TestCategory=RealConnection' | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "Listing the real-connection fights failed ($LASTEXITCODE)." }
  $listed = @(Get-Content "$out/real.txt" -Encoding utf8 | Where-Object { $_ } | ForEach-Object { [string]$_ })
  if ($listed.Count -eq 0) { throw 'No real-connection fights listed.' }
  # A scenario's case is named "<family> — <fight>"; the session cases share one family.
  $families = [ordered]@{}
  foreach ($test in $listed) {
    $family = if ($test -match '\((.+?) \u2014 ') { $Matches[1] } else { 'Sessions' }
    if (-not $families.Contains($family)) { $families[$family] = @() }
    $families[$family] += $test
  }
  $parts = @(foreach ($family in $families.Keys) {
    $all = @($families[$family])
    $count = [int][Math]::Ceiling($all.Count / $realPerRunner)
    for ($p = 0; $p -lt $count; $p++) {
      $from = [int][Math]::Floor($p * $all.Count / $count)
      $to = [int][Math]::Floor(($p + 1) * $all.Count / $count)
      @{ name = $(if ($count -gt 1) { "$family $($p + 1) of $count" } else { $family }); tests = @($all[$from..($to - 1)]) }
    }
  })
  $json = [regex]::Replace((ConvertTo-Json -InputObject $parts -Compress -Depth 4), '[^\x00-\x7F]', { param($c) '\u{0:x4}' -f [int][char]$c.Value })
  if ($env:GITHUB_OUTPUT) { Add-Content -Path $env:GITHUB_OUTPUT -Value "parts=$json" } else { $json }
  Write-Output "$($listed.Count) real-connection fights in $($parts.Count) parts"
  exit 0
}
# A vstest filter takes \ ( ) & | = ! ~ only escaped.
function Exactly($test) { 'FullyQualifiedName=' + ($test -replace '([\\()&|=!~])', '\$1') }

$groups = switch ($Job) {
  'multiplayer' {
    @{ Name = 'link interruption'; Project = $tests; Filter = "$(In $link)&$notReal" }
    @{ Name = 'remote motion'; Project = $tests; Filter = "$(In $motion)&$notReal" }
    @{ Name = 'debug bot replay'; Project = $tests; Filter = "$(In $bots)&$notReal" }
    @{ Name = 'peer cleanup, parity and run clocks'; Project = $tests; Filter = "$(In $peers)&$notReal" }
    @{ Name = 'players stay whole'; Project = $tests; Filter = "$(In $players)&$notReal" }
  }
  'tests' {
    @{ Name = 'single fights'; Project = $tests; Filter = "$fights&$(NotIn ($multiplayer + $catalog + $windows + $players))&$notReal" }
    @{ Name = 'everything else'; Project = $tests; Filter = "$notFights&$(NotIn ($multiplayer + $catalog + $windows + $players))&$($m12s.Replace('~', '!~'))&$notReal" }
    @{ Name = 'relay'; Project = $relay; Filter = $null }
  }
  'scenarios' {
    @{ Name = 'scenario catalog, M12S'; Project = $tests; Filter = "$(In $catalog)&$aac&$notReal" }
    @{ Name = 'scenario catalog'; Project = $tests; Filter = "$(In $catalog)&$($aac.Replace('~', '!~'))&$notReal" }
    @{ Name = 'windows'; Project = $tests; Filter = "$(In $windows)&$notReal" }
  }
  'together' {
    @{ Name = 'tank busters, M12S'; Project = $tests; Filter = "$(In $busters)&$aac&$notReal" }
    @{ Name = 'tank busters, FRU and TEA'; Project = $tests; Filter = "$(In $busters)&$fruTea&$notReal" }
    @{ Name = 'other tank busters'; Project = $tests; Filter = "$(In $busters)&$($aac.Replace('~', '!~'))&FullyQualifiedName!~Futures&FullyQualifiedName!~Alexander&$notReal" }
    @{ Name = 'other multiplayer'; Project = $tests; Filter = "$(In $multiplayer)&$(NotIn ($link + $motion + $bots + $peers + $windows + $players + $busters))&$notReal" }
  }
  'm12s' {
    @{ Name = 'M12S with guests'; Project = $tests; Filter = "FullyQualifiedName~$m12sGuests" }
    @{ Name = 'M12S after a restart'; Project = $tests; Filter = "FullyQualifiedName~$m12sRestart" }
    @{ Name = 'M12S first phase'; Project = $tests; Filter = "$(In $m12sFirst)&$notReal" }
    @{ Name = 'the rest of M12S'; Project = $tests; Filter = "$m12s&$(NotIn $m12sFirst)&FullyQualifiedName!~$m12sGuests&FullyQualifiedName!~$m12sRestart&$notReal" }
  }
  'real' {
    $part = @(ConvertFrom-Json $env:REAL_CONNECTION_TESTS | ForEach-Object { $_ })
    if ($part.Count -eq 0) { throw 'REAL_CONNECTION_TESTS names no fight.' }
    @{ Name = "real connections $env:REAL_CONNECTION_PART"; Project = $tests; Filter = ($part | ForEach-Object { Exactly $_ }) -join '|' }
  }
  default { throw "Unknown job '$Job'" }
}

$runs = foreach ($group in $groups) {
  $id = ($group.Name -replace '\W+', '-').Trim('-')
  $arguments = @('test', $group.Project, '-c', $Configuration, '--no-build', '--logger', 'GitHubActions', '--logger', "trx;LogFileName=$id.trx", '--results-directory', $out)
  # Quoted: Start-Process joins its arguments with spaces, and a fight's name has them.
  if ($group.Filter) { $arguments += @('--filter', "`"$($group.Filter)`"") }
  $run = Start-Process dotnet -PassThru -NoNewWindow -RedirectStandardOutput "$out/$id.log" -RedirectStandardError "$out/$id.err" -ArgumentList $arguments
  # ExitCode stays readable only if the handle was taken while the process ran.
  $null = $run.Handle
  @{ Group = $group; Id = $id; Process = $run }
}
$runs | ForEach-Object { $_.Process } | Wait-Process

$failed = 0
foreach ($run in $runs) {
  Write-Output "::group::$($run.Group.Name)"
  Get-Content "$out/$($run.Id).log", "$out/$($run.Id).err"
  Write-Output "::endgroup::"
  $summary = Select-String -Path "$out/$($run.Id).log" -Pattern 'Passed!|Failed!' | Select-Object -Last 1
  Write-Output "$($run.Group.Name): $(if ($summary) { $summary.Line.Trim() } else { "exit $($run.Process.ExitCode)" })"
  if ($run.Process.ExitCode -ne 0) { $failed++ }
}
exit $failed
