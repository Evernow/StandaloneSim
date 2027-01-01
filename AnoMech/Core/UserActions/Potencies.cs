using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;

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

// What a status does to damage, from the level Since and up to Before. Own: only to its applier's hits.
// On: only for these actions.
internal sealed record Buff(BuffKind Kind, int Percent = 100, int Since = 0, int Before = int.MaxValue, bool Own = false, Func<uint, bool>? On = null);

// One action at one level band, from its tooltip. Falloff: % less for every enemy after the first.
// Dot / Hot: per tick, every 3 s for the seconds given. Barrier: % of the heal. CritUnder /
// DirectHitUnder: guaranteed while holding any of these (empty = always; null = never). Each / UpTo: a
// gauge raises the potency by that much a piece, or up to that (Potencies.Growth). More: added to every
// potency of the row while holding any of MoreUnder.
internal sealed record PotencyRow(int Potency = 0, int Falloff = 0, int Each = 0, int UpTo = 0, int More = 0, int Dot = 0, int DotSeconds = 0, int Cure = 0, int Hot = 0, int HotSeconds = 0,
    int Barrier = 0, ushort[]? MoreUnder = null, PotencyVariant[]? Variants = null, ushort[]? CritUnder = null, ushort[]? DirectHitUnder = null)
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
        if (actionId == EukrasianDiagnosis && Plugin.Game?.World.Numbers is not null) return EukrasianDiagnosisRow[Band(level)];
        // The order's numbers are its pet's action's, which shows them.
        if (petOrders.Contains(actionId)) return null;
        if (rowsByJob.TryGetValue((job, actionId), out var byJob)) return byJob[Band(level)];
        return rows.TryGetValue(actionId, out var bands) ? bands[Band(level)] : null;
    }

    // Its heal only counts where hits take real HP.
    private const uint EukrasianDiagnosis = 24291;
    private static readonly PotencyRow[] EukrasianDiagnosisRow = Bands(new(Cure: 300, Barrier: 125), new(Cure: 300, Barrier: 125), new(Cure: 300, Barrier: 180), new(Cure: 300, Barrier: 180));

    // Hand-written rows for tooltips the generator can't read (listed at the end of Potencies.g.cs).
    private static readonly Dictionary<uint, PotencyRow[]> Overrides = new()
    {
        [3571] = Same(new(Potency: 400, Cure: 400)),   // Assize
        // What the server does with an Earthly Star or a Bell later is an action of its own.
        [7439] = Same(new()), [8324] = Same(new()),    // Earthly Star, Stellar Detonation
        [7440] = Same(new(Potency: 205, Cure: 540)),   // Stellar Burst
        [7441] = Same(new(Potency: 310, Cure: 720)),   // Stellar Explosion
        [25864] = Same(new(Cure: 200)),                // Liturgy of the Bell, for each stack left
        [27524] = Same(new(Cure: 600)),                // Pneuma's heal
        [34682] = Same(new(Cure: 400)),                // Star Prism's heal
        // Their regen is on whoever stands in them, or starts once the barrier is gone.
        [188] = Same(new()), [3569] = Same(new()), [37011] = Same(new()), [36923] = Same(new()),   // Sacred Soil, Asylum, Divine Caress, Damnation
        [7394] = Same(new()), [24404] = Same(new()),   // Riddle of Earth, Arcane Crest
    };

    // What the combo makes of a Viper's later steps, which can't be used without it; the tooltips give only
    // the sum, the log's bonus percent counts it.
    public static int ComboShare(uint actionId) => actionId switch
    {
        >= 34608 and <= 34613 => 180,   // the Stings and what follows them
        >= 34616 and <= 34619 => 80,    // the Bites and the Maws
        _ => 0,
    };

    // The status a regen runs in, where the action gives another as long.
    public static ushort TicksIn(uint actionId) => actionId == 24298 ? (ushort)2938 : (ushort)0;   // Kerachole's Kerakeia

    // Recitation: Adloquium, Succor, Concitation, Indomitability.
    public static bool HealSurelyCrits(uint actionId, IReadOnlySet<ushort> held) => actionId is 185 or 186 or 37013 or 3583 && held.Contains(1896);

    // Labeled potencies whose condition is a gauge value, not a status; read at the press, before
    // the press spends it.
    public static readonly IReadOnlyDictionary<string, Func<bool>> LabelConditions = new Dictionary<string, Func<bool>>
    {
        ["Opo-opo's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkOpoFury) > 0,
        ["Raptor's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkRaptorFury) > 0,
        ["Coeurl's Fury"] = () => JobActions.MnkFuryStacks(JobActions.MnkCoeurlFury) > 0,
        ["2 Repertoire Stacks"] = () => BardStateHandler.Repertoire == 2,
        ["3 Repertoire Stacks"] = () => BardStateHandler.Repertoire >= 3,
        ["2 Coda"] = () => BardStateHandler.FinaleCoda == 2,
        ["3 Coda"] = () => BardStateHandler.FinaleCoda == 3,
        ["After Reawaken"] = () => ViperStateHandler.Step == 7,
        ["After First Generation"] = () => ViperStateHandler.Step == 8,
        ["After Second Generation"] = () => ViperStateHandler.Step == 9,
        ["After Third Generation"] = () => ViperStateHandler.Step == 10,
    };

    // What a gauge adds to the potency of an action whose tooltip says it does; read at the press.
    private static readonly Dictionary<uint, Func<PotencyRow, int>> Growth = new()
    {
        [16476] = row => row.Each * JobActions.MnkChakra.Now,      // Six-sided Star
        [2255] = row => JobActions.NinKazematoi.Now > 0 ? row.More : 0,     // Aeolian Edge
        [16496] = row => (row.UpTo - row.Potency) * Math.Max(0, JobActions.BrdSoulVoice.Now - 20) / 80,    // Apex Arrow
        [24385] = row => (row.UpTo - row.Potency) * Math.Max(0, (Plugin.Game?.Player?.FindStatus(JobActions.RprImmortalSacrifice)?.Stacks ?? 0) - 1) / 7,   // Plentiful Harvest
    };

    // Overheated adds to every single-target weaponskill, and to its combo potency.
    private const ushort Overheated = 2688;
    private const int OverheatedPotency = 20;
    public static readonly IReadOnlySet<uint> OverheatedShots = new HashSet<uint> { 2866, 2868, 2872, 2873, 7410, 7411, 7412, 7413, 16498, 16500, 36978 };

    public static int GrowthOf(uint actionId, PotencyRow row, IReadOnlySet<ushort> held)
        => held.Contains(Overheated) && OverheatedShots.Contains(actionId) ? OverheatedPotency
            : row.MoreUnder is { } under ? under.Any(held.Contains) ? row.More : 0
            : row is { Each: > 0 } or { UpTo: > 0 } or { More: > 0 } && Growth.TryGetValue(actionId, out var grown) ? grown(row) : 0;

    // The action that first put on a DoT which `actionId` renews.
    private const uint IronJaws = 3560;

    public static uint? RenewedBy(uint actionId, ushort statusId) => (actionId, statusId) switch
    {
        (IronJaws, 124) => 100,
        (IronJaws, 129) => 113,
        (IronJaws, 1200) => 7406,
        (IronJaws, 1201) => 7407,
        _ => null,
    };

    // How many times an action strikes the enemy it is aimed at.
    private const uint DreamWithinADream = 3566, StraightShot = 98, RefulgentArrow = 7409;
    private const ushort Barrage = 128;

    public static int StrikesOf(uint actionId, IReadOnlySet<ushort> held)
        => actionId == DreamWithinADream || actionId is StraightShot or RefulgentArrow && held.Contains(Barrage) ? 3 : 1;

    // From the tooltips of the actions that grant them.
    private static readonly Dictionary<ushort, Buff[]> Buffs = new()
    {
        [76] = [new(BuffKind.Damage, 25)],                 // Fight or Flight
        [86] = [new(BuffKind.WeaponskillCritDirectHit)],   // Berserk
        [116] = [new(BuffKind.WeaponskillCrit)],           // Life Surge
        [125] = [new(BuffKind.Damage, 15)],                // Raging Strikes
        [141] = [new(BuffKind.DirectHitRate, 20)],         // Battle Voice
        [497] = [new(BuffKind.Damage, 30, On: Ninjutsu)],  // Kassatsu
        [638] = [new(BuffKind.DamageTaken, 5)],            // Mug
        [786] = [new(BuffKind.CritRate, 10)],              // Battle Litany
        [851] = [new(BuffKind.WeaponskillCritDirectHit)],  // Reassembled
        [1181] = [new(BuffKind.Damage, 15)],               // Riddle of Fire
        [1185] = [new(BuffKind.Damage, 5)],                // Brotherhood
        [1239] = [new(BuffKind.Damage, 10, On: Magic)],    // Embolden, the Red Mage's own
        [1297] = [new(BuffKind.Damage, 5)],                // Embolden, the party's
        [1298] = [new(BuffKind.Damage, 10, Before: 78), new(BuffKind.Damage, 13, Since: 78)],   // Fugetsu
        [1821] = [new(BuffKind.Damage, 5)],                // Standard Finish
        [1822] = [new(BuffKind.Damage, 5)],                // Technical Finish
        [1825] = [new(BuffKind.CritRate, 20), new(BuffKind.DirectHitRate, 20)],   // Devilment
        [1831] = [new(BuffKind.Damage, 20)],               // No Mercy
        [1864] = [new(BuffKind.Damage, 10)],               // Lance Charge
        [1878] = [new(BuffKind.Damage, 6)],                // Divination
        [2105] = [new(BuffKind.Damage, 5)],                // Standard Finish, the partner's
        [2216] = [new(BuffKind.CritRate, 2)],              // the Wanderer's Minuet
        [2217] = [new(BuffKind.Damage, 1)],                // Mage's Ballad
        [2218] = [new(BuffKind.DirectHitRate, 3)],         // Army's Paeon
        [2586] = [new(BuffKind.DamageTaken, 10, Own: true)],   // Death's Design
        [2599] = [new(BuffKind.Damage, 3)],                // Arcane Circle
        [2677] = [new(BuffKind.Damage, 10)],               // Surging Tempest
        [2703] = [new(BuffKind.Damage, 5)],                // Searing Light
        [2720] = [new(BuffKind.Damage, 10)],               // Power Surge
        [2964] = [new(BuffKind.Damage, 6)],                // Radiant Finale
        [3254] = [new(BuffKind.DamageTaken, 10, Own: true)],   // Trick Attack
        [3668] = [new(BuffKind.Damage, 10)],               // Hunter's Instinct
        [3685] = [new(BuffKind.Damage, 5)],                // Starry Muse
        [3849] = [new(BuffKind.DamageTaken, 5)],           // Dokumori
        [3887] = [new(BuffKind.Damage, 6)],                // the Balance
        [3889] = [new(BuffKind.Damage, 6)],                // the Spear
        [3906] = [new(BuffKind.DamageTaken, 10, Own: true)],   // Kunai's Bane
    };

    public static IEnumerable<Buff> BuffsOf(SimStatus status, int level)
        => Buffs.TryGetValue(status.StatusId, out var buffs)
            ? buffs.Where(b => level >= b.Since && level < b.Before).Select(b => status.Strength is { } percent && b.Kind == BuffKind.Damage ? b with { Percent = percent } : b)
            : [];

    // A status that looks the same whatever gave it, but is weaker for fewer dance steps or codas.
    public static int? StrengthOf(uint actionId, ushort statusId) => (actionId, statusId) switch
    {
        (16191, 1821 or 2105) => 2,   // Single Standard Finish
        (16193, 1822) => 1,           // Single to Triple Technical Finish
        (16194, 1822) => 2,
        (16195, 1822) => 3,
        (25785, 2964) => 2 * BardStateHandler.CodasHeld,
        _ => null,
    };

    private static bool Magic(uint actionId) => DamageType.Of(Natives.Data.Action(actionId)).IsMagic;

    private static bool Ninjutsu(uint actionId) => actionId is >= 2265 and <= 2271 or 16491 or 16492;

    // The buffs a gauge holds instead of a status; read at the press, which may start one.
    public static unsafe double GaugeMultiplier(byte job, uint actionId, int level)
    {
        var gauge = JobGaugeEdit.Snapshot();
        return (JobId)job switch
        {
            JobId.DarkKnight when gauge.DarkKnight.DarksideTimer > 0 => 1.10,
            JobId.Dragoon when gauge.Dragoon.LotdState == JobActions.DrgLifeOfTheDragonActive => 1.15,
            JobId.BlackMage => Element(gauge.BlackMage.ElementStance, actionId) * (gauge.BlackMage.ElementStance != 0 ? Enochian(level) : 1.0),
            _ => 1.0,
        };
    }

    private const byte FireAspect = 1, IceAspect = 2;

    // Astral Fire (above 0) and Umbral Ice (below) on fire and ice spells.
    private static double Element(int stance, uint actionId) => DamageType.Of(Natives.Data.Action(actionId)).Aspect switch
    {
        FireAspect when stance > 0 => 1.2 + 0.2 * stance,
        FireAspect => 1.0 + 0.1 * stance,
        IceAspect when stance > 0 => 1.0 - 0.1 * stance,
        _ => 1.0,
    };

    private static double Enochian(int level) => level switch { >= 96 => 1.27, >= 86 => 1.22, >= 78 => 1.15, >= 70 => 1.10, >= 56 => 1.05, _ => 1.0 };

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
