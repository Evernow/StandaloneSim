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
$peers = @('PeerCleanupTests', 'PeerParityTests')
$catalog = @('ScenarioCatalogTests')

function In($classes) { '(' + (($classes | ForEach-Object { "FullyQualifiedName~AnoMech.Tests.$_." }) -join '|') + ')' }
function NotIn($classes) { ($classes | ForEach-Object { "FullyQualifiedName!~AnoMech.Tests.$_." }) -join '&' }
$notReal = 'TestCategory!=RealConnection'

# The real-connection fights play in real time and barely use the CPU, so they run six to a
# runner, a shard (RealConnectionShard) each.
$realShards = 12
function Real($from, $to) { $from..$to | ForEach-Object { @{ Name = "real $_ of $realShards"; Project = $tests; Filter = 'TestCategory=RealConnection'; Shard = "$_/$realShards" } } }

$groups = switch ($Job) {
  'multiplayer' {
    @{ Name = 'link interruption'; Project = $tests; Filter = "$(In $link)&$notReal" }
    @{ Name = 'remote motion'; Project = $tests; Filter = "$(In $motion)&$notReal" }
    @{ Name = 'debug bot replay'; Project = $tests; Filter = "$(In $bots)&$notReal" }
    @{ Name = 'peer cleanup and parity'; Project = $tests; Filter = "$(In $peers)&$notReal" }
  }
  'tests' {
    @{ Name = 'scenario catalog'; Project = $tests; Filter = "$(In $catalog)&$notReal" }
    @{ Name = 'other multiplayer'; Project = $tests; Filter = "$(In $multiplayer)&$(NotIn ($link + $motion + $bots + $peers))&$notReal" }
    @{ Name = 'everything else'; Project = $tests; Filter = "$(NotIn ($multiplayer + $catalog))&$notReal" }
    @{ Name = 'relay'; Project = $relay; Filter = $null }
  }
  'real-1' { Real 0 ($realShards / 2 - 1) }
  'real-2' { Real ($realShards / 2) ($realShards - 1) }
  default { throw "Unknown job '$Job'" }
}

$runs = foreach ($group in $groups) {
  $id = ($group.Name -replace '\W+', '-')
  $arguments = @('test', $group.Project, '-c', $Configuration, '--no-build', '--logger', 'GitHubActions', '--logger', "trx;LogFileName=$id.trx", '--results-directory', $out)
  if ($group.Filter) { $arguments += @('--filter', $group.Filter) }
  if ($group.Shard) {
    Set-Content "$out/$id.runsettings" "<RunSettings><TestRunParameters><Parameter name=""RealConnectionShard"" value=""$($group.Shard)"" /></TestRunParameters></RunSettings>"
    $arguments += @('--settings', "$out/$id.runsettings")
  }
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
