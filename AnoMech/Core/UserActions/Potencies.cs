using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal enum Positional : byte { None, Rear, Flank }

internal enum BuffKind : byte
{
    // On the holder: damage dealt, crit / direct hit rate in points.
    Damage,
    CritRate,
    DirectHitRate,
    // On the enemy holding it: damage taken.
    DamageTaken,
    // The holder's weaponskills crit (and direct-hit): Life Surge, Reassemble, Inner Release.
    WeaponskillCrit,
    WeaponskillCritDirectHit,
}

// A tooltip's conditional potency ("Rear Combo Potency: N", "Opo-opo's Fury Potency: N"): it applies
// when its positional, combo and status all hold. Statuses null: Potencies.LabelConditions decides.
internal sealed record PotencyVariant(int Potency, Positional Positional, bool Combo, ushort[]? Statuses, string Label);

// "Increases damage dealt by N%": Label names the status it belongs to, or "" for the action's own.
internal sealed record Buff(BuffKind Kind, int Percent, string Label);

// One action at one level band, from its tooltip. Falloff: % less for every enemy after the first.
// Dot / Hot: per tick, every 3 s for the seconds given. Barrier: % of the heal. CritUnder /
// DirectHitUnder: guaranteed while holding any of these (empty = always; null = never).
internal sealed record PotencyRow(int Potency = 0, int Falloff = 0, int Dot = 0, int DotSeconds = 0, int Cure = 0, int Hot = 0, int HotSeconds = 0,
    int Barrier = 0, PotencyVariant[]? Variants = null, ushort[]? CritUnder = null, ushort[]? DirectHitUnder = null, Buff[]? Buffs = null)
{
    public bool Damages => Potency > 0 || Variants is { Length: > 0 };
}

// What the generated tooltip table (Jobs/Data/Potencies.g.cs) says an action does at a level.
internal static partial class Potencies
{
    private static Dictionary<uint, PotencyRow[]>? rows;
    private static Dictionary<(byte Job, uint Action), PotencyRow[]>? rowsByJob;
    private static HashSet<uint>? petOrders;

    private static PotencyRow[] Same(PotencyRow row) => [row, row, row, row];

    private static PotencyRow[] Bands(PotencyRow lv70, PotencyRow lv80, PotencyRow lv90, PotencyRow lv100) => [lv70, lv80, lv90, lv100];

    // The ultimate sync levels; a level between them takes the band below, under 70 the 70 one.
    public static int Band(int level) => level >= 100 ? 3 : level >= 90 ? 2 : level >= 80 ? 1 : 0;

    public static PotencyRow? For(byte job, uint actionId, int level)
    {
        rows ??= Generated();
        rowsByJob ??= GeneratedByJob();
        petOrders ??= PetOrders();
        if (Overrides.TryGetValue(actionId, out var overridden)) return overridden[Band(level)];
        // The order's numbers are its pet's action's, which shows them.
        if (petOrders.Contains(actionId)) return null;
        if (rowsByJob.TryGetValue((job, actionId), out var byJob)) return byJob[Band(level)];
        return rows.TryGetValue(actionId, out var bands) ? bands[Band(level)] : null;
    }

    // Hand-written rows for tooltips the generator can't read (listed at the end of Potencies.g.cs), and
    // pet actions whose numbers no owner tooltip in game-sheets-7.58 gives: their own pet-action
    // tooltips, remembered, UNVERIFIED. Embrace and Seraphic Veil's 180 from 85 is trait 493's.
    private static readonly Dictionary<uint, PotencyRow[]> Overrides = new()
    {
        [7428] = Same(new(Potency: 150)),                       // Wyrmwave
        [16519] = Same(new(Potency: 150)),                      // Scarlet Flame
        [36993] = Same(new(Potency: 160)),                      // Luxwave
        [16518] = Same(new(Potency: 1300, Falloff: 50)),        // Revelation
        [36999] = Same(new(Potency: 1400, Falloff: 50)),        // Exodus
        [802] = Bands(new(Cure: 150), new(Cure: 150), new(Cure: 180), new(Cure: 180)),     // Embrace
        [16548] = Bands(new(Cure: 150), new(Cure: 150), new(Cure: 180), new(Cure: 180)),   // Seraphic Veil
        [16504] = Same(new(Potency: 120)),                      // Arm Punch
        [17206] = Same(new(Potency: 240)),                      // Roller Dash
        [25787] = Same(new(Potency: 390)),                      // Crowned Collider
    };

    // Labeled potencies whose condition is a gauge value, not a status; read at the press, before
    // the press spends it.
    public static readonly IReadOnlyDictionary<string, Func<bool>> LabelConditions = new Dictionary<string, Func<bool>>
    {
        ["Opo-opo's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkOpoFury) > 0,
        ["Raptor's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkRaptorFury) > 0,
        ["Coeurl's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkCoeurlFury) > 0,
    };

    // Which buff each status is, learned as an action with a tooltip buff grants it (ActionResult):
    // the tooltip names the percent, the press names the status.
    private static readonly Dictionary<ushort, Buff> statusBuffs = [];

    public static Buff? BuffOf(ushort statusId) => statusBuffs.GetValueOrDefault(statusId);

    // A labeled buff goes to the status of its name; the action's own to the first other status it granted.
    internal static void LearnBuffs(PotencyRow row, IReadOnlyList<ushort> granted)
    {
        if (row.Buffs is not { Length: > 0 } buffs || granted.Count == 0) return;
        var claimed = new HashSet<ushort>();
        foreach (var buff in buffs.Where(b => b.Label.Length > 0))
            foreach (var id in granted.Where(id => SameName(id, buff.Label)))
            {
                statusBuffs[id] = buff;
                claimed.Add(id);
            }
        var own = buffs.FirstOrDefault(b => b.Label.Length == 0 || !granted.Any(id => SameName(id, b.Label)));
        if (own is not null && granted.FirstOrDefault(id => !claimed.Contains(id)) is var first and not 0) statusBuffs[first] = own;
    }

    private static bool SameName(ushort statusId, string label)
        => Natives.Data.Status(statusId)?.Name is { } name && string.Equals(Trim(name), Trim(label), StringComparison.OrdinalIgnoreCase);

    private static string Trim(string name) => name.StartsWith("the ", StringComparison.OrdinalIgnoreCase) ? name[4..] : name;

    // The potency this use gets: the highest variant whose conditions all hold, else the base.
    public static int Pick(PotencyRow row, Func<PotencyVariant, bool> holds)
    {
        var potency = row.Potency;
        foreach (var variant in row.Variants ?? [])
            if (variant.Potency > potency && holds(variant)) potency = variant.Potency;
        return potency;
    }

    public static bool Guaranteed(ushort[]? under, IReadOnlySet<ushort> held) => under is not null && (under.Length == 0 || under.Any(held.Contains));
}
