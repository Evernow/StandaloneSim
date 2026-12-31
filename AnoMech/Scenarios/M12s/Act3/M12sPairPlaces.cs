using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

// Two places for two seats. Whoever finds the other one already waiting on theirs takes the one left over. `cameAfter`:
// on the run's clock, for a place beside where the other one stood before.
internal sealed class M12sPairPlaces(SimWorld world)
{
    private const float On = 2.5f, Off = 4f, Waits = 0.4f, Moved = 0.05f;

    private readonly Dictionary<PartyRole, (Vector3 At, float Since)> stands = [];

    public void Tick()
    {
        foreach (var member in world.Party.ActiveMembers())
        {
            if (member is not ISimPartyMember seat) continue;
            var at = member.Position;
            if (!stands.TryGetValue(seat.Role, out var stood) || M12sScript.Apart(stood.At, at) > Moved) stands[seat.Role] = (at, world.Events.Elapsed);
        }
    }

    public bool IsTaken(PartyRole role, PartyRole other, Func<PartyRole, Vector3> place, float within = On, float cameAfter = 0f)
        => world.Party.Get(other) is { } partner && partner.IsAlive()
            && stands.TryGetValue(other, out var stood) && world.Events.Elapsed - stood.Since >= Waits && stood.Since >= cameAfter
            && M12sScript.Apart(stood.At, place(role)) <= within && M12sScript.Apart(stood.At, place(other)) >= Off;
}
