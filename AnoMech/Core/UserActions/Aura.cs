using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// A status that whoever stands in reach of a song or a patch of ground holds: a few seconds at a time,
// renewed every three. It stays on for what is left when they walk out of it or it ends.
internal sealed class Aura
{
    private const float EverySeconds = 3f;

    private float due;

    // The press has just given the first one.
    public void Restart() => due = EverySeconds;

    // The next it is held under gives the first one at once.
    public void End() => due = 0f;

    public void Tick(float deltaSeconds, ushort statusId, float seconds, SimCharacter source, Placement centre, float radius, ushort param = 0)
    {
        if ((due -= deltaSeconds) > 0f) return;
        due += EverySeconds;
        foreach (var member in Within(centre, radius)) Renew(member, statusId, seconds, source, param);
    }

    private static void Renew(SimCharacter member, ushort statusId, float seconds, SimCharacter source, ushort param)
    {
        var status = member.FindStatus(statusId) is { } held ? member.LengthenStatus(held, seconds) : member.AddStatus(statusId, seconds, param);
        status.ShownAsFrom(source);
        if (member is ISimPartyMember seat) HostReport.RoleStatus([seat.Role], statusId, seconds, param);
    }

    public static IEnumerable<SimCharacter> Within(Placement centre, float radius)
        => (Plugin.Game?.World.Party.ActiveMembers() ?? []).Where(member =>
        {
            var dx = member.Position.X - centre.Position.X;
            var dz = member.Position.Z - centre.Position.Z;
            var reach = radius + member.HitboxRadius;
            return dx * dx + dz * dz <= reach * reach;
        });
}
