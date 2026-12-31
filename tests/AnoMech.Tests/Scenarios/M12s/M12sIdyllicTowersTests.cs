using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned for the mistakes: the copies stand MT, OT, RH, SH, M1, M2, R, C clockwise from north, those on the cardinals
// first, and Arcadian Arcanum took the supports. Dark and earth are outside in the west: RH soaks earth and R dark, MT
// fire and M1 wind there, OT earth and M2 dark, SH fire and C wind in the east.
public class M12sIdyllicTowersTests
{
    private const M12sPart Start = M12sPart.IdyllicTowers;
    private static readonly PartyRole[] Clockwise = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static void Pin(RollPins o)
    {
        for (var i = 0; i < 8; i++) o.Pin(M12sRolls.DreamPlaces, Clockwise[i], Direction.All[i]);
        o.Pin(M12sRolls.CardinalUnderstudiesFirst, true);
        o.Pin(M12sRolls.CardinalsHoldStacks, true);
        o.Pin(M12sRolls.ArcadianArcanumOn, RoleGroup.Supports);
        o.Pin(M12sRolls.DarkIsOutsideWest, true);
        o.Pin(M12sRolls.TearTakesSideways, true);
        o.Pin(M12sRolls.KickPlatform, Direction.W);
    }

    private static NegativeRun<M12sScenario> Towers(PartyRole player) => From(Start, player, Pin);

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 464f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat, [Values] bool cardinalsFirst)
        => Clears(strat, Start, 456f,
            from stacks in new[] { true, false }
            from lit in new[] { RoleGroup.Supports, RoleGroup.Dps }
            from dark in new[] { true, false }
            from tear in new[] { true, false }
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.CardinalUnderstudiesFirst, cardinalsFirst);
                o.Pin(M12sRolls.CardinalsHoldStacks, stacks);
                o.Pin(M12sRolls.ArcadianArcanumOn, lit);
                o.Pin(M12sRolls.DarkIsOutsideWest, dark);
                o.Pin(M12sRolls.TearTakesSideways, tear);
                o.Pin(M12sRolls.KickPlatform, cardinalsFirst ^ stacks ^ dark ^ tear ? Direction.W : Direction.E);
            }));

    [Test]
    public void EveryPlanWorksInEveryRegion([Values(Na, Eu, Jp)] int strat, [Values] IdyllicDreamPlan plan)
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var run = Play(seed, _ => { }, On(464f, Start), strat, plan, pinned: false);
            Assert.That(run.Passed, run.ToString);
        }
    }

    [Test]
    public void StandingInNoTowerDies()
        => Towers(MeleeDpsA).TeleportAt(On(387.5f, Start), new Vector2(-13.5f, 0f)).ShouldKill(ActionId.UnmitigatedExplosionTowerEmpty, MeleeDpsA).ShouldKillNoOneElse();

    // MT was hit by Arcadian Arcanum and wind isn't for them; M1, whose tower it is, lives.
    [Test]
    public void SharingATowerDies()
        => Towers(MainTank).TeleportTo(On(387.8f, Start), p => TowerWith(p, MeleeDpsA)).ShouldKill(ActionId.UnmitigatedExplosionTowerEmpty, MainTank).ShouldKillNoOneElse();

    [Test]
    public void SkippingTheStacksOfTheReenactmentDies()
        => Towers(CasterDps).TeleportAt(On(428f, Start), new Vector2(8f, -12f)).ShouldKill(ActionId.HeavySlamReenacted, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StayingInAnEarthTowerDies()
        => Towers(RegenHealer).FreezeAt(On(388.6f, Start)).ShouldKill(ActionId.LindwurmsStone, RegenHealer);

    // SH has no time for both Dooms here, so the second is RH's doing too.
    [Test]
    public void ADoomTheOtherHealerHadNoTimeForIsOnTheOneWhoDied()
        => Towers(RegenHealer).Seed(614226538).FreezeAt(On(388.6f, Start)).ShouldKill(ActionId.LindwurmsStone, RegenHealer);

    [Test]
    public void MovingWhileHotBloodedDies()
        => Towers(MainTank).FreezeAt(On(388.6f, Start)).TeleportTo(On(391.05f, Start), p => At(p, MainTank) + new Vector2(1.5f, 0f)).ShouldKill(ActionId.PyreticWurm, MainTank);

    [Test]
    public void StandingInAnothersLineDies()
        => Towers(OffTank).FreezeAt(On(388.7f, Start)).TeleportTo(On(389f, Start), p => At(p, MeleeDpsB) + 0.8f * (At(p, MeleeDpsB) - TowerWith(p, MeleeDpsB))).ShouldKill(ActionId.LindwurmsDark, OffTank);

    // RH looks on, and SH only sees to the one in the east.
    [Test]
    public void DoomKillsWhoeverKeepsIt()
    {
        var run = Play(1, _ => { }, On(398.5f, Start), takeovers: new Takeover(On(389.3f, Start), new Vector2(-10.4f, -4.6f)));
        Assert.That(run.Deaths.Where(d => d.StatusId == StatusId.Doom).Select(d => d.Role), Is.EqualTo(new[] { PhysRangedDps }), run.ToString);
    }

    [Test]
    public void DoomKillsTheMomentItRunsOut()
    {
        var left = 0f;
        var run = Play(1, p =>
        {
            if (p.Crossed(On(391f, Start))) left = p.Member(PhysRangedDps)!.FindStatus(StatusId.Doom)!.RemainingTime;
        }, On(400f, Start), takeovers: new Takeover(On(389f, Start), new Vector2(-10.4f, -4.6f)));
        Assert.That(run.Deaths.Single(d => d.Role == PhysRangedDps).Time, Is.EqualTo(On(391f, Start) + left).Within(0.1f));
    }

    [Test]
    public void TheWardensPaeanStopsTheDoom()
    {
        var (doomed, warded, theOther) = (true, true, false);
        Play(1, p =>
        {
            if (p.Crossed(On(387f, Start))) p.Member(PhysRangedDps)!.AddStatus(StatusId.WardensPaean, 30f);
            if (p.Crossed(On(389.75f, Start)))
                (doomed, warded, theOther) = (p.Member(PhysRangedDps)!.ShowsStatus(StatusId.Doom), p.Member(PhysRangedDps)!.ShowsStatus(StatusId.WardensPaean), p.Member(MeleeDpsB)!.ShowsStatus(StatusId.Doom));
        }, On(390f, Start));
        Assert.That((doomed, warded, theOther), Is.EqualTo((false, false, true)));
    }

    // Often one comes off right away, and the other two seconds or so later. A healer who is doomed starts with their own,
    // and each takes one off.
    [Test]
    public void TheHealersTakeTurnsWithTheDooms()
    {
        List<float> first = [], second = [];
        var (own, others) = (0, 0);
        for (var number = 1; number <= 30; number++)
        {
            var had = new Dictionary<PartyRole, float>();
            var kept = new List<(PartyRole Role, float Seconds)>();
            List<(string Healer, float Time)> esunas = [];
            var run = Play(Seed(number), p =>
            {
                foreach (var role in PerRole.All)
                    if (p.Member(role)!.ShowsStatus(StatusId.Doom)) had.TryAdd(role, p.Time);
                    else if (had.Remove(role, out var since)) kept.Add((role, p.Time - since));
            }, On(398f, Start), strat: number % 3, player: MainTank, pin: o => o.Pin(M12sRolls.ArcadianArcanumOn, number % 2 == 0 ? RoleGroup.Supports : RoleGroup.Dps), pinned: false,
                finished: fake => esunas = fake.Timeline.Rows.Where(r => r["kind"] == "ability" && r["id"] == "7568").Select(r => (r["actor"], ShownRun.Number(r, "t"))).ToList());
            Assert.That(run.Deaths, Is.Empty, run.ToString);
            Assert.That(kept, Has.Count.EqualTo(2), run.ToString);
            first.Add(kept[0].Seconds);
            second.Add(kept[1].Seconds);
            if (kept.Any(k => k.Role is RegenHealer or ShieldHealer)) _ = kept[0].Role is RegenHealer or ShieldHealer ? own++ : others++;
            Assert.That(esunas.Select(esuna => esuna.Healer).Distinct().ToList(), Has.Count.EqualTo(2).And.Count.EqualTo(esunas.Count));
        }
        Assert.That(first.Count(seconds => seconds < 2.5f), Is.GreaterThan(7), string.Join(" ", first));
        Assert.That(first.Zip(second, (one, other) => other - one).Average(), Is.InRange(1.6f, 3f), $"{string.Join(" ", first)} | {string.Join(" ", second)}");
        Assert.That(first.Min(), Is.GreaterThan(1f));
        Assert.That(second.Max(), Is.LessThan(7.5f));
        Assert.That(own, Is.GreaterThan(3 * others), $"{own} started with their own, {others} with somebody else's");
    }

    // The other one sees to their own platform's, and whoever left the other one is gone along with whoever had it.
    [Test]
    public void AHealerWhoLeavesADoomDiesWithWhoeverHasIt([Values(RegenHealer, ShieldHealer)] PartyRole idle)
    {
        for (var number = 1; number <= 12; number++)
        {
            var doomed = new HashSet<PartyRole>();
            var run = Play(Seed(number), p =>
            {
                foreach (var role in PerRole.All)
                    if (p.Member(role)!.ShowsStatus(StatusId.Doom)) doomed.Add(role);
                if (p.Time > On(389f, Start) && p.Member(idle) is { StratPath: { } walk } healer && healer.IsAlive()) healer.SetPosition(walk.Position);
            }, On(399f, Start), strat: number % 3, player: idle, pinned: false, pin: o => o.Pin(M12sRolls.ArcadianArcanumOn, number % 2 == 0 ? RoleGroup.Supports : RoleGroup.Dps), takeovers: new Takeover(On(389f, Start), null));
            var left = doomed.Single(role => role.IsFirstOfItsPair() == idle.IsFirstOfItsPair());
            Assert.That(doomed, Has.Count.EqualTo(2));
            Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(new[] { left, idle }.Distinct()), () => $"seed {number}: {run}");
        }
    }

    [Test]
    public void AHealerWhoseDoomSomebodyElseTookOffSeesToTheOtherOne()
    {
        var run = Play(1, p =>
        {
            if (p.Crossed(On(389.7f, Start))) p.Member(MeleeDpsB)!.RemoveStatus(StatusId.Doom);
        }, On(399f, Start), takeovers: new Takeover(On(389.6f, Start), new Vector2(-10.4f, -4.6f)));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    [Test]
    public void TheLastHealerTakesBothOff([Values(RegenHealer, ShieldHealer)] PartyRole dead)
    {
        for (var number = 1; number <= 6; number++)
        {
            var run = Play(Seed(number), p =>
            {
                if (p.Crossed(On(389.7f, Start))) p.Member(dead)!.Die(ActionId.PyreticWurm);
            }, On(399f, Start), strat: number % 3, player: MainTank, pinned: false, pin: o => o.Pin(M12sRolls.ArcadianArcanumOn, RoleGroup.Dps));
            Assert.That(run.Deaths.Where(d => d.StatusId == StatusId.Doom), Is.Empty, () => $"seed {number}: {run}");
        }
    }

    [Test]
    public void AStrayLandingFallsOffTheEdge()
        => Towers(CasterDps).TeleportTo(On(388f, Start), p => TowerWith(p, CasterDps) + new Vector2(0f, 2.5f)).ShouldKill(TheEnvironment, CasterDps);

    // Thrown past the west platform from too far south in the tower, out of sight, and back in the middle of the east one.
    [Test]
    public void ABodyThatFellLiesInTheEast()
    {
        var (fellAt, lowest) = (0f, 0f);
        Vector3 lies = default, shown = default;
        Play(1, p =>
        {
            var who = p.Member(MeleeDpsA)!;
            if (p.Time > On(388.2f, Start) && p.Time < On(M12sIdyllicTowers.ElementsAt, Start))
                who.SetPosition(M12sSplitStage.Towers.MinBy(t => M12sScript.Apart(t, who.Position)) + new Vector3(0f, 0f, 2.5f));
            if (who.IsAlive()) fellAt = p.Time;
            else lowest = MathF.Min(lowest, who.Proxy!.Position.Y);
            (lies, shown) = (who.Position, who.Proxy!.Position - Origin);
        }, On(394.5f, Start));
        Assert.That(fellAt, Is.EqualTo(On(391.5f, Start)).Within(0.2f));
        Assert.That(lowest, Is.LessThan(-20f));
        Assert.That(new[] { lies, shown }, Is.All.Matches<Vector3>(at => Vector3.Distance(at, new Vector3(14f, 0f, 0f)) < 0.1f), $"{lies} {shown}");
    }

    [Test]
    public void TheWindThrowsThemThroughTheAir([Values(CasterDps, RegenHealer)] PartyRole player)
    {
        var heights = new List<(float At, float Height)>();
        Play(1, p =>
        {
            if (p.Time > On(389f, Start)) heights.Add((p.Time, p.Member(CasterDps)!.Proxy!.Position.Y));
        }, On(392f, Start), player: player);
        Assert.That(heights.Max(h => h.Height), Is.InRange(18f, 22f));
        var inTheAir = heights.Where(h => h.Height > 1f).Select(h => h.At).ToList();
        Assert.That(inTheAir[0], Is.EqualTo(On(389.15f, Start)).Within(0.1f));
        Assert.That(inTheAir[^1], Is.EqualTo(On(391.5f, Start)).Within(0.1f));
    }

    [Test]
    public void TheWindCarriesThemToTheOtherPlatform()
    {
        Vector3 before = default, after = default;
        Play(1, p =>
        {
            if (p.Crossed(On(388.9f, Start))) before = p.Member(CasterDps)!.Position;
            if (p.Crossed(On(391.45f, Start))) after = p.Member(CasterDps)!.Position;
        }, On(392f, Start));
        var middle = M12sSplitStage.Towers.MinBy(t => M12sScript.Apart(t, before));
        Assert.That(M12sScript.Apart(before, middle), Is.LessThan(3f));
        Assert.That(M12sScript.Apart(after, middle), Is.EqualTo(25f).Within(0.3f));
        Assert.That(M12sScript.Apart(after, new Vector3(-MathF.CopySign(14f, before.X), 0f, 0f)), Is.LessThan(10f));
    }

    [Test]
    public void TakingAPortentAfterArcadianArcanumDies()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 1185241111, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(401f, Start), PlayerRole = MainTank, WriteArtifactsOnFailure = false,
            Overrides = o => Pin((RollPins)o), Takeovers = [new Takeover(On(383f, Start), null)],
            Probe = p =>
            {
                if (!p.Crossed(On(388.3f, Start))) return;
                p.Member(MainTank)!.SetPosition(p.Member(MeleeDpsA)!.Position);
                p.Member(MeleeDpsA)!.SetPosition(M12sSplitStage.Towers[M12sIdyllicTowersWalks.Own(MeleeDpsA)]);
            },
        });
        Assert.That(run.Deaths.Where(d => d.Role == MainTank).Select(d => d.ActionId), Is.EqualTo(new uint?[] { ActionId.LindwurmsGlare }), run.ToString);
    }

    [Test]
    public void APortentGoesOffOutOfItsHoldersBody()
    {
        Vector3 body = default;
        var shown = Shown(p =>
        {
            if (p.Crossed(On(398f, Start))) p.Member(CasterDps)!.Die(ActionId.PowerGusher);
            if (p.Crossed(On(399.1f, Start))) body = p.Member(CasterDps)!.Position;
        }, On(400f, Start));
        var cones = shown.Of("ability", ActionId.LindwurmsThunder).Select(Where).ToList();
        Assert.That(cones, Has.Count.EqualTo(4));
        Assert.That(cones, Has.Exactly(1).Matches<Vector3>(at => M12sScript.Apart(at, body) < 0.1f), $"{body}");
        Assert.That(shown.Of("ability", ActionId.LindwurmsGlare).Count(), Is.EqualTo(3));
    }

    // M1's own wind tower, nearer to its middle than M1, while the dark one is empty.
    [Test]
    public void WhoeverComesIntoSomebodysTowerDiesAndNotItsOwner()
        => Towers(PhysRangedDps).TeleportTo(On(388.3f, Start), p => TowerWith(p, MeleeDpsA)).ShouldKill(ActionId.UnmitigatedExplosionTowerEmpty, PhysRangedDps).ShouldKillNoOneElse();

    // RH in MT's tower with MT in none: one left theirs, the other had nowhere to go.
    [Test]
    public void WhoeverLeavesTheirTowerEmptyDiesInAnotherOneToo()
        => Towers(RegenHealer).At(On(388.3f, Start), p =>
        {
            var tower = TowerWith(p, MainTank);
            p.Member(RegenHealer)!.SetPosition(new Vector3(tower.X, 0f, tower.Y));
            p.Member(MainTank)!.SetPosition(new Vector3(-14f, 0f, 0f));
        }).FreezeAt(On(388.2f, Start)).ShouldKill(ActionId.UnmitigatedExplosionTowerEmpty, RegenHealer, MainTank).ShouldKillNoOneElse();

    // From the north of the dark tower the line runs away from the earth one in front of it, from the south through it.
    [Test]
    public void AimingTheLineThroughSomebodysTowerKillsWhoeverAimedIt()
        => Towers(PhysRangedDps).TeleportTo(On(388.3f, Start), p => TowerWith(p, PhysRangedDps) - new Vector2(0f, 2f)).ShouldKill(ActionId.LindwurmsDark, PhysRangedDps).ShouldKillNoOneElse();

    // Over the platform, onto somebody who has just left their tower.
    [Test]
    public void AimingTheLineAtSomebodyOnThePlatformKillsWhoeverAimedIt()
        => Towers(PhysRangedDps).TeleportTo(On(388.3f, Start), p => TowerWith(p, PhysRangedDps) + Vector2.Normalize(new Vector2(-14f, 0f) - TowerWith(p, PhysRangedDps)) * 2f)
            .At(On(388.9f, Start), p => p.Member(MainTank)!.SetPosition(new Vector3(-14f, 0f, 0f))).ShouldKill(ActionId.LindwurmsDark, PhysRangedDps).ShouldKillNoOneElse();

    // A step between two checks, and still again by the next one.
    [Test]
    public void AStepWhileHotBloodedDiesBetweenTheChecksToo()
        => Towers(MainTank).TeleportTo(On(391.4f, Start), p => At(p, MainTank) + new Vector2(0f, 1f)).ShouldKill(ActionId.PyreticWurm, MainTank).ShouldKillNoOneElse();

    // Their cone goes to somebody else then, who did everything right.
    [TestCase(MainTank, new[] { MainTank, CasterDps, RegenHealer })]
    [TestCase(RegenHealer, new[] { RegenHealer, PhysRangedDps, CasterDps, MainTank })]
    public void WhoeverIsntThereForTheirConeDies(PartyRole player, PartyRole[] dead)
        => Towers(player).TeleportAt(On(397.5f, Start), new Vector2(-6.5f, 5.5f)).ShouldKill(ActionId.LindwurmsThunder, dead).ShouldKillNoOneElse();

    [Test]
    public void ATankWhoLeavesTheOtherAloneInTheirStackDies()
        => Towers(MainTank).TeleportAt(On(429f, Start), new Vector2(2.5f, -14.9f)).ShouldKill(ActionId.HeavySlamReenacted, MainTank);

    // Three or five are left in their own.
    [Test]
    public void OneTooManyInTheOtherGroupsStackDies([Values(Na, Eu, Jp)] int strat, [Values] bool secondSet)
    {
        var run = Play(1, p =>
        {
            if (p.Crossed(On(secondSet ? 450.8f : 429.85f, Start))) p.Member(MeleeDpsA)!.SetPosition(p.Member(OffTank)!.Position);
        }, On(secondSet ? 453f : 432f, Start), strat);
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { MeleeDpsA }), run.ToString);
    }

    [Test]
    public void TwoWhoSwapStacksLive([Values(Eu, Jp)] int strat)
    {
        var run = Play(1, p =>
        {
            if (!p.Crossed(On(429.85f, Start))) return;
            var (one, two) = (p.Member(MeleeDpsA)!, p.Member(MeleeDpsB)!);
            var (here, there) = (one.Position, two.Position);
            one.SetPosition(there);
            two.SetPosition(here);
        }, On(432f, Start), strat);
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    [Test]
    public void StandingInTwoConesDies()
        => Towers(MainTank).FreezeAt(On(397f, Start)).TeleportTo(On(398.9f, Start), p => At(p, PhysRangedDps)).ShouldKillSomeone(ActionId.LindwurmsThunder);

    [Test]
    public void StandingByABurstingCopyDies()
        => Towers(CasterDps).TeleportAt(On(428.9f, Start), new Vector2(-6f, 8f)).ShouldKill(ActionId.ManaBurstReenacted, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void TakingACopysSlamAloneDies()
    {
        var run = Play(1, p =>
        {
            if (!p.Crossed(On(429.85f, Start))) return;
            p.Member(CasterDps)!.SetPosition(p.Member(OffTank)!.Position);
            foreach (var tank in new[] { MainTank, OffTank }) p.Member(tank)!.SetPosition(new Vector3(2.5f, 0f, -14.9f));
        }, On(432f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(new[] { CasterDps, MainTank, OffTank }), run.ToString);
    }

    [Test]
    public void BeingKickedOnThePlatformDies()
        => Towers(CasterDps).TeleportAt(On(439f, Start), new Vector2(-14f, 2f)).ShouldKill(ActionId.SnakingKickCircle, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingInTheConesOnThePlatformDies()
        => Towers(CasterDps).TeleportAt(On(439f, Start), new Vector2(14f, 6f)).ShouldKill(ActionId.PowerGusher, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void TheMiddleGoesAgainAndAgain([Values(385f, 436.4f)] float before)
        => Towers(CasterDps).TeleportAt(On(before, Start), new Vector2(0f, 2f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingBesideTheCloneOutOfTheTearDies()
        => Towers(CasterDps).TeleportAt(On(454.8f, Start), new Vector2(9f, -7.5f)).ShouldKill(ActionId.PowerGusher, CasterDps).ShouldKillNoOneElse();

    // What went into the tear comes out in the north, and the copies' Lindschrats stand in front of them.
    [Test]
    public void TheClonesComeBackWhereTheirAttacksAre()
    {
        List<Vector3> first = [], second = [];
        Play(1, p =>
        {
            if (p.Crossed(On(428.38f, Start))) first.AddRange(Lindschrats(p));
            if (p.Crossed(On(451f, Start))) second.AddRange(Lindschrats(p));
        }, On(452f, Start));
        foreach (var at in new Vector3[] { new(0f, 0f, -10f), new(10f, 0f, 0f), new(0f, 0f, 10f), new(-10f, 0f, 0f), new(14f, 0f, 0f), new(-14f, 0f, 0f) }) Assert.That(first, Has.Some.Matches<Vector3>(c => M12sScript.Apart(c, at) < 0.1f), $"{at}");
        Assert.That(second, Has.Some.Matches<Vector3>(c => M12sScript.Apart(c, new Vector3(0f, 0f, -7.5f)) < 0.1f));
    }

    // Into the tear, to either platform, and out of the second tear.
    [Test]
    public void TheClonesLookWhereTheyLeap()
    {
        var shown = Shown(_ => { }, On(452f, Start));
        Assert.That(LookWhereTheyLeap(shown, ActionId.IntoTheTear, ActionId.Reposition, ActionId.OutOfTheTear), Is.EqualTo(4));
    }

    // The four that slam jump at the copy in front of them; those that burst stay where they are.
    [Test]
    public void TheReenactedSlamsJumpAtTheCopies()
    {
        var places = new Dictionary<string, Vector3>();
        var shown = Shown(p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>()) places[enemy.EntityId.ToString("X8")] = enemy.Position;
        }, On(449.4f, Start));
        var slams = shown.Of("ability", ActionId.HeavySlamReenactedCast).ToList();
        Assert.That(slams, Has.Count.EqualTo(4));
        foreach (var slam in slams)
        {
            var (from, to) = (Where(slam), places[slam["target"]]);
            Assert.That((MathF.Round(from.Length()), MathF.Round(to.Length())), Is.EqualTo((10f, 14f)));
            Assert.That(Vector3.Normalize(from).X, Is.EqualTo(Vector3.Normalize(to).X).Within(0.01f));
        }
        Assert.That(shown.Of("ability", ActionId.ManaBurstReenactedCast), Is.All.Matches<Dictionary<string, string>>(burst => burst["target"] == burst["actor"]));
    }

    private static readonly Vector3 Origin = new(100f, 0f, 100f);

    private static Vector2 At(ScenarioProbe p, PartyRole role) => p.Member(role)!.Position is var at ? new Vector2(at.X, at.Z) : default;

    private static Vector2 TowerWith(ScenarioProbe p, PartyRole role) => M12sSplitStage.Towers.MinBy(t => M12sScript.Apart(t, p.Member(role)!.Position)) is var at ? new Vector2(at.X, at.Z) : default;

    private static IEnumerable<Vector3> Lindschrats(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Lindschrat).Select(e => e.Position);

    private static ScenarioRun Play(int seed, Action<ScenarioProbe> probe, float until, int strat = Na, IdyllicDreamPlan? plan = null, bool pinned = true, PartyRole player = RegenHealer, Action<RollPins>? pin = null, Action<FakeGame>? finished = null, params Takeover[] takeovers)
        => ScenarioRun.Execute(Fight(Start), strat, seed, Options(probe, until) with
        {
            Overrides = o => { if (pinned) Pin((RollPins)o); pin?.Invoke((RollPins)o); }, Settings = s => ((M12sSettings)s).IdyllicDreamWay = plan, PlayerRole = player, Takeovers = takeovers, Finished = finished,
        });

    private static ShownRun Shown(Action<ScenarioProbe> probe, float until) => ShownRun.Execute(Fight(Start), Na, 1, Options(probe, until));

    private static ScenarioRunOptions Options(Action<ScenarioProbe> probe, float until) => new()
    {
        Start = StartAt(Start), StopAt = until, Overrides = o => Pin((RollPins)o),
        PacketSpawnFrames = (10, 10), Probe = probe, WriteArtifactsOnFailure = false, PlayerRole = RegenHealer,
    };
}
