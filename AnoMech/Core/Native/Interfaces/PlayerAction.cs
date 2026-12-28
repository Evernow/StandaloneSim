using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Interfaces;

// A step of the player's own action: a cast bar starting (CastSeconds long), then resolving or
// interrupted; an instant action only resolves. TargetId is the GameObjectId it was aimed at;
// Location the world-space ground point an area-targeted action was placed on; Gave the statuses the
// ActionEffect lists, by who got them.
public sealed record PlayerAction(PlayerActionStep Step, ActionType ActionType, uint ActionId, ulong TargetId, float CastSeconds = 0f, Vector3? Location = null,
    IReadOnlyList<ActionEffectTarget>? Gave = null);

public enum PlayerActionStep
{
    CastStarted,
    Resolved,
    Interrupted,
}
