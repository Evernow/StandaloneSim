using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.CrypticPortal;
using static AnoMech.Scenarios.Ass.CrypticPortal.AssCrypticPortalRolls;

namespace AnoMech.Tests;

// Where the party stands for each pattern of the first portals: tank and
// healer at the side walls of their own half, melee and ranged at the north and south walls or, when
// both of theirs burn, the middle of a side wall.
public class AssCrypticPortalAiTests
{
    private const float Tolerance = 1f;

    private static readonly Vector2 TankWest = new(-14f, -10.4f), TankEast = new(14f, -10.4f);
    private static readonly Vector2 HealerWest = new(-13.9f, 9.5f), HealerEast = new(13.9f, 9.5f);
    private static readonly Vector2 MeleeWest = new(-5f, -19.2f), MeleeEast = new(5f, -19.2f);
    private static readonly Vector2 MeleeMiddleWest = new(-9.4f, 0f), MeleeMiddleEast = new(9.4f, 0f);
    private static readonly Vector2 RangedWest = new(-5.6f, 18.7f), RangedEast = new(5.6f, 18.7f);
    private static readonly Vector2 RangedMiddleWest = new(-8.4f, -0.2f), RangedMiddleEast = new(8.4f, -0.2f);

    private static IEnumerable<TestCaseData> Patterns()
    {
        static TestCaseData Case(FireballPortals portals, Vector2 tank, Vector2 healer, Vector2 melee, Vector2 ranged)
            => new TestCaseData(portals, new Dictionary<PartyRole, Vector2>
            {
                [PartyRole.MainTank] = tank,
                [PartyRole.RegenHealer] = healer,
                [PartyRole.MeleeDpsA] = melee,
                [PartyRole.PhysRangedDps] = ranged,
            }).SetArgDisplayNames(portals.Label);

        yield return Case(FireballPortals.A1, TankWest, HealerEast, MeleeWest, RangedEast);
        yield return Case(FireballPortals.A2, TankEast, HealerWest, MeleeEast, RangedMiddleWest);
        yield return Case(FireballPortals.A3, TankEast, HealerWest, MeleeEast, RangedWest);
        yield return Case(FireballPortals.A4, TankWest, HealerWest, MeleeWest, RangedMiddleWest);
        yield return Case(FireballPortals.A5, TankEast, HealerWest, MeleeMiddleEast, RangedWest);
        yield return Case(FireballPortals.A6, TankEast, HealerEast, MeleeMiddleEast, RangedEast);
        yield return Case(FireballPortals.B1, TankWest, HealerEast, MeleeWest, RangedMiddleEast);
        yield return Case(FireballPortals.B2, TankWest, HealerEast, MeleeMiddleWest, RangedEast);
        yield return Case(FireballPortals.B3, TankEast, HealerEast, MeleeEast, RangedMiddleEast);
        yield return Case(FireballPortals.B4, TankWest, HealerEast, MeleeWest, RangedEast);
        yield return Case(FireballPortals.B5, TankEast, HealerWest, MeleeEast, RangedWest);
        yield return Case(FireballPortals.B6, TankWest, HealerWest, MeleeMiddleWest, RangedWest);
    }

    [TestCaseSource(nameof(Patterns))]
    public void EachRoleTakesItsSpotForTheFirstLeaps(FireballPortals portals, Dictionary<PartyRole, Vector2> expected)
    {
        var at = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(typeof(AssZelessScenario), strat: 0, seed: 1, new ScenarioRunOptions
        {
            Start = ZelessRuns.Only(ZelessPractice.CrypticPortal),
            Overrides = o => ((RollPins)o).Pin(Portals, portals),
            Probe = p =>
            {
                if (p.Time >= ZelessRuns.At(ZelessPractice.CrypticPortal, AssCrypticPortal.FirstLeapAt) - 0.05f) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) at[role] = member.Position;
            },
        });
        Assert.That(run.Passed, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var (role, spot) in expected)
            {
                Assert.That(at.TryGetValue(role, out var p), $"{role} not seen");
                Assert.That(Vector2.Distance(new Vector2(p.X, p.Z), spot), Is.LessThanOrEqualTo(Tolerance),
                    $"{role} at ({p.X:F1}, {p.Z:F1}) for the first leap, not ({spot.X:F1}, {spot.Y:F1})");
            }
        });
    }
}
