using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    internal const uint NinHide = 2245, NinTen = 2259, NinShukuchi = 2262;
    internal const ushort NinHidden = 614, NinDoton = 501;
    // Hidden's param: VBM counts Hidden only while it is above 0. UNVERIFIED value.
    private const ushort NinHiddenParam = 1;
    // Past every charge: a full reset.
    private const float NinMudraChargesSeconds = 40f, NinShukuchiChargesSeconds = 120f;

    private static JobTable Ninja() => new(JobId.Ninja)
    {
        Actions = new()
        {
            [2240]  = [Gauge(NinNinki, 5)],          // Spinning Edge
            [2242]  = [Combo(Gauge(NinNinki, 5))],   // Gust Slash
            [2247]  = [Gauge(NinNinki, 5)],          // Throwing Dagger
            [2254]  = [Gauge(NinNinki, 5)],          // Death Blossom
            [2255]  = [Combo(ShukihoNinki()), Gauge(NinKazematoi, -1)],         // Aeolian Edge (spends 1 Kazematoi)
            [3563]  = [Combo(ShukihoNinki(), Gauge(NinKazematoi, 2))],          // Armor Crush (+2 Kazematoi, combo)
            [16488] = [Combo(Gauge(NinNinki, 5))],   // Hakke Mujinsatsu
            [16489] = [Gauge(NinNinki, 50), AtLevel(88, Status(2689, 30f))],   // Meisui (+ Meisui status, Enhanced Meisui)
            [25774] = [Gauge(NinNinki, 5), NinShadowNinki(25775)],   // Phantom Kamaitachi: +5, and +5 as the shadow's hit lands
            [25777] = [Gauge(NinNinki, 5)],          // Forked Raiju
            [25778] = [Gauge(NinNinki, 5)],          // Fleeting Raiju
            [2248]  = [EnemyStatus(638, 20f)],       // Mug → Vulnerability Up (below 66)
            [36957] = [Gauge(NinNinki, 40), new MainTargetStatusEffect(3849, 20f), Unlocks(36960, Status(3850, 30f))], // Dokumori (+ Higi)
            [2258]  = [EnemyStatus(3254, 15f)],                   // Trick Attack
            [36958] = [new MainTargetStatusEffect(3906, 15f)],    // Kunai's Bane: the debuff is the main target's alone
            [2264]  = [Status(497, 15f)],                     // Kassatsu
            [7403]  = [Status(1186, 6f), Unlocks(36961, Status(3851, 30f))],  // Ten Chi Jin + Tenri Jindo Ready
            [16493] = [Status(1954, 30f, 5), Unlocks(25774, Status(2723, 45f))], // Bunshin (5 stk) + Phantom Kamaitachi Ready
            [2269]  = [Status(3848, 20f)],                    // Huton → Shadow Walker
            [2271]  = [Status(3848, 20f)],                    // Suiton → Shadow Walker
            [18879] = [Status(3848, 20f)],                    // Huton (Ten Chi Jin) → Shadow Walker
            [18881] = [Status(3848, 20f)],                    // Suiton (Ten Chi Jin) → Shadow Walker
            [2270]  = [Status(NinDoton, 18f)],                // Doton: the patch's timer on the ninja
            [18880] = [Status(NinDoton, 18f)],                // Doton (Ten Chi Jin)
            // Katon / Raiton / Hyoton reset Shukuchi (Enhanced Shukuchi), Ten Chi Jin's forms included.
            [2266]  = [EnhancedShukuchi()], [2267] = [EnhancedShukuchi()], [2268] = [EnhancedShukuchi()],
            [18876] = [EnhancedShukuchi()], [18877] = [EnhancedShukuchi()], [18878] = [EnhancedShukuchi()],
            // Hide: Hidden (a second press ends it), restores both mudra charges (30) and ends Doton (45).
            [NinHide] = [new ToggleStatusEffect(NinHidden, NinHiddenParam), AtLevel(30, ReduceRecast(NinTen, NinMudraChargesSeconds)), AtLevel(45, Remove(NinDoton))],
            [2241]  = [Status(488, 20f)],                     // Shade Shift
        },
        Clears = new()
        {
            [3851] = [ActionId(36961)], [2690] = [ActionId(25777), ActionId(25778)], [2689] = [ActionId(7402), ActionId(36960)],
            [2723] = [ActionId(25774)], [3850] = [ActionId(36959), ActionId(36960)], [3848] = [ActionId(36958), ActionId(2258), ActionId(16489)],
            [NinHidden] = [new AnyActionExceptPredicate(Sprint, NinHide)],   // "ends upon use of any action other than Sprint"
        },
        CostGauges = new()
        {
            [27] = [NinNinki],
        },
    };

    // Aeolian Edge / Armor Crush combo Ninki: 5, 10 from 78 (Shukiho II), 15 from 84 (Shukiho III).
    private static IActionEffect ShukihoNinki()
        => new CompositeEffect([Below(78, Gauge(NinNinki, 5)), AtLevel(78, Below(84, Gauge(NinNinki, 10))), AtLevel(84, Gauge(NinNinki, 15))]);

    private static IActionEffect EnhancedShukuchi() => AtLevel(64, ReduceRecast(NinShukuchi, NinShukuchiChargesSeconds));

    // "Ninki Gauge increases by 5 each time your shadow lands an attack": in the shadow's own ActionEffect.
    private static IActionEffect NinShadowNinki(uint shadowActionId) => new PetActionEffect(shadowActionId, [Gauge(NinNinki, 5)]);

    // A weaponskill's shadow hit (NinjaStateHandler spends the stack).
    internal static void NinShadowHit(SimCharacter owner, uint shadowActionId)
        => NinShadowNinki(shadowActionId).Apply(new ActionContext(shadowActionId, 0, owner, System.Random.Shared));
}

// Several effects as one.
internal sealed class CompositeEffect(IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Leaf: a debuff on the enemy the action was used on alone, whatever else it hits (Kunai's Bane), or whose
// cone ActionTargets can't shape (Dokumori).
internal sealed class MainTargetStatusEffect(ushort statusId, float duration) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (Plugin.Game?.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && (ulong)e.GameObjectId == ctx.TargetId) is not { } enemy) return;
        enemy.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
    }
}

// Leaf: grant a lasting status on the caster, or end it if held.
internal sealed class ToggleStatusEffect(ushort statusId, ushort param) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.Caster.HasStatus(statusId)) ctx.Caster.RemoveStatus(statusId);
        else ctx.Caster.AddStatus(statusId, 0f, param).ShownAsFrom(ctx.Caster);
    }
}

internal sealed class AnyActionExceptPredicate(params uint[] except) : IActionPredicate
{
    public bool Matches(uint actionId) => System.Array.IndexOf(except, actionId) < 0;
}
