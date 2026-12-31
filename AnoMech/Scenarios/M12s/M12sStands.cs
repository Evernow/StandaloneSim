using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

// Where everyone alive stood at one moment, and where the strat has them: for telling whose mistake it was that somebody
// else died of.
internal sealed class M12sStands
{
    private const float Astray = 3f;

    private readonly Dictionary<PartyRole, (Vector3 At, Vector3 Meant)> seats = [];

    public M12sStands(SimWorld world)
    {
        foreach (var member in world.Party.ActiveMembers())
        {
            if (member is not ISimPartyMember seat) continue;
            var meant = world.Party.StratPosition(member);
            // Two people who have traded places are both where they belong. A bot's place is wherever it is.
            var traded = world.Party.Get(seat.Role.Partner()) is { } partner && partner.IsAlive()
                && M12sScript.Apart(partner.Position, meant) < Astray && M12sScript.Apart(world.Party.StratPosition(partner), meant) > Astray;
            seats[seat.Role] = (member.Position, traded ? member.Position : meant);
        }
    }

    public IReadOnlyCollection<PartyRole> Roles => seats.Keys;
    public Vector3 At(PartyRole role) => seats[role].At;
    public float FromTheirPlace(PartyRole role) => M12sScript.Apart(seats[role].At, seats[role].Meant);
    public bool IsAstray(PartyRole role) => seats.ContainsKey(role) && FromTheirPlace(role) > Astray;

    // Everyone in their place but that one.
    public Func<PartyRole, Vector3> Only(PartyRole? astray) => role => role == astray ? seats[role].At : seats[role].Meant;

    // Right after whoever it hit, with the same hit as the reason.
    public static void Pays(M12sScript script, PartyRole role, EnemyAction action, string why) => script.World.Events.Add(action.Timing.ImpactDelay + 0.01f, () =>
    {
        if (script.World.Party.Get(role) is { } seat && seat.IsAlive()) seat.Die(action.ActionId, why);
    });

    // Whose being astray is enough for it with everyone else in their place.
    public IReadOnlyList<PartyRole> AtFault(Func<PartyRole?, bool> kills) => kills(null) ? [] : [.. seats.Keys.Where(role => IsAstray(role) && kills(role))];
}
