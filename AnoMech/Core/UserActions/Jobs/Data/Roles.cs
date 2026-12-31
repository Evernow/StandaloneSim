using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private static JobTable Roles() => new(null)
    {
        ManaPerTick = new()
        {
            [1204] = 550,   // Lucid Dreaming
        },
        Actions = new()
        {
            // All jobs
            [Sprint]     = [Status(SprintStatus, 10f, SprintSpeed)],
            [ArmsLength] = [Status(1209, 6f, 100)],
            [Surecast]   = [Status(160, 6f)],

            // Tank role
            [7531] = [Status(1191, 20f)],   // Rampart
            [7535] = [Below(98, EnemyStatus(1193, 10f)), AtLevel(98, EnemyStatus(1193, 15f))],   // Reprisal (Enhanced Reprisal)
            [Provoke] = [new ProvokeEffect()],
            [Shirk] = [new ShirkEffect()],

            // Melee role
            [7546] = [Status(1250, 10f)],   // True North
            [7542] = [Status(84, 20f)],     // Bloodbath
            [7549] = [Below(98, EnemyStatus(1195, 10f)), AtLevel(98, EnemyStatus(1195, 15f))],   // Feint (Enhanced Feint)

            // Caster / healer role
            [7560] = [Below(98, EnemyStatus(1203, 10f)), AtLevel(98, EnemyStatus(1203, 15f))],   // Addle (Enhanced Addle)
            [7562] = [Status(1204, 21f)],   // Lucid Dreaming: MP each tick (ManaPerTick)

            // Cleanses
            [7568] = [Dispel(DispelEffect.Esuna)],   // Esuna
            [3561] = [Dispel(DispelEffect.WardensPaean)],   // The Warden's Paean (+ its barrier: BardStateHandler)

            // Tank LB3
            [199]   = [LimitBreakStatus(196, 8f)],    // Last Bastion
            [4240]  = [LimitBreakStatus(863, 8f)],    // Land Waker
            [4241]  = [LimitBreakStatus(864, 8f)],    // Dark Force
            [17105] = [LimitBreakStatus(1931, 8f)],   // Gunmetal Soul
        },
    };
}
