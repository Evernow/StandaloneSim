using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// A pair of statuses that ties the player to one party member (Dance Partner, Kardion) until another is
// named: neither a death nor a wipe ends it, so a run starts with the one the last run had.
internal sealed class LastingBond(ushort mine, ushort theirs)
{
    public const ushort ClosedPosition = 1823, DancePartner = 1824, Kardia = 2604, Kardion = 2605;

    public static bool Outlives(ushort statusId) => statusId is ClosedPosition or DancePartner or Kardia or Kardion;

    private PartyRole? with;

    public void Name(ulong targetId)
    {
        if (Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId) is ISimPartyMember seat) with = seat.Role;
    }

    public void End() => with = null;

    public void Restore(SimPlayer player)
    {
        if (with is not { } role || Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => m is ISimPartyMember seat && seat.Role == role) is not { } member) return;
        player.AddStatus(mine).ShownAsFrom(player);
        member.AddStatus(theirs).ShownAsFrom(player);
    }
}
