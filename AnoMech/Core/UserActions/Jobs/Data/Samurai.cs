using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort SamMeikyoShisui = 1233;

    private static JobTable Samurai() => new(JobId.Samurai)
    {
        // Sen, the Kaeshi byte, Hagakure's conversion, Meditate's ticks and Meikyo's stacks are
        // SamuraiStateHandler's. Kenki values are the Lv62+ ones (Kenki Mastery II), so every sync level.
        Actions = new()
        {
            [7477]  = [Gauge(SamKenki, 5)],          // Hakaze
            [36963] = [Gauge(SamKenki, 5)],          // Gyofu
            [7478]  = [SamuraiCombo(Gauge(SamKenki, 5), Status(1298, 40f))],    // Jinpu (+ Fugetsu)
            [7479]  = [SamuraiCombo(Gauge(SamKenki, 5), Status(1299, 40f))],    // Shifu (+ Fuka)
            [7480]  = [SamuraiCombo(Gauge(SamKenki, 15))],                      // Yukikaze
            [7481]  = [SamuraiCombo(Gauge(SamKenki, 10)), UnderMeikyo(Status(1298, 40f))],   // Gekko (+ Fugetsu under Meikyo)
            [7482]  = [SamuraiCombo(Gauge(SamKenki, 10)), UnderMeikyo(Status(1299, 40f))],   // Kasha (+ Fuka under Meikyo)
            [7483]  = [Gauge(SamKenki, 5)],          // Fuga
            [25780] = [Gauge(SamKenki, 10)],         // Fuko
            [7484]  = [SamuraiCombo(Gauge(SamKenki, 10), Status(1298, 40f))],   // Mangetsu (+ Fugetsu)
            [7485]  = [SamuraiCombo(Gauge(SamKenki, 10), Status(1299, 40f))],   // Oka (+ Fuka)
            [7486]  = [Gauge(SamKenki, 10)],         // Enpi
            [7489]  = [EnemyStatus(1228, 60f), SamMeditationStack],             // Higanbana (DoT)
            [7488]  = [EvenImmune(TsubameReady(3852)), SamMeditationStack],                 // Tenka Goken
            [7487]  = [EvenImmune(TsubameReady(4216)), SamMeditationStack],                 // Midare Setsugekka
            [36965] = [EvenImmune(TsubameReady(4217)), SamMeditationStack],                 // Tendo Goken
            [36966] = [EvenImmune(TsubameReady(4218)), SamMeditationStack],                 // Tendo Setsugekka
            [25781] = [SamMeditationStack],                                     // Ogi Namikiri
            [16482] = [Gauge(SamKenki, 50), Unlocks(25781, Status(2959, 30f)), Unlocks(36964, Status(3855, 30f))],   // Ikishoten (+ Ogi Namikiri Ready 90, Zanshin Ready 96)
            [7493]  = [Status(1236, 15f)],           // Hissatsu: Yaten → Enhanced Enpi
            [7499]  = [Status(SamMeikyoShisui, 20f, 3), Unlocks(36966, Status(3856, 30f))],   // Meikyo Shisui (3 stk) + Tendo (100)
            [7497]  = [Status(1231, 15f, 0x1438)],           // Meditate
            [7498]  = [Status(1232, 4f, 10)],            // Third Eye
            [36962] = [Status(3853, 4f, 10)],            // Tengentsu
        },
        Clears = new()
        {
            [1236] = [ActionId(7486)], [2959] = [ActionId(25781)], [3855] = [ActionId(36964)], [3856] = [ActionId(36966), ActionId(36965)],
            // Each Kaeshi spends the Ready status its cost names.
            [3852] = [ActionId(16485)], [4216] = [ActionId(16486)], [4217] = [ActionId(36967)], [4218] = [ActionId(36968)],
        },
        CostGauges = new()
        {
            [39] = [SamKenki],
            [63] = [SamMeditation],
        },
    };

    // Enhanced Iaijutsu (74, Tsubame-gaeshi's level) grants it; each Iaijutsu has its own id (the Kaeshi's cost).
    private static IActionEffect TsubameReady(ushort statusId) => Unlocks(16483, Status(statusId, 30f));

    // Meditation fills only once Shoha (80) can spend it.
    private static IActionEffect SamMeditationStack => Unlocks(16487, Gauge(SamMeditation, 1));

    // A combo bonus, which Meikyo Shisui grants without the prerequisite; the stack it spends is
    // SamuraiStateHandler's, after the press's Sen.
    private static IActionEffect SamuraiCombo(params IActionEffect[] inner) => new SamuraiComboEffect(inner);
    private static IActionEffect UnderMeikyo(params IActionEffect[] inner) => new SamuraiMeikyoEffect(inner);

    private sealed class SamuraiComboEffect(IActionEffect[] inner) : IActionEffect
    {
        public HitNeed Needs => HitNeed.Nothing;

        public void Apply(ActionContext ctx)
        {
            if (!ctx.CasterIsPlayer || !PlayerCombo.IsActiveContinuation(ctx.ActionId) && !ctx.Caster.HasStatus(SamMeikyoShisui)) return;
            ctx.Run(inner);
        }
    }

    private sealed class SamuraiMeikyoEffect(IActionEffect[] inner) : IActionEffect
    {
        public HitNeed Needs => HitNeed.Nothing;

        public void Apply(ActionContext ctx)
        {
            if (!ctx.Caster.HasStatus(SamMeikyoShisui)) return;
            ctx.Run(inner);
        }
    }
}
