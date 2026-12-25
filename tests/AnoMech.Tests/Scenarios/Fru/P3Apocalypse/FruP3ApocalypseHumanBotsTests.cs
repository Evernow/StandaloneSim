using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P3Apocalypse.FruP3ApocalypseState;

namespace AnoMech.Tests;

// The bots go where real players go, when they go. The expected places and moments are medians over real pulls.
public class FruP3ApocalypseHumanBotsTests
{
    private const int Pulls = 24;
    private const float SpiritTakerHits = 24.8f, EruptionHits = 36f, DanceHits = 44f, Throws = 46.8f;

    private sealed record Seat(PartyRole Role, int Pull, bool Swaps, bool AtTheWall, Func<float, Vector2> At, Func<float, float> LeavesAfter)
    {
        public bool Baits => Role == OffTank;
    }

    private sealed record Played(List<Seat> Seats, List<Vector2> Landings);

    private static readonly Dictionary<int, Played> played = [];

    private static IEnumerable<TestCaseData> Strats()
        => new FruP3ApocalypseScenario().AiStrats.Select((ai, index) => new TestCaseData(index).SetArgDisplayNames(ai.Name));

    private static Played Play(int strat)
    {
        if (played.TryGetValue(strat, out var known)) return known;
        var all = new Played([], []);
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector2>()));
            var (landing, pull) = (default(Vector2), seed);
            FruP3ApocalypseState? state = null;
            var run = ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), strat, 5000 + seed, new ScenarioRunOptions
            {
                PlayerRole = (PartyRole)(seed % 8), WriteArtifactsOnFailure = false,
                Probe = p =>
                {
                    state = ((FruP3ApocalypseScenario)p.Game.ActiveScenario!).LastState;
                    times.Add(p.Time);
                    foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position is { } where ? new(where.X, where.Z) : default);
                    if (p.Crossed(Throws)) landing = Oracle(p);
                },
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
            all.Landings.Add(landing);
            int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
            foreach (var role in PerRole.All)
            {
                var walk = at[role];
                all.Seats.Add(new Seat(role, pull - 1, Swaps(state!, role), walk[Frame(EruptionHits)].Length() > 15f, time => walk[Frame(time)], time =>
                {
                    var gone = walk.FindIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 0.1f);
                    return gone < 0 ? times[^1] : times[gone];
                }));
            }
        }
        return played[strat] = all;
    }

    private static Vector2 Oracle(ScenarioProbe p)
        => p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == FruConstants.BNpcBaseId.OracleP3).Position is var at ? new(at.X, at.Z) : default;

    // The first of two in the same half with the same water.
    private static bool Swaps(FruP3ApocalypseState state, PartyRole role)
        => PerRole.All.Any(r => r > role && r.IsDps() == role.IsDps() && state.WaterDuration(r) == state.WaterDuration(role));

    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
    private static float Moves(Seat seat, float from, float to) => Vector2.Distance(seat.At(from), seat.At(to));
    private static Vector2 Turned(Vector2 v) => new(-v.Y, v.X);

    [TestCaseSource(nameof(Strats))]
    public void TheyWaitWithTheirGroupAndTheOnesWhoSwapGoSoonAfterTheTimersShow(int strat)
    {
        var seats = Play(strat).Seats;
        Assert.That(Median(seats.Select(s => s.At(12f).Length())), Is.EqualTo(7.5f).Within(0.7f));
        Assert.That(seats.Select(s => Moves(s, 10f, WaterAppliedAt)), Has.All.LessThan(0.05f));
        var swapping = seats.Where(s => s.Swaps).Select(s => s.LeavesAfter(WaterAppliedAt)).ToList();
        Assert.That(swapping, Has.Count.GreaterThan(20).And.All.GreaterThan(WaterAppliedAt + 0.8f));
        Assert.That(Median(swapping), Is.EqualTo(14.9f).Within(0.5f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyAreInTheirFirstStackWellBeforeItGoesOff(int strat)
    {
        foreach (var pull in Play(strat).Seats.GroupBy(s => s.Pull))
            foreach (var group in pull.GroupBy(s => Vector2.Dot(s.At(WaterAt(1)), pull.First().At(WaterAt(1))) > 0f))
            {
                Assert.That(group.Count(), Is.EqualTo(4));
                var middle = group.Aggregate(Vector2.Zero, (sum, s) => sum + s.At(WaterAt(1))) / 4f;
                Assert.That(middle.Length(), Is.EqualTo(7.2f).Within(1.2f));
                Assert.That(group.Select(s => Vector2.Distance(s.At(21.8f), middle)), Has.All.LessThan(2.8f));
                Assert.That(group.Select(s => Moves(s, 21.8f, WaterAt(1))), Has.All.LessThan(0.05f));
            }
    }

    [TestCaseSource(nameof(Strats))]
    public void TheySpreadForSpiritTakerOnceTheStackHasGoneOff(int strat)
    {
        var seats = Play(strat).Seats;
        Assert.That(Median(seats.Select(s => s.LeavesAfter(WaterAt(1)))), Is.EqualTo(23.7f).Within(0.25f));
        foreach (var seat in seats)
            Assert.That(seats.Where(s => s.Pull == seat.Pull && s != seat).Min(s => Vector2.Distance(s.At(SpiritTakerHits), seat.At(SpiritTakerHits))), Is.GreaterThan(5.5f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyAreOutOnTheSafeLineSecondsBeforeTheExplosionsStart(int strat)
    {
        var seats = Play(strat).Seats;
        Assert.That(seats.Select(s => Moves(s, 32.9f, EruptionHits)), Has.All.LessThan(0.05f));
        Assert.That(seats.Count(s => Moves(s, 31.5f, EruptionHits) < 0.35f), Is.GreaterThan(seats.Count * 2 / 3));
        Assert.That(seats.Where(s => s.AtTheWall).Select(s => s.At(EruptionHits).Length()), Has.All.EqualTo(19f).Within(0.5f));
        Assert.That(seats.Where(s => !s.AtTheWall).Select(s => s.At(EruptionHits).Length()), Has.All.EqualTo(10.2f).Within(0.5f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyGoBackInOnceDarkEruptionHasGoneOff(int strat)
    {
        var seats = Play(strat).Seats;
        Assert.That(seats.Select(s => s.LeavesAfter(35f)), Has.All.InRange(EruptionHits, 37f));
        Assert.That(seats.Select(s => s.At(40.6f).Length()), Has.All.EqualTo(3.7f).Within(0.7f));
        Assert.That(seats.Select(s => Moves(s, 40.6f, WaterAt(2))), Has.All.LessThan(0.05f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheTankIsStillRunningOutAsTheDanceHitsAndTheRestKeepClose(int strat)
    {
        var seats = Play(strat).Seats;
        Assert.That(Median(seats.Where(s => s.Baits).Select(s => s.At(DanceHits).Length())), Is.EqualTo(14f).Within(1f));
        Assert.That(seats.Where(s => s.Baits).Select(s => s.At(DanceLandsAt).Length()), Has.All.EqualTo(17.9f).Within(0.8f));
        Assert.That(seats.Where(s => !s.Baits).Select(s => s.At(DanceHits).Length()), Has.All.LessThan(4.5f));
    }

    // She comes down 7.5 yalms short of where the tank has got to by then, not of where the dance hit.
    [TestCaseSource(nameof(Strats))]
    public void OracleLandsShortOfWhereTheTankHasGotTo(int strat)
    {
        var (seats, landings) = Play(strat);
        foreach (var tank in seats.Where(s => s.Baits))
            Assert.That(Vector2.Distance(tank.At(DanceLandsAt), landings[tank.Pull]), Is.EqualTo(7.5f).Within(0.15f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyAreThrownFromAFewStepsInFrontOfHer(int strat)
    {
        var (seats, landings) = Play(strat);
        foreach (var seat in seats)
        {
            var from = seat.At(Throws - 0.05f) - landings[seat.Pull];
            Assert.That(Vector2.Dot(from, Vector2.Normalize(-landings[seat.Pull])), Is.InRange(0.3f, 9f), "on the far side of her, or not there yet");
        }
        Assert.That(Median(seats.Select(s => Vector2.Distance(s.At(47.5f), landings[s.Pull]))), Is.EqualTo(4f).Within(0.8f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyStackForTheLastWaterEitherSideOfTheMiddle(int strat)
    {
        var (seats, landings) = Play(strat);
        foreach (var seat in seats)
        {
            var toward = Vector2.Normalize(landings[seat.Pull]);
            var at = seat.At(WaterAt(3));
            Assert.That(MathF.Abs(Vector2.Dot(at, Turned(toward))), Is.EqualTo(5.3f).Within(1.3f));
            Assert.That(Vector2.Dot(at, toward), Is.EqualTo(1.9f).Within(1.6f));
        }
        Assert.That(seats.Count(s => Moves(s, WaterAt(3) - 0.3f, WaterAt(3)) < 0.05f), Is.GreaterThan(seats.Count * 3 / 4));
    }

    // Each of these is dealt before the pull, and nobody can see it until later.
    private static readonly TestCaseData[] Secrets =
    [
        new TestCaseData(WaterAppliedAt, (Action<FruP3ApocalypseStateOverrides>)(o => o.WaterDurations = [3, 0, 0, 1, 2, 2, 1, 3])).SetName("NoBotKnowsTheWatersBeforeTheyShow"),
        new TestCaseData(LightBeatAt(0), (Action<FruP3ApocalypseStateOverrides>)(o => o.Rotation = 2)).SetName("NoBotKnowsWhereTheLightsStartBeforeTheyShow"),
        new TestCaseData(LightBeatAt(0), (Action<FruP3ApocalypseStateOverrides>)(o => o.Clockwise = false)).SetName("NoBotKnowsWhichWayTheLightsGoBeforeTheyShow"),
        new TestCaseData(SpiritTakerHits, (Action<FruP3ApocalypseStateOverrides>)(o => o.SpiritTakerTarget = RegenHealer)).SetName("NoBotKnowsWhoSpiritTakerIsOn"),
    ];

    [TestCaseSource(nameof(Secrets))]
    public void NoBotKnowsBeforeItShows(float shows, Action<FruP3ApocalypseStateOverrides> other)
    {
        foreach (var strat in Strats().Select(s => (int)s.Arguments[0]!))
        {
            Dictionary<PartyRole, Vector3> At(Action<FruP3ApocalypseStateOverrides>? change)
            {
                var at = new Dictionary<PartyRole, Vector3>();
                ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), strat, 77, new ScenarioRunOptions
                {
                    WriteArtifactsOnFailure = false, StopAt = shows,
                    Overrides = o =>
                    {
                        var pins = (FruP3ApocalypseStateOverrides)o;
                        (pins.WaterDurations, pins.Rotation, pins.Clockwise, pins.SpiritTakerTarget) = ([1, 0, 2, 3, 1, 2, 3, 0], 0, true, MeleeDpsA);
                        change?.Invoke(pins);
                    },
                    Probe = p => { foreach (var r in PerRole.All) at[r] = p.Member(r)!.Position; },
                });
                return at;
            }

            var (one, another) = (At(null), At(other));
            Assert.That(PerRole.All.Select(r => Vector3.Distance(one[r], another[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }

    // A person who spreads to somebody else's place: whoever's it was goes where there's room.
    [TestCaseSource(nameof(Strats))]
    public void ABotWhosePlaceIsTakenForSpiritTakerFindsRoom(int strat)
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var places = CleanPull.At(typeof(FruP3ApocalypseScenario), strat, seed, MainTank, null, SpiritTakerHits + 0.5f)[0];
            var taken = places[OffTank];
            Vector3 person = default;
            var others = new List<(PartyRole Role, Vector3 At)>();
            ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), strat, seed, new ScenarioRunOptions
            {
                PlayerRole = MainTank, WriteArtifactsOnFailure = false, StopAt = SpiritTakerHits + 0.02f, Takeovers = [new Takeover(WaterAt(1) + 0.1f, new(taken.X, taken.Y))],
                Probe = p =>
                {
                    if (!p.Crossed(SpiritTakerHits)) return;
                    person = p.Member(MainTank)!.Position;
                    others.AddRange(PerRole.All.Where(r => r != MainTank).Select(r => (r, p.Member(r)!.Position)));
                },
            });
            Assert.That(others.Where(o => Vector3.Distance(o.At, person) < 5.5f), Is.Empty, $"seed {seed}: too close to the person at {person}");
        }
    }
}
