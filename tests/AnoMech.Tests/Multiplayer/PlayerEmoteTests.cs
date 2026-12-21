using System.Globalization;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A player's emote plays on their copy on every other client, as the server shows another
// player's: in the fight and between runs, aimed at the seat they aimed it at, held as long as
// they hold a loop like /groundsit. Their own client already played it, and plays nothing more.
public class PlayerEmoteTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    private const double StopAt = 4;
    private const double Between = 6;
    // A perfect link: the frame it goes out on and the one it lands on.
    private const double MaxDelay = 0.5;

    // Emote sheet rows.
    private const ushort Wave = 16;
    private const ushort Cheer = 6;
    private const ushort GroundSit = 52;
    // CharacterModes EmoteLoop with its ModeParam, and Normal.
    private static readonly (byte Mode, byte Param) Seated = (3, 2);
    private static readonly (byte Mode, byte Param) Standing = (1, 0);

    private sealed record Emote(PartyRole Who, ushort Id, PartyRole? Target, bool Silent);

    [Test]
    public void EveryClientShowsEachPlayersEmoteOnTheirCopy()
    {
        var used = new List<(Emote Emote, double At)>();
        var loops = new List<(PartyRole Who, (byte Mode, byte Param) Loop, double At)>();
        void Use(TestClient client, Emote emote)
        {
            var target = emote.Target is { } seat ? client.Game.World.Party.Get(seat)!.EntityId : 0;
            client.Fake.Emotes.Use(emote.Id, target, emote.Silent);
            used.Add((emote, client.Fake.Timeline.Clock()));
        }
        void Hold(TestClient client, (byte Mode, byte Param) loop)
        {
            client.Fake.Emotes.OwnLoop = loop;
            loops.Add((client.Seat, loop, client.Fake.Timeline.Clock()));
        }
        var wave = new Emote(Peers[0].Role, Wave, Host.Role, false);
        var cheer = new Emote(Host.Role, Cheer, null, true);
        var sit = new Emote(Peers[1].Role, GroundSit, null, false);
        var script = new StayScript(StopAt)
            .InRun(1.5, wave.Who, c => Use(c, wave))
            .AfterStop(1, cheer.Who, c => Use(c, cheer))
            .AfterStop(2, sit.Who, c =>
            {
                Use(c, sit);
                Hold(c, Seated);
            })
            .AfterStop(4, sit.Who, c => Hold(c, Standing))
            // Still seated when the next run seats everyone again.
            .AfterStop(4.5, Host.Role, c => Hold(c, Seated));

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: Between, beforeFrame: script.BeforeFrame);
        Assert.That(run.Failure, Is.Null);
        Assert.That(script.Left, Is.Zero, "steps the run ended before");

        var problems = new List<string>();
        foreach (var viewer in run.Peers.Prepend(run.Host))
        {
            var shown = viewer.Fake.Timeline.Rows.Where(r => r["kind"] == "emote").ToList();
            foreach (var (emote, at) in used)
            {
                var who = $"{viewer.Name}'s copy of {emote.Who}";
                var rows = shown.Where(r => Shows(viewer, r, emote.Who) && r["id"] == emote.Id.ToString()).ToList();
                if (emote.Who == viewer.Seat)
                {
                    if (rows.Count > 0) problems.Add($"{viewer.Name}'s own player was sent their own emote {emote.Id} again");
                    continue;
                }
                if (rows.Count != 1)
                {
                    problems.Add($"{who} played emote {emote.Id} {rows.Count} times, not once");
                    continue;
                }
                var row = rows[0];
                var target = Name(viewer, row, "target");
                var delay = At(row) - at;
                TestContext.Out.WriteLine($"{who} played emote {emote.Id} at {target}, {delay:F2}s after it was used{(row["detail"] == "silent" ? ", silent" : "")}");
                if (target != (emote.Target?.ToString() ?? "nobody")) problems.Add($"{who} aimed emote {emote.Id} at {target}, not {emote.Target?.ToString() ?? "nobody"}");
                if (delay is < -0.001 or > MaxDelay) problems.Add($"{who} played emote {emote.Id} {delay:F2}s after it was used");
                if ((row["detail"] == "silent") != emote.Silent) problems.Add($"{who} played emote {emote.Id} {(emote.Silent ? "with" : "without")} its chat line");
            }

            var held = viewer.Fake.Timeline.Rows.Where(r => r["kind"] == "emote_loop").ToList();
            foreach (var who in loops.Select(l => l.Who).Distinct())
            {
                var rows = held.Where(r => Shows(viewer, r, who)).ToList();
                if (who == viewer.Seat)
                {
                    if (rows.Count > 0) problems.Add($"{viewer.Name}'s own player was sent their own loop");
                    continue;
                }
                var expected = loops.Where(l => l.Who == who).ToList();
                // Each change of what the copy holds: told again what it already holds is no change.
                var all = rows.Select(r => (At: At(r), Loop: (Mode: byte.Parse(r["id"], CultureInfo.InvariantCulture), Param: byte.Parse(r["detail"]["param=".Length..], CultureInfo.InvariantCulture)))).ToList();
                var got = all.Where((h, i) => i == 0 || h.Loop != all[i - 1].Loop).ToList();
                TestContext.Out.WriteLine($"{viewer.Name}'s copy of {who} held {string.Join(", ", got.Select(g => g.Loop))}");
                if (!got.Select(g => g.Loop).SequenceEqual(expected.Select(e => e.Loop)))
                    problems.Add($"{viewer.Name}'s copy of {who} held {string.Join(", ", got.Select(g => g.Loop))}, not {string.Join(", ", expected.Select(e => e.Loop))}");
                else
                    for (var i = 0; i < got.Count; i++)
                        if (got[i].At - expected[i].At is < -0.001 or > MaxDelay) problems.Add($"{viewer.Name}'s copy of {who} took {got[i].At - expected[i].At:F2}s to hold {got[i].Loop}");
                var copy = viewer.Fake.BattleCharas.Find(viewer.Game.World.Party.Get(who)!.EntityId);
                if (copy?.Loop != expected[^1].Loop) problems.Add($"{viewer.Name}'s copy of {who} ended holding {copy?.Loop}, not {expected[^1].Loop}");
            }
        }
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    // A peer's zone takes longer to load than the host's.
    private const float PeerLoadSeconds = 2;

    // Sat down before a peer's client was in the zone to be told: that client's copy sits too.
    [Test]
    public void APlayerSeatedBeforeAPeerEntersSitsOnTheirCopy()
    {
        double? satAt = null;
        var held = new Dictionary<string, (byte Mode, byte Param)?>();
        var script = new StayScript(StopAt);
        foreach (var peer in Peers)
            script.InRun(1, peer.Role, c => held[c.Name] = c.Fake.BattleCharas.Find(c.Game.World.Party.Get(Host.Role)!.EntityId)?.Loop);
        void BeforeFrame(TestClient c)
        {
            if (c.IsHost && satAt == null && c.Game.World.Map.IsInInstance && c.Game.World.Party.Player != null)
            {
                c.Fake.Emotes.OwnLoop = Seated;
                satAt = c.Fake.Timeline.Clock();
            }
            script.BeforeFrame(c);
        }
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, beforeFrame: BeforeFrame,
            configure: c => c.Fake.Zone.LoadSeconds = c.IsHost ? 0 : PeerLoadSeconds);
        Assert.That(run.Failure, Is.Null);
        Assert.That(script.Left, Is.Zero, "steps the run ended before");
        Assert.That(satAt, Is.LessThan(script.StartedAt), "the host sat after the run began");

        var problems = run.Peers.Where(p => held[p.Name] != Seated)
            .Select(p => $"{p.Name}'s copy of the host held {held[p.Name]?.ToString() ?? "nothing"} a second into the run, not {Seated}").ToList();
        foreach (var p in run.Peers) TestContext.Out.WriteLine($"{p.Name}'s copy of the host held {held[p.Name]}");
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    private static bool Shows(TestClient viewer, Dictionary<string, string> row, PartyRole seat) => Name(viewer, row, "actor") == seat.ToString();

    private static string Name(TestClient viewer, Dictionary<string, string> row, string column)
        => row[column] is { Length: > 0 } hex ? viewer.NameAt(uint.Parse(hex, NumberStyles.HexNumber), At(row)) : "nobody";

    private static double At(Dictionary<string, string> row) => double.Parse(row["t"], CultureInfo.InvariantCulture);
}
