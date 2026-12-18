using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.UserActions;

// What one action of a player, a bot or a pet did to whom, as retail's ActionEffect lists it and its
// EffectResults confirm it. One per use:
//
//   using var result = ActionResult.Begin(source, actionId, targetId);   // before the effects apply
//   ...apply the action's effects (status gains made meanwhile are collected)...
//   var targets = result.Build(animationTarget, comboMarker);             // the ActionEffect's lists
//   var sequence = <send the ActionEffect with targets>;
//   result.Confirm(sequence, direct);                                    // the EffectResults, scheduled
//
// Per hit target, in retail's order: Damage (crit / direct hit, the positional or combo bonus %), Heal,
// 0x0E status gains, then on the first list the caster's own gains as 0x0F and its MP gain, the combo
// marker last. Area actions list every enemy hit with the tooltip's falloff. The numbers come from
// DamageModel; the EffectResults carry the HP the sim already holds, so no estimate ever moves an
// enemy's scripted HP or a party member's. A pet has no stats: its numbers are its owner's (the owner's
// job, stats and buffs), and the main target it was sent at is always hit.
public sealed class ActionResult : IDisposable
{
    private static ActionResult? collecting;
    private static readonly Random rng = new();
    private static bool targetCapLogged;

    // The use being resolved now: SimCharacter.AddStatus lists its gains here instead of announcing them.
    internal static ActionResult? Collecting => collecting;

    private readonly ActionResult? outer;
    // Whose job, stats and buffs the numbers come from: the source, or a pet's owner.
    private readonly SimCharacter numbersFrom;
    private readonly double potencyScale;
    private readonly byte classJob;
    private readonly int level;
    private readonly PotencyRow? row;
    private readonly bool auto;
    private readonly HashSet<ushort> held;
    private readonly bool combo;
    private readonly HashSet<string> labels = [];
    private readonly List<(SimCharacter Who, SimStatus Status)> gains = [];
    private uint mpGain;
    private readonly List<Confirmation> confirmations = [];
    private bool selfOnly;

    public SimCharacter Source { get; }
    public uint ActionId { get; }
    public ulong TargetId { get; }

    private sealed record Confirmation(SimCharacter Who, byte Index);

    private ActionResult(SimCharacter source, uint actionId, ulong targetId, SimCharacter? owner, double potencyScale)
    {
        outer = collecting;
        Source = source;
        ActionId = actionId;
        TargetId = targetId;
        numbersFrom = owner ?? source;
        this.potencyScale = potencyScale;
        classJob = numbersFrom is SimPlayer ? Natives.PlayerActionState.ClassJob
            : (numbersFrom as ISimPartyMember)?.ClassJob ?? numbersFrom.Proxy?.ClassJob ?? 0;
        level = Natives.PlayerActionState.Level is var l and > 0 ? l : LevelEffect.BotLevel;
        auto = AutoAttackHandler.IsAutoAttack(actionId);
        row = auto ? null : Potencies.For(classJob, actionId, level);
        // Retail copies the owner's buffs onto its pet.
        held = numbersFrom.ActiveStatuses.Select(s => s.StatusId).ToHashSet();
        combo = source is SimPlayer && PlayerCombo.IsActiveContinuation(actionId);
        if (source is SimPlayer)
            foreach (var variant in row?.Variants ?? [])
                if (variant.Statuses is null && Potencies.LabelConditions.TryGetValue(variant.Label, out var holds) && holds())
                    labels.Add(variant.Label);
    }

    // Opens the use: what the source holds now (statuses, combo, gauge) decides its potency, before
    // the effects spend it. owner: a pet's. potencyScale: what the tooltip's damage potency is
    // multiplied by (a robot's battery).
    public static ActionResult Begin(SimCharacter source, uint actionId, ulong targetId, SimCharacter? owner = null, double potencyScale = 1.0)
    {
        var result = new ActionResult(source, actionId, targetId, owner, potencyScale);
        collecting = result;
        return result;
    }

    // A gain no list carried (no ActionEffect went out, or past its eighth entry) keeps its own flytext.
    public void Dispose()
    {
        if (collecting == this) collecting = outer;
        foreach (var (who, status) in gains)
            if (!listedGains.Contains(status)) who.AnnounceGain(status);
        gains.Clear();
    }

    private readonly HashSet<SimStatus> listedGains = [];

    // Until Build: a gain after it can't be listed any more, so it is announced as before.
    internal bool IsCollecting => !built;
    private bool built;

    internal void NoteStatusGain(SimCharacter who, SimStatus status)
    {
        if (status.Slot >= 0) gains.Add((who, status));
    }

    internal void NoteMpGain(SimCharacter who, int amount)
    {
        if (!built && ReferenceEquals(who, Source) && amount > 0) mpGain += (uint)amount;
    }

    // The ActionEffect's target lists. Empty when the action does nothing the sim models: the caller
    // then lands it on animationTarget alone, as before.
    public IReadOnlyList<ActionEffectTarget> Build(GameObjectId animationTarget, bool comboMarker)
    {
        confirmations.Clear();
        built = true;
        var granted = gains.Select(g => g.Status.StatusId).Distinct().ToList();
        if (row is not null) Potencies.LearnBuffs(row, granted);

        var listed = Listed(out var hostileCount);
        if (listed.Count == 0) return [];
        if (listed.Count > MaxTargets)
        {
            if (!targetCapLogged) DiagnosticLog.Warn($"[ActionResult] {Natives.Data.ActionName(ActionId)} hit {listed.Count} targets; the ActionEffect lists {MaxTargets}.");
            targetCapLogged = true;
            listed = listed.Take(MaxTargets).ToList();
        }
        var sourceListed = listed.Contains(Source);
        selfOnly = listed.Count == 1 && sourceListed && row is not { Cure: > 0 };
        var main = listed[0];
        var potency = DamagePotency(main as SimEnemy, out var basePotency);
        var stats = DamageModel.StatsOf(numbersFrom, classJob, level);
        var (critRate, dhRate, multiplier, forceCrit, forceDh) = Buffs(stats);

        var targets = new List<ActionEffectTarget>();
        for (var k = 0; k < listed.Count; k++)
        {
            var who = listed[k];
            var entries = new List<ActionEffectEntry>();
            var damaged = false;
            var healed = false;
            if (k < hostileCount && potency > 0)
            {
                var hitPotency = k == 0 || row is null ? potency : potency * (100 - row.Falloff) / 100;
                var kind = auto ? DamageModel.Kind.Auto : DamageModel.Kind.Direct;
                var hit = DamageModel.Roll(DamageModel.Base(stats, classJob, level, hitPotency, kind), stats, level, critRate, dhRate, forceCrit, forceDh,
                    multiplier * TakenMultiplier(who), rng);
                var type = AttackType();
                var bonus = k == 0 && potency > basePotency ? (sbyte)((potency - basePotency) * 100 / potency) : (sbyte)0;
                entries.Add(ActionEffectEntry.Damage(hit.Amount, type.AttackType, type.Aspect, hit.Crit, hit.DirectHit, bonus));
                damaged = hit.Amount > 0;
            }
            if (k >= hostileCount && row is { Cure: > 0 })
            {
                var heal = DamageModel.Roll(DamageModel.Base(stats, classJob, level, row.Cure, DamageModel.Kind.Direct), stats, level, critRate, 0f, false, false, 1.0,
                    rng, heal: true);
                entries.Add(ActionEffectEntry.Heal(heal.Amount, heal.Crit));
                healed = heal.Amount > 0 && who.Proxy is { } p && p.Health < p.MaxHealth;
            }
            var own = gains.Where(g => ReferenceEquals(g.Who, who)).Select(g => g.Status).ToList();
            foreach (var status in own) entries.Add(ActionEffectEntry.StatusGain(status.StatusId, status.StatusParam));
            var sourceGains = new List<SimStatus>();
            if (k == 0 && !sourceListed)
            {
                sourceGains = gains.Where(g => ReferenceEquals(g.Who, Source)).Select(g => g.Status).ToList();
                foreach (var status in sourceGains) entries.Add(ActionEffectEntry.StatusGainSource(status.StatusId, status.StatusParam));
            }
            if (mpGain > 0 && (ReferenceEquals(who, Source) || k == 0 && !sourceListed)) entries.Add(ActionEffectEntry.MpGain(mpGain));
            Fit(entries, comboMarker && k == 0);
            foreach (var status in own.Concat(sourceGains))
                if (entries.Any(e => e.Type is StatusGainType or StatusGainSourceType && e.Value == status.StatusId)) listedGains.Add(status);
            if (comboMarker && k == 0) entries.Add(ActionEffectEntry.ActionMarker(ActionId));
            targets.Add(new ActionEffectTarget(who.GameObjectId, entries));

            if (damaged || healed || own.Count > 0 || ReferenceEquals(who, Source) && mpGain > 0)
                confirmations.Add(new Confirmation(who, (byte)k));
            // The caster's own changes ride on the first list; its EffectResult names that index.
            if (sourceGains.Count > 0 || k == 0 && !sourceListed && mpGain > 0)
                confirmations.Add(new Confirmation(Source, 0));

            Snapshot(who, k < hostileCount, own, stats, critRate, dhRate, multiplier * TakenMultiplier(who));
        }
        return targets;
    }

    private const byte StatusGainType = 0x0E, StatusGainSourceType = 0x0F;

    // The ActionEffect's limits.
    private const int MaxTargets = 32;
    private const int MaxEntries = 8;

    // Statuses past the eighth entry are left out (the marker keeps its place).
    private static void Fit(List<ActionEffectEntry> entries, bool reserveMarker)
    {
        var room = reserveMarker ? MaxEntries - 1 : MaxEntries;
        if (entries.Count > room) entries.RemoveRange(room, entries.Count - room);
    }

    // Enemies hit first, main target first; then the party members it heals or gives a status, the
    // caster first; just the caster for an action on itself alone.
    private List<SimCharacter> Listed(out int hostileCount)
    {
        var list = new List<SimCharacter>();
        if (Plugin.Game is not { } game) { hostileCount = 0; return list; }
        // The target the client let the action at is hittable whatever the sim thinks of it.
        var main = game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => (ulong)e.GameObjectId == TargetId && e.IsActive);
        var enemies = game.World.Children.OfType<SimEnemy>().Where(e => ReferenceEquals(e, main) || Hittable(e)).ToList();
        if (auto || row is { } r && (r.Damages || r.Dot > 0)) list.AddRange(HostileHits(main, enemies));
        foreach (var (who, _) in gains)
            if (who is SimEnemy enemy && (ReferenceEquals(enemy, main) || Hittable(enemy)) && !list.Contains(who)) list.Add(who);
        hostileCount = list.Count;

        var friendly = new List<SimCharacter>();
        if (row is { Cure: > 0 } or { Hot: > 0 })
            friendly.AddRange(ActionTargets.Friendly(new ActionContext(ActionId, TargetId, Source, rng)).Where(Hittable));
        foreach (var (who, _) in gains)
            if (who is not SimEnemy && Hittable(who) && !friendly.Contains(who)) friendly.Add(who);
        // A hostile action carries the caster's gains at source on the first list.
        if (hostileCount > 0 && row is not { Cure: > 0 }) friendly.Remove(Source);
        list.AddRange(friendly.OrderBy(m => !ReferenceEquals(m, Source)));
        return list;
    }

    // The client can only list what CharacterManager holds.
    private static bool Hittable(SimCharacter who)
        => who.IsActive && (who is not SimEnemy enemy || enemy.Targetable) && Natives.BattleCharas.IsInCharacterManager(who.EntityId);

    // By the Action sheet's shape: the main target; a circle on the caster, or on an enemy it is aimed
    // at; a cone or line from the caster toward its target. Main target first, the rest by distance.
    private IEnumerable<SimEnemy> HostileHits(SimEnemy? main, List<SimEnemy> enemies)
    {
        if (Natives.Data.Action(ActionId) is not { } action) return main is null ? [] : [main];
        if (auto || action.CastType == CastType.SingleTarget) return main is null ? [] : [main];
        var circle = action.CastType is CastType.Circle or CastType.Circle2;
        var center = main is null ? Source.Placement() : circle ? main.Placement() : Source.Placement().Face(main.Position);
        var query = new AoeQuery(ActionId, center, size: action.CastType is CastType.Cone2 or CastType.Cone ? PlayerConeHalfAngle : null,
            casterHitboxRadius: Source.HitboxRadius);
        var hits = enemies.Where(e => query.SignedDistance(e.Position) is { } d && d <= e.HitboxRadius).ToList();
        // A pet closes on the target it was sent at (the egis' rush), wherever it stood when it was sent.
        if (main is not null && (circle || !ReferenceEquals(numbersFrom, Source)) && !hits.Contains(main)) hits.Add(main);
        return hits.OrderBy(e => !ReferenceEquals(e, main)).ThenBy(e => (e.Position - Source.Position).LengthSquared());
    }

    // UNVERIFIED: a player's cone as 90°.
    private const float PlayerConeHalfAngle = MathF.PI / 4f;

    private int DamagePotency(SimEnemy? main, out int basePotency)
    {
        if (auto)
        {
            basePotency = DamageModel.AutoPotency(classJob);
            return basePotency;
        }
        basePotency = (int)((row?.Potency ?? 0) * potencyScale);
        if (row is null || !row.Damages) return 0;
        var positional = PositionalTo(main);
        var truth = held.Contains(TrueNorth);
        return (int)(potencyScale * Potencies.Pick(row, v =>
            (v.Positional == Positional.None || truth || v.Positional == positional)
            && (!v.Combo || combo)
            && (v.Statuses is null ? labels.Contains(v.Label) : v.Statuses.Length == 0 || v.Statuses.Any(held.Contains))));
    }

    private const ushort TrueNorth = 1250;

    // Rear: the back 90° of the target; flanks: the 90° on each side.
    private Positional PositionalTo(SimEnemy? target)
    {
        if (target is null) return Positional.None;
        var dx = Source.Position.X - target.Position.X;
        var dz = Source.Position.Z - target.Position.Z;
        if (dx * dx + dz * dz < 1e-6f) return Positional.None;
        var forward = dx * MathF.Sin(target.Rotation) + dz * MathF.Cos(target.Rotation);
        var side = MathF.Abs(dx * MathF.Cos(target.Rotation) - dz * MathF.Sin(target.Rotation));
        if (forward < 0 && -forward >= side) return Positional.Rear;
        return side > MathF.Abs(forward) ? Positional.Flank : Positional.None;
    }

    // The source's buffs at the press: damage multiplier, crit / direct hit points, a guaranteed crit
    // or direct hit from the tooltip or a status on weaponskills.
    private (float CritRate, float DhRate, double Multiplier, bool Crit, bool DirectHit) Buffs(DamageModel.Stats stats)
    {
        var crit = DamageModel.CritRate(stats, level);
        var dh = DamageModel.DirectHitRate(stats, level);
        var multiplier = 1.0;
        var weaponskill = Natives.Data.Action(ActionId) is { ActionCategory: WeaponskillCategory };
        var forceCrit = row is not null && Potencies.Guaranteed(row.CritUnder, held);
        var forceDh = row is not null && Potencies.Guaranteed(row.DirectHitUnder, held);
        foreach (var id in held)
        {
            switch (Potencies.BuffOf(id))
            {
                case { Kind: BuffKind.Damage } b: multiplier *= 1 + b.Percent / 100.0; break;
                case { Kind: BuffKind.CritRate } b: crit += b.Percent / 100f; break;
                case { Kind: BuffKind.DirectHitRate } b: dh += b.Percent / 100f; break;
                case { Kind: BuffKind.WeaponskillCrit } when weaponskill: forceCrit = true; break;
                case { Kind: BuffKind.WeaponskillCritDirectHit } when weaponskill: forceCrit = forceDh = true; break;
            }
        }
        return (Math.Min(crit, 1f), Math.Min(dh, 1f), multiplier, forceCrit, forceDh);
    }

    private const uint WeaponskillCategory = 3;

    private static double TakenMultiplier(SimCharacter target)
    {
        var multiplier = 1.0;
        foreach (var status in target.ActiveStatuses)
            if (Potencies.BuffOf(status.StatusId) is { Kind: BuffKind.DamageTaken } b) multiplier *= 1 + b.Percent / 100.0;
        return multiplier;
    }

    // The sheet's; an auto-attack's is its job's weapon, unaspected.
    private DamageType AttackType()
    {
        if (!auto) return DamageType.Of(Natives.Data.Action(ActionId));
        byte type = (JobId)classJob switch
        {
            JobId.Monk => 3,
            JobId.Dragoon => 2,
            JobId.Bard or JobId.Machinist or JobId.Dancer => 4,
            JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage or JobId.BlackMage or JobId.Summoner or JobId.RedMage
                or JobId.Pictomancer => 5,
            _ => 1,
        };
        return new DamageType(type, Unaspected);
    }

    private const byte Unaspected = 7;

    // A DoT the action put on an enemy, or a HoT on a party member, ticks from what the caster had now.
    private void Snapshot(SimCharacter who, bool hostile, List<SimStatus> own, DamageModel.Stats stats, float crit, float dh, double multiplier)
    {
        if (row is null || own.Count == 0) return;
        var (potency, seconds) = hostile ? (row.Dot, row.DotSeconds) : (row.Hot, row.HotSeconds);
        if (potency <= 0) return;
        var status = own.OrderBy(s => MathF.Abs(s.RemainingTime - seconds)).First();
        var baseAmount = DamageModel.Base(stats, classJob, level, potency, DamageModel.Kind.Periodic);
        PeriodicTicks.Add(new PeriodicTicks.Snapshot(who, status, numbersFrom, !hostile, baseAmount, stats, level, crit, hostile ? dh : 0f, hostile ? multiplier : 1.0));
    }

    // Retail's EffectResults after the ActionEffect: the first target's at +0.55 s (a self-only status
    // action's at +0.3 s, an auto-attack's at +0.5 s), the rest in pairs every 0.25 s; the caster's own
    // with the first. Each carries the HP the sim holds then. No status slots: the sim's status list went
    // out the frame the action applied them, and a slot sent again later only restates it with less time
    // left. direct: the player's own press, whose answers go to the client outside what multiplayer
    // records (IPlayerActionState.Direct).
    public void Confirm(uint sequence, bool direct)
    {
        if (sequence == 0) return;
        foreach (var confirmation in confirmations)
        {
            var delay = selfOnly ? SelfOnlyDelay : (auto ? AutoDelay : FirstDelay) + PairDelay * ((confirmation.Index + 1) / 2);
            var (who, index) = (confirmation.Who, confirmation.Index);
            void Send()
            {
                if (who.Proxy is not { Exists: true } proxy) return;
                var to = direct ? Natives.PlayerActionState.Direct(proxy) : proxy;
                to.ReceiveEffectResult(sequence, index, proxy.Health);
            }
            if (Plugin.Game is { } game) game.Events.Add(delay, Send);
            else Send();
        }
    }

    public const float FirstDelay = 0.55f, SelfOnlyDelay = 0.3f, AutoDelay = 0.5f, PairDelay = 0.25f;
}
