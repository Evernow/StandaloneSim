using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The JP Mana strat spreads for Spirit Taker with the second Tidal Light's origin as north: MT and
// ST far in its two corners, D3/D4 on its intercard markers, H1/H2 on the sides, D1/D2 on the far
// intercards. Return is set in a Y facing that same north, and everyone blocks the first wing's push.
// Akh Morn 2 is 7:1 with the ST solo, east of the party stack.
public class FruP4CrystallizeTimeJpAiTests
{
    private const float ReturnHeld = 44.75f;
    private const float FirstWingOver = 57.5f;
    private const float SecondWingOver = 60.7f;
    private const float SpreadHeld = 48.25f;
    private const float AkhMornHeld = 68.8f;

    private static readonly int Mana = new FruP4CrystallizeTimeScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai is FruP4CrystallizeTimeJpAi)
        .index;

    [TestCase(CrystallizeCorner.NW, 0)]
    [TestCase(CrystallizeCorner.SE, 4)]
    public void SpiritTakerSpreadsAroundTheSecondLinesOrigin(CrystallizeCorner corner, int relativeNorth)
    {
        var spread = Run(corner, SpreadHeld)[0];
        Assert.Multiple(() =>
        {
            ExpectAt(spread, MainTank, relativeNorth - 0.7f, 17.6f);
            ExpectAt(spread, OffTank, relativeNorth + 0.7f, 17.6f);
            ExpectAt(spread, PhysRangedDps, relativeNorth - 1, 10);
            ExpectAt(spread, CasterDps, relativeNorth + 1, 10);
            ExpectAt(spread, RegenHealer, relativeNorth - 2, 10);
            ExpectAt(spread, ShieldHealer, relativeNorth + 2, 10);
            ExpectAt(spread, MeleeDpsA, relativeNorth - 3, 10);
            ExpectAt(spread, MeleeDpsB, relativeNorth + 3, 10);
        });
    }

    [Test]
    public void ReturnIsAYFacingTheSecondLinesOriginAndOnlyTheSecondWingMovesAnyone([Values] CrystallizeCorner corner)
    {
        var at = Run(corner, ReturnHeld, FirstWingOver, SecondWingOver);
        var north = corner is CrystallizeCorner.NW or CrystallizeCorner.NE ? 1 : -1;
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                var spot = (role switch
                {
                    MainTank => new Vector3(-11.2f, 0, -13.9f),
                    OffTank => new Vector3(11.2f, 0, -13.9f),
                    _ => new Vector3(0, 0, -3.5f),
                }) * north;
                Assert.That(Vector3.Distance(at[0][role], spot), Is.LessThan(0.9f), $"{role} set Return at {at[0][role]}");
                Assert.That(Vector3.Distance(at[1][role], at[0][role]), Is.LessThan(0.1f), $"{role} after the first wing at {at[1][role]}");
                Assert.That(Vector3.Distance(at[2][role], at[0][role] + new Vector3(0, 0, 20 * north)), Is.LessThan(0.1f), $"{role} after the second wing at {at[2][role]}");
            }
        });
    }

    [Test]
    public void TheOffTankSolosAkhMorn()
    {
        var akhMorn = Run(CrystallizeCorner.NW, AkhMornHeld)[0];
        Assert.Multiple(() =>
        {
            Assert.That(Vector3.Distance(akhMorn[OffTank], new Vector3(9.3f, 0, 0)), Is.LessThan(1f), $"OffTank at {akhMorn[OffTank]}");
            foreach (var role in PerRole.All.Where(r => r != OffTank))
                Assert.That(akhMorn[role].Length(), Is.LessThan(1f), $"{role} at {akhMorn[role]}");
        });
    }

    private static IReadOnlyList<Dictionary<PartyRole, Vector3>> Run(CrystallizeCorner corner, params float[] times)
    {
        var at = times.Select(_ => new Dictionary<PartyRole, Vector3>()).ToList();
        var options = new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o =>
            {
                var overrides = (FruP4CrystallizeTimeStateOverrides)o;
                overrides.Corner = corner;
                overrides.SlowNorthwest = true;
            },
            Probe = p =>
            {
                for (var i = 0; i < times.Length; i++)
                    if (p.Crossed(times[i])) Capture(p, at[i]);
            },
        };
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), Mana, seed: 1, options);
        Assert.That(run.Passed, Is.True, run.ToString);
        return at;
    }

    private static void Capture(ScenarioProbe probe, Dictionary<PartyRole, Vector3> into)
    {
        foreach (var role in PerRole.All)
            if (probe.Member(role) is { } member)
                into[role] = member.Position;
    }

    private static void ExpectAt(Dictionary<PartyRole, Vector3> positions, PartyRole role, float octant, float radius)
    {
        var p = positions[role];
        var actual = MathF.Atan2(p.X, -p.Z) / (MathF.PI / 4);
        var off = ((actual - octant) % 8 + 12) % 8 - 4;
        var r = new Vector2(p.X, p.Z).Length();
        Assert.That(MathF.Abs(off), Is.LessThan(0.1f), $"{role} at octant {actual:F2}, expected {octant}");
        Assert.That(r, Is.EqualTo(radius).Within(0.6f), $"{role} at radius {r:F1}");
    }
}
