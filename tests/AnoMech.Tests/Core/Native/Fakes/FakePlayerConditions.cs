using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

internal sealed class FakePlayerConditions(SimTimeline timeline) : IPlayerConditions
{
    public bool StatusAffliction { get; private set; }
    public bool ControlAffliction { get; private set; }
    public bool WalkAffliction { get; private set; }
    public bool MovementAffliction { get; private set; }
    public void EndClientLoad() { }

    public void SetAfflictions(bool status, bool control, bool walk, bool movement)
    {
        if (status != StatusAffliction || control != ControlAffliction || walk != WalkAffliction || movement != MovementAffliction)
            timeline.Add("afflictions", detail: $"status={(status ? 1 : 0)} control={(control ? 1 : 0)} walk={(walk ? 1 : 0)}{(movement ? " movement=1" : "")}");
        Natives.PlayerInput.MovementHeld = MovementAffliction = movement;
        StatusAffliction = status;
        ControlAffliction = control;
        WalkAffliction = walk;
    }
}
