using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ucob;
using AnoMech.Scenarios.Ucob.P1Twintania;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.NegativeRun;
using ActionId = AnoMech.Scenarios.Ucob.UcobConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: 74% at 38.2 s and 44% at 79.8 s; every Fireball on H1; every Generate marks M2 first,
// then M1 (JP's third healer sits in M2 and is never marked: M1, then R); every twister rises under
// MT, ST, H1, H2.
// The opening starts 3 s before the pull. NAUR parks Twintania on (0,-8) facing north to 74%,
// then on (-8,5); the holder stands 4.3 in front of her.
//
//    7.27 Plummet.  11.34 Fireball on H1, lands 16.60.  11.43 Twister: snapshots 13.13, rises 13.82.
//   20.68 Death Sentence on MT, lands 24.65; ST provokes.  27.79 Plummet.
//   38.2 the first neurolink drops on (0,-8).  47.50 Liquid Hell: the farthest (R) walks the rim from
//   bearing 123, the first two drops on one spot, a drop every 1.16 s.  53.20 Generate on M2, who
//   takes that neurolink; the orb sets off 57.52.
public class UcobP1TwintaniaScenarioTests
{
    private const float Pull = P1Timeline.OpeningLead;
    private static readonly P1Pace Pace = new(38.2f, 79.8f);
    private static readonly Vector2 FirstLink = P1Plan.Naur.Spots[0];
    private static readonly Vector2 PastFirstLink = Vector2.Normalize(P1Plan.Naur.Spots[0] - P1Plan.Naur.Spots[1]);

    private static void Pin(RollPins o)
    {
        o.Pin(UcobP1Rolls.Pace, Pace);
        o.Pin(UcobP1Rolls.Fireballs, Enumerable.Repeat(0, UcobP1Rolls.MaxFireballs).ToList());
        o.Pin(UcobP1Rolls.Generates, Enumerable.Repeat(6, UcobP1Rolls.MaxGenerates).ToList());
        o.Pin(UcobP1Rolls.Twisters, Enumerable.Repeat(0, UcobP1Rolls.MaxTwisters).ToList());
    }

    private static NegativeRun<UcobP1TwintaniaScenario> Opening(PartyRole player)
        => Negative<UcobP1TwintaniaScenario>(player).Overrides<RollPins>(Pin);

    private static float FirstLiquidHell
        => P1Timeline.Build(Pace).First(s => s.Kind == P1Kind.LiquidHell).At;

    [Test]
    public void TwintaniaRunsAtNineYalmsUpToTouchingHerTank()
    {
        var track = new List<(float At, Vector2 Spot, float Gap)>();
        ScenarioRun.Execute(typeof(UcobP1TwintaniaScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            Overrides = o => Pin((RollPins)o),
            StopAt = Pull + Pace.SeventyFour + 8f,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == UcobConstants.BNpcBaseId.Twintania) is not { Target: { } tank } boss) return;
                var (spot, holder) = (new Vector2(boss.Position.X, boss.Position.Z), new Vector2(tank.Position.X, tank.Position.Z));
                track.Add((p.Time, spot, Vector2.Distance(spot, holder) - boss.HitboxRadius - tank.HitboxRadius));
            },
        });
        var steps = track.Zip(track.Skip(1), (a, b) => (Speed: Vector2.Distance(a.Spot, b.Spot) / (b.At - a.At), b.Gap)).ToList();
        Assert.That(steps.Max(s => s.Speed), Is.EqualTo(9f).Within(0.2f));
        Assert.That(steps.Last(s => s.Speed > 1f).Gap, Is.EqualTo(0f).Within(0.2f));
    }

    // Seconds from the attack to what it leaves.
    [TestCase("ability", ActionId.LiquidHell, "eobj_spawn", UcobConstants.EObjId.LiquidHell, 1.25f)]
    [TestCase("ability", ActionId.Twister, "eobj_spawn", UcobConstants.EObjId.Twister, 0.37f)]
    [TestCase("cast", ActionId.Generate, "spawn", UcobConstants.BNpcBaseId.Oviform, 0.2f)]
    [TestCase("eobj_spawn", UcobConstants.EObjId.Neurolink, "status_gain", UcobConstants.StatusId.TwintaniasNeurolink, 1.07f)]
    public void WhatAnAttackLeavesShowsOnTime(string kind, uint attack, string shows, uint left, float after)
    {
        var shown = ShownRun.Execute(typeof(UcobP1TwintaniaScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { StopAt = Pull + 60f, Overrides = o => Pin((RollPins)o) });
        Assert.That(shown.SecondsTo(shows, left, kind, attack), Is.EqualTo(after).Within(0.1f), shown.Run.ToString);
    }

    [Test]
    public void PlummetKillsANonTankInFrontOfTwintania()
    {
        Opening(MeleeDpsA)
            .TeleportAt(Pull + 6.5f, to: new(1.5f, -12.5f))
            .ShouldKill(ActionId.Plummet, MeleeDpsA)
            .WindowSays("You were in front of Twintania when she used Plummet.");
    }

    [Test]
    public void ATankLeftWithTwintaniaAfterDeathSentenceDiesToHerAttacks()
    {
        Opening(OffTank)
            .FreezeAt(Pull + 24f)
            .ShouldKill(ActionId.TwintaniaAutoAttack, MainTank)
            .WindowSays("You didn't take Twintania from");
    }

    [Test]
    public void AFireballOnFewerThanFiveKillsThoseUnderIt()
    {
        Opening(RegenHealer)
            .TeleportAt(Pull + 13.6f, to: new(-15f, 10f))
            .ShouldKill(ActionId.Fireball, RegenHealer);
    }

    [Test]
    public void StandingStillOnYourTwisterKills()
    {
        Opening(ShieldHealer)
            .FreezeAt(Pull + 12f)
            .ShouldKill(ActionId.TwisterBurst, ShieldHealer)
            .WindowSays("You stood still when Twister finished.");
    }

    [Test]
    public void StandingByTheLiquidHellBaitKills()
    {
        var first = P1Plan.Naur.ChainSpots(1, 0)[0];
        var nearer = first + Vector2.Normalize(P1Plan.Naur.Spots[1] - first);
        // Out again after both first drops and before the pool burns, so only a drop can kill.
        Opening(CasterDps)
            .TeleportAt(Pull + FirstLiquidHell + 0.2f, to: nearer)
            .TeleportAt(Pull + FirstLiquidHell + 2f, to: -first * 0.5f)
            .ShouldKill(ActionId.LiquidHell, CasterDps)
            .WindowSays("for Liquid Hell.");
    }

    [Test]
    public void StandingInABurningLiquidHellPoolKills()
    {
        Opening(CasterDps)
            .TeleportAt(Pull + FirstLiquidHell + 6f, to: P1Plan.Naur.ChainSpots(1, 0)[0])
            .ShouldKill(ActionId.LiquidHell, CasterDps)
            .WindowSays("You walked into a Liquid Hell pool.");
    }

    [Test]
    public void AHatchOutsideANeurolinkTakesTheWholeParty()
    {
        Opening(MeleeDpsB)
            .TeleportAt(Pull + 55.7f, to: FirstLink + new Vector2(-2f, -2.5f))
            .ShouldKill(ActionId.Hatch, MeleeDpsB)
            .ShouldKill(ActionId.DeepHatch, AllBut(MeleeDpsB))
            .WindowSays("An orb that goes off on somebody outside a neurolink kills the whole party.");
    }

    // M2 leads the orb off between the others, then falls with it still coming.
    [Test]
    public void AnOrbNobodyTakesBurstsOnTheWholeParty()
    {
        Opening(MeleeDpsB)
            .TeleportAt(Pull + 57.3f, to: new(2f, -20f))
            .TeleportAt(Pull + 60.5f, to: new(-8f, -19f))
            .DropBelowArenaAt(Pull + 62f, to: new(-8f, -19f))
            .ShouldKill(TheEnvironment, MeleeDpsB)
            .ShouldKill(ActionId.DeepHatch, AllBut(MeleeDpsB));
    }

    [Test]
    public void AHatchKillsABystanderOutsideTheNeurolink()
    {
        Opening(MeleeDpsA)
            .TeleportAt(Pull + 58.5f, to: FirstLink + PastFirstLink * 3.5f)
            .ShouldKill(ActionId.Hatch, MeleeDpsA)
            .ShouldKillNoOneElse()
            .WindowSays("You were too close to a neurolink when the orb went off in it.");
    }

    // A twister stands square on the healer's way home, and one way round it leads past the orb hatching.
    [TestCase(97538323)]
    [TestCase(97886759)]
    [TestCase(98171843)]
    public void JpHealersKeepOffAHatchWhileTwistersBlockTheWay(int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP1TwintaniaScenario), P1Plan.All.ToList().IndexOf(P1Plan.Jp), seed);
        Assert.That(run.Passed, run.ToString);
    }

    // No clean way out of a twister: both orbs on their way past the healer, a tank's short dodge
    // ending beside their own twister, a caster close enough to one that the stack looked out of reach,
    // and a melee with three of them between them and the stack.
    [TestCase(1, 1118722672)]
    [TestCase(1, 715955990)]
    [TestCase(1, 12261752)]
    [TestCase(0, 382043314)]
    [TestCase(1, 1433663122)]
    [TestCase(2, 882425698)]
    [TestCase(2, 200551403)]
    public void EveryoneLivesThroughATightTwister(int strat, int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP1TwintaniaScenario), strat, seed);
        Assert.That(run.Passed, run.ToString);
    }

    // Twintania stands a little off her spot, so an orb's way to its link comes past her tank.
    [TestCase(127503819)]
    public void HerTankStepsOutOfAnOrbsWay(int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP1TwintaniaScenario), P1Plan.All.ToList().IndexOf(P1Plan.Jp), seed);
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void TwintaniaLeavesALinkAtEachOfHerThreePushes()
    {
        var shown = ShownRun.Execute(typeof(UcobP1TwintaniaScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Overrides = o => Pin((RollPins)o) });
        Assert.That(shown.Run.Passed, shown.Run.ToString);
        Assert.That(shown.Of("eobj_spawn", UcobConstants.EObjId.Neurolink).Count(), Is.EqualTo(3), shown.Run.ToString);
    }

    // JP seats its third healer in M2; the Generates pinned to mark M2 first mark M1 instead.
    [Test]
    public void JpNeverMarksItsThirdHealerForHatch()
    {
        var shown = ShownRun.Execute(typeof(UcobP1TwintaniaScenario), P1Plan.All.ToList().IndexOf(P1Plan.Jp), Random.Shared.Next(), new ScenarioRunOptions
        {
            PlayerRole = CasterDps,
            Overrides = o => Pin((RollPins)o),
            StopAt = Pull + 80f,
        });
        Assert.That(shown.Run.Passed, shown.Run.ToString);
        var marked = shown.Rows.Where(r => r["kind"] is "ac" or "ac_self" && r["id"] == "0x22" && r["p"].Split(',')[0] == $"0x{UcobConstants.LockonId.Generate:X}")
            .Select(r => shown.SeatOf(r["p"].Split(',')[1][2..])).ToList();
        Assert.That(marked, Is.EqualTo(new PartyRole?[] { MeleeDpsA, MeleeDpsA }));
    }
}
