using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P1TeleTrouncing;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// What a peer's lobby knows of the host's scenario settings: the lines the scenario words itself, and
// the strat picked, whose own notes the peer's window shows.
public class LobbySummaryTests
{
    private static readonly string[] Worded = ["Practice: from the second set"];

    [Test]
    public void APeerSeesTheScenariosOwnWordsForItsSettings()
    {
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)],
            immortal: true, inputs: [(1, 0, host => host.Multiplayer.PublishScenarioSettings(new WordedScenario(host.Game.ActiveScenario!, Worded)))]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Peers[0].Multiplayer.Session.ScenarioSettings, Is.EqualTo(Worded));
    }

    [Test]
    public void APeerKnowsTheStratTheHostPicksBeforeTheStart()
    {
        const int picked = 3;
        int? known = null;
        IScenario? scenario = null;
        var script = new StayScript(1)
            .AfterStop(1, PartyRole.MeleeDpsA, host => host.Multiplayer.PublishSelectedScenario(host.Game.Catalog.Scenarios.Single(s => s is UmadP3BlackHoleScenario), picked))
            .AfterStop(2, PartyRole.CasterDps, peer => (known, scenario) = (peer.Multiplayer.Session.SelectedAi, peer.Multiplayer.TryResolveScenario()));
        var run = MultiplayerRun.Play(typeof(UmadP1TeleTrouncingScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)],
            runs: 2, between: 3, immortal: true, beforeFrame: script.BeforeFrame);
        Assert.That(run.Failure, Is.Null);
        Assert.That(known, Is.EqualTo(picked));
        Assert.That(scenario, Is.InstanceOf<UmadP3BlackHoleScenario>());
    }

    private sealed class WordedScenario(IScenario scenario, IReadOnlyList<string> summary) : IScenario
    {
        public string Name => scenario.Name;
        public IPhase Phase => scenario.Phase;
        public bool SupportsMultiplayer => true;
        public IReadOnlyList<IScenarioAi> AiStrats => scenario.AiStrats;
        public IReadOnlyList<string> SettingsSummary => summary;
        public void Run(SimWorld world, int? selectedAi) => scenario.Run(world, selectedAi);
    }
}
