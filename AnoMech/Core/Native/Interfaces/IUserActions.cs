using System;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Native.Interfaces;

// The player's own presses resolved client-side (Core/UserActions), as far as a run drives it.
public interface IUserActions : IDisposable
{
    bool Enabled { get; }
    void Enable();
    void Disable();

    // A true zone entry: snapshots the real job gauge for OnSessionEnd to restore.
    void OnSessionStart();
    void OnScenarioStart(RotationStart? rotation = null);
    void OnSessionEnd();
    void OnScenarioEnd();

    void Tick(float deltaSeconds);

    // An enemy's damage landed on a party member, as this client is shown it.
    void OnPartyHit(SimCharacter member);

    // With no server at all, as in offline mode's inn, the module also answers outside the sim.
    bool OutsideSim { get; set; }

    // Each step the server would show the rest of the party, whether the module is on or not:
    // the player's own client has already played it for them.
    event Action<PlayerAction>? Acted;

    // This client's damage and healing over time.
    internal PeriodicTicks? Periodic => null;
}
