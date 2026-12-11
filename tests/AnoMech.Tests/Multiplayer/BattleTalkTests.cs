using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Umad;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A boss line is the host's run's: each peer's game shows it as the host's did, the line, its
// speaker and how long it stays up, and one a peer's own run says shows nowhere. A peer refuses a
// line no scenario of this build says or a speaker with no name, and cuts a line held up longer
// than any lasts.
public class BattleTalkTests
{
    private const int Host = 0, Peer = 1;
    private const uint Kefka = UmadConstants.BNpcNameId.Kefka;
    private const uint Nameless = 0;
    private const uint Line = TopConstants.BattleTalkId.InitiatingDirectAnalysis, LineNoScenarioSays = 2;

    [Test]
    public void APeerShowsTheLineAsTheHostsGameDoes()
    {
        var run = Say(Host, (10, Kefka, Line, 6000));
        Assert.That(Lines(run.Host), Is.EqualTo(new[] { "35800 speaker=7131 duration_ms=6000" }));
        Assert.That(Lines(run.Peers[0]), Is.EqualTo(Lines(run.Host)));
    }

    [Test]
    public void APeersOwnRunSaysNoLine()
    {
        var run = Say(Peer, (10, Kefka, Line, 6000));
        Assert.That(Lines(run.Peers[0]), Is.Empty);
        Assert.That(Lines(run.Host), Is.Empty);
    }

    [Test]
    public void APeerRefusesWhatNoLineOfThisBuildSays()
    {
        var run = Say(Host, (10, Kefka, LineNoScenarioSays, 6000), (11, Nameless, Line, 6000), (12, Kefka, Line, 600_000));
        Assert.That(Lines(run.Host), Is.EqualTo(new[]
        {
            "2 speaker=7131 duration_ms=6000",
            "35800 speaker=0 duration_ms=6000",
            "35800 speaker=7131 duration_ms=600000",
        }));
        Assert.That(Lines(run.Peers[0]), Is.EqualTo(new[] { "35800 speaker=7131 duration_ms=30000" }));
        Assert.That(run.Host.Log.Warnings, Has.Some.Contains("[SimAssets] Host: BattleTalk"), "the host's warning for the line no scenario says");
    }

    private static MultiplayerRun Say(int client, params (double At, uint Speaker, uint Text, uint DurationMs)[] lines)
    {
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)],
            immortal: true, inputs: lines.Select(l => (l.At, client, (Action<TestClient>)(c => c.Game.World.Map.BattleTalk(l.Speaker, l.Text, l.DurationMs)))));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "lines the fight ended before");
        return run;
    }

    private static List<string> Lines(TestClient client)
        => client.Fake.Timeline.Rows.Where(r => r["kind"] == "battle_talk").Select(r => $"{r["id"]} {r["detail"]}").ToList();
}
