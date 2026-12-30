using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// No client shows a character that isn't there: no NPC in the bare default body a client draws a
// human model as without its looks, no pet whose owner isn't in its party, and no puddle baited on a
// party member anywhere but under them as that client draws them. Every multiplayer fight, played
// twice, with a peer Dark Knight calling Living Shadow early in each run and a Scholar's Eos out.
public class PhantomCharacterTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.OffTank), new(PartyRole.ShieldHealer), new(PartyRole.CasterDps)];
    private const uint LivingShadow = 16472;
    private const float PressAt = 3f;

    // A bait copies its member's position the frame it's cast; a frame of walking either side.
    private const float BaitMatch = 0.25f;
    // A perfect link's copy walks a frame or two behind its player.
    private const float UnderMember = 1.5f;

    private static IEnumerable<TestCaseData> Fights() =>
        from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer)
        select new TestCaseData(scenario.GetType()).SetArgDisplayNames(scenario.FullName());

    [TestCaseSource(nameof(Fights))]
    public void NoClientShowsACharacterThatIsntThere(Type scenarioType)
    {
        var census = new Census();
        var run = MultiplayerRun.Play(scenarioType, 0, 1, Host, Peers, runs: 2, configure: census.Configure, beforeFrame: census.BeforeFrame);
        Assert.That(run.Failure, Is.Null);
        Assert.That(census.Presses, Is.EqualTo(2), "Living Shadow pressed in each run");
        var problems = census.Problems.Concat(Baits(run, census)).ToList();
        Assert.That(problems, Is.Empty, () => string.Join(Environment.NewLine, problems.Take(30)));
    }

    // Each puddle the host cast on a party member's spot, as each client was shown it, against
    // where that client drew the member then.
    private static IEnumerable<string> Baits(MultiplayerRun run, Census census)
    {
        var baits = new List<(uint Action, Vector3 At, double T, PartyRole Seat)>();
        foreach (var (t, action, at) in Casts(run.Host))
        {
            var after = census.HostSeats.FindIndex(s => s.At > t);
            if (after < 0) continue;
            var (_, seats, pets, bosses) = census.HostSeats[after];
            var seat = seats.Where(s => Flat(s.Value, at) <= BaitMatch).OrderBy(s => Flat(s.Value, at)).Select(s => (PartyRole?)s.Key).FirstOrDefault();
            if (seat is { } baited) baits.Add((action, at, t, baited));
            // A boss may walk over a pet and cast where it stands.
            else if (!bosses.Any(b => Flat(b, at) <= BaitMatch) && pets.FirstOrDefault(p => Flat(p.Position, at) <= BaitMatch) is { Name: { } pet })
                yield return $"Host cast {action} at {pet}, a pet, at {t:F2}s";
        }
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            var frames = census.Frames[client.Name];
            var (checkedBaits, worst) = (0, 0f);
            var shown = new HashSet<int>();
            foreach (var (t, action, at) in Casts(client))
            {
                var bait = Enumerable.Range(0, baits.Count).FirstOrDefault(i => !shown.Contains(i) && baits[i].Action == action
                    && Flat(baits[i].At, at) < 0.01f && Math.Abs(baits[i].T - t) < 3, -1);
                if (bait < 0) continue;
                shown.Add(bait);
                var seat = baits[bait].Seat;
                var drawn = seat == client.Seat
                    ? census.OwnPlayer[client.Name].LastOrDefault(p => p.At <= t).Position
                    : MotionCheck.DrawnCopy(client, seat, frames).LastOrDefault(d => d.At <= t).Position;
                var off = Flat(drawn, at);
                (checkedBaits, worst) = (checkedBaits + 1, MathF.Max(worst, off));
                if (off > UnderMember)
                    yield return $"{client.Name}: {action} baited on {seat} at {t:F2}s lands {off:F1} y from where it draws them";
            }
            TestContext.Out.WriteLine($"{client.Name}: {checkedBaits} puddles baited on party members, at most {worst:F2} y from where it drew them");
        }
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));

    // Every cast the client was told of at a point on the ground, in world space.
    private static IEnumerable<(double T, uint Action, Vector3 At)> Casts(TestClient client)
        => client.Fake.Timeline.Rows
            .Where(r => r["kind"] == "cast" && r["x"] is { Length: > 0 } && r["z"] is { Length: > 0 })
            .Select(r => (double.Parse(r["t"], CultureInfo.InvariantCulture), uint.Parse(r["id"], CultureInfo.InvariantCulture),
                new Vector3(float.Parse(r["x"], CultureInfo.InvariantCulture), 0f, float.Parse(r["z"], CultureInfo.InvariantCulture))));

    // What each client showed every frame, and where the host's sim had everyone.
    private sealed class Census
    {
        private TestClient? darkKnight;
        private bool pressed;
        // The host's run clock, which every client's frame follows.
        private float? hostElapsed;
        private readonly HashSet<string> seen = [];

        public int Presses { get; private set; }
        public List<string> Problems { get; } = [];
        public Dictionary<string, List<double>> Frames { get; } = new();
        public Dictionary<string, List<(double At, Vector3 Position)>> OwnPlayer { get; } = new();
        // As each host frame starts: where the last one left everyone, in world space.
        public List<(double At, Dictionary<PartyRole, Vector3> Seats, List<(string Name, Vector3 Position)> Pets, List<Vector3> Bosses)> HostSeats { get; } = [];

        public void Configure(TestClient client)
        {
            if (client.IsHost || darkKnight != null) return;
            darkKnight = client;
            client.Fake.BattleCharas.Player.ClassJob = (byte)JobId.DarkKnight;
        }

        public void BeforeFrame(TestClient client)
        {
            var at = (double)client.Fake.Timeline.Clock();
            Add(Frames, client.Name).Add(at);
            Add(OwnPlayer, client.Name).Add((at, client.Fake.BattleCharas.Player.Position));
            var game = client.Game;
            if (!game.World.Map.IsInInstance) return;
            var fake = client.Fake.BattleCharas;
            foreach (var npc in DefaultBody.Drawn(fake))
                Report($"{client.Name} draws {npc.Name} (ModelChara {npc.ModelCharaId}) in the default body");
            var members = Enum.GetValues<PartyRole>().Select(r => game.World.Party.Get(r)?.EntityId).OfType<uint>().Append(fake.Player.EntityId).ToHashSet();
            foreach (var pet in fake.LiveNpcs.Where(n => n.SubKind == 2 && !members.Contains(n.OwnerId)))
                Report($"{client.Name} shows {pet.Name}, a pet of 0x{pet.OwnerId:X8}, nobody in its party");
            if (client.IsHost) hostElapsed = game.ActiveScenario != null ? game.Events.Elapsed : null;
            if (client.IsHost && game.ActiveScenario != null)
                HostSeats.Add((at,
                    Enum.GetValues<PartyRole>().Where(r => game.World.Party.Get(r) is { } m && m.IsAlive())
                        .ToDictionary(r => r, r => game.World.Coordinates.ToGlobal(game.World.Party.Get(r)!.Position)),
                    fake.LiveNpcs.Where(n => n.SubKind == 2).Select(n => (n.Name, n.Position)).ToList(),
                    game.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true }).Select(e => game.World.Coordinates.ToGlobal(e.Position)).ToList()));
            if (client == darkKnight) PressLivingShadow(client);
        }

        // Once in each run, its boss targeted.
        private void PressLivingShadow(TestClient client)
        {
            if (hostElapsed is not { } elapsed)
            {
                pressed = false;
                return;
            }
            if (pressed || elapsed < PressAt || client.Game.ActiveScenario == null
                || client.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive) is not { } boss) return;
            pressed = true;
            Presses++;
            client.Fake.UserActions.Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, LivingShadow, (ulong)boss.GameObjectId));
        }

        private void Report(string problem)
        {
            if (seen.Add(problem)) Problems.Add(problem);
        }

        private static List<T> Add<T>(Dictionary<string, List<T>> into, string key)
        {
            if (!into.TryGetValue(key, out var list)) into[key] = list = [];
            return list;
        }
    }
}
