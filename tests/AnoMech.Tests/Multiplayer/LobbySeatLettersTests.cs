using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3Monitors;
using AnoMech.Scenarios.Top.P4BlueScreen;
using AnoMech.Windows.ScenarioSettings;

namespace AnoMech.Tests;

// The lobby's seat list between runs, as the host tries TOP strats of every region: each client names
// the ranged seats as the host's pick does, whatever its own window last had, and nobody changes seat.
public class LobbySeatLettersTests
{
    private const string PhysRangedFirst = "MT OT H1 H2 M1 M2 R1 R2";
    private const string CasterFirst = "MT OT H1 H2 M1 M2 R2 R1";

    [TearDown]
    public void SelectNothing()
    {
        SettingsGrid.Zone = null;
        SettingsGrid.NamingStrat = null;
    }

    [Test]
    public void EveryClientNamesTheSeatsAsTheHostsPickDoes()
    {
        const double stay = 8;
        (int Strat, string Letters)[] picks = [(0, CasterFirst), (1, PhysRangedFirst), (2, PhysRangedFirst), (0, CasterFirst), (1, PhysRangedFirst)];
        var seen = new List<(string Client, int Pick, string Letters, string Seats)>();
        double? lobbySince = null;
        var run = MultiplayerRun.Play(typeof(TopP3MonitorsScenario), 0, 1,
            new PlayerSeat(PartyRole.PhysRangedDps), [new PlayerSeat(PartyRole.CasterDps)],
            immortal: true, runs: 2, between: stay, beforeFrame: client =>
            {
                var session = client.Multiplayer.Session;
                if (client.Game.LastRun is not { Ended: true } || session.Started) return;
                var blueScreen = client.Game.Catalog.Scenarios.Single(s => s is TopP4BlueScreenScenario);
                if (client.IsHost) lobbySince ??= client.Fake.Timeline.Clock();
                if (lobbySince is not { } since) return;
                var into = client.Fake.Timeline.Clock() - since;
                var pick = (int)into;
                if (pick >= picks.Length) return;
                if (client.IsHost) client.Multiplayer.PublishSelectedScenario(blueScreen, picks[pick].Strat);
                if (into - pick is < 0.5 or > 0.9) return;
                seen.Add((client.Name, pick, Letters(client, blueScreen, client.IsHost ? picks[pick].Strat : 0),
                    string.Join(" ", session.ClaimedBy.OrderBy(claim => claim.Key).Select(claim => $"{claim.Key}={session.NameOf(claim.Value)}"))));
            });
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            foreach (var client in new[] { "Host", "Peer1" })
            foreach (var (pick, expected) in picks.Select((p, i) => (i, p.Letters)))
                Assert.That(seen.Where(s => s.Client == client && s.Pick == pick).Select(s => s.Letters).Distinct(), Is.EqualTo(new[] { expected }), $"{client} on pick {pick}");
            Assert.That(seen.Select(s => s.Seats).Distinct(), Is.EqualTo(new[] { "PhysRangedDps=Host CasterDps=Peer1" }));
        });
    }

    // As the client's main window sets the grid up, in PartyRole order.
    private static string Letters(TestClient client, IScenario scenario, int strat)
    {
        SettingsGrid.Zone = scenario.Phase.Zone;
        SettingsGrid.NamingStrat = client.Multiplayer.SeatNamingStrat(new ScenarioSelection(scenario, strat, 0, null, null));
        return string.Join(" ", PerRole.All.Select(SettingsGrid.RoleLabel));
    }
}
