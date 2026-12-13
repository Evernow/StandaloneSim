using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// What a peer's lobby lists of the host's scenario settings: the lines the scenario words itself.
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
