using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ucob.P4Adds;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// NAUR. Times count from Bahamut's Favor on the adds, as P4Timeline's do. Pinned: M1, M2 and R
// marked by both Generates, a twister under MT, OT, H1 and H2, Twintania falling first.
//
//    9.58 Plummet and five Claws.  12.88 Liquid Hell on R.  18.72 Generate, near orbs hatch ~25.
//   23.89 Twister, locks 25.59.  28.61 the quote: moves at 33.69, 36.80, 39.87.
//   58.19 both busters, land 62.16, the tanks trade.  146.97 Nael at 0.
public class UcobP4AddsScenarioTests
{
    private const float FirstMove = 33.69f;
    private const float SecondMove = 36.8f;
    private const float ThirdMove = 39.87f;

    private static readonly PartyRole[] Straight = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    // `first` at the front of the order, everyone else behind them.
    private static List<PartyRole> Front(params PartyRole[] first) => [.. first, .. Straight.Except(first)];

    private static StartPick Pick(P4Start start, AfterStart then = AfterStart.KeepGoing) => new((int)start + 1, then);

    private static void Pin(RollPins pins)
    {
        foreach (var generate in UcobP4Rolls.Generates) pins.Pin(generate, Front(MeleeDpsA, MeleeDpsB, PhysRangedDps));
        foreach (var twisters in UcobP4Rolls.Twisters) pins.Pin(twisters, Front());
        pins.Pin(UcobP4Rolls.FirstToFall, P4Add.Twintania);
    }

    private static float At(float fightTime) => fightTime - P4Timeline.OriginOf(P4Start.LiquidHell1);

    private static float AtLoop(float fightTime) => fightTime - P4Timeline.OriginOf(P4Start.Busters);

    private static NegativeRun<UcobP4AddsScenario> Opening(PartyRole player, P4Quote? quote = null, Action<RollPins>? more = null)
        => Negative<UcobP4AddsScenario>(player).Overrides<RollPins>(pins =>
        {
            Pin(pins);
            if (quote is not null) pins.Pin(UcobP4Rolls.FirstQuote, quote);
            more?.Invoke(pins);
        });

    private static ScenarioRun Ending(int fallsApart, Action<ScenarioProbe> probe, float? stopAt = null, int strat = 0)
        => ScenarioRun.Execute(typeof(UcobP4AddsScenario), strat, 7919, new ScenarioRunOptions
        {
            Start = Pick(P4Start.Busters),
            StopAt = stopAt,
            Probe = probe,
            Overrides = o =>
            {
                Pin((RollPins)o);
                ((RollPins)o).Pin(UcobP4Rolls.FallsApart, fallsApart);
            },
        });

    private static SimEnemy? Enemy(ScenarioProbe probe, uint baseId) => probe.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == baseId);

    [Test]
    public void EveryStartPlaysUnderTheAddsSky([Values] P4Start start)
    {
        var run = ScenarioRun.Execute(typeof(UcobP4AddsScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = 3f });
        Assert.That(run.Passed, run.ToString);
        var weather = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.Where(r => r["kind"] == "weather").Select(r => r["id"]).Distinct();
        Assert.That(weather, Is.EqualTo(new[] { "31" }));
    }

    [Test]
    public void StayingOutForAQuotesLunarDynamoKills()
    {
        Opening(ShieldHealer, P4Quote.InOutSpread)
            .TeleportAt(At(FirstMove - 1f), to: new(-4f, 2f))
            .ShouldKill(ActionId.LunarDynamo, ShieldHealer)
            .WindowSays("The quote was in (“moon”), then out (“iron”), then spread");
    }

    [Test]
    public void StayingInForAQuotesIronChariotKills()
    {
        Opening(ShieldHealer, P4Quote.OutStackSpread)
            .TeleportAt(At(FirstMove - 1f), to: new(8f, -3f))
            .ShouldKill(ActionId.IronChariot, ShieldHealer)
            .WindowSays("The quote was out (“iron”), then stack");
    }

    [Test]
    public void AQuotesThermionicBeamOnAPlayerAloneKillsThem()
    {
        Opening(ShieldHealer, P4Quote.OutStackSpread, o => o.Pin(UcobP4Rolls.FirstBeam, Front(ShieldHealer)))
            .TeleportAt(At(SecondMove - 0.6f), to: new(-10f, 10f))
            .ShouldKill(ActionId.ThermionicBeam, ShieldHealer);
    }

    [Test]
    public void StandingWithAQuotesRavenDiveTargetKills()
    {
        Opening(CasterDps, P4Quote.InOutSpread, o => o.Pin(UcobP4Rolls.FirstRavenDive, Front(RegenHealer)))
            .FreezeAt(At(ThirdMove - 0.3f))
            .At(At(ThirdMove - 0.3f), p => p.Member(CasterDps)!.SetPosition(p.Member(RegenHealer)!.Position))
            .ShouldKillSomeone(ActionId.RavenDive);
    }

    // Seconds from the attack to what it leaves.
    [TestCase("ability", ActionId.LiquidHell, "eobj_spawn", EObjId.LiquidHell, 1.25f)]
    [TestCase("ability", ActionId.Twister, "eobj_spawn", EObjId.Twister, 0.37f)]
    [TestCase("cast", ActionId.Generate, "spawn", BNpcBaseId.Oviform, 0.2f)]
    public void WhatAnAttackLeavesShowsOnTime(string kind, uint attack, string shows, uint left, float after)
    {
        var shown = ShownRun.Execute(typeof(UcobP4AddsScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { StopAt = At(28f), Overrides = o => Pin((RollPins)o) });
        Assert.That(shown.SecondsTo(shows, left, kind, attack), Is.EqualTo(after).Within(0.1f), shown.Run.ToString);
    }

    // NAUR's melee 2 and LPDU's stand in for a caster who takes a Hatch.
    [Test]
    public void NoTwoPlayersMakeForOneTwisterSpot([Values(0, 2)] int strat)
    {
        var closest = float.MaxValue;
        var run = ScenarioRun.Execute(typeof(UcobP4AddsScenario), strat, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(P4Start.Busters),
            StopAt = AtLoop(P4Timeline.Twisters[2] + 5f),
            Overrides = o =>
            {
                Pin((RollPins)o);
                foreach (var generate in UcobP4Rolls.Generates) ((RollPins)o).Pin(generate, Front(CasterDps, MeleeDpsA, PhysRangedDps));
            },
            Probe = p =>
            {
                if (p.Time < AtLoop(P4Timeline.Twisters[2] + 1f) || p.Time > AtLoop(P4Timeline.Twisters[2] + P4Timeline.TwisterLocksAfterCast)) return;
                if (p.Member(CasterDps) is { } caster && p.Member(MeleeDpsB) is { } melee) closest = MathF.Min(closest, Vector3.Distance(caster.Position, melee.Position));
            },
        });
        Assert.That(run.Passed, run.ToString);
        Assert.That(closest, Is.GreaterThan(6f), run.ToString);
    }

    [Test]
    public void OrbsSetOffOnTime()
    {
        var shown = ShownRun.Execute(typeof(UcobP4AddsScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { StopAt = At(25f), Overrides = o => Pin((RollPins)o) });
        var generate = shown.Of("cast", ActionId.Generate).Select(ShownRun.Time).First();
        var orbs = shown.Of("spawn", BNpcBaseId.Oviform).Select(s => s["actor"]).ToList();
        var steps = orbs.Select(orb => shown.Of("move").Where(m => m["actor"] == orb).Select(ShownRun.Time).First() - generate).ToList();
        Assert.That(steps, Has.Count.EqualTo(3));
        Assert.That(steps, Is.All.EqualTo(4.24f).Within(0.1f), shown.Run.ToString);
    }

    [Test]
    public void AHatchAwayFromANeurolinkTakesTheWholeParty()
    {
        Opening(MeleeDpsA)
            .TeleportAt(At(22.5f), to: new(-19f, 6f))
            .ShouldKill(ActionId.Hatch, MeleeDpsA)
            .ShouldKill(ActionId.DeepHatch, AllBut(MeleeDpsA))
            .WindowSays("The Generate marker was yours");
    }

    [Test]
    public void StayingWhereATwisterRisesKills()
    {
        Opening(RegenHealer)
            .FreezeAt(At(P4Timeline.Twisters[0] + 1.3f))
            .ShouldKill(ActionId.TwisterBurst, RegenHealer)
            .WindowSays("You stood still when Twister finished.");
    }

    // In the second one the twister throws somebody through an orb.
    [TestCase(443594630)]
    [TestCase(57592906)]
    public void WhoeverMakesRoomForSomeoneStandingStillIsNotToBlame(int seed)
        => Opening(RegenHealer).Seed(seed).FreezeAt(At(P4Timeline.Twisters[0] + 1.3f)).ShouldKill(ActionId.TwisterBurst, RegenHealer).WindowSays("You stood still when Twister finished.");

    // The first pool burns from 15.98 to 25.93; the last drop, on R, is out by 17.52.
    [Test]
    public void StandingInALiquidHellPoolKills()
    {
        var pool = Vector3.Zero;
        Opening(CasterDps)
            .At(At(P4Timeline.LiquidHells[0]), p => pool = p.Member(PhysRangedDps)!.Position)
            .FreezeAt(At(19f))
            .At(At(19f), p => p.Member(CasterDps)!.SetPosition(pool))
            .ShouldKill(ActionId.LiquidHell, CasterDps)
            .WindowSays("You walked into a Liquid Hell pool.");
    }

    [Test]
    public void StandingByTheLiquidHellBaitKills()
    {
        Opening(CasterDps)
            .FreezeAt(At(15f))
            .At(At(15f), p => p.Member(CasterDps)!.SetPosition(p.Member(PhysRangedDps)!.Position))
            .ShouldKill(ActionId.LiquidHell, CasterDps)
            .WindowSays("for Liquid Hell.");
    }

    [Test]
    public void ATankLeftWithTwintaniaAfterDeathSentenceDiesToHerAttacks()
    {
        Opening(OffTank)
            .FreezeAt(At(P4Timeline.DeathSentences[0] + 3f))
            .ShouldKill(ActionId.TwintaniaAutoAttack, MainTank)
            .WindowSays("You didn't take Twintania from");
    }

    [Test]
    public void ATankLeftWithNaelAfterRavensbeakDiesToHerAttacks()
    {
        Opening(MainTank)
            .FreezeAt(At(P4Timeline.Ravensbeaks[0] + 3f))
            .ShouldKill(ActionId.NaelAutoAttack, OffTank)
            .WindowSays("You didn't take Nael from");
    }

    // The one left standing casts its Fury as the other falls, and only a slow kill lets it finish.
    [TestCase(0, false, false)]
    [TestCase(10, true, false)]
    [TestCase(30, true, true)]
    public void TheAddLeftStandingTurnsToItsFury(int fallsApart, bool casts, bool finishes)
    {
        var cast = false;
        var finished = false;
        var run = Ending(fallsApart, p =>
        {
            if (Enemy(p, BNpcBaseId.NaelDeusDarnus) is not { } nael) return;
            cast |= nael.IsCasting && p.Time > AtLoop(P4Timeline.NaelFalls - 4.5f);
            finished |= nael.HasStatus(StatusId.VulnerabilityDown);
        }, AtLoop(P4Timeline.NaelFalls + 3f));
        Assert.That(run.Passed, run.ToString);
        Assert.That((cast, finished), Is.EqualTo((casts, finishes)));
    }

    // It ends there, before Teraflare knocks everyone down, whichever of them goes last.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void ItEndsWithBothAddsDownAndEveryoneOnTheirFeet(int strat)
    {
        List<PartyRole> standing = [];
        var left = 2;
        var run = Ending(30, p =>
        {
            left = new[] { BNpcBaseId.Twintania, BNpcBaseId.NaelDeusDarnus }.Count(add => Enemy(p, add) is { Dead: false });
            standing = [.. Straight.Where(role => p.Member(role) is { MovementLocked: false } member && member.IsAlive())];
        }, strat: strat);
        Assert.That(run.Passed, run.ToString);
        Assert.That(left, Is.Zero);
        Assert.That(standing, Is.EqualTo(Straight));
    }

    // Rolls that once had OT step onto the spot MT's twister was about to rise from, or left H2 standing between two
    // twisters until Lunar Dynamo: they still clear.
    [TestCase(1, 100595057)]
    [TestCase(2, 707834185)]
    public void OnceFailingRollsClear(int strat, int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP4AddsScenario), strat, seed);
        Assert.That(run.Passed, Is.True, run.ToString);
    }
}
