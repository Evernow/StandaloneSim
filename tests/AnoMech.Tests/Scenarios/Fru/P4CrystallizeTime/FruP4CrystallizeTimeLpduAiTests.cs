using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU sets Return in the corner both Tidal Lights started from: G1 on the left and G2 on the right as
// you look out at it, each tank on one of the floor's outer circles and the group on its ring behind.
public class FruP4CrystallizeTimeLpduAiTests
{
    private const float ReturnHeld = 44.75f;

    private static readonly int Lpdu = new FruP4CrystallizeTimeScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Group == "EU")
        .index;

    [Test]
    public void EachGroupSetsReturnBehindItsTankInTheCorner([Values] CrystallizeCorner corner)
    {
        var at = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), Lpdu, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o => ((FruP4CrystallizeTimeStateOverrides)o).Corner = corner,
            Probe = p =>
            {
                if (!p.Crossed(ReturnHeld)) return;
                foreach (var role in PerRole.All) at[role] = p.Member(role)!.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);

        var (outX, outZ) = corner switch
        {
            CrystallizeCorner.NW => (-1, -1),
            CrystallizeCorner.NE => (1, -1),
            CrystallizeCorner.SE => (1, 1),
            _ => (-1, 1),
        };
        var outward = Vector2.Normalize(new Vector2(outX, outZ));
        var left = new Vector2(outward.Y, -outward.X);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                var p = new Vector2(at[role].X, at[role].Z);
                var side = role is MainTank or RegenHealer or MeleeDpsA or PhysRangedDps ? 1 : -1;
                Assert.That(Vector2.Dot(p, outward), Is.EqualTo(role.IsTank() ? 15.9f : 13.4f).Within(0.5f), $"{role} at {p}, out");
                Assert.That(Vector2.Dot(p, left) * side, Is.EqualTo(role.IsTank() ? 3.3f : 3.1f).Within(0.5f), $"{role} at {p}, to its side");
            }
        });
    }
}
