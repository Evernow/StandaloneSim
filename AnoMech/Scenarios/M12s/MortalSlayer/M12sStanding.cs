using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Scenarios.M12s;

// Who has come to a stand where, for two who share out two places: whoever gets there second takes the one left.
internal sealed class M12sStanding(SimWorld world)
{
    private const float Moved = 0.3f, StandsAfter = 0.6f, Near = 2.5f;

    private readonly Dictionary<PartyRole, (Vector3 At, float Since)> stands = [];

    public void Tick()
    {
        foreach (var role in PerRole.All)
        {
            if (world.Party.Get(role) is not { } member) continue;
            if (!stands.TryGetValue(role, out var last) || M12sScript.Apart(last.At, member.Position) > Moved) stands[role] = (member.Position, world.Events.Elapsed);
        }
    }

    // Whether the partner stands on that place already and this one doesn't, or both do and it's high time.
    public bool IsTaken(Vector3 place, PartyRole partner, PartyRole role, bool isLate = false)
        => world.Party.Get(partner).IsAlive() && world.Party.Get(role) is { } member
            && stands.TryGetValue(partner, out var stand) && world.Events.Elapsed - stand.Since >= StandsAfter
            && M12sScript.Apart(stand.At, place) < Near && (isLate || M12sScript.Apart(member.Position, place) >= Near);
}
