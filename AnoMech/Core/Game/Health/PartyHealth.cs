using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// Everyone's HP for one run: what hits take, shields hold back and heals give. Runs where the sim does;
// a guest's client is told each member's HP.
public sealed class PartyHealth
{
    private readonly SimWorld world;
    private readonly FightNumbers numbers;
    private readonly Random rng, heals;
    private readonly Dictionary<SimCharacter, Vitals> vitals = [];
    private readonly Dictionary<SimCharacter, uint> maxBefore = [];
    private readonly HashSet<uint> unknown = [];

    private readonly AutoHeals autoHeals;

    private const float TickSeconds = 3f;
    // Of their max, every three seconds, by itself.
    private const float RestoredEachTick = 0.01f;
    private float untilRestored;

    public PartyHealth(SimWorld world, FightNumbers numbers)
    {
        this.world = world;
        this.numbers = numbers;
        rng = new Random(world.Stream("health").Next(int.MaxValue));
        heals = new Random(world.Stream("heals").Next(int.MaxValue));
        untilRestored = rng.NextSingle() * TickSeconds;
        autoHeals = new AutoHeals(world, this, numbers);
        Fill();
    }

    // Whoever is spawned as the run starts is there some frames later.
    private void Fill()
    {
        foreach (var member in world.Party.AllMembers())
        {
            if (vitals.ContainsKey(member) || member is not ISimPartyMember { ClassJob: var job } || member.Proxy is not { Exists: true } chara) continue;
            maxBefore[member] = chara.MaxHealth;
            var its = vitals[member] = new Vitals(numbers.MaxHp.GetValueOrDefault((JobId)job, numbers.MaxHp.Values.Min()));
            chara.SetMaxHealth(its.Max);
            member.Vitals = its;
            member.ResendStatusList();
        }
    }

    internal FightNumbers Numbers => numbers;

    // What heals and crits roll with: the run's own where they count.
    internal static Random Dice => Plugin.Game?.World.Party.Health?.heals ?? Random.Shared;

    public Vitals? Of(SimCharacter member) => vitals.GetValueOrDefault(member);

    // Every hit, once it has taken its HP: who, by what, how much, what was left and what it would have
    // taken past nothing.
    internal event Action<HitTaken>? Taken;
    // As it is decided, what is up counting.
    internal event Action<SimCharacter, uint>? Decided;
    internal event Action<SimCharacter, uint>? Healed;
    // An action's own heal, full or not.
    internal event Action<SimCharacter, uint>? Landed;
    internal sealed record HitTaken(SimCharacter Who, uint ActionId, uint Amount, uint Raw, uint HpBefore, uint ShieldBefore, uint HpAfter);

    // Each action's times so far that aren't one hit on several.
    private readonly Dictionary<uint, (int Times, float At)> times = [];

    private RawHit? Counted(uint actionId)
    {
        if (!numbers.Hits.TryGetValue(actionId, out var row) || row.Grows == 0f) return row;
        var its = times.TryGetValue(actionId, out var was) ? world.Events.Elapsed - was.At < 1f ? was : (was.Times + 1, world.Events.Elapsed) : (0, world.Events.Elapsed);
        times[actionId] = its;
        return row.After(its.Item1);
    }

    // As strong as it was the last time.
    internal RawHit? Last(uint actionId) => numbers.Hits.GetValueOrDefault(actionId)?.After(times.GetValueOrDefault(actionId).Times);

    internal bool Knows(uint actionId) => numbers.Hits.ContainsKey(actionId);

    // What a vulnerability that takes an invulnerability makes of a hit.
    private const uint PastVulnerability = 31;

    // Decided as the hit does: what it will take. Null: this fight has no number for it.
    internal (uint Amount, uint Raw)? Work(SimCharacter target, SimCharacter dealer, uint actionId, DamageType type, int hit, float needs, bool aimedAt = true)
    {
        if (Of(target) is not { } its) return null;
        uint raw;
        var pastDebuffs = false;
        var row = Counted(actionId);
        if (row is not null)
        {
            var full = row.On(target, aimedAt) * (row.Exact ? 1f : numbers.LetIn(target, type));
            raw = (uint)(full * row.Sharers / (row.Sharers > 1 ? Math.Max(1, hit) : 1));
            pastDebuffs = row.PastBossDebuffs;
            if (needs >= 1f && row.VulnBy == 0) raw *= PastVulnerability;
        }
        else if (needs > 0f) raw = 0;
        else
        {
            if (unknown.Add(actionId)) DiagnosticLog.Warn($"[Health] {Natives.Data.ActionName(actionId)} ({actionId}) has no number in this fight.");
            return null;
        }
        Decided?.Invoke(target, actionId);
        if (row is { Exact: true }) return (raw, raw);
        // Without a number for it: what only that much mitigation survives.
        if (row is null && needs is > 0f and < 1f) raw = (uint)(its.Max / (1f - needs));
        var through = Reductions.Through(target.Protections.Select(s => s.StatusId), pastDebuffs ? [] : OnDealer(dealer), type, FightLevel.Now);
        lastThrough[target] = through;
        coming.Add((target, actionId, world.Events.Elapsed));
        return ((uint)(raw * through * Roll()), raw);
    }

    // The real range is 5% either way. Only its top here: what a group lives through on a lucky roll isn't enough.
    private double Roll() => 1.035 + rng.NextDouble() * 0.015;

    // An unseen helper hits for the boss it belongs to.
    private IEnumerable<ushort> OnDealer(SimCharacter dealer)
        => dealer is SimEnemy { SpawnConfig.Visibility: SpawnVisibility.InvisibleHelper }
            ? world.Children.OfType<SimEnemy>().Where(e => e.IsAlive()).SelectMany(e => e.ActiveStatuses).Select(s => s.StatusId)
            : dealer.ActiveStatuses.Select(s => s.StatusId);

    // As it lands. False once they have none left.
    internal bool Take(SimCharacter who, uint amount, uint raw, uint actionId, bool leavesOne = false)
    {
        coming.Remove(coming.FirstOrDefault(c => c.Who == who && c.Action == actionId));
        if (Of(who) is not { } its || !who.IsAlive()) return true;
        var (before, shield) = (its.Hp, its.Shield);
        var row = numbers.Hits.GetValueOrDefault(actionId);
        var broken = its.Take(amount, leavesOne || row is { LeavesOne: true } || world.Events.Elapsed < halvedUntil.GetValueOrDefault(who) || who.Protections.Any(s => Reductions.StopsAtOne(s.StatusId)), pastShields: row is { Exact: true });
        foreach (var status in broken) who.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
        foreach (var status in broken) autoHeals.Broke(who, status);
        if (amount > 0) autoHeals.Hurt(who, its, amount);
        who.HealthChanged();
        Taken?.Invoke(new HitTaken(who, actionId, amount, raw, before, shield, its.Hp));
        DiagnosticLog.Info($"[Health] {(who as ISimPartyMember)?.Role} takes {amount} of {raw} from {Natives.Data.ActionName(actionId)} ({actionId}): {before}+{shield} -> {its.Hp}+{its.Shield}/{its.Max}.");
        return its.Hp > 0;
    }

    // Kept alive where they should have died.
    internal void Spare(SimCharacter who)
    {
        if (Of(who) is not { Hp: 0 } its || !who.IsAlive()) return;
        its.StartAt(1);
        who.HealthChanged();
    }

    internal uint? StillToHeal(SimCharacter who) => autoHeals.StillToHeal(who);
    internal void Cure(SimCharacter who, int potency) => autoHeals.Cure(who, who, potency);

    internal void Land(SimCharacter who, uint amount)
    {
        Heal(who, amount);
        Landed?.Invoke(who, amount);
    }

    internal void Heal(SimCharacter who, uint amount)
    {
        if (Of(who) is not { } its || !who.IsAlive()) return;
        autoHeals.Healed(who, its, amount);
        if (its.Heal(amount) is not (> 0 and var healed)) return;
        who.HealthChanged();
        Healed?.Invoke(who, healed);
    }

    // A hit already on its way took its part before Superbolide took the half.
    private const float OnItsWay = 1.5f;
    private readonly Dictionary<SimCharacter, float> halvedUntil = [];

    internal void LoseHalf(SimCharacter who)
    {
        if (Of(who) is not { } its) return;
        halvedUntil[who] = world.Events.Elapsed + OnItsWay;
        its.StartAt(its.Hp > its.Max / 2 ? its.Hp - its.Max / 2 : 1);
        who.HealthChanged();
    }

    // ── Shields ──────────────────────────────────────────────────────────────

    // What a press put into a shield it gives, known before the status shows up here.
    private readonly Dictionary<(SimCharacter Who, ushort StatusId), uint> given = [];
    private readonly Dictionary<SimStatus, float> seen = [];

    internal void Shield(SimCharacter who, ushort statusId, uint amount) => given[(who, statusId)] = amount;

    private void FindShields(SimCharacter who, Vitals its)
    {
        foreach (var status in who.ActiveStatuses)
        {
            if (seen.TryGetValue(status, out var was) && status.RemainingTime <= was)
            {
                seen[status] = status.RemainingTime;
                continue;
            }
            seen[status] = status.RemainingTime;
            var amount = given.Remove((who, status.StatusId), out var known) ? known : ShieldOf(who, status.StatusId, its);
            if (amount == 0) continue;
            its.Give(status, amount);
            who.HealthChanged();
        }
    }

    private uint ShieldOf(SimCharacter who, ushort statusId, Vitals its)
        => numbers.ShieldOf(0, statusId) is { } share ? (uint)(share.Of((JobId)((who as ISimPartyMember)?.ClassJob ?? 0)) * its.Max)
            : Mitigation.ByStatusId.TryGetValue(statusId, out var m) && m.IsShield
            ? (uint)(m.ShieldHp * its.Max + m.ShieldPotency * numbers.TankHealing / 100f)
            : 0u;

    // ── Every frame ──────────────────────────────────────────────────────────

    private readonly Dictionary<SimCharacter, float> lastThrough = [];
    // Decided, not landed yet. A bleed starts once the hit that brought it has landed.
    private readonly List<(SimCharacter Who, uint Action, float At)> coming = [];
    private readonly Dictionary<SimStatus, (SimCharacter Who, uint Action, float At)> bleedAfter = [];
    private const float LandsWithin = 2f;
    // A bleed keeps what was up when the hit that gave it was decided.
    private readonly Dictionary<SimStatus, float> bleedThrough = [];
    // For one that everyone has from before the start.
    private const float UsuallyThrough = 0.73f;

    // Until HP comes back or drains away again.
    internal float NextTickIn => MathF.Max(0f, untilRestored);

    public void Tick(float seconds)
    {
        Fill();
        foreach (var gone in seen.Keys.Where(s => !s.IsActive).ToList())
        {
            seen.Remove(gone);
            if (bleedThrough.Remove(gone)) bleedAfter.Remove(gone);
        }
        autoHeals.Advance(seconds);
        var restores = (untilRestored -= seconds) <= 0f;
        if (restores) untilRestored += TickSeconds;
        foreach (var (who, its) in vitals)
        {
            if (!who.IsAlive()) continue;
            FindShields(who, its);
            ChangeMax(who, its);
            if (restores && its.Hp < its.Max) Heal(who, (uint)(its.Max * RestoredEachTick));
            autoHeals.Tick(who, its);
            Bleed(who, ticks: restores);
        }
    }

    private readonly HashSet<SimCharacter> penalized = [];

    private void ChangeMax(SimCharacter who, Vitals its)
    {
        var job = (JobId)((ISimPartyMember)who).ClassJob;
        var gain = 1.0;
        foreach (var status in who.ActiveStatuses.Where(s => !s.Hidden)) gain *= 1 + Reductions.MaxHpGain(status.StatusId);
        var max = (uint)(numbers.MaxHp.GetValueOrDefault(job, numbers.MaxHp.Values.Min()) * gain);
        if (max == its.Max) return;
        // What a penalty took doesn't come back with its end.
        its.ChangeMax(max, bringsHp: !penalized.Remove(who));
        if (gain < 1.0) penalized.Add(who);
        who.Proxy?.SetMaxHealth(max);
        who.HealthChanged();
    }

    private void Bleed(SimCharacter who, bool ticks)
    {
        var held = who.ActiveStatuses.Where(s => numbers.Bleeds.ContainsKey(s.StatusId)).ToList();
        foreach (var status in held)
            if (bleedThrough.TryAdd(status, lastThrough.GetValueOrDefault(who, UsuallyThrough)) && coming.LastOrDefault(c => c.Who == who) is { Who: not null } its) bleedAfter[status] = its;
        if (!ticks) return;
        coming.RemoveAll(c => c.At < world.Events.Elapsed - LandsWithin);
        held.RemoveAll(s => bleedAfter.TryGetValue(s, out var its) && coming.Contains(its));
        if (held.Count == 0) return;
        var (raw, amount) = (0u, 0u);
        foreach (var status in held)
        {
            var tick = (uint)(numbers.Tick(who, status.StatusId) * Math.Max(1, status.Stacks));
            raw += tick;
            amount += (uint)(tick * bleedThrough[status] * Roll());
        }
        who.ActorControl.DotTick(amount, held[^1].SourceObject.ObjectId is var source and not 0 ? source : 0xE0000000);
        if (!Take(who, amount, raw, SimCharacterDeathExtensions.Environment, held.All(s => numbers.Bleeds[s.StatusId].LeavesOne)) && !who.DieOfStatus(held[^1].StatusId, NoHpLeft)) Spare(who);
    }

    internal const string NoHpLeft = "no HP left";

    // Everyone gets their own max HP back.
    public void End()
    {
        foreach (var (who, max) in maxBefore)
        {
            who.Vitals = null;
            who.Proxy?.SetMaxHealth(max);
            if (who.IsAlive() && who.Proxy is { Exists: true }) who.FillHealth();
        }
        vitals.Clear();
    }
}
