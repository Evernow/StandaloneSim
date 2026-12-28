using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// The bots go where real players go, when they go. The expected places and moments are medians over real pulls.
public class FruP5ParadiseRegainedHumanBotsTests
{
    private const int Pulls = 24, Rounds = 4;
    private const float FirstTether = 16.5f, SecondWing = 19.4f, SecondTether = 20.2f, WingsNamed = 8.3f;

    // At is turned back so that the first tower is south.
    private sealed record Seat(PartyRole Role, int Pull, bool DarkFirst, int? Tower, int Baits, bool StartsWest, Func<float, Vector2> At, Func<float, Vector2> OnTheFloor, Func<float, float> LeavesAfter)
    {
        public bool IsTank => Role is MainTank or OffTank;
    }

    private static readonly Dictionary<int, List<Seat>> played = [];
    private static readonly Vector2 FirstTower = new(0f, 7f);

    private static IEnumerable<TestCaseData> Strats()
        => new FruP5PandoraScenario().AiStrats.Select((ai, index) => new TestCaseData(index).SetArgDisplayNames(ai.Name));

    private static bool IsMana(int strat) => ParadiseStrat(strat) is FruP5ParadiseRegainedJpAi;

    private static List<Seat> Play(int strat)
    {
        if (played.TryGetValue(strat, out var known)) return known;
        var all = new List<Seat>();
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector2>()));
            FruP5ParadiseRegainedState? state = null;
            var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, 5000 + seed, new ScenarioRunOptions
            {
                Overrides = ParadiseRegained(),
                PlayerRole = (PartyRole)(seed % 8), WriteArtifactsOnFailure = false,
                Probe = p =>
                {
                    state = ((FruP5PandoraScenario)p.Game.ActiveScenario!).LastState!.ParadisesRegained[0];
                    times.Add(p.Time);
                    foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position is { } where ? new(where.X, where.Z) : default);
                },
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
            var back = Matrix3x2.CreateRotation(-state!.Rotation * 2f * MathF.PI / 3f);
            var towers = Enumerable.Range(0, 3).Select(t => new Vector2(state.TowerPosition(t).X, state.TowerPosition(t).Z)).ToList();
            int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
            foreach (var role in PerRole.All)
            {
                var walk = at[role];
                var tower = towers.FindIndex(t => Vector2.Distance(walk[Frame(TowerHitAt(towers.IndexOf(t)) - 0.1f)], t) <= TowerRadius);
                all.Add(new Seat(role, seed, state.DarkFirst, tower < 0 ? null : tower, role switch { MainTank or OffTank => 0, MeleeDpsA or MeleeDpsB => 1, PhysRangedDps or CasterDps => 2, _ => 3 },
                    role is MainTank or RegenHealer or MeleeDpsA or PhysRangedDps, time => Vector2.Transform(walk[Frame(time)], back), time => walk[Frame(time)], time =>
                    {
                        var gone = walk.FindIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 0.1f);
                        return gone < 0 ? times[^1] : times[gone];
                    }));
            }
        }
        return played[strat] = all;
    }

    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
    private static float Moves(Seat seat, float from, float to) => Vector2.Distance(seat.At(from), seat.At(to));

    private static void Around(IEnumerable<Seat> seats, float time, Vector2 expected, float within)
        => Assert.That(seats.Select(s => Vector2.Distance(s.At(time), expected)), Is.Not.Empty.And.All.LessThan(within), $"at {time}, around {expected}");

    // Nobody but its own two ever stands in the first tower once the others have their places.
    [TestCaseSource(nameof(Strats))]
    public void OnlyTheHealersWaitInTheFirstTower(int strat)
    {
        foreach (var seat in Play(strat))
            for (var time = IsMana(strat) ? 13.4f : 12.5f; time < TowerHitAt(0); time += 0.25f)
                Assert.That(Vector2.Distance(seat.At(time), FirstTower) <= TowerRadius, Is.EqualTo(seat.Role is RegenHealer or ShieldHealer), $"{seat.Role} at {time}");
        foreach (var pull in Play(strat).GroupBy(s => s.Pull))
            for (var time = 6f; time < TowerHitAt(0); time += 0.25f)
                Assert.That(pull.Count(s => Vector2.Distance(s.At(time), FirstTower) <= TowerRadius), Is.LessThan(8), $"everyone at {time}");
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyStandInTheirPlacesSecondsBeforeTheFirstWing(int strat)
    {
        var seats = Play(strat);
        Assert.That(seats.Select(s => Moves(s, 15.5f, FirstTether - 0.1f)), Has.All.LessThan(0.05f));
        Assert.That(seats.Count(s => Moves(s, 13.4f, FirstTether) < 1.5f), Is.GreaterThan(seats.Count * 3 / 4));
        Assert.That(seats.Where(s => s.Role is RegenHealer or ShieldHealer).Select(s => Moves(s, 12.6f, FirstTether)), Has.All.LessThan(0.5f));
    }

    [TestCaseSource(nameof(Strats))]
    public void EachWaitsForTheFirstWingWhereTheirSeatDoes(int strat)
    {
        foreach (var dark in new[] { true, false })
        {
            var (seats, side) = (Play(strat).Where(s => s.DarkFirst == dark).ToList(), dark ? -1f : 1f);
            IEnumerable<Seat> Of(params PartyRole[] roles) => seats.Where(s => roles.Contains(s.Role));
            if (IsMana(strat))
            {
                Around(Of(MainTank), FirstTether, new(0f, -6.9f), 0.8f);
                Around(Of(OffTank), FirstTether, dark ? new(-1.9f, 1.2f) : new(14f, 8.2f), dark ? 0.8f : 1.7f);
                Around(Of(RegenHealer, ShieldHealer), FirstTether, new(side * 1.8f, 7.2f), 0.9f);
                Around(Of(MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps), FirstTether, new(side * 6.9f, -1.5f), 1.2f);
            }
            else
            {
                Around(Of(MainTank), FirstTether, new(side * 6.1f, -3.6f), 0.8f);
                Around(Of(OffTank), FirstTether, dark ? new(-0.1f, 1.3f) : new(10.5f, 7.7f), dark ? 0.8f : 1.5f);
                Around(Of(RegenHealer, ShieldHealer), FirstTether, new(0f, dark ? 8f : 6.1f), 1.2f);
                Around(Of(MeleeDpsA, PhysRangedDps), FirstTether, dark ? new(-4f, 6.9f) : new(-3.4f, 4.9f), 1.3f);
                Around(Of(MeleeDpsB, CasterDps), FirstTether, dark ? new(3.9f, 6.8f) : new(2.7f, 3.8f), 1.3f);
            }
        }
    }

    // Real players only just make the second wing too.
    [TestCaseSource(nameof(Strats))]
    public void TheyLeaveOnceTheFirstWingHasHitAndJustMakeTheSecond(int strat)
    {
        var seats = Play(strat);
        Assert.That(seats.Select(s => s.LeavesAfter(15.5f)), Has.All.InRange(16.4f, 18.4f));
        Assert.That(Median(seats.Select(s => s.LeavesAfter(15.5f))), Is.EqualTo(17f).Within(0.25f));
        Assert.That(seats.Where(s => s.Role != MainTank).Select(s => Moves(s, SecondWing, SecondTether)), Has.All.LessThan(1.2f));
        Assert.That(seats.Where(s => s.Tower is 1 or 2).Select(s => Vector2.Distance(s.At(SecondTether), new(MathF.CopySign(4.9f, s.At(SecondTether).X), -4.8f))), Has.All.LessThan(1.2f));
        Around(seats.Where(s => s.Role == MainTank && s.DarkFirst), SecondTether, new(-0.5f, -16.2f), 2.5f);
        Around(seats.Where(s => s.Role == MainTank && !s.DarkFirst), SecondTether, new(0f, -1.2f), 0.7f);
    }

    [TestCaseSource(nameof(Strats))]
    public void TheTanksWaitNorthUntilTheLinesComeAndTheRestDriftToTheirCorners(int strat)
    {
        var seats = Play(strat);
        Assert.That(seats.Where(s => s.IsTank).Select(s => Vector2.Distance(s.OnTheFloor(29f), new(0f, -5.3f))), Has.All.LessThan(2f));
        Assert.That(Median(seats.Where(s => s.IsTank).Select(s => s.LeavesAfter(29f))), Is.EqualTo(31.8f).Within(0.6f));
        Assert.That(Median(seats.Where(s => !s.IsTank).Select(s => s.LeavesAfter(23f))), Is.EqualTo(25.6f).Within(0.7f));
        Assert.That(seats.Select(s => Vector2.Distance(s.OnTheFloor(35f), s.OnTheFloor(LinesAt(0)))), Has.All.LessThan(0.05f));
    }

    [TestCaseSource(nameof(Strats))]
    public void WhoeverIsInFrontStandsWellAheadOfTheThreeBehind(int strat)
    {
        foreach (var seat in Play(strat))
            for (var round = 0; round < Rounds; round++)
            {
                var at = seat.OnTheFloor(LinesAt(round) - 0.1f);
                Assert.That(MathF.Atan2(MathF.Abs(at.X), at.Y) * 180f / MathF.PI, Is.EqualTo(44f).Within(3.6f), $"{seat.Role}, pair {round + 1}, at {at}");
                Assert.That(at.Length(), Is.EqualTo(seat.Baits == round ? 5.8f : 7.8f).Within(seat.Baits == round ? 0.4f : 0.7f), $"{seat.Role}, pair {round + 1}");
                Assert.That(at.X < 0f, Is.EqualTo(seat.StartsWest == seat.Baits >= round), $"{seat.Role}, pair {round + 1}");
            }
    }

    [TestCaseSource(nameof(Strats))]
    public void NobodyStandsOnTopOfSomeoneElseForTheLines(int strat)
    {
        foreach (var pull in Play(strat).GroupBy(s => s.Pull))
            for (var round = 0; round < Rounds; round++)
            {
                var spots = pull.Select(s => s.OnTheFloor(LinesAt(round) - 0.1f)).ToList();
                Assert.That(spots.Select(at => spots.Where(other => other != at).Min(other => Vector2.Distance(at, other))), Has.All.InRange(0.45f, 1.9f), $"pair {round + 1}");
            }
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyStepIntoTheGapASecondAfterTheLinesAndOutAgainAfterTheEcho(int strat)
    {
        var seats = Play(strat);
        for (var round = 0; round < Rounds; round++)
        {
            var (lines, echo) = (LinesAt(round), EchoAt(round));
            Assert.That(seats.Select(s => s.LeavesAfter(lines)), Has.All.GreaterThan(lines + 0.9f));
            Assert.That(Median(seats.Select(s => s.LeavesAfter(lines))), Is.EqualTo(lines + 1.25f).Within(0.2f));
            Assert.That(Median(seats.Select(s => s.OnTheFloor(echo).Length())), Is.EqualTo(8.8f).Within(0.6f));
            // Whoever has her mostly goes round her side after the last pair, back to her front.
            var gap = seats.Where(s => round + 1 < Rounds || !s.Role.IsTank()).ToList();
            Assert.That(gap.Select(s => MathF.Abs(MathF.Atan2(s.OnTheFloor(echo).X, s.OnTheFloor(echo).Y)) * 180f / MathF.PI), Has.All.LessThan(20f));
            if (round + 1 < Rounds) Assert.That(Median(seats.Select(s => s.LeavesAfter(echo))), Is.EqualTo(echo + 0.8f).Within(0.25f));
        }
    }

    // Each of these is dealt before the pull, and nobody can see it until later.
    private static readonly TestCaseData[] Secrets =
    [
        new TestCaseData(TowerShowAt(0), (Action<FruP5ParadiseRegainedStateOverrides>)(o => o.Rotation = 1)).SetName("NoBotKnowsWhereTheFirstTowerIsBeforeItShows"),
        new TestCaseData(WingsNamed, (Action<FruP5ParadiseRegainedStateOverrides>)(o => o.DarkFirst = false)).SetName("NoBotKnowsWhichWingIsFirstBeforeSheCastsIt"),
        new TestCaseData(TowerShowAt(1), (Action<FruP5ParadiseRegainedStateOverrides>)(o => o.EastSecond = false)).SetName("NoBotKnowsWhereTheSecondTowerIsBeforeItShows"),
    ];

    [TestCaseSource(nameof(Secrets))]
    public void NoBotKnowsBeforeItShows(float shows, Action<FruP5ParadiseRegainedStateOverrides> other)
    {
        foreach (var strat in Strats().Select(s => (int)s.Arguments[0]!))
        {
            Dictionary<PartyRole, Vector3> At(Action<FruP5ParadiseRegainedStateOverrides>? change)
            {
                var at = new Dictionary<PartyRole, Vector3>();
                ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, 77, new ScenarioRunOptions
                {
                    WriteArtifactsOnFailure = false, StopAt = shows,
                    Overrides = ParadiseRegained(o =>
                    {
                        (o.Rotation, o.DarkFirst, o.EastSecond) = (0, true, true);
                        change?.Invoke(o);
                    }),
                    Probe = p => { foreach (var r in PerRole.All) at[r] = p.Member(r)!.Position; },
                });
                return at;
            }

            var (one, another) = (At(null), At(other));
            Assert.That(PerRole.All.Select(r => Vector3.Distance(one[r], another[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }
}
