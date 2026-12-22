using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Every client shows each player with their own job: before the zone in the plugin's Party panel,
// with the game's party list left as it was; in the zone in the game's list, on the player's copy
// as a bot shows its own. A host and two peers.
public class PartyListTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    // None of them the job a bot plays in that seat.
    private static readonly Dictionary<PartyRole, JobId> Jobs = new()
    {
        [PartyRole.MeleeDpsA] = JobId.Reaper,
        [PartyRole.MainTank] = JobId.Gunbreaker,
        [PartyRole.CasterDps] = JobId.Pictomancer,
    };

    [Test]
    public void EveryClientListsEachPlayerWithTheirOwnJob()
    {
        var panel = new Dictionary<string, List<(string Name, byte ClassJob)>>();
        var lobby = new Dictionary<string, List<(string Name, byte ClassJob)>>();
        var zone = new Dictionary<string, List<(string Name, byte ClassJob)>>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            configure: c => c.Fake.BattleCharas.Player.ClassJob = (byte)Jobs[c.Seat],
            beforeFrame: c =>
            {
                var listed = c.Fake.PartyHud.Listed.ToList();
                if (c.Game.World.Map.IsInInstance) zone[c.Name] = listed;
                else if (!zone.ContainsKey(c.Name))
                {
                    panel[c.Name] = OnPanel(c);
                    if (listed.Count > 0) lobby[c.Name] = listed;
                }
                if (c.IsHost && c.Game.ActiveScenario != null && c.Game.Events.Elapsed >= 3) c.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);

        var players = run.Peers.Prepend(run.Host).ToList();
        var problems = new List<string>();
        foreach (var viewer in players)
        {
            var own = (viewer.Fake.BattleCharas.Player.Name, (byte)Jobs[viewer.Seat]);
            var expected = players.OrderBy(p => (int)p.Seat).Select(p => (p.Name, (byte)Jobs[p.Seat])).ToList();
            var shown = panel.GetValueOrDefault(viewer.Name) ?? [];
            TestContext.Out.WriteLine($"{viewer.Name}'s Party panel before the zone: {Describe(shown)}");
            if (!shown.SequenceEqual(expected)) problems.Add($"{viewer.Name}'s Party panel had {Describe(shown)} before the zone, not {Describe(expected)}");
            if (lobby.TryGetValue(viewer.Name, out var touched)) problems.Add($"{viewer.Name}'s game party list was changed before the zone: {Describe(touched)}");

            var inZone = zone.GetValueOrDefault(viewer.Name) ?? [];
            TestContext.Out.WriteLine($"{viewer.Name} listed in the zone: {Describe(inZone)}");
            if (inZone.Count != 8) problems.Add($"{viewer.Name} listed {inZone.Count} members in the zone, not 8");
            if (inZone.FirstOrDefault() != own) problems.Add($"{viewer.Name} listed {Describe(inZone.Take(1))} first in the zone, not {Describe([own])}");
            foreach (var other in players.Where(p => p != viewer))
                if (!inZone.Contains((other.Name, (byte)Jobs[other.Seat])))
                    problems.Add($"{viewer.Name} didn't list {other.Name} as {Jobs[other.Seat]} in the zone");
        }
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    // What the panel draws from, one row per taken seat.
    private static List<(string Name, byte ClassJob)> OnPanel(TestClient client)
        => client.Multiplayer.Session.ClaimedBy.OrderBy(kv => (int)kv.Key)
            .Select(kv => (client.Multiplayer.Session.NameOf(kv.Value), client.Multiplayer.Session.JobOf(kv.Value))).ToList();

    private static string Describe(IEnumerable<(string Name, byte ClassJob)> listed)
        => "[" + string.Join(", ", listed.Select(l => $"{l.Name} {(JobId)l.ClassJob}")) + "]";
}
