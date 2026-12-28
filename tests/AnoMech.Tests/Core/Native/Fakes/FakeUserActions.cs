using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// Off by default, as when the user hasn't enabled the module.
internal sealed class FakeUserActions : IUserActions
{
    public bool Enabled { get; set; }
    public event Action<PlayerAction>? Acted;

    // The player's client playing a step of their own action.
    public void Act(PlayerAction action) => Acted?.Invoke(action);
    public void Enable() => Enabled = true;
    public void Disable() => Enabled = false;
    public void OnScenarioEnd() { }
    public void OnSessionStart() { }
    public void OnScenarioStart(RotationStart? rotation = null) => Starts.Add(rotation);
    public void OnSessionEnd() { }

    // Where each run so far put the player; null for a fresh pull.
    public List<RotationStart?> Starts { get; } = [];

    public void Tick(float deltaSeconds) { }
    public void OnPartyHit(SimCharacter member) => PartyHit?.Invoke(member);

    // What the player's client is told of the enemies' hits.
    public event Action<SimCharacter>? PartyHit;
    public bool OutsideSim { get; set; }

    public void Dispose() { }
}
