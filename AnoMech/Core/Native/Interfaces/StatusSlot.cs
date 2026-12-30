namespace AnoMech.Core.Native.Interfaces;

// One StatusManager slot as the server's status-list packet carries it. RemainingTime 0 never
// expires, and a negative one is the whole time of a status that has yet to land, which the client shows
// standing still; StatusId 0 is an empty slot.
public readonly record struct StatusSlot(ushort StatusId, ushort Param, float RemainingTime, uint SourceEntityId)
{
    // SimStatus's, for the other players' sims; no client is told.
    public int? Strength { get; init; }
}
