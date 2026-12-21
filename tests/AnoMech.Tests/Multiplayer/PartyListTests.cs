using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The native party list names each player with their own job: before the zone every player in
// the session, the client's own first and the rest by seat; in it each player's copy, as a bot
// shows its own. A host and two peers.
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
        var lobby = new Dictionary<string, List<(string Name, byte ClassJob)>>();
        var zone = new Dictionary<string, List<(string Name, byte ClassJob)>>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            configure: c => c.Fake.BattleCharas.Player.ClassJob = (byte)Jobs[c.Seat],
            beforeFrame: c =>
            {
                var listed = c.Fake.PartyHud.Listed.ToList();
                if (c.Game.World.Map.IsInInstance) zone[c.Name] = listed;
                else if (!zone.ContainsKey(c.Name)) lobby[c.Name] = listed;
                if (c.IsHost && c.Game.ActiveScenario != null && c.Game.Events.Elapsed >= 3) c.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);

        var players = run.Peers.Prepend(run.Host).ToList();
        var problems = new List<string>();
        foreach (var viewer in players)
        {
            var own = (viewer.Fake.BattleCharas.Player.Name, (byte)Jobs[viewer.Seat]);
            var expected = players.Where(p => p != viewer).OrderBy(p => (int)p.Seat).Select(p => (p.Name, (byte)Jobs[p.Seat])).Prepend(own).ToList();
            var before = lobby.GetValueOrDefault(viewer.Name) ?? [];
            TestContext.Out.WriteLine($"{viewer.Name} listed before the zone: {Describe(before)}");
            if (!before.SequenceEqual(expected)) problems.Add($"{viewer.Name} listed {Describe(before)} before the zone, not {Describe(expected)}");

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

    private static string Describe(IEnumerable<(string Name, byte ClassJob)> listed)
        => "[" + string.Join(", ", listed.Select(l => $"{l.Name} {(JobId)l.ClassJob}")) + "]";
}
