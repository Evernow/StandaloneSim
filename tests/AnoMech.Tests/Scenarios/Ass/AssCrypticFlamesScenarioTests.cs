using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.CrypticFlames;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.CrypticFlames.AssCrypticFlamesRolls;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.ZelessRuns;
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

    private static NegativeRun<AssZelessScenario> CrypticFlames(PartyRole player)
        => Negative<AssZelessScenario>(player).From(Only(ZelessPractice.CrypticFlames)).Overrides<RollPins>(Pin);

    // The last beam is the farthest off, and the boss walks after its tank.
    [Test]
    public void ATankOnTheFourthBrandGetsEveryoneToTheEnd([ValueSource(typeof(LaserOrder), nameof(LaserOrder.All))] LaserOrder order)
    {
        var seed = 0;
        foreach (var west in WestMirrors.All)
        foreach (var north in NorthMirrors.All)
        foreach (var first in new[] { FirstMirrors.WestWall, FirstMirrors.NorthWall })
        foreach (var fans in new[] { CastShadowFans.Clockwise, CastShadowFans.CounterClockwise })
        {
            var run = ScenarioRun.Execute(typeof(AssZelessScenario), 0, ++seed, new ScenarioRunOptions
            {
                Start = Only(ZelessPractice.CrypticFlames),
                WriteArtifactsOnFailure = false,
                Overrides = o =>
                {
                    var pins = (RollPins)o;
                    pins.Pin(Order, order);
                    pins.Pin(West, west);
                    pins.Pin(North, north);
                    pins.Pin(First, first);
                    pins.Pin(Fans, fans);
                    pins.Pin(Brands, MainTank, BrandNumber.Fourth);
                },
            });
            Assert.That(run.Passed, () => $"{west.Label}, {north.Label}, {first.Label}, {fans.Label}: {run}");
        }
    }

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
