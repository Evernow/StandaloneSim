using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// The bots leave, wait and arrive when real players do, each at a moment of their own, and make do with
// whoever else is in the party. The expected moments are medians over real pulls.
public class FruP4CrystallizeTimeHumanBotsTests
{
    private const float SpiritTakerHits = 48.5f;
    private const float SpiritTakerReach = 5f;

    private readonly record struct Pattern(int Number)
    {
        public bool SlowNorthwest => Number % 2 == 0;
        public CrystallizeCorner Corner => (CrystallizeCorner)(Number / 2 % 4);
        public PartyRole Target => (PartyRole)(Number * 5 % 8);

        public Dictionary<PartyRole, CrystallizeDebuff> Debuffs
        {
            get
            {
                var deck = FruP4CrystallizeTimeState.Dealt.ToArray();
                new Random(Number).Shuffle(deck);
                return PerRole.All.ToDictionary(r => r, r => deck[(int)r]);
            }
        }

        public void Pin(object overrides)
        {
            var pins = (FruP4CrystallizeTimeStateOverrides)overrides;
            pins.Debuffs = Debuffs;
            pins.SlowNorthwest = SlowNorthwest;
            pins.Corner = Corner;
            pins.Quietus = [(PartyRole)(Number % 8), (PartyRole)((Number + 3) % 8), (PartyRole)((Number + 5) % 8)];
            pins.SpiritTakerTarget = Target;
        }

        public override string ToString() => $"pattern {Number} ({Corner}, slow {(SlowNorthwest ? "NW" : "NE")})";
    }

    private sealed class Walked
    {
        private readonly List<float> times = [];
        private readonly Dictionary<PartyRole, List<Vector3>> at = PerRole.All.ToDictionary(r => r, _ => new List<Vector3>());

        public List<Vector3> Puddles { get; private set; } = [];

        public void Add(ScenarioProbe p)
        {
            times.Add(p.Time);
            foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position ?? default);
            if (p.Crossed(36f)) Puddles = PuddlesOf(p.World);
        }

        public Vector3 At(PartyRole role, float time) => at[role][Frame(time)];

        public float FirstAfter(PartyRole role, float time, Func<Vector3, bool> reached)
        {
            for (var i = Frame(time); i < times.Count; i++)
                if (reached(at[role][i])) return times[i];
            return times[^1];
        }

        // When the stretch it is still in at that time began.
        public float InPlaceSince(PartyRole role, float time, float within)
        {
            var i = Frame(time);
            var spot = at[role][i];
            while (i > 0 && Vector3.Distance(at[role][i - 1], spot) <= within) i--;
            return times[i];
        }

        public float Nearest(PartyRole role, float time) => PerRole.All.Where(r => r != role).Min(r => Vector3.Distance(At(r, time), At(role, time)));

        private int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
    }

    private static Walked Walk(int strat, Pattern pattern, int seed, float until = 73f, Action<ScenarioProbe>? people = null, Action<FruP4CrystallizeTimeStateOverrides>? change = null)
    {
        var walked = new Walked();
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = (PartyRole)(pattern.Number % 8), StopAt = until,
            Overrides = o =>
            {
                pattern.Pin(o);
                change?.Invoke((FruP4CrystallizeTimeStateOverrides)o);
            },
            Probe = p =>
            {
                people?.Invoke(p);
                walked.Add(p);
            },
        });
        Assert.That(run.Passed, $"{pattern}: {run}");
        return walked;
    }

    private static readonly Dictionary<string, (float Typically, Func<CrystallizeDebuff, bool> Who, Func<Walked, PartyRole, float> When)> Moments = new()
    {
        ["Reds leave the middle"] = (16.2f, IsRed, (w, r) => w.FirstAfter(r, 13f, p => p.Length() > 6f)),
        ["Blues leave the middle"] = (16.9f, d => !IsRed(d), (w, r) => w.FirstAfter(r, 13f, p => p.Length() > 6f)),
        ["The three it throws line up on Dark Aero"] = (24.3f, d => !IsRed(d) && d != CrystallizeDebuff.BlueEruption, (w, r) => w.InPlaceSince(r, 25.7f, 1.5f)),
        ["Blues leave the Unholy Darkness stack"] = (31f, d => !IsRed(d), (w, r) => w.FirstAfter(r, 29.5f, p => Vector3.Distance(p, w.At(r, 29.5f)) > 3f)),
        ["Everyone comes in from the wall"] = (36f, _ => true, (w, r) => w.FirstAfter(r, 33f, p => MathF.Abs(p.Z) < 14f)),
        ["Everyone is where they set Return"] = (42.8f, _ => true, (w, r) => w.InPlaceSince(r, 44.7f, 2f)),
        ["Everyone leaves to spread"] = (46.1f, _ => true, (w, r) => w.FirstAfter(r, 44.8f, p => Vector3.Distance(p, w.At(r, 44.7f)) > 2f)),
        ["Everyone is in place for Akh Morn"] = (64.5f, _ => true, (w, r) => w.InPlaceSince(r, 68.5f, 2.5f)),
    };

    private static IEnumerable<string> MomentNames => Moments.Keys;

    private static bool IsRed(CrystallizeDebuff debuff) => debuff is CrystallizeDebuff.RedAero or CrystallizeDebuff.RedIce;

    [TestCaseSource(nameof(MomentNames))]
    public void BotsMoveWhenRealPlayersDoAndNotAllAtOnce(string moment)
    {
        var (typically, who, when) = Moments[moment];
        var moments = Runs.Value.SelectMany(run => PerRole.All.Where(r => who(run.Pattern.Debuffs[r])).Select(r => when(run.Walked, r))).Order().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(moments[moments.Count / 2], Is.EqualTo(typically).Within(0.6f), "typically");
            Assert.That(moments[moments.Count * 9 / 10] - moments[moments.Count / 10], Is.GreaterThan(0.7f), "from the early ones to the late ones");
        });
    }

    // Nobody in a group stands on top of anybody else, and a group is still a group.
    [TestCase(14f, 0.4f, 2f, TestName = "Before the mechanic")]
    [TestCase(29.5f, 0.4f, 1.6f, TestName = "In the Unholy Darkness stack")]
    [TestCase(33.5f, 0.3f, 1.6f, TestName = "At the wall")]
    [TestCase(37.5f, 1.2f, 4.5f, TestName = "Between the Tidal Lights")]
    [TestCase(48.4f, 7f, 12f, TestName = "At Spirit Taker")]
    public void BotsKeepTheDistanceRealPlayersDo(float at, float from, float to)
    {
        var nearest = Runs.Value.SelectMany(run => PerRole.All.Select(r => run.Walked.Nearest(r, at))).Order().ToList();
        Assert.That(nearest[nearest.Count / 2], Is.InRange(from, to));
    }

    private static readonly Lazy<List<(Pattern Pattern, Walked Walked)>> Runs = new(() =>
        Enumerable.Range(0, 24).Select(n => (new Pattern(n), Walk(n % 3, new Pattern(n), seed: 100 + n))).ToList());

    // Return is set wherever they are then, so nobody is still on the way.
    [Test]
    public void EveryBotStandsStillAsReturnIsSet()
        => Assert.Multiple(() =>
        {
            foreach (var (pattern, walked) in Runs.Value)
                foreach (var role in PerRole.All)
                    Assert.That(Vector3.Distance(walked.At(role, 44.4f), walked.At(role, 44.8f)), Is.LessThan(0.05f), $"{pattern}: {role}");
        });

    // In this pull Dark Aero throws whoever has Unholy Darkness off course, and at a run it goes off next to the Fragment of Fate.
    [Test]
    public void ABotThrownOffCourseTakesUnholyDarknessClearOfTheFragment()
    {
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 2, 799817371);
        Assert.That(run.Passed, run.ToString);
    }

    // Until a roll shows on screen, the bots do the same whatever it is.
    [TestCase("Debuffs", 11.8f)]
    [TestCase("Slow hourglasses", 15.1f)]
    [TestCase("First Tidal Light", 28f)]
    [TestCase("Second Tidal Light", 34.4f)]
    [TestCase("Quietus", 42.9f)]
    [TestCase("Spirit Taker", 48.5f)]
    public void NoBotKnowsARollBeforeItShows(string roll, float shows)
    {
        for (var n = 0; n < 12; n++)
        {
            var pattern = new Pattern(n * 5 + 1);
            var usual = Walk(n % 3, pattern, seed: 1 + n, until: shows);
            var changed = Walk(n % 3, pattern, seed: 1 + n, until: shows, change: pins => Turn(pins, roll, pattern));
            for (var time = 0.5f; time < shows - 0.05f; time += 0.25f)
                foreach (var role in PerRole.All)
                    Assert.That(changed.At(role, time), Is.EqualTo(usual.At(role, time)), $"strat {n % 3}, {pattern}: {role} at {time:F2} s");
        }
    }

    private static void Turn(FruP4CrystallizeTimeStateOverrides pins, string roll, Pattern pattern)
    {
        switch (roll)
        {
            case "Debuffs": pins.Debuffs = PerRole.All.ToDictionary(r => r, r => pattern.Debuffs[(PartyRole)(((int)r + 3) % 8)]); break;
            case "Slow hourglasses": pins.SlowNorthwest = !pattern.SlowNorthwest; break;
            case "First Tidal Light": pins.Corner = Mirrored(pattern.Corner, eastWest: true); break;
            case "Second Tidal Light": pins.Corner = Mirrored(pattern.Corner, eastWest: false); break;
            case "Quietus": pins.Quietus = pins.Quietus!.Select(r => (PartyRole)(((int)r + 1) % 8)).ToList(); break;
            case "Spirit Taker": pins.SpiritTakerTarget = (PartyRole)(((int)pattern.Target + 1) % 8); break;
        }
    }

    private static CrystallizeCorner Mirrored(CrystallizeCorner corner, bool eastWest) => (corner, eastWest) switch
    {
        (CrystallizeCorner.NW, true) or (CrystallizeCorner.SE, false) => CrystallizeCorner.NE,
        (CrystallizeCorner.NE, true) or (CrystallizeCorner.SW, false) => CrystallizeCorner.NW,
        (CrystallizeCorner.SW, true) or (CrystallizeCorner.NE, false) => CrystallizeCorner.SE,
        _ => CrystallizeCorner.SW,
    };

    [Test]
    public void TheBotsKnowWhenEachStripHits()
    {
        var hits = new List<float>();
        ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 47f,
            Probe = p =>
            {
                if (p.Crossed(46.5f)) hits = p.World.SimEvents.Recorder!.Pull.HitsOf(ActionId.TidalLightFirst, ActionId.TidalLightRest).Select(h => h.Time).Distinct().Order().ToList();
            },
        });
        var expected = new[] { false, true }.SelectMany(second => Enumerable.Range(0, 4).Select(step => FruP4CrystallizeTimeState.TidalLightHitsAt(second, step))).Order().ToList();
        Assert.That(hits, Has.Count.EqualTo(8));
        for (var i = 0; i < 8; i++) Assert.That(hits[i], Is.EqualTo(expected[i]).Within(0.04f), $"strip {i + 1}");
    }

    // People who walk the strat at their own pace, in one seat, in half of them, or in all but one.
    [Test]
    public void TheBotsClearWithAnyMixOfPeople([Values(0, 1, 2)] int strat, [Values(1, 4, 7)] int people)
    {
        for (var n = 0; n < 8; n++)
        {
            var pattern = new Pattern(n * 7 + people + strat);
            var order = PerRole.All.ToArray();
            new Random(n * 100 + people).Shuffle(order);
            var seats = order.Take(people).ToList();
            var theirs = Walk(strat, pattern, seed: 500 + n);
            Walk(strat, pattern, seed: 900 + n, people: p =>
            {
                foreach (var seat in seats) PlayByHand(p.Member(seat), theirs, seat, p.Time, PuddlesOf(p.World));
            });
        }
    }

    // Somebody goes to a place of their own for Spirit Taker, or thinks better of it on the way.
    [Test]
    public void BotsMakeRoomForSomebodyWhoSpreadsTheirOwnWay([Values(0, 1, 2)] int strat, [Values] bool changesTheirMind)
    {
        var crowded = new List<string>();
        for (var n = 0; n < 24; n++)
        {
            var random = new Random(n * 7 + strat);
            Vector2 Somewhere() => Vector2.Transform(new Vector2(16f * MathF.Sqrt((float)random.NextDouble()), 0f), Matrix3x2.CreateRotation(MathF.Tau * (float)random.NextDouble()));
            var person = (PartyRole)(n % 8);
            var (first, second, turnsAt, now) = (Somewhere(), Somewhere(), 45.8f + (float)random.NextDouble(), 0f);
            var walk = Astray.Walk(person, 45f, SpiritTakerHits, _ => changesTheirMind && now >= turnsAt ? second : first);
            var before = new Dictionary<PartyRole, Vector3>();
            var earlier = new Dictionary<PartyRole, Vector3>();
            ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat, 40 + n, new ScenarioRunOptions
            {
                PlayerRole = person, StopAt = SpiritTakerHits, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(44.5f, null)],
                Probe = p =>
                {
                    now = p.Time;
                    walk(p);
                    foreach (var role in PerRole.All)
                    {
                        if (p.Crossed(SpiritTakerHits - 0.9f)) earlier[role] = p.Member(role)!.Position;
                        before[role] = p.Member(role)!.Position;
                    }
                },
            });
            var stoodInTime = Vector3.Distance(before[person], earlier[person]) < 0.1f;
            foreach (var bot in PerRole.All.Where(r => r != person))
                foreach (var other in PerRole.All.Where(r => r != bot && (r != person || stoodInTime)))
                    if (Vector3.Distance(before[bot], before[other]) < SpiritTakerReach)
                        crowded.Add($"seed {40 + n}: {bot} is {Vector3.Distance(before[bot], before[other]):F1}y from {(other == person ? "the player" : other)}");
        }
        Assert.That(crowded, Is.Empty, () => string.Join(Environment.NewLine, crowded));
    }

    private static List<Vector3> PuddlesOf(SimWorld world)
        => world.SimEvents.Recorder?.Pull.HitsOf(ActionId.LongingOfTheLost).Where(h => h.Aimed is not null).Select(h => new Vector3(h.Caster.X, 0f, h.Caster.Y)).ToList() ?? [];

    // They walk as they did in another pull, and to where the puddle is in this one.
    private static void PlayByHand(SimCharacter? member, Walked theirs, PartyRole seat, float time, IReadOnlyList<Vector3> puddles)
    {
        if (member is null || !member.IsAlive()) return;
        var at = theirs.At(seat, time);
        if (time is > 36f and < 41f && theirs.Puddles.Count > 0 && puddles.Count > 0 && theirs.Puddles.MinBy(p => Vector3.Distance(p, at)) is var puddle && Vector3.Distance(puddle, at) < 1.5f)
            at += puddles.MinBy(p => Vector3.Distance(p, puddle)) - puddle;
        member.StopMoving();
        member.SetPosition(at);
    }

    [Test]
    public void BotsClearWithPeopleOnLaggyConnections([Values(0, 1, 2)] int strat)
    {
        var pattern = new Pattern(11 + strat);
        var theirs = Walk(strat, pattern, seed: 70);
        PartyRole[] people = [ShieldHealer, MeleeDpsB, PhysRangedDps];
        var line = TestRelay.Perfect with { Name = "150 ms ping", UploadLatency = 0.075, DownloadLatency = 0.075, DownloadJitter = 0.03 };
        SimWorld? hosts = null;
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), strat, 1, new PlayerSeat(MainTank), people.Select(role => new PlayerSeat(role)).ToList(), peerLink: line,
            configure: client =>
            {
                client.Fake.UserActions.Enabled = true;
                if (!client.IsHost) return;
                hosts = client.Game.World;
                pattern.Pin(client.Game.Catalog.Scenarios.OfType<FruP4CrystallizeTimeScenario>().Single().SettingsOverrides);
            },
            beforeFrame: client =>
            {
                if (people.Contains(client.Seat) && client.Game.ActiveScenario is not null) PlayByHand(client.Game.World.Party.Get(client.Seat), theirs, client.Seat, client.Game.World.Events.Elapsed, PuddlesOf(hosts!));
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, () => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s")));
    }
}
