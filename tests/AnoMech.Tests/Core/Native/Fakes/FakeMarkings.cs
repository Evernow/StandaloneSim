using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's MarkingController: the sign on each character and the waymarks on the ground, as
// its party list and the field show them. A character holds one sign at most, as in game. The
// packets that write it have rows of their own.
internal sealed class FakeMarkings(SimTimeline timeline) : IMarkings
{
    private readonly uint[] signs = new uint[Enum.GetValues<Sign>().Length];
    private readonly Vector3?[] waymarks = new Vector3?[Enum.GetValues<WaymarkSlot>().Length];

    public uint SignTarget(Sign sign) => signs[(int)sign];

    public Vector3? Waymark(WaymarkSlot slot) => waymarks[(int)slot];

    public void SetSign(Sign sign, uint entityId)
    {
        if (entityId is 0xE0000000) entityId = 0;
        if (entityId != 0)
            for (var i = 0; i < signs.Length; i++)
                if (signs[i] == entityId) signs[i] = 0;
        signs[(int)sign] = entityId;
    }

    // The field marker preset packet's: the whole set.
    internal void SetWaymarks(IReadOnlyList<(WaymarkSlot Slot, Vector3 Position)> placed)
    {
        Array.Clear(waymarks);
        foreach (var (slot, position) in placed) waymarks[(int)slot] = position;
    }

    // The client asked the server for a sign its holder has already.
    public Action<Sign>? PlacedAgain { get; set; }

    // The player's own, by "/mk": the client writes it and asks the server, and takes nothing off itself.
    public void PlayerSign(Sign sign, uint entityId)
    {
        var again = entityId != 0 && signs[(int)sign] == entityId;
        SetSign(sign, entityId);
        if (again) PlacedAgain?.Invoke(sign);
    }

    public void PlayerWaymark(WaymarkSlot slot, Vector3? position)
    {
        waymarks[(int)slot] = position;
        timeline.Add("waymark", id: slot.ToString(), name: "Waymark", position: position);
    }
}
