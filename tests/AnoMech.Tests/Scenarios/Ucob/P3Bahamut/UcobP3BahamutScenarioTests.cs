using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.NegativeRun;
using ActionId = AnoMech.Scenarios.Ucob.UcobConstants.ActionId;
using BNpcBaseId = AnoMech.Scenarios.Ucob.UcobConstants.BNpcBaseId;
using EObjId = AnoMech.Scenarios.Ucob.UcobConstants.EObjId;

namespace AnoMech.Tests;

// NAUR, each from its trio's own start, which leads the trio's cast by 3 s; times below count from
// that cast. Spots pinned: Quickmarch and Blackfire from north; Fellruin with Bahamut at 60°, Nael
// due south, Twintania at 300°; Heavensfall's first slices north and south; the Octet with Bahamut
// north, Nael northeast, Twintania east, so the dragons dive from northwest and on counterclockwise.
public class UcobP3BahamutScenarioTests
{
    private const float Lead = 3f;

    private static readonly PartyRole[] Straight = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static StartPick Pick(P3Start start, AfterStart then = AfterStart.KeepGoing) => new((int)start + 1, then);

    // `first` at the front of the order, everyone else behind them.
    private static List<PartyRole> Front(params PartyRole[] first) => [.. first, .. Straight.Except(first)];

    private static NegativeRun<UcobP3BahamutScenario> From(P3Start start, PartyRole player, Action<RollPins>? more = null)
        => Negative<UcobP3BahamutScenario>(player).From(Pick(start)).Overrides<RollPins>(o =>
        {
            o.Pin(UcobP3Rolls.QuickmarchFrom, 0);
            o.Pin(UcobP3Rolls.BlackfireFrom, 0);
            o.Pin(UcobP3Rolls.FellruinPlaces, 0);
            o.Pin(UcobP3Rolls.HeavensfallBursts, 0);
            o.Pin(UcobP3Rolls.OctetFrom, 0);
            more?.Invoke(o);
        });

    [TestCase(P3Start.Opening)]
    [TestCase(P3Start.Quickmarch)]
    [TestCase(P3Start.Blackfire)]
    [TestCase(P3Start.Fellruin)]
    [TestCase(P3Start.Heavensfall)]
    [TestCase(P3Start.Tenstrike)]
    [TestCase(P3Start.GrandOctet)]
    public void EveryStartPlaysUnderBahamutsSky(P3Start start)
    {
        var run = ScenarioRun.Execute(typeof(UcobP3BahamutScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = 3f });
        Assert.That(run.Passed, run.ToString);
        var weather = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.Where(r => r["kind"] == "weather").Select(r => r["id"]).Distinct();
        Assert.That(weather, Is.EqualTo(new[] { "30" }));
    }

    private static float Opening(float fightTime) => fightTime - P3Timeline.OriginOf(P3Start.Opening);

    [Test]
    public void StandingNearTheMiddleForSeventhUmbralEraKills()
    {
        From(P3Start.Opening, CasterDps)
            .TeleportAt(Opening(P3Timeline.SeventhUmbralEra - 0.2f), to: new(0f, 5f))
            .ShouldKill(ActionId.SeventhUmbralEra, CasterDps)
            .ShouldKillNoOneElse()
            .WindowSays("You were too close to the middle when Bahamut Prime landed.");
    }

    // In for the Calamitous Flames, which kill nobody there, and still in for the Blaze.
    [Test]
    public void StandingNearTheMiddleForCalamitousBlazeKillsBehindATanksLimitBreak()
    {
        From(P3Start.Opening, CasterDps)
            .TeleportAt(Opening(P3Timeline.CalamitousFlames[0] - 0.2f), to: new(0f, 5f))
            .ShouldKill(ActionId.CalamitousBlaze, CasterDps)
            .ShouldKillNoOneElse()
            .WindowSays("You went back in before Calamitous Blaze had hit.");
    }

    [Test]
    public void StandingInTheMiddleForTheTriosHeavensfallKills()
    {
        From(P3Start.Heavensfall, CasterDps)
            .TeleportAt(Lead + P3Timeline.Hf.Heavensfall - 0.2f, to: new(0f, 2f))
            .ShouldKill(ActionId.Heavensfall, CasterDps)
            .WindowSays("You were too close to the middle for Heavensfall.");
    }

    [Test]
    public void StandingBeforeQuickmarchsThreeDivesKills()
    {
        From(P3Start.Quickmarch, ShieldHealer)
            .FreezeAt(Lead + 7.6f)
            .ShouldKill(ActionId.MegaflareDive, ShieldHealer)
            .WindowSays("the three dives.");
    }

    [Test]
    public void StandingWithASpreadMegaflaresTargetKills()
    {
        From(P3Start.Quickmarch, CasterDps, o =>
            {
                o.Pin(UcobP3Rolls.QuickmarchSpread, Front(RegenHealer, ShieldHealer, MeleeDpsA, PhysRangedDps));
                o.Pin(UcobP3Rolls.QuickmarchPuddles, Front(MainTank, OffTank, MeleeDpsA, MeleeDpsB));
            })
            .FreezeAt(Lead + 16.2f)
            .At(Lead + 16.2f, p => p.Member(CasterDps)!.SetPosition(p.Member(RegenHealer)!.Position))
            .ShouldKill(ActionId.MegaflareSpread, CasterDps)
            .WindowSays("for a Megaflare explosion.");
    }

    [Test]
    public void AMegaflareStackOneShortKillsAllThree()
    {
        From(P3Start.Quickmarch, PhysRangedDps, o =>
            {
                o.Pin(UcobP3Rolls.QuickmarchStack, Front(MeleeDpsA, MeleeDpsB, PhysRangedDps));
                o.Pin(UcobP3Rolls.QuickmarchTethers, Front(MainTank, OffTank));
            })
            .TeleportAt(Lead + 20f, to: new(0f, -16f))
            .ShouldKill(ActionId.MegaflareStack, MeleeDpsA, MeleeDpsB, PhysRangedDps)
            .WindowSays("the Megaflare stack");
    }

    [Test]
    public void AnEarthShakerThroughThePartyKillsThem()
    {
        From(P3Start.Quickmarch, CasterDps, o =>
            {
                o.Pin(UcobP3Rolls.QuickmarchStack, Front(MeleeDpsA, MeleeDpsB, PhysRangedDps));
                o.Pin(UcobP3Rolls.QuickmarchTethers, Front(MainTank, OffTank));
            })
            .FreezeAt(Lead + 22.4f)
            .At(Lead + 22.4f, p => p.Member(CasterDps)!.SetPosition(p.Member(MeleeDpsB)!.Position))
            .ShouldKill(ActionId.EarthShakerCone, MeleeDpsA, MeleeDpsB, PhysRangedDps)
            .WindowSays("You took your Earth Shaker in the wrong direction and hit");
    }

    [Test]
    public void ATempestWingTetherNoTankTookKillsWhoeverHoldsIt()
    {
        From(P3Start.Quickmarch, MainTank, o =>
            {
                o.Pin(UcobP3Rolls.QuickmarchStack, Front(MeleeDpsA, MeleeDpsB, PhysRangedDps));
                o.Pin(UcobP3Rolls.QuickmarchTethers, Front(MeleeDpsA, PhysRangedDps));
            })
            .FreezeAt(Lead + 18.5f)
            .At(Lead + 18.5f, p => p.Member(MainTank)!.SetPosition(new Vector3(0f, 0f, -18f)))
            .ShouldKillSomeone(ActionId.TempestWing)
            .WindowSays("You didn't take the Tempest Wing tether from");
    }

    [Test]
    public void StandingByATankTakingTempestWingKills()
    {
        From(P3Start.Quickmarch, MeleeDpsA, o =>
            {
                o.Pin(UcobP3Rolls.QuickmarchStack, Front(MeleeDpsB, CasterDps, PhysRangedDps));
                o.Pin(UcobP3Rolls.QuickmarchTethers, Front(MainTank, OffTank));
            })
            .FreezeAt(Lead + 25.6f)
            .At(Lead + 25.6f, p => p.Member(MeleeDpsA)!.SetPosition(p.Member(MainTank)!.Position + new Vector3(0f, 0f, -2f)))
            .ShouldKill(ActionId.TempestWingSplash, MeleeDpsA)
            .WindowSays("when Tempest Wing exploded.");
    }

    [Test]
    public void ThermionicBeamOnAPlayerAloneKillsThem()
    {
        From(P3Start.Blackfire, ShieldHealer, o => o.Pin(UcobP3Rolls.BlackfireBeam, Front(ShieldHealer)))
            .TeleportAt(Lead + 10f, to: new(12f, 12f))
            .ShouldKill(ActionId.ThermionicBeam, ShieldHealer);
    }

    [Test]
    public void AnEmptyBlackfireTowerWipesTheParty()
    {
        From(P3Start.Blackfire, CasterDps, o =>
            {
                o.Pin(UcobP3Rolls.BlackfireStack, Front(MainTank, RegenHealer, MeleeDpsA, MeleeDpsB));
                o.Pin(UcobP3Rolls.BlackfireLiquidHells, Front(MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA));
            })
            .TeleportAt(Lead + 22f, to: new(-1f, 19.5f))
            .ShouldKill(ActionId.MegaflareStrike, Straight)
            .WindowSays("a tower with nobody in it kills the whole party.");
    }

    [Test]
    public void StayingOutForFellruinsLunarDynamoKills()
    {
        From(P3Start.Fellruin, ShieldHealer, o =>
            {
                o.Pin(UcobP3Rolls.FellruinQuote, P3Quote.InSpread);
                o.Pin(UcobP3Rolls.FellruinTethers, Front(MainTank, OffTank));
            })
            .TeleportAt(Lead + 13f, to: new(-1f, -8f))
            .ShouldKill(ActionId.LunarDynamo, ShieldHealer)
            .WindowSays("The quote started with “hallowed moon”, so in comes first.");
    }

    [Test]
    public void StandingWithRavenDivesTargetKills()
    {
        From(P3Start.Fellruin, ShieldHealer, o =>
            {
                o.Pin(UcobP3Rolls.FellruinQuote, P3Quote.SpreadIn);
                o.Pin(UcobP3Rolls.FellruinRavenDive, Front(PhysRangedDps));
                o.Pin(UcobP3Rolls.FellruinTethers, Front(MainTank, OffTank));
            })
            .FreezeAt(Lead + 13.2f)
            .At(Lead + 13.2f, p => p.Member(ShieldHealer)!.SetPosition(p.Member(PhysRangedDps)!.Position))
            .ShouldKill(ActionId.RavenDive, ShieldHealer)
            .WindowSays("for Raven Dive.");
    }

    [Test]
    public void AethericProfusionKillsOutsideANeurolink()
    {
        From(P3Start.Fellruin, ShieldHealer, o => o.Pin(UcobP3Rolls.FellruinTethers, Front(MainTank, OffTank)))
            .TeleportAt(Lead + 19.8f, to: new(0f, 12f))
            .ShouldKill(ActionId.AethericProfusion, ShieldHealer)
            .WindowSays("neurolink");
    }

    [Test]
    public void AnEmptyHeavensfallTowerWipesTheParty()
    {
        From(P3Start.Heavensfall, ShieldHealer)
            .TeleportAt(Lead + 21.9f, to: Vector2.Zero)
            .ShouldKill(ActionId.MegaflareStrike, Straight)
            .WindowSays("look at Nael and count");
    }

    [Test]
    public void StandingInAThermionicBurstSliceKills()
    {
        From(P3Start.Heavensfall, CasterDps)
            .TeleportAt(Lead + 24.6f, to: new(0f, -10f))
            .ShouldKill(ActionId.ThermionicBurst, CasterDps)
            .WindowSays("slice");
    }

    [TestCase(0, 20, MitPlanMode.Flexible)]
    [TestCase(0, 1, MitPlanMode.Flexible)]
    [TestCase(2, 10, MitPlanMode.Flexible)]
    [TestCase(2, 13, MitPlanMode.Flexible)]
    public void NobodyDiesWhereSomeoneOnceWasLeftLow(int strat, int seed, MitPlanMode mode)
        => Assert.That(MitPlanTests.Play(typeof(UcobP3BahamutScenario), strat, seed, mode).Deaths, Is.Empty);

    // A healer finishes their cast before they run to the Megaflare stack, and it's far away.
    [TestCase(2, 652101958)]
    [TestCase(0, 3003)]
    public void TheStackIsFullInTime(int strat, int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP3BahamutScenario), strat, seed);
        Assert.That(run.Passed, run.ToString);
    }

    // Somebody making room for them died first.
    [TestCase(999288997)]
    [TestCase(1820347966)]
    [TestCase(1440322432)]
    public void WhoeverMakesRoomForSomeoneInAWrongSliceIsNotToBlame(int seed)
    {
        From(P3Start.Heavensfall, CasterDps)
            .Seed(seed)
            .TeleportAt(Lead + 24.6f, to: new(0f, -10f))
            .ShouldKill(ActionId.ThermionicBurst, CasterDps)
            .WindowSays("slice");
    }

    [Test]
    public void HeavensfallsFireballOnAPlayerAloneKillsThem()
    {
        From(P3Start.Heavensfall, ShieldHealer, o =>
            {
                o.Pin(UcobP3Rolls.HeavensfallFireball, Front(ShieldHealer));
                // Every other tower, so the puddled side stays west of her.
                o.Pin(UcobP3Rolls.HeavensfallFrom, 0);
                o.Pin(UcobP3Rolls.HeavensfallPlaces, 0);
                o.Pin(UcobP3Rolls.HeavensfallTowers, UcobP3Rolls.TowerSets.ToList().FindIndex(set => set.All(i => i % 2 == 0)));
                o.Pin(UcobP3Rolls.HeavensfallHypernovas, Front(MainTank, RegenHealer, MeleeDpsA));
            })
            .TeleportAt(Lead + 34f, to: new(8f, 0f))
            .ShouldKill(ActionId.Fireball, ShieldHealer);
    }

    [Test]
    public void HeavensfallsFireballOnFiveKillsThem()
    {
        From(P3Start.Heavensfall, ShieldHealer, o =>
            {
                o.Pin(UcobP3Rolls.HeavensfallFireball, Front(MeleeDpsB));
                // Every other tower, so the puddled side stays west of her.
                o.Pin(UcobP3Rolls.HeavensfallFrom, 0);
                o.Pin(UcobP3Rolls.HeavensfallPlaces, 0);
                o.Pin(UcobP3Rolls.HeavensfallTowers, UcobP3Rolls.TowerSets.ToList().FindIndex(set => set.All(i => i % 2 == 0)));
                o.Pin(UcobP3Rolls.HeavensfallHypernovas, Front(MainTank, RegenHealer, MeleeDpsA));
            })
            .TeleportAt(Lead + 34f, to: new(8f, 0f))
            .MoveBotAt(Lead + 34f, CasterDps, to: new(12f, 0f))
            .MoveBotAt(Lead + 34f, PhysRangedDps, to: new(12f, 4f))
            .ShouldKill(ActionId.Fireball, AllBut(ShieldHealer, CasterDps, PhysRangedDps));
    }

    [Test]
    public void AHatchOutsideANeurolinkTakesTheWholeParty()
    {
        From(P3Start.Tenstrike, ShieldHealer, o => o.Pin(UcobP3Rolls.TenstrikeHatches, Front(ShieldHealer, MainTank, PhysRangedDps)))
            .TeleportAt(Lead + 9f, to: new(16.5f, 10.3f))
            .ShouldKill(ActionId.Hatch, ShieldHealer)
            .ShouldKill(ActionId.DeepHatch, AllBut(ShieldHealer))
            .WindowSays("The Generate marker was yours");
    }

    [Test]
    public void TwoEarthShakersOnOneSpotKillBothTheirTargets()
    {
        From(P3Start.Tenstrike, ShieldHealer, o => o.Pin(UcobP3Rolls.TenstrikeShakers, Front(ShieldHealer, CasterDps, MainTank, MeleeDpsA)))
            .FreezeAt(Lead + 25.2f)
            .At(Lead + 25.2f, p => p.Member(ShieldHealer)!.SetPosition(p.Member(CasterDps)!.Position))
            .ShouldKill(ActionId.EarthShakerCone, ShieldHealer, CasterDps)
            .WindowSays("Earth Shaker");
    }

    [Test]
    public void StayingInTheMiddleOfTheOctetDiesToLunarDive()
    {
        From(P3Start.GrandOctet, RegenHealer)
            .FreezeAt(Lead + 12.5f)
            .ShouldKill(ActionId.LunarDive, RegenHealer)
            .WindowSays("run to the wall across from Bahamut Prime");
    }

    [Test]
    public void RunningTheOctetTheWrongWayMeetsTheDragons()
    {
        From(P3Start.GrandOctet, RegenHealer, o =>
            {
                o.Pin(UcobP3Rolls.OctetMarks, Front(MainTank, CasterDps));
                o.Pin(UcobP3Rolls.OctetDragons, 0);
            })
            .TeleportAt(Lead + 20.5f, to: new(-10.6f, -10.6f))
            .ShouldKill(ActionId.CauterizeFire, RegenHealer)
            .WindowSays("along the wall, in one group with everyone");
    }

    [Test]
    public void StayingOnTheOctetsTwistersKills()
    {
        From(P3Start.GrandOctet, RegenHealer, o =>
            {
                o.Pin(UcobP3Rolls.OctetStack, Front(MainTank, RegenHealer, MeleeDpsA, MeleeDpsB));
                o.Pin(UcobP3Rolls.OctetTwisters, Front(RegenHealer, OffTank, ShieldHealer, PhysRangedDps));
            })
            .FreezeAt(Lead + 42f)
            .ShouldKill(ActionId.TwisterBurst, RegenHealer)
            .WindowSays("You stood still after the dive.");
    }

    // Seconds from the attack to what it leaves.
    [TestCase(P3Start.Quickmarch, "ability", ActionId.EarthShakerCone, "eobj_spawn", EObjId.EarthShakerPuddle, 1.2f)]
    [TestCase(P3Start.Quickmarch, "ability", ActionId.TwistingDive, "eobj_spawn", EObjId.Twister, 1.25f)]
    [TestCase(P3Start.Tenstrike, "cast", ActionId.Generate, "spawn", BNpcBaseId.Oviform, 0.2f)]
    [TestCase(P3Start.GrandOctet, "cast", ActionId.GrandOctet, "spawn", BNpcBaseId.Firehorn, 0.4f)]
    public void WhatAnAttackLeavesShowsOnTime(P3Start start, string kind, uint attack, string shows, uint left, float after)
    {
        var shown = ShownRun.Execute(typeof(UcobP3BahamutScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = Lead + 32f });
        Assert.That(shown.SecondsTo(shows, left, kind, attack), Is.EqualTo(after).Within(0.1f), shown.Run.ToString);
    }

    [TestCase(P3Start.Fellruin, 4)]
    [TestCase(P3Start.Tenstrike, 8)]
    public void EveryMeteorStreamComesFromACopyOfNael(P3Start start, int streams)
    {
        var shown = ShownRun.Execute(typeof(UcobP3BahamutScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = Lead + 30f });
        var casters = shown.Of("ability", ActionId.MeteorStream).Select(shown.BaseOf).ToList();
        Assert.That(casters, Is.EqualTo(Enumerable.Repeat(BNpcBaseId.NaelGeminus.ToString(), streams)), shown.Run.ToString);
    }

    // Everyone is out of the circles by the end of their cast; the hit shows a moment later. A client
    // running late can still hit whoever walked back in between the two.
    [Test]
    public void NobodyWalksBackIntoAMegaflareCircleUntilItHasHit([Range(1, 3)] int seed)
    {
        const float reach = 6f, lands = Lead + P3Timeline.Qm.Puddles + P3Timeline.PuddleLandsAfterCast;
        var circles = new HashSet<Vector3>();
        var inside = new List<string>();
        var run = ScenarioRun.Execute(typeof(UcobP3BahamutScenario), 0, seed, new ScenarioRunOptions
        {
            Start = Pick(P3Start.Quickmarch),
            StopAt = lands + 0.1f,
            Probe = p =>
            {
                circles.UnionWith(p.World.Children.OfType<SimEnemy>().Where(e => e.IsCasting && e.CastActionId == ActionId.MegaflarePuddle).Select(e => e.CastTargetLocation).OfType<Vector3>());
                if (p.Time < lands - 0.25f || p.Time > lands - 0.02f) return;
                inside.AddRange(Straight.Where(r => circles.Any(c => Vector3.Distance(c, p.Member(r)!.Position) < reach)).Select(r => $"{r} {lands - p.Time:F2} s before the hit"));
            },
        });
        Assert.That(circles, Has.Count.EqualTo(4), run.ToString);
        Assert.That(inside, Is.Empty);
    }

    // Over the puddles that aren't burning yet, whoever's client moves the bot.
    [Test]
    public void EveryClientsBotRunsStraightFromTheMiddleToNael([Range(1, 3)] int seed)
    {
        const float beam = Lead + P3Timeline.Bf.Beam;
        var aside = new Dictionary<PartyRole, float>();
        MultiplayerRun.Play(typeof(UcobP3BahamutScenario), 0, seed, new PlayerSeat(MeleeDpsA), [.. Straight.Where(r => r != MeleeDpsA).Select(r => new PlayerSeat(r))], timeout: beam + 2f, start: Pick(P3Start.Blackfire),
            beforeFrame: client =>
            {
                var world = client.Game.World;
                if (client.Game.ActiveScenario is null || world.Events.Elapsed < beam || aside.ContainsKey(client.Seat)) return;
                var nael = world.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.NaelDeusDarnus).Position;
                aside[client.Seat] = Vector3.Cross(world.Party.Get(client.Seat)!.Position, Vector3.Normalize(nael)).Length();
            });
        Assert.That(aside, Has.Count.EqualTo(8));
        Assert.That(aside.Values, Has.All.LessThan(1.5f), string.Join(", ", aside.Select(a => $"{a.Key} {a.Value:F1}")));
    }

    // `back` is just after he is back from the trio, `still` just before he may leave the spot.
    [TestCase(P3Start.Quickmarch, 17.7f, 26.8f)]
    [TestCase(P3Start.Blackfire, 22.8f, 33.7f)]
    [TestCase(P3Start.Fellruin, 22.7f, 35.9f)]
    [TestCase(P3Start.Heavensfall, 33.7f, 44.7f)]
    [TestCase(P3Start.Tenstrike, 25.5f, 43.6f)]
    public void BahamutStandsWhereHeCameBackUntilHisAttacksAreDone(P3Start start, float back, float still)
    {
        Vector3? home = null;
        var strayed = 0f;
        var run = ScenarioRun.Execute(typeof(UcobP3BahamutScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            Start = Pick(start),
            StopAt = Lead + still,
            Probe = p =>
            {
                if (p.Time < Lead + back || p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.BNpcBaseId == BNpcBaseId.BahamutPrime) is not { } bahamut) return;
                home ??= bahamut.Position;
                strayed = MathF.Max(strayed, Vector3.Distance(home.Value, bahamut.Position));
            },
        });
        Assert.That(home, Is.Not.Null, run.ToString);
        Assert.That(strayed, Is.LessThan(0.3f), run.ToString);
    }

    // The tanks trade him while the trio is being cast, so his first attack after it is on the next one.
    [Test]
    public void BahamutComesBackOnTheTankWhoTakesHimNext()
    {
        PartyRole? back = null;
        var returns = P3Timeline.Returns[1] - P3Timeline.OriginOf(P3Start.Blackfire);
        ScenarioRun.Execute(typeof(UcobP3BahamutScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = OffTank, Start = new StartPick((int)P3Start.Blackfire + 1, AfterStart.Stop), StopAt = returns + 2f,
            Probe = p =>
            {
                if (p.Time > returns + 1f) back ??= (p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.BahamutPrime).Target as ISimPartyMember)?.Role;
            },
        });
        Assert.That(back, Is.EqualTo(OffTank));
    }
}
