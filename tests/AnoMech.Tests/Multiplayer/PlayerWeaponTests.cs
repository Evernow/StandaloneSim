using System.Globalization;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A player's copy on every other client has its weapon out while they have theirs out: in the
// fight and between runs, on a copy spawned again for the next run too. Drawing or sheathing it
// plays; a copy that appears with it already out just has it. A host and two peers.
public class PlayerWeaponTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    private const double StopAt = 4;
    private const double Between = 6;
    // A perfect link: the frame it goes out on and the one it lands on.
    private const double MaxDelay = 0.5;
    // A peer's zone takes longer to load than the host's.
    private const float PeerLoadSeconds = 2;

    [Test]
    public void EveryClientShowsEachPlayersWeaponAsTheyHoldIt()
    {
        var watch = new Watch();
        var script = new StayScript(StopAt)
            .InRun(1.5, Peers[0].Role, c => watch.Set(c, true))
            .InRun(2, Host.Role, c => watch.Set(c, true))
            .InRun(3, Host.Role, c => watch.Set(c, false))
            .AfterStop(1, Peers[0].Role, c => watch.Set(c, false))
            .AfterStop(2, Peers[1].Role, c => watch.Set(c, true))
            // Both still out when the next run seats everyone again.
            .AfterStop(4, Host.Role, c => watch.Set(c, true));
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: Between, beforeFrame: c =>
        {
            watch.Look(c);
            script.BeforeFrame(c);
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(script.Left, Is.Zero, "steps the run ended before");
        watch.Check(run, drawnAtTheEnd: [Host.Role, Peers[1].Role]);
    }

    // Out before a peer's client was in the zone: out on their copy as the fight starts, which is
    // when the host's first word of the players goes out.
    [Test]
    public void AWeaponDrawnBeforeAPeerEntersIsOutAsTheFightStarts()
    {
        var watch = new Watch();
        double? drawnAt = null;
        var script = new StayScript(StopAt);
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, beforeFrame: c =>
        {
            if (c.IsHost && drawnAt == null && c.Game.World.Map.IsInInstance && c.Game.World.Party.Player != null)
            {
                watch.Set(c, true);
                drawnAt = c.Fake.Timeline.Clock();
            }
            if (c.Game.ActiveScenario != null) watch.Look(c);
            script.BeforeFrame(c);
        }, configure: c => c.Fake.Zone.LoadSeconds = c.IsHost ? 0 : PeerLoadSeconds);
        Assert.That(run.Failure, Is.Null);
        Assert.That(drawnAt, Is.LessThan(script.StartedAt), "the host drew after the run began");
        watch.Check(run, drawnAtTheEnd: [Host.Role]);
    }

    // What each player holds and each client's copies of them show, frame by frame.
    private sealed class Watch
    {
        private readonly Dictionary<PartyRole, List<(double At, bool Drawn)>> held = [];
        private readonly Dictionary<(string Viewer, PartyRole Who), (FakeCharacter Copy, double Since)> wrong = [];
        private readonly Dictionary<(string Viewer, PartyRole Who), bool> last = [];
        private readonly List<string> problems = [];

        public void Set(TestClient client, bool drawn)
        {
            client.Fake.Weapon.OwnDrawn = drawn;
            if (!held.TryGetValue(client.Seat, out var changes)) held[client.Seat] = changes = [];
            changes.Add((client.Fake.Timeline.Clock(), drawn));
        }

        public void Look(TestClient viewer)
        {
            var now = (double)viewer.Fake.Timeline.Clock();
            foreach (var who in Peers.Prepend(Host).Select(s => s.Role).Where(r => r != viewer.Seat))
            {
                if (viewer.Game.World.Party.Get(who) is not { EntityId: not 0 } member || viewer.Fake.BattleCharas.Find(member.EntityId) is not { } copy) continue;
                var key = (viewer.Name, who);
                last[key] = copy.WeaponDrawn;
                if (copy.WeaponDrawn == Holds(who)) wrong.Remove(key);
                else if (!wrong.TryGetValue(key, out var since) || since.Copy != copy) wrong[key] = (copy, now);
                else if (now - since.Since > MaxDelay)
                {
                    problems.Add($"{viewer.Name}'s copy of {who} had its weapon {Word(copy.WeaponDrawn)} at {now:F2}, {MaxDelay}s after it should have been {Word(!copy.WeaponDrawn)}");
                    wrong[key] = (copy, double.MaxValue);
                }
            }
        }

        public void Check(MultiplayerRun run, PartyRole[] drawnAtTheEnd)
        {
            foreach (var viewer in run.Peers.Prepend(run.Host))
            {
                var rows = viewer.Fake.Timeline.Rows.Where(r => r["kind"] == "weapon")
                    .Select(r => (At: double.Parse(r["t"], CultureInfo.InvariantCulture), Row: r))
                    .Select(r => (r.At, Who: viewer.NameAt(uint.Parse(r.Row["actor"], NumberStyles.HexNumber), r.At), Drawn: r.Row["id"] == "1", Played: r.Row["detail"] == "animated")).ToList();
                TestContext.Out.WriteLine($"{viewer.Name}: {string.Join(", ", rows.Select(r => $"{r.Who} {Word(r.Drawn)} at {r.At:F2}{(r.Played ? "" : " at once")}"))}");
                if (rows.Any(r => r.Who == viewer.Seat.ToString())) problems.Add($"{viewer.Name}'s own player was sent their own weapon");
                foreach (var who in Peers.Prepend(Host).Select(s => s.Role).Where(r => r != viewer.Seat))
                {
                    if (!last.TryGetValue((viewer.Name, who), out var shown)) problems.Add($"{viewer.Name} never had a copy of {who}");
                    else if (shown != drawnAtTheEnd.Contains(who)) problems.Add($"{viewer.Name}'s copy of {who} ended with its weapon {Word(shown)}");
                    foreach (var r in rows.Where(r => r.Who == who.ToString()))
                    {
                        var live = held.GetValueOrDefault(who, []).Any(h => h.Drawn == r.Drawn && r.At - h.At is >= -0.001 and <= MaxDelay);
                        if (live != r.Played) problems.Add($"{viewer.Name}'s copy of {who} {(r.Played ? "played" : "didn't play")} its weapon being {Word(r.Drawn)} at {r.At:F2}");
                    }
                }
            }
            Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
        }

        private bool Holds(PartyRole who) => held.TryGetValue(who, out var changes) && changes[^1].Drawn;

        private static string Word(bool drawn) => drawn ? "drawn" : "sheathed";
    }
}
