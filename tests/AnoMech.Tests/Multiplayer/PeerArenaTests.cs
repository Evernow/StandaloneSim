using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// The host takes its party through all of a fight's scenarios without leaving the zone, each stopped
// where it leaves the most of its arena, a new player joins and loads slowly, and they go through
// them all again. Each time, everyone gets the arena that scenario starts on in a zone nobody has
// played in.
public class PeerArenaTests
{
    private const int Seed = 1;
    private const float SlowLoad = 4f;
    // Past everyone's start and before anything the run times.
    private const float Begun = 0.5f;
    // Past what a run raises a second in.
    private const float Opened = 1.5f;

    private static readonly PlayerSeat Host = new(PartyRole.MainTank);
    private static readonly PlayerSeat Stays = new(PartyRole.CasterDps);
    private static readonly PlayerSeat Joins = new(PartyRole.RegenHealer);

    private static IEnumerable<TestCaseData> Fights()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer).GroupBy(s => s.Phase.Zone)
            .Select(fight => new TestCaseData(fight.Select(s => s.GetType()).ToList()).SetArgDisplayNames(fight.Key.Name));

    [TestCaseSource(nameof(Fights))]
    public void EveryoneStartsEachScenarioOnItsOwnArena(IReadOnlyList<Type> fight)
    {
        var fresh = fight.ToDictionary(s => s, Fresh);
        var round = fight.Select(s => (Scenario: s, StopAt: MathF.Max(Opened, ArenaLeavings.Moments(s, Seed)[0]))).ToList();
        var played = round.Concat(round).ToList();
        var run = MultiplayerRun.Play(fight[^1], 0, Seed, Host, [Stays, Joins], immortal: true, before: played.SkipLast(1).ToList(), lastJoinsAfter: fight.Count,
            stopAt: played[^1].StopAt, configure: client => client.Fake.Zone.LoadSeconds = client.Seat == Joins.Role ? SlowLoad : 0f);

        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Fights, Has.Count.EqualTo(played.Count));
        Assert.Multiple(() =>
        {
            foreach (var (i, client) in Enumerable.Range(0, played.Count).SelectMany(i => run.Peers.Prepend(run.Host).Select(client => (i, client))))
            {
                if (i < fight.Count && client.Seat == run.Peers[^1].Seat) continue;
                var (begun, opened) = fresh[played[i].Scenario];
                var who = $"{client.Name} ({client.Seat}), run {i + 1}: {played[i].Scenario.Name}{(i > 0 ? $" after {played[i - 1].Scenario.Name}" : "")}";
                Assert.That(FakeArena.Difference(LookAt(client, run.Fights[i].StartedAt + Begun), begun), Is.Null, $"{who}, {Begun} s in");
                Assert.That(FakeArena.Difference(LookAt(client, run.Fights[i].StartedAt + Opened), opened), Is.Null, $"{who}, {Opened} s in");
            }
        });
    }

    private static (IReadOnlyDictionary<string, string> Begun, IReadOnlyDictionary<string, string> Opened) Fresh(Type scenario)
    {
        using var stay = new SoloStay(scenario);
        stay.Start(scenario, Seed);
        stay.PlayTo(Begun);
        var begun = stay.Arena;
        stay.PlayTo(Opened);
        return (begun, stay.Arena);
    }

    private static IReadOnlyDictionary<string, string> LookAt(TestClient client, double at) => client.Fake.Arena.History.Last(l => l.At <= at).Look;
}
