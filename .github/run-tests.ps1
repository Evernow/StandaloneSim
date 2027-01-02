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
$seats = @('DebugBotReplayTests', 'RemotePlayerMotionTests')
$busters = @('TankBusterTests')
$plans = @('MitPlanTests', 'MitPlanSessionTests', 'PartyHpTests', 'FightShieldTests')
# Every way a pull goes wrong, over and over. Its tests name a fight by its scenarios' classes too.
$tips = 'FullyQualifiedName~AnoMech.Tests.EveryWipeExplainedTests.&FullyQualifiedName~Ucob'
$shown = @('ScenarioCatalogTests', 'EveryWindowTests', 'EveryScenarioOnScreenTests', 'SessionOnScreenTests')
# A job per big fight, about as long as each other: a word of its name, as the tests that play every
# fight have it, and how its own classes start. A new fight lands in 'tests'.
$fights = [ordered]@{
  fru = @('Rewritten', 'Fru')
  tea = @('Alexander', 'Tea')
  top = @('Omega', 'Top')
  umad = @('Dancing', 'Umad')
  m12s = @('Heavyweight', 'M12s')
  ucob = @('Coil', 'Ucob')
}
$m12sTogether = @('M12sTogetherTests')
$m12sFirst = @('M12sMortalSlayerTests', 'M12sAct1Tests', 'M12sAct2Tests', 'M12sAct3Tests', 'M12sCurtainCallTests', 'M12sSlaughtershedTests')
$fruFirst = 'FullyQualifiedName~AnoMech.Tests.FruP1|FullyQualifiedName~AnoMech.Tests.FruP2'
$smallFights = @('Reprise', 'Refrain', 'dihn', 'AnoMech.Tests.Dsr', 'AnoMech.Tests.Uwu', 'AnoMech.Tests.Ass')

function In($classes) { '(' + (($classes | ForEach-Object { "FullyQualifiedName~AnoMech.Tests.$_." }) -join '|') + ')' }
function NotIn($classes) { ($classes | ForEach-Object { "FullyQualifiedName!~AnoMech.Tests.$_." }) -join '&' }
$notReal = "TestCategory!=RealConnection&$(NotIn $plans)"
function OfFight($fight) { "(FullyQualifiedName~$($fights[$fight][0])|FullyQualifiedName~AnoMech.Tests.$($fights[$fight][1]))" }
function NotOfFight($fight) { "FullyQualifiedName!~$($fights[$fight][0])&FullyQualifiedName!~AnoMech.Tests.$($fights[$fight][1])" }
# The mit plans' tests name each fight by how its scenarios' classes start.
$planned = [ordered]@{ fru = @('FruP'); top = @('TopP'); tea = @('TeaP', 'TeaI'); umad = @('UmadP'); m12s = @('M12sP'); ucob = @('Ucob') }
function PlansOf($fight) { '(' + (($planned[$fight] | ForEach-Object { "FullyQualifiedName~$_" }) -join '|') + ')' }
$plansOfOthers = ($planned.Values | ForEach-Object { $_ } | ForEach-Object { "FullyQualifiedName!~$_" }) -join '&'
# In five processes.
function SplitPlans($name, $of) {
  $jobs = @('WhoeverIsPlayedForKeepsUpOnTheirOwnJob', 'EveryWayTheTanksCanTakeAHitWorks')
  $strats = @('BotsLiveThroughRealDamage', 'BothTanksLiveWithThePlayerAsTheOffTank')
  function Of($names) { '(' + (($names | ForEach-Object { "FullyQualifiedName~$_" }) -join '|') + ')' }
  function NotOf($names) { ($names | ForEach-Object { "FullyQualifiedName!~$_" }) -join '&' }
  @{ Name = "$name, every strat"; Project = $tests; Filter = "$of&$(In $plans)&$(Of $strats)" }
  @{ Name = "$name, other jobs and tanks"; Project = $tests; Filter = "$of&$(In $plans)&$(Of $jobs)" }
  @{ Name = "$name, everything else"; Project = $tests; Filter = "$of&$(In @('MitPlanTests', 'FightShieldTests'))&$(NotOf ($jobs + $strats))" }
  @{ Name = "$name, multiplayer"; Project = $tests; Filter = "$of&$(In @('MitPlanSessionTests'))" }
  @{ Name = "$name, how the party's HP goes"; Project = $tests; Filter = "$of&$(In @('PartyHpTests'))" }
}
$ofNoBigFight = ($fights.Keys | ForEach-Object { NotOfFight $_ }) -join '&'
$ofASmallFight = '(' + (($smallFights | ForEach-Object { "FullyQualifiedName~$_" }) -join '|') + ')'
$ofNoSmallFight = ($smallFights | ForEach-Object { "FullyQualifiedName!~$_" }) -join '&'
# A fight's tests in four processes.
function Split($name, $of) {
  @{ Name = "$name, every scenario and window"; Project = $tests; Filter = "$of&$(In $shown)&$notReal" }
  @{ Name = "$name, bots and guests' motion"; Project = $tests; Filter = "$of&$(In $seats)&$notReal" }
  @{ Name = "$name, other multiplayer"; Project = $tests; Filter = "$of&$(In $multiplayer)&$(NotIn ($seats + $shown))&$notReal" }
  @{ Name = "$name, everything else"; Project = $tests; Filter = "$of&$(NotIn ($multiplayer + $shown))&$notReal" }
}

# The real-connection fights play in real time, one at a time: a fight starting beside another
# stalls its frames, and a stalled frame leaves the bots off their spots. real-list deals them out to
# $realRunners runners, the longest first, each to the one with the least to play so far; real plays the
# part in REAL_CONNECTION_TESTS, one fight after another. GitHub runs twenty jobs at a time and starts
# them in any order: with the ten test jobs and the mit plans' six, the last few wait for a place.
$realRunners = 11
# About how many minutes the long ones play, by a part of the name. Any other, a new fight included, counts as $usually.
$usually = 1.2
$plays = [ordered]@{
  'Heavyweight.*P2' = 9.8; 'Heavyweight.*P1' = 7.7; 'Perfect Alexander' = 6.4; 'Zeless' = 5.7; 'P5 Kefka' = 5.2; 'Pandora' = 5.2; 'Alpha Omega' = 5
  'Bahamut Prime' = 5.7; 'Alexander Prime' = 4.7; 'Golden Bahamut' = 3.8; 'P2 Nael' = 3.7; 'BJ/CC' = 3.7; 'P1 Twintania' = 2.9; 'Living Liquid' = 2.8; 'Fatebreaker' = 2.8; 'Hello World' = 2; 'Limit Cut' = 1.9; 'Black Hole' = 1.9
}
if ($Job -eq 'real-list') {
  $dll = Get-ChildItem tests/AnoMech.Tests/bin -Recurse -Filter AnoMech.Tests.dll | Where-Object { $_.FullName -match "[\\/]$Configuration[\\/]" } | Select-Object -First 1
  if (-not $dll) { throw "No $Configuration build of AnoMech.Tests." }
  # dotnet test --list-tests ignores --filter; vstest's own listing takes it.
  $vstest = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk/$(dotnet --version)/vstest.console.dll"
  dotnet $vstest $dll.FullName --ListFullyQualifiedTests "--ListTestsTargetPath:$out/real.txt" '--TestCaseFilter:TestCategory=RealConnection' | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "Listing the real-connection fights failed ($LASTEXITCODE)." }
  $listed = @(Get-Content "$out/real.txt" -Encoding utf8 | Where-Object { $_ } | ForEach-Object { [string]$_ })
  if ($listed.Count -eq 0) { throw 'No real-connection fights listed.' }
  $parts = @(1..$realRunners | ForEach-Object { @{ name = ''; tests = @(); minutes = 0.0 } })
  $timed = $listed | ForEach-Object {
    $test = $_
    $long = $plays.Keys | Where-Object { $test -match $_ } | Select-Object -First 1
    @{ Test = $test; Name = $(if ($test -match '\((.+)\)$') { $Matches[1] } else { $test }); Minutes = $(if ($long) { $plays[$long] } else { $usually }) }
  }
  foreach ($fight in $timed | Sort-Object { -$_.Minutes }, { $_.Name }) {
    $part = $parts | Sort-Object { $_.minutes } | Select-Object -First 1
    if (-not $part.name) { $part.name = $fight.Name }
    $part.tests += $fight.Test
    $part.minutes += $fight.Minutes
  }
  $parts = @($parts | Where-Object { $_.tests.Count -gt 0 } | ForEach-Object {
    @{ name = $(if ($_.tests.Count -gt 1) { "$($_.name) and $($_.tests.Count - 1) more" } else { $_.name }); tests = $_.tests }
  })
  $json = [regex]::Replace((ConvertTo-Json -InputObject $parts -Compress -Depth 4), '[^\x00-\x7F]', { param($c) '\u{0:x4}' -f [int][char]$c.Value })
  if ($env:GITHUB_OUTPUT) { Add-Content -Path $env:GITHUB_OUTPUT -Value "parts=$json" } else { $json }
  Write-Output "$($listed.Count) real-connection fights in $($parts.Count) parts"
  exit 0
}
# A vstest filter takes \ ( ) & | = ! ~ only escaped.
function Exactly($test) { 'FullyQualifiedName=' + ($test -replace '([\\()&|=!~])', '\$1') }

$groups = switch ($Job) {
  'fru' {
    $of = OfFight 'fru'
    Split 'FRU' $of | Where-Object { $_.Name -eq 'FRU, every scenario and window' }
    @{ Name = 'FRU P1 and P2'; Project = $tests; Filter = "($fruFirst)&$(NotIn ($multiplayer + $shown))&$notReal" }
    @{ Name = 'FRU, everything else'; Project = $tests; Filter = "$of&$($fruFirst.Replace('~', '!~').Replace('|', '&'))&$(NotIn ($multiplayer + $shown))&$notReal" }
  }
  'tea' {
    $of = OfFight 'tea'
    Split 'TEA' $of | Where-Object { $_.Name -ne 'TEA, other multiplayer' }
    @{ Name = 'TEA, one human tank'; Project = $tests; Filter = "$of&$(In $busters)&$notReal" }
    @{ Name = 'TEA, other multiplayer'; Project = $tests; Filter = "$of&$(In $multiplayer)&$(NotIn ($seats + $shown + $busters))&$notReal" }
  }
  # The longest of those two fights.
  'fru-umad-multiplayer' {
    Split 'FRU' (OfFight 'fru') | Where-Object { $_.Name -in "FRU, bots and guests' motion", 'FRU, other multiplayer' }
    Split 'Dancing Mad' (OfFight 'umad') | Where-Object { $_.Name -eq 'Dancing Mad, other multiplayer' }
  }
  'top' { Split 'TOP' (OfFight 'top') }
  'umad' { Split 'Dancing Mad' (OfFight 'umad') | Where-Object { $_.Name -ne 'Dancing Mad, other multiplayer' } }
  'ucob' { Split 'UCoB' (OfFight 'ucob') }
  # Thirty start points in three strats.
  'ucob-tips' {
    foreach ($phase in 'P1|P2', 'P3', 'P4', 'P5') {
      @{ Name = "UCoB $($phase.Replace('|', ' and ')), every wipe explained"; Project = $tests; Filter = "$tips&($(($phase.Split('|') | ForEach-Object { "FullyQualifiedName~Ucob$_" }) -join '|'))" }
    }
  }
  'trace' { @{ Name = 'trace'; Project = $tests; Filter = 'FullyQualifiedName~ZzTraceTests' } }
  'reviews' { @{ Name = 'paths and logged pulls'; Project = $tests; Filter = 'FullyQualifiedName~StratPathTests|FullyQualifiedName~ReviewLogTests' } }
  { $_ -like 'many-*' } {
    $parts = if ($Job -eq 'many-a') { 'UcobP1&', 'UcobP2&', 'UcobP4&', 'UcobP5&' } else { 'UcobP3&Flexible', 'UcobP3&Strict' }
    foreach ($part in $parts) { @{ Name = "many runs $($part.Replace('&', ' '))"; Project = $tests; Filter = (('BotsLiveThroughManyRuns', ($part.Trim('&') -split '&')) | ForEach-Object { $_ } | ForEach-Object { "FullyQualifiedName~$_" }) -join '&' } }
  }
  { $_ -like 'sweep-*' } {
    $env:ANOMECH_WANDER_SEED = $Job.Substring(6)
    foreach ($test in 'ManyWaysOfWanderingOffAreExplained', 'ManyWaysOfBeingWrongJustAsSomethingHitsAreExplained', 'ManyWaysOfWanderingOffInGodModeAreExplained', 'ManyTipsNameTheSamePlacesWhenNobodyDies') {
      foreach ($phase in 'P1|P2|P4|P5', 'P3') {
        @{ Name = "$test $($phase.Replace('|', ' '))"; Project = $tests; Filter = "FullyQualifiedName~$test&($(($phase.Split('|') | ForEach-Object { "FullyQualifiedName~Ucob$_" }) -join '|'))" }
      }
    }
  }
  'others' { Split 'other fights' "$ofNoBigFight&$ofASmallFight" }
  # A whole eighteen-minute fight with a dozen starts: two jobs.
  'm12s' {
    $of = OfFight 'm12s'
    @{ Name = 'M12S, every scenario and window'; Project = $tests; Filter = "$of&$(In $shown)&$notReal" }
    @{ Name = 'M12S together'; Project = $tests; Filter = "$(In $m12sTogether)&$notReal" }
    @{ Name = 'M12S first phase'; Project = $tests; Filter = "$(In $m12sFirst)&$notReal" }
    @{ Name = 'M12S, everything else'; Project = $tests; Filter = "$of&$(NotIn ($multiplayer + $shown + $m12sTogether + $m12sFirst))&$notReal" }
  }
  'm12s-multiplayer' {
    $of = OfFight 'm12s'
    @{ Name = "M12S, bots and guests' motion"; Project = $tests; Filter = "$of&$(In $seats)&$notReal" }
    @{ Name = 'M12S, one human tank'; Project = $tests; Filter = "$of&$(In $busters)&$notReal&FullyQualifiedName!~P2" }
    @{ Name = 'M12S, one human tank in the second phase'; Project = $tests; Filter = "$of&$(In $busters)&$notReal&FullyQualifiedName~P2" }
    @{ Name = 'M12S, other multiplayer'; Project = $tests; Filter = "$of&$(In $multiplayer)&$(NotIn ($seats + $shown + $busters))&$notReal" }
  }
  { $_ -like 'plans-*' } {
    $fight = $Job.Substring(6)
    if ($fight -eq 'others') { SplitPlans 'Mit plans' $plansOfOthers } else { SplitPlans 'Mit plans' (PlansOf $fight) }
  }
  # Whatever isn't about one fight, and any fight the other jobs don't know.
  'tests' {
    $of = "$ofNoBigFight&$ofNoSmallFight"
    @{ Name = 'link interruption'; Project = $tests; Filter = "$of&$(In $link)&$notReal" }
    @{ Name = 'other multiplayer'; Project = $tests; Filter = "$of&$(In $multiplayer)&$(NotIn ($link + $shown))&$notReal" }
    @{ Name = 'everything else'; Project = $tests; Filter = "$of&$(NotIn ($multiplayer | Where-Object { $_ -notin $shown }))&$notReal&(FullyQualifiedName!~AnoMech.Tests.EveryWipeExplainedTests.|FullyQualifiedName!~Ucob)" }
    @{ Name = 'relay'; Project = $relay; Filter = $null }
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
  $arguments = @('test', $group.Project, '-c', $Configuration, '--no-build', '--logger', 'GitHubActions', '--logger', '"console;verbosity=detailed"', '--logger', "trx;LogFileName=$id.trx", '--results-directory', $out)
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
