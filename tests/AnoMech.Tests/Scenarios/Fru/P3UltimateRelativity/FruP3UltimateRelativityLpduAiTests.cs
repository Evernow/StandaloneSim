using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU splits a pair of 10s DPS fires R1 M1 M2 R2 from south-west to south-east, and a pair of 30s
// support fires H1 MT OT H2 from north-west to north-east. North pinned to layout clock 0.
public class FruP3UltimateRelativityLpduAiTests
{
    private static readonly int Lpdu = new FruP3UltimateRelativityScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Name == "LPDU")
        .index;

    private static readonly Dictionary<PartyRole, RelativityDebuff> Debuffs = new()
    {
        [PhysRangedDps] = RelativityDebuff.ShortDps,
        [CasterDps] = RelativityDebuff.ShortDps,
        [MeleeDpsA] = RelativityDebuff.MediumDps,
        [MeleeDpsB] = RelativityDebuff.LongDps,
        [MainTank] = RelativityDebuff.LongSupport,
        [ShieldHealer] = RelativityDebuff.LongSupport,
        [OffTank] = RelativityDebuff.MediumSupport,
        [RegenHealer] = RelativityDebuff.ShortSupport,
    };

    [TestCase(1)]
    [TestCase(2)]
    public void PairedFiresSplitByLpduPriority(int seed)
    {
        var firstFire = Capture(FruP3UltimateRelativityState.FireAt(0) - 0.05f, seed);
        var thirdFire = Capture(FruP3UltimateRelativityState.FireAt(2) - 0.05f, seed);
        Assert.Multiple(() =>
        {
            ExpectToward(firstFire, PhysRangedDps, clock: 5);
            ExpectToward(firstFire, CasterDps, clock: 3);
            ExpectToward(thirdFire, MainTank, clock: 7);
            ExpectToward(thirdFire, ShieldHealer, clock: 1);
        });
    }

    private static Dictionary<PartyRole, Vector3> Capture(float at, int seed)
    {
        var positions = new Dictionary<PartyRole, Vector3>();
        var options = new ScenarioRunOptions
        {
            PlayerRole = RegenHealer,
            Overrides = o =>
            {
                var overrides = (FruP3UltimateRelativityStateOverrides)o;
                overrides.Debuffs = Debuffs;
                overrides.DpsIce = true;
                overrides.North = 0;
            },
            Probe = p =>
            {
                if (!p.Crossed(at)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member)
                        positions[role] = member.Position;
            },
        };
        var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), Lpdu, seed, options);
        Assert.That(run.Passed, Is.True, run.ToString);
        return positions;
    }

    private static void ExpectToward(Dictionary<PartyRole, Vector3> positions, PartyRole role, int clock)
    {
        var p = positions[role];
        var octant = MathF.Atan2(p.X, -p.Z) / (MathF.PI / 4);
        var off = ((octant - clock) % 8 + 12) % 8 - 4;
        Assert.That(MathF.Abs(off), Is.LessThan(0.3f), $"{role} toward clock {octant:F2}, expected {clock}");
    }
}
