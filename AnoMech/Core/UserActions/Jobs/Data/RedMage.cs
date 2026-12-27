using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort RdmVerfireReady = 1234, RdmVerstoneReady = 1235;

    private static JobTable RedMage() => new(JobId.RedMage)
    {
        Actions = new()
        {
            // Mana is an "Additional Effect", never combo-gated.
            [37004] = [RdmMana(2, 2)],   // Jolt III
            [7524]  = [RdmMana(2, 2)],   // Jolt II (below level 84)
            [7503]  = [RdmMana(2, 2)],   // Jolt (below level 62)
            [7509]  = [RdmMana(3, 3)],   // Scatter (below level 66)
            [37006] = [RdmMana(3, 3)],   // Grand Impact
            [16526] = [RdmMana(3, 3)],   // Impact
            [7511]  = [RdmMana(5, 0)],   // Verstone
            [7510]  = [RdmMana(0, 5)],   // Verfire
            [25856] = [new RdmAcceleratedProcEffect(RdmVerstoneReady), RdmMana(6, 0)],   // Veraero III
            [25855] = [new RdmAcceleratedProcEffect(RdmVerfireReady), RdmMana(0, 6)],    // Verthunder III
            [7507]  = [AtLevel(30, new RdmAcceleratedProcEffect(RdmVerstoneReady)), RdmMana(6, 0)],   // Veraero, below level 82
            [7505]  = [AtLevel(26, new RdmAcceleratedProcEffect(RdmVerfireReady)), RdmMana(0, 6)],    // Verthunder, below level 82
            [16525] = [RdmMana(7, 0)],   // Veraero II
            [16524] = [RdmMana(0, 7)],   // Verthunder II
            // The finishers' MP is cost type 78 (beside the 3 Mana Stacks).
            [7526]  = [new RdmFinisherProcEffect(RdmVerstoneReady, white: true), RdmMana(11, 0), Gauge(RdmManaStacks, -3), ExtraMpCost()],   // Verholy
            [7525]  = [new RdmFinisherProcEffect(RdmVerfireReady, white: false), RdmMana(0, 11), Gauge(RdmManaStacks, -3), ExtraMpCost()],  // Verflare
            [16530] = [RdmMana(4, 4)],   // Scorch
            [25858] = [RdmMana(4, 4)],   // Resolution
            [7518]  = [Status(1238, 20f), Unlocks(37006, Status(3877, 30f))],  // Acceleration + Grand Impact Ready
            [7520]  = [Status(1239, 20f), new OthersStatusEffect(1297, 20f), Unlocks(37005, Status(3876, 30f))],  // Embolden: self 1239, party 1297 + Thorned Flourish
            [7521]  = [Status(1971, 30f), Status(3875, 30f, 3), Unlocks(37007, Status(3878, 30f))], // Manafication → range + Magicked Swordplay (3 stk) + Prefulgence Ready
            [25857] = [TargetStatus(2707, 10f)],   // Magick Barrier (self + party within 30 y)
            // Enchanted melee each grant 1 Mana Stack (at 3, Verthunder/Veraero → Verflare/Verholy); Enchanted Reprise none:
            [7527] = [Gauge(RdmManaStacks, 1)], [7528] = [Gauge(RdmManaStacks, 1)], [7529] = [Gauge(RdmManaStacks, 1)], // Enchanted Riposte/Zwerchhau/Redoublement
            [45960] = [Gauge(RdmManaStacks, 1)], [45961] = [Gauge(RdmManaStacks, 1)], [45962] = [Gauge(RdmManaStacks, 1)], // the same under Manafication
            [7530] = [Gauge(RdmManaStacks, 1)], [37002] = [Gauge(RdmManaStacks, 1)], [37003] = [Gauge(RdmManaStacks, 1)], // Enchanted Moulinet/Deux/Trois
        },
        Clears = new()
        {
            // Acceleration on Verthunder/Veraero (I/III): RdmAcceleratedProcEffect, which reads it for the proc.
            [1234] = [ActionId(7510)], [1235] = [ActionId(7511)], [1238] = [ActionId(16526), ActionId(7509)],
            [3877] = [ActionId(37006)], [3876] = [ActionId(37005)], [3878] = [ActionId(37007)],
            [3875] = [ActionId(7527), ActionId(7528), ActionId(7529), ActionId(45960), ActionId(45961), ActionId(45962), ActionId(7530), ActionId(37002), ActionId(37003)],  // Magicked Swordplay: enchanted melee
        },
        FreeUnder = new()
        {
            // Enchanted melee under Magicked Swordplay, which spends a stack instead of the mana:
            [7527] = 3875, [7528] = 3875, [7529] = 3875, [45960] = 3875, [45961] = 3875, [45962] = 3875,
            [7530] = 3875, [37002] = 3875, [37003] = 3875,
        },
        CostGauges = new()
        {
            [43] = [RdmWhite, RdmBlack],   // RDM: N of each colour
        },
    };

    private static IActionEffect RdmMana(int white, int black) => new RdmManaEffect(white, black);
}

// Leaf: White and Black Mana gains. More than 30 apart (before the gain), the lower colour gains half,
// rounded down (rounding and the boundary UNVERIFIED).
internal sealed unsafe class RdmManaEffect(int white, int black) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        ref var g = ref edit.Gauge->RedMage;
        int w = g.WhiteMana, b = g.BlackMana, addWhite = white, addBlack = black;
        if (w - b > 30) addBlack /= 2;
        else if (b - w > 30) addWhite /= 2;
        g.WhiteMana = (byte)Math.Min(w + addWhite, 100);
        g.BlackMana = (byte)Math.Min(b + addBlack, 100);
    }
}

// Leaf: Verthunder/Veraero's proc, 50%, or certain when Acceleration made the cast instant, which it spends.
internal sealed class RdmAcceleratedProcEffect(ushort proc) : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    private const ushort Acceleration = 1238;

    public void Apply(ActionContext ctx)
    {
        var accelerated = ctx.Caster.HasStatus(Acceleration);
        if (accelerated) ctx.Caster.RemoveStatus(Acceleration);
        if (ctx.Reached < HitNeed.Bite) return;
        if (accelerated || ctx.Rng.NextSingle() < 0.5f) ctx.Caster.AddStatus(proc, 30f).ShownAsFrom(ctx.Caster);
    }
}

// Leaf: Verflare/Verholy's proc, 20%, or certain when the other colour is the higher before the finisher's gain.
internal sealed unsafe class RdmFinisherProcEffect(ushort proc, bool white) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        var gauge = JobGaugeEdit.Peek();
        if (gauge == null) return;
        int own = white ? gauge->RedMage.WhiteMana : gauge->RedMage.BlackMana;
        int other = white ? gauge->RedMage.BlackMana : gauge->RedMage.WhiteMana;
        if (other > own || ctx.Rng.NextSingle() < 0.2f) ctx.Caster.AddStatus(proc, 30f).ShownAsFrom(ctx.Caster);
    }
}

// Leaf: grant a status to the action's friendly recipients other than the caster (Embolden's party half).
internal sealed class OthersStatusEffect(ushort statusId, float duration) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        foreach (var member in ActionTargets.Friendly(ctx).Where(m => !ReferenceEquals(m, ctx.Caster)))
            member.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
    }
}
