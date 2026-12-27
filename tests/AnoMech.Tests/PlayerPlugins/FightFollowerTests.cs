using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.PlayerPlugins;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The player's own plugins are told where in the fight each run is, on every client, and see one
// fight end before the next begins.
public class FightFollowerTests
{
    private sealed class RecordingLink(TestClient client, int refusals) : IFightLink
    {
        public List<(FightMoment Moment, float Elapsed)> Joins { get; } = [];
        public List<(PartyRole Own, int Members)> Seats { get; } = [];
        private int seatAsked;
        public int Asked { get; private set; }
        public int Ended { get; private set; }

        public string Name => "Recording";

        public List<(uint Territory, float At)> Starts { get; } = [];
        public void RunStarted(uint territory) => Starts.Add((territory, client.Game.Events.Elapsed));

        public bool Seat(IReadOnlyDictionary<uint, PartyRole> party)
        {
            if (seatAsked++ % (refusals + 1) < refusals) return false;
            Seats.Add((party[client.Fake.BattleCharas.Player.EntityId], party.Values.Distinct().Count()));
            return true;
        }

        public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome)
        {
            outcome = "";
            if (Asked++ % (refusals + 1) < refusals) return false;
            Joins.Add((moment, elapsed));
            return true;
        }

        public void Shielded(IReadOnlyList<uint> party) { }

        public void RunEnded() => Ended++;
    }

    private sealed class BrokenLink : IFightLink
    {
        public string Name => "Broken";
        public void RunStarted(uint territory) => throw new MissingMemberException("renamed");
        public bool Seat(IReadOnlyDictionary<uint, PartyRole> party) => throw new MissingMemberException("renamed");
        public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome) => throw new MissingMemberException("renamed");
        public void Shielded(IReadOnlyList<uint> party) => throw new MissingMemberException("renamed");
        public void RunEnded() => throw new MissingMemberException("renamed");
    }

    [Test]
    public void EachClientsPluginsJoinEveryRunOnceAndLeaveItWhenItEnds()
    {
        const int Runs = 2;
        var links = new Dictionary<TestClient, RecordingLink>();
        var followers = new Dictionary<TestClient, FightFollower>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.CasterDps)],
            runs: Runs,
            configure: client =>
            {
                var link = links[client] = new RecordingLink(client, refusals: 3);
                followers[client] = new FightFollower(client.Game, () => [new BrokenLink(), link], () => 1363);
            },
            beforeFrame: client =>
            {
                followers[client].Tick(ScenarioRun.FrameSeconds);
                if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed > 4f) client.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);
        var moment = new UmadP3BlackHoleScenario().Moment;
        Assert.Multiple(() =>
        {
            foreach (var (client, link) in links)
            {
                Assert.That(link.Starts, Is.EqualTo(Enumerable.Repeat((1363u, 0f), Runs)), $"{client.Name}: told of each run before anything in it");
                Assert.That(link.Joins.Select(j => j.Moment), Is.EqualTo(Enumerable.Repeat(moment, Runs)), $"{client.Name}: where each run starts");
                Assert.That(link.Joins.Select(j => j.Elapsed), Is.All.InRange(0.5f, 1f), $"{client.Name}: once the run's actors are in");
                Assert.That(link.Seats, Is.EqualTo(Enumerable.Repeat((client.IsHost ? PartyRole.MainTank : PartyRole.CasterDps, 8), Runs)), $"{client.Name}: its own role, and all eight");
                Assert.That(link.Ended, Is.EqualTo(Runs), $"{client.Name}: runs ended");
            }
        });
    }

    // Looks around once a frame, as BossMod does, and by then takes a phase whose boss it hasn't seen for over.
    private sealed class LookingLink(FakeGame fake, Func<Game> game) : IFightLink
    {
        private HashSet<uint> seen = [];

        public string Name => "Looking";
        public float? JoinedAt { get; private set; }
        public IReadOnlyList<uint> Enemies { get; private set; } = [];
        public IReadOnlyList<uint> Unseen { get; private set; } = [];

        public void Look() => seen = fake.BattleCharas.LiveNpcs.Select(npc => npc.EntityId).ToHashSet();
        public void RunStarted(uint territory) { }
        public bool Seat(IReadOnlyDictionary<uint, PartyRole> party) => true;

        public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome)
        {
            var enemies = game().World.Children.OfType<SimEnemy>().ToList();
            (JoinedAt, outcome) = (elapsed, "");
            Enemies = enemies.Select(e => e.BNpcBaseId).ToList();
            Unseen = enemies.Where(e => !seen.Contains(e.EntityId)).Select(e => e.BNpcBaseId).ToList();
            return true;
        }

        public void Shielded(IReadOnlyList<uint> party) { }
        public void RunEnded() { }
    }

    // As Splatoon's script for Crystallize Time: it reads a player's debuffs when a status lands on
    // them, once an hourglass is there, and those come after the debuffs.
    private sealed class DebuffReadingLink(TestClient client) : IFightLink
    {
        public Dictionary<uint, float> Read { get; } = [];

        public string Name => "Debuff reading";
        public void RunStarted(uint territory) { }
        public bool Seat(IReadOnlyDictionary<uint, PartyRole> party) => true;

        public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome)
        {
            outcome = "";
            return true;
        }

        public void Shielded(IReadOnlyList<uint> party)
        {
            var world = client.Game.World;
            if (!world.Children.OfType<SimEnemy>().Any(e => e.BNpcBaseId == FruConstants.BNpcBaseId.SorrowsHourglassP4)) return;
            foreach (var member in Enum.GetValues<PartyRole>().Select(world.Party.Get).OfType<SimCharacter>().Where(m => party.Contains(m.EntityId)))
                if (client.Fake.BattleCharas.Find(member.EntityId)!.Statuses.Keys.Any(s => s.StatusId is FruConstants.StatusId.Wyrmclaw or FruConstants.StatusId.Wyrmfang))
                    Read.TryAdd(member.EntityId, client.Game.Events.Elapsed);
        }

        public void RunEnded() { }
    }

    [Test]
    public void EachClientsScriptsLearnEveryonesDebuffsBeforeTheFirstHourglassGoesOff()
    {
        var links = new Dictionary<TestClient, DebuffReadingLink>();
        var followers = new Dictionary<TestClient, FightFollower>();
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.MainTank)],
            stopAt: 21.5f,
            configure: client =>
            {
                var link = links[client] = new DebuffReadingLink(client);
                followers[client] = new FightFollower(client.Game, () => [link], () => 1238);
            },
            beforeFrame: client => followers[client].Tick(ScenarioRun.FrameSeconds));
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            foreach (var (client, link) in links) Assert.That(link.Read, Has.Count.EqualTo(8), client.Name);
        });
    }

    private const int ArrivalFrames = 10;
    // The first run after the app starts: an enemy's ten frames are most of a second.
    private const float StutteringFrame = 0.086f;

    private static IEnumerable<TestCaseData> Followed()
        => from s in ScenarioCatalog.Create().Scenarios
           where s.Moment is not null
           from frame in new[] { 1 / 60f, StutteringFrame }
           select new TestCaseData(s.GetType(), frame).SetArgDisplayNames(s.FullName(), $"{1 / frame:F0} fps");

    [TestCaseSource(nameof(Followed))]
    public void PluginsJoinARunOnceTheyHaveSeenItsEnemies(Type type, float frame)
    {
        var fake = FakeGame.Install();
        fake.BattleCharas.PacketSpawnFrames = (ArrivalFrames, ArrivalFrames);
        Game? game = null;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        try
        {
            var link = new LookingLink(fake, () => game);
            var follower = new FightFollower(game, () => [link], () => 1238);
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == type);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, 1));
            for (var at = 0f; at < 3f && link.JoinedAt is null; at += frame)
            {
                fake.Frame(frame, delta =>
                {
                    game.Tick(delta);
                    follower.Tick(delta);
                });
                link.Look();
            }
            // Twice over for a fight that sends more in while they wait.
            Assert.That(link.JoinedAt, Is.InRange(0.5f, 0.6f + 2 * (ArrivalFrames + 1) * frame));
            Assert.That(link.Enemies, Is.Not.Empty);
            Assert.That(link.Unseen, Is.Empty, "enemies the plugins hadn't seen yet");
        }
        finally
        {
            game.Dispose();
        }
    }

    [Test]
    public void AGuestsPluginsJoinOnceTheyHaveSeenTheHostsEnemies()
    {
        var links = new Dictionary<TestClient, LookingLink>();
        var followers = new Dictionary<TestClient, FightFollower>();
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.CasterDps)],
            peerLink: TestRelay.Perfect with { Name = "a stuttering guest", PeerFps = 1 / StutteringFrame },
            stopAt: 4f,
            configure: client =>
            {
                client.Fake.BattleCharas.PacketSpawnFrames = (ArrivalFrames, ArrivalFrames);
                var link = links[client] = new LookingLink(client.Fake, () => client.Game);
                followers[client] = new FightFollower(client.Game, () => [link], () => 1238);
            },
            beforeFrame: client =>
            {
                links[client].Look();
                followers[client].Tick(client.IsHost ? 1 / 60f : StutteringFrame);
            });
        Assert.That(run.Failure, Is.Null);
        var (host, guest) = (links.Single(l => l.Key.IsHost).Value, links.Single(l => !l.Key.IsHost).Value);
        Assert.That(guest.JoinedAt, Is.Not.Null);
        Assert.That(guest.Enemies, Is.EquivalentTo(host.Enemies));
        Assert.That(guest.Unseen, Is.Empty, "enemies the guest's plugins hadn't seen yet");
    }

    // Every plugin looks once a frame, so an end and a start inside one frame is no end at all.
    [Test]
    public void ARestartShowsThePlayerOutOfCombatBetweenTheRuns()
    {
        var fake = FakeGame.Install();
        Game? game = null;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s is FruP5PandoraScenario);
            var parameters = new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, 1);
            var ended = 0;
            game.RunEnded += () => ended++;
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            game.StartScenario(parameters);
            Assert.That(Combat(60).TakeLast(50), Is.All.True, "in combat for the run");

            game.StartScenario(parameters);
            var restarted = Combat(60);
            Assert.Multiple(() =>
            {
                Assert.That(ended, Is.EqualTo(1), "the first run ended");
                Assert.That(restarted.TakeWhile(inCombat => !inCombat).Count(), Is.InRange(2, 6), "frames out of combat");
                Assert.That(restarted.SkipWhile(inCombat => !inCombat), Is.All.True, "in combat for the rest");
            });
        }
        finally
        {
            game.Dispose();
        }

        List<bool> Combat(int frames)
        {
            var seen = new List<bool>();
            for (var i = 0; i < frames; i++) fake.Frame(ScenarioRun.FrameSeconds, delta =>
            {
                game.Tick(delta);
                seen.Add(fake.BattleCharas.Player.InCombat);
            });
            return seen;
        }
    }
}
