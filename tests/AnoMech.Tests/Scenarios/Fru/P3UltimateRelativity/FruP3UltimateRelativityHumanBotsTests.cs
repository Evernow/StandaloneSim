using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P3UltimateRelativity.FruP3UltimateRelativityState;

namespace AnoMech.Tests;

// The bots go where real players go, when they go. The expected places and moments are medians over real pulls.
public class FruP3UltimateRelativityHumanBotsTests
{
    private const int Pulls = 24;
    private const int Mana = 1;
    private const float TethersAppear = 15f, ShellCrusherHits = 59.2f;

    // Out: yalms from the middle toward their own hourglass. Aside: past it on the side its laser is baited from.
    private sealed record Seat(PartyRole Role, RelativityDebuff Debuff, bool Eruption, bool HasFire, Func<float, Vector2> At, Func<float, float> Out, Func<float, float> Aside, Func<float, float> LeavesAfter)
    {
        public int FireWave => FruP3UltimateRelativityState.FireWave(Debuff);
        // Long fires take the first lasers, short ones the second and medium ones the last.
        public int LaserWave => (FireWave + 1) % 3;
    }

    private static readonly Dictionary<int, List<Seat>> played = [];

    private static IEnumerable<TestCaseData> Strats()
        => new FruP3UltimateRelativityScenario().AiStrats.Select((ai, index) => new TestCaseData(index).SetArgDisplayNames(ai.Name));

    private static IEnumerable<TestCaseData> StratsAndWaves()
        => new FruP3UltimateRelativityScenario().AiStrats.SelectMany((ai, index) => Enumerable.Range(0, 3).Select(wave => new TestCaseData(index, wave).SetArgDisplayNames(ai.Name, $"{wave + 1}")));

    private static List<Seat> Play(int strat)
    {
        if (played.TryGetValue(strat, out var known)) return known;
        var seats = new List<Seat>();
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector2>()));
            FruP3UltimateRelativityState? state = null;
            var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), strat, 5000 + seed, new ScenarioRunOptions
            {
                PlayerRole = (PartyRole)(seed % 8), WriteArtifactsOnFailure = false,
                Probe = p =>
                {
                    state ??= ((FruP3UltimateRelativityScenario)p.Game.ActiveScenario!).LastState;
                    times.Add(p.Time);
                    foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position is { } where ? new(where.X, where.Z) : default);
                },
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
            int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
            foreach (var role in PerRole.All)
            {
                var walk = at[role];
                var laserWave = (FireWave(state!.Debuff(role)) + 1) % 3;
                var clock = Enumerable.Range(0, 8).MaxBy(c => Vector2.Dot(walk[Frame(LaserHitAt(laserWave, 0))], Toward(state, c)));
                var toward = Toward(state, clock);
                var aside = new Vector2(-toward.Y, toward.X) * (state.Clockwise(clock) ? -1f : 1f);
                seats.Add(new Seat(role, state.Debuff(role), state.DarkEruption(role), role != state.IceHolder, time => walk[Frame(time)],
                    time => Vector2.Dot(walk[Frame(time)], toward), time => Vector2.Dot(walk[Frame(time)], aside), time =>
                    {
                        var gone = walk.FindIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 0.1f);
                        return gone < 0 ? times[^1] : times[gone];
                    }));
            }
        }
        return FruP3UltimateRelativityHumanBotsTests.played[strat] = seats;
    }

    private static Vector2 Toward(FruP3UltimateRelativityState state, int clock) => new(state.Direction(clock).X, state.Direction(clock).Z);
    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
    private static float Moves(Seat seat, float from, float to) => Vector2.Distance(seat.At(from), seat.At(to));

    [TestCaseSource(nameof(Strats))]
    public void TheyStandAroundLooselyThenCloseUpInTheMiddle(int strat)
    {
        Assert.That(Median(Play(strat).Select(s => s.At(10f).Length())), Is.EqualTo(2.8f).Within(0.5f));
        var waiting = Play(strat).Where(s => s.FireWave != 0 || !s.HasFire).Select(s => s.At(21f).Length()).ToList();
        Assert.That(waiting, Has.All.LessThan(1.1f));
        Assert.That(Median(waiting), Is.EqualTo(0.5f).Within(0.15f));
    }

    [TestCaseSource(nameof(StratsAndWaves))]
    public void TheyTakeTheirFireNearlyToTheWallAndArentStillRunning(int strat, int wave)
    {
        var fires = Play(strat).Where(s => s.HasFire && s.FireWave == wave).ToList();
        Assert.That(Median(fires.Select(s => s.Out(FireAt(wave)))), Is.EqualTo(16.4f).Within(0.6f));
        Assert.That(fires.Select(s => s.Out(FireAt(wave))), Has.All.GreaterThan(14f));
        Assert.That(fires.Select(s => Moves(s, FireAt(wave) - 0.25f, FireAt(wave))), Has.All.LessThan(0.35f));
        var (leavesAfter, leaves) = wave switch { 0 => (15.9f, 16.9f), 1 => (ReturnAt(true), 29.7f), _ => (ReturnAt(false), 39.6f) };
        var left = fires.Where(s => Moves(s, leavesAfter, leavesAfter + 0.1f) < 0.05f).Select(s => s.LeavesAfter(leavesAfter)).ToList();
        Assert.That(Median(left), Is.EqualTo(leaves).Within(0.6f));
    }

    [TestCaseSource(nameof(StratsAndWaves))]
    public void TheyBaitTheirLaserFromBesideTheHourglassInGoodTime(int strat, int wave)
    {
        var baits = Play(strat).Where(s => s.LaserWave == wave).ToList();
        var hits = LaserHitAt(wave, 0);
        Assert.That(baits.Select(s => s.Out(hits)), Has.All.EqualTo(9.8f).Within(0.6f));
        Assert.That(baits.Select(s => s.Aside(hits)), Has.All.EqualTo(1.6f).Within(0.6f));
        Assert.That(baits.Select(s => Moves(s, hits - 0.3f, hits)), Has.All.LessThan(0.35f));
        Assert.That(Median(baits.Select(s => s.LeavesAfter(wave switch { 0 => 23.5f, 1 => 33.5f, _ => 43.5f }))), Is.EqualTo(wave switch { 0 => 24.9f, 1 => 34.9f, _ => 45.1f }).Within(0.4f));
        Assert.That(baits.Select(s => s.LeavesAfter(hits)), Has.All.GreaterThan(hits + 0.6f), "gone before the laser has hit");
    }

    [TestCaseSource(nameof(Strats))]
    public void TheirReturnIsWhereRealPlayersSetTheirs(int strat)
    {
        foreach (var seat in Play(strat))
        {
            var sets = ReturnAt(seat.FireWave < 2);
            Assert.That(seat.Out(sets), Is.EqualTo(!seat.Eruption ? 1.55f : seat.Role.IsDps() ? 9f : 8.6f).Within(0.6f));
            Assert.That(Moves(seat, sets - 0.4f, sets), Is.LessThan(0.35f), "still on the way as their Return is set");
        }
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyGoBackToTheMiddleOnceTheStunEnds(int strat)
    {
        Assert.That(Play(strat).Select(s => Moves(s, 54.5f, StunEndAt)), Has.All.LessThan(0.05f));
        Assert.That(Median(Play(strat).Where(s => s.Eruption).Select(s => s.LeavesAfter(StunEndAt))), Is.EqualTo(56.6f).Within(0.35f));
        Assert.That(Play(strat).Select(s => s.At(ShellCrusherHits).Length()), Has.All.LessThan(1f));
    }

    // Nobody has a sign until they press their macro, and goes nowhere before that.
    [Test]
    public void NoOneGoesToAnHourglassBeforeTheirSignIsUp()
    {
        var early = new List<string>();
        for (var seed = 1; seed <= 12; seed++)
            ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), Mana, 6000 + seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false, StopAt = 19f,
                Probe = p =>
                {
                    if (p.Time < 15.5f) return;
                    foreach (var role in PerRole.All)
                        if (p.Member(role) is { } member && p.World.Party.SignOn(member) is null && new Vector2(member.Position.X, member.Position.Z).Length() > 4.5f)
                            early.Add($"seed {seed}: {role} at {p.Time:F1}");
                },
            });
        Assert.That(early, Is.Empty);
    }

    // Each of these is dealt before the pull, and nobody can see it until later.
    private static readonly TestCaseData[] Secrets =
    [
        new TestCaseData(AssignAt, (Action<FruP3UltimateRelativityStateOverrides>)(o => o.Debuffs = Deal(shifted: true))).SetName("NoBotKnowsTheDebuffsBeforeTheyShow"),
        new TestCaseData(TethersAppear, (Action<FruP3UltimateRelativityStateOverrides>)(o => o.North = 3)).SetName("NoBotKnowsWhichHourglassIsWhichBeforeTheTethers"),
        new TestCaseData(LaserStartAt(0), (Action<FruP3UltimateRelativityStateOverrides>)(o => o.ClockwiseMask = Arrows(0))).SetName("NoBotKnowsTheFirstArrowsBeforeTheyShow"),
        new TestCaseData(LaserStartAt(1), (Action<FruP3UltimateRelativityStateOverrides>)(o => o.ClockwiseMask = Arrows(1))).SetName("NoBotKnowsTheSecondArrowsBeforeTheyShow"),
        new TestCaseData(LaserStartAt(2), (Action<FruP3UltimateRelativityStateOverrides>)(o => o.ClockwiseMask = Arrows(2))).SetName("NoBotKnowsTheLastArrowsBeforeTheyShow"),
    ];

    private static int Arrows(int wave) => Enumerable.Range(0, 8).Where(clock => Wave(clock) == wave).Sum(clock => 1 << clock);

    private static Dictionary<PartyRole, RelativityDebuff> Deal(bool shifted)
    {
        RelativityDebuff[] supports = [RelativityDebuff.ShortSupport, RelativityDebuff.MediumSupport, RelativityDebuff.LongSupport, RelativityDebuff.LongSupport];
        RelativityDebuff[] dps = [RelativityDebuff.ShortDps, RelativityDebuff.ShortDps, RelativityDebuff.MediumDps, RelativityDebuff.LongDps];
        return PerRole.All.ToDictionary(r => r, r => (r.IsDps() ? dps : supports)[((int)r + (shifted ? 2 : 0)) % 4]);
    }

    [TestCaseSource(nameof(Secrets))]
    public void NoBotKnowsBeforeItShows(float shows, Action<FruP3UltimateRelativityStateOverrides> other)
    {
        foreach (var strat in Strats().Select(s => (int)s.Arguments[0]!))
        {
            Dictionary<PartyRole, Vector3> At(Action<FruP3UltimateRelativityStateOverrides>? change)
            {
                var at = new Dictionary<PartyRole, Vector3>();
                ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), strat, 77, new ScenarioRunOptions
                {
                    WriteArtifactsOnFailure = false, StopAt = shows,
                    Overrides = o =>
                    {
                        var pins = (FruP3UltimateRelativityStateOverrides)o;
                        (pins.Debuffs, pins.North, pins.ClockwiseMask) = (Deal(shifted: false), 0, 0);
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
}
