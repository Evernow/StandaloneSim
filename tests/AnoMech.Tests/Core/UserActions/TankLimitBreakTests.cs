using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P4BlueScreen;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// A tank LB3's status reaches its user 1.34s after the press, then each other member 0.1335s after
// the one before. In TOP P4 Blue Screen (full gauge), the OT bot, a PLD, presses Last Bastion at 2s.
public class TankLimitBreakTests
{
    private const ushort LastBastion = 196;
    private const float Frame = ScenarioRun.FrameSeconds + 1e-3f;

    [Test]
    public void StatusReachesTheUserFirstThenEveryoneElseApart()
    {
        var (ordered, pressedAt) = (false, 0f);
        var gained = new Dictionary<PartyRole, float>();
        ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = CasterDps,
            StopAt = 6f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (p.Crossed(2f)) (ordered, pressedAt) = (p.World.Party.UseLimitBreak(OffTank, mechanic: true), p.Time);
                foreach (var role in PerRole.All)
                    if (!gained.ContainsKey(role) && p.Member(role)?.HasStatus(LastBastion) == true) gained[role] = p.Time;
            },
        });

        Assert.That(ordered, Is.True);
        Assert.That(gained.Keys, Is.EquivalentTo(PerRole.All));
        Assert.That(gained[OffTank], Is.EqualTo(pressedAt + 1.34f).Within(Frame));
        var others = gained.Where(g => g.Key != OffTank).Select(g => g.Value).Order().ToList();
        for (var k = 0; k < others.Count; k++)
            Assert.That(others[k], Is.EqualTo(pressedAt + 1.34f + 0.1335f * (k + 1)).Within(Frame), $"member {k + 2}");
    }
}
