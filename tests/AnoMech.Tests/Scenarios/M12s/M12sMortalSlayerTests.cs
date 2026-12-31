using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Pinned for the mistakes: the purples come on the west, first and second pair, then both sides get two greens. In NA
// the main tank, the off tank and both healers go west in that order, and M1, M2, then R in front of C east.
public class M12sMortalSlayerTests
{
    private const M12sPart First = M12sPart.MortalSlayer, Second = M12sPart.SecondMortalSlayer;

    private static readonly OrbOrder[] Orders =
    [
        OrbOrder.West11, OrbOrder.East11, OrbOrder.West12, OrbOrder.East12, OrbOrder.West13, OrbOrder.East13, OrbOrder.West14, OrbOrder.East14, OrbOrder.West22, OrbOrder.East22,
        OrbOrder.West23, OrbOrder.East23, OrbOrder.West24, OrbOrder.East24, OrbOrder.West33, OrbOrder.East33, OrbOrder.West34, OrbOrder.East34, OrbOrder.West44, OrbOrder.East44,
    ];

    private static void Pin(RollPins o) => o.Pin(M12sRolls.FirstOrbs, OrbOrder.West12);

    private static NegativeRun<M12sScenario> Orbs(PartyRole player) => From(First, player, Pin);

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, First, 52f);

    [Test]
    public void EveryoneLivesTheSecondTime([Values(Na, Eu, Jp)] int strat) => Clears(strat, Second, 320f);

    [Test]
    public void EveryOrderIsCleared([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, First, 41f, Orders.Select(order => (Action<RollPins>)(o => o.Pin(M12sRolls.FirstOrbs, order))));

    [Test]
    public void EveryOrderIsClearedTheSecondTime([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Second, 316.5f, Orders.Select(order => (Action<RollPins>)(o => o.Pin(M12sRolls.SecondOrbs, order))));

    // Who is hit by each pair, as groups of each region play these three.
    private static readonly (OrbOrder Order, string[] Na, string[] Eu, string[] Jp)[] WhoTakesWhat =
    [
        (OrbOrder.West12, ["MT M1", "OT M2", "H1 H2", "R C"], ["MT H2", "OT M2", "H1 M1", "C R"], ["MT H2", "OT M2", "H1 M1", "C R"]),
        (OrbOrder.East23, ["M1 M2", "MT R", "OT C", "H1 H2"], ["H1 M1", "MT R", "OT C", "H2 M2"], ["H1 M1", "OT R", "MT C", "H2 M2"]),
        (OrbOrder.West24, ["M1 M2", "MT R", "H1 C", "OT H2"], ["H2 M2", "MT C", "H1 R", "OT M1"], ["H2 M2", "MT C", "H1 R", "OT M1"]),
    ];

    private static readonly string[] Short = ["MT", "OT", "H1", "H2", "M1", "M2", "R", "C"];

    [Test]
    public void EachTakesTheOrbTheyDoInTheirRegion([Values(Na, Eu, Jp)] int strat, [Values(0, 1, 2)] int which)
    {
        var (order, na, eu, jp) = WhoTakesWhat[which];
        var shown = Shown(strat, order);
        var hits = shown.Of("ability", ActionId.MortalSlayerSpread).Concat(shown.Of("ability", ActionId.MortalSlayerTank))
            .GroupBy(row => Array.FindIndex(HitsAt, at => MathF.Abs(ShownRun.Time(row) - On(at, First)) < 0.2f))
            .OrderBy(pair => pair.Key)
            .Select(pair => pair.SelectMany(ShownRun.Hits).Select(id => Short[(int)shown.SeatOf(id)!]).Order().ToArray());
        Assert.That(hits, Is.EqualTo((strat switch { Na => na, Eu => eu, _ => jp }).Select(pair => pair.Split(' ').Order().ToArray())));
    }

    private static readonly float[] HitsAt = [30.41f, 33.44f, 36.43f, 39.43f];

    [Test]
    public void TheOrbsHangFromHimInTheirPlacesAndGoOffInTheOrderTheyCame()
    {
        var seen = new List<(uint Id, uint Orb, ushort Place, bool FromHim)>();
        var shown = Shown(Na, OrbOrder.West12, probe =>
        {
            var him = probe.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Lindwurm);
            foreach (var orb in probe.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId is BNpcBaseId.PurpleOrb or BNpcBaseId.GreenOrb))
                if (orb.ShownStatus(StatusId.HangsBehindLindwurm) is { } hangs && seen.All(s => s.Id != orb.EntityId))
                    seen.Add((orb.EntityId, orb.BNpcBaseId, hangs.Param, hangs.SourceEntityId == him?.EntityId));
        });
        Assert.That(seen.Select(orb => (orb.Orb, orb.Place)), Is.EqualTo(new (uint, ushort)[]
        {
            (BNpcBaseId.PurpleOrb, 0x12), (BNpcBaseId.GreenOrb, 0x16), (BNpcBaseId.PurpleOrb, 0x13), (BNpcBaseId.GreenOrb, 0x17),
            (BNpcBaseId.GreenOrb, 0x14), (BNpcBaseId.GreenOrb, 0x15), (BNpcBaseId.GreenOrb, 0x18), (BNpcBaseId.GreenOrb, 0x76),
        }));
        Assert.That(seen.Select(orb => orb.FromHim), Is.All.True);
        Assert.That(shown.Of("spawn").Where(row => row["id"] is "19200" or "19201").Select(row => ShownRun.Time(row)),
            Is.EqualTo(new[] { 19.58f, 19.58f, 22.11f, 22.11f, 24.64f, 24.64f, 27.14f, 27.14f }.Select(at => On(at, First))).Within(0.05f));
        var casters = shown.Rows.Where(row => row["kind"] == "ability" && row["id"] is "46230" or "46232").Select(row => row["actor"]);
        Assert.That(casters, Is.EqualTo(seen.Select(orb => orb.Id.ToString("X8"))));
    }

    private static ShownRun Shown(int strat, OrbOrder order, Action<ScenarioProbe>? probe = null) => ShownRun.Execute(Fight(First), strat, 1, new ScenarioRunOptions
    {
        Start = StartAt(First), StopAt = On(43f, First), Overrides = o => ((RollPins)o).Pin(M12sRolls.FirstOrbs, order), Probe = probe,
    });

    [Test]
    public void OneOfTwoGoesWhereTheOtherIsnt()
    {
        var run = ScenarioRun.Execute(Fight(First), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(First), StopAt = On(39f, First), Overrides = o => Pin((RollPins)o), PlayerRole = RegenHealer,
            Takeovers = [new(On(33.8f, First), new Vector2(-5.7f, -5.5f))], Probe = probe =>
            {
                if (probe.Crossed(On(36.3f, First))) Assert.That(probe.Member(ShieldHealer)!.Position.Z, Is.EqualTo(-13.7f).Within(1f));
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString());
    }

    [Test]
    public void StayingInFrontForTheNextOrbDies()
        => Orbs(MeleeDpsA).FreezeAt(On(31f, First)).ShouldKill(ActionId.MortalSlayerSpread, MeleeDpsA);

    [Test]
    public void TakingAPurpleWithoutBeingATankDies()
        => Orbs(PhysRangedDps).TeleportAt(On(30f, First), new Vector2(-3f, -13f)).ShouldKill(ActionId.MortalSlayerTank, PhysRangedDps);

    [Test]
    public void StandingBesideWhoeverTakesAPurpleDies()
        => Orbs(RegenHealer).TeleportAt(On(30f, First), new Vector2(-8f, -9f)).ShouldKill(ActionId.MortalSlayerTank, RegenHealer);

    [Test]
    public void WhoeverIsLeftAloneWithTwoOrbsDies()
        => Orbs(ShieldHealer).TeleportAt(On(36.3f, First), new Vector2(3f, 3f)).MoveBotAt(On(36.3f, First), MainTank, new Vector2(4f, 3f)).MoveBotAt(On(36.3f, First), OffTank, new Vector2(5f, 3f))
            .ShouldKill(ActionId.MortalSlayerSpread, RegenHealer, ShieldHealer);

    // -- Whoever makes the mistake dies too --

    [Test]
    public void WhoeverSkipsTheirOrbDiesWithTheOneItKills()
        => Orbs(MeleeDpsA).TeleportAt(On(30.2f, First), new Vector2(4f, 6f)).ShouldKill(ActionId.MortalSlayerSpread, MeleeDpsA, MeleeDpsB);

    [Test]
    public void ATankWhoSkipsTheirPurpleDiesWithWhoeverGetsIt()
        => From(First, MainTank, o => o.Pin(M12sRolls.FirstOrbs, OrbOrder.West14)).TeleportAt(On(30.2f, First), new Vector2(-4f, 6f)).ShouldKill(ActionId.MortalSlayerTank, MainTank, RegenHealer, ShieldHealer);

    [Test]
    public void WhoeverTakesSomebodyElsesOrbDiesWithWhoeverIsShortOne()
        => Orbs(MeleeDpsB).TeleportAt(On(30.2f, First), new Vector2(2f, -13f)).TeleportAt(On(31.5f, First), new Vector2(3f, 6f)).ShouldKill(ActionId.MortalSlayerSpread, MeleeDpsB, PhysRangedDps, CasterDps);

    [Test]
    public void WhoeverStandsWhereTheyShouldLives()
        => Orbs(PhysRangedDps).TeleportAt(On(30.2f, First), new Vector2(2f, -13f)).ShouldKill(ActionId.MortalSlayerSpread, PhysRangedDps).ShouldKillNoOneElse();

    // -- An orb with nobody on its side goes at everyone --

    private static ShownRun LeavesASideEmpty(OrbOrder order, float at, float until, params PartyRole[] who) => LeavesASideEmpty(Na, order, at, until, null, who);

    private static ShownRun LeavesASideEmpty(int strat, OrbOrder order, float at, float until, Action<ScenarioProbe>? before, params PartyRole[] who) => ShownRun.Execute(Fight(First), strat, 1, new ScenarioRunOptions
    {
        Start = StartAt(First), StopAt = On(until, First), Overrides = o => ((RollPins)o).Pin(M12sRolls.FirstOrbs, order), PlayerRole = who[0],
        Probe = probe =>
        {
            before?.Invoke(probe);
            if (!probe.Crossed(On(at - 0.1f, First))) return;
            foreach (var (role, i) in who.Select((role, i) => (role, i))) if (probe.Member(role) is { } member) member.SetPosition(new Vector3(-MathF.Sign(member.Position.X) * (2f + i), 0f, 3f));
        },
    });

    private static void OnlyTheseDie(ShownRun shown, uint shot, params PartyRole[] who)
    {
        Assert.That(shown.Run.Failure, Is.Null);
        Assert.That(shown.Of("ability", shot).SelectMany(ShownRun.Hits).Select(shown.SeatOf).Distinct(), Is.EquivalentTo(PerRole.All.Cast<PartyRole?>()));
        Assert.That(shown.Run.Deaths.Select(death => (death.Role, death.ActionId)), Is.EquivalentTo(who.Select(role => (role, (uint?)shot))));
    }

    [Test]
    public void AnOrbWithNobodyOnItsSideKillsWhoeverItWasFor()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West12, 30.41f, 31.2f, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps), ActionId.ArmySlayerSpread, MeleeDpsA);

    [Test]
    public void WhoeverTakesTheOtherOrbThenDies()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West12, 30.41f, 31.2f, MainTank, OffTank, RegenHealer, ShieldHealer), ActionId.ArmySlayerTank, MainTank, MeleeDpsA);

    [Test]
    public void WhoeverHadAnOrbBeforeThenDies()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West12, 33.44f, 34.2f, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps), ActionId.ArmySlayerSpread, MeleeDpsA, MeleeDpsB);

    [Test]
    public void AtTheThirdPairItIsTheThirdInLine()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West34, 36.43f, 37.2f, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps), ActionId.ArmySlayerSpread, NegativeRun.AllBut(MainTank, OffTank, CasterDps));

    [Test]
    public void TwoOrbsWithNobodyOnTheirSideLeaveTheTanksIfTheyWereNotTheirs()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West24, 30.41f, 31.2f, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps), ActionId.ArmySlayerSpread, NegativeRun.AllBut(MainTank, OffTank));

    [Test]
    public void TanksWhoBothLeaveTheirPurplesDieToo()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.East11, 30.41f, 31.2f, MainTank, OffTank, RegenHealer, ShieldHealer), ActionId.ArmySlayerTank, PerRole.All);

    // The off tank takes the main tank's purple, and nobody comes for the second one.
    [Test]
    public void WhoeverSkippedEarlierDiesAndNotTheOneWhoTookIt()
        => OnlyTheseDie(LeavesASideEmpty(Na, OrbOrder.West12, 33.44f, 34.2f, probe =>
        {
            if (!probe.Crossed(On(30.2f, First))) return;
            foreach (var (role, i) in new[] { MainTank, RegenHealer, ShieldHealer }.Select((role, i) => (role, i))) probe.Member(role)!.SetPosition(new Vector3(-2f - 2f * i, 0f, 8f));
        }, MainTank, OffTank, RegenHealer, ShieldHealer), ActionId.ArmySlayerTank, MainTank, MeleeDpsA, MeleeDpsB);

    // The second melee takes the first one's, who stands right there.
    [Test]
    public void WhoeverHadTheirOrbTakenFromThemLives()
        => OnlyTheseDie(LeavesASideEmpty(Na, OrbOrder.West12, 33.44f, 34.2f, probe =>
        {
            if (probe.Crossed(On(30.3f, First))) probe.Member(MeleeDpsB)!.SetPosition(new Vector3(0.3f, 0f, -9.6f));
        }, MeleeDpsB, MeleeDpsA, PhysRangedDps, CasterDps), ActionId.ArmySlayerSpread, MeleeDpsB);

    [Test]
    public void NobodyElsePaysForTheOrbOfSomebodyDead()
    {
        var shown = LeavesASideEmpty(Na, OrbOrder.West12, 30.41f, 31.2f, probe =>
        {
            if (probe.Crossed(On(28f, First))) probe.Member(MeleeDpsA)!.Die(ActionId.TheFixer, "dead before");
        }, MeleeDpsB, PhysRangedDps, CasterDps);
        Assert.That(shown.Run.Deaths.Select(death => death.Role), Is.EqualTo(new[] { MeleeDpsA }));
    }

    // Japan's off tank has the first purple of the east, everyone else's main tank.
    [Test]
    public void ItGoesByTheRegionsOwnOrder([Values(Eu, Jp)] int strat)
    {
        var shown = LeavesASideEmpty(strat, OrbOrder.East14, 30.41f, 31.2f, null, MainTank, OffTank, ShieldHealer, MeleeDpsB);
        Assert.That(shown.Run.Deaths.Select(death => death.Role).Where(role => role.IsTank()), Is.EqualTo(new[] { strat == Jp ? OffTank : MainTank }));
    }

    [Test]
    public void WhoeverNeverTookAnOrbDiesAtTheLastOne()
        => OnlyTheseDie(LeavesASideEmpty(OrbOrder.West14, 39.43f, 40.2f, OffTank, MainTank, RegenHealer, ShieldHealer), ActionId.ArmySlayerTank, NegativeRun.AllBut(MainTank));

    // -- What a tank has up --

    // The main tank takes the first one with these up.
    private static ScenarioRun TakesAPurpleWith(params ushort[] up) => ScenarioRun.Execute(Fight(First), Na, 1, new ScenarioRunOptions
    {
        Start = StartAt(First), StopAt = On(31.5f, First), Overrides = o => Pin((RollPins)o), PlayerRole = MainTank, UserActionsEnabled = true, Takeovers = [new(On(29.5f, First), null)],
        Probe = probe =>
        {
            if (probe.Crossed(On(29.6f, First))) foreach (var status in up) probe.Member(MainTank)!.AddStatus(status, 10f);
        },
    });

    [Test]
    public void AnInvulnerabilityDoesntHelpAgainstAPurple([Values(StatusId.HallowedGround, StatusId.Holmgang, StatusId.LivingDead, StatusId.Superbolide)] ushort invulnerability)
    {
        const ushort rampart = 1191, sentinel = 74;
        Assert.That(TakesAPurpleWith(invulnerability).Deaths.Select(death => (death.Role, death.ActionId)), Is.EqualTo(new (PartyRole, uint?)[] { (MainTank, ActionId.MortalSlayerTank) }));
        Assert.That(TakesAPurpleWith(invulnerability, rampart, sentinel).Deaths, Is.Empty);
    }

    // -- How the bots get to their orbs --

    private const float FirstShows = 19.58f;

    // Where everyone is at these times, and where when their own orb hits them.
    private static (Dictionary<float, Dictionary<PartyRole, Vector2>> At, Dictionary<PartyRole, (int Pair, Vector2 Spot)> Orb) Watch(int strat, OrbOrder order, int seed, params float[] times)
    {
        Dictionary<float, Dictionary<PartyRole, Vector2>> at = [];
        var shown = ShownRun.Execute(Fight(First), strat, Seed(seed), new ScenarioRunOptions
        {
            Start = StartAt(First), StopAt = On(41f, First), Overrides = o => ((RollPins)o).Pin(M12sRolls.FirstOrbs, order), Probe = probe =>
            {
                foreach (var time in times.Concat(HitsAt))
                    if (probe.Crossed(On(time, First))) at[time] = PerRole.All.ToDictionary(role => role, role => new Vector2(probe.Member(role)!.Position.X, probe.Member(role)!.Position.Z));
            },
        });
        Dictionary<PartyRole, (int, Vector2)> orbs = [];
        foreach (var row in shown.Of("ability", ActionId.MortalSlayerSpread).Concat(shown.Of("ability", ActionId.MortalSlayerTank)))
        {
            var pair = Array.FindIndex(HitsAt, hit => MathF.Abs(ShownRun.Time(row) - On(hit, First)) < 0.2f);
            foreach (var role in ShownRun.Hits(row).Select(shown.SeatOf).OfType<PartyRole>()) orbs[role] = (pair, at[HitsAt[pair]][role]);
        }
        Assert.That(orbs, Has.Count.EqualTo(8), shown.Run.ToString());
        return (at, orbs);
    }

    // A purple in the first pair says it all.
    [Test]
    public void EveryoneIsOnTheirSideOnceThePurplesTellWhichItIs([Values(Na, Eu, Jp)] int strat)
    {
        const float soon = 25.5f;
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var (at, orb) = Watch(strat, OrbOrder.West14, seed, soon);
            foreach (var role in PerRole.All) Assert.That(at[soon][role].X * MathF.Sign(orb[role].Spot.X), Is.GreaterThan(1f), $"{role}, seed {seed}");
        }
    }

    [TestCase(Na, -3.2f)]
    [TestCase(Eu, -1.4f)]
    public void TheLastInLineStaysBackUntilTheOneBeforeWasHit(int strat, float notPast)
    {
        var before = HitsAt[2] - 0.1f;
        List<float> z = [];
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var (at, orb) = Watch(strat, OrbOrder.West34, seed, before);
            z.AddRange(orb.Where(turn => turn.Value.Pair == 3).Select(turn => at[before][turn.Key].Y));
        }
        Assert.That(z, Is.All.GreaterThan(notPast));
    }

    // They wait to see it hit, and are at their own spot just in time.
    [Test]
    public void TheNextOneStepsInAfterTheHit([Values(Na, Eu, Jp)] int strat)
    {
        List<float> z = [];
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var (at, orb) = Watch(strat, OrbOrder.West34, seed, [.. HitsAt.Take(3).Select(hit => hit + 1.45f)]);
            z.AddRange(orb.Where(turn => turn.Value.Pair > 0).Select(turn => at[HitsAt[turn.Value.Pair - 1] + 1.45f][turn.Key].Y));
        }
        Assert.That(z.Average(), Is.GreaterThan(-7.5f));
    }

    [Test]
    public void TheFirstInLineGoesRightUpInNorthAmerica()
    {
        List<float> took = [];
        float[] times = [.. Enumerable.Range(0, 60).Select(i => FirstShows + 0.1f * i)];
        foreach (var seed in Enumerable.Range(1, 6))
        {
            var (at, orb) = Watch(Na, OrbOrder.West14, seed, times);
            took.AddRange(orb.Where(turn => turn.Value.Pair == 0).Select(turn => times.First(time => at[time][turn.Key].Y < -8f) - FirstShows));
        }
        Assert.That(took, Is.All.LessThan(3.4f));
    }

    [Test]
    public void EveryoneIsOnTheWayBackSoonAfterTheSecondTime([Values(Na, Eu, Jp)] int strat)
    {
        foreach (var seed in Enumerable.Range(1, 3))
        {
            Dictionary<PartyRole, Vector3> stood = [];
            var run = ScenarioRun.Execute(Fight(Second), strat, Seed(seed), new ScenarioRunOptions
            {
                Start = StartAt(Second), StopAt = On(316.4f, Second), Probe = probe =>
                {
                    if (probe.Crossed(On(314.6f, Second))) foreach (var role in PerRole.All) stood[role] = probe.Member(role)!.Position;
                    if (probe.Crossed(On(316.3f, Second))) Assert.That(stood.Where(was => M12sScript.Apart(was.Value, new Vector3(0f, 0f, -1f)) > 3f).Select(was => M12sScript.Apart(was.Value, probe.Member(was.Key)!.Position)), Is.All.GreaterThan(0.5f), $"seed {seed}");
                },
            });
            Assert.That(run.Passed, Is.True, run.ToString());
        }
    }

    [Test]
    public void TheFirstOfEachSideStandsFurtherOutInJapan()
    {
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var (_, orb) = Watch(Jp, OrbOrder.West34, seed);
            Assert.That(orb.Values.Where(turn => turn.Pair == 0).Select(turn => MathF.Abs(turn.Spot.X)), Is.All.GreaterThan(7.6f));
            Assert.That(orb.Values.Where(turn => turn.Pair > 0).Select(turn => MathF.Abs(turn.Spot.X)), Is.All.LessThan(7.6f));
        }
    }
}
