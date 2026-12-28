using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Plays the server's side of the party list's enmity bars: everyone's share on the enemy this client's player has
// targeted, for one that shows who has it. Each client works it out from whom its own copy of the enemy targets.
public sealed class PartyEnmity
{
    private const float SendInterval = 0.25f;

    // The sim has no enmity table. A real FRU P5: whoever has her 100, the other tank mostly 86-96, the rest 5-11.
    private const byte HasIt = 100;
    private static readonly Dictionary<PartyRole, byte> Behind = new()
    {
        [PartyRole.MainTank] = 90, [PartyRole.OffTank] = 90,
        [PartyRole.MeleeDpsA] = 10, [PartyRole.MeleeDpsB] = 9, [PartyRole.PhysRangedDps] = 8, [PartyRole.CasterDps] = 7,
        [PartyRole.RegenHealer] = 6, [PartyRole.ShieldHealer] = 5,
    };

    public static byte Share(bool hasIt, PartyRole role) => hasIt ? HasIt : Behind[role];

    private (uint Enemy, uint Holder) sent;
    private float untilNextSend;

    public void Tick(IEnumerable<SimEnemy> enemies, SimParty party, float deltaSeconds)
    {
        untilNextSend -= deltaSeconds;
        var on = Natives.HaterList.PartyHateOn;
        if (on == 0 || enemies.FirstOrDefault(e => e is { IsActive: true, ShowsWhoHasIt: true } && e.EntityId == on)?.ShownTarget is not { } holder)
        {
            Clear();
            return;
        }
        if (sent == (on, holder.EntityId) && untilNextSend > 0f) return;
        (sent, untilNextSend) = ((on, holder.EntityId), SendInterval);
        Natives.HaterList.ReceiveParty(party.AllMembers()
            .Select(m => new PartyHate(m.EntityId, m.IsAlive() && m is ISimPartyMember seat ? Share(m == holder, seat.Role) : (byte)0))
            .OrderByDescending(h => h.Enmity).ToList());
    }

    // The client only empties the bars for a new target id, and the next enemy can have this one's.
    public void Clear()
    {
        if (sent != default) Natives.HaterList.ReceiveParty([]);
        sent = default;
        untilNextSend = 0f;
    }
}
