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

// Pinned for the mistakes: the holes are at the corners, Ravenous Reach goes over the east side, the supports rot, the
// northwest and southeast corners stay safe from the Bursts, and MT is chained to M1, OT to M2, RH to R and SH to C.
public class M12sCurtainCallTests
{
    private const M12sPart Start = M12sPart.CurtainCall;
    private static readonly PartyRole[][] Chained = [[MainTank, MeleeDpsA], [OffTank, MeleeDpsB], [RegenHealer, PhysRangedDps], [ShieldHealer, CasterDps]];

    private static void Pin(RollPins o)
    {
        o.Pin(M12sRolls.CardinalsStay, true);
        o.Pin(M12sRolls.RavenousReachSafe, Direction.E);
        o.Pin(M12sRolls.Rotting, RoleGroup.Supports);
        o.Pin(M12sRolls.SecondBurstsLeave, Direction.NW);
        PinChains(o, shift: 0);
    }

    private static void PinChains(RollPins o, int shift)
    {
        for (var i = 0; i < 4; i++)
        {
            o.Pin(M12sRolls.ChainPairs, Chained[i][0], i + 1);
            o.Pin(M12sRolls.ChainPairs, Chained[(i + shift) % 4][1], i + 1);
        }
    }

    private static NegativeRun<M12sScenario> Call(PartyRole player) => From(Start, player, Pin);

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 283.9f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
        => Clears(strat, Start, 283.9f,
            from rotting in new[] { RoleGroup.Supports, RoleGroup.Dps }
            from safe in new[] { Direction.W, Direction.E }
            from bursts in new[] { Direction.NW, Direction.NE }
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.CardinalsStay, cardinals);
                o.Pin(M12sRolls.Rotting, rotting);
                o.Pin(M12sRolls.RavenousReachSafe, safe);
                o.Pin(M12sRolls.SecondBurstsLeave, bursts);
            }));

    [Test]
    public void EveryPairIsCleared([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 283.9f,
            from shift in Enumerable.Range(0, 4)
            from bursts in new[] { Direction.NW, Direction.NE }
            select (Action<RollPins>)(o =>
            {
                PinChains(o, shift);
                o.Pin(M12sRolls.SecondBurstsLeave, bursts);
            }));

    // From the platforms on, with the holes and everybody where they left them.
    [Test]
    public void EveryoneLivesRightAfterThePlatforms([Values(Na, Eu, Jp)] int strat, [Values] bool cardinals)
    {
        var failed = new List<string>();
        for (var seed = 1; seed <= 4; seed++)
        {
            var run = ScenarioRun.Execute(Fight(M12sPart.Act3), strat, seed, new ScenarioRunOptions
            {
                Start = StartAt(M12sPart.Act3, AfterStart.KeepGoing), StopAt = M12sPull.On(283.9f, M12sPart.Act3), PacketSpawnFrames = (10, 10),
                Overrides = o => ((RollPins)o).Pin(M12sRolls.CardinalsStay, cardinals), WriteArtifactsOnFailure = failed.Count == 0,
            });
            if (!run.Passed) failed.Add(run.ToString());
        }
        Assert.That(failed, Is.Empty, string.Join(Environment.NewLine, failed));
    }

    // -- Mistakes --

    [Test]
    public void StayingInASpotlightDies()
        => Call(CasterDps).FreezeAt(On(243.7f)).ShouldKill(ActionId.PhagocyteSpotlight, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void WalkingIntoAHoleDies()
        => Call(CasterDps).TeleportAt(On(240f), new Vector2(-15f, -8f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StillRottingAfterRavenousReachDies()
        => Call(MainTank).TeleportAt(On(255.5f), new Vector2(-17.5f, -4.2f)).ShouldKill(ActionId.CellDeath, MainTank).ShouldKillNoOneElse();

    [Test]
    public void StandingInRavenousReachWithNothingToLoseDies()
        => Call(MeleeDpsA).TeleportAt(On(255.5f), new Vector2(17.5f, -3f)).ShouldKill(ActionId.RavenousReachCone, MeleeDpsA).ShouldKillNoOneElse();

    [Test]
    public void TwoWhoRottedTooCloseToEachOtherBothDie()
        => Call(RegenHealer).TeleportAt(On(256.5f), new Vector2(9.5f, 10f)).ShouldKill(ActionId.CellShedding, RegenHealer, ShieldHealer).ShouldKillNoOneElse();

    // Their own spot is in the middle there, where the Off Tank stands too.
    [Test]
    public void LeavingTheMiddleForSomeoneElsesSpotIsExplained()
        => Call(RegenHealer).Seed(849923448).TeleportAt(On(256.5f), new Vector2(9.5f, 10f)).BlamedOn(RegenHealer).ShouldKill(ActionId.CellShedding, RegenHealer, ShieldHealer).ShouldKillNoOneElse();

    [Test]
    public void TwoWhoBurstTooCloseToEachOtherBothDie()
        => Call(PhysRangedDps).TeleportAt(On(256.5f), new Vector2(-9.5f, 10f)).ShouldKill(ActionId.DramaticLysisSpread, PhysRangedDps, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingTooCloseToTheOtherHalfDies()
        => Call(MainTank).TeleportAt(On(256.5f), new Vector2(-8f, -2.6f)).ShouldKill(ActionId.DramaticLysisSpread, MainTank).ShouldKillNoOneElse();

    [Test]
    public void NotRunningYourHalfOfTheChainDies()
        => Call(MainTank).FreezeAt(On(262.7f)).ShouldKill(ActionId.DramaticLysisChainRing, MainTank).ShouldKillNoOneElse();

    [Test]
    public void SomeoneLeftWithADeadPartnersChainStillMakesItToTheCorner()
        => Call(MainTank).FreezeAt(On(262.7f)).Seed(166988275).ShouldKill(ActionId.DramaticLysisChainRing, MainTank).ShouldKillNoOneElse();

    [Test]
    public void StandingNextToAnotherChainAsItBreaksDies()
        => Call(RegenHealer).TeleportAt(On(265f), new Vector2(-18.5f, 4.5f)).TeleportAt(On(265.4f), new Vector2(-12.8f, -10.8f)).Seed(1).ShouldKill(ActionId.DramaticLysisChain, RegenHealer).ShouldKillNoOneElse();

    [Test]
    public void StandingInABurstDies()
        => Call(CasterDps).TeleportAt(On(268.5f), new Vector2(0f, 0f)).ShouldKill(ActionId.Burst, CasterDps).ShouldKillNoOneElse();

    // -- Mistakes somebody else dies of --

    [Test]
    public void AnyoneCaughtByAPuddleLeftAwayFromTheOthersTakesWhoLeftItAlong()
        => Call(RegenHealer).TeleportAt(On(243.5f), new Vector2(0f, 1f)).TeleportAt(On(244.5f), new Vector2(-2.5f, -13.1f)).TeleportAt(On(247.2f), new Vector2(4.6f, -12.7f)).MoveBotAt(On(246.2f), MeleeDpsA, new Vector2(0f, 1f))
            .ShouldKill(ActionId.PhagocyteSpotlight, MeleeDpsA, RegenHealer);

    [Test]
    public void SomeoneRottingWhoStandsNextToSomeoneInTheirPlaceDies()
        => Call(MainTank).TeleportAt(On(256.5f), new Vector2(-5.7f, -1.8f)).ShouldKill(ActionId.DramaticLysisSpread, MainTank).ShouldKillNoOneElse();

    [Test]
    public void BreakingYourChainOverANeighbourKillsYouToo()
    {
        var killed = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            float? broke = null;
            var run = ScenarioRun.Execute(Fight(Start), Na, M12sPull.Seed(seed), new ScenarioRunOptions
            {
                Start = StartAt(Start), StopAt = On(269f), PlayerRole = OffTank, WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), Overrides = o => Pin((RollPins)o),
                Takeovers = [new Takeover(On(261f), null)],
                // Just ahead of the main tank for as long as the chain holds, then off to their own place.
                Probe = p =>
                {
                    if (p.Time < On(262.7f) || p.Time > On(267f) || p.Member(OffTank) is not { } me || p.Member(MainTank) is not { } beside || !me.IsAlive() || !beside.IsAlive()) return;
                    if (!me.HasStatus(StatusId.UnbreakableFleshAlpha)) broke ??= p.Time;
                    me.SetPosition(p.Time - broke > 0.2f ? new Vector3(-17f, 0f, -2f) : beside.Position + Vector3.Normalize(beside.Position with { Y = 0f }) * 3.5f);
                },
            });
            var dead = run.Deaths.Where(death => death.ActionId == ActionId.DramaticLysisChain).Select(death => death.Role).ToList();
            if (!dead.Contains(MainTank)) continue;
            killed++;
            Assert.That(dead, Is.EquivalentTo(new[] { MainTank, OffTank }), $"seed {seed}");
        }
        Assert.That(killed, Is.GreaterThan(0));
    }

    // -- What there is to see --

    [Test]
    public void WhoeverOutlivesTheirPartnerKeepsTheChainAndLives()
    {
        var keepsIt = false;
        var shown = Watch(1, p =>
        {
            if (p.Crossed(On(264f))) p.Member(MainTank)!.Die(ActionId.LindwurmAutoAttack);
            if (p.Crossed(On(268.8f))) keepsIt = p.Member(MeleeDpsA)!.IsAlive() && p.Member(MeleeDpsA)!.HasStatus(StatusId.UnbreakableFleshAlpha);
        }, pin: Pin, clears: false);
        var pulses = shown.Of("ability", ActionId.DramaticLysisChainRing).Where(r => ShownRun.Hits(r).Length > 0).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(keepsIt);
            Assert.That(pulses.Select(ShownRun.Hits), Is.Not.Empty.And.All.EqualTo(new[] { shown.IdOf(MeleeDpsA) }));
            Assert.That(At(pulses[0]), Is.EqualTo(268f).Within(0.05f));
        });
    }

    [Test]
    public void AChainBreaksAtTheSameStretchForEveryone([Range(1, 5)] int seed)
    {
        var (start, broke) = (new Dictionary<int, float>(), new Dictionary<int, float>());
        Watch(seed, p =>
        {
            for (var pair = 0; pair < 4; pair++)
            {
                var (one, other) = (p.Member(Chained[pair][0])!, p.Member(Chained[pair][1])!);
                var apart = Vector3.Distance(one.Position, other.Position);
                if (one.HasStatus(StatusId.UnbreakableFleshAlpha) && other.HasStatus(StatusId.UnbreakableFleshAlpha)) start.TryAdd(pair, apart);
                else if (start.TryGetValue(pair, out var from)) broke.TryAdd(pair, apart - from);
            }
        }, pin: Pin);
        Assert.Multiple(() =>
        {
            Assert.That(broke, Has.Count.EqualTo(4));
            Assert.That(broke.Values, Is.All.InRange(24.4f, 25f));
        });
    }

    [TestCase("E", 90f)]
    [TestCase("W", -90f)]
    public void RavenousReachComesFromAcrossAndGoesOverTheOnesRotting(string side, float facing)
    {
        var (safe, rotted) = (side == "E" ? Direction.E : Direction.W, new List<bool>());
        var shown = Watch(1, p =>
        {
            if (p.Crossed(On(257f))) rotted.AddRange(PerRole.All.Select(role => p.Member(role)!.HasStatus(StatusId.RottingFlesh)));
            if (p.Crossed(On(257.8f))) rotted.AddRange(PerRole.All.Select(role => p.Member(role)!.HasStatus(StatusId.RottingFlesh)));
        }, pin: o =>
        {
            Pin(o);
            o.Pin(M12sRolls.RavenousReachSafe, safe);
        });
        var hit = shown.Of("ability", ActionId.RavenousReachCone).Single();
        Assert.Multiple(() =>
        {
            Assert.That(ShownRun.Number(hit, "x") - 100f, Is.EqualTo(-MathF.Sign(facing) * 10f).Within(0.05f));
            Assert.That(float.RadiansToDegrees(ShownRun.Number(hit, "rot")), Is.EqualTo(facing).Within(1f));
            Assert.That(ShownRun.Hits(hit), Is.EquivalentTo(Chained.Select(pair => shown.IdOf(pair[0]))));
            Assert.That(rotted.Take(8).Count(r => r), Is.EqualTo(4));
            Assert.That(rotted.Skip(8), Is.All.False);
        });
    }

    [Test]
    public void TheRotGoesAndTheCellsBurstRightAfterRavenousReachHits([Values(Na, Eu, Jp)] int strat)
    {
        var shown = Watch(1, _ => { }, strat);
        var cone = shown.Of("ability", ActionId.RavenousReachCone).Single();
        var (gone, burst) = (shown.Of("status_lose", StatusId.RottingFlesh).ToList(), shown.Of("ability", ActionId.CellShedding).ToList());
        Assert.Multiple(() =>
        {
            Assert.That(gone.Select(row => row["actor"]), Is.EquivalentTo(ShownRun.Hits(cone)));
            Assert.That(burst.SelectMany(ShownRun.Hits), Is.EquivalentTo(ShownRun.Hits(cone)));
            Assert.That(gone.Select(row => At(row) - At(cone)), Is.All.EqualTo(0.14f).Within(0.04f));
            Assert.That(burst.Select(row => At(row) - At(cone)), Is.All.EqualTo(0.18f).Within(0.04f));
        });
    }

    [Test]
    public void BehindTheHeadIsSafeOnTheSidesTheChoiceNames([Values(M12sPart.Act1, M12sPart.CurtainCall)] M12sPart part, [Values(0, 1)] int pick)
    {
        var choice = (Choice<Direction>)M12sRolls.RavenousReachSafe;
        var shown = ShownRun.Execute(Fight(part), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(part), Overrides = o => ((RollPins)o).Pin(M12sRolls.RavenousReachSafe, choice.Values[pick]), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
        });
        var side = ShownRun.Number(shown.Of("cast", ActionId.RavenousReachCone).Single(), "x") > 100f ? "east" : "west";
        Assert.That(choice.Label, Is.EqualTo("Ravenous Reach safe side"));
        Assert.That(choice.ValueLabels[pick].ToLowerInvariant().Split(", then ").ElementAtOrDefault(part == M12sPart.Act1 ? 0 : 1), Is.EqualTo(side));
    }

    [Test]
    public void TheHolesCloseOnceRavenousReachIsOver([Values] bool cardinals)
    {
        var solid = new List<bool>();
        var hole = cardinals ? new Vector3(-15f, 0f, -10f) : new Vector3(0f, 0f, -10f);
        Watch(1, p =>
        {
            foreach (var at in new[] { 240f, 257.8f, 258f })
                if (p.Crossed(On(at))) solid.Add(!p.World.Children.OfType<SimArenaBoundary>().Single().Shape.IsOutside(hole));
        }, pin: o => o.Pin(M12sRolls.CardinalsStay, cardinals));
        Assert.That(solid, Is.EqualTo(new[] { false, false, true }));
    }

    [Test]
    public void FiveSpotlightsComeUpUnderEveryone([Values(Na, Eu, Jp)] int strat)
    {
        var shown = Watch(1, _ => { }, strat);
        var spotlights = shown.Of("cast", ActionId.PhagocyteSpotlight).GroupBy(r => MathF.Round(At(r), 1)).OrderBy(g => g.Key).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(spotlights.Select(g => g.Count()), Is.EqualTo(new[] { 8, 8, 8, 8, 8 }));
            Assert.That(spotlights.Select(g => At(g.First())), Is.EqualTo(new[] { 243.65f, 245.64f, 247.61f, 249.6f, 251.58f }).Within(0.05f));
        });
    }

    private static float On(float time) => M12sPull.On(time, Start);

    private static float At(Dictionary<string, string> row) => ShownRun.Time(row) - On(0f);

    private static ShownRun Watch(int seed, Action<ScenarioProbe> look, int strat = Na, Action<RollPins>? pin = null, bool clears = true)
    {
        var shown = ShownRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(283.9f), Overrides = o => pin?.Invoke((RollPins)o), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                ((FakeMapEffects)Natives.MapEffects).Loaded = true;
                look(p);
            },
        });
        if (clears) Assert.That(shown.Run.Passed, shown.Run.ToString);
        return shown;
    }
}
