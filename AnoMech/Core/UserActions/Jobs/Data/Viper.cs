using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    // Rattling Coil holds 2 from Viper's Rattle (82), 3 from Enhanced Viper's Rattle (88).
    private static readonly ResourceGauge VprRattlingCoilByLevel = new()
    {
        Read = jgm => jgm->Viper.RattlingCoilStacks,
        Write = (jgm, v) => jgm->Viper.RattlingCoilStacks = (byte)v,
        Max = 3,
        Cap = () => Natives.PlayerActionState.Level >= 88 ? 3 : 2,
    };

    private static JobTable Viper() => new(JobId.Viper)
    {
        Actions = new()
        {
            [34620] = [Unlocks(34633, Gauge(VprRattlingCoilByLevel, 1))],   // Vicewinder (+ Rattling Coil 82)
            [34623] = [Unlocks(34633, Gauge(VprRattlingCoilByLevel, 1))],   // Vicepit
            [34647] = [Gauge(VprRattlingCoilByLevel, 1), Unlocks(34626, Status(3671, 30f))],   // Serpent's Ire (+ Ready to Reawaken 90)
            [34610] = [VprOffering(10), Status(3647, 60f)],  // Flanksting Strike (+ Hindstung Venom)
            [34611] = [VprOffering(10), Status(3648, 60f)],  // Flanksbane Fang (+ Hindsbane Venom)
            [34612] = [VprOffering(10), Status(3646, 60f)],  // Hindsting Strike (+ Flanksbane Venom)
            [34613] = [VprOffering(10), Status(3645, 60f)],  // Hindsbane Fang (+ Flankstung Venom)
            [34618] = [VprOffering(10), Status(3650, 60f)],  // Jagged Maw (+ Grimskin's Venom)
            [34619] = [VprOffering(10), Status(3649, 60f)],  // Bloodied Maw (+ Grimhunter's Venom)
            [34621] = [VprOffering(5), Status(3668, 40f), Unlocks(34636, Status(3657, 30f))],   // Hunter's Coil (+ Hunter's Instinct, Hunter's Venom 75)
            [34622] = [VprOffering(5), Status(3669, 40f), Unlocks(34636, Status(3658, 30f))],   // Swiftskin's Coil (+ Swiftscaled, Swiftskin's Venom 75)
            [34624] = [VprOffering(5), Status(3668, 40f), Unlocks(34638, Status(3659, 30f))],   // Hunter's Den (+ Hunter's Instinct, Fellhunter's Venom 80)
            [34625] = [VprOffering(5), Status(3669, 40f), Unlocks(34638, Status(3660, 30f))],   // Swiftskin's Den (+ Swiftscaled, Fellskin's Venom 80)
            // Reawaken's tribute: 4, or 5 from Enhanced Serpent's Lineage (96).
            [34626] = [Below(96, SetGauge(VprAnguineTribute, 4)), AtLevel(96, SetGauge(VprAnguineTribute, 5)), Status(3670, 30f)],   // Reawaken (+ Reawakened)
            [34606] = [Status(3772, 60f)], [34614] = [Status(3772, 60f)],  // Steel Fangs/Maw → Honed Reavers
            [34607] = [Status(3672, 60f)], [34615] = [Status(3672, 60f)],  // Reaving Fangs/Maw → Honed Steel
            [34608] = [Status(3668, 40f)], [34616] = [Status(3668, 40f)],  // Hunter's Sting/Bite → Hunter's Instinct
            [34609] = [Status(3669, 40f)], [34617] = [Status(3669, 40f)],  // Swiftskin's Sting/Bite → Swiftscaled
            [34633] = [Unlocks(34644, Status(3665, 60f))],                 // Uncoiled Fury → Poised for Twinfang (92)
        },
        Clears = new()
        {
            [3772] = [ActionId(34607), ActionId(34615)], [3672] = [ActionId(34606), ActionId(34614)],
            [3645] = [ActionId(34610)], [3646] = [ActionId(34611)], [3647] = [ActionId(34612)], [3648] = [ActionId(34613)],
            [3649] = [ActionId(34618)], [3650] = [ActionId(34619)],
            // The other branch or a fresh Vicewinder / Vicepit ends a coil's or den's venom; the follow-ups
            // that spend them (and the Poised buffs) are ViperStateHandler's, as they depend on press order.
            [3657] = [ActionId(34622), ActionId(34620)], [3658] = [ActionId(34621), ActionId(34620)],
            [3659] = [ActionId(34625), ActionId(34623)], [3660] = [ActionId(34624), ActionId(34623)],
            [3670] = [ActionId(34631)], [3671] = [ActionId(34626)],
        },
        FreeUnder = new()
        {
            [34626] = 3671,   // Reawaken under Ready to Reawaken
        },
        CostGauges = new()
        {
            [87] = [VprRattlingCoilByLevel],
            [88] = [VprSerpentOffering],
            [89] = [VprAnguineTribute],
            [90] = [VprAnguineTribute],
        },
    };

    // Serpent Offerings fill from Serpent's Lineage (90, Reawaken's level).
    private static IActionEffect VprOffering(int amount) => Unlocks(34626, Gauge(VprSerpentOffering, amount));
}
