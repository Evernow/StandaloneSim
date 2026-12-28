using System;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.RotationStarts;

// One number of a job gauge, read from and written to a start's gauge bytes.
internal sealed unsafe class GaugeField(GaugeReader read, GaugeWriter write, int max)
{
    public int Max => max;

    public int Read(byte[] gauge)
    {
        JobGaugeManager manager = default;
        Values(&manager, gauge.Length, out var values);
        gauge.CopyTo(values);
        return read(&manager);
    }

    public void Write(byte[] gauge, int value)
    {
        JobGaugeManager manager = default;
        Values(&manager, gauge.Length, out var values);
        gauge.CopyTo(values);
        write(&manager, Math.Clamp(value, 0, max));
        values.CopyTo(gauge);
    }

    private static void Values(JobGaugeManager* manager, int length, out Span<byte> values)
        => values = new((byte*)manager + ActorGaugePacket.ManagerValuesOffset, length);
}

// Seconds: how long it lasts when given, 0 for one with no timer.
internal readonly record struct ShownStatus(ushort Id, float Seconds, int Stacks = 0);

internal readonly record struct ShownRecast(uint Action, float Seconds, int Charges = 1)
{
    private readonly int slots;

    // The charges it has at the last level. The client's recast always spans those, at any level.
    public int Slots { get => slots == 0 ? Charges : slots; init => slots = value; }

    public float Full => Seconds * Charges;
}

// What a job's rotation is made of, apart from its gauge: what the menu shows and a start may set.
// The first recast is the job's burst, and the first Headline of them tell its starts apart.
internal sealed record JobSheet(JobId Job, string Name)
{
    public required ShownRecast[] Attacks { get; init; }
    public int Headline { get; init; } = 2;
    public ShownRecast[] Others { get; init; } = [];
    public ShownStatus[] Buffs { get; init; } = [];
    public ShownStatus[] OnBoss { get; init; } = [];
    // Of each group a player holds one at most.
    public ushort[][] OneOf { get; init; } = [];
    // The combo steps a next step can follow, each with what follows it.
    public (uint Last, uint[] Next)[] Combos { get; init; } = [];
    public bool UsesMana { get; init; }

    // How long the burst runs once pressed.
    public const float BurstSeconds = 20f;
    // A job without a burst at its level is told by its first cooldown instead.
    private const float ShortestBurst = 60f;

    public string Describe(RotationStart start)
    {
        var burst = Attacks[0];
        var left = start.Recast(burst.Action);
        if (burst.Seconds < ShortestBurst)
        {
            var (name, next) = (Natives.Data.Action(burst.Action)?.Name, left - burst.Seconds * (burst.Charges - 1));
            return next <= 0.5f ? $"{name} ready" : $"{name} in {Clock(next)}";
        }
        if (left <= 0.5f) return "Burst ready";
        var into = burst.Seconds - left % burst.Seconds;
        if (into < BurstSeconds - 1.5f) return $"{into:0} s into burst";
        left -= burst.Seconds * (burst.Charges - 1);
        return left <= 0.5f ? "Burst ready" : $"Burst in {Clock(left)}";
    }

    public static string Clock(float seconds) => seconds < 99.5f ? $"{seconds:0} s" : $"{(int)(seconds + 0.5f) / 60}:{(int)(seconds + 0.5f) % 60:00}";
}
