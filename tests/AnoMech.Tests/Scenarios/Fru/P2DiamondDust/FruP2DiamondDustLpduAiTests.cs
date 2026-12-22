using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustRolls;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU: both light parties walk the rim clockwise for Sinbound Holy, unless the Mirror stands one
// marker clockwise of the party, which then walks anticlockwise. After the last puddle each party
// walks on to the spot behind or opposite the Mirror when it is a marker ahead and clear of puddles.
public class FruP2DiamondDustLpduAiTests
{
    private const float PreIce = 39.85f;
    private const float OctantTolerance = 0.15f;

    private static readonly int Lpdu = new FruP2DiamondDustScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Name == "LPDU")
        .index;

    private static readonly PartyRole[] NorthParty = [MainTank, RegenHealer, MeleeDpsA, PhysRangedDps];
    private static readonly PartyRole[] SouthParty = [OffTank, ShieldHealer, MeleeDpsB, CasterDps];

    [TestCase(2, 2, 6, TestName = "Mirror two markers clockwise: the party walks clockwise behind it")]
    [TestCase(3, 3, 7, TestName = "Mirror three markers clockwise: behind it and opposite it")]
    [TestCase(7, 3, 7, TestName = "Mirror one marker anticlockwise: opposite it and behind it")]
    [TestCase(1, 6, 6, TestName = "Mirror one marker clockwise: that party walks anticlockwise")]
    public void SinboundHolyEndsWhereTheGuideSays(int mirror, int northEnds, int southEnds)
    {
        foreach (var twin in new[] { DiamondDustTwin.Stillness, DiamondDustTwin.Silence })
        {
            var preIce = Capture(PreIce, mirror, twin);
            ExpectOctants(preIce, NorthParty.ToDictionary(r => r, _ => northEnds));
            ExpectOctants(preIce, SouthParty.ToDictionary(r => r, _ => southEnds));
        }
    }

    private static Dictionary<PartyRole, Vector3> Capture(float at, int mirror, DiamondDustTwin twin)
    {
        var positions = new Dictionary<PartyRole, Vector3>();
        var options = new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o =>
            {
                var pins = (RollPins)o;
                pins.Pin(Kick, DiamondDustKick.Axe);
                pins.Pin(Twin, twin);
                pins.Pin(FirstIcicle, Direction.N);
                pins.Pin(FrigidStones, RoleGroup.Supports);
                pins.Pin(Mirror, Direction.All[mirror]);
                pins.Pin(Gaze, Direction.N);
            },
            Probe = p =>
            {
                if (!p.Crossed(at)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member)
                        positions[role] = member.Position;
            },
        };
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), Lpdu, seed: 1, options);
        Assert.That(run.Passed, Is.True, run.ToString);
        return positions;
    }

    private static void ExpectOctants(Dictionary<PartyRole, Vector3> positions, Dictionary<PartyRole, int> expected)
    {
        Assert.Multiple(() =>
        {
            foreach (var (role, octant) in expected)
            {
                var p = positions[role];
                var actual = MathF.Atan2(p.X, -p.Z) / (MathF.PI / 4);
                var off = ((actual - octant) % 8 + 12) % 8 - 4;
                Assert.That(MathF.Abs(off), Is.LessThan(OctantTolerance), $"{role} at octant {actual:F2}, expected {octant}");
            }
        });
    }
}
