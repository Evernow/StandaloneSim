using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

internal unsafe delegate int GaugeReader(JobGaugeManager* jgm);
internal unsafe delegate void GaugeWriter(JobGaugeManager* jgm, int value);

// A capped gauge on a job's gauge struct (GNB cartridges, WAR beast, …). Read/Write
// localize the per-job field — its type and offset differ per job. Add clamps into
// [0, Max]. Subclass for gauges that need custom logic (RDM unbalanced mana, dynamic Max).
internal unsafe class ResourceGauge
{
    public required GaugeReader Read;
    public required GaugeWriter Write;
    public required int Max;
    // The cap now, where a level or a status moves it (GNB cartridges); Max otherwise.
    public System.Func<int>? Cap;

    public int MaxNow => Cap?.Invoke() ?? Max;

    // What the client holds now.
    public int Now
    {
        get
        {
            var jgm = JobGaugeEdit.Snapshot();
            return Read(&jgm);
        }
    }

    public virtual void Add(JobGaugeManager* jgm, int amount)
    {
        var value = Read(jgm) + amount;
        var max = MaxNow;
        Write(jgm, value < 0 ? 0 : value > max ? max : value);
    }
}

// Per-action client-side effects that stand in for the firewalled server response.
// Each action maps to a list of composable IActionEffects (see ActionEffect.cs):
// Gauge writes (generation, or combo-step deltas — negative amounts clamp to 0), Status
// grants (Status = the caster, TargetStatus / EnemyStatus = whoever the action hits),
// wrapped by Combo(...) (combo-gated) or Random(...) (procs). A separate
// StatusClearedOnAction table removes statuses by action. See reference-resource-generation.
internal static unsafe partial class JobActions
{
    // The route jobs' button swaps are gauge-driven:
    // GetAdjustedActionId reads the step byte, not am->Combo — confirmed by GNB, whose route
    // carries an identical sheet ActionCombo chain yet still needs the gauge to advance the swap.
    // Confiteor→Blade of Faith→Blade of Truth→Blade of Valor: step 0→1→2→3.
    private static readonly ResourceGauge PldConfiteorStep = new()
    {
        Read = jgm => jgm->Paladin.ConfiteorComboStep,
        Write = (jgm, v) => jgm->Paladin.ConfiteorComboStep = (byte)v,
        Max = 3,
    };

    // Scarlet Delirium→Comeuppance→Torcleaver (under Delirium): step 0→1→2. Field is ushort.
    private static readonly ResourceGauge DrkDeliriumStep = new()
    {
        Read = jgm => jgm->DarkKnight.DeliriumStep,
        Write = (jgm, v) => jgm->DarkKnight.DeliriumStep = (ushort)v,
        Max = 2,
    };

    private static readonly ResourceGauge WarBeast = new()
    {
        Read = jgm => jgm->Warrior.BeastGauge,
        Write = (jgm, v) => jgm->Warrior.BeastGauge = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge DrkBlood = new()
    {
        Read = jgm => jgm->DarkKnight.Blood,
        Write = (jgm, v) => jgm->DarkKnight.Blood = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge DrgFocus = new()
    {
        Read = jgm => jgm->Dragoon.FirstmindsFocusCount,
        Write = (jgm, v) => jgm->Dragoon.FirstmindsFocusCount = (byte)v,
        Max = 2,
    };

    private static readonly ResourceGauge NinNinki = new()
    {
        Read = jgm => jgm->Ninja.Ninki,
        Write = (jgm, v) => jgm->Ninja.Ninki = (byte)v,
        Max = 100,
    };

    // Second NIN gauge: Armor Crush stores 2 (cap 5), Aeolian Edge spends 1.
    internal static readonly ResourceGauge NinKazematoi = new()
    {
        Read = jgm => jgm->Ninja.Kazematoi,
        Write = (jgm, v) => jgm->Ninja.Kazematoi = (byte)v,
        Max = 5,
    };

    private static readonly ResourceGauge RprSoul = new()
    {
        Read = jgm => jgm->Reaper.Soul,
        Write = (jgm, v) => jgm->Reaper.Soul = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RprShroud = new()
    {
        Read = jgm => jgm->Reaper.Shroud,
        Write = (jgm, v) => jgm->Reaper.Shroud = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge SamKenki = new()
    {
        Read = jgm => jgm->Samurai.Kenki,
        Write = (jgm, v) => jgm->Samurai.Kenki = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge MchHeat = new()
    {
        Read = jgm => jgm->Machinist.Heat,
        Write = (jgm, v) => jgm->Machinist.Heat = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge MchBattery = new()
    {
        Read = jgm => jgm->Machinist.Battery,
        Write = (jgm, v) => jgm->Machinist.Battery = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RdmWhite = new()
    {
        Read = jgm => jgm->RedMage.WhiteMana,
        Write = (jgm, v) => jgm->RedMage.WhiteMana = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge RdmBlack = new()
    {
        Read = jgm => jgm->RedMage.BlackMana,
        Write = (jgm, v) => jgm->RedMage.BlackMana = (byte)v,
        Max = 100,
    };

    // Filled +1 by each enchanted-melee hit; at 3 the game swaps Verthunder/Veraero(II/III)
    // → Verflare/Verholy (GetAdjustedActionId reads this), which then spend all 3.
    private static readonly ResourceGauge RdmManaStacks = new()
    {
        Read = jgm => jgm->RedMage.ManaStacks,
        Write = (jgm, v) => jgm->RedMage.ManaStacks = (byte)v,
        Max = 3,
    };

    // Aetherflow the action refills to full; Add(+3) clamped to Max=3 gives that.
    public static int AetherflowNow => PlayerJob.Current == JobId.Summoner ? SmnAetherflow.Now : SchAetherflow.Now;
    private static readonly ResourceGauge SchAetherflow = new()
    {
        Read = jgm => jgm->Scholar.Aetherflow,
        Write = (jgm, v) => jgm->Scholar.Aetherflow = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge VprSerpentOffering = new()
    {
        Read = jgm => jgm->Viper.SerpentOffering,
        Write = (jgm, v) => jgm->Viper.SerpentOffering = (byte)v,
        Max = 100,
    };

    private static readonly ResourceGauge VprAnguineTribute = new()
    {
        Read = jgm => jgm->Viper.AnguineTribute,
        Write = (jgm, v) => jgm->Viper.AnguineTribute = (byte)v,
        Max = 5,
    };

    // Blood Lily; the healing Lily it's fed from fills by itself (WhiteMageStateHandler).
    private static readonly ResourceGauge WhmBloodLily = new()
    {
        Read = jgm => jgm->WhiteMage.BloodLily,
        Write = (jgm, v) => jgm->WhiteMage.BloodLily = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge DncFeathers = new()
    {
        Read = jgm => jgm->Dancer.Feathers,
        Write = (jgm, v) => jgm->Dancer.Feathers = (byte)v,
        Max = 4,
    };

    private static readonly ResourceGauge WhmLily = new()
    {
        Read = jgm => jgm->WhiteMage.Lily,
        Write = (jgm, v) => jgm->WhiteMage.Lily = (byte)v,
        Max = 3,
    };

    private static readonly ResourceGauge SgeAddersgall = new()
    {
        Read = jgm => jgm->Sage.Addersgall,
        Write = (jgm, v) => jgm->Sage.Addersgall = (byte)v,
        Max = 3,
    };

    // Extra scalar gauges: some are spender-only (ApplyCost targets, no in-sim generation yet, so
    // cost no-ops at 0); DncEsprit / PctPalette / PctPaint below now also generate.
    private static readonly ResourceGauge DncEsprit = new() { Read = jgm => jgm->Dancer.Esprit, Write = (jgm, v) => jgm->Dancer.Esprit = (byte)v, Max = 100 };
    internal static readonly ResourceGauge BrdSoulVoice = new() { Read = jgm => jgm->Bard.SoulVoice, Write = (jgm, v) => jgm->Bard.SoulVoice = (byte)v, Max = 100 };
    private static readonly ResourceGauge SamMeditation = new() { Read = jgm => jgm->Samurai.MeditationStacks, Write = (jgm, v) => jgm->Samurai.MeditationStacks = (byte)v, Max = 3 };
    private static readonly ResourceGauge RprLemureShroud = new() { Read = jgm => jgm->Reaper.LemureShroud, Write = (jgm, v) => jgm->Reaper.LemureShroud = (byte)v, Max = 5 };
    private static readonly ResourceGauge RprVoidShroud = new() { Read = jgm => jgm->Reaper.VoidShroud, Write = (jgm, v) => jgm->Reaper.VoidShroud = (byte)v, Max = 8 };
    private static readonly ResourceGauge SgeAddersting = new() { Read = jgm => jgm->Sage.Addersting, Write = (jgm, v) => jgm->Sage.Addersting = (byte)v, Max = 3 };
    // The client swaps in the Eukrasian spells off this gauge byte, not off the Eukrasia status.
    private static readonly ResourceGauge SgeEukrasia = new() { Read = jgm => jgm->Sage.Eukrasia, Write = (jgm, v) => jgm->Sage.Eukrasia = (byte)v, Max = 1 };
    private static readonly ResourceGauge PctPalette = new() { Read = jgm => jgm->Pictomancer.PalleteGauge, Write = (jgm, v) => jgm->Pictomancer.PalleteGauge = (byte)v, Max = 100 };
    private static readonly ResourceGauge PctPaint = new() { Read = jgm => jgm->Pictomancer.Paint, Write = (jgm, v) => jgm->Pictomancer.Paint = (byte)v, Max = 5 };
    private static readonly ResourceGauge PldOath = new() { Read = jgm => jgm->Paladin.OathGauge, Write = (jgm, v) => jgm->Paladin.OathGauge = (byte)v, Max = 100 };

    // Gauges with time-based behavior, ticked by TimedGaugeHandler, from each job's table.
    public static TimedGauge[] TimedGauges => timedGauges ??= [.. Tables.SelectMany(t => t.TimedGauges)];
    private static TimedGauge[]? timedGauges;

    public const uint Sprint = 3, ArmsLength = 7548, Surecast = 7559, Provoke = 7533, Shirk = 7537;
    public const ushort SprintStatus = 50, SprintSpeed = 30;

    // Resolved even with the module off: they change how a mechanic plays out, not just a rotation.
    private static readonly HashSet<uint> AlwaysResolved = [Sprint, ArmsLength, Surecast, Provoke, Shirk];

    // Every job's table (Jobs/Data), built on first use, after every gauge field exists.
    private static JobTable[] Tables => tables ??= [Astrologian(), Bard(), BlackMage(), Dancer(), DarkKnight(), Dragoon(), Gunbreaker(), Machinist(), Monk(), Ninja(), Paladin(), Pictomancer(), Reaper(), RedMage(), Roles(), Sage(), Samurai(), Scholar(), Summoner(), Viper(), Warrior(), WhiteMage()];
    private static JobTable[]? tables;

    // What each action does, from each job's table (Jobs/Data).
    private static Dictionary<uint, IActionEffect[]> Actions => actions ??= Merge(Tables.Select(t => t.Actions));
    private static Dictionary<uint, IActionEffect[]>? actions;

    // One job's table may not take another's key.
    private static Dictionary<TKey, TValue> Merge<TKey, TValue>(IEnumerable<Dictionary<TKey, TValue>> tables) where TKey : notnull
    {
        var merged = new Dictionary<TKey, TValue>();
        foreach (var table in tables)
            foreach (var (key, value) in table)
                if (!merged.TryAdd(key, value)) throw new System.InvalidOperationException($"Two jobs' tables both have {key}.");
        return merged;
    }

    // What one landed auto-attack swing does, per job.
    private static Dictionary<JobId, IActionEffect[]> AutoAttacks => autoAttacks ??= Tables.Where(t => t.AutoAttack.Length > 0).ToDictionary(t => t.Job!.Value, t => t.AutoAttack);
    private static Dictionary<JobId, IActionEffect[]>? autoAttacks;

    // The resources the player holds when a scenario starts. Phases start mid-fight, so the
    // server-built resources a player would walk in with are seeded here.
    private static Dictionary<JobId, IActionEffect[]> StartingResources => startingResources ??= Tables.Where(t => t.StartingResources.Length > 0).ToDictionary(t => t.Job!.Value, t => t.StartingResources);
    private static Dictionary<JobId, IActionEffect[]>? startingResources;

    // status → predicates that clear it, from each job's table (Jobs/Data). OR-semantics: any match
    // removes the status. The dispatcher runs this BEFORE the action's effects, so a line action
    // re-grants after its own weaponskill clear.
    private static Dictionary<ushort, IActionPredicate[]> StatusClearedOnAction => clears ??= Merge(Tables.Select(t => t.Clears));
    private static Dictionary<ushort, IActionPredicate[]>? clears;

    public static bool Knows(uint actionId) => Actions.ContainsKey(actionId);

    // What the action does, whoever used it.
    // The player's own press with the module off; a limit break resolves either way, as mechanics
    // are built on them.
    public static bool ResolvesWhenDisabled(uint actionId)
        => AlwaysResolved.Contains(actionId) || LimitBreakHandler.IsLimitBreak(actionId);

    public static void ApplyEffects(SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
    {
        if (!Actions.TryGetValue(actionId, out var effects)) return;
        new ActionContext(actionId, targetId, caster, rng).Run(effects);
    }

    // Only the cleanse the action makes, for a copy of the world that holds the statuses but
    // didn't see the rest of the press.
    public static void ApplyDispel(SimCharacter caster, uint actionId, ulong targetId)
        => ApplyOnly<DispelEffect>(caster, actionId, targetId);

    // Only the provoke, for the copy of the world whose enemies run the fight.
    public static void ApplyProvoke(SimCharacter caster, uint actionId, ulong targetId)
        => ApplyOnly<ProvokeEffect>(caster, actionId, targetId);

    // Only the enmity handed over, the same.
    public static void ApplyShirk(SimCharacter caster, uint actionId, ulong targetId)
        => ApplyOnly<ShirkEffect>(caster, actionId, targetId);

    private static void ApplyOnly<T>(SimCharacter caster, uint actionId, ulong targetId) where T : IActionEffect
    {
        if (!Actions.TryGetValue(actionId, out var effects)) return;
        var ctx = new ActionContext(actionId, targetId, caster, PartyHealth.Dice);
        foreach (var effect in effects.OfType<T>()) effect.Apply(ctx);
    }

    public static void ApplyAutoAttack(SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
        => ApplyJobEffects(AutoAttacks, caster, actionId, targetId, rng);

    public const uint AttackActionId = 7;
    public const uint ShotActionId = 8;

    // Dancer's chakram throw is Attack at range; Shot plays nothing on it.
    public static uint AutoAttackActionId(byte classJob)
        => (JobId)classJob is JobId.Archer or JobId.Bard or JobId.Machinist ? ShotActionId : AttackActionId;

    public static void ApplyStartingResources(SimCharacter caster, System.Random rng)
        => ApplyJobEffects(StartingResources, caster, 0, 0, rng);

    private static void ApplyJobEffects(Dictionary<JobId, IActionEffect[]> table, SimCharacter caster, uint actionId, ulong targetId, System.Random rng)
    {
        if (!table.TryGetValue(PlayerJob.Current, out var effects)) return;
        new ActionContext(actionId, targetId, caster, rng).Run(effects);
    }

    // Consumes one stack of every status the given action clears: a stacking buff (Requiescat,
    // Meikyo…) loses one, a plain proc ends.
    public static void ClearStatuses(SimPlayer player, uint actionId)
    {
        List<ushort>? removed = null;
        foreach (var (statusId, predicates) in StatusClearedOnAction)
        {
            if (!player.HasStatus(statusId)) continue;
            foreach (var predicate in predicates)
                if (predicate.Matches(actionId))
                {
                    player.RemoveStatus(statusId, stacks: 1);
                    if (!player.HasStatus(statusId)) (removed ??= []).Add(statusId);
                    break;
                }
        }
        if (removed != null) HostReport.OwnStatusesCleared(removed);
    }

    // (job, Action-sheet PrimaryCostType) → the gauge(s) an action spends; PrimaryCostValue is
    // the amount. Covers every scalar job gauge, so spenders need NO per-action rows. Keyed on
    // job too because cost-type ids are NOT globally unique: 30 (Aetherflow) is shared by SCH and
    // SMN, 62 (Battery/Faerie) by MCH and SCH. Keying on cost-type alone routed one job's spend
    // into the other job's overlapping gauge field (SMN Fester corrupted the summon timer). Only
    // the job that owns each scalar gauge is listed; the other job's same-cost-type spender no-ops.
    // Non-scalar costs (SAM Sen 40, MNK nadi 79, PCT canvas 94, SMN attunement 71 bitfield) and
    // non-gauge costs (MP/GP/CP, status/HP, AST cards) are intentionally absent → left alone.
    private static Dictionary<(JobId Job, uint CostType), ResourceGauge[]> CostGauges => costGauges ??= Tables
        .Where(t => t.Job != null).SelectMany(t => t.CostGauges.Select(c => (Key: (t.Job!.Value, c.Key), c.Value)))
        .ToDictionary(c => c.Key, c => c.Value);
    private static Dictionary<(JobId Job, uint CostType), ResourceGauge[]>? costGauges;

    // Generic spender pass: subtract an action's gauge cost, read straight from the sheet.
    // Actions a status makes free, read before ClearStatuses ends it.
    private static Dictionary<uint, ushort> FreeUnder => freeUnder ??= Merge(Tables.Select(t => t.FreeUnder));
    private static Dictionary<uint, ushort>? freeUnder;

    public static bool IsFree(SimPlayer player, uint actionId)
        => FreeUnder.TryGetValue(actionId, out var status) && player.HasStatus(status);

    public static void ApplyCost(uint actionId)
    {
        if (Natives.Data.Action(actionId) is not { } row) return;
        if (!CostGauges.TryGetValue((PlayerJob.Current, (uint)row.PrimaryCostType), out var gauges)) return;
        int amount = row.PrimaryCostValue;
        if (amount <= 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        foreach (var gauge in gauges) gauge.Add(edit.Gauge, -amount);
    }

    // At least what these actions cost together.
    public static void HoldFor(IEnumerable<uint> actionIds)
    {
        using var edit = JobGaugeEdit.Begin();
        var mana = 0;
        foreach (var spent in actionIds.Select(Natives.Data.Action).OfType<ActionRow>().GroupBy(a => (uint)a.PrimaryCostType))
        {
            var cost = spent.Sum(a => a.PrimaryCostValue);
            if (spent.Key == ManaHandler.MpCostType) mana = spent.Sum(a => (int)Natives.PlayerActionState.MpCost(a.Id));
            else if (edit.Gauge != null && CostGauges.TryGetValue((PlayerJob.Current, spent.Key), out var gauges))
                foreach (var gauge in gauges) gauge.Add(edit.Gauge, Math.Max(0, Math.Min(cost, gauge.Max) - gauge.Read(edit.Gauge)));
        }
        if (mana > 0 && Plugin.Game?.Player is { Proxy: { Exists: true } chara } player) ManaHandler.Add(player, Math.Max(0, mana - (int)chara.Mana));
    }

    private static IActionEffect Gauge(ResourceGauge gauge, int amount) => new GaugeEffect(gauge, amount);
    private static IActionEffect SetGauge(ResourceGauge gauge, int value) => new SetGaugeEffect(gauge, value);
    private static IActionEffect Status(ushort statusId, float duration, ushort? statusParam = null) => new StatusEffect(statusId, duration, statusParam);
    private static IActionEffect TargetStatus(ushort statusId, float duration, ushort? statusParam = null) => new TargetStatusEffect(statusId, duration, statusParam);
    private static IActionEffect LimitBreakStatus(ushort statusId, float duration) => new LimitBreakStatusEffect(statusId, duration);
    private static IActionEffect EnemyStatus(ushort statusId, float duration, ushort? statusParam = null) => new EnemyStatusEffect(statusId, duration, statusParam);
    private static IActionEffect ByPet(uint petActionId, params IActionEffect[] inner) => new PetActionEffect(petActionId, inner);
    private static IActionEffect FairyOrder(uint eosAction, ushort eosStatus, uint seraphAction, ushort seraphStatus, float duration)
        => new FairyOrderEffect(eosAction, eosStatus, seraphAction, seraphStatus, duration);
    private static IActionEffect Dispel(float lands) => new DispelEffect(lands);
    private static IActionEffect Combo(params IActionEffect[] inner) => new ComboEffect(inner);
    private static IActionEffect Random(float chance, params IActionEffect[] inner) => new RandomEffect(chance, inner);
    private static IActionEffect Unlocks(uint actionId, params IActionEffect[] inner) => new UnlocksEffect(actionId, inner);
    private static IActionEffect AtLevel(int level, params IActionEffect[] inner) => new LevelEffect(level, from: true, inner);
    private static IActionEffect Below(int level, params IActionEffect[] inner) => new LevelEffect(level, from: false, inner);
    private static IActionEffect Extend(ushort statusId, float seconds, float cap) => new ExtendStatusEffect(statusId, seconds, cap);
    private static IActionEffect ExtendOnly(ushort statusId, float seconds, float cap) => new ExtendStatusEffect(statusId, seconds, cap, extendOnly: true);
    private static IActionEffect Remove(ushort statusId) => new RemoveStatusEffect(statusId);
    private static IActionEffect ReduceRecast(uint actionId, float seconds) => new ReduceRecastEffect(actionId, seconds);
    private static IActionEffect Regardless(params IActionEffect[] inner) => new RegardlessEffect(inner);
    private static IActionEffect EvenImmune(params IActionEffect[] inner) => new EvenImmuneEffect(inner);

    private static IActionPredicate ActionId(uint id) => new ActionIdPredicate(id);
    private static IActionPredicate AnyWeaponskill() => new AnyWeaponskillPredicate();
    private static IActionPredicate AnyWeaponskillBut(uint actionId) => new AnyWeaponskillPredicate(actionId);
    private static IActionPredicate AnyGcd() => new AnyGcdPredicate();

    // What one job's actions do, in its own file (Jobs/Data); Roles' table has no job.
    private sealed class JobTable(JobId? job)
    {
        public JobId? Job { get; } = job;
        public Dictionary<uint, IActionEffect[]> Actions { get; init; } = [];
        public Dictionary<ushort, IActionPredicate[]> Clears { get; init; } = [];
        // Actions a status makes free, read before the clears end it.
        public Dictionary<uint, ushort> FreeUnder { get; init; } = [];
        // Action-sheet PrimaryCostType → the gauge(s) it spends (see CostGauges).
        public Dictionary<uint, ResourceGauge[]> CostGauges { get; init; } = [];
        public TimedGauge[] TimedGauges { get; init; } = [];
        public IActionEffect[] AutoAttack { get; init; } = [];
        public IActionEffect[] StartingResources { get; init; } = [];
        // Status → MP each regen tick adds while it lasts (Lucid Dreaming).
        public Dictionary<ushort, int> ManaPerTick { get; init; } = [];
        // The regen tick's base rate as this job's gauge changes it (Astral Fire stops it); null keeps it.
        public System.Func<int, int?>? ManaRate { get; init; }
    }

    public static Dictionary<ushort, int> ManaPerTick => manaPerTick ??= Merge(Tables.Select(t => t.ManaPerTick));
    private static Dictionary<ushort, int>? manaPerTick;

    public static System.Func<int, int?>? ManaRate(JobId job) => Tables.FirstOrDefault(t => t.Job == job)?.ManaRate;
}
