using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// ActionId is null for a death no action dealt: StatusId names the status for DieOfStatus, neither for the obsolete Die(string).
internal sealed record Death(PartyRole Role, string Cause, uint? ActionId, ushort? StatusId, float Time, string Snapshot);

internal sealed record MechanicFailure(string Reason, float Time);

internal sealed record ScenarioRunOptions
{
    // Ends the run at this scenario time, as a pass unless something already failed.
    public float? StopAt { get; init; }

    // Called after every frame; see ScenarioProbe.
    public Action<ScenarioProbe>? Probe { get; init; }

    // Writes the artifact folder even for a passing run.
    public bool AlwaysWriteArtifacts { get; init; }

    // A run expected to end in deaths only writes artifacts when asked to.
    public bool WriteArtifactsOnFailure { get; init; } = true;

    // Seats the player here instead of the seed's pick, so per-role overrides (PerRoleSetting.Mine) reach it.
    public PartyRole? PlayerRole { get; init; }

    // The Solo button's run: only the player's seat, and no strat.
    public bool PlayerAlone { get; init; }

    // Edits the scenario's SettingsOverrides before the run starts. Runs act as a host, so per-role
    // settings go in their seats, not in Mine.
    public Action<object>? Overrides { get; init; }

    // The same for a scenario whose Overrides are its pins.
    public Action<object>? Settings { get; init; }

    // Where a whole phase is played from, and what follows.
    public StartPick? Start { get; init; }

    // Plays solo instead of as a host: per-role settings come from Mine, for the player's seat.
    public bool Solo { get; init; }

    // In time order.
    public IReadOnlyList<Takeover> Takeovers { get; init; } = [];

    // A slow PC's are longer.
    public float FrameSeconds { get; init; } = ScenarioRun.FrameSeconds;

    // Deaths are only reported, as with the god mode checkbox on.
    public bool GodMode { get; init; }

    // Hits check a human player's mitigation only with the UserActions module on.
    public bool UserActionsEnabled { get; init; }

    // Writes what the sim sent to the fakes here, as a replay-timeline-shaped CSV (SimTimeline).
    public string? TimelinePath { get; init; }

    // Handed the run's fake game once the run is over, with all the sim gave it.
    public Action<FakeGame>? Finished { get; init; }

    // Edits the plugin configuration before the run.
    public Action<Configuration>? Configure { get; init; }

    // Seats on another job than the standard party's, the player's included.
    public IReadOnlyDictionary<PartyRole, JobId> Jobs { get; init; } = new Dictionary<PartyRole, JobId>();

    // Where the player's rotation starts, and what the bots do with their party buffs; a fresh pull by default.
    public RunRotation? Rotation { get; init; }

    // Runs played before this one in the same stay. Everyone is back where the first one found them for each next.
    public IReadOnlyList<EarlierRun> Before { get; init; } = [];

    // How many frames the engine takes to create a spawned actor; none by default.
    public (int Min, int Max) PacketSpawnFrames { get; init; }
    // Three a frame, as the game does.
    public bool SpawnsAtTheGamesPace { get; init; }
}

// Of the scenario itself unless another one of its fight is named, stopped CutAt seconds in. Start: another
// start than the run's own.
internal sealed record EarlierRun(int Seed, float CutAt, Type? Scenario = null, StartPick? Start = null);

// The local party with some bots on another job than their preset's.
internal sealed record PartyOnJobs(IPartyProvider Party, IReadOnlyDictionary<PartyRole, JobId> Jobs) : IPartyProvider
{
    public PartyRole? ThirdHealer => Party.ThirdHealer;

    public IReadOnlyList<PartySlot?> Roster(uint playerJob)
        => Party.Roster(playerJob)
                .Select((slot, seat) => slot is BotSlot bot && Jobs.TryGetValue((PartyRole)seat, out var job)
                    ? new BotSlot(bot.Preset with { ClassJob = (byte)job })
                    : slot)
                .ToList();
}

// From the first player takeover on, the player stops following the AI, as a human who froze there
// would; knockbacks and forced moves still apply. A bot (`Bot` set) is only put somewhere: its AI
// moves it on at its next step. `TeleportTo` is scenario-local XZ, at height `Y`; `Facing` uses
// Placement's convention (0 = +Z).
internal sealed record Takeover(float At, Vector2? TeleportTo, float? Facing = null, PartyRole? Bot = null, float Y = 0f);

// One headless scenario run: every seat (the player's included) on the strat's AI, on a fresh
// fake game, ticked at a fixed rate until it ends.
internal sealed partial record ScenarioRun(
    Type ScenarioType, int Strat, int Seed, PartyRole PlayerRole, float Elapsed, IReadOnlyList<Death> Deaths,
    IReadOnlyList<MechanicFailure> MechanicFailures, string? Failure, IReadOnlyList<string> Warnings, string? ArtifactDirectory)
{
    public const float FrameSeconds = 1f / 60f;
    public const float TimeoutSeconds = 600f;
    // The client finishes a ride or a knockback it had started when the run was stopped.
    private const float BetweenRuns = 2f;
    private const float AoeCheckWindowSeconds = 1f;

    // The run's clock at its first frame: a phase picked from part way starts with the time it begins at.
    public float StartedAt { get; init; }
    public float Length => Elapsed - StartedAt;

    // What the replay window would show; null for a clean run, and for a scenario without an analysis.
    public PullReview? Review { get; init; }
    // The one shown soon after the first mistake.
    public PullReview? FirstReview { get; init; }

    // A tip opens with what they had, what the attack was, or what they wait for. One that opens with only the place says nothing about the next pull.
    [GeneratedRegex(@"^(Be|Go|Stand|Stay|Stack|Wait|Run)( out)? (in the middle|north|south|east|west)(?![^.]*\b(until|when|once|as)\b)")]
    private static partial Regex OpensWithThePlace();

    [GeneratedRegex(@"players in stack|debuff\)")]
    private static partial Regex SimulatorTerms();

    private static List<string> Sentences(string text) => text.Split(". ").Select(s => s.TrimEnd('.', ' ')).Where(s => s.Length > 0).ToList();

    [GeneratedRegex(@"needs (all )?(?<needs>\d+)( people)?[,.]?[\w ]* got (?<got>\d+)|got (?<got>\d+) \w+ and needs (?<needs>\d+)")]
    private static partial Regex NeedsAndGot();

    [GeneratedRegex(@"\b(they|you) was\b|\b0 yalms|^You .*\b(with|onto|from) you\b")]
    private static partial Regex WrongPerson();

    // Nobody fights with a stopwatch, so a text says what to watch for.
    [GeneratedRegex(@"\b\d+(\.\d+)?( ?s| seconds?)\b")]
    private static partial Regex ClockTime();

    // Places that only mean something to whoever wrote them.
    [GeneratedRegex(@"\bone (spot )?over\b|\busual (spot|place)\b|\bpocket\b|\b(fast|normal|slow) pair\b|\bspot \d", RegexOptions.IgnoreCase)]
    private static partial Regex MadeUp();

    [GeneratedRegex(@" [IVX]+$")]
    private static partial Regex Numeral();

    private static readonly Dictionary<Type, Regex?> namesOfFights = [];

    // Every action and status name the fight's constants list, without the numeral: the texts say Dark Fire for Dark Fire III.
    private Regex? NamesOfTheFight()
    {
        var fight = ScenarioType.Namespace!.Split('.')[..3];
        if (ScenarioType.Assembly.GetType($"{string.Join('.', fight)}.{fight[2]}Constants") is not { } constants) return null;
        if (namesOfFights.TryGetValue(constants, out var known)) return known;
        IEnumerable<string> Of(string kind, Func<object, string> name)
            => constants.GetNestedType(kind)?.GetFields().Where(f => f.IsLiteral && f.FieldType.IsPrimitive).Select(f => name(f.GetRawConstantValue()!)) ?? [];
        var names = Of("ActionId", id => Natives.Data.ActionName(Convert.ToUInt32(id))).Concat(Of("StatusId", id => Natives.Data.StatusName(Convert.ToUInt16(id))))
            .Select(n => Numeral().Replace(n, "")).Where(n => n.Length > 3 && char.IsUpper(n[0]) && !n.StartsWith('#')).Distinct().OrderByDescending(n => n.Length).Select(Regex.Escape).ToList();
        return namesOfFights[constants] = names.Count == 0 ? null : new Regex($@"\b(?:{string.Join('|', names)})(?:e?s)?\b");
    }

    // A name is explained when hovering any of it says what it is: with Dark Fire off the list, "fire" is still underlined in it.
    private string? Unexplained(ReviewView view, string text)
    {
        var explained = new List<(int From, int To)>();
        var at = 0;
        foreach (var (said, name) in view.Parts(text))
        {
            if (name is not null) explained.Add((at, at + said.Length));
            at += said.Length;
        }
        return NamesOfTheFight()?.Matches(text).FirstOrDefault(m => !explained.Any(e => e.From <= m.Index && m.Index + m.Length <= e.To))?.Value;
    }

    // The rules every text in the replay window follows, for everyone who reads it.
    private string? BadlyWorded(PullReview review)
    {
        foreach (var reader in review.Seats.OfType<PullSeat>().Select(s => s.Role))
        {
            var view = new ReviewView(review, reader);
            var texts = review.Mistakes.SelectMany(m => new[] { m.What, m.How }).Select(view.Say)
                .Concat(review.Mistakes.SelectMany(m => m.Fixes).Where(f => f.Role == reader).SelectMany(f => new[] { f.Instead, f.Why }.Concat(f.Pictures.SelectMany(p => new[] { p.Title, p.Caption }))).Select(view.Say))
                .Concat(view.Facts.Select(f => view.Say(f.Text)))
                .Concat(review.Steps.Select(s => view.Say(s.What))).Concat(Enumerable.Range(0, review.Steps.Count).Select(view.Result));
            foreach (var text in texts)
            {
                if (ClockTime().Match(text) is { Success: true } time) return $"a text tells {reader} to read a clock (\"{time.Value}\"): \"{text}\"";
                if (MadeUp().Match(text) is { Success: true } word) return $"a text for {reader} uses \"{word.Value}\", which says nothing to them: \"{text}\"";
                if (Unexplained(view, text) is { } name) return $"nothing explains \"{name}\" to {reader}: \"{text}\"";
            }
        }
        return review.Mistakes.SelectMany(m => m.Fixes).FirstOrDefault(f => f.Instead.Length == 0 || f.Why.Length == 0) is { } bare
            ? $"a tip for {bare.Role} doesn't say how to work it out: \"{bare.Instead}\"" : null;
    }

    // What it says that soon has to be what it still says once the pull is over.
    public string? FirstReviewProblem()
    {
        if (Review is not { Mistakes.Count: > 0 } all) return null;
        if (BadlyWorded(all) is { } badly) return badly;
        foreach (var mistake in all.Mistakes)
        {
            if (SimulatorTerms().IsMatch(mistake.How)) return $"the review shows the simulator's own wording: \"{mistake.How}\"";
            var heads = Voice.Render($"{mistake.What} {mistake.How}", PlayerRole, all.Seats).Split(". ").Select(s => s.TrimEnd('.').Split(", and ")[0]).ToList();
            if (NeedsAndGot().Matches(mistake.How).Any(m => int.Parse(m.Groups["got"].Value) >= int.Parse(m.Groups["needs"].Value))) return $"the review says enough people were there: \"{mistake.How}\"";
            if (heads.GroupBy(s => s).FirstOrDefault(g => g.Count() > 1) is { } twice) return $"the review says \"{twice.Key}\" twice.";
        }
        foreach (var (mistake, fix) in all.Mistakes.SelectMany(m => m.Fixes.Select(f => (m, f))))
        {
            var tip = Voice.Render(fix.Instead, fix.Role, all.Seats);
            var told = Voice.Render(mistake.What, fix.Role, all.Seats);
            if (WrongPerson().IsMatch($"{told} {Voice.Render(mistake.How, fix.Role, all.Seats)}")) return $"the review doesn't read right to {fix.Role}: \"{told}\"";
            if (told.Contains("wasn't your turn") && tip.Contains("pair was yours")) return $"the review says it wasn't {fix.Role}'s turn, and the tip that it was: \"{tip}\"";
            if (fix.Pictures.Select(Untrue).FirstOrDefault(u => u is not null) is { } untrue) return $"{untrue}, in the pictures for \"{tip}\"";
            if (OpensWithThePlace().IsMatch(tip)) return $"a tip only says where to be: \"{tip}\"";
            var above = Sentences(Voice.Render($"{mistake.What} {mistake.How}", fix.Role, all.Seats));
            if (Sentences($"{tip} {Voice.Render(fix.Why, fix.Role, all.Seats)}").FirstOrDefault(above.Contains) is { } again) return $"a tip repeats \"{again}\" from the mistake above it.";
        }
        if (FirstReview is not { Mistakes.Count: > 0 } first) return "the review says nothing until the pull is over.";
        var (early, late) = (first.Mistakes[0], all.Mistakes[0]);
        return early.What == late.What && early.By.SequenceEqual(late.By) && early.Step == late.Step ? null
            : $"the review first said \"{Voice.Render(early.What, PlayerRole, first.Seats)}\" and then \"{Voice.Render(late.What, PlayerRole, all.Seats)}\"";
    }

    // What hits is drawn in this colour.
    private const uint Hits = 0xFFA640;

    // A tip's small pictures are followed to the letter: nobody is drawn standing in what hits, and an X a caption talks about is on the picture.
    private static string? Untrue(Picture picture)
    {
        var (at, half) = (picture.At.At, picture.Across / 2f);
        if (picture.Marks.Any(m => m is { Color: Hits, Filled: true } && Covers(m, at))) return $"\"{picture.Title}\" has them standing where it hits";
        bool OnIt(Vector2 point) => Vector2.Abs(point - picture.Middle.At) is var off && MathF.Max(off.X, off.Y) < half;
        if (!OnIt(at)) return $"\"{picture.Title}\" doesn't show them";
        return picture.Caption.Contains("the X") && !picture.Marks.Any(m => m.Kind == MarkKind.Cross && OnIt(m.At.At)) ? $"\"{picture.Title}\" has no X on it" : null;
    }

    private static bool Covers(MapMark mark, Vector2 at)
    {
        var off = at - mark.At.At;
        if (mark.Kind == MarkKind.Circle) return off.Length() < mark.Size;
        var ahead = new Vector2(MathF.Sin(mark.Angle), MathF.Cos(mark.Angle));
        return mark.Kind == MarkKind.Rect && Vector2.Dot(off, ahead) is var along && along >= 0f && along <= mark.Size && MathF.Abs(off.X * ahead.Y - off.Y * ahead.X) < mark.Width / 2f;
    }

    public bool Passed => Failure is null && Deaths.Count == 0 && MechanicFailures.Count == 0;

    // The mit plan every other test plays without. MIT_PLAN=Flexible or Strict plays them all with it.
    internal static MitPlanMode Mode { get; } = Enum.TryParse<MitPlanMode>(Environment.GetEnvironmentVariable("MIT_PLAN"), out var mode) ? mode : MitPlanMode.Off;

    public static ScenarioRun Execute(Type scenarioType, int strat, int seed, ScenarioRunOptions? options = null)
    {
        options ??= new ScenarioRunOptions();
        var fake = FakeGame.Install();
        fake.UserActions.Enabled = options.UserActionsEnabled;
        fake.BattleCharas.PacketSpawnFrames = options.PacketSpawnFrames;
        fake.BattleCharas.SpawnsAtTheGamesPace = options.SpawnsAtTheGamesPace;
        Game? game = null;
        var log = TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f);
        fake.Timeline.Clock = () => game?.World.Events.Elapsed ?? 0f;
        fake.Timeline.Source = () => log.LastFired;
        var role = options.PlayerRole ?? (PartyRole)new Rng(seed).Fork("player-seat").Next(8);
        // A real player's job fits their seat unless Jobs says otherwise; job-keyed actions read it.
        fake.BattleCharas.Player.ClassJob = options.Jobs.TryGetValue(role, out var playerJob) ? (byte)playerJob : PartyPresets.Standard[(int)role].ClassJob;
        var deaths = new List<Death>();
        var mechanicFailures = new List<MechanicFailure>();
        var aoeChecks = new List<AoeCheck>();
        var elapsed = 0f;
        var nextTakeover = 0;
        string? failure = null;
        IScenario? scenario = null;
        var startedAt = 0f;
        PullReview? review = null, firstReview = null;
        var finished = false;

        void OnAoeEvaluated(AoeQuery query)
        {
            var now = game?.World.Events.Elapsed ?? 0f;
            aoeChecks.RemoveAll(check => check.Time < now - AoeCheckWindowSeconds);
            var positions = game is null
                ? []
                : WorldSnapshot.Members(game.World).Where(m => m.Member.IsAlive()).Select(m => (m.Role, m.Member.Position)).ToList();
            aoeChecks.Add(new AoeCheck(now, query, positions));
        }

        IEnumerable<AoeCheck> RecentAoeChecks()
        {
            var now = game?.World.Events.Elapsed ?? 0f;
            return aoeChecks.Where(check => check.Time >= now - AoeCheckWindowSeconds);
        }

        DalamudServices.Install(nameof(Plugin.Log), log);
        var config = new Configuration { MitPlanMode = Mode };
        options.Configure?.Invoke(config);
        DalamudServices.Install(nameof(Plugin.Config), config);
        DebugBotControl.Enabled = true;
        PerRole.ForceSeats = !options.Solo;
        AoeQuery.Evaluated += OnAoeEvaluated;
        game = new Game { GodMode = options.GodMode };
        DalamudServices.Install(nameof(Plugin.Game), game);
        var probe = new ScenarioProbe(game, log, RecentAoeChecks);
        try
        {
            scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            // As RunController seats it: a three-healer strat's third healer takes a DPS seat.
            var thirdHealer = options.PlayerAlone ? null : scenario.AiStrats.ElementAtOrDefault(strat)?.ThirdHealerSeat;
            if (!options.Jobs.ContainsKey(role)) fake.BattleCharas.Player.ClassJob = PartyPresets.For(role, thirdHealer).ClassJob;
            if (config.MitPlanMode != MitPlanMode.Off) fake.PlayerActionState.Level = (byte)CommonStarts.LevelOf(scenario);
            game.PartyMemberKilled += (r, cause, actionId, statusId) =>
            {
                var snapshot = WorldSnapshot.Describe(game.World, RecentAoeChecks(), game.World.Party.Get(r), includeHidden: true);
                deaths.Add(new Death(r, cause, actionId, statusId, game.World.Events.Elapsed, snapshot));
            };
            game.RunReviewed += (r, _) =>
            {
                review = r;
                firstReview ??= r;
            };
            game.RunStarted += (_, _) => startedAt = game.World.Events.Elapsed;
            game.RunFinished += _ => finished = true;
            game.MechanicFailed += reason => mechanicFailures.Add(new MechanicFailure(reason, game.World.Events.Elapsed));
            game.World.HelperPoolExhausted += actionId => failure ??=
                $"helper pool exhausted at t={game.World.Events.Elapsed:F2}: {Natives.Data.ActionName(actionId)} ({actionId}) dropped";
            if (options.Overrides is { } setOverrides)
                setOverrides(scenario.Pins ?? scenario.SettingsOverrides
                             ?? throw new InvalidOperationException($"{scenarioType.Name} has no settings overrides."));
            options.Settings?.Invoke(scenario.SettingsOverrides!);
            if (options.Start is { } pick) scenario.StartPoints!.Pick = pick;
            void Start(int runSeed, IScenario played) => game.StartScenario(new RunScenarioParams(played, new PartyOnJobs(new LocalPartyProvider { RoleOverride = role, Solo = options.PlayerAlone, ThirdHealer = played == scenario ? thirdHealer : null }, options.Jobs),
                options.PlayerAlone ? null : played == scenario ? strat : 0, AnoMech.Core.Game.WaymarkPresets.For(played.Phase.Zone.WaymarkPresets, played == scenario ? played.AiStrats.ElementAtOrDefault(strat) : null, 0), runSeed, Rotation: (_, _) => options.Rotation));
            void Tick(float delta)
            {
                Natives.UserActions.Tick(delta);
                game.Tick(delta);
            }
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            List<(PartyRole Role, Placement At)>? stood = null;
            foreach (var (earlier, cutAt, other, from) in options.Before)
            {
                if ((from ?? options.Start) is { } its) scenario.StartPoints!.Pick = its;
                Start(earlier, other is null ? scenario : game.Catalog.Scenarios.Single(s => s.GetType() == other));
                fake.Frame(FrameSeconds, Tick);
                stood ??= PerRole.All.Where(r => game.World.Party.Get(r) is not null).Select(r => (r, new Placement(game.World.Party.Get(r)!.Position, game.World.Party.Get(r)!.Rotation))).ToList();
                while (game.World.Events.Elapsed < cutAt && game.Status is SessionStatus.Running or SessionStatus.RunningWithMistake or SessionStatus.Failed) fake.Frame(FrameSeconds, Tick);
                game.Reset();
                for (var rested = 0f; rested < BetweenRuns; rested += FrameSeconds) fake.Frame(FrameSeconds, Tick);
                foreach (var (standing, at) in stood) game.World.Party.Get(standing)?.SetPosition(at);
                if (options.Start is { } own) scenario.StartPoints!.Pick = own;
            }
            deaths.Clear();
            mechanicFailures.Clear();
            (failure, finished, review, firstReview) = (null, false, null, null);
            Plugin.Framework.Run(() => fake.Timeline.StartRun());
            Start(seed, scenario);
            fake.Frame(FrameSeconds, Tick);
            if (game.Status < SessionStatus.Running)
                failure = "did not start";

            while (failure is null && !finished && game.Status is not (SessionStatus.Succeeded or SessionStatus.CompletedFailed or SessionStatus.Frozen))
            {
                if (elapsed >= TimeoutSeconds)
                {
                    failure = $"not finished after {TimeoutSeconds} s";
                    break;
                }
                if (options.StopAt is { } stopAt && game.World.Events.Elapsed >= stopAt)
                    break;
                while (nextTakeover < options.Takeovers.Count && game.World.Events.Elapsed >= options.Takeovers[nextTakeover].At)
                    TakeOver(game.World, options.Takeovers[nextTakeover++], log);
                fake.Frame(options.FrameSeconds, Tick);
                elapsed += options.FrameSeconds;
                if (options.Probe is { } probeAction)
                {
                    probeAction(probe);
                    probe.EndFrame();
                }
            }
        }
        catch (Exception e)
        {
            failure = $"threw at t={game.World.Events.Elapsed:F2}: {e}";
        }

        var endTime = game.World.Events.Elapsed;
        if (options.TimelinePath is { } timelinePath)
            fake.Timeline.Write(timelinePath);
        options.Finished?.Invoke(fake);
        string? artifacts = null;
        try
        {
            var run = new ScenarioRun(scenarioType, strat, seed, role, endTime, deaths, mechanicFailures, failure, log.Warnings, null);
            if ((!run.Passed && options.WriteArtifactsOnFailure) || options.AlwaysWriteArtifacts)
            {
                var final = WorldSnapshot.Describe(game.World, RecentAoeChecks());
                artifacts = ScenarioArtifacts.Write(run, log.Lines, scenario, final);
            }
        }
        finally
        {
            AoeQuery.Evaluated -= OnAoeEvaluated;
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = false;
            game.Dispose();
        }
        return new ScenarioRun(scenarioType, strat, seed, role, endTime, deaths, mechanicFailures, failure, log.Warnings, artifacts) { StartedAt = startedAt, Review = review, FirstReview = firstReview };
    }

    private static void TakeOver(SimWorld world, Takeover takeover, TraceLog log)
    {
        if (takeover.Bot is null) DebugBotControl.Enabled = false;
        var role = takeover.Bot ?? world.Party.PlayerRole;
        if (world.Party.Get(role) is not { } member) return;
        // Only the member stops; the strat's own way for that seat goes on.
        var path = member.StratPath;
        member.StratPath = null;
        member.StopMoving();
        member.StratPath = path;
        if (takeover.TeleportTo is { } to)
            member.SetPosition(new Vector3(to.X, takeover.Y, to.Y));
        if (takeover.Facing is { } facing)
            member.SetRotation(facing);
        log.Add("TEST", $"{(takeover.Bot is null ? "player" : "bot")} {role} taken over"
                        + (takeover.TeleportTo is { } p ? $", teleported to ({p.X:F1},{p.Y:F1})" : "")
                        + (takeover.Facing is { } f ? $", facing {f:F2}" : ""));
    }

    public string ReplayTestCase => $"[TestCase(typeof(global::{ScenarioType.FullName}), {Strat}, {Seed})]";

    // Bash quoting: PowerShell 5.1 strips the inner double quotes when calling a native exe.
    public string ReplayCommand
        => "dotnet test tests/AnoMech.Tests --filter FullyQualifiedName~ScenarioCatalogTests.ReplayFromParameters -- "
           + $"'TestRunParameters.Parameter(name=\"Scenario\", value=\"{ScenarioType.FullName}\")' "
           + $"'TestRunParameters.Parameter(name=\"Strat\", value=\"{Strat}\")' "
           + $"'TestRunParameters.Parameter(name=\"Seed\", value=\"{Seed}\")'";

    public override string ToString()
    {
        var lines = new List<string> { $"seed {Seed} (player {PlayerRole}, t={Elapsed:F1}):" };
        if (Failure is not null) lines.Add($"  {Failure}");
        lines.AddRange(Deaths.Select(d => $"  {d.Role} died at t={d.Time:F2}: {d.Cause}"));
        lines.AddRange(MechanicFailures.Select(f => $"  mechanic failed at t={f.Time:F2}: {f.Reason}"));
        lines.AddRange(Warnings.Distinct().Select(w => $"  warning: {w}"));
        if (ArtifactDirectory is not null) lines.Add($"  details: {ArtifactDirectory}");
        return string.Join(Environment.NewLine, lines);
    }
}

// What a probe sees each frame. Probes answer one-off questions about a run from the test side,
// instead of temporary log lines in production code; their output lands in trace.log.
internal sealed class ScenarioProbe(Game game, TraceLog log, Func<IEnumerable<AoeCheck>> recentAoeChecks)
{
    private float previousTime = float.NegativeInfinity;

    public Game Game => game;
    public SimWorld World => game.World;
    public float Time => game.World.Events.Elapsed;

    public SimCharacter? Member(PartyRole role) => World.Party.Get(role);

    // True on the one frame the scenario clock passes `time`.
    public bool Crossed(float time) => previousTime < time && Time >= time;

    // The player keeps walking from now on, as far as stillness mechanics can tell.
    public void HoldMovementInput() => ((FakeLocalPlayerInput)Natives.PlayerInput).MovementInputActive = true;

    // The player presses an instant action this frame.
    public void PressAction() => ((FakeLocalPlayerInput)Natives.PlayerInput).PressAction();

    public void Log(string message) => log.Add("PROBE", message);

    public void Snapshot(string label)
        => log.Add("PROBE", $"=== {label} ==={Environment.NewLine}{WorldSnapshot.Describe(World, recentAoeChecks())}=== end {label} ===");

    internal void EndFrame() => previousTime = Time;
}
