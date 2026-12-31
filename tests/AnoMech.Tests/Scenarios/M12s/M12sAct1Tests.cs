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

// Pinned for the mistakes: the west is safe, the supports spread, M1 has the stack, the bursts
// leave the northwest free, the regen healer gets the last stack, and each has a cone of their own.
public class M12sAct1Tests
{
    private const M12sPart Start = M12sPart.Act1;

    private static NegativeRun<M12sScenario> Act1(PartyRole player) => From(Start, player, Pin);

    private static void Pin(RollPins o)
    {
        o.Pin(M12sRolls.Bursting, RoleGroup.Supports);
        o.Pin(M12sRolls.SharedAmongTheRest, 0);
        o.Pin(M12sRolls.RavenousReachSafe, Direction.W);
        o.Pin(M12sRolls.BurstsLeave, Direction.NW);
        o.Pin(M12sRolls.MarkedHealer, 0);
        foreach (var (role, facing) in Cones) o.Pin(M12sRolls.ConeFacings, role, facing);
    }

    private static readonly (PartyRole Role, Facing Facing)[] Cones =
    [
        (MainTank, Facing.Front), (OffTank, Facing.Front), (RegenHealer, Facing.Right), (ShieldHealer, Facing.Back),
        (MeleeDpsA, Facing.Right), (MeleeDpsB, Facing.Back), (PhysRangedDps, Facing.Left), (CasterDps, Facing.Left),
    ];

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 98f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 92f,
            from safe in new[] { Direction.W, Direction.E }
            from leave in new[] { Direction.NE, Direction.NW }
            from bursting in new[] { RoleGroup.Supports, RoleGroup.Dps }
            from shared in Enumerable.Range(0, 4)
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.RavenousReachSafe, safe);
                o.Pin(M12sRolls.BurstsLeave, leave);
                o.Pin(M12sRolls.Bursting, bursting);
                o.Pin(M12sRolls.SharedAmongTheRest, shared);
                o.Pin(M12sRolls.MarkedHealer, shared % 2);
            }));

    [Test]
    public void WhoeverComesSecondTakesThePlaceLeft()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 1, Options(probe =>
        {
            if (probe.Crossed(On(77.8f, Start))) Assert.That(M12sScript.Apart(probe.Member(MainTank)!.Position, new Vector3(-9.2f, 0f, -5.1f)), Is.LessThan(1f));
        }) with { PlayerRole = OffTank, Takeovers = [new(On(72.7f, Start), new Vector2(-3.9f, -13.7f), MathF.PI), new(On(79f, Start), new Vector2(18f, 0.2f))] });
        Assert.That(run.Passed, Is.True, run.ToString());
    }

    [Test]
    public void StayingForASpotlightDies()
        => Act1(OffTank).FreezeAt(On(66.2f, Start)).ShouldKill(ActionId.PhagocyteSpotlight, OffTank);

    [Test]
    public void StandingInRavenousReachDies()
        => Act1(ShieldHealer).TeleportAt(On(75f, Start), new Vector2(9f, 6f)).ShouldKill(ActionId.RavenousReachCone, ShieldHealer);

    [Test]
    public void StandingInSomeonesConeDies()
        => Act1(RegenHealer).TeleportAt(On(77.6f, Start), new Vector2(0f, -5f), MathF.PI / 2f).ShouldKill(ActionId.HemorrhagicProjection, RegenHealer).ShouldKillNoOneElse();

    [Test]
    public void TurningYourConeOnTheStackKillsThemAndYou()
        => Act1(OffTank).TeleportAt(On(77.2f, Start), new Vector2(-9.2f, -5.1f), -2.56f).ShouldKillSomeone(ActionId.HemorrhagicProjection).ShouldKill(ActionId.HemorrhagicProjection, OffTank);

    // Between the stack and the next place, out of the stack's reach. The cone goes over the west edge.
    [Test]
    public void TakingYourExplosionToTheStackKillsWhoeverItReachesAndYou()
        => Act1(ShieldHealer).TeleportAt(On(77.2f, Start), new Vector2(-19.4f, -6.6f), MathF.PI / 2f).ShouldKill(ActionId.FourthWallFusionStack, CasterDps).ShouldKill(ActionId.DramaticLysisSpread, ShieldHealer).ShouldKillNoOneElse();

    [Test]
    public void SpreadingTooCloseKillsBoth()
        => Act1(ShieldHealer).TeleportAt(On(77.2f, Start), new Vector2(-15f, 2.5f), MathF.PI).ShouldKill(ActionId.DramaticLysisSpread, ShieldHealer, RegenHealer);

    [Test]
    public void LeavingTheFirstStackKillsTheOthersOfItAndYou()
        => Act1(CasterDps).TeleportAt(On(77.2f, Start), new Vector2(-3f, 13f), -MathF.PI / 2f).ShouldKill(ActionId.FourthWallFusionStack, MeleeDpsA, MeleeDpsB, PhysRangedDps).ShouldKill(ActionId.FourthWallFusionStack, CasterDps);

    [Test]
    public void TakingTheFirstStackAwayKillsYouAlone()
        => Act1(MeleeDpsA).TeleportAt(On(77.2f, Start), new Vector2(-3f, 13f), MathF.PI / 2f).ShouldKill(ActionId.FourthWallFusionStack, MeleeDpsA).ShouldKillNoOneElse();

    [Test]
    public void TakingTheLastStackAwayKillsYouAlone()
        => Act1(RegenHealer).TeleportAt(On(86.9f, Start), new Vector2(0f, 5f)).ShouldKill(ActionId.FourthWallFusionBurst, RegenHealer).ShouldKillNoOneElse();

    // Five are enough for it.
    [Test]
    public void StayingOutOfTheLastStackKillsYou()
        => Act1(CasterDps).TeleportAt(On(86.9f, Start), new Vector2(0f, 5f)).ShouldKill(ActionId.FourthWallFusionBurst, CasterDps).ShouldKillNoOneElse();

    // Just out of the stack's reach: in it, the stack alone would do it.
    [Test]
    public void BringingYourBusterToTheOthersKillsThemAndYou()
        => Act1(MainTank).Seed(1).TeleportTo(On(86.9f, Start), probe => new[] { ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }.Select(role => probe.Member(role)!.Position).MaxBy(at => at.X) is var nearest ? new Vector2(nearest.X + 5.8f, nearest.Z) : default)
            .ShouldKillSomeone(ActionId.VisceralBurst).ShouldKill(ActionId.VisceralBurst, MainTank).ShouldKillNoOneElse();

    // At the third bait already when everyone leaves the second one behind. Stops before the third goes off.
    [Test]
    public void LeavingYourPuddleWhereTheOthersGoNextKillsYouToo()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 1, Options(null) with { PlayerRole = CasterDps, StopAt = On(72.5f, Start), Takeovers = [new(On(67.7f, Start), new Vector2(-1.4f, -12.4f)), new(On(69f, Start), new Vector2(12f, 8f))] });
        Assert.That(run.Deaths.Select(death => death.ActionId), Is.All.EqualTo(ActionId.PhagocyteSpotlight), run.ToString());
        Assert.That(run.Deaths.Select(death => death.Role), Has.Member(CasterDps).And.Some.Not.EqualTo(CasterDps));
    }

    [Test]
    public void StandingInABurstDies()
        => Act1(PhysRangedDps).TeleportAt(On(84.5f, Start), new Vector2(-9f, 0f)).ShouldKill(ActionId.Burst, PhysRangedDps);

    [Test]
    public void StandingInABusterWithoutBeingATankDies()
        => Act1(PhysRangedDps).TeleportAt(On(86.9f, Start), new Vector2(17f, 1f)).ShouldKill(ActionId.VisceralBurst, PhysRangedDps);

    [Test]
    public void TakingTheBustersWithNothingUpDies()
        => Act1(MainTank).WithMitigationChecks().TeleportAt(On(86f, Start), new Vector2(17.5f, 0.2f)).ShouldKill(ActionId.VisceralBurst, MainTank);

    [Test]
    public void TheConesGoWhereTheirBodiesShow()
    {
        var shown = new Dictionary<PartyRole, (ushort Param, float Rotation)>();
        var run = ShownRun.Execute(Fight(Start), Na, 1, Options(probe =>
        {
            if (!probe.Crossed(On(77.9f, Start))) return;
            foreach (var role in PerRole.All) shown[role] = (probe.Member(role)!.ShownStatus(StatusId.DirectionShown)!.Value.Param, probe.Member(role)!.Rotation);
        }));
        float[] turned = [0f, -MathF.PI / 2f, MathF.PI, MathF.PI / 2f];
        var cones = run.Of("ability", ActionId.HemorrhagicProjection).ToList();
        Assert.That(cones, Has.Count.EqualTo(8));
        foreach (var role in PerRole.All)
        {
            var (param, rotation) = shown[role];
            Assert.That(param, Is.EqualTo(0x40C + (int)Cones.Single(c => c.Role == role).Facing));
            Assert.That(cones.Select(row => ShownRun.Number(row, "rot")), Has.Some.Matches<float>(cone => MathF.Abs(MathF.IEEERemainder(cone - rotation - turned[param - 0x40C], MathF.Tau)) < 0.05f), $"{role}");
        }
    }

    [Test]
    public void ItsHeadBitesFromTheSideThatIsntSafe([Values] bool eastIsSafe)
    {
        var run = ShownRun.Execute(Fight(Start), Na, 1, Options(null, o => o.Pin(M12sRolls.RavenousReachSafe, eastIsSafe ? Direction.E : Direction.W)));
        var head = run.Of("spawn", BNpcBaseId.Head).Single()["actor"];
        var comes = run.Of("set_pos").Single(row => row["actor"] == head);
        Assert.That((ShownRun.Number(comes, "x"), ShownRun.Number(comes, "z")), Is.EqualTo((110f, 85f)));
        Assert.That(ShownRun.Time(comes), Is.EqualTo(On(66.97f, Start)).Within(0.05f));
        Assert.That(run.Of("ability").Where(row => row["actor"] == head).Select(row => uint.Parse(row["id"])),
            Is.EqualTo(eastIsSafe ? new[] { ActionId.RavenousReachEast, ActionId.RavenousReachBiteB } : [ActionId.RavenousReachWest, ActionId.RavenousReachBiteA]));
        Assert.That(run.Of("ac").Where(row => row["actor"] == head && row["id"] == "0x3F").Select(row => row["p"]), Is.EqualTo(new[] { eastIsSafe ? "0x5" : "0x4" }));
        var cone = run.Of("cast", ActionId.RavenousReachCone).Single();
        Assert.That((ShownRun.Number(cone, "x"), ShownRun.Number(cone, "z")), Is.EqualTo((eastIsSafe ? 110f : 90f, 100f)));
    }

    [Test]
    public void TheMarkersTellWhoIsNext()
    {
        var run = ShownRun.Execute(Fight(Start), Na, 1, Options(null));
        var marked = run.Of("ac").Concat(run.Of("ac_self")).Where(row => row["id"] == "0x22" && MathF.Abs(ShownRun.Time(row) - On(82.03f, Start)) < 0.1f).ToLookup(row => row["p"].Split(',')[0], row => run.SeatOf(row["actor"]));
        Assert.That(marked[$"0x{LockonId.Stack:X}"], Is.EqualTo(new PartyRole?[] { RegenHealer }));
        Assert.That(marked[$"0x{LockonId.Spread:X}"], Is.EquivalentTo(new PartyRole?[] { MainTank, OffTank }));
    }

    // The bursts leave free the corner or the middle of the side they are safe on; the tanks go to the other one.
    [Test]
    public void TheTanksCrossRightAfterTheStackAndEveryoneComesBack([Values(Na, Eu, Jp)] int strat, [Values] bool isTheMiddleFree)
    {
        List<float> across = [], back = [];
        foreach (var seed in Enumerable.Range(1, 4))
        {
            Dictionary<PartyRole, Vector3> stood = [];
            var run = ScenarioRun.Execute(Fight(Start), strat, Seed(seed), Options(probe =>
            {
                if (probe.Crossed(On(82f, Start))) across.AddRange(new[] { MainTank, OffTank }.Select(tank => probe.Member(tank)!.Position.X));
                if (probe.Crossed(On(87.15f, Start))) foreach (var role in new[] { MainTank, OffTank, MeleeDpsA, MeleeDpsB }) stood[role] = probe.Member(role)!.Position;
                if (probe.Crossed(On(88.4f, Start))) back.AddRange(stood.Select(was => M12sScript.Apart(was.Value, probe.Member(was.Key)!.Position)));
            }, o =>
            {
                o.Pin(M12sRolls.Bursting, RoleGroup.Dps);
                o.Pin(M12sRolls.BurstsLeave, isTheMiddleFree ? Direction.NE : Direction.NW);
            }));
            Assert.That(run.Passed, Is.True, run.ToString());
            foreach (var tank in new[] { MainTank, OffTank }) Assert.That(stood[tank].Z < -8f, Is.EqualTo(isTheMiddleFree), $"{tank}, seed {seed}");
        }
        Assert.That(across.Average(), Is.GreaterThan(4f));
        Assert.That(back.Average(), Is.GreaterThan(2.5f));
    }

    [Test]
    public void TheMeleeStayInReachWhenTheMiddleIsFree([Values(Na, Eu, Jp)] int strat)
    {
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var run = ScenarioRun.Execute(Fight(Start), strat, Seed(seed), Options(probe =>
            {
                if (probe.Crossed(On(83.7f, Start))) Assert.That(new[] { MeleeDpsA, MeleeDpsB }.Select(role => M12sScript.Apart(probe.Member(role)!.Position, new Vector3(0f, 0f, -15f))), Is.All.LessThan(13.8f + 3f + 0.5f), $"seed {seed}");
            }, o => o.Pin(M12sRolls.BurstsLeave, Direction.NE)));
            Assert.That(run.Passed, Is.True, run.ToString());
        }
    }

    private static ScenarioRunOptions Options(Action<ScenarioProbe>? probe, Action<RollPins>? more = null) => new()
    {
        Start = StartAt(Start), StopAt = On(92f, Start), Probe = probe, Overrides = o =>
        {
            Pin((RollPins)o);
            more?.Invoke((RollPins)o);
        },
    };
}
