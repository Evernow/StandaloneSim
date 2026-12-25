using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: chained RH-C-MT-R as a bowtie, Dark Water on RH and SH, Spirit Taker on M1, the wing east.
// Everyone starts with three Lightsteeped stacks at 21.9; a tower and a Path of Light cone add one each.
//
// Each bot stands within a yalm or so of these.
//
//    6.6  Akh Rhai under everyone at the centre; they spread out by 9.
//   28.92 curses (break under 9.5y). 32.22 towers: MT (1.7,-7.7) + RH (-1.7,-7.7) north, C (1.7,8.9) + R (-1.7,8.9) south.
//   33.07 Path of Light at the four nearest the centre: SH (-3.7,1.8), M1 (-3.7,-1.8), M2 (3.7,1.8), OT (3.7,-1.8).
//         The Fragment of Fate stands at (0,-16).
//   35.5  RH (-6,-7.4), C (6,9.5), MT (6,-7.4), R (-6,9.5); SH (-13.3,-1.7), M1 (-6.3,0.7), M2 (2.7,0.4), OT (10.5,-0.4).
//   40.03 Hallowed Wings over the east half; 40.17 Dark Water: RH M1 MT OT at (-5,-5.8), SH R M2 C at (-4.2,7.8).
//   43.82 Somber Dance on the farthest from the Oracle at (0,5): MT at (-17.8,0.5); the Oracle lands at (-11,2.5).
//   47.02 Somber Dance on the nearest: MT at (-12.9,2.9).
//   57.77 Akh Morn: OT alone at (9.3,0) takes the Oracle's, everyone else the Usurper's at the centre.
public class FruP4DarklitDragonsongScenarioTests
{
    private const int Lpdu = 3;

    private static NegativeRun<FruP4DarklitDragonsongScenario> Darklit(PartyRole player, Action<FruP4DarklitDragonsongStateOverrides>? tweak = null, int strat = 0)
        => Negative<FruP4DarklitDragonsongScenario>(player, strat)
            .Overrides<FruP4DarklitDragonsongStateOverrides>(o =>
            {
                o.EastWing = true;
                o.ChainedTank = MainTank;
                o.ChainedHealer = RegenHealer;
                o.DpsOrder = [PhysRangedDps, CasterDps, MeleeDpsA, MeleeDpsB];
                o.Shape = 0;
                o.TetherWaterIndex = 0;
                o.FreeWaterIndex = 0;
                o.SpiritTakerTarget = MeleeDpsA;
                tweak?.Invoke(o);
            });

    // The first repeat lands before the cast's own hit.
    [Test]
    public void StayingInAkhRhaiDies()
        => Darklit(MainTank)
            .FreezeAt(6.7f)
            .ShouldKill(ActionId.AkhRhai, MainTank)
            .StepSays("Akh Rhai", "still in a puddle");

    [Test]
    public void GoingBackIntoAkhRhaiDies()
        => Darklit(MainTank)
            .StrayFrom(10f, 14f, _ => new(0, 0))
            .ShouldKill(ActionId.AkhRhai, MainTank)
            .StepSays("Akh Rhai", "went back into a puddle");

    // Where both tanks go.
    [Test]
    public void LeavingBeforeTheWingsBloomDropsAkhRhaiOnSomeoneElsesSpot()
        => Darklit(RegenHealer)
            .TeleportAt(6.5f, to: new(5.6f, -5.6f))
            .TeleportAt(7f, to: new(-6.96f, -4.28f))
            .ShouldKill(ActionId.AkhRhai, MainTank, OffTank);

    [Test]
    public void LeavingBeforeTheWingsBloomDropsAkhRhaiOnTheFragment()
        => Darklit(RegenHealer)
            .TeleportAt(6.5f, to: new(0, -14))
            .TeleportAt(7f, to: new(-6.96f, -4.28f))
            .ShouldFail();

    // Dead before the cones go out, so one meant for a chained person's neighbour lands on a tower soaker.
    [Test]
    public void DyingBeforePathOfLightIsWhatWipes()
        => Darklit(ShieldHealer)
            .TeleportAt(29f, to: new(-15, 15))
            .ShouldKill(TheEnvironment, ShieldHealer)
            .ShouldKill(ActionId.Lightsteep, AllBut(ShieldHealer));

    [Test]
    public void CurseTooShortWipes()
        => Darklit(RegenHealer)
            .TeleportAt(36f, to: new(6, 6))
            .ShouldKill(ActionId.RefulgentFate, PerRole.All);

    // The leaver keeps clear of both curse partners; the soaker left alone dies and snaps the chain.
    [TestCase(RegenHealer, -8f, -12f, MainTank)]
    [TestCase(CasterDps, 8f, 12f, PhysRangedDps)]
    public void TowerSoakedAloneKillsSoaker(PartyRole leaver, float x, float z, PartyRole soaker)
        => Darklit(leaver)
            .TeleportAt(32.1f, to: new(x, z))
            .ShouldKill(ActionId.BrightHunger, soaker)
            .ShouldKill(ActionId.RefulgentFate, AllBut(soaker));

    [Test]
    public void TowerSoakerBaitingPathOfLightWipes()
        => Darklit(OffTank)
            .TeleportAt(32f, to: new(0, -8))
            .TeleportAt(32.5f, to: new(6.43f, -2.7f))
            .ShouldKill(ActionId.Lightsteep, PerRole.All);

    // In front of OT on the same ray, M2 and OT are each in both cones.
    [Test]
    public void TwoPathOfLightConesWipe()
        => Darklit(MeleeDpsB)
            .TeleportAt(32.9f, to: new(3.2f, -1.35f))
            .ShouldKill(ActionId.Lightsteep, PerRole.All);

    [Test]
    public void PathOfLightOnFragmentFails()
        => Darklit(ShieldHealer)
            .TeleportAt(32.9f, to: new(0, -4))
            .ShouldFail();

    // Out on the wing's half as it snapshots, back in the water stack before that resolves.
    [TestCase(true, 8f, -6.8f, -7.2f, ActionId.HallowedWingsRight)]
    [TestCase(false, -8f, 6.35f, -7.2f, ActionId.HallowedWingsLeft)]
    public void StandingOnWingSideDies(bool eastWing, float wingX, float stackX, float stackZ, uint wing)
        => Darklit(OffTank, o => o.EastWing = eastWing)
            .TeleportAt(39.9f, to: new(wingX, stackZ))
            .TeleportAt(40.1f, to: new(stackX, stackZ))
            .ShouldKill(wing, OffTank);

    [Test]
    public void DarkWaterShortABodyKillsStackers()
        => Darklit(OffTank)
            .TeleportAt(40f, to: new(-4, -15))
            .ShouldKill(ActionId.DarkWater, RegenHealer, MeleeDpsA, MainTank);

    [Test]
    public void NonTankFarthestTakesSomberDance()
        => Darklit(MeleeDpsA)
            .TeleportAt(43.6f, to: new(13.5f, -13.5f))
            .ShouldKill(ActionId.SomberDanceFar, MeleeDpsA);

    [Test]
    public void NonTankNearestTakesSomberDance()
        => Darklit(MeleeDpsA)
            .TeleportAt(46.9f, to: new(-11.1f, 2.4f))
            .ShouldKill(ActionId.SomberDanceNear, MeleeDpsA);

    [Test]
    public void BaiterStayingInGivesTheFirstSomberDanceToSomeoneElse()
        => Darklit(MainTank)
            .TeleportAt(43.6f, to: new(0, -6.4f))
            .ShouldKillSomeone(ActionId.SomberDanceFar);

    [Test]
    public void BaiterStayingOutGivesTheSecondSomberDanceToSomeoneElse()
        => Darklit(MainTank)
            .TeleportAt(46.8f, to: new(0, 19))
            .ShouldKillSomeone(ActionId.SomberDanceNear);

    // M1, whom she jumps on, stands at (-8,0).
    [Test]
    public void SpiritTakerKnockbackIntoWallDies()
        => Darklit(MeleeDpsB)
            .TeleportAt(35.4f, to: new(-5, 0))
            .ShouldKill(TheEnvironment, MeleeDpsB);

    // Two in OT's stack is still under four, so it lands as a tank buster on each.
    [Test]
    public void NonTankJoiningSoloAkhMornDies()
        => Darklit(MeleeDpsA)
            .TeleportAt(57.6f, to: new(9.08f, 0.03f))
            .ShouldKill(ActionId.AkhMornOracleHit, MeleeDpsA);

    // NA 7-1 alternates its solo tank: the OT takes this one, east, and the MT Crystallize Time's.
    [Test]
    public void NaOffTankSolosTheFirstAkhMorn([Values(0, 1)] int strat, [Values(MainTank, OffTank, MeleeDpsA)] PartyRole player)
    {
        var held = new Dictionary<PartyRole, System.Numerics.Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), strat, 1, new ScenarioRunOptions
        {
            PlayerRole = player,
            Probe = p =>
            {
                if (!p.Crossed(57.6f)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) held[role] = member.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(held[OffTank].X, Is.GreaterThan(8f), $"OffTank at {held[OffTank]}");
            foreach (var role in AllBut(OffTank))
                Assert.That(held[role].Length(), Is.LessThan(1.5f), $"{role} at {held[role]}");
        });
    }

    [Test]
    public void DyingBeforeAkhMornLeavesTheStackShort()
        => Darklit(MeleeDpsA, strat: Lpdu)
            .TeleportAt(55f, to: new(0, 21))
            .ShouldKill(TheEnvironment, MeleeDpsA)
            .ShouldKill(ActionId.AkhMornUsurperHit, RegenHealer, PhysRangedDps);

    // Both stacks still have four, but the two who changed places are weak to the one they joined.
    [Test]
    public void ChangingStacksDuringAkhMornDies()
        => Darklit(MeleeDpsA, strat: Lpdu)
            .TeleportAt(60.4f, to: new(3.5f, 0))
            .MoveBotAt(60.4f, MeleeDpsB, to: new(-3.5f, 0))
            .ShouldKill(ActionId.AkhMornOracleHit, MeleeDpsA)
            .ShouldKill(ActionId.AkhMornUsurperHit, MeleeDpsB);

    // LPDU 4-4: MT, H1, M1 and R1 share the Usurper's; one short, it lands as a tank buster on the rest.
    [Test]
    public void LightPartyOneShortOfAkhMornKillsItsNonTanks()
        => Darklit(MeleeDpsA, strat: Lpdu)
            .TeleportAt(57f, to: new(0, 12))
            .ShouldKill(ActionId.AkhMornUsurperHit, RegenHealer, PhysRangedDps);
}
