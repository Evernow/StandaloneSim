using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

// The elemental gauge itself (stances, hearts, Paradox, Astral Soul, the Polyglot countdown) is
// BlackMageStateHandler's; this table holds what the sheet rows grant on their own.
internal static unsafe partial class JobActions
{
    // Polyglot holds 1 from level 70, 2 from 80 (Enhanced Polyglot), 3 from 98 (Enhanced Polyglot II).
    public static int BlmPolyglotCap(int level) => level >= 98 ? 3 : level >= 80 ? 2 : level >= 70 ? 1 : 0;

    private static readonly ResourceGauge BlmPolyglotStacks = new()
    {
        Read = jgm => jgm->BlackMage.PolyglotStacks,
        Write = (jgm, v) => jgm->BlackMage.PolyglotStacks = (byte)v,
        Max = 3,
        Cap = () => BlmPolyglotCap(Natives.PlayerActionState.Level),
    };

    private static JobTable BlackMage() => new(JobId.BlackMage)
    {
        Actions = new()
        {
            [141]   = [AtLevel(42, Random(0.4f, Status(165, 0f)))],   // Fire → Firestarter (40%, no expiry since 7.2)
            [157]   = [Status(168, 20f)],   // Manaward
            [158]   = [Status(3870, 0f)],   // Manafont → Thunderhead (the rest is the gauge's)
            [3573]  = [Status(737, 20f)],   // Ley Lines (Circle of Power: the state handler)
            [25796] = [Gauge(BlmPolyglotStacks, 1)],   // Amplifier
            [25797] = [ExtraMpCost()],           // Paradox (cost type 76)
            // Thunder DoTs: one per caster on a target; the Status sheet's exclusion group 62 swaps the old one out.
            [144]   = [EnemyStatus(161, 24f)],    // Thunder
            [7447]  = [EnemyStatus(162, 18f)],    // Thunder II
            [153]   = [EnemyStatus(163, 27f)],    // Thunder III
            [7420]  = [EnemyStatus(1210, 21f)],   // Thunder IV
            [36986] = [EnemyStatus(3871, 30f)],   // High Thunder
            [36987] = [EnemyStatus(3872, 24f)],   // High Thunder II
        },
        Clears = new()
        {
            // Firestarter: the state handler, which reads it to know whether Fire III spent a heart.
            [3870] = [ActionId(36986), ActionId(36987), ActionId(153), ActionId(7420), ActionId(144), ActionId(7447)],
        },
        CostGauges = new()
        {
            [23] = [BlmPolyglotStacks],   // Foul / Xenoglossy spend 1 Polyglot
        },
        // Astral Fire stops every MP gain on the tick, Lucid Dreaming's too.
        ManaRate = _ => BlmInAstralFire() ? -RefreshThisTick() : null,
    };

    private static bool BlmInAstralFire()
    {
        var gauge = JobGaugeEdit.Peek();
        return gauge != null && gauge->BlackMage.ElementStance > 0;
    }

    // What the tick's statuses add (ManaPerTick); ManaRegen adds them after the rate, so a rate of
    // minus this zeroes the tick.
    private static int RefreshThisTick()
        => Plugin.Game?.Player is { } player ? ManaPerTick.Where(m => player.HasStatus(m.Key)).Sum(m => m.Value) : 0;

    // MP a spell's sheet carries under a cost type other than plain MP (BLM Paradox 76, RDM Verflare/Verholy
    // 78, SMN aspected spells 72-74, PCT spells 92/96): ManaHandler charges only type 3.
    private static IActionEffect ExtraMpCost() => new ExtraMpCostEffect();
}

// Leaf: spend the MP the client's own GetActionCost gives the action.
internal sealed class ExtraMpCostEffect : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        ManaHandler.Add(ctx.Caster, -(int)Natives.PlayerActionState.MpCost(ctx.ActionId));
    }
}
