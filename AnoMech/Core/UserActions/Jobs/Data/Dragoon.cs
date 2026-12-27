using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    internal const ushort DrgStarcrossReady = 3846;
    internal const int DrgLifeOfTheDragonMs = 20000;
    internal const byte DrgLifeOfTheDragonActive = 2;

    // Life of the Dragon is a gauge state, not a status (3177 is PvP's): a timer the client
    // counts down, and LotdState 2 while it runs (Stardiver / Starcross cost 76:2).
    private static readonly ResourceGauge DrgLotdTimer = new()
    {
        Read = jgm => jgm->Dragoon.LotdTimer,
        Write = (jgm, v) => jgm->Dragoon.LotdTimer = (short)v,
        Max = DrgLifeOfTheDragonMs,
    };

    private static readonly ResourceGauge DrgLotdState = new()
    {
        Read = jgm => jgm->Dragoon.LotdState,
        Write = (jgm, v) => jgm->Dragoon.LotdState = (byte)v,
        Max = DrgLifeOfTheDragonActive,
    };

    private const uint PiercingTalon = 90;

    private static JobTable Dragoon() => new(JobId.Dragoon)
    {
        Actions = new()
        {
            [16479] = [AtLevel(90, Gauge(DrgFocus, 1))],   // Raiden Thrust (Lance Mastery III)
            [25770] = [AtLevel(90, Gauge(DrgFocus, 1))],   // Draconian Fury (Lance Mastery III)
            [85]    = [Status(1864, 20f)],         // Lance Charge
            [3557]  = [TargetStatus(786, 20f)],    // Battle Litany: self + party within 30y
            [83]    = [Status(116, 5f)],           // Life Surge
            [36955] = [Combo(Status(2720, 30f))], [87] = [Combo(Status(2720, 30f))], [7397] = [Combo(Status(2720, 30f))], // Spiral Blow/Disembowel/Sonic Thrust → Power Surge (combo bonus)
            [88]    = [Combo(EnemyStatus(118, 24f))],    // Chaos Thrust → its damage over time (combo bonus)
            [25772] = [Combo(EnemyStatus(2719, 24f))],   // Chaotic Spring → its damage over time (combo bonus)
            [36952] = [Combo(AtLevel(76, Status(1863, 30f)))],   // Drakesbane → Draconian Fire (Lance Mastery)
            [16477] = [Combo(AtLevel(82, Status(1863, 30f)))],   // Coerthan Torment → Draconian Fire (Enhanced Coerthan Torment)
            [16478] = [Status(1243, 15f)], [92] = [AtLevel(68, Status(1243, 15f))],   // High Jump/Jump → Dive Ready
            [94]    = [Status(1870, 15f)],   // Elusive Jump → Enhanced Piercing Talon
            [96]    = [EvenImmune(Unlocks(36953, Status(3845, 30f)))],   // Dragonfire Dive → Dragon's Flight (Enhanced Dragonfire Dive)
            // Geirskogul → Life of the Dragon + Nastrond Ready (trait 163, 70); Blood of the Dragon below is unmodelled.
            [3555]  = [AtLevel(70, EvenImmune(SetGauge(DrgLotdTimer, DrgLifeOfTheDragonMs), SetGauge(DrgLotdState, DrgLifeOfTheDragonActive)), Status(3844, 20f))],
            [16480] = [EvenImmune(Unlocks(36956, Status(DrgStarcrossReady, 20f)))],   // Stardiver → Starcross Ready (Enhanced Stardiver); ends with Life of the Dragon
        },
        Clears = new()
        {
            [116] = [AnyWeaponskill()], [1243] = [ActionId(7399)],
            [1863] = [new MeleeWeaponskillPredicate(PiercingTalon)],   // "ends upon execution of any melee weaponskill"
            [1870] = [ActionId(PiercingTalon)], [3845] = [ActionId(36953)], [3844] = [ActionId(7400)], [DrgStarcrossReady] = [ActionId(36956)],
        },
        CostGauges = new()
        {
            [75] = [DrgFocus],
        },
    };
}

// Any weaponskill but the job's ranged ones.
internal sealed class MeleeWeaponskillPredicate(params uint[] ranged) : IActionPredicate
{
    private static readonly AnyWeaponskillPredicate Weaponskill = new();

    public bool Matches(uint actionId) => System.Array.IndexOf(ranged, actionId) < 0 && Weaponskill.Matches(actionId);
}
