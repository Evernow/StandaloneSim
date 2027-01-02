using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2DiamondDust;

namespace AnoMech.Tests;

// A wrong tip is reported with a log and nothing else, so the log has to have the tip, why it was given, and enough of the pull to get it again.
public partial class ReviewLogTests
{
    private static IEnumerable<TestCaseData> Fights()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.GetType().GetMethod(nameof(IScenario.Review)) is not null).Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.Name));

    [TestCaseSource(nameof(Fights))]
    public void ALoggedPullPlaysOutAndIsExplainedTheSameWayAgain(Type scenario)
    {
        var limitBreaks = new Queue<(float Time, ulong Target, Vector3? At)>();
        var (run, player, log) = Wipe(scenario, limitBreaks);
        var said = Settings().Match(log);
        Assert.That(said.Success, Is.True, log[..Math.Min(400, log.Length)]);
        var (seed, strat) = (int.Parse(said.Groups["seed"].Value), int.Parse(said.Groups["strat"].Value));
        var role = Enum.GetValues<PartyRole>().Single(r => Voice.ShortName(r) == said.Groups["role"].Value);
        Assert.That(role, Is.EqualTo(player));
        var walk = Regex.Match(log, $@"^Walk {Voice.ShortName(role)}, [^ ]+ (?<walk>.*?)\r?$", RegexOptions.Multiline).Groups["walk"].Value.Split(' ')
            .Select(at => at.Split(':', ',').Select(n => float.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToList();
        var presses = Astray.PressesWithTheStrat(role);
        var again = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = role, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(0f, null)],
            Probe = p =>
            {
                presses(p);
                if (limitBreaks.TryPeek(out var pressed) && p.Time >= pressed.Time)
                {
                    limitBreaks.Dequeue();
                    Assert.That(Natives.PlayerInput.PressLimitBreakThree(pressed.Target, pressed.At), "the limit break from the log");
                }
                var next = walk.FindIndex(w => w[0] >= p.Time);
                if (next <= 0 || p.Member(role) is not { } me || !me.IsAlive() || me.MovementLocked) return;
                var (a, b) = (walk[next - 1], walk[next]);
                var at = Vector2.Lerp(new Vector2(a[1], a[2]), new Vector2(b[1], b[2]), (p.Time - a[0]) / (b[0] - a[0]));
                Astray.HoldsAKey(me, Vector2.Distance(at, new Vector2(me.Position.X, me.Position.Z)) > 0.01f);
                me.SetPosition(new Vector3(at.X, 0f, at.Y));
                me.SetRotation(b[3]);
            },
        });
        var (first, second) = (Told(run.Review, role), Told(again.Review, role));
        Assert.That(Numbers().Replace(second, "#"), Is.EqualTo(Numbers().Replace(first, "#")));
        // The log rounds where everyone stood, so a distance can come out one tenth off.
        Assert.That(NumbersIn(second).Zip(NumbersIn(first), (a, b) => MathF.Abs(a - b)).DefaultIfEmpty().Max(), Is.LessThan(0.15f), $"{first}{Environment.NewLine}{second}");
    }

    [TestCaseSource(nameof(Fights))]
    public void EveryWordOfATipIsLoggedWithWhyItWasGivenAndNobodysName(Type scenario)
    {
        var (run, player, log) = Wipe(scenario);
        var review = run.Review!;
        var nameless = new PullSeat?[8];
        foreach (var mistake in review.Mistakes)
        {
            Assert.That(log, Does.Contain(Voice.Render(mistake.What, player, nameless)).And.Contain(Voice.Render(mistake.How, player, nameless)));
            Assert.That(log, Does.Contain($"by {string.Join(" ", mistake.By.Select(Voice.ShortName))}"));
            foreach (var fix in mistake.Fixes)
                foreach (var text in fix.Pictures.Select(p => p.Caption).Append(fix.Instead).Append(fix.Why))
                    Assert.That(log, Does.Contain(Voice.Render(text, fix.Role, nameless)));
        }
        foreach (var death in review.Deaths) Assert.That(log, Does.Contain($"died at t={death.Time.ToString("0.00", CultureInfo.InvariantCulture)}: {death.Cause}"));
        Assert.That(log, Does.Match($@"{Voice.ShortName(player)} \([-\d.]+,[-\d.]+\) spot \([-\d.]+,[-\d.]+\) off |{Voice.ShortName(player)}'s way there, time:at>spot: [-\d.]+:\("), "where they stood and where they belonged");
        Assert.That(log, Does.Not.Contain("System."), "what was picked in the settings");
        Assert.That(log, Does.Match(@"\n  (whose fault|stood in it|tip for|\w\w's slip)"), "how it was decided");
        Assert.That(NamesIn(review.Seats.Select(s => s?.Name)), Is.Empty);
        TestContext.Out.WriteLine($"{log.Length / 1024} KB, {DiagnosticLog.Snapshot().Count(l => l.Contains("=== Review of"))} times");
        TestContext.Out.WriteLine(log);
    }

    [Test]
    public void WhatWasPickedInTheSettingsIsLogged()
    {
        var length = Length(typeof(FruP2DiamondDustScenario));
        for (var seed = 1; seed < 20; seed++)
        {
            var walk = Astray.Walk(PartyRole.MeleeDpsA, 6f, length, at => -at);
            var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 0, seed, new ScenarioRunOptions
            {
                PlayerRole = PartyRole.MeleeDpsA, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(5f, null)], Probe = walk,
                Overrides = pins => ((RollPins)pins).Pin(FruP2DiamondDustRolls.Kick, DiamondDustKick.Scythe),
            });
            if (run.Review is null) continue;
            Assert.That(Newest(), Does.Contain("pinned Opening kick: Scythe (in)"));
            return;
        }
        Assert.Fail("nobody died");
    }

    private static (ScenarioRun Run, PartyRole Player, string Log) Wipe(Type scenario, Queue<(float Time, ulong Target, Vector3? At)>? limitBreaks = null)
    {
        var length = Length(scenario);
        var now = 0f;
        void Pressed(SimPlayer player, uint action, ulong target, Vector3? at)
        {
            if (LimitBreakHandler.IsLimitBreak(action)) limitBreaks?.Enqueue((now, target, at));
        }
        SimPlayer.DebugBotPressed += Pressed;
        try
        {
            return Wipe(scenario, length, p => now = p.Time, () => limitBreaks?.Clear());
        }
        finally
        {
            SimPlayer.DebugBotPressed -= Pressed;
        }
    }

    private static (ScenarioRun Run, PartyRole Player, string Log) Wipe(Type scenario, float length, Action<ScenarioProbe> watch, Action again)
    {
        for (var seed = 1; seed < 20; seed++)
        {
            again();
            if (EveryWipeExplainedTests.PlayWrong(scenario, 0, seed, length, watch) is { Run.Review.Mistakes: [{ By.Count: > 0, Fixes.Count: > 0 }, ..] } wrong)
                return (wrong.Run, wrong.Role, Newest());
        }
        throw new InvalidOperationException("nobody died");
    }

    private static float Length(Type scenario) => ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions { WriteArtifactsOnFailure = false }).Elapsed;

    // Which of these people any logged review names. The bots here are named after their jobs, and a player's job is logged on purpose.
    internal static List<string> NamesIn(IEnumerable<string?> people)
    {
        var lines = DiagnosticLog.Snapshot().Where(l => l.Contains("=== Review of") || l.Contains("[Review]")).SelectMany(l => l.Split('\n'))
            .Select(l => l.StartsWith("Players: ") ? Regex.Replace(l, @"\w+", word => Enum.TryParse<JobId>(word.Value, out _) ? "" : word.Value) : l).ToList();
        return people.OfType<string>().Where(name => name.Length > 0 && lines.Any(l => Regex.IsMatch(l, $@"\b{Regex.Escape(name)}\b"))).ToList();
    }

    private static string Newest() => DiagnosticLog.Snapshot().Last(l => l.Contains("=== Review of"));

    private static string Told(PullReview? review, PartyRole viewer)
        => review is not { Mistakes: [var mistake, ..] } ? "nothing" : string.Join(Environment.NewLine,
            new[] { mistake.What, mistake.How }.Concat(mistake.Fixes.SelectMany(f => new[] { f.Instead, f.Why }.Concat(f.Pictures.Select(p => p.Caption)))).Select(t => Voice.Render(t, viewer, review.Seats)));

    private static IEnumerable<float> NumbersIn(string text) => Numbers().Matches(text).Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture));

    [GeneratedRegex(@"\d+(\.\d+)?")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"^Run: .*, as (?<role>\w\w), .*seed (?<seed>\d+), strat (?<strat>\d+)", RegexOptions.Multiline)]
    private static partial Regex Settings();
}
