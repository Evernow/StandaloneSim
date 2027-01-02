using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ucob.P2Nael;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using ActionId = AnoMech.Scenarios.Ucob.UcobConstants.ActionId;

namespace AnoMech.Tests;

// NAUR from Bahamut's Favor (fight 5 s, Nael held on (0,9), the party in her hitbox on (0,5.3),
// out for Iron Chariot on (0,-3.5)). Pinned: the first quote In then Out; Chain Lightning on M1 and
// M2; Dooms on MT then OT; every Wings on C; the Fireballs on C, M1, MT; M1 iced last of the first
// eight, so the Fireball it takes alone leaves it Firescorched past the third.
//
//   16.20 Chain Lightning: M1 and M2 struck from 17.23, the splashes snapshot 22.26.
//   22.40 Lunar Dynamo.  25.50 Iron Chariot (or the Thermionic Beam of In then Stack).
//   26.29 Deathstorm, Doom from 27.32 (MT 6 s, OT 10 s).  26.35 Wings on C, lands 29.34.
//   30.50 the second Wings, its cleanse OT's from 35.49.
//   43.40 the second Fireball on M1, alone.  69.57 the third, which M1 sits out.
// From Cauterize (fight 112.65 s, MT holding Nael): the marks on ST, H1, H2; the dragons
// clockwise from north as Firehorn, Iceclaw, Thunderwing (east, diving the second mark at 128.85,
// landing 132.82), Tail of Darkness, Fang of Light.
public class UcobP2NaelScenarioTests
{
    private const float QuotesStart = 5f;
    private const float DivebombsStart = 112.65f;
    private static readonly Vector2 Anchor = new(0f, 5.3f);

    private static float Quotes(float fightTime) => fightTime - QuotesStart;

    private static float Opening(float fightTime) => fightTime - P2Timeline.MusicChanges;

    private static float Divebombs(float fightTime) => fightTime - DivebombsStart;

    private static StartPick Pick(P2Start start, AfterStart then = AfterStart.KeepGoing) => new((int)start + 1, then);

    private static void Pin(RollPins o)
    {
        o.Pin(UcobP2Rolls.FirstQuote, P2Quote.InOut);
        o.Pin(UcobP2Rolls.Thunders, Enumerable.Repeat(22, 4).ToList());
        o.Pin(UcobP2Rolls.Dooms, Enumerable.Repeat(0, 3).ToList());
        o.Pin(UcobP2Rolls.Wings, Enumerable.Repeat(7, UcobP2Rolls.WingsCount).ToList());
        o.Pin(UcobP2Rolls.FireOrder, [CasterDps, MeleeDpsA, MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsB, PhysRangedDps]);
        o.Pin(UcobP2Rolls.IceOrder, [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsB, PhysRangedDps, CasterDps, MeleeDpsA]);
    }

    private static NegativeRun<UcobP2NaelScenario> FromQuotes(PartyRole player, Action<RollPins>? more = null)
        => Negative<UcobP2NaelScenario>(player).From(Pick(P2Start.BahamutsFavor)).Overrides<RollPins>(o =>
        {
            Pin(o);
            more?.Invoke(o);
        });

    // Every start opens on or after the sky turns at the music, 3.1 s before Heavensfall lands.
    [Test]
    public void EveryStartPlaysUnderNaelsSky([Values] P2Start start)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = 3f });
        Assert.That(run.Passed, run.ToString);
        var weather = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.Where(r => r["kind"] == "weather").Select(r => r["id"]).Distinct();
        Assert.That(weather, Is.EqualTo(new[] { "21" }));
    }

    [Test]
    public void StandingInTheMiddleForHeavensfallKills()
    {
        Negative<UcobP2NaelScenario>(CasterDps)
            .TeleportAt(Opening(P2Timeline.Heavensfall - 0.7f), to: new(0f, 2f))
            .ShouldKill(ActionId.Heavensfall, CasterDps)
            .ShouldKillNoOneElse()
            .WindowSays("You were too close to the middle for Heavensfall.");
    }

    // 13 degrees off the north slice's middle, two short of its edge; on into a gap for the second set.
    [Test]
    public void StandingNearTheEdgeOfAThermionicBurstSliceKills()
    {
        Negative<UcobP2NaelScenario>(CasterDps)
            .TeleportAt(Opening(P2Timeline.ThermionicBursts[0]), to: new(3.4f, -14.6f))
            .TeleportAt(Opening(P2Timeline.ThermionicBursts[0] + 3.6f), to: new(0f, -15f))
            .ShouldKill(ActionId.ThermionicBurst, CasterDps)
            .WindowSays("slices");
    }

    // Seconds from the first Wings of Salvation's cast bar.
    [TestCase(ActionId.ChainLightning, -10.13f)]
    [TestCase(ActionId.Iceball, -7.13f)]
    [TestCase(ActionId.LunarDynamo, -3.95f)]
    [TestCase(ActionId.IronChariot, -0.85f)]
    [TestCase(ActionId.NaelFireball, 1.9f)]
    public void AttacksWithoutACastBarKeepTheirPlaceBetweenTheCastBars(uint attack, float fromWings)
    {
        var shown = ShownRun.Execute(typeof(UcobP2NaelScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(P2Start.BahamutsFavor), StopAt = Quotes(30f), Overrides = o => Pin((RollPins)o) });
        var wings = shown.Of("cast", ActionId.WingsOfSalvation).Select(ShownRun.Time).First();
        Assert.That(shown.Of("ability", attack).Select(ShownRun.Time).First() - wings, Is.EqualTo(fromWings).Within(0.1f), shown.Run.ToString);
    }

    // Seconds from the attack to what it leaves.
    [TestCase(P2Start.BahamutsFavor, "ability", ActionId.WingsOfSalvation, "eobj_spawn", EObjId.WingsCleanse, 0.9f)]
    [TestCase(P2Start.Cauterize, "ability", ActionId.Hypernova, "eobj_spawn", EObjId.HypernovaPuddle, 1.35f)]
    [TestCase(P2Start.Heavensfall, "cast", ActionId.BahamutsFavor, "spawn", BNpcBaseId.Firehorn, 0.27f)]
    [TestCase(P2Start.Heavensfall, "cast", ActionId.BahamutsFavor, "status_gain", StatusId.DamageUp, 3.8f)]
    public void WhatAnAttackLeavesShowsOnTime(P2Start start, string kind, uint attack, string shows, uint left, float after)
    {
        var shown = ShownRun.Execute(typeof(UcobP2NaelScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = 30f, Overrides = o => Pin((RollPins)o) });
        Assert.That(shown.SecondsTo(shows, left, kind, attack), Is.EqualTo(after).Within(0.1f), shown.Run.ToString);
    }

    [TestCase(P2Start.Heavensfall, 8)]
    [TestCase(P2Start.Cauterize, 4)]
    public void EveryMeteorStreamComesFromACopyOfNael(P2Start start, int streams)
    {
        var shown = ShownRun.Execute(typeof(UcobP2NaelScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(start),
            StopAt = 30f,
            Overrides = o => ((RollPins)o).Pin(UcobP2Rolls.DivebombQuote, P2Quote.MeteorDive),
        });
        var casters = shown.Of("ability", ActionId.MeteorStream).Select(shown.BaseOf).ToList();
        Assert.That(casters, Is.EqualTo(Enumerable.Repeat(BNpcBaseId.NaelGeminus.ToString(), streams)), shown.Run.ToString);
    }

    // The main tank, first to be Doomed, stands in the circle from the moment it shows.
    [Test]
    public void ACleanseTakesADoomOnlyOnceItWorks()
    {
        float? shows = null, taken = null;
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(P2Start.BahamutsFavor),
            StopAt = Quotes(33f),
            Overrides = o => Pin((RollPins)o),
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEventObject>().FirstOrDefault(o => o.EObjRowId == EObjId.WingsCleanse) is not { } cleanse || p.Member(MainTank) is not { } tank) return;
                shows ??= p.Time;
                if (!tank.HasStatus(StatusId.Doom)) taken ??= p.Time;
                else tank.SetPosition(cleanse.Position);
            },
        });
        Assert.That(taken - shows, Is.EqualTo(1.1f).Within(0.15f), run.ToString);
    }

    [Test]
    public void NaelHoldsHerAttacksWhileTheDragonsDive()
    {
        var shown = ShownRun.Execute(typeof(UcobP2NaelScenario), strat: 0, seed: 1, new ScenarioRunOptions { Start = Pick(P2Start.Cauterize) });
        var attacks = shown.Of("ability", ActionId.NaelAutoAttack).Select(ShownRun.Time).ToList();
        Assert.That(attacks.Where(t => t < Divebombs(121.9f)), Is.Not.Empty);
        Assert.That(attacks.Where(t => t > Divebombs(122.5f) && t < Divebombs(137f)), Is.Empty);
        Assert.That(attacks.First(t => t > Divebombs(137f)), Is.LessThan(Divebombs(138.5f)));
    }

    [Test]
    public void StayingOutForLunarDynamoKills()
    {
        FromQuotes(ShieldHealer)
            .TeleportAt(Quotes(21.5f), to: new(0f, -10f))
            .ShouldKill(ActionId.LunarDynamo, ShieldHealer)
            .WindowSays("The quote was in (“moon”), then out (“iron”).");
    }

    [Test]
    public void StayingInForIronChariotKills()
    {
        FromQuotes(ShieldHealer)
            .TeleportAt(Quotes(24.5f), to: Anchor)
            .ShouldKill(ActionId.IronChariot, ShieldHealer)
            .WindowSays("for Iron Chariot.");
    }

    [Test]
    public void ThermionicBeamOnAPlayerAloneKillsThem()
    {
        FromQuotes(ShieldHealer, o =>
            {
                o.Pin(UcobP2Rolls.FirstQuote, P2Quote.InStack);
                o.Pin(UcobP2Rolls.Beams, Enumerable.Repeat((int)ShieldHealer, UcobP2Rolls.MaxBeams).ToList());
            })
            .TeleportAt(Quotes(24.5f), to: new(0f, -10f))
            .ShouldKill(ActionId.ThermionicBeam, ShieldHealer);
    }

    [Test]
    public void ThermionicBeamOnFiveKillsThem()
    {
        FromQuotes(ShieldHealer, o =>
            {
                o.Pin(UcobP2Rolls.FirstQuote, P2Quote.InStack);
                o.Pin(UcobP2Rolls.Beams, Enumerable.Repeat((int)MainTank, UcobP2Rolls.MaxBeams).ToList());
            })
            .TeleportAt(Quotes(24.5f), to: new(0f, -10f))
            .MoveBotAt(Quotes(24.5f), CasterDps, to: new(-4f, -10f))
            .MoveBotAt(Quotes(24.5f), PhysRangedDps, to: new(4f, -10f))
            .ShouldKill(ActionId.ThermionicBeam, AllBut(ShieldHealer, CasterDps, PhysRangedDps));
    }

    // Everyone but Nael's tank can draw it: here it falls on the other tank.
    [Test]
    public void StandingWithRavenDivesTargetKills()
    {
        FromQuotes(ShieldHealer, o =>
            {
                o.Pin(UcobP2Rolls.ThirdQuote, P2Quote.SpreadOut);
                o.Pin(UcobP2Rolls.RavenDives, Enumerable.Repeat(0, UcobP2Rolls.MaxRavenDives).ToList());
            })
            .FreezeAt(Quotes(83.9f))
            .At(Quotes(83.9f), p => p.Member(ShieldHealer)!.SetPosition(p.Member(MainTank)!.Position))
            .ShouldKill(ActionId.RavenDive, ShieldHealer)
            .WindowSays("for Raven Dive.");
    }

    [Test]
    public void StandingWithTheTankForDalamudDiveKills()
    {
        Negative<UcobP2NaelScenario>(ShieldHealer)
            .FreezeAt(Opening(-2.3f))
            .At(Opening(-2.3f), p => p.Member(ShieldHealer)!.SetPosition(p.Member(OffTank)!.Position))
            .ShouldKill(ActionId.DalamudDive, ShieldHealer)
            .WindowSays("for Dalamud Dive.");
    }

    // The first four land on MT, ST, H1 and H2.
    [Test]
    public void StandingTogetherForMeteorStreamKills()
    {
        Negative<UcobP2NaelScenario>(ShieldHealer)
            .Overrides<RollPins>(o => o.Pin(UcobP2Rolls.Meteors, 0))
            .FreezeAt(Opening(-8.3f))
            .At(Opening(-8.3f), p => p.Member(ShieldHealer)!.SetPosition(p.Member(RegenHealer)!.Position))
            .ShouldKill(ActionId.MeteorStream, RegenHealer, ShieldHealer)
            .WindowSays("for Meteor Stream.");
    }

    // H2 is iced at 25.36 and again at 66.95, and stays out of both Fireballs between.
    [Test]
    public void ASecondIceballOnAnIcebittenPlayerKills()
    {
        FromQuotes(CasterDps)
            .MoveBotAt(Quotes(27.7f), ShieldHealer, to: new(0f, -14f))
            .MoveBotAt(Quotes(42.85f), ShieldHealer, to: new(0f, -14f))
            .ShouldKill(ActionId.Iceball, ShieldHealer);
    }

    [Test]
    public void AThunderstruckPlayerInTheStackKillsEveryoneAroundThem()
    {
        // Any earlier and they run from the Thunderstruck player.
        FromQuotes(MeleeDpsA)
            .TeleportAt(Quotes(P2Timeline.ChainLightnings[0] + P2Timeline.SplashAfterChain - 0.2f), to: Anchor)
            .ShouldKill(ActionId.ChainLightningSplash, MainTank, OffTank, RegenHealer, ShieldHealer, PhysRangedDps, CasterDps)
            .WindowSays("You brought the lightning to");
    }

    [Test]
    public void DoomRunsOutOnWhoeverSkipsTheirCleanse()
    {
        FromQuotes(OffTank)
            .TeleportAt(Quotes(31f), to: new(-15f, 0f))
            .ShouldKill(ActionId.Deathstorm, OffTank)
            .WindowSays("You didn't get into the white circle for your Doom.");
    }

    [Test]
    public void WingsOfSalvationKillsWhoeverStaysUnderIt()
    {
        FromQuotes(CasterDps)
            .FreezeAt(Quotes(26.5f))
            .ShouldKill(ActionId.WingsOfSalvation, CasterDps)
            .WindowSays("You didn't get out of Wings of Salvation.");
    }

    [Test]
    public void TheSecondFireballsTargetJoiningTheThirdDies()
    {
        FromQuotes(MeleeDpsA)
            .FreezeAt(Quotes(68.8f))
            .At(Quotes(68.8f), p => p.Member(MeleeDpsA)!.SetPosition(p.Member(MainTank)!.Position))
            .ShouldKill(ActionId.NaelFireball, MeleeDpsA)
            .WindowSays("You stood in the fire stack with Firescorched.");
    }

    [Test]
    public void ATankLeftWithNaelAfterRavensbeakDiesToHerAttacks()
    {
        FromQuotes(MainTank)
            .FreezeAt(Quotes(P2Timeline.Ravensbeaks[0] + 3f))
            .ShouldKill(ActionId.NaelAutoAttack, OffTank)
            .WindowSays("You didn't take Nael from");
    }

    // From once everyone has settled for it until two seconds before it snapshots.
    [Test]
    public void ThePartyStandsStillWhileTheSecondFireballsTargetWalksOut([Values(0, 1, 2)] int strat)
    {
        var walked = new Dictionary<PartyRole, float>();
        var last = new Dictionary<PartyRole, Vector2>();
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), strat, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(P2Start.BahamutsFavor),
            StopAt = Quotes(40.9f),
            Overrides = o => Pin((RollPins)o),
            Probe = p =>
            {
                if (p.Time < Quotes(39.1f)) return;
                foreach (var role in Enum.GetValues<PartyRole>().Where(r => r != MeleeDpsA))
                {
                    if (p.Member(role) is not { } member) continue;
                    var at = new Vector2(member.Position.X, member.Position.Z);
                    if (last.TryGetValue(role, out var before)) walked[role] = walked.GetValueOrDefault(role) + Vector2.Distance(before, at);
                    last[role] = at;
                }
            },
        });
        Assert.That(walked, Has.Count.EqualTo(7));
        Assert.That(walked.Where(w => w.Value > 4f), Is.Empty, run.ToString);
    }

    [Test]
    public void StandingInAHypernovaPuddleKills()
    {
        Negative<UcobP2NaelScenario>(OffTank).From(Pick(P2Start.Cauterize))
            .Overrides<RollPins>(o => o.Pin(UcobP2Rolls.Marks, 0))
            .FreezeAt(Divebombs(122.35f))
            .ShouldKill(ActionId.Hypernova, OffTank);
    }

    // She follows her tank, so one walking off with Chain Lightning takes her along.
    [Test]
    public void NaelStaysWhereSheIsHeldWhenHerTankIsStruck([Values(0, 1, 2)] int strat)
    {
        var mine = Enumerable.Range(0, 28).First(i => UcobP2Rolls.Pairs[i].Select(s => UcobP2Rolls.Everyone[s]).ToList() is var struck && struck.Contains(OffTank) && !struck.Contains(MainTank));
        var furthest = 0f;
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), strat, 1, new ScenarioRunOptions
        {
            Start = Pick(P2Start.BahamutsFavor),
            StopAt = Quotes(P2Timeline.ChainLightnings[1] + P2Timeline.SplashAfterChain),
            Overrides = o =>
            {
                Pin((RollPins)o);
                ((RollPins)o).Pin(UcobP2Rolls.Thunders, Enumerable.Repeat(mine, 4).ToList());
            },
            Probe = p =>
            {
                if (p.Time < Quotes(P2Timeline.ChainLightnings[1]) || p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.NaelDeusDarnus) is not { } nael) return;
                furthest = MathF.Max(furthest, Vector2.Distance(new(nael.Position.X, nael.Position.Z), P2Plan.All[strat].NaelSpot));
            },
        });
        Assert.That(run.Deaths, Is.Empty, run.ToString);
        Assert.That(furthest, Is.LessThan(2.5f), run.ToString);
    }

    // JP: with no limit break up, everyone runs for it too late.
    [TestCase(1000, OffTank, "her quote")]
    [TestCase(3004, MainTank, "her quote")]
    [TestCase(3008, OffTank, "her quote")]
    [TestCase(7001, OffTank, "the last dragons")]
    public void ATankWhoForgetsTheirLimitBreakIsToldSo(int seed, PartyRole tank, string what)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), 1, seed, new ScenarioRunOptions
        {
            PlayerRole = tank, WriteArtifactsOnFailure = false, Start = Pick(P2Start.Cauterize), Takeovers = [new Takeover(10f, null)],
        });
        Assert.That(run.Review?.Mistakes.Select(m => Voice.Render(m.What, tank, run.Review.Seats)).FirstOrDefault(), Is.EqualTo($"You didn't use your limit break for {what}."), run.ToString());
    }

    // JP: once stacked for the last bands, which a tank's limit break takes for all eight.
    [Test]
    public void NobodyLeavesTheStackUnderTheLimitBreak()
    {
        var stacked = new HashSet<PartyRole>();
        var left = new HashSet<PartyRole>();
        var farthest = 0f;
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), 1, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(P2Start.Cauterize),
            StopAt = Divebombs(P2Timeline.Cauterizes[^1] + P2Timeline.CauterizeLandsAfterCast),
            Overrides = o => ((RollPins)o).Pin(UcobP2Rolls.DivebombQuote, P2Quote.MeteorDive),
            Probe = p =>
            {
                if (p.Time < Divebombs(P2Timeline.DivebombQuoteFirstMove)) return;
                foreach (var role in Enum.GetValues<PartyRole>())
                {
                    if (p.Member(role) is not { } member) continue;
                    var off = Vector2.Distance(new(member.Position.X, member.Position.Z), P2Plan.Jp.DiveStack);
                    if (p.Time < Divebombs(P2Timeline.DivebombQuoteFirstMove + 0.1f)) farthest = MathF.Max(farthest, off);
                    if (off < 2f) stacked.Add(role);
                    else if (off > 4f && stacked.Contains(role)) left.Add(role);
                }
            },
        });
        Assert.That(run.Deaths, Is.Empty, run.ToString);
        Assert.That(farthest, Is.InRange(0.01f, 2f), run.ToString);
        Assert.That(stacked, Has.Count.EqualTo(8), run.ToString);
        Assert.That(left, Is.Empty, run.ToString);
    }

    [Test]
    public void CauterizeKillsAnyoneInItsPathButTheMark()
    {
        Negative<UcobP2NaelScenario>(CasterDps).From(Pick(P2Start.Cauterize))
            .Overrides<RollPins>(o =>
            {
                o.Pin(UcobP2Rolls.Marks, 0);
                o.Pin(UcobP2Rolls.Slots, 0);
                o.Pin(UcobP2Rolls.Kinds, 0);
            })
            .TeleportAt(Divebombs(129f), to: new(9f, 6.5f))
            .ShouldKill(ActionId.CauterizeThunder, CasterDps);
    }

    // OT runs past MT, who holds a Chain Lightning, just before Nael's Lunar Dynamo.
    [TestCase(1284611573)]
    public void AStruckTankKeepsInsideLunarDynamo(int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), P2Plan.All.ToList().IndexOf(P2Plan.Jp), seed);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // M2's puddle against Doom lands beside both Chain Lightnings, with the next puddle due where the party stands.
    [TestCase(1682609360)]
    public void ChainLightningCarriersLeaveRoomAtTheCleanse(int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), P2Plan.All.ToList().IndexOf(P2Plan.Lpdu), seed);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // The last dragons behind and beside the party leave no spot that keeps their lines off it.
    [TestCase(443061101)]
    [TestCase(1888135904)]
    [TestCase(768311041)]
    [TestCase(1486003540)]
    [TestCase(1625875768)]
    [TestCase(1271084804)]
    [TestCase(2099248433)]
    [TestCase(516535616)]
    public void NaurGetsOutFromUnderTheLastDragons(int seed) => Clears(P2Plan.Naur, seed);

    // A healer crosses from the far side as Nael's tank runs in to take her dive.
    [TestCase(1413528234)]
    [TestCase(169507879)]
    [TestCase(911840773)]
    public void NaurCrossesInTimeForDalamudDive(int seed) => Clears(P2Plan.Naur, seed);

    // A melee makes room for her struck tank right before Lunar Dynamo.
    [TestCase(1252066537)]
    public void MakingRoomForAStruckTankStaysInsideLunarDynamo(int seed) => Clears(P2Plan.Jp, seed);

    private static void Clears(P2Plan plan, int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), P2Plan.All.ToList().IndexOf(plan), seed);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // Two Chain Lightnings run out on either side of OT, who carries the lone Fireball.
    [TestCase(334728110)]
    public void TheLoneFireballStaysAwayFromTheParty(int seed) => Clears(P2Plan.Naur, seed);

    // H2 stands right at the edge of the Wings of Salvation about to land, with their own way out beyond it.
    [TestCase(587315368)]
    public void NobodyStepsIntoWingsOfSalvationAsTheyLand(int seed) => Clears(P2Plan.Naur, seed);

    // OT holds a Chain Lightning with the next Wings of Salvation between them and every clear spot.
    [TestCase(133486265)]
    public void AStruckTankDoesNotRunThroughWingsOfSalvation(int seed) => Clears(P2Plan.Lpdu, seed);

    // Rolls whose bot pace once left OT under a Wings of Salvation: each still clears.
    [TestCase(1, 100634652, 17)]
    [TestCase(1, 100634652, 19)]
    [TestCase(1, 100634652, 79)]
    public void OnceFailingRollsClear(int strat, int seed, int pace)
    {
        var run = ScenarioRun.Execute(typeof(UcobP2NaelScenario), strat, seed, new ScenarioRunOptions { Start = Pick(P2Start.BahamutsFavor), Overrides = o => ((RollPins)o).Pin(UcobP2Rolls.BotSeed, pace) });
        Assert.That(run.Passed, Is.True, run.ToString);
    }
}
