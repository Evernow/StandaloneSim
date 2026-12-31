using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using AnoMech.Windows.ScenarioSettings;

namespace AnoMech.Tests;

// What the menu says about the two phases before anything is started.
public class M12sMenuTests
{
    [TearDown]
    public void TearDown() => SettingsGrid.Strat = null;

    [Test]
    public void EachPhaseIsAScenarioOfItsOwn()
    {
        IScenario[] phases = [new M12sP1LindwurmScenario(), new M12sP2LindwurmIIScenario()];
        Assert.That(ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is M12sZone).Select(s => s.GetType()), Is.EqualTo(phases.Select(p => p.GetType())));
        Assert.That(phases.Select(p => p.DisplayName()), Is.EqualTo(new[] { "P1 Lindwurm", "P2 Lindwurm II" }));
        Assert.That(phases.Select(p => p.StartPoints!.All[0].Label), Is.All.EqualTo("Whole phase"));
        Assert.That(phases.Select(p => p.StartPoints!.All.Count), Is.EqualTo(new[] { 8, 7 }));
        Assert.That(phases[0].StartPoints!.All.Select(s => s.Label).Intersect(phases[1].StartPoints!.All.Skip(1).Select(s => s.Label)), Is.Empty);
    }

    // Lindwurm II is played by more than one guide, and the info icon says which is for what.
    [Test]
    public void TheInfoIconNamesWhatEveryMechanicIsPlayedAsByDefault()
    {
        var scenario = new M12sP2LindwurmIIScenario();
        foreach (var strat in scenario.AiStrats)
        {
            SettingsGrid.Strat = strat;
            var ways = scenario.SettingsSummary.Where(line => line.StartsWith("Replication") || line.StartsWith("Idyllic Dream")).ToList();
            Assert.That(ways, Has.Count.EqualTo(3));
            foreach (var way in ways)
                Assert.That(strat.Note, Does.Contain(way.Split(": ")[1].Replace(" uptime", "").Replace(" (Clone Zone)", "")).And.Contain(way.Split(": ")[0]).And.StartsWith(strat.Name), $"{strat.Group}: {way}");
        }
        Assert.That(new M12sP1LindwurmScenario().AiStrats.Select(s => s.Note), Is.All.Null);
    }
}
