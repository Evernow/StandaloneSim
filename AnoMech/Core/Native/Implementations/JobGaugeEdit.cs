using System;
using System.Runtime.InteropServices;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Implementations;

// A change to the local player's job gauge, delivered as the server's ActorGauge packet. Writes go
// to a copy of JobGaugeManager; disposing sends the packet if the copy differs. One edit at a time.
internal unsafe ref struct JobGaugeEdit
{
    private static readonly JobGaugeManager* Scratch =
        (JobGaugeManager*)NativeMemory.AllocZeroed((nuint)sizeof(JobGaugeManager));
    private static readonly JobGaugeManager* PeekScratch =
        (JobGaugeManager*)NativeMemory.AllocZeroed((nuint)sizeof(JobGaugeManager));
    private static readonly JobGaugeManager* Before =
        (JobGaugeManager*)NativeMemory.AllocZeroed((nuint)sizeof(JobGaugeManager));
    private static bool open;

    // Null when the player has no gauge; still dispose it.
    public JobGaugeManager* Gauge { get; private init; }

    public static JobGaugeEdit Begin()
    {
        if (open) throw new InvalidOperationException("A job gauge edit is already open.");
        if (!Natives.PlayerActionState.HasJobGauge) return default;
        var live = Natives.PlayerActionState.Gauge;
        open = true;
        Fill(Scratch, live);
        Fill(Before, live);
        return new JobGaugeEdit { Gauge = Scratch };
    }

    // The gauge as the client holds it, to read; null when there is none. Valid until the next Peek.
    public static JobGaugeManager* Peek()
    {
        if (!Natives.PlayerActionState.HasJobGauge) return null;
        Fill(PeekScratch, Natives.PlayerActionState.Gauge);
        return PeekScratch;
    }

    // The same, as a copy.
    public static JobGaugeManager Snapshot()
    {
        var gauge = Peek();
        return gauge == null ? default : *gauge;
    }

    public void Dispose()
    {
        if (Gauge == null) return;
        open = false;
        var state = Natives.PlayerActionState;
        if (!state.HasJobGauge || state.Gauge.ClassJobId != Scratch->ClassJobId) return;
        if (Values(Scratch).SequenceEqual(Values(Before))) return;
        state.SendGauge(PacketOf(Scratch));
    }

    // Every byte the packet carries.
    public void Write(ReadOnlySpan<byte> values)
    {
        if (Gauge == null) return;
        values.CopyTo(new Span<byte>((byte*)Gauge + ActorGaugePacket.ManagerValuesOffset, ActorGaugePacket.ValuesLength));
    }

    // Every byte the packet carries to 0.
    public void Clear()
    {
        if (Gauge == null) return;
        new Span<byte>((byte*)Gauge + ActorGaugePacket.ManagerValuesOffset, ActorGaugePacket.ValuesLength).Clear();
    }

    // The gauge as it is now, to Restore later.
    public static ActorGaugePacket? Capture()
        => Natives.PlayerActionState.HasJobGauge ? Natives.PlayerActionState.Gauge : null;

    // Skipped once the player has changed job: the values would decode as another job's gauge.
    public static void Restore(ActorGaugePacket packet)
    {
        var state = Natives.PlayerActionState;
        if (!state.HasJobGauge || state.Gauge.ClassJobId != packet.ClassJobId) return;
        state.SendGauge(packet);
    }

    private static ReadOnlySpan<byte> Values(JobGaugeManager* gauge)
        => new((byte*)gauge + ActorGaugePacket.ManagerValuesOffset, ActorGaugePacket.ValuesLength);

    private static void Fill(JobGaugeManager* target, ActorGaugePacket packet)
    {
        target->ClassJobId = packet.ClassJobId;
        Buffer.MemoryCopy(packet.Values, (byte*)target + ActorGaugePacket.ManagerValuesOffset,
            ActorGaugePacket.ValuesLength, ActorGaugePacket.ValuesLength);
    }

    private static ActorGaugePacket PacketOf(JobGaugeManager* source)
    {
        var packet = new ActorGaugePacket { ClassJobId = source->ClassJobId };
        Buffer.MemoryCopy((byte*)source + ActorGaugePacket.ManagerValuesOffset, packet.Values,
            ActorGaugePacket.ValuesLength, ActorGaugePacket.ValuesLength);
        return packet;
    }
}
