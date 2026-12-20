using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.CrypticFlames;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.CrypticFlames.AssCrypticFlamesRolls;
using static AnoMech.Tests.NegativeRun;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: lasers 1 2 4 3 west to east (wires across z 3 1 -1 -3 first), west mirrors north (lines at
// z -15 -5 5) fire first, fast fans at 15°; Brands MT #1, RH #2, M1 #3, R #4.
//
//   23.05 Flames; RH waits at (-7.5,7.5).
//   33.00 M1 and R at (12,12), between the z 5 line and the wall.
//   33.80 the west mirrors' lines.
public class AssCrypticFlamesScenarioTests
{
    private static void Pin(RollPins o)
    {
        o.Pin(Order, LaserOrder.A);
        o.Pin(West, WestMirrors.North);
        o.Pin(North, NorthMirrors.West);
        o.Pin(First, FirstMirrors.WestWall);
        o.Pin(Fans, CastShadowFans.Clockwise);
        o.Pin(Brands, MainTank, BrandNumber.First);
        o.Pin(Brands, RegenHealer, BrandNumber.Second);
        o.Pin(Brands, MeleeDpsA, BrandNumber.Third);
        o.Pin(Brands, PhysRangedDps, BrandNumber.Fourth);
    }

    private static NegativeRun<AssCrypticFlamesScenario> CrypticFlames(PartyRole player)
        => Negative<AssCrypticFlamesScenario>(player).Overrides<RollPins>(Pin);

    [Test]
    public void BreakingSomeoneElsesWireKills()
    {
        CrypticFlames(RegenHealer)
            .TeleportAt(23.2f, to: new(-7.5f, 3f))
            .ShouldKill(ActionId.WrongLaser, RegenHealer);
    }

    [Test]
    public void AMirrorsLineKills()
    {
        CrypticFlames(PhysRangedDps)
            .TeleportAt(33f, to: new(12f, 5f))
            .ShouldKill(ActionId.BlazingBenifice, PhysRangedDps);
    }
}
