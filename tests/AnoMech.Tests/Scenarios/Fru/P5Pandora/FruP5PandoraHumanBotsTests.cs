using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Between the mechanics the bots stand, turn and walk as real players do. Every moment is the phase's own.
// Pandora never leaves the middle.
public class FruP5PandoraHumanBotsTests
{
    private const float BoxHits = 110.8f;
    private const float LongestStand = 0.15f;

    private static readonly float[] AkhMornLands = [34.47f, 147.66f, 238.36f];
    private static readonly float[] StrikesEnd = [90.7f, 202.74f];
    private static readonly PartyRole[] Melee = [MeleeDpsA, MeleeDpsB];
    private static readonly PartyRole[] BehindHer = [.. PerRole.All.Where(r => r != MainTank)];

    private sealed class Pull
    {
        private readonly List<float> times = [];
        private readonly Dictionary<PartyRole, List<(Vector3 At, float Facing)>> seen = PerRole.All.ToDictionary(r => r, _ => new List<(Vector3, float)>());

        public IReadOnlyList<Vector3> SafeSpots { get; set; } = [];

        public void Add(ScenarioProbe p)
        {
            times.Add(p.Time - Opens);
            foreach (var role in PerRole.All) seen[role].Add(p.Member(role) is { } member ? (member.Position, member.Rotation) : default);
        }

        public Vector3 At(PartyRole role, float time) => seen[role][Frame(time)].At;
        public Vector3 PartyAt(float time) => PerRole.All.Aggregate(Vector3.Zero, (sum, r) => sum + At(r, time) / 8f);
        public float SpreadAt(float time) => PerRole.All.Average(r => Vector3.Distance(At(r, time), PartyAt(time)));

        public float DegreesOffHer(PartyRole role, float time)
        {
            var (at, facing) = seen[role][Frame(time)];
            return MathF.Acos(Math.Clamp(MathF.Cos(facing - MathF.Atan2(-at.X, -at.Z)), -1f, 1f)) * 180f / MathF.PI;
        }

        public bool Stands(PartyRole role, float time) => Vector3.Distance(At(role, time - LongestStand), At(role, time)) < 0.01f;

        public float ClosestToHer(PartyRole role, float from, float to)
            => seen[role].Take(Frame(from)..Frame(to)).Min(s => s.At.Length());

        public float LeavesAfter(PartyRole role, float time)
        {
            var stood = At(role, time);
            var frame = Frame(time);
            while (frame < times.Count - 1 && Vector3.Distance(seen[role][frame].At, stood) <= 0.5f) frame++;
            return times[frame];
        }

        public int WalksIn(PartyRole role, float from, float to)
        {
            var (walks, moving) = (0, false);
            for (var time = from; time < to; time += 0.1f)
            {
                var moves = !Stands(role, time);
                if (moves && !moving) walks++;
                moving = moves;
            }
            return walks;
        }

        private int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
    }

    private static readonly Dictionary<(int, int), Pull> pulls = [];

    private static IEnumerable<Pull> Pulls(int strat) => Enumerable.Range(1, 12).Select(seed => Play(strat, seed));

    private static IEnumerable<int> Strats => Enumerable.Range(0, 2);

    private static Pull Play(int strat, int seed)
    {
        if (pulls.TryGetValue((strat, seed), out var known)) return known;
        var pull = new Pull();
        var spots = Enumerable.Range(0, 3).Select(round => (Place: (seed + round) % 4, Turn: (seed / 4 + round) % 4, Mirrored: (seed + round) % 2 == 1)).ToList();
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = (PartyRole)(seed % 8), Probe = pull.Add,
            Overrides = From(P5Practice.WholePhase, pin: o =>
            {
                foreach (var (blade, spot) in new[] { o.FulgentBlade1, o.FulgentBlade2, o.FulgentBlade3 }.Zip(spots))
                    (blade.PositionIndex, blade.RotationIndex, blade.Mirrored) = spot;
            }),
        });
        Assert.That(run.Passed, run.ToString);
        pull.SafeSpots = spots.Select(s => FruP5FulgentBladeState.FromNetworkReplay(s.Place, s.Turn, s.Mirrored, 0)!.Origin).ToList();
        return pulls[(strat, seed)] = pull;
    }

    [Test]
    public void TheMainTankWaitsInFrontOfHerAndTheOthersBehind([ValueSource(nameof(Strats))] int strat, [Values(1.5f, 8f, 96.3f, BoxHits, 212f)] float time)
    {
        foreach (var pull in Pulls(strat))
        {
            Assert.That(pull.At(MainTank, time) is { X: > -1f and < 1f, Z: > -7f and < -2.9f }, $"the main tank at {pull.At(MainTank, time)}");
            foreach (var role in BehindHer.Except(Melee)) Assert.That(pull.At(role, time) is { X: > -1f and < 1f, Z: > 2.9f and < 8.1f }, $"{role} at {pull.At(role, time)}");
            foreach (var role in Melee) Assert.That(pull.At(role, time).Length(), Is.InRange(3.5f, 8f), $"{role} at {pull.At(role, time)}");
        }
    }

    [Test]
    public void WhoeverStandsFacesHer([ValueSource(nameof(Strats))] int strat, [Values(8f, 46f, 100f, BoxHits, 212f, 250f)] float time)
    {
        foreach (var pull in Pulls(strat))
            foreach (var role in PerRole.All.Where(r => pull.Stands(r, time)))
                Assert.That(pull.DegreesOffHer(role, time), Is.LessThan(5f), $"{role}");
    }

    [Test]
    public void TheMainTankWalksRoundHerAndNotThroughHer([ValueSource(nameof(Strats))] int strat, [Values(0, 1)] int round)
        => Assert.That(Pulls(strat).Select(p => p.ClosestToHer(MainTank, StrikesEnd[round], StrikesEnd[round] + 5f)), Has.All.GreaterThan(2.9f));

    // Real parties take about four seconds from the first to the last.
    [Test]
    public void TheyDontAllLeaveAkhMornAtOnce([ValueSource(nameof(Strats))] int strat, [Values(0, 1, 2)] int round)
    {
        var after = AkhMornLands[round];
        var apart = Pulls(strat).Select(p => PerRole.All.Select(r => p.LeavesAfter(r, after)).Order().ToList()).Select(left => left[^1] - left[0]).Order().ToList();
        Assert.That(apart[apart.Count / 2], Is.GreaterThan(2.9f));
    }

    [Test]
    public void AfterAkhMornTheyStayOnTheSideTheyStackedOn([ValueSource(nameof(Strats))] int strat, [Values(0, 1, 2)] int round)
    {
        var time = AkhMornLands[round] + (round == 2 ? 12f : 5.8f);
        var there = Pulls(strat).SelectMany(p => BehindHer.Except(Melee).Select(r => Vector3.Dot(p.At(r, time), p.SafeSpots[round]) > 0f)).ToList();
        Assert.That(there.Count(on => on), Is.GreaterThan(there.Count * 0.9f));
        Assert.That(Pulls(strat).Average(p => p.SpreadAt(time)), Is.InRange(2.3f, 4.2f), "yalms from the party's middle");
    }

    [Test]
    public void TheMeleeMoveAboutWhileTheyWaitForTheBoxAndTheTanksStand([ValueSource(nameof(Strats))] int strat)
    {
        Assert.That(Pulls(strat).Average(p => Melee.Average(r => p.WalksIn(r, 97.4f, 122f))), Is.InRange(2f, 4.5f));
        Assert.That(Pulls(strat).Select(p => p.WalksIn(MainTank, 97.4f, 122f)), Has.All.Zero);
    }
}
