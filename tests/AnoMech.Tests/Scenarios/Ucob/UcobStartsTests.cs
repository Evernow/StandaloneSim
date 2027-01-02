using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ucob.P2Nael;

namespace AnoMech.Tests;

public class UcobStartsTests
{
    private static (IStartPoints Starts, object Settings) Phase()
    {
        var scenario = new UcobP2NaelScenario();
        return (((IScenario)scenario).StartPoints!, scenario.SettingsOverrides);
    }

    [Test]
    public void AGuestTakesTheHostsStartAndWhatFollows()
    {
        var (host, guest) = (Phase(), Phase());
        host.Starts.Pick = new StartPick(2, AfterStart.KeepGoing);
        Assert.That(ScenarioSettingsSync.Apply(guest.Settings, ScenarioSettingsSync.Serialize(host.Settings)!), Is.True);
        Assert.That(guest.Starts.Pick, Is.EqualTo(host.Starts.Pick));
    }

    [TestCase(-1)]
    [TestCase(99)]
    public void AStartThePhaseDoesNotHaveKeepsTheGuestsOwn(int sent)
    {
        var (starts, settings) = Phase();
        starts.Pick = new StartPick(1, AfterStart.Stop);
        ScenarioSettingsSync.Apply(settings, $$"""{"Practice":{{sent}},"Then":0}""");
        Assert.That(starts.Start.Label, Is.EqualTo("Heavensfall"));
    }
}
