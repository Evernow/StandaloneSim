using System;

namespace AnoMech.Core.Native.Interfaces;

// The player's own presses resolved client-side (Core/UserActions), as far as a run drives it.
public interface IUserActions : IDisposable
{
    bool Enabled { get; }
    void Enable();
    void Disable();

    // A true zone entry: snapshots the real job gauge for OnSessionEnd to restore.
    void OnSessionStart();
    void OnScenarioStart();
    void OnSessionEnd();

    void Tick(float deltaSeconds);

    // With no server at all, as in offline mode's inn, the module also answers outside the sim.
    bool OutsideSim { get; set; }

    // Each step the server would show the rest of the party, whether the module is on or not:
    // the player's own client has already played it for them.
    event Action<PlayerAction>? Acted;
}
