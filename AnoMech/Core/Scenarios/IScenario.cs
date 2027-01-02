using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Core.Scenarios;

// The mechanic timeline for one encounter fragment. Shared identity lives on the owning
// IZone (via Phase.Zone) and IPhase; a scenario declares only what is its own.
public interface IScenario : IWorldEventListener
{
    string Name { get; }

    // Its phase — usually `=> TopZone.P5`.
    IPhase Phase { get; }

    // Every hit its whole run deals, for the bots to be ready for. Null: they go by what is being cast.
    IReadOnlyList<KnownHit>? KnownHits => null;

    // The same for a region that has them at other times, whether it is being played or not.
    IReadOnlyList<KnownHit>? KnownHitsIn(MitRegion region) => KnownHits;

    // This run's own of the hits on a tank that come at another time, or on the other tank, in other runs.
    IReadOnlyList<TankHit> RolledTankHits => [];

    // That hit can't be on them: others have its marks by now, or it never goes to somebody in their place.
    bool Spared(uint actionId, float at, PartyRole seat) => false;

    // Seconds until acting is punished for a moment, 0 while it is: the bots' buttons keep out of it.
    float QuietIn => float.MaxValue;

    bool SupportsSolo => false;

    // Core replication works for any scenario; this also needs the debug-bot AI replay plumbing
    // (IMultiplayerReplayable).
    bool SupportsMultiplayer => false;

    // Selectable strats. Run's selectedAi indexes this (null = solo); region buttons derive
    // from each strat's IScenarioAi.Group.
    IReadOnlyList<IScenarioAi> AiStrats { get; }

    // How far into the phase's track the real fight is when this scenario starts; negative: the track
    // starts that long into the run. Real tracks start 1.5 s after the server's change of track (director
    // update 80000001), or at once if nothing had been sounding by then (3.5 s after a null track).
    float BgmSecondsAtStart => 0f;

    // Where in the real fight a run starts, for the player's own plugins. Null: they are left to
    // take the run for a fresh pull.
    FightMoment? Moment => null;

    // Where the picked start finds the arena other than its phase does: slot -> resting state.
    IReadOnlyDictionary<byte, ushort>? ArenaAtStart => null;

    // Null: it always plays from its beginning to its end.
    IStartPoints? StartPoints => null;

    // False for a scenario that casts from its own ScenarioHelperPools, which leaves the client's
    // actor slots to those.
    bool UsesZoneHelperPool => true;

    // The player's limit break is refused while somebody else's is being cast, as the real game does.
    // Bots' always are.
    bool OneLimitBreakAtATime => false;

    void Run(SimWorld world, int? selectedAi);
    void Tick(float delta, float elapsed) { }

    // The fight-wide rolls only: one setting the whole sim shares.
    void DrawSettings() { }

    // Declared rolls and the pins their settings panel edits; null on a scenario that still rolls
    // in its own State (see IScenario<TDefinition>).
    IReadOnlyList<Roll>? Rolls => null;
    RollPins? Pins => null;

    // Whether the run comes to it, for one that can start later or stop sooner.
    bool ShowsRoll(Roll roll) => true;
    // The part of the fight it belongs to, for a scenario that plays several: the settings group them by it.
    string? PartOf(Roll roll) => null;

    // Mechanic roles a single player carries -- a Limit Cut number, an Accretion, a tether. Not
    // part of DrawSettings: these are per seat, and mixing them into the fight-wide panel is
    // what made them hard to read. Drawn in their own dialog instead.
    bool HasPerPlayerSettings => false;
    void DrawPerPlayerSettings() { }

    // Stays editable while a multiplayer fight is running, unlike DrawSettings (e.g. a bot
    // tank's mitigation plan).
    void DrawMultiplayerSettings() { }

    // The overrides object DrawSettings edits, for the lobby's read-only summary
    // (ScenarioSettingsSummary); null when there is nothing to configure.
    object? SettingsOverrides => null;

    // The lobby's read-only lines for those overrides. A scenario whose settings read badly as
    // property names and values words its own.
    IReadOnlyList<string> SettingsSummary => ScenarioSettingsSummary.Describe(SettingsOverrides);

    // Per-player settings the fight can't produce together (see SettingsConflicts). A start is
    // refused while this is non-empty, rather than running something the host didn't ask for.
    IReadOnlyList<string> SettingsConflicts => [];

    // The replay window's analysis of the run that just played, by its own rolls and strat; null while
    // this mechanic has none, and for a run without a strat.
    MechanicReview? Review(Pull pull) => null;

    // Deterministic instance-progress replay (native DirectorUpdate/AddEffect calls) with no
    // host-only dependency, so ScenarioSession.Start schedules it for a peer too.
    void RunInstanceEvents(SimWorld world) { }
}

// A scenario whose randomness is declared in TDefinition: Core keeps its pins and draws its rolls
// before Run.
public interface IScenario<TDefinition> : IScenario where TDefinition : RollsDefinition<TDefinition>
{
    void Run(SimWorld world, Rolls<TDefinition> rolls, int? selectedAi);

    void IScenario.Run(SimWorld world, int? selectedAi)
        => Run(world, RollsDefinition<TDefinition>.Draw(world.Rng, ScenarioPins.Of(this), world.Party.PlayerRole, Phase.Zone.SeatOrder), selectedAi);

    IReadOnlyList<Roll>? IScenario.Rolls => RollsDefinition<TDefinition>.All;
    RollPins? IScenario.Pins => ScenarioPins.Of(this);
}

public static class ScenarioExtensions
{
    // Menu label, e.g. "P5 Delta".
    public static string DisplayName(this IScenario scenario)
    {
        var phase = scenario.Phase;
        return string.IsNullOrEmpty(phase.Name) ? scenario.Name : $"{phase.Name} {scenario.Name}";
    }

    public static string FullName(this IScenario scenario)
        => $"{scenario.Phase.Zone.Name} — {scenario.DisplayName()}";
}
