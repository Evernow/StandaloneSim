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
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// What else kills people in real pulls and none of the parts' own tests play.
public class M12sMoreMistakesTests
{
    private const M12sPart Slaughter = M12sPart.Slaughtershed;
    private const float Sobat = 54.02f;

    // -- Lindwurm --

    [Test]
    public void TakingAPurpleWithNothingUpDies()
        => From(M12sPart.MortalSlayer, MainTank, o => o.Pin(M12sRolls.FirstOrbs, OrbOrder.West12)).WithMitigationChecks().FreezeAt(On(29.5f, M12sPart.MortalSlayer)).ShouldKill(ActionId.MortalSlayerTank, MainTank);

    [Test]
    public void WalkingOffTheEdgeDies([Values(M12sPart.Act1, M12sPart.Replication1)] M12sPart part)
        => From(part, CasterDps, _ => { }).TeleportAt(On(part == M12sPart.Act1 ? 68f : 40f, part), new Vector2(20.8f, 0f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    private static void Act1(RollPins o)
    {
        o.Pin(M12sRolls.Bursting, RoleGroup.Supports);
        o.Pin(M12sRolls.SharedAmongTheRest, 0);
        o.Pin(M12sRolls.RavenousReachSafe, Direction.W);
        o.Pin(M12sRolls.BurstsLeave, Direction.NW);
        o.Pin(M12sRolls.MarkedHealer, 0);
        foreach (var (role, facing) in new[] { (OffTank, Facing.Front), (RegenHealer, Facing.Right), (ShieldHealer, Facing.Back), (MeleeDpsA, Facing.Right), (MeleeDpsB, Facing.Back), (PhysRangedDps, Facing.Left), (CasterDps, Facing.Left) }) o.Pin(M12sRolls.ConeFacings, role, facing);
    }

    [Test]
    public void FourCantTakeActOnesLastStack()
        => From(M12sPart.Act1, CasterDps, Act1).TeleportAt(On(86.9f, M12sPart.Act1), new Vector2(0f, 14f)).MoveBotAt(On(86.9f, M12sPart.Act1), PhysRangedDps, new Vector2(6f, 14f))
            .ShouldKill(ActionId.FourthWallFusionBurst, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB);

    [Test]
    public void BurstingAmongThoseWithTheStackKillsThem()
        => From(M12sPart.Act1, OffTank, Act1).TeleportAt(On(77.2f, M12sPart.Act1), new Vector2(-15f, -14.4f), -0.75f * MathF.PI).Seed(1333538884).ShouldKill(ActionId.FourthWallFusionStack, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps);

    private static NegativeRun<M12sScenario> Slaughtershed(PartyRole player) => From(Slaughter, player, o =>
    {
        o.Pin(M12sRolls.SlaughtershedSpreads, [RoleGroup.Dps, RoleGroup.Dps, RoleGroup.Dps]);
        o.Pin(M12sRolls.SlaughtershedStacks, [0, 0, 0]);
        o.Pin(M12sRolls.SlaughtershedOrbs, [Direction.W, Direction.W, Direction.W]);
        o.Pin(M12sRolls.SlaughtershedTells, [ArmsTell.SnakesWest, ArmsTell.SnakesWest, ArmsTell.SnakesWest]);
    });

    [Test]
    public void TwoHealersCantTakeTheStackOfSlaughtershed()
        => Slaughtershed(MainTank).TeleportAt(On(340.6f, Slaughter), new Vector2(0f, -14.9f)).MoveBotAt(On(340.6f, Slaughter), OffTank, new Vector2(3f, -14.9f))
            .ShouldKill(ActionId.SlaughtershedStack, RegenHealer, ShieldHealer);

    [Test]
    public void BringingYourSpreadToTheStackKillsThem()
        => Slaughtershed(CasterDps).TeleportTo(On(340.6f, Slaughter), p => At(p, RegenHealer)).ShouldKillSomeone(ActionId.SlaughtershedStack);

    // -- Lindwurm II --

    private static NegativeRun<M12sScenario> Kicked(PartyRole player) => From(M12sPart.Replication1, player, o => o.Pin(M12sRolls.DoubleSobats, [SobatTurn.Ahead, SobatTurn.Ahead, SobatTurn.Ahead]));

    [Test]
    public void TakingTheFirstKickAloneWithNothingUpDies()
        => Kicked(MainTank).WithMitigationChecks().FreezeAt(On(Sobat + 1f, M12sPart.Replication1)).ShouldKill(ActionId.DoubleSobatThenAhead, MainTank);

    [Test]
    public void StandingInTheFirstKickWithoutBeingATankDies()
        => Kicked(CasterDps).TeleportTo(On(Sobat + 5f, M12sPart.Replication1), p => At(p, MainTank)).ShouldKill(ActionId.DoubleSobatThenAhead, CasterDps);

    [Test]
    public void StandingInTheSecondKickDies()
        => Kicked(CasterDps).TeleportTo(On(Sobat + 9.4f, M12sPart.Replication1), p => InFrontOfHim(p, 5f)).ShouldKill(ActionId.DoubleSobatSecond, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingBesideTheFinisherDies()
        => Kicked(CasterDps).TeleportTo(On(Sobat + 12.4f, M12sPart.Replication1), p => At(p, OffTank)).ShouldKill(ActionId.EsotericFinisher, CasterDps);

    [Test]
    public void TakingTheFinisherWithNothingUpDies()
        => Kicked(OffTank).WithMitigationChecks().FreezeAt(On(Sobat + 7f, M12sPart.Replication1)).TeleportTo(On(Sobat + 11f, M12sPart.Replication1), p => InFrontOfHim(p, 9f)).ShouldKill(ActionId.EsotericFinisher, OffTank);

    private const M12sPart Rep2 = M12sPart.Replication2;

    // Slams for M1 (northwest) and MT (southwest), the splash on OT in the west, cones on RH (north) and M2 (south).
    private static NegativeRun<M12sScenario> Replication2(PartyRole player) => From(Rep2, player, o =>
    {
        PartyRole[] fromNorth = [RegenHealer, PhysRangedDps, CasterDps, ShieldHealer, MeleeDpsB, MainTank, OffTank, MeleeDpsA];
        for (var i = 0; i < 8; i++) o.Pin(M12sRolls.UnderstudyPlaces, fromNorth[i], Direction.All[i]);
        o.Pin(M12sRolls.CloneRing, [CloneAttack.Slam, CloneAttack.Burst, CloneAttack.Projection, CloneAttack.Projection, CloneAttack.Burst, CloneAttack.Slam]);
        o.Pin(M12sRolls.FirstCloneTethers, PerRole.All);
        o.Pin(M12sRolls.Netherwrath, Reach.Near);
    });

    [Test]
    public void StandingInTheLineToSomeoneElseDies()
        => Replication2(CasterDps).TeleportTo(On(117.9f, Rep2), p => (At(p, OffTank) + At(p, RegenHealer)) / 2f).ShouldKillSomeone(ActionId.ScaldingWaves);

    private const M12sPart Cells = M12sPart.MutatingCells;

    // Water and thunder first out of the west hole, wind and fire after.
    [TestCase(ActionId.LindwurmsWater, 207f, -10f, 3f)]
    [TestCase(ActionId.StraightforwardThunder, 207f, -10f, 11f)]
    [TestCase(ActionId.LindwurmsAero, 212.5f, -10f, 7f)]
    [TestCase(ActionId.SidewaysFire, 212.5f, -6.5f, 0f)]
    public void StandingInAnEruptionDies(uint action, float at, float x, float z)
        => From(Cells, CasterDps, o =>
        {
            foreach (var role in new[] { MainTank, RegenHealer, MeleeDpsA, PhysRangedDps }) o.Pin(M12sRolls.Mutations, role, Mutation.Alpha);
            o.Pin(M12sRolls.CloseSpheresAt, Direction.W);
            o.Pin(M12sRolls.CloseKinds, CloseSpheres.WaterAndThunder);
            o.Pin(M12sRolls.CloseSpheresLean, Direction.NW);
        }).TeleportAt(On(at, Cells), new Vector2(x, z)).ShouldKill(action, CasterDps);

    [Test]
    public void TakingNetherworldAloneDies()
        => From(Cells, CasterDps, o => o.Pin(M12sRolls.Netherworld, Reach.Far)).TeleportAt(On(218.9f, Cells), new Vector2(0f, 19f)).ShouldKill(ActionId.WailingWave, CasterDps);

    [Test]
    public void WalkingOffAnIslandDies()
        => From(M12sPart.IdyllicTowers, CasterDps, _ => { }).TeleportAt(On(400f, M12sPart.IdyllicTowers), new Vector2(23f, 0f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    private static SimEnemy Him(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII);

    private static Vector2 InFrontOfHim(ScenarioProbe p, float by) => Him(p) is var him ? new Vector2(him.Position.X + by * MathF.Sin(him.Rotation), him.Position.Z + by * MathF.Cos(him.Rotation)) : default;

    private static Vector2 At(ScenarioProbe p, PartyRole role) => p.Member(role)!.Position is var at ? new Vector2(at.X, at.Z) : default;
}
