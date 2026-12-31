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
$shown = @('ScenarioCatalogTests', 'EveryWindowTests', 'EveryScenarioOnScreenTests', 'SessionOnScreenTests')
# A job per big fight, about as long as each other: a word of its name, as the tests that play every
# fight have it, and how its own classes start. A new fight lands in 'tests'.
$fights = [ordered]@{
  fru = @('Rewritten', 'Fru')
  tea = @('Alexander', 'Tea')
  top = @('Omega', 'Top')
  umad = @('Dancing', 'Umad')
  m12s = @('Heavyweight', 'M12s')
}
$m12sTogether = @('M12sTogetherTests')
$m12sFirst = @('M12sMortalSlayerTests', 'M12sAct1Tests', 'M12sAct2Tests', 'M12sAct3Tests', 'M12sCurtainCallTests', 'M12sSlaughtershedTests')
$fruFirst = 'FullyQualifiedName~AnoMech.Tests.FruP1|FullyQualifiedName~AnoMech.Tests.FruP2'
$smallFights = @('Reprise', 'Refrain', 'Coil', 'dihn', 'AnoMech.Tests.Dsr', 'AnoMech.Tests.Uwu', 'AnoMech.Tests.Ucob', 'AnoMech.Tests.Ass')

function In($classes) { '(' + (($classes | ForEach-Object { "FullyQualifiedName~AnoMech.Tests.$_." }) -join '|') + ')' }
function NotIn($classes) { ($classes | ForEach-Object { "FullyQualifiedName!~AnoMech.Tests.$_." }) -join '&' }
$notReal = 'TestCategory!=RealConnection'
function OfFight($fight) { "(FullyQualifiedName~$($fights[$fight][0])|FullyQualifiedName~AnoMech.Tests.$($fights[$fight][1]))" }
function NotOfFight($fight) { "FullyQualifiedName!~$($fights[$fight][0])&FullyQualifiedName!~AnoMech.Tests.$($fights[$fight][1])" }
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
# stalls its frames, and a stalled frame leaves the bots off their spots. real-list splits them into
# parts of at most $realPerRunner, a family's fights together, one runner each, a new fight
# included; real plays the part in REAL_CONNECTION_TESTS, one fight after another.
$realPerRunner = 5
# Fewer where they're long. GitHub runs twenty jobs at a time, so the long parts start first and the short ones last.
$longReal = [ordered]@{ 'Heavyweight' = 1; 'Alexander' = 1; 'Omega' = 3; 'Rewritten' = 3; 'Dancing' = 2 }
$firstReal = @('Heavyweight', 'Omega', 'Dancing', 'Rewritten', 'dihn')
$lastReal = 'Sessions|Coil|Refrain|Reprise'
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
  $ordered = @(foreach ($first in $firstReal) { $families.Keys | Where-Object { $_ -match $first } }) + @($families.Keys | Where-Object { $_ -notmatch "$($firstReal -join '|')|$lastReal" }) + @($families.Keys | Where-Object { $_ -match $lastReal })
  $parts = @(foreach ($family in $ordered) {
    $all = @($families[$family])
    $long = $longReal.Keys | Where-Object { $family -match $_ } | Select-Object -First 1
    $count = [int][Math]::Ceiling($all.Count / $(if ($long) { $longReal[$long] } else { $realPerRunner }))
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
  'fru' {
    $of = OfFight 'fru'
    Split 'FRU' $of | Where-Object { $_.Name -notin 'FRU, everything else', 'FRU, other multiplayer' }
    @{ Name = 'FRU P1 and P2'; Project = $tests; Filter = "($fruFirst)&$(NotIn ($multiplayer + $shown))&$notReal" }
    @{ Name = 'FRU, everything else'; Project = $tests; Filter = "$of&$($fruFirst.Replace('~', '!~').Replace('|', '&'))&$(NotIn ($multiplayer + $shown))&$notReal" }
  }
  'tea' { Split 'TEA' (OfFight 'tea') | Where-Object { $_.Name -ne 'TEA, other multiplayer' } }
  # The two longest of those, in a job of their own.
  'fru-tea-multiplayer' {
    Split 'FRU' (OfFight 'fru') | Where-Object { $_.Name -eq 'FRU, other multiplayer' }
    @{ Name = 'TEA, one human tank'; Project = $tests; Filter = "$(OfFight 'tea')&$(In $busters)&$notReal" }
    @{ Name = 'TEA, other multiplayer'; Project = $tests; Filter = "$(OfFight 'tea')&$(In $multiplayer)&$(NotIn ($seats + $shown + $busters))&$notReal" }
  }
  'top' { Split 'TOP' (OfFight 'top') }
  'umad' { Split 'Dancing Mad' (OfFight 'umad') }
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
  # Whatever isn't about one fight, and any fight the other jobs don't know.
  'tests' {
    $of = "$ofNoBigFight&$ofNoSmallFight"
    @{ Name = 'link interruption'; Project = $tests; Filter = "$of&$(In $link)&$notReal" }
    @{ Name = 'other multiplayer'; Project = $tests; Filter = "$of&$(In $multiplayer)&$(NotIn ($link + $shown))&$notReal" }
    @{ Name = 'everything else'; Project = $tests; Filter = "$of&$(NotIn ($multiplayer | Where-Object { $_ -notin $shown }))&$notReal" }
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
