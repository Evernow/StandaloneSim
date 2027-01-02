using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

// A scenario AI ("strat") — one selectable party-movement choreography. A scenario
// can expose several; the user picks one in the main window before Start.
//
// The non-generic view carries only what the UI needs (the display Name) so strats
// of different scenarios can be listed uniformly. The generic subtype carries the
// actual entry point: state arrives via Run (not the constructor), so a strat is a
// strategy constructed once and fed the per-run state at start. Anything a strat keeps
// between Ticks must be reset by Run, or it leaks into the next attempt.
public interface IScenarioAi
{
    string Name { get; }

    // Optional region/group this strat belongs to. Used by the main-window strat
    // picker to bucket strats under region buttons; must match one of the scenario's
    // IScenario.StratGroups. Null = ungrouped (scenario shows no region row).
    string? Group => null;

    // Optional: why to pick this strat over its region's others, shown on an info icon beside the
    // strat picker. Null = no icon.
    string? Note => null;

    // Optional name of the zone waymark preset this strat's party lays down (one of the zone's
    // WaymarkPresets). A run of the strat places it in place of the player's own pick. Null = the
    // player's pick.
    string? Waymarks => null;

    // The seats in the order this strat's party names them MT OT H1 H2 M1 M2 R1 R2, where that
    // isn't the zone's order. Letters only: who sits where and what they roll stay the zone's.
    IReadOnlyList<PartyRole>? SeatOrder => null;

    // A strat for a three-healer party names the DPS seat its third healer takes; the seat's
    // stand-in is an Astrologian and its label H3. Null for the standard party.
    PartyRole? ThirdHealerSeat => null;
}

public interface IScenarioAi<TState> : IScenarioAi
{
    void Run(TState state, SimWorld world);
    // For a strat that reacts to the run rather than following the timeline; the scenario's own
    // Tick calls it.
    void Tick(TState state, SimWorld world, float delta) { }
}
