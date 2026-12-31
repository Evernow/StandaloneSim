using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// An attack the client hasn't loaded ahead loads only as it's used, so it can show late the first time. Which ones it loads is up to the
// list the server names, so a fight has to name the one its own attacks are in, before the first of them, on every client.
public class AttacksLoadedAheadTests
{
    private const int Seeds = 2;
    // Enough of a run to tell its list by.
    private const float MostPlayed = 45f;

    private static IEnumerable<IScenario> Fights => ScenarioCatalog.Create().Scenarios.Where(s => s.AiStrats.Count > 0);

    private static IEnumerable<TestCaseData> Named(string name) => Fights.Select(s => new TestCaseData(s.GetType()).SetName($"{name}({s.FullName()})"));

    private static IEnumerable<TestCaseData> OnAFirstPull() => Named(nameof(OnAFirstPullTheyAre));
    private static IEnumerable<TestCaseData> Later() => Named(nameof(AfterARestartAnotherFightAndTheInnTheyAre));
    private static IEnumerable<TestCaseData> Guests() => Named(nameof(OnTheHostsAndTheGuestsClientsTheyAre));

    [TestCaseSource(nameof(OnAFirstPull))]
    public void OnAFirstPullTheyAre(Type scenario)
    {
        var used = new AttacksUsed();
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions { WriteArtifactsOnFailure = false, Configure = _ => used.Watch((FakeBattleCharas)Natives.BattleCharas) });
            Assert.That(run.Failure, Is.Null, $"seed {seed}");
        }
        Assert.That(used.BetterList(), Is.Null);
    }

    [TestCaseSource(nameof(Later))]
    public void AfterARestartAnotherFightAndTheInnTheyAre(Type scenario)
    {
        var another = ArenaLeavings.SameFight(scenario).FirstOrDefault(s => s != scenario);
        using var stay = new SoloStay(scenario);
        AttacksUsed Played(Type which)
        {
            var used = new AttacksUsed();
            var stop = used.Watch(stay.Fake.BattleCharas);
            stay.Start(which, 1);
            stay.PlayTo(MostPlayed);
            stop();
            return used;
        }
        Played(scenario);
        var restarted = Played(scenario).BetterList();
        string? switched = null, otherOne = null;
        if (another is not null)
        {
            otherOne = Played(another).BetterList();
            switched = Played(scenario).BetterList();
        }
        stay.Leave();
        var back = Played(scenario).BetterList();
        Assert.Multiple(() =>
        {
            Assert.That(restarted, Is.Null, "after a restart");
            Assert.That(otherOne, Is.Null, $"in {another?.Name} after it");
            Assert.That(switched, Is.Null, $"after {another?.Name}");
            Assert.That(back, Is.Null, "back from the inn");
        });
    }

    // The guest comes in after the host has already played, so it has the zone to load and the list to be told of itself.
    [TestCaseSource(nameof(Guests))]
    public void OnTheHostsAndTheGuestsClientsTheyAre(Type scenario)
    {
        var used = new Dictionary<string, AttacksUsed>();
        var run = MultiplayerRun.Play(scenario, 0, 1, new(PartyRole.MainTank), [new(PartyRole.RegenHealer)], immortal: true, before: [(scenario, 5f)], lastJoinsAfter: 1, stopAt: MostPlayed,
            configure: client => (used[client.Name] = new AttacksUsed()).Watch(client.Fake.BattleCharas));
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(used, Has.Count.EqualTo(2));
            foreach (var (client, its) in used) Assert.That(its.BetterList(), Is.Null, client);
        });
    }

    // The attacks used on one client, and whether it had each loaded by then.
    private sealed class AttacksUsed
    {
        private readonly Dictionary<uint, bool> ready = [];
        private string loaded = "";

        public Action Watch(FakeBattleCharas actors)
        {
            void Used(uint who, uint attack)
            {
                if (who >> 28 == 1 || ready.ContainsKey(attack)) return;
                ready[attack] = actors.AttackLists.Holds(attack);
                loaded = actors.AttackLists.Loaded;
            }
            void Cast(uint who, ActorCastData cast) => Used(who, cast.ActionId);
            void Landed(uint who, ActionEffectData effect) => Used(who, effect.ActionId);
            actors.CastSent += Cast;
            actors.EffectSent += Landed;
            return () => { actors.CastSent -= Cast; actors.EffectSent -= Landed; };
        }

        // A list of the game's that holds more of them than the client had ready.
        public string? BetterList()
        {
            Assert.That(ready, Is.Not.Empty, "the enemies attacked");
            var had = ready.Count(a => a.Value);
            var (row, held) = FakeAttackLists.All.Select(l => (l.Key, Held: ready.Keys.Where(l.Value.Contains).ToList())).MaxBy(l => l.Held.Count);
            TestContext.Out.WriteLine($"{had} of {ready.Count} loaded ahead, by {loaded}; list {row} holds {held.Count}");
            return held.Count <= had ? null
                : $"list {row} holds {held.Count} of its {ready.Count} attacks, the client had {had} ready from {loaded}: without {string.Join(", ", held.Where(a => !ready[a]).Select(a => $"{Natives.Data.ActionName(a)} ({a})"))}";
        }
    }
}
