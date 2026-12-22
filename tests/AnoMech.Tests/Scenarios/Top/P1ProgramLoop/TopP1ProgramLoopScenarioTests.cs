using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P1ProgramLoop;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Every roll is pinned: In Line 1 MT OT, 2 RH SH, 3 M1 M2, 4 C R, so each pair splits across the
// light parties (RH C M1 MT left) with no flex. Towers N+S shifted clockwise, then E+W counter-
// clockwise, E+W clockwise, N+S counter-clockwise; the first tethers on RH and SH, which the 3s at
// the front of the column take. The left party soaks the later cardinal and holds the later free
// one; a set's two towers resolve in cardinal order.
//
//   28.47 towers: MT S-W (-3,12), OT N-E (3,-12).      28.56 Blasters on M1 (-15,0), M2 (15,0).
//   37.47 towers: RH W-S (-12,3), SH E-N (12,-3).      37.52 Blasters on C (0,15), R (0,-15).
//   46.48 towers: M1 W-N (-12,-3), M2 E-S (12,3).      46.49 Blasters on MT (0,15), OT (0,-15).
//   55.48 towers: C S-E (3,12), R N-W (-3,-12).        55.44 Blasters on RH (-15,0), SH (15,0).
//
// Each set's next takers wait 4y beside the tower nearest their holder, and the just soaked and
// passed beside the next set's towers. A run pauses 5s after its first death.
public class TopP1ProgramLoopScenarioTests
{
    private static void Pin(TopP1ProgramLoopStateOverrides o)
    {
        foreach (var (role, number) in new[]
                 {
                     (MainTank, 1), (OffTank, 1), (RegenHealer, 2), (ShieldHealer, 2),
                     (MeleeDpsA, 3), (MeleeDpsB, 3), (CasterDps, 4), (PhysRangedDps, 4),
                 })
            o.Number[role] = number;
        o.Towers = [new LoopTowerSet(0, 2, 1), new LoopTowerSet(1, 3, -1), new LoopTowerSet(1, 3, 1), new LoopTowerSet(0, 2, -1)];
        o.FirstTetherHolders = [RegenHealer, ShieldHealer];
        o.TetherPassOrder = [PhysRangedDps, CasterDps, MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB];
    }

    private static NegativeRun<TopP1ProgramLoopScenario> Loop(PartyRole player)
        => Negative<TopP1ProgramLoopScenario>(player).Overrides<TopP1ProgramLoopStateOverrides>(Pin);

    [Test]
    public void DiesWalkingIntoWall()
        => Loop(CasterDps)
            .TeleportAt(5f, to: new(0, 20.5f))
            .ShouldKill(TheEnvironment, CasterDps);

    // 5y from M1, well off its tether and both towers.
    [Test]
    public void BystanderInABlasterDies()
        => Loop(RegenHealer)
            .TeleportAt(28.2f, to: new(-12, -4))
            .ShouldKill(ActionId.BlasterAoe, RegenHealer);

    // 6.7y from M1 and over 17y from everyone else.
    [Test]
    public void HoldersTooCloseKillEachOther()
        => Loop(MeleeDpsB)
            .TeleportAt(28.2f, to: new(-18, 6))
            .ShouldKill(ActionId.BlasterAoe, MeleeDpsA, MeleeDpsB);

    // OT, cleansed by its own tower at 28.47, stands in SH's: only SH, holding Looper, takes the hit.
    // A second Ruin would doom OT by 40.5.
    [Test]
    public void CleansedPlayerInASoakedTowerTakesNoHit()
    {
        var run = ScenarioRun.Execute(typeof(TopP1ProgramLoopScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            StopAt = 45f,
            Overrides = o => Pin((TopP1ProgramLoopStateOverrides)o),
            Takeovers = [new Takeover(37.2f, new Vector2(12, -3))],
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // M1 still holds Looper and its Blaster's HP Penalty, so RH's tower kills it; RH soaks as usual.
    [Test]
    public void SoakingUnderHpPenaltyKills()
        => Loop(MeleeDpsA)
            .TeleportAt(37.2f, to: new(-12, 3))
            .ShouldKill(ActionId.StorageViolationSolo, MeleeDpsA);

    // N's empty tower obliterates first and leaves everyone with Ruin: MT's soak of S, then the
    // Blasters on M1 and M2, are each a second one.
    [Test]
    public void UnsoakedTowerObliteratesIntoDoom()
        => Loop(OffTank)
            .TeleportAt(27.8f, to: new(0, -19))
            .ShouldKill(ActionId.StorageViolationSolo, MainTank)
            .ShouldKill(ActionId.BlasterAoe, MeleeDpsA, MeleeDpsB);

    // SH soaks OT's tower in its place; OT's Looper runs out at 31.05 and Memory Loss runs OT into
    // the wall. A bot, since a human's run is their own client's.
    [Test]
    public void UnsoakedLooperRunsIntoTheWall()
        => Loop(MainTank)
            .MoveBotAt(28.3f, OffTank, to: new(0, -19))
            .MoveBotAt(28.3f, ShieldHealer, to: new(3, -12))
            .ShouldKill(TheEnvironment, OffTank);

    // C never takes M1's tether: M1 carries its first Blaster's HP Penalty into the second, whose
    // blast also reaches RH soaking W-S. MT, due to wait beside that tower, keeps clear of it.
    [Test]
    public void KeepingTheTetherIntoTheNextBlasterKills()
        => Loop(CasterDps)
            .TeleportAt(28.7f, to: new(8, 16))
            .ShouldKill(ActionId.BlasterAoe, MeleeDpsA, RegenHealer);

    // LPDU: the higher of each pair in M1 M2 MT OT R1 R2 H1 H2 soaks the first tower clockwise from
    // north and holds the first free cardinal clockwise, so MT, RH and M1 take the other side.
    [Test]
    public void LpduHigherPrioritySoaksAndHoldsClockwiseFromNorth()
    {
        const int lpdu = 2;
        float[] looks = [28.4f, 28.5f, 37.4f, 46.4f];
        var at = new Dictionary<(PartyRole, float), Vector2>();
        var run = ScenarioRun.Execute(typeof(TopP1ProgramLoopScenario), lpdu, 1, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            Overrides = o => Pin((TopP1ProgramLoopStateOverrides)o),
            Probe = p =>
            {
                foreach (var look in looks)
                    if (p.Crossed(look))
                        foreach (var role in PerRole.All)
                            if (p.Member(role) is { } member)
                                at[(role, look)] = new Vector2(member.Position.X, member.Position.Z);
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Near(at[(MainTank, 28.4f)], new(3, -12), "MT soaks the north tower");
            Near(at[(OffTank, 28.4f)], new(-3, 12), "OT soaks the south tower");
            Near(at[(MeleeDpsA, 28.5f)], new(15, 0), "M1 holds east");
            Near(at[(MeleeDpsB, 28.5f)], new(-15, 0), "M2 holds west");
            Near(at[(RegenHealer, 37.4f)], new(12, -3), "RH soaks the east tower");
            Near(at[(MeleeDpsA, 46.4f)], new(12, 3), "M1 soaks the east tower");
        });
    }

    private static void Near(Vector2 actual, Vector2 expected, string what)
        => Assert.That(Vector2.Distance(actual, expected), Is.LessThan(3f), $"{what}: at ({actual.X:F1}, {actual.Y:F1})");

    // M1's tether goes to R, the first in the pass order, waiting beside OT's tower: its Blaster
    // fires there, through OT soaking and SH waiting, not on M1's corpse.
    [Test]
    public void DyingHolderPassesItsTether()
        => Loop(MeleeDpsA)
            .DropBelowArenaAt(27f, to: new(-15, 0))
            .ShouldKill(TheEnvironment, MeleeDpsA)
            .ShouldKill(ActionId.BlasterAoe, OffTank, ShieldHealer);
}
