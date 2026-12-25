using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: red aero MT M1, red ice OT M2, blue eruption RH, water SH, ice R, darkness C; the
// northwest pair slowed, Tidal Light leaving NE last, Quietus on RH SH R, Spirit Taker on R.
// The Fragment of Fate stands at (0,-16).
//
//   22.73 Maelstrom (12y) at (0,-11) (0,11); 28.23 (9.5,-5.5) (-9.5,5.5); 33.18 (-9.5,-5.5) (9.5,5.5).
//   23.92 Dark Water on SH with M1 R C around (10.8,15).
//   25.55 the heads catch OT at (-12.4,0) and M2 at (12.4,0); the west head flies on by (-11.1,5.2) at 28.
//   25.92 Dark Aero on MT (-9.7,16.6) and M1 (9.7,16.8), pushing SH R C at (8.7,15.3) inward;
//         Dark Eruption on RH (-11.8,-15.3); Dark Blizzard on OT, M2, R.
//   28.82 Unholy Darkness on C with OT SH RH R at (-12.6,-13); 28.82 is also when red ice runs out.
//   29.93 the heads' second catch: M1 (7.3,10.9), MT (-7.2,11.2).
//   32.03 Tidal Light west from x=20, a 10y strip every ~2s; 38.43 south from z=-20 the same way.
//   36.3-39.6 the blues step in the puddles; Wyrmfang and red aero's Wyrmclaw would run out at 51.82.
//   48.52 Spirit Taker on R at (-9.8,-8.8). 52.8 rewind: OT (9.7,-7.7), C (8.6,-6.6), MT (7.7,-9.5).
//   53.93 Hallowed Wings from (20,0) facing west: OT first, then C M2 SH; the party lands at x -10..-13.5.
//   58.53 Hallowed Wings from (0,-20) facing south: MT (-12.3,-9.5) first, then RH M1 R at z -8.6.
//   69.0  Akh Morn: MT alone at (-9.3,0), the OT having soloed Darklit's.
// Everyone's place is an average: it's up to a yalm off in any one run, and the moments vary too.
public class FruP4CrystallizeTimeScenarioTests
{
    private const int Jp = 1;
    private const int Lpdu = 2;

    private static NegativeRun<FruP4CrystallizeTimeScenario> Crystallize(PartyRole player, int strat = 0)
        => Negative<FruP4CrystallizeTimeScenario>(player, strat)
            .Overrides<FruP4CrystallizeTimeStateOverrides>(o =>
            {
                o.Debuffs = new Dictionary<PartyRole, CrystallizeDebuff>
                {
                    [MainTank] = CrystallizeDebuff.RedAero,
                    [OffTank] = CrystallizeDebuff.RedIce,
                    [RegenHealer] = CrystallizeDebuff.BlueEruption,
                    [ShieldHealer] = CrystallizeDebuff.BlueWater,
                    [MeleeDpsA] = CrystallizeDebuff.RedAero,
                    [MeleeDpsB] = CrystallizeDebuff.RedIce,
                    [PhysRangedDps] = CrystallizeDebuff.BlueIce,
                    [CasterDps] = CrystallizeDebuff.BlueDarkness,
                };
                o.SlowNorthwest = true;
                o.Corner = CrystallizeCorner.NE;
                o.Quietus = [RegenHealer, ShieldHealer, PhysRangedDps];
                o.SpiritTakerTarget = PhysRangedDps;
            });

    [TestCase(22.5f, 0f, 8f)]
    [TestCase(28f, 8f, -3f)]
    [TestCase(33f, -8f, -4f)]
    public void StandingInMaelstromDies(float at, float x, float z)
        => Crystallize(MainTank)
            .TeleportAt(at, to: new(x, z))
            .ShouldKill(ActionId.Maelstrom, MainTank);

    [Test]
    public void DarkWaterShortABodyKillsStackers()
        => Crystallize(CasterDps)
            .TeleportAt(23.7f, to: new(3, 8))
            .ShouldKill(ActionId.DarkWater, ShieldHealer, MeleeDpsA, PhysRangedDps);

    [Test]
    public void UnholyDarknessShortABodyKillsStackers()
        => Crystallize(OffTank)
            .TeleportAt(28.6f, to: new(-5, -15))
            .ShouldKill(ActionId.UnholyDarkness, CasterDps, ShieldHealer, RegenHealer, PhysRangedDps);

    // Inside the ring of OT's red ice and of R's blue ice.
    [TestCase(-12.6f, 6f)]
    [TestCase(8.6f, 9f)]
    public void StandingInDarkBlizzardRingDies(float x, float z)
        => Crystallize(MainTank)
            .TeleportAt(25.7f, to: new(x, z))
            .ShouldKill(ActionId.DarkBlizzard, MainTank);

    // Between M1 and the wall, near enough to R to stay in the middle of the ring.
    [Test]
    public void DarkAeroKnockbackIntoWallDies()
        => Crystallize(ShieldHealer)
            .TeleportAt(25.7f, to: new(9.8f, 17.1f))
            .ShouldKill(TheEnvironment, ShieldHealer);

    [TestCase(31.8f, 15f, 5f, ActionId.TidalLightFirst)]
    [TestCase(33.9f, 5f, 5f, ActionId.TidalLightRest)]
    [TestCase(38.2f, 5f, -15f, ActionId.TidalLightFirst)]
    [TestCase(40.3f, 5f, -5f, ActionId.TidalLightRest)]
    public void StandingInTidalLightDies(float at, float x, float z, uint strip)
        => Crystallize(MainTank)
            .TeleportAt(at, to: new(x, z))
            .ShouldKill(strip, MainTank);

    // Off the west head's path, OT keeps Wyrmclaw until it runs out as the darkness stack lands.
    [Test]
    public void RedNotCaughtByHeadDies()
        => Crystallize(OffTank)
            .TeleportAt(24.5f, to: new(-5, -2))
            .ShouldDieOfStatus(StatusId.Wyrmclaw, OffTank);

    [Test]
    public void RedMissingTheSecondCatchLeavesABlueWithoutAPuddle()
        => Crystallize(MeleeDpsA)
            .StrayFrom(29f, 32f, _ => new(0.5f, 18f))
            .ShouldDieOfStatus(StatusId.Wyrmfang, ShieldHealer);

    // RH takes the puddle from MT's catch, which is R's.
    [Test]
    public void TakingAnothersPuddleKillsThem()
        => Crystallize(RegenHealer)
            .TeleportAt(36.15f, to: new(-7.9f, 9.7f))
            .TeleportAt(38.6f, to: new(-12.6f, -14f))
            .ShouldDieOfStatus(StatusId.Wyrmfang, PhysRangedDps);

    [Test]
    public void DarkEruptionOnAnotherDies()
        => Crystallize(RegenHealer)
            .TeleportAt(25.7f, to: new(8.6f, 13.8f))
            .ShouldKill(ActionId.DarkEruption, RegenHealer, ShieldHealer, MeleeDpsA, PhysRangedDps, CasterDps);

    [Test]
    public void ReturnSetByTheWallThrowsYouIntoIt()
        => Crystallize(OffTank)
            .StrayFrom(43f, 45f, _ => new(-15, -5))
            .ShouldKill(TheEnvironment, OffTank);

    [Test]
    public void WyrmclawRunningOutKills()
        => Crystallize(MainTank)
            .At(31f, p => p.Member(MainTank)!.AddStatus(StatusId.Wyrmclaw, 51.82f - 31f))
            .ShouldDieOfStatus(StatusId.Wyrmclaw, MainTank);

    [Test]
    public void WyrmfangRunningOutKills()
        => Crystallize(RegenHealer)
            .At(41f, p => p.Member(RegenHealer)!.AddStatus(StatusId.Wyrmfang, 51.82f - 41f))
            .ShouldDieOfStatus(StatusId.Wyrmfang, RegenHealer);

    [Test]
    public void BlueCaughtByHeadDies()
        => Crystallize(RegenHealer)
            .TeleportAt(24f, to: new(-11f, -5.5f))
            .ShouldKill(ActionId.LongingOfTheLost, RegenHealer);

    // The AI walks OT out of the head after its catch; stepping back in lets it catch again.
    [Test]
    public void RedCaughtTwiceDies()
        => Crystallize(OffTank)
            .TeleportAt(27.9f, to: new(-11.1f, 5.2f))
            .ShouldKill(ActionId.LongingOfTheLost, OffTank);

    [Test]
    public void SecondWingOnVulnDies()
        => Crystallize(OffTank)
            .TeleportAt(58.3f, to: new(-10.44f, -11f))
            .ShouldKill(ActionId.HallowedWingsKnockback, OffTank);

    [Test]
    public void NonTankFrontOfWingDies()
        => Crystallize(CasterDps)
            .TeleportAt(53.8f, to: new(10.5f, -7.5f))
            .ShouldKill(ActionId.HallowedWingsKnockback, CasterDps)
            .StepSays("Puddles", "took the");

    [Test]
    public void WingKnockbackIntoWallDies()
        => Crystallize(MainTank)
            .TeleportAt(53.8f, to: new(-5, -8))
            .ShouldKill(TheEnvironment, MainTank);

    // JP sets Return by the middle, where only Arm's Length or Surecast keeps the first wing from
    // pushing you into the wall.
    [Test]
    public void JpWithoutAKnockbackBlockHitsTheWall()
        => Crystallize(CasterDps, strat: Jp)
            .FreezeAt(49f)
            .ShouldKill(TheEnvironment, CasterDps)
            .WindowSays("didn't have Arm's Length or Surecast up");

    [Test]
    public void JpBlockingTooEarlyHitsTheWall()
        => Crystallize(CasterDps, strat: Jp)
            .At(47f, p => p.Member(CasterDps)!.AddStatus(KnockbackImmunity.Surecast, KnockbackImmunity.Seconds))
            .FreezeAt(49f)
            .ShouldKill(TheEnvironment, CasterDps)
            .WindowSays("had already run out");

    // The wings come from the east and then the north, so the OT, out in the northeast, is in front for both.
    [Test]
    public void JpTankInFrontForBothWingsDiesWithoutACooldown()
        => JpTankAtTheWings()
            .ShouldKill(ActionId.HallowedWingsKnockback, OffTank)
            .WindowSays("didn't have your 40% cooldown up");

    // Level with the MT, whoever is a hair ahead counts as first. This OT is well ahead.
    [Test]
    public void JpTankAheadOfTheOtherDiesWithoutACooldown()
        => Crystallize(OffTank, strat: Jp)
            .WithMitigationChecks()
            .StrayFrom(43f, 45f, home => home + new Vector2(0, -1.5f))
            .ShouldKill(ActionId.HallowedWingsKnockback, OffTank)
            .WindowSays("didn't have your 40% cooldown up");

    [Test]
    public void JpTankPressingTheCooldownTooEarlyDies()
        => JpTankAtTheWings()
            .At(42f, p => p.Member(OffTank)!.AddStatus(Guardian, 15f))
            .ShouldKill(ActionId.HallowedWingsKnockback, OffTank)
            .WindowSays("had already run out when the second wing hit");

    private const ushort Guardian = 3829;

    private static NegativeRun<FruP4CrystallizeTimeScenario> JpTankAtTheWings()
        => Crystallize(OffTank, strat: Jp)
            .WithMitigationChecks()
            .FreezeAt(49f)
            .At(49.6f, p => p.Member(OffTank)!.AddStatus(KnockbackImmunity.ArmsLength, KnockbackImmunity.Seconds));

    [Test]
    public void JpOnlyTheTankInFrontForBothWingsNeedsACooldown([Values] PartyRole player, [Values(CrystallizeCorner.NW, CrystallizeCorner.NE)] CrystallizeCorner corner)
    {
        var tank = corner == CrystallizeCorner.NW ? MainTank : OffTank;
        var run = JpWings(player, corner, cooldown: false);
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(player == tank ? new[] { tank } : []), run.ToString);
        if (player != tank) return;
        var fact = run.Review!.Facts[(int)player].Single(f => f.Label == "Both wings").Text;
        Assert.That(Voice.Render(fact, player, run.Review.Seats), Does.StartWith("you take them").IgnoreCase);
    }

    [TestCase(MainTank, CrystallizeCorner.NW)]
    [TestCase(OffTank, CrystallizeCorner.NE)]
    public void JpTankInFrontForBothWingsLivesOnACooldown(PartyRole tank, CrystallizeCorner corner)
        => Assert.That(JpWings(tank, corner, cooldown: true).Deaths, Is.Empty);

    private static ScenarioRun JpWings(PartyRole player, CrystallizeCorner corner, bool cooldown)
    {
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), Jp, 1, new ScenarioRunOptions
        {
            PlayerRole = player,
            UserActionsEnabled = true,
            StopAt = 62f,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(49f, null)],
            Overrides = o => ((FruP4CrystallizeTimeStateOverrides)o).Corner = corner,
            Probe = p =>
            {
                if (!p.Crossed(49.6f)) return;
                p.Member(player)!.AddStatus(KnockbackImmunity.ArmsLength, KnockbackImmunity.Seconds);
                if (cooldown) p.Member(player)!.AddStatus(Guardian, 15f);
            },
        });
        Assert.That(run.Failure, Is.Null, run.ToString);
        return run;
    }

    [Test]
    public void JpReturnPastTheMiddleHitsTheWallOnTheSecondWing()
        => Crystallize(CasterDps, strat: Jp)
            .StrayFrom(43f, 45f, _ => new(0, 2))
            .ShouldKill(TheEnvironment, CasterDps)
            .WindowSays("a few steps north of the middle");

    [Test]
    public void SpiritTakerKnockbackIntoWallDies()
        => Crystallize(ShieldHealer)
            .TeleportAt(48.3f, to: new(-6.5f, -7.5f))
            .ShouldKill(TheEnvironment, ShieldHealer);

    [Test]
    public void NonTankJoiningSoloAkhMornDies()
        => Crystallize(MeleeDpsA)
            .TeleportAt(68.8f, to: new(-9.33f, 0.1f))
            .ShouldKill(ActionId.AkhMornUsurperHit, MeleeDpsA);

    // NA 7-1 alternates its solo tank: the OT soloed Darklit's Akh Morn, so here the MT solos, west.
    [Test]
    public void NaMainTankSolosTheSecondAkhMorn()
    {
        var held = new Dictionary<PartyRole, System.Numerics.Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsA,
            StopAt = 71f,
            Probe = p =>
            {
                if (!p.Crossed(68.8f)) return;
                foreach (var role in AnoMech.Scenarios.PerRole.All)
                    if (p.Member(role) is { } member) held[role] = member.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(held[MainTank].X, Is.LessThan(-8f), $"MainTank at {held[MainTank]}");
            foreach (var role in AnoMech.Scenarios.PerRole.All.Where(r => r != MainTank))
                Assert.That(held[role].Length(), Is.LessThan(1.5f), $"{role} at {held[role]}");
        });
    }

    // LPDU 4-4: MT, H1, M1 and R1 share the Usurper's; one short, it lands as a tank buster on the rest.
    [Test]
    public void LightPartyOneShortOfAkhMornKillsItsNonTanks()
        => Crystallize(MeleeDpsA, strat: Lpdu)
            .TeleportAt(68.5f, to: new(0, 12))
            .ShouldKill(ActionId.AkhMornUsurperHit, RegenHealer, PhysRangedDps);

    [Test]
    public void FireworkOnFragmentFails()
        => Crystallize(RegenHealer)
            .TeleportAt(25.7f, to: new(0, -13))
            .ShouldFail();

    [Test]
    public void SpiritTakerOnFragmentFails()
        => Crystallize(PhysRangedDps)
            .TeleportAt(48.3f, to: new(0, -12))
            .ShouldFail()
            .WindowSays("spread for Spirit Taker");
}
