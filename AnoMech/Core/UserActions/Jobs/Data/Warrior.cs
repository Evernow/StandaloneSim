using System.Collections.Generic;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort WarInnerRelease = 1177, WarSurgingTempest = 2677;
    private const uint WarInfuriate = 52;

    private static JobTable Warrior() => new(JobId.Warrior)
    {
        Actions = new()
        {
            [37] = [Combo(Gauge(WarBeast, 10))],   // Maim
            [42] = [Combo(Gauge(WarBeast, 20))],   // Storm's Path
            [45] = [Combo(Gauge(WarBeast, 10), Extend(WarSurgingTempest, 30f, 60f))],   // Storm's Eye → Surging Tempest +30 s (cap 60)
            [16462] = [Combo(Extend(WarSurgingTempest, 30f, 60f), AtLevel(74, Gauge(WarBeast, 20)))],   // Mythril Tempest (+20 Beast: Mastering the Beast)
            [52] = [Gauge(WarBeast, 50), AtLevel(72, Status(1897, 30f))],   // Infuriate (+ Nascent Chaos)
            [38]    = [Status(86, 15f, 3), ExtendOnly(WarSurgingTempest, 10f, 60f)],   // Berserk (below Lv70)
            [7389]  = [Status(WarInnerRelease, 15f, 3), Status(2663, 15f), ExtendOnly(WarSurgingTempest, 10f, 60f),
                       AtLevel(90, Status(2624, 30f))],   // Inner Release (3 stk) + Inner Strength + Primal Rend Ready
            // Free under Inner Release (FreeUnder), spending a stack; Enhanced Infuriate cuts Infuriate's recast.
            [3549]  = [TankSpend([WarInnerRelease], AtLevel(96, new WarBurgeoningFuryEffect())), AtLevel(66, ReduceRecast(WarInfuriate, 5f))],   // Fell Cleave
            [3550]  = [TankSpend([WarInnerRelease], AtLevel(96, new WarBurgeoningFuryEffect())), AtLevel(66, ReduceRecast(WarInfuriate, 5f))],   // Decimate
            [16465] = [AtLevel(66, ReduceRecast(WarInfuriate, 5f))],   // Inner Chaos
            [16463] = [AtLevel(66, ReduceRecast(WarInfuriate, 5f))],   // Chaotic Cyclone
            [25753] = [EvenImmune(AtLevel(100, Status(3834, 20f)))],   // Primal Rend → Primal Ruination Ready
            [48]    = [TankStance(91)],                    // Defiance
            [32066] = [Remove(91)],                        // Release Defiance
            [3552]  = [AtLevel(84, Status(2681, 15f))],    // Equilibrium → HoT
            // mitigation:
            [43]    = [Status(409, 10f)],          // Holmgang
            [44]    = [Status(89, 15f, 100)],           // Vengeance
            [36923] = [new WarDamnationEffect()],  // Damnation
            [40]    = [Status(87, 10f)],           // Thrill of Battle
            [7388]  = [TargetStatus(1457, 30f), TargetStatus(2108, 15f), new WarEndDamnationEffect()],   // Shake It Off (+ Over Time)
            [3551]  = [Status(735, 6f, 400)],           // Raw Intuition
            [25751] = [Status(2678, 8f, 400), Status(2679, 4f), Status(2680, 20f)],   // Bloodwhetting + Stem the Flow + Stem the Tide
            [16464] = [Below(82, Status(1857, 6f, 400), TargetStatus(1858, 6f, 100)),
                       AtLevel(82, Status(1857, 8f, 400), TargetStatus(1858, 8f, 100), TargetStatus(2679, 4f), TargetStatus(2680, 20f))],   // Nascent Flash (+ Stem on the target: Enhanced Nascent Flash)
        },
        Clears = new()
        {
            [86] = [AnyWeaponskill()], [1897] = [ActionId(16465), ActionId(16463)],
            [2624] = [ActionId(25753)], [3834] = [ActionId(36925)], [3901] = [ActionId(36924)],
            // Shake It Off dispels Thrill of Battle, Vengeance (Damnation: its effect), Raw Intuition / Bloodwhetting.
            [87] = [ActionId(7388)], [89] = [ActionId(7388)], [735] = [ActionId(7388)], [2678] = [ActionId(7388)],
        },
        FreeUnder = new()
        {
            [3549] = WarInnerRelease, [3550] = WarInnerRelease,
        },
        CostGauges = new()
        {
            [22] = [WarBeast],
        },
    };
}

// A stack of Burgeoning Fury; the third becomes Wrathful, which turns Inner Release into Primal Wrath.
internal sealed class WarBurgeoningFuryEffect : IActionEffect
{
    private const ushort BurgeoningFury = 3833, Wrathful = 3901;
    private const float Seconds = 30f;
    private const int MaxStacks = 3;

    public void Apply(ActionContext ctx)
    {
        // The third stack is never shown: it becomes Wrathful.
        if (ctx.Caster.FindStatus(BurgeoningFury) is not { Stacks: >= MaxStacks - 1 })
        {
            new StatusEffect(BurgeoningFury, Seconds).Apply(ctx);
            return;
        }
        ctx.Caster.RemoveStatus(BurgeoningFury);
        ctx.Caster.AddStatusUnnamed(Wrathful, Seconds).ShownAsFrom(ctx.Caster);
    }
}

// Damnation, which leaves Primeval Impulse when it runs out or Shake It Off ends it.
internal sealed class WarDamnationEffect : IActionEffect
{
    internal const ushort Damnation = 3832;
    private const ushort PrimevalImpulse = 3900;
    private const float Seconds = 15f;
    private const int Regen = 300;

    public void Apply(ActionContext ctx)
    {
        new StatusEffect(Damnation, Seconds, 100).Apply(ctx);
        if (ctx.Caster.FindStatus(Damnation) is { } damnation) damnation.RanOut = () => Leave(ctx.Caster);
    }

    internal static void Leave(SimCharacter warrior)
    {
        var impulse = warrior.AddStatus(PrimevalImpulse, Seconds).ShownAsFrom(warrior);
        if (warrior is SimPlayer player) PeriodicTicks.Regen(player, player, impulse, Regen);
    }
}

internal sealed class WarEndDamnationEffect : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.Caster.HasStatus(WarDamnationEffect.Damnation)) return;
        ctx.Caster.RemoveStatus(WarDamnationEffect.Damnation);
        if (ctx.CasterIsPlayer) HostReport.OwnStatusesCleared([WarDamnationEffect.Damnation]);
        WarDamnationEffect.Leave(ctx.Caster);
    }
}
