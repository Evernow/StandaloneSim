using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.UserActions;

// What one action of a player, a bot or a pet did to whom, as retail's ActionEffect lists it and its
// EffectResults confirm it. One per use:
//
//   using var result = ActionResult.Begin(source, actionId, targetId);   // before the effects apply
//   ...apply the action's effects (status gains made meanwhile are collected)...
//   var targets = result.Build(animationTarget, comboMarker);             // the ActionEffect's lists; the marker's action id, or null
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
    private static Random rng => PartyHealth.Dice;
    private static bool targetCapLogged;

    // The use being resolved now: SimCharacter.AddStatus lists its gains here instead of announcing them.
    internal static ActionResult? Collecting => collecting;

    private readonly ActionResult? outer;
    // Whose job, stats and buffs the numbers come from: the source, or a pet's owner.
    private readonly SimCharacter numbersFrom;
    private readonly double potencyScale;
    private readonly Placement? at;
    private readonly byte classJob;
    private readonly int level;
    private readonly PotencyRow? row;
    private readonly Dictionary<SimStatus, uint> byPet = [];
    private readonly bool auto;
    private readonly HashSet<ushort> held;
    private readonly Dictionary<ushort, int> heldStacks = [];
    private readonly List<Buff> heldBuffs;
    private readonly DamageModel.Stats stats;
    private readonly int grown;
    private readonly double gaugeMultiplier = 1.0;
    private readonly bool combo;
    private readonly HashSet<string> labels = [];
    private readonly List<(SimCharacter Who, SimStatus Status)> gains = [];
    private uint mpGain;
    private readonly List<Confirmation> confirmations = [];
    private bool selfOnly;
    // Cure potency besides the row's own, where hits take real HP.
    private readonly Dictionary<SimCharacter, int> extraCures = [];

    public SimCharacter Source { get; }
    public uint ActionId { get; }
    public ulong TargetId { get; }

    // Set for an answer held back by a simulated ping, which comes after later presses.
    internal HeldPress? Press { get; set; }

    // The enemies this use hits, settled as it opens; none for what isn't an attack.
    private readonly bool attack;
    private readonly IReadOnlyList<SimEnemy> hits;
    // What they held before it: a debuff this very use puts on them does nothing for its own hit.
    private readonly HashSet<SimStatus> heldByHits;

    // An attack that reaches nobody costs what it costs, breaks the combo and gives nothing; one that
    // reaches only immune enemies keeps the combo going but still gives next to nothing.
    internal HitNeed Reached { get; }
    internal bool IsAttack => attack;

    private sealed record Confirmation(SimCharacter Who, byte Index, uint Healed = 0);

    private static FightNumbers? Numbers => Plugin.Game?.World.Numbers;

    private ActionResult(SimCharacter source, uint actionId, ulong targetId, SimCharacter? owner, double potencyScale, Placement? at)
    {
        outer = collecting;
        Source = source;
        ActionId = actionId;
        TargetId = targetId;
        numbersFrom = owner ?? source;
        this.potencyScale = potencyScale;
        this.at = at;
        classJob = numbersFrom is SimPlayer ? Natives.PlayerActionState.ClassJob
            : (numbersFrom as ISimPartyMember)?.ClassJob ?? numbersFrom.Proxy?.ClassJob ?? 0;
        level = Natives.PlayerActionState.Level is var l and > 0 ? l : LevelEffect.BotLevel;
        auto = AutoAttackHandler.IsAutoAttack(actionId);
        row = auto ? null : Potencies.For(classJob, actionId, level);
        // Retail copies the owner's buffs onto its pet.
        held = numbersFrom.ActiveStatuses.Select(s => s.StatusId).ToHashSet();
        foreach (var status in numbersFrom.ActiveStatuses) heldStacks[status.StatusId] = status.Stacks;
        // Two players' buff of one kind counts once.
        heldBuffs = numbersFrom.ActiveStatuses.DistinctBy(s => s.StatusId).SelectMany(s => Potencies.BuffsOf(s, level)).Where(b => b.On?.Invoke(actionId) ?? true).ToList();
        stats = DamageModel.StatsOf(numbersFrom, classJob, level);
        combo = source is SimPlayer && PlayerCombo.IsActiveContinuation(actionId);
        var action = Natives.Data.Action(actionId);
        // A bare debuff (Wildfire, Chain Stratagem) is as good as an attack: aimed at an enemy and nobody else.
        attack = auto || action is not { CastType: CastType.GroundCircle }
            && (row is { } r && (r.Damages || r.Dot > 0) || action is { CanTargetHostile: true, CanTargetSelf: false, CanTargetParty: false });
        hits = attack ? ActionTargets.Hostile(source, actionId, targetId, closesIn: !ReferenceEquals(numbersFrom, source), at) : [];
        heldByHits = hits.SelectMany(e => e.ActiveStatuses).ToHashSet();
        Reached = !attack || hits.Any(e => !Immunity.Holds(e)) ? HitNeed.Bite : hits.Count > 0 ? HitNeed.Hit : HitNeed.Nothing;
        if (source is SimPlayer)
            foreach (var variant in row?.Variants ?? [])
                if (variant.Statuses is null && Potencies.LabelConditions.TryGetValue(variant.Label, out var holds) && holds())
                    labels.Add(variant.Label);
        if (source is SimPlayer && row is not null) grown = Potencies.GrowthOf(actionId, row, held);
        if (source is SimPlayer) gaugeMultiplier = Potencies.GaugeMultiplier(classJob, actionId, level);
        if (Numbers is not null && !auto && owner is null)
            extraCures = Kits.Extra(new ActionContext(actionId, targetId, source, rng) { At = at }, classJob, level, row, attack && Reached == HitNeed.Bite, combo);
    }

    // Whether each enemy's hit crits, settled once: what the numbers show is what opens a Monk's chakra.
    private Dictionary<SimEnemy, bool>? crits;

    private bool Crits(SimEnemy enemy)
    {
        if (crits is null)
        {
            var (rate, _, _, forced, _) = Buffs(stats);
            crits = hits.ToDictionary(e => e, e => forced || rng.NextSingle() < rate + CritRateTaken(e));
        }
        return crits.GetValueOrDefault(enemy);
    }

    // Whether the heal on each member crits, settled once: a critical one leaves a barrier of its own.
    private readonly Dictionary<SimCharacter, bool> healCrits = [];

    internal bool HealCrits(SimCharacter member)
    {
        if (healCrits.TryGetValue(member, out var crit)) return crit;
        return healCrits[member] = row is not null && Potencies.Guaranteed(row.CritUnder, held) || Potencies.HealSurelyCrits(ActionId, held) || rng.NextSingle() < Buffs(stats).CritRate;
    }

    // It hit this enemy for damage.
    internal bool Struck(SimEnemy enemy) => attack && !Immunity.Holds(enemy) && hits.Contains(enemy);

    // What the source's buffs and the target's debuffs make of its damage now.
    internal double MultiplierOn(SimCharacter target) => Buffs(stats).Multiplier * TakenMultiplier(target);

    // What a patch of ground laid by this use does later: the source's rates and buffs at the press.
    internal (float CritRate, float DirectHitRate, double Multiplier) AtPress
    {
        get
        {
            var (crit, direct, multiplier, _, _) = Buffs(stats);
            return (crit, direct, multiplier);
        }
    }

    internal bool AnyCrit => hits.Any(e => !Immunity.Holds(e) && Crits(e));

    // The first enemy the action names was damaged.
    internal bool FirstBit => !attack || hits.Count > 0 && !Immunity.Holds(hits[0]);

    private const ushort ChainStratagem = 1221;
    private const float ChainStratagemRate = 0.10f;

    private static float CritRateTaken(SimCharacter target) => target.ActiveStatuses.Any(s => s.StatusId == ChainStratagem) ? ChainStratagemRate : 0f;

    // Opens the use: what the source holds now (statuses, combo, gauge) decides its potency, before
    // the effects spend it. owner: a pet's. potencyScale: what the tooltip's damage potency is
    // multiplied by (a robot's battery), and a cure's (the Bell's stacks). at: where a circle goes off when it is neither its target nor its source.
    public static ActionResult Begin(SimCharacter source, uint actionId, ulong targetId, SimCharacter? owner = null, double potencyScale = 1.0, Placement? at = null)
    {
        var result = new ActionResult(source, actionId, targetId, owner, potencyScale, at);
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

    internal void GivenByPet(SimStatus status, uint petActionId) => byPet[status] = petActionId;
    private bool built;

    internal void NoteStatusGain(SimCharacter who, SimStatus status)
    {
        if (status.Slot >= 0) gains.Add((who, status));
        if (Source is SimPlayer) status.Strength = Potencies.StrengthOf(ActionId, status.StatusId);
        // A bot's own count from the press, as its rotation is written.
        if (Source is SimPlayer) status.StartIn(Landing.Delay(ActionId, status.StatusId));
    }

    internal void NoteMpGain(SimCharacter who, int amount)
    {
        if (!built && ReferenceEquals(who, Source) && amount > 0) mpGain += (uint)amount;
    }

    // The ActionEffect's target lists. Empty when the action does nothing the sim models: the caller
    // then lands it on animationTarget alone, as before.
    public IReadOnlyList<ActionEffectTarget> Build(GameObjectId animationTarget, uint? comboMarker)
    {
        confirmations.Clear();
        built = true;
        var listed = Listed(out var hostileCount);
        if (listed.Count == 0) return [];
        // Each strike on the same enemy is a target of its own.
        var strikes = hits.Count > 0 && row is not null ? Potencies.StrikesOf(ActionId, held) : 1;
        if (strikes > 1)
        {
            listed.InsertRange(0, Enumerable.Repeat(listed[0], strikes - 1));
            hostileCount += strikes - 1;
        }
        if (listed.Count > MaxTargets)
        {
            if (!targetCapLogged) DiagnosticLog.Warn($"[ActionResult] {Natives.Data.ActionName(ActionId)} hit {listed.Count} targets; the ActionEffect lists {MaxTargets}.");
            targetCapLogged = true;
            listed = listed.Take(MaxTargets).ToList();
        }
        var sourceListed = listed.Contains(Source);
        selfOnly = listed.Count == 1 && sourceListed && row is not { Cure: > 0 };
        var main = listed[0] as SimEnemy;
        var potency = DamagePotency(main, bonuses: true);
        var plain = DamagePotency(main, bonuses: false) - (Source is SimPlayer ? Potencies.ComboShare(ActionId) : 0);
        // The log's "+N%" is what the combo and the position add, never a status or a gauge, on every enemy hit.
        var bonus = potency > plain ? (sbyte)((potency - plain) * 100 / potency) : (sbyte)0;
        var (critRate, dhRate, multiplier, forceCrit, forceDh) = Buffs(stats);

        var targets = new List<ActionEffectTarget>();
        for (var k = 0; k < listed.Count; k++)
        {
            var who = listed[k];
            var entries = new List<ActionEffectEntry>();
            var damaged = false;
            var healed = false;
            var cured = 0u;
            var again = k > 0 && k < strikes;
            if (attack && k < hostileCount && Immunity.Holds(who)) entries.Add(ActionEffectEntry.Invulnerable());
            else if (k < hostileCount && potency > 0)
            {
                var hitPotency = k < strikes || row is null ? potency : potency * (100 - row.Falloff) / 100;
                var kind = auto ? DamageModel.Kind.Auto : DamageModel.Kind.Direct;
                var crits = again ? forceCrit || rng.NextSingle() < critRate + CritRateTaken(who) : Crits((SimEnemy)who);
                var hit = DamageModel.Roll(DamageModel.Base(stats, classJob, level, hitPotency, kind), stats, level, 0f, dhRate, crits, forceDh,
                    multiplier * TakenMultiplier(who), rng);
                var type = AttackType();
                entries.Add(ActionEffectEntry.Damage(hit.Amount, type.AttackType, type.Aspect, hit.Crit, hit.DirectHit, bonus));
                damaged = hit.Amount > 0;
            }
            var extra = extraCures.GetValueOrDefault(who);
            if (k >= hostileCount && (row is { Cure: > 0 } && (Numbers is null || Cured.Contains(who)) || extra > 0 || Numbers is not null && Kits.HealsToFull(ActionId)))
            {
                var cure = (int)((row is { Cure: > 0 } && (Numbers is null || Cured.Contains(who)) ? row.Cure : 0) * potencyScale) + extra;
                var whole = Numbers is { } n ? Healing.Base(n, classJob, cure) : DamageModel.Base(stats, classJob, level, cure, DamageModel.Kind.Direct);
                var heal = DamageModel.Roll(whole, stats, level, 0f, 0f, HealCrits(who), false, Numbers is null ? 1.0 : Healing.Multiplier(numbersFrom, who, ActionId),
                    rng, heal: true, critTimes: Numbers?.CritHeal ?? 0f);
                if (Numbers is { } max && Kits.HealsToFull(ActionId)) heal = new(max.MaxHp.GetValueOrDefault((JobId)((who as ISimPartyMember)?.ClassJob ?? 0)), false, false);
                entries.Add(ActionEffectEntry.Heal(heal.Amount, heal.Crit));
                cured = heal.Amount;
                healed = heal.Amount > 0 && who.Proxy is { } p && p.Health < p.MaxHealth;
            }
            var own = again ? [] : gains.Where(g => ReferenceEquals(g.Who, who)).Select(g => g.Status).ToList();
            if (Numbers is { } fight)
                foreach (var status in own)
                    if (Shields.Given(fight, numbersFrom, classJob, who, ActionId, status.StatusId, cured, held, heldStacks) is > 0 and var shield)
                        Plugin.Game?.World.Party.Health?.Shield(who, status.StatusId, shield);
            foreach (var status in own) entries.Add(ActionEffectEntry.StatusGain(status.StatusId, status.StatusParam));
            var sourceGains = new List<SimStatus>();
            if (k == 0 && !sourceListed)
            {
                sourceGains = gains.Where(g => ReferenceEquals(g.Who, Source)).Select(g => g.Status).ToList();
                foreach (var status in sourceGains) entries.Add(ActionEffectEntry.StatusGainSource(status.StatusId, status.StatusParam));
            }
            if (mpGain > 0 && (ReferenceEquals(who, Source) || k == 0 && !sourceListed)) entries.Add(ActionEffectEntry.MpGain(mpGain));
            Fit(entries, comboMarker is not null && k == 0);
            foreach (var status in own.Concat(sourceGains))
                if (entries.Any(e => e.GivesStatus && e.Value == status.StatusId)) listedGains.Add(status);
            if (comboMarker is { } marker && k == 0) entries.Add(ActionEffectEntry.ActionMarker(marker));
            targets.Add(new ActionEffectTarget(who.GameObjectId, entries));

            if (damaged || healed || cured > 0 && Numbers is not null || own.Count > 0 || ReferenceEquals(who, Source) && mpGain > 0)
                confirmations.Add(new Confirmation(who, (byte)k, cured));
            // The caster's own changes ride on the first list; its EffectResult names that index.
            if (sourceGains.Count > 0 || k == 0 && !sourceListed && mpGain > 0)
                confirmations.Add(new Confirmation(Source, 0));

            Snapshot(who, k < hostileCount, own, stats, critRate, dhRate, multiplier * TakenMultiplier(who));
        }
        Gave = targets.Select(t => t with { Effects = t.Effects!.Where(e => e.GivesStatus || e.IsHeal && Numbers is not null).ToList() }).Where(t => t.Effects!.Count > 0).ToList();
        return targets;
    }

    // Of the built lists, the statuses alone, and the heals where they give HP.
    internal IReadOnlyList<ActionEffectTarget> Gave { get; private set; } = [];

    // The ActionEffect's limits.
    private const int MaxTargets = 32;
    private const int MaxEntries = 8;

    // Statuses past the eighth entry are left out (the marker keeps its place).
    private static void Fit(List<ActionEffectEntry> entries, bool reserveMarker)
    {
        var room = reserveMarker ? MaxEntries - 1 : MaxEntries;
        if (entries.Count > room) entries.RemoveRange(room, entries.Count - room);
    }

    private IReadOnlyList<SimCharacter>? cured;
    private IReadOnlyList<SimCharacter> Cured => cured ??= ActionTargets.Friendly(new ActionContext(ActionId, TargetId, Source, rng) { At = at });

    // Enemies hit first, main target first; then the party members it heals or gives a status, the
    // caster first; just the caster for an action on itself alone.
    private List<SimCharacter> Listed(out int hostileCount)
    {
        var list = new List<SimCharacter>();
        if (Plugin.Game is not { } game) { hostileCount = 0; return list; }
        list.AddRange(hits.Where(e => e.IsActive));
        foreach (var (who, _) in gains)
            if (who is SimEnemy enemy && ((ulong)enemy.GameObjectId == TargetId || ActionTargets.Hittable(enemy)) && !list.Contains(who)) list.Add(who);
        hostileCount = list.Count;

        var friendly = new List<SimCharacter>();
        if (row is { Cure: > 0 } or { Hot: > 0 })
            friendly.AddRange(ActionTargets.Friendly(new ActionContext(ActionId, TargetId, Source, rng) { At = at }).Where(ActionTargets.Hittable));
        foreach (var who in extraCures.Keys)
            if (ActionTargets.Hittable(who) && !friendly.Contains(who)) friendly.Add(who);
        if (Numbers is not null && Kits.HealsToFull(ActionId)) friendly.AddRange(Cured.Where(m => ActionTargets.Hittable(m) && !friendly.Contains(m)));
        foreach (var (who, _) in gains)
            if (who is not SimEnemy && ActionTargets.Hittable(who) && !friendly.Contains(who)) friendly.Add(who);
        // MP alone is the caster's own line.
        if (mpGain > 0 && hostileCount == 0 && friendly.Count == 0 && ActionTargets.Hittable(Source)) friendly.Add(Source);
        // A hostile action carries the caster's gains at source on the first list.
        if (hostileCount > 0 && row is not { Cure: > 0 } && !extraCures.ContainsKey(Source)) friendly.Remove(Source);
        list.AddRange(friendly.OrderBy(m => !ReferenceEquals(m, Source)));
        return list;
    }

    // bonuses: with what the combo and the position add.
    private int DamagePotency(SimEnemy? main, bool bonuses)
    {
        if (auto) return DamageModel.AutoPotency(classJob);
        if (row is null || !row.Damages) return 0;
        var positional = PositionalTo(main);
        var truth = held.Contains(TrueNorth);
        bool Holds(PotencyVariant v)
            => (v.Positional == Positional.None || bonuses && (truth || v.Positional == positional))
               && (!v.Combo || bonuses && combo)
               && (v.Statuses is null ? labels.Contains(v.Label) : v.Statuses.Length == 0 || v.Statuses.Any(held.Contains));
        // Of two buffs that both raise it, the one the press spent counts (Divine Might before Requiescat).
        var spent = (row.Variants ?? []).Any(v => Holds(v) && Spent(v));
        return (int)(potencyScale * (grown + Potencies.Pick(row, v => Holds(v) && (!spent || v.Statuses is not { Length: > 0 } || Spent(v)))));
    }

    private bool Spent(PotencyVariant variant)
        => variant.Statuses is { Length: > 0 } statuses
           && statuses.Any(id => heldStacks.TryGetValue(id, out var before) && (numbersFrom.FindStatus(id)?.Stacks ?? 0) < before);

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
        var multiplier = gaugeMultiplier;
        var weaponskill = Natives.Data.Action(ActionId) is { ActionCategory: WeaponskillCategory };
        var forceCrit = row is not null && Potencies.Guaranteed(row.CritUnder, held);
        var forceDh = row is not null && Potencies.Guaranteed(row.DirectHitUnder, held);
        foreach (var b in heldBuffs)
        {
            switch (b.Kind)
            {
                case BuffKind.Damage: multiplier *= 1 + b.Percent / 100.0; break;
                case BuffKind.CritRate: crit += b.Percent / 100f; break;
                case BuffKind.DirectHitRate: dh += b.Percent / 100f; break;
                case BuffKind.WeaponskillCrit when weaponskill: forceCrit = true; break;
                case BuffKind.WeaponskillCritDirectHit when weaponskill: forceCrit = forceDh = true; break;
            }
        }
        return (Math.Min(crit, 1f), Math.Min(dh, 1f), multiplier, forceCrit, forceDh);
    }

    private const uint WeaponskillCategory = 3;

    private double TakenMultiplier(SimCharacter target) => TakenMultiplier(target.ActiveStatuses.Where(heldByHits.Contains), numbersFrom, level);

    internal static double TakenMultiplier(SimCharacter target, SimCharacter source, int level) => TakenMultiplier(target.ActiveStatuses, source, level);

    private static double TakenMultiplier(IEnumerable<SimStatus> statuses, SimCharacter source, int level)
    {
        var multiplier = 1.0;
        var counted = new HashSet<ushort>();
        foreach (var status in statuses)
            foreach (var b in Potencies.BuffsOf(status, level))
                if (b.Kind == BuffKind.DamageTaken && (!b.Own || status.ShownSource == source.GameObjectId) && counted.Add(status.StatusId)) multiplier *= 1 + b.Percent / 100.0;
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
    private const uint Seraphism = 37014;

    // A DoT the action put on an enemy, or a HoT on a party member, ticks from what the caster had now.
    private void Snapshot(SimCharacter who, bool hostile, List<SimStatus> own, DamageModel.Stats stats, float crit, float dh, double multiplier)
    {
        if (own.Count == 0) return;
        void Tick(SimStatus status, int potency)
        {
            var baseAmount = !hostile && Numbers is { } n ? Healing.Base(n, classJob, potency) : DamageModel.Base(stats, classJob, level, potency, DamageModel.Kind.Periodic);
            PeriodicTicks.Add(new PeriodicTicks.Snapshot(who, status, numbersFrom, !hostile, baseAmount, stats, level, crit, hostile ? dh : 0f, hostile ? multiplier : 1.0));
        }
        // A pet's, where only the host has the pet act.
        if (Numbers is not null && !hostile)
            foreach (var status in own)
                if (byPet.TryGetValue(status, out var petAction) && Potencies.For(classJob, petAction, level) is { Hot: > 0 } regen) Tick(status, regen.Hot);
        if (row is null) return;
        // Iron Jaws: each DoT it renews keeps its own potency.
        foreach (var status in own)
            if (Potencies.RenewedBy(ActionId, status.StatusId) is { } first && Potencies.For(classJob, first, level) is { Dot: > 0 } renewed) Tick(status, renewed.Dot);
        var (potency, seconds) = hostile ? (row.Dot, row.DotSeconds) : (row.Hot, row.HotSeconds);
        // Seraphism ticks in its aura, its scholar included.
        if (potency > 0 && !(Numbers is not null && ActionId == Seraphism)) Tick(own.FirstOrDefault(s => s.StatusId == Potencies.TicksIn(ActionId)) ?? own.OrderBy(s => MathF.Abs(s.RemainingTime - seconds)).First(), potency);
    }

    // Retail's EffectResults after the ActionEffect: the first target's at +0.55 s (a self-only status
    // action's at +0.3 s, an auto-attack's at +0.5 s), the rest in pairs every 0.25 s; the caster's own
    // with the first. Each carries the HP the sim holds then. No status slots: the sim's status list says
    // when each lands (Landing). direct: the player's own press, whose answers go to the client outside
    // what multiplayer records (IPlayerActionState.Direct).
    public void Confirm(uint sequence, bool direct)
    {
        if (sequence == 0) return;
        foreach (var confirmation in confirmations)
        {
            var (who, index) = (confirmation.Who, confirmation.Index);
            void Send()
            {
                if (confirmation.Healed > 0) Plugin.Game?.World.Party.Health?.Land(who, confirmation.Healed);
                if (who.Proxy is not { Exists: true } proxy) return;
                var to = direct ? Natives.PlayerActionState.Direct(proxy) : proxy;
                to.ReceiveEffectResult(sequence, index, who.HealthNow);
            }
            if (Plugin.Game is { } game) game.World.PressEvents.Add(ConfirmedAfter(index, selfOnly, auto), Send);
            else Send();
        }
    }

    internal static float ConfirmedAfter(int index, bool selfOnly, bool auto = false)
        => selfOnly ? SelfOnlyDelay : (auto ? AutoDelay : FirstDelay) + PairDelay * ((index + 1) / 2);

    public const float FirstDelay = 0.55f, SelfOnlyDelay = 0.3f, AutoDelay = 0.5f, PairDelay = 0.25f;
}
