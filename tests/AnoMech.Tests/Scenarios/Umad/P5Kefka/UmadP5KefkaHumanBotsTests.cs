using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Umad.P5Orchestra;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.KefkaPart;

namespace AnoMech.Tests;

// Between and in the mechanics the bots stand, leave and walk as real players do, on the phase's clock.
public class UmadP5KefkaHumanBotsTests
{
    private const float LongestStand = 0.15f, RunSpeed = 6f;

    private static readonly Dictionary<(int, int), KefkaPull> pulls = [];
    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    private static IEnumerable<KefkaPull> Pulls(int strat) => Enumerable.Range(1, 8).Select(seed => Play(strat, seed));

    private static KefkaPull Play(int strat, int seed)
    {
        if (pulls.TryGetValue((strat, seed), out var known)) return known;
        var pull = KefkaPull.Play(strat, seed, UmadP5Part.WholePhase);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        return pulls[(strat, seed)] = pull;
    }

    private static float Median(IEnumerable<float> of) => of.Order().ToList() is var all ? all[all.Count / 2] : 0f;

    [Test]
    public void EachRoleStandsTogetherForEverySwing([ValueSource(nameof(Strats))] int strat)
    {
        float[] shared = [.. UmadP5KefkaScenario.OpeningSwings, .. UmadP5KefkaScenario.SwingsBeforeTheFire, UmadP5KefkaScenario.SwingsAfterTheSecondOrchestra[2]];
        foreach (var pull in Pulls(strat))
            foreach (var time in shared)
                foreach (var role in PerRole.All)
                    Assert.That(Vector2.Distance(pull.At(role, time), Spot(role)), Is.LessThan(1.6f), $"{role} at {time}");
    }

    private static Vector2 Spot(PartyRole role) => UmadP5KefkaAi.SwingSpot(role) is var at ? new(at.X, at.Z) : default;

    // Half of them are in place as the bar has begun, a few well before and a few only at its end.
    [Test]
    public void TheySpreadForMaddeningOrchestraOverSeveralSeconds([ValueSource(nameof(Strats))] int strat, [Values(0, 1)] int round)
    {
        var bar = StartOf(round == 0 ? UmadP5Part.OrchestraOne : UmadP5Part.OrchestraTwo) + UmadP5Orchestra.CastAt;
        IOrchestraStrat ai = new UmadP5OrchestraAi(meleesSplit: strat == 0);
        var there = Pulls(strat).SelectMany(p => PerRole.All.Select(r => p.ThereFrom(r, ai.FirstSpot(r) is var at ? new(at.X, at.Z) : default, 1.5f, bar - 6f, bar + 5.8f) - bar)).ToList();
        Assert.That(there, Has.None.Null);
        var sorted = there.Select(t => t!.Value).Order().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(sorted[sorted.Count / 2], Is.InRange(-0.4f, 2.6f), "the middle one");
            Assert.That(sorted[sorted.Count * 9 / 10] - sorted[sorted.Count / 10], Is.InRange(1.8f, 6f), "from the first to the last");
        });
    }

    [Test]
    public void TheyWalkTogetherRoundTheHoleAndNeverOverIt([ValueSource(nameof(Strats))] int strat)
    {
        foreach (var pull in Pulls(strat))
        {
            foreach (var look in pull.Looks.Where(l => l.Time is > 166f and < 224f)) Assert.That(look.At.Values.Min(at => at.Length()), Is.GreaterThan(8.2f), $"at {look.Time}");
            foreach (var time in new[] { 158f, 164.6f, 172.8f, 181f, 189.1f })
            {
                var middle = pull.LookAt(time).At.Values.Aggregate(Vector2.Zero, (sum, at) => sum + at / 8f);
                Assert.That(pull.LookAt(time).At.Values.Average(at => Vector2.Distance(at, middle)), Is.InRange(0.2f, 1.2f), $"at {time}");
            }
        }
    }

    [Test]
    public void TheyDontAllLeaveAForsakenStackAtOnce([ValueSource(nameof(Strats))] int strat, [Values(159.6f, 167.8f, 175.94f, 184.08f)] float called)
    {
        var spans = Pulls(strat).Select(p => PerRole.All.Select(r => LeavesAfter(p, r, called)).Order().ToList()).Select(left => left[^1] - left[0]);
        Assert.That(Median(spans), Is.InRange(0.7f, 3f));
    }

    private static float LeavesAfter(KefkaPull pull, PartyRole role, float time)
    {
        var stood = pull.At(role, time);
        return pull.Looks.First(l => l.Time >= time && Vector2.Distance(l.At[role], stood) > 0.5f).Time;
    }

    [Test]
    public void NoBotIsFasterThanAPlayer([ValueSource(nameof(Strats))] int strat)
    {
        foreach (var pull in Pulls(strat))
            foreach (var (one, next) in pull.Looks.Zip(pull.Looks.Skip(1)).Where(pair => pair.Second.Time > pair.First.Time + 0.001f))
                foreach (var role in PerRole.All)
                    Assert.That(Vector2.Distance(one.At[role], next.At[role]) / (next.Time - one.Time), Is.LessThan(RunSpeed * 1.35f), $"{role} at {one.Time}");
    }

    [Test]
    public void NobodyTremblesInPlace([ValueSource(nameof(Strats))] int strat)
    {
        foreach (var pull in Pulls(strat))
            foreach (var role in PerRole.All)
            {
                var turns = new Queue<float>();
                Vector2 before = default;
                foreach (var (one, next) in pull.Looks.Zip(pull.Looks.Skip(1)))
                {
                    var step = next.At[role] - one.At[role];
                    if (step.Length() < 0.005f) continue;
                    if (Vector2.Dot(step, before) < 0f) turns.Enqueue(next.Time);
                    before = step;
                    while (turns.TryPeek(out var first) && first < next.Time - 1f) turns.Dequeue();
                    Assert.That(turns, Has.Count.LessThan(4), $"{role} turns back and forth at {next.Time:F1}");
                }
            }
    }

    [Test]
    public void NoTwoPullsAreWalkedTheSame([ValueSource(nameof(Strats))] int strat)
    {
        foreach (var time in new[] { 34f, 48f, 88f, 126f, 140f, 154f, 170f })
            foreach (var role in PerRole.All)
                Assert.That(Pulls(strat).Select(p => p.At(role, time)).Distinct().Count(), Is.GreaterThan(6), $"{role} at {time}");
    }

    // They never stand like posts for the whole time between two mechanics either.
    [Test]
    public void EverybodyFacesKefkaWhereTheyStand([ValueSource(nameof(Strats))] int strat)
    {
        ScenarioRun.Execute(typeof(UmadP5KefkaScenario), strat, 5, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = 60f, Overrides = From(UmadP5Part.WholePhase),
            Probe = p =>
            {
                if (!p.Crossed(12f) && !p.Crossed(43f)) return;
                foreach (var member in PerRole.All.Select(r => p.Member(r)!).Where(m => m.MoveDestination is null))
                    Assert.That(MathF.Cos(member.Rotation - MathF.Atan2(-member.Position.X, -member.Position.Z)), Is.GreaterThan(0.99f));
            },
        });
    }
}
