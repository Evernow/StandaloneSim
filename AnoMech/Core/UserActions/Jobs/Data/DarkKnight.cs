using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort DrkDelirium = 1972, DrkEnhancedDelirium = 3836;

    // Darkside, Dark Arts, Blood Weapon's stacks and Living Shadow's timer: DarkKnightStateHandler.
    private static JobTable DarkKnight() => new(JobId.DarkKnight)
    {
        Actions = new()
        {
            [3617]  = [EndScarlet], [3621] = [EndScarlet],        // Hard Slash / Unleash
            [3623]  = [Combo(TankMp(600)), EndScarlet],                       // Syphon Strike → MP
            [3632]  = [Combo(Gauge(DrkBlood, 20)), EndScarlet],               // Souleater
            [16468] = [Combo(Gauge(DrkBlood, 20), TankMp(600)), EndScarlet],  // Stalwart Soul (+ MP)
            [3625]  = [Status(742, 15f, 3)],                      // Blood Weapon (below Lv68)
            [7390]  = [Below(96, Status(DrkDelirium, 15f, 3)), AtLevel(96, Status(DrkEnhancedDelirium, 15f, 3)), Status(742, 15f, 3)],   // Delirium (3 stk) + Blood Weapon (3 stk)
            // Free under Delirium (FreeUnder), spending a stack for MP.
            [7392]  = [TankSpend([DrkDelirium], TankMp(200))],    // Bloodspiller
            [7391]  = [TankSpend([DrkDelirium], TankMp(500))],    // Quietus
            [16472] = [Regardless(AtLevel(100, Status(3837, 30f)))],          // Living Shadow → Scorn
            [7393]  = [TargetStatus(1178, 7f)],                   // The Blackest Night
            [3639]  = [Regardless(Status(749, 15f))],                         // Salted Earth
            [3641]  = [TankMp(600)],                              // Abyssal Drain → MP
            [3643]  = [TankMp(600)],                              // Carve and Spit → MP
            [3624]  = [AtLevel(84, ReduceRecast(36926, 5f))],     // Unmend → Shadowstride -5 s (Enhanced Unmend)
            [3629]  = [TankStance(743)],                          // Grit
            [32067] = [Remove(743)],                              // Release Grit
            // mitigation:
            [3638]  = [Status(810, 10f)],             // Living Dead
            [3636]  = [Status(747, 15f)],             // Shadow Wall
            [36927] = [Status(3835, 15f), Status(3902, 20f, 50)],   // Shadowed Vigil (+ Vigilant)
            [3634]  = [Status(746, 10f)],             // Dark Mind
            [16471] = [TargetStatus(1894, 15f)],      // Dark Missionary
            [25754] = [TargetStatus(2682, 10f)],      // Oblation
            // Scarlet Delirium route (under Lv96 Delirium): step drives Scarlet Delirium→Comeuppance→Torcleaver swap.
            [36928] = [EvenImmune(Gauge(DrkDeliriumStep, 1)), TankMp(200)],    // Scarlet Delirium → step 1 (Comeuppance)
            [36929] = [EvenImmune(Gauge(DrkDeliriumStep, 1)), TankMp(200)],    // Comeuppance → step 2 (Torcleaver)
            [36930] = [Gauge(DrkDeliriumStep, -2), TankMp(200)],   // Torcleaver → ends route
            [36931] = [TankMp(500)],                               // Impalement
        },
        Clears = new()
        {
            [DrkEnhancedDelirium] = [ActionId(36928), ActionId(36929), ActionId(36930), ActionId(36931)],
            [3837] = [ActionId(36932)],
        },
        FreeUnder = new()
        {
            [7392] = DrkDelirium, [7391] = DrkDelirium,
        },
        CostGauges = new()
        {
            [25] = [DrkBlood],
        },
        TimedGauges =
        [
            new(JobId.DarkKnight, DrkDeliriumStep, 30f, decay: true),  // Scarlet Delirium route: safety reset if abandoned mid-combo
        ],
    };

    // A basic combo step leaves the Scarlet Delirium route.
    private static IActionEffect EndScarlet => SetGauge(DrkDeliriumStep, 0);
}
