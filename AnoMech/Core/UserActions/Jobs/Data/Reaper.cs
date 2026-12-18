using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort RprDeathsDesign = 2586, RprSoulReaver = 2587, RprImmortalSacrifice = 2592;
    private const float RprDeathsDesignSeconds = 30f, RprDeathsDesignCap = 60f, RprImmortalSacrificeSeconds = 30f;

    private static JobTable Reaper() => new(JobId.Reaper)
    {
        // The Enshroud lifecycle, Soul Reaver/Executioner ending on other GCDs and the reaper's own
        // Immortal Sacrifice stack are ReaperStateHandler's.
        Actions = new()
        {
            [24373] = [Gauge(RprSoul, 10)],          // Slice
            [24374] = [Combo(Gauge(RprSoul, 10))],   // Waxing Slice
            [24375] = [Combo(Gauge(RprSoul, 10))],   // Infernal Slice
            [24376] = [Gauge(RprSoul, 10)],          // Spinning Scythe
            [24377] = [Combo(Gauge(RprSoul, 10))],   // Nightmare Scythe
            // Their Soul comes only from a target KO'd under Death's Design, and the sim's targets survive.
            [24378] = [DeathsDesign()],              // Shadow of Death
            [24379] = [DeathsDesign()],              // Whorl of Death (every enemy hit)
            [24380] = [Gauge(RprSoul, 50)],          // Soul Slice
            [24381] = [Gauge(RprSoul, 50)],          // Soul Scythe
            [24386] = [Gauge(RprSoul, 10), IfReaperHas(2845, ReduceRecast(24401, 5f), Remove(2845))],   // Harpe (Enhanced Harpe: Ingress/Egress −5 s)
            [24388] = [Gauge(RprSoul, 10)],          // Harvest Moon
            [24382] = [RprShroudGain, Status(2589, 60f)],   // Gibbet (+ Enhanced Gallows)
            [24383] = [RprShroudGain, Status(2588, 60f)],   // Gallows (+ Enhanced Gibbet)
            [24384] = [RprShroudGain],                      // Guillotine
            [36970] = [RprShroudGain, Status(2589, 60f)],   // Executioner's Gibbet (+ Enhanced Gallows)
            [36971] = [RprShroudGain, Status(2588, 60f)],   // Executioner's Gallows (+ Enhanced Gibbet)
            [36972] = [RprShroudGain],                      // Executioner's Guillotine
            // Soul Reaver at 1 stack, even when held at 2:
            [24389] = RprOneSoulReaver, [24392] = RprOneSoulReaver, [24390] = RprOneSoulReaver, [24391] = RprOneSoulReaver,   // Blood Stalk, Grim Swathe, Unveiled Gibbet/Gallows
            [24393] = [Below(96, Status(RprSoulReaver, 30f, 2)), AtLevel(96, Status(3858, 30f, 2))],   // Gluttony → Soul Reaver ×2, Executioner ×2 (96)
            [24395] = [RprVoidShroudGain, Status(2591, 30f)],   // Void Reaping (+ Enhanced Cross Reaping)
            [24396] = [RprVoidShroudGain, Status(2590, 30f)],   // Cross Reaping (+ Enhanced Void Reaping)
            [24397] = [RprVoidShroudGain],                      // Grim Reaping
            [24394] = [SetGauge(RprLemureShroud, 5), Status(2593, 30f), Unlocks(36969, Status(3857, 30f))],   // Enshroud (+ Oblatio 92)
            [24398] = [IfReaperHas(3859, Status(3860, 30f))],   // Communio: Perfectio Occulta becomes Parata (one exclusion group)
            [24387] = [Status(2594, 0f)],                       // Soulsow (no expiry)
            [24401] = [Status(2845, 10f), Unlocks(24403, Status(2595, 10f))],   // Hell's Ingress → Enhanced Harpe + Threshold (74)
            [24402] = [Status(2845, 10f), Unlocks(24403, Status(2595, 10f))],   // Hell's Egress
            [24385] = [Remove(RprImmortalSacrifice), Status(3905, 30f), Unlocks(36973, Status(3859, 30f))],   // Plentiful Harvest → Ideal Host + Perfectio Occulta (100)
            // Arcane Circle (party within 30 y); Lv88: Circle of Sacrifice (party), Bloodsown Circle (self), the party's stacks.
            [24405] = [TargetStatus(2599, 20f), AtLevel(88, TargetStatus(2600, 5f), Status(2972, 6f), new ReaperPartySacrificeEffect())],
            [24404] = [Status(2596, 5f)],                       // Arcane Crest → Crest of Time Borrowed
        },
        Clears = new()
        {
            [RprSoulReaver] = [ActionId(24382), ActionId(24383), ActionId(24384)], [2588] = [ActionId(24382), ActionId(36970)],
            [2589] = [ActionId(24383), ActionId(36971)], [2590] = [ActionId(24395)], [2591] = [ActionId(24396)],
            [2593] = [ActionId(24398)], [3857] = [ActionId(36969)], [3858] = [ActionId(36970), ActionId(36971), ActionId(36972)],
            [2594] = [ActionId(24388)], [2595] = [ActionId(24403)], [3905] = [ActionId(24394)],
            // Perfectio Parata ends on gaining Lemure Shroud (Enhanced Plentiful Harvest).
            [3860] = [ActionId(36973), ActionId(24394)],
        },
        FreeUnder = new()
        {
            [24394] = 3905,   // Enshroud under Ideal Host
        },
        CostGauges = new()
        {
            [64] = [RprSoul],
            [65] = [RprShroud],
            [66] = [RprLemureShroud],
            [67] = [RprVoidShroud],
        },
    };

    private static IActionEffect[] RprOneSoulReaver => [Remove(RprSoulReaver), Status(RprSoulReaver, 30f)];
    private static IActionEffect RprShroudGain => Unlocks(24394, Gauge(RprShroud, 10));          // Shroud Gauge (80)
    private static IActionEffect RprVoidShroudGain => Unlocks(24399, Gauge(RprVoidShroud, 1));   // Void Soul (86)

    private static IActionEffect DeathsDesign() => new ReaperDeathsDesignEffect();
    private static IActionEffect IfReaperHas(ushort statusId, params IActionEffect[] inner) => new ReaperIfHasEffect(statusId, inner);

    // 30 s on each enemy hit, or 30 s more on one already afflicted, to at most 60 s.
    private sealed class ReaperDeathsDesignEffect : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            foreach (var enemy in ActionTargets.Hostile(ctx))
            {
                var left = enemy.FindStatus(RprDeathsDesign)?.RemainingTime ?? 0f;
                enemy.AddStatus(RprDeathsDesign, System.MathF.Min(left + RprDeathsDesignSeconds, RprDeathsDesignCap)).ShownAsFrom(ctx.Caster);
            }
        }
    }

    // A status the effects read before they spend it (Clears run first).
    private sealed class ReaperIfHasEffect(ushort statusId, IActionEffect[] inner) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (!ctx.Caster.HasStatus(statusId)) return;
            foreach (var e in inner) e.Apply(ctx);
        }
    }

    // Each party member under the new Circle of Sacrifice lands an action within its 5 s, which the
    // sim's bots, pressing nothing, are taken to do: a stack each. The reaper's own is ReaperStateHandler's,
    // on their next action.
    private sealed class ReaperPartySacrificeEffect : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (!ctx.CasterIsPlayer) return;
            var others = ActionTargets.Friendly(ctx).Count(m => !ReferenceEquals(m, ctx.Caster) && m.IsAlive());
            if (others > 0) ctx.Caster.AddStatus(RprImmortalSacrifice, RprImmortalSacrificeSeconds, (ushort)others).ShownAsFrom(ctx.Caster);
        }
    }
}
