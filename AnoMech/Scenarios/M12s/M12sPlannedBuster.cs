using System;
using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

// A tankbuster as the tanks' plan has it. Whoever is to be invulnerable for it dies with anything less up.
internal sealed record M12sPlannedBuster(Func<PartyRole, bool> WantsAnInvulnerability, Distribution Otherwise) : Distribution
{
    private static readonly Severity OnlyInvulnerable = Severity.TankBuster.MinMit(1f);

    internal override (Hit? Hit, string? Reason) Assign(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits, int index, SimCharacter target)
        => target is ISimPartyMember { Role: var role } && WantsAnInvulnerability(role) ? (OnlyInvulnerable, "the tank settings have them invulnerable here") : Otherwise.Assign(ctx, hits, index, target);
}
