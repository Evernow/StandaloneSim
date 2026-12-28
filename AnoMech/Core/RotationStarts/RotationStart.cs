using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations.Pointers;

namespace AnoMech.Core.RotationStarts;

public readonly record struct HeldStatus(ushort Id, float Seconds, int Stacks = 0);

// Where a job's rotation stands as a run starts: what the player holds, what they left on the boss and
// what still recasts. Gauge is the server's ActorGauge values. A status of 0 seconds has no timer.
public sealed class RotationStart
{
    public byte[] Gauge { get; init; } = new byte[ActorGaugePacket.ValuesLength];
    public List<HeldStatus> Own { get; init; } = [];
    public List<HeldStatus> OnBoss { get; init; } = [];
    // When the party uses each of its raid buffs, in seconds from the start: before 0, it already has.
    public Dictionary<uint, float> PartyTimes { get; init; } = [];
    // Seconds until every charge is back.
    public Dictionary<uint, float> Recasts { get; init; } = [];
    public uint Combo { get; set; }
    public float ComboSeconds { get; set; }
    public int Mp { get; set; } = 10000;

    public RotationStart Copy() => new()
    {
        Gauge = [.. Gauge], Own = [.. Own], OnBoss = [.. OnBoss], PartyTimes = new(PartyTimes), Recasts = new(Recasts),
        Combo = Combo, ComboSeconds = ComboSeconds, Mp = Mp,
    };

    public float Recast(uint action) => Recasts.GetValueOrDefault(action);

    public static HeldStatus? Find(List<HeldStatus> statuses, ushort id)
        => statuses.Where(s => s.Id == id).Select(s => (HeldStatus?)s).FirstOrDefault();

    public static void Set(List<HeldStatus> statuses, HeldStatus status)
    {
        var at = statuses.FindIndex(s => s.Id == status.Id);
        if (at >= 0) statuses[at] = status;
        else statuses.Add(status);
    }
}

// One of a job's usual starts at a mechanic, and the part of real players near it.
public sealed record CommonStart(float Share, RotationStart Start);

// What a run does with rotations. A null Start is a fresh pull; null PartyTimes, bots that use no raid buffs.
public sealed record RunRotation(RotationStart? Start, IReadOnlyDictionary<uint, float>? PartyTimes);
