using System.Reflection;
using System.Runtime.CompilerServices;
using AnoMech.Core.Native.Implementations;
using AnoMech.Scenarios;
using Dalamud.Plugin.Services;

namespace AnoMech.Tests;

// The zone Dalamud's own client state gives a plugin as the sim loads its zones and goes back.
public class PluginTerritoryTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const uint Inn = 177;

    private static IEnumerable<TestCaseData> Fights()
        => ScenarioCatalog.Create().Scenarios.Select(s => s.Phase.Zone).DistinctBy(z => z.TerritoryId)
            .Select(z => new TestCaseData(z.TerritoryId).SetName($"Plugins are told zone {z.TerritoryId}"));

    [TestCaseSource(nameof(Fights))]
    public void PluginsAreToldTheFightsZoneAndThenTheInnAgain(uint fight)
    {
        var (handed, service) = DalamudClientState();
        var heard = new List<uint>();
        service.TerritoryChanged += heard.Add;

        PluginTerritory.Tell(handed, Inn);
        Assert.That(PluginTerritory.Tell(handed, fight), Is.True);
        Assert.That(handed.TerritoryType, Is.EqualTo(fight));
        Assert.That(PluginTerritory.Tell(handed, Inn), Is.True);
        Assert.That(handed.TerritoryType, Is.EqualTo(Inn));
        Assert.That(heard, Is.EqualTo(new[] { Inn, fight, Inn }));
    }

    // Both without their constructors, which need the game.
    private static (IClientState Handed, IClientState Service) DalamudClientState()
    {
        var dalamud = typeof(IClientState).Assembly;
        var service = (IClientState)RuntimeHelpers.GetUninitializedObject(dalamud.GetType("Dalamud.Game.ClientState.ClientState", throwOnError: true)!);
        service.GetType().GetField("initialized", Any)!.SetValue(service, true);
        var handed = (IClientState)RuntimeHelpers.GetUninitializedObject(dalamud.GetType("Dalamud.Game.ClientState.ClientStatePluginScoped", throwOnError: true)!);
        handed.GetType().GetFields(Any).Single(f => f.FieldType == service.GetType()).SetValue(handed, service);
        return (handed, service);
    }
}
