using System;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Map;

// Per-frame arena fence. Walks every active party member each tick (player
// included, since SimParty exposes the player slot through ActiveMembers) and
// kills anyone outside the shape.
//
// One per world: SimWorld.EnforceArenaBoundary replaces any previous boundary.
internal sealed class SimArenaBoundary : ISimObject
{
    private readonly SimParty party;
    private readonly IArenaShape shape;
    private readonly string cause;
    private readonly Func<SimCharacter, bool>? spares;
    private readonly Action<SimCharacter>? fell;
    private bool lowered;

    public bool IsAlive => true;
    public bool IsActive => true;

    internal SimArenaBoundary(SimParty party, IArenaShape shape, string cause, Func<SimCharacter, bool>? spares = null, Action<SimCharacter>? fell = null)
    {
        this.party = party;
        this.shape = shape;
        this.cause = cause;
        this.spares = spares;
        this.fell = fell;
    }

    internal IArenaShape Shape => shape;

    // Kills no one from now on; IsOutside still answers the reset teleport.
    internal void Lower() => lowered = true;

    public void Tick(float deltaSeconds)
    {
        if (lowered) return;
        // Member positions are scenario-local; the shape is centered on local zero.
        foreach (var member in party.ActiveMembers())
        {
            if (!shape.IsOutside(member.Position) || spares?.Invoke(member) == true) continue;
            var wasAlive = member.IsAlive();
            member.Die(SimCharacterDeathExtensions.Environment, cause);
            if (wasAlive && !member.IsAlive()) fell?.Invoke(member);
        }
    }

    public void Despawn() { }
}
