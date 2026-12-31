using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned for the mistakes: the cardinal platforms stay. MT and M1 throw north from the south one, OT and M2 east from
// the west one, RH and R south from the north one, SH and C west from the east one; supports stand southwest on the
// east and west platforms and northwest on the other two.
public class M12sAct3Tests
{
    private const M12sPart Start = M12sPart.Act3;
    private static readonly PartyRole[] Supports = [MainTank, OffTank, RegenHealer, ShieldHealer], Dps = [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static void Pin(RollPins o) => Pin(o, cardinals: true, shift: 0, crossed: false);

    private static void Pin(RollPins o, bool cardinals, int shift, bool crossed)
    {
        o.Pin(M12sRolls.CardinalsStay, cardinals);
        for (var i = 0; i < 4; i++)
        {
            o.Pin(M12sRolls.Arrows, Supports[i], Direction.Cardinal[(i + shift) % 4]);
            o.Pin(M12sRolls.Arrows, Dps[i], Direction.Cardinal[((crossed ? 3 - i : i) + shift) % 4]);
        }
    }

    private static NegativeRun<M12sScenario> Act3(PartyRole player, int strat = Na)
        => Negative<M12sScenario>(Fight(Start), player, strat).Overrides<RollPins>(Pin).From(StartAt(Start));

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 230f);

    [Test]
    public void EveryFloorIsCleared([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
        => Clears(strat, Start, 230f, Enumerable.Range(0, 6).Select(_ => (Action<RollPins>)(o => o.Pin(M12sRolls.CardinalsStay, cardinals))));

    [Test]
    public void EverySeatClearsEveryArrow([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
        => Clears(strat, Start, 230f,
            from shift in Enumerable.Range(0, 4)
            from crossed in new[] { false, true }
            select (Action<RollPins>)(o => Pin(o, cardinals, shift, crossed)));

    [Test]
    public void EveryWayToTakeTheHeadsIsClearedInEveryRegion([Values(Na, Eu, Jp)] int strat, [Values] HeadsPlan heads)
    {
        var failed = new List<string>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var cardinals = seed % 2 == 0;
            var run = ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
            {
                Start = StartAt(Start), StopAt = On(230f), WriteArtifactsOnFailure = failed.Count == 0, PacketSpawnFrames = (10, 10),
                Overrides = o => ((RollPins)o).Pin(M12sRolls.CardinalsStay, cardinals), Settings = s => ((M12sSettings)s).Heads = heads,
            });
            if (!run.Passed) failed.Add(run.ToString());
        }
        Assert.That(failed, Is.Empty, string.Join(Environment.NewLine, failed));
    }

    [Test]
    public void WhoeverFallsBetweenThePlatformsIsPutOnOne([Values] bool cardinals)
    {
        Vector3? put = null;
        ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(208.5f), PlayerRole = CasterDps, GodMode = true, WriteArtifactsOnFailure = false,
            Overrides = o => ((RollPins)o).Pin(M12sRolls.CardinalsStay, cardinals), Takeovers = [new Takeover(On(207.5f), Vector2.Zero, Y: -30f)],
            Probe = p =>
            {
                if (p.Crossed(On(208f))) put = p.Member(CasterDps)!.Position;
            },
        });
        Assert.That(M12sFloors.PlatformsOnly(cardinals).IsOutside(put!.Value with { Y = 0f }), Is.False, $"at {put}");
        Assert.That(put.Value.Y, Is.EqualTo(0f).Within(0.1f));
    }

    // -- Mistakes --

    [Test]
    public void StandingWhereASnakeDivesDies()
        => Act3(CasterDps).TeleportAt(On(201.5f), new Vector2(-17.5f, -12.5f)).ShouldKill(ActionId.GrandEntranceB, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingWhereASnakeComesUpDies()
        => Act3(CasterDps).TeleportAt(On(202.2f), new Vector2(-7.5f, -7.5f)).ShouldKill(ActionId.GrandEntranceRise, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingOnAPieceThatBreaksAwayDies()
        => Act3(CasterDps).TeleportAt(On(205f), new Vector2(0f, 0f)).ShouldKill(ActionId.BringDownTheHouse20, CasterDps);

    [Test]
    public void TheCellsOfSomeoneFallenStillBurstOnWhoeverIsNearThem()
        => Act3(CasterDps).TeleportAt(On(205f), new Vector2(0f, 0f)).ShouldKill(ActionId.BringDownTheHouse20, CasterDps).ShouldKill(ActionId.DramaticLysisMetamitosis, MainTank, PhysRangedDps);

    [Test]
    public void TwoCloseToEachOtherOnAPlatformBothDie()
        => Act3(MeleeDpsA).TeleportAt(On(206f), new Vector2(0f, 10f)).ShouldKill(ActionId.DramaticLysisMetamitosis, MeleeDpsA, MainTank);

    [Test]
    public void LeavingTheSpotOnThePlatformLeavesTwoPlacesEmpty()
        => Act3(MainTank).TeleportAt(On(206f), new Vector2(-4.9f, 9.9f))
            .ShouldKill(ActionId.UnmitigatedExplosionTower, MainTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps);

    [Test]
    public void OneEmptyPlaceIsSurvived()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(212f), WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), Overrides = o => Pin((RollPins)o),
            Probe = p =>
            {
                if (p.Crossed(On(206f))) p.Member(MainTank)!.Die(ActionId.LindwurmAutoAttack);
            },
        });
        Assert.That(run.Deaths.Select(death => death.Role), Is.EqualTo(new[] { MainTank }));
    }

    [Test]
    public void WalkingIntoAHoleDies()
        => Act3(CasterDps).TeleportAt(On(214f), new Vector2(15f, 10f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void AnyoneButATankInTheLineDies()
        => Act3(CasterDps).TeleportAt(On(217f), new Vector2(-9.3f, -12.3f)).ShouldKill(ActionId.SplitScourge, CasterDps);

    [Test]
    public void ATankWhoStaysOutWithNothingOnDies([Values(Na, Eu)] int strat)
        => Act3(MainTank, strat).TeleportAt(On(213f), new Vector2(-9.2f, -14f)).ShouldKill(ActionId.VenomousScourge, MainTank).ShouldKillNoOneElse();

    [Test]
    public void AnUnmitigatedLineKillsTheTank()
        => Act3(MainTank, Jp).WithMitigationChecks().TeleportAt(On(213f), new Vector2(-9.2f, -14f)).ShouldKill(ActionId.SplitScourge, MainTank);

    [Test]
    public void TwoCirclesOnTopOfEachOtherKillBoth()
        => Act3(MeleeDpsB).TeleportAt(On(220.6f), new Vector2(16f, 0f)).ShouldKill(ActionId.VenomousScourge, MeleeDpsB, CasterDps);

    // -- Mistakes somebody else dies of --

    [Test]
    public void ATankWhoIsntAtTheirHeadDiesWithWhoeverGetsTheLine([Values(Na, Eu, Jp)] int strat)
        => DiesToo(OffTank, strat, ActionId.SplitScourge, new Takeover(On(213f), new Vector2(-16f, 2f)));

    [Test]
    public void ATankWhoTurnsTheLineOntoTheOthersDiesToo([Values(Na, Jp)] int strat)
        => DiesToo(MainTank, strat, ActionId.SplitScourge, new Takeover(On(213f), new Vector2(-9.3f, -5f)));

    [Test]
    public void ATankWhoBringsTheirCircleToAMeleeDiesToo()
        => Act3(OffTank, Jp).Overrides<RollPins>(o => Pin(o, cardinals: false, shift: 0, crossed: false)).TeleportAt(On(219f), new Vector2(9.3f, -6.5f))
            .ShouldKill(ActionId.VenomousScourge, OffTank, MeleeDpsB).ShouldKillNoOneElse();

    [Test]
    public void LeavingYourCircleToSomebodyElseKillsYou([Values(Na, Jp)] int strat)
        => Act3(MeleeDpsB, strat).Overrides<RollPins>(o => Pin(o, cardinals: false, shift: 0, crossed: false)).TeleportAt(On(219f), new Vector2(-5f, 1f))
            .ShouldKill(ActionId.VenomousScourge, MeleeDpsB).ShouldKillNoOneElse();

    [Test]
    public void AHealerWhoGoesOutForSomebodysCircleDies()
        => Act3(RegenHealer, Jp).TeleportAt(On(219f), new Vector2(-15f, 3f)).ShouldKill(ActionId.VenomousScourge, RegenHealer).ShouldKillNoOneElse();

    [Test]
    public void TheTanksCanTradeHeads([Values(Na, Jp)] int strat)
        => Assert.That(Astray(MainTank, strat, 1, new Takeover(On(212f), new Vector2(9.2f, -14f)), new Takeover(On(219f), strat == Jp ? new Vector2(9f, -13.8f) : new Vector2(0.7f, -5f))).Deaths, Is.Empty);

    private static void DiesToo(PartyRole who, int strat, uint actionId, Takeover mistake)
    {
        for (var seed = 1; seed <= 4; seed++)
        {
            var dead = Astray(who, strat, seed, mistake).Deaths.Where(death => death.ActionId == actionId).Select(death => death.Role).ToList();
            Assert.That(dead, Has.Count.GreaterThan(1).And.Contains(who), $"seed {seed}");
        }
    }

    private static ScenarioRun Astray(PartyRole who, int strat, int seed, params Takeover[] mistakes)
        => ScenarioRun.Execute(Fight(Start), strat, M12sPull.Seed(seed), new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(224f), PlayerRole = who, WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10),
            Overrides = o => Pin((RollPins)o), Takeovers = mistakes,
        });

    // -- What there is to see --

    [Test]
    public void HeCannotBeHitWhileHeIsUnderTheFloor()
    {
        var shown = Watch(1, _ => { });
        var changes = shown.Of("ac").Where(r => r["id"] == "0x36" && r["actor_name"] == "Lindwurm" && ShownRun.Time(r) > On(190f) && ShownRun.Time(r) < On(230f)).Select(r => (Shown: r["p"].StartsWith("0x1"), At: At(r))).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(changes.Select(c => c.Shown), Is.EqualTo(new[] { false, true }));
            Assert.That(changes.Select(c => c.At), Is.EqualTo(new[] { 198.91f, 211.21f }).Within(0.05f));
        });
    }

    [Test]
    public void TheFloorBreaksUpAndGrowsBackWithHoles([Values] bool cardinals)
    {
        var solid = new Dictionary<float, bool[]>();
        Vector2[] places = [new(0f, -10f), new(15f, -10f), new(0f, 0f), new(8f, 10f)];
        Watch(1, p =>
        {
            foreach (var at in new[] { 205f, 208f, 212f, 229f })
                if (p.Crossed(On(at))) solid[at] = places.Select(place => !p.World.Children.OfType<SimArenaBoundary>().Single().Shape.IsOutside(new Vector3(place.X, 0f, place.Y))).ToArray();
        }, pin: o => o.Pin(M12sRolls.CardinalsStay, cardinals));
        Assert.Multiple(() =>
        {
            Assert.That(solid[205f], Is.All.True);
            Assert.That(solid[208f], Is.EqualTo(new[] { cardinals, !cardinals, false, false }));
            Assert.That(solid[212f], Is.EqualTo(new[] { cardinals, !cardinals, true, true }));
            Assert.That(solid[229f], Is.EqualTo(solid[212f]));
        });
    }

    [Test]
    public void EveryonesCellsLandOnWhoHasTheOppositeArrow([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
    {
        var shown = Watch(1, _ => { }, strat, o => Pin(o, cardinals, shift: 0, crossed: false));
        var landed = shown.Of("ability", ActionId.Metamitosis).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(landed, Has.Count.EqualTo(8));
            Assert.That(landed.Select(At), Is.All.EqualTo(208.82f).Within(0.08f));
            Assert.That(landed.SelectMany(ShownRun.Hits), Is.EquivalentTo(PerRole.All.Select(shown.IdOf)));
            Assert.That(landed.Select(r => ShownRun.Hits(r).Length), Is.All.EqualTo(1));
        });
    }

    [Test]
    public void ThrowingThemHitsNobody()
    {
        var shown = Watch(1, _ => { });
        var thrown = shown.Of("ability", ActionId.MetamitosisArrow).ToList();
        Assert.That(thrown, Has.Count.EqualTo(8));
        Assert.That(thrown.SelectMany(ShownRun.Hits).Where(id => shown.SeatOf(id) is not null), Is.Empty);
    }

    [Test]
    public void WhoeverGoesDownWithTheFloorStillThrowsTheirCells()
    {
        var fell = false;
        var shown = ShownRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(210f), PlayerRole = CasterDps, Overrides = o => Pin((RollPins)o), WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(On(205.5f), new Vector2(8f, 3f))], PacketSpawnFrames = (10, 10),
            Probe = p =>
            {
                if (p.Crossed(On(206.8f))) fell = !p.Member(CasterDps)!.IsAlive();
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(fell);
            Assert.That(shown.Of("ability", ActionId.MetamitosisArrow).Count(), Is.EqualTo(8));
            Assert.That(shown.Of("ability", ActionId.DramaticLysisMetamitosis).Count(), Is.EqualTo(8));
            Assert.That(shown.Of("ability", ActionId.Metamitosis).Select(row => new Vector2(ShownRun.Number(row, "x") - 100f, ShownRun.Number(row, "z") - 100f)).ToList(),
                Has.Count.EqualTo(8).And.Some.Matches<Vector2>(at => Vector2.Distance(at, new Vector2(-22f, 3f)) < 0.2f));
        });
    }

    [Test]
    public void NobodyCanMoveWhileTheirCellsAreInTheAir()
    {
        var bound = new List<bool>();
        Watch(1, p =>
        {
            foreach (var at in new[] { 206.8f, 207.1f, 209.7f, 210.1f })
                if (p.Crossed(On(at))) bound.Add(PerRole.All.All(role => p.Member(role)!.HasStatus(StatusId.Bind)));
        });
        Assert.That(bound, Is.EqualTo(new[] { false, true, true, false }));
    }

    [Test]
    public void TheHeadsComeUpAtBothSidesAndTakeTheNearestAndTheThreeFarthest([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
    {
        var heads = new List<Vector3>();
        var seats = new Dictionary<PartyRole, Vector3>();
        var shown = Watch(2, p =>
        {
            if (p.Crossed(On(214f))) heads.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Head).Select(e => e.Position));
            if (p.Crossed(On(221.13f))) foreach (var role in PerRole.All) seats[role] = p.Member(role)!.Position;
        }, strat, o => o.Pin(M12sRolls.CardinalsStay, cardinals));
        var tanks = new[] { MainTank, OffTank }.Select(shown.IdOf).ToArray();
        Vector3[] at = cardinals ? [new(-15f, 0f, -10f), new(15f, 0f, -10f)] : [new(-15f, 0f, 0f), new(15f, 0f, 0f)];
        var lines = shown.Of("ability", ActionId.SplitScourge).ToList();
        var circles = shown.Of("ability", ActionId.VenomousScourge).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(heads, Is.EquivalentTo(at));
            Assert.That(lines.Select(At), Is.EqualTo(new[] { 218.68f, 218.68f }).Within(0.08f));
            Assert.That(lines.SelectMany(ShownRun.Hits), Is.EquivalentTo(tanks));
            Assert.That(circles, Has.Count.EqualTo(6));
            Assert.That(circles.Select(At), Is.All.EqualTo(221.15f).Within(0.08f));
            Assert.That(circles.SelectMany(ShownRun.Hits).Select(id => shown.SeatOf(id)!.Value),
                Is.EquivalentTo(at.SelectMany(head => seats.OrderByDescending(s => Vector3.Distance(s.Value, head)).Take(3).Select(s => s.Key))));
        });
    }

    [TestCase(HeadsPlan.RunInBothInvulnerable, new[] { MainTank, OffTank })]
    [TestCase(HeadsPlan.RunInMainTankInvulnerable, new[] { MainTank })]
    [TestCase(HeadsPlan.RunInOffTankInvulnerable, new[] { OffTank })]
    [TestCase(HeadsPlan.RunInMitigated, new PartyRole[0])]
    [TestCase(HeadsPlan.StayOutInvulnerable, new[] { MainTank, OffTank })]
    public void TheTanksUseWhatThePlanSays(HeadsPlan heads, PartyRole[] invulnerable)
    {
        ushort[] any = [StatusId.HallowedGround, StatusId.Holmgang, StatusId.LivingDead, StatusId.Superbolide];
        PartyRole[]? seen = null;
        Dictionary<PartyRole, float> fromTheMiddle = [];
        Watch(3, p =>
        {
            if (p.Crossed(On(218.6f))) seen = [.. new[] { MainTank, OffTank }.Where(tank => any.Any(id => p.Member(tank)!.HasStatus(id)))];
            if (p.Crossed(On(221.1f))) foreach (var role in PerRole.All) fromTheMiddle[role] = MathF.Abs(p.Member(role)!.Position.X);
        }, pin: o => o.Pin(M12sRolls.CardinalsStay, true), heads: heads);
        var inTheMiddle = heads == HeadsPlan.StayOutInvulnerable ? new[] { RegenHealer, ShieldHealer } : [MainTank, OffTank];
        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(invulnerable));
            Assert.That(fromTheMiddle.OrderBy(m => m.Value).Take(2).Select(m => m.Key), Is.EquivalentTo(inTheMiddle));
        });
    }

    private static float On(float time) => M12sPull.On(time, Start);

    private static float At(Dictionary<string, string> row) => ShownRun.Time(row) - On(0f);

    private static ShownRun Watch(int seed, Action<ScenarioProbe> look, int strat = Na, Action<RollPins>? pin = null, HeadsPlan? heads = null)
    {
        var shown = ShownRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(230f), Overrides = o => pin?.Invoke((RollPins)o), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Settings = s => ((M12sSettings)s).Heads = heads,
            Probe = p =>
            {
                ((FakeMapEffects)Natives.MapEffects).Loaded = true;
                look(p);
            },
        });
        Assert.That(shown.Run.Passed, shown.Run.ToString);
        return shown;
    }
}
