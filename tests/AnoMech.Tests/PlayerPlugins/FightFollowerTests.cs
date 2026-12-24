using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.PlayerPlugins;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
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

        public void RunEnded() => Ended++;
    }

    private sealed class BrokenLink : IFightLink
    {
        public string Name => "Broken";
        public void RunStarted(uint territory) => throw new MissingMemberException("renamed");
        public bool Seat(IReadOnlyDictionary<uint, PartyRole> party) => throw new MissingMemberException("renamed");
        public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome) => throw new MissingMemberException("renamed");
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
            var scenario = game.Catalog.Scenarios.Single(s => s is FruP5FulgentBladeScenario);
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
