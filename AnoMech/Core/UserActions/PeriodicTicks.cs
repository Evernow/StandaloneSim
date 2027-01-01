using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// The server's DoT / HoT ticks from the sim's own statuses: one combined ActorControl per target every
// 3 s (0x605 on an enemy, 0x604 on a party member holding a HoT), the sum of every snapshot on it, then
// the target's status list with the HP the sim holds. Retail's phase is the server's per actor; here it
// is fixed when the first one lands. Numbers are flytext only. The client's own module holds them, so
// each client of a multiplayer session (and each test client in one process) keeps its own.
internal sealed class PeriodicTicks : IUserActionHandler
{
    public const float TickSeconds = 3f;

    // What ActionResult took at the application: the per-tick base and the rates and buffs then.
    internal sealed record Snapshot(SimCharacter Target, SimStatus Status, SimCharacter Source, bool Heal, long Base, DamageModel.Stats Stats, int Level,
        float CritRate, float DirectHitRate, double Multiplier);

    private readonly Dictionary<SimStatus, Snapshot> snapshots = [];
    private readonly Dictionary<(SimCharacter Target, bool Heal), float> nextTick = [];
    private float now;
    private static Random rng => PartyHealth.Dice;

    public bool RunsWhenDisabled => true;

    private static PeriodicTicks? Current => Natives.UserActions?.Periodic;

    // A reapplied status is the same SimStatus refreshed: its snapshot is replaced.
    internal static void Add(Snapshot snapshot) => Current?.Hold(snapshot);

    // A regen that starts by itself, on the player's numbers then.
    internal static void Regen(SimPlayer player, SimCharacter holder, SimStatus status, int potency)
    {
        int level = Natives.PlayerActionState.Level;
        var job = (byte)PlayerJob.Current;
        var stats = DamageModel.StatsOf(player, job, level);
        var amount = Plugin.Game?.World.Numbers is { } n ? Healing.Base(n, job, potency) : DamageModel.Base(stats, job, level, potency, DamageModel.Kind.Periodic);
        Add(new Snapshot(holder, status, player, true, amount, stats, level, DamageModel.CritRate(stats, level), 0f, 1.0));
    }

    // The same for a DoT on an enemy.
    internal static void Dot(SimPlayer player, SimCharacter holder, SimStatus status, int potency)
    {
        int level = Natives.PlayerActionState.Level;
        var job = (byte)PlayerJob.Current;
        var stats = DamageModel.StatsOf(player, job, level);
        Add(new Snapshot(holder, status, player, false, DamageModel.Base(stats, job, level, potency, DamageModel.Kind.Periodic), stats, level,
            DamageModel.CritRate(stats, level), DamageModel.DirectHitRate(stats, level), 1.0));
    }

    internal static IReadOnlyCollection<Snapshot> Active => Current?.snapshots.Values ?? (IReadOnlyCollection<Snapshot>)[];

    private void Hold(Snapshot snapshot)
    {
        snapshots[snapshot.Status] = snapshot;
        nextTick.TryAdd((snapshot.Target, snapshot.Heal), now + TickSeconds);
    }

    public void OnScenarioStart()
    {
        snapshots.Clear();
        nextTick.Clear();
        now = 0f;
    }

    public bool StopsWithTime => false;

    public void OnTick(float deltaSeconds)
    {
        now += deltaSeconds;
        foreach (var gone in snapshots.Keys.Where(s => !s.IsActive).ToList()) snapshots.Remove(gone);
        foreach (var key in nextTick.Keys.ToList())
        {
            var held = snapshots.Values.Where(s => s.Target == key.Target && s.Heal == key.Heal && s.Target.IsAlive()).ToList();
            if (held.Count == 0)
            {
                nextTick.Remove(key);
                continue;
            }
            if (now < nextTick[key]) continue;
            nextTick[key] += TickSeconds;
            Send(key.Target, key.Heal, held);
        }
    }

    // A multiplayer peer's own copy of a host actor sends nowhere (PeerProxy); the host ticks what the
    // peer reported, for every client.
    private void Send(SimCharacter target, bool heal, IReadOnlyList<Snapshot> held)
    {
        long sum = 0;
        foreach (var s in held) sum += DamageModel.Tick(s.Base, s.Stats, s.Level, s.CritRate, s.DirectHitRate, s.Multiplier, rng, heal);
        var amount = (uint)Math.Min(sum, uint.MaxValue);
        var source = TickSource(target);
        if (heal) amount = (uint)(amount * (Plugin.Game?.World.Party.Health is null ? 1.0 : Healing.ReceivedBy(target)));
        if (heal) target.ActorControl.HotTick(amount, source);
        else target.ActorControl.DotTick(amount, source);
        if (heal) Plugin.Game?.World.Party.Health?.Heal(target, amount);
        target.ResendStatusList();
    }

    // Retail names the applier of whatever status sits in the target's highest occupied slot, a DoT or
    // not: 99.0% of 80,905 ticks on targets holding several players' DoTs, across 400 replays.
    private static uint TickSource(SimCharacter target)
    {
        var top = target.ActiveStatuses.Where(s => s.Slot >= 0 && !s.Hidden).MaxBy(s => s.Slot);
        var source = top is null ? 0 : (top.ShownSource ?? top.SourceObject).ObjectId;
        return source == 0 ? NoSource : source;
    }

    private const uint NoSource = 0xE0000000;
}
