using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustRolls;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Tests;

// The bots walk Sinbound Holy with whoever is really there: they read where their healer goes and
// where the puddles are, so people who walk it their own way don't get them killed.
public class FruP2DiamondDustAdaptingBotsTests
{
    // A healer who runs without a stop, a little ahead of the pace, in a cursed pattern.
    private static readonly (float At, float X, float Z)[] RunsStraightThrough =
    [
        (30.1f, 12.6f, -13.1f), (31.7f, 14.7f, -10.4f), (33.3f, 18.5f, -2.3f), (34.8f, 16.5f, 6.8f), (36.4f, 11f, 14.3f), (38f, 2.5f, 18f),
    ];

    [Test]
    public void NobodyDiesBehindAHealerWhoRunsStraightThroughACursedPattern([Values(1, 2, 3)] int seed)
    {
        var pattern = new DiamondDustPattern(0b101_01_000);
        var people = new DiamondDustPeople(0, pattern).Healer(ShieldHealer, RunsStraightThrough);
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = ShieldHealer,
            Overrides = o =>
            {
                var pins = (RollPins)o;
                pattern.Pin(pins);
                pins.Pin(Gaze, Direction.NE);
            },
            Probe = people.Drive,
        });
        Assert.That(run.Passed, run.ToString);
    }

    private static HealerHabit Habit(int number) => (HealerHabit)(number % Enum.GetValues<HealerHabit>().Length);

    // Three strats, each habit, on patterns spread over every roll; the human healer in either party.
    [Test]
    public void NobodyDiesBehindAHealerWhoWalksTheirOwnWay([Range(0, 2)] int strat, [Values] HealerHabit habit)
        => NobodyDies(strat, 21, (int)habit, (number, people) => people.Healer(number % 2 == 0 ? RegenHealer : ShieldHealer, habit));

    // The patterns whose puddles leave the least room, with the healers who leave them that way.
    [Test]
    public void NobodyDiesWhereThePuddlesLeaveTheLeastRoom([Range(0, 2)] int strat, [Values] bool bothHealers)
        => NobodyDies(strat, [14, 19, 37, 54, 78, 85, 102, 124, 143, 166, 202, 216, 223], (number, people) =>
        {
            if (bothHealers) people.Healer(RegenHealer, Habit(number)).Healer(ShieldHealer, Habit(number / 2 + 1));
            else people.Healer(number % 2 == 0 ? RegenHealer : ShieldHealer, HealerHabit.RushesAllTheWay);
        });

    [Test]
    public void NobodyDiesWithBothHealersWalkingTheirOwnWay([Range(0, 2)] int strat)
        => NobodyDies(strat, 21, 3, (number, people) =>
            people.Healer(RegenHealer, Habit(number)).Healer(ShieldHealer, Habit(number / 2 + 1)));

    [Test]
    public void NobodyDiesWithOneBotAmongSevenPeople([Range(0, 2)] int strat, [Values] PartyRole bot)
        => NobodyDies(strat, 51, (int)bot * 5, (number, people) =>
        {
            foreach (var role in PerRole.All.Where(r => r != bot))
                if (role is RegenHealer or ShieldHealer) people.Healer(role, Habit(number + (int)role));
                else people.Follower(role, late: 0.1f + 0.1f * ((number + (int)role) % 4), along: (number * 3 + (int)role) % 5 - 1.5f, outward: ((number + (int)role) % 3 - 1) * 1.5f);
        });

    [Test]
    public void NobodyDiesWithAFollowerWhoTrailsOrRunsAhead([Range(0, 2)] int strat, [Values(-2.5f, 3f)] float along)
        => NobodyDies(strat, 21, 7, (number, people) => people.Follower((PartyRole)(new[] { 0, 1, 4, 5, 6, 7 }[number % 6]), late: 0.3f, along));

    // A baiter who goes to another baiter's clock spot and stays with it until the knockback.
    [Test]
    public void NobodyDiesWhenABaiterTakesAnothersClockSpot([Range(0, 2)] int strat, [Values(0, 1, 26, 27, 100, 101, 230, 231)] int number)
    {
        var pattern = new DiamondDustPattern(number);
        PartyRole[] baiters = pattern.StonesOnSupports ? [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps] : [MainTank, OffTank, RegenHealer, ShieldHealer];
        PartyRole human = baiters[number % 4], owner = baiters[(number + 1) % 4];
        Vector3? clock = null;
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1 + number, new ScenarioRunOptions
        {
            PlayerRole = human,
            Overrides = o => pattern.Pin((RollPins)o),
            Probe = p =>
            {
                if (p.Crossed(19.3f)) clock = Vector3.Normalize(p.Member(owner)!.Position);
                if (p.Time > 23f || clock is not { } direction || p.Member(human) is not { } member) return;
                var radius = member.Position.Length();
                member.StopMoving();
                member.SetPosition(direction * (p.Time < 20.8f || radius < 4f ? radius : float.Max(4f, 17f - (p.Time - 20.8f) * RimWalk.FastestYalms)));
            },
        });
        Assert.That(run.Passed, () => $"{human} on {owner}'s spot, {pattern}: {run}");
    }

    // Over a long line, the bots on the host or each on a client of its own: every client's bots walk
    // by what that client shows.
    [Test]
    public void NobodyDiesInMultiplayerBehindAHumanHealer([Range(0, 2)] int strat, [Values(42, 171, 88, 233)] int number,
        [Values(HealerHabit.Slow, HealerHabit.Quick)] HealerHabit habit, [Values] bool everyBotOnItsOwnClient)
    {
        var pattern = new DiamondDustPattern(number);
        var people = new DiamondDustPeople(strat, pattern).Healer(ShieldHealer, habit);
        var line = TestRelay.Perfect with { Name = "150 ms ping", UploadLatency = 0.075, DownloadLatency = 0.075, DownloadJitter = 0.03 };
        var peers = PerRole.All.Where(role => role != MainTank && (everyBotOnItsOwnClient || role == ShieldHealer)).Select(role => new PlayerSeat(role)).ToList();
        var run = MultiplayerRun.Play(typeof(FruP2DiamondDustScenario), strat, 1, new PlayerSeat(MainTank), peers, peerLink: line,
            configure: client =>
            {
                client.Fake.UserActions.Enabled = true;
                if (client.IsHost) pattern.Pin(client.Game.Catalog.Scenarios.OfType<FruP2DiamondDustScenario>().Cast<IScenario>().Single().Pins!);
            },
            beforeFrame: client =>
            {
                if (client.Seat == ShieldHealer && client.Game.ActiveScenario is not null) people.Drive(client.Game.World.Events.Elapsed, client.Game.World.Party.Get);
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, () => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s")));
    }

    // Until a roll shows on screen, the bots do the same whatever it is.
    [TestCase("First icicles", 2, 14.65f)]
    [TestCase("Opening kick", 1, 14.95f)]
    [TestCase("Frigid Stone", 1, 15.13f)]
    [TestCase("Mirror", 3, 24.48f)]
    [TestCase("Gaze", 5, 32.75f)]
    [TestCase("Twin", 1, 43f)]
    public void NoBotKnowsARollBeforeItShows(string roll, int turnedBy, float shows)
    {
        for (var i = 0; i < 24; i++)
        {
            var pattern = new DiamondDustPattern(i * 10 + 5);
            var usual = PositionsUntil(shows, i % 3, pattern, _ => { });
            var changed = PositionsUntil(shows, i % 3, pattern, pins => Turn(pins, pattern, roll, turnedBy));
            Assert.That(changed, Is.EqualTo(usual), $"strat {i % 3}, {pattern}");
        }
    }

    private static void Turn(RollPins pins, DiamondDustPattern pattern, string roll, int by)
    {
        switch (roll)
        {
            case "First icicles": pins.Pin(FirstIcicle, Direction.All[(pattern.Icicle + by) % 4]); break;
            case "Opening kick": pins.Pin(Kick, (pattern.Number & 1) == 0 ? DiamondDustKick.Scythe : DiamondDustKick.Axe); break;
            case "Frigid Stone": pins.Pin(FrigidStones, pattern.StonesOnSupports ? RoleGroup.Dps : RoleGroup.Supports); break;
            case "Mirror": pins.Pin(Mirror, Direction.All[(pattern.Mirror + by) % 8]); break;
            case "Gaze": pins.Pin(Gaze, Direction.All[(pattern.Number * 5 + 3 + by) % 8]); break;
            case "Twin": pins.Pin(Twin, (pattern.Number >> 1 & 1) == 0 ? DiamondDustTwin.Silence : DiamondDustTwin.Stillness); break;
        }
    }

    private static List<string> PositionsUntil(float time, int strat, DiamondDustPattern pattern, Action<RollPins> change)
    {
        var positions = new List<string>();
        ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1 + pattern.Number, new ScenarioRunOptions
        {
            StopAt = time,
            Overrides = o =>
            {
                pattern.Pin((RollPins)o);
                change((RollPins)o);
            },
            Probe = p =>
            {
                if (p.Time < time) positions.Add($"{p.Time:F2} s: " + string.Join(" ", PerRole.All.Select(role => $"{role} {p.Member(role)!.Position:F2}")));
            },
        });
        return positions;
    }

    // Nobody stands still between the Holies of a cursed pattern: the whole party runs on.
    [Test]
    public void BotsRunOnWithoutAStopInACursedPattern([Range(0, 2)] int strat)
    {
        const float standingYalms = 1.2f, forSeconds = 0.5f;
        var stops = new List<string>();
        foreach (var number in Enumerable.Range(0, DiamondDustPattern.Count).Where(n => new DiamondDustPattern(n).Cursed).Where((_, i) => i % 5 == 0))
        {
            Dictionary<PartyRole, (float At, Vector3 Position)> last = [];
            ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1 + number, new ScenarioRunOptions
            {
                StopAt = HolyAt(3) + 0.1f,
                PlayerRole = (PartyRole)(number % 8),
                Overrides = o => new DiamondDustPattern(number).Pin((RollPins)o),
                Probe = p =>
                {
                    if (p.Time < HolyAt(1) || p.Time > HolyAt(3)) return;
                    foreach (var role in PerRole.All)
                    {
                        var position = p.Member(role)!.Position;
                        if (last.TryGetValue(role, out var before) && p.Time - before.At < forSeconds) continue;
                        if (last.ContainsKey(role) && Vector3.Distance(before.Position, position) < standingYalms) stops.Add($"pattern {number}: {role} at {p.Time:F1} s");
                        last[role] = (p.Time, position);
                    }
                },
            });
        }
        Assert.That(stops, Is.Empty);
    }

    // When a player crosses a ring on the way out or in, on average over every pattern of the kick.
    [TestCase("Axe", null, 10f, true, 14f, 17.4f, TestName = "Everyone is out for Axe Kick")]
    [TestCase("Axe", false, 7f, false, 20.6f, 22.5f, TestName = "The baiters are in for House of Light after Axe Kick")]
    [TestCase("Axe", true, 6f, false, 22f, 25.3f, TestName = "The marked are back in after Axe Kick")]
    [TestCase("Scythe", true, 5f, true, 20.6f, 22f, TestName = "The marked are out after Scythe Kick")]
    [TestCase("Scythe", true, 5f, false, 23f, 24.3f, TestName = "The marked are back in after Scythe Kick")]
    public void BotsMoveWhenRealPlayersDo(string kick, bool? marked, float ring, bool outward, float from, float typically)
    {
        var crossed = new List<float>();
        for (var i = 0; i < 24; i++)
        {
            var pattern = new DiamondDustPattern(i * 10 + (kick == "Axe" ? 0 : 1));
            HashSet<PartyRole> done = [];
            ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), i % 3, 1 + i, new ScenarioRunOptions
            {
                StopAt = typically + 2f,
                PlayerRole = (PartyRole)(i % 8),
                Overrides = o => pattern.Pin((RollPins)o),
                Probe = p =>
                {
                    if (p.Time < from) return;
                    foreach (var role in PerRole.All.Where(r => (marked is null || marked == ((int)r < 4 == pattern.StonesOnSupports)) && !done.Contains(r)))
                        if (p.Member(role)!.Position.Length() > ring == outward)
                        {
                            done.Add(role);
                            crossed.Add(p.Time);
                        }
                },
            });
        }
        Assert.That(crossed, Is.Not.Empty);
        Assert.That(crossed.Average(), Is.EqualTo(typically).Within(0.4f));
    }

    private static void NobodyDies(int strat, int everyNth, int first, Action<int, DiamondDustPeople> seat)
        => NobodyDies(strat, Enumerable.Range(0, DiamondDustPattern.Count)
            .Where(number => TestContext.Parameters.Get("EveryPattern", false) || number >= first && (number - first) % everyNth == 0), seat);

    private static void NobodyDies(int strat, IEnumerable<int> patterns, Action<int, DiamondDustPeople> seat)
    {
        var runs = patterns.Select(number =>
        {
            var pattern = new DiamondDustPattern(number);
            var people = new DiamondDustPeople(strat, pattern);
            seat(number, people);
            return (pattern, run: ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1 + number, new ScenarioRunOptions
            {
                PlayerRole = (PartyRole)(number % 8),
                Overrides = o => pattern.Pin((RollPins)o),
                Probe = people.Drive,
            }));
        }).ToList();
        Assert.Multiple(() =>
        {
            foreach (var (pattern, run) in runs) Assert.That(run.Passed, $"{pattern}: {run}");
        });
    }
}
