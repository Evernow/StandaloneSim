using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ass;

// Walks that get all the way to their spot: a guest's ends short of it when their game freezes on the way.
public sealed class LastStep(SimWorld world, Action<PartyRole, Vector3> walk)
{
    private const float CloseEnough = 0.3f;
    private const float Poll = 0.05f;
    // Longer than any walk in the room.
    private const float WatchSeconds = 4f;

    private readonly Dictionary<PartyRole, int> latest = [];

    public void WalkTo(PartyRole role, Vector3 spot)
    {
        var walkNumber = latest[role] = latest.GetValueOrDefault(role) + 1;
        Vector3? before = null;
        walk(role, spot);
        Watch(Poll);

        void Watch(float watched) => world.Events.Add(Poll, () =>
        {
            if (latest[role] != walkNumber || watched > WatchSeconds) return;
            if (world.Party.Get(role) is not { } member || !member.IsAlive() || !world.Party.StratMoves(member)) return;
            var at = world.Party.StratPosition(member);
            if (at == before)
            {
                if (Vector2.Distance(ZelessGeometry.Xz(at), ZelessGeometry.Xz(spot)) <= CloseEnough) return;
                walk(role, spot);
            }
            before = at;
            Watch(watched + Poll);
        });
    }

    // For a move of everyone's that isn't one of these.
    public void Forget()
    {
        foreach (var role in Enum.GetValues<PartyRole>()) latest[role] = latest.GetValueOrDefault(role) + 1;
    }
}
