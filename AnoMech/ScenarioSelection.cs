using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech;

// What the main window has set up for the next Start. Strat is null when the selected region has
// no strat to run. PickedWaymark is the player's dropdown pick; Waymark, what the run places, is the
// strat's own preset when it brings one. Spectate only counts where its fight allows it. Start is null
// for the one that's picked.
public sealed record ScenarioSelection(IScenario Scenario, int? Strat, int PickedWaymark, int? Seed, PartyRole? RoleOverride, bool Spectate = false, StartPick? Start = null)
{
    public IScenarioAi? StratAi => Strat is { } index && index >= 0 && index < Scenario.AiStrats.Count ? Scenario.AiStrats[index] : null;

    public int Waymark => WaymarkPresets.For(Scenario.Phase.Zone.WaymarkPresets, StratAi, PickedWaymark);
}
