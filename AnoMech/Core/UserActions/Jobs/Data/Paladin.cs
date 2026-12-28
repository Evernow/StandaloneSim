using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort PldDivineMight = 2673, PldRequiescat = 1368;

    private static JobTable Paladin() => new(JobId.Paladin)
    {
        Actions = new()
        {
            [9]     = [EndConfiteor], [7381] = [EndConfiteor],          // Fast Blade / Total Eclipse
            [15]    = [Combo(AtLevel(58, TankMp(1000))), EndConfiteor],               // Riot Blade → MP (Chivalry)
            [20]    = [Status(76, 20f), Status(3847, 30f)],      // Fight or Flight → dmg buff + Goring Blade Ready
            [3539]  = [Combo(AtLevel(76, Status(1902, 30f)), AtLevel(64, Status(PldDivineMight, 30f))), EndConfiteor],   // Royal Authority → Atonement Ready (Sword Oath) + Divine Might
            [16457] = [Combo(AtLevel(72, Status(PldDivineMight, 30f), TankMp(1000))), EndConfiteor],   // Prominence → Divine Might + MP (Enhanced Prominence)
            [29]    = [AtLevel(58, TankMp(500))],                       // Spirits Within → MP (Chivalry)
            [25747] = [TankMp(500)],                                    // Expiacion → MP
            [7383]  = [EvenImmune(Status(PldRequiescat, 30f, 4), AtLevel(80, Status(3019, 30f)))],   // Requiescat (4 stk) + Confiteor Ready (Enhanced Requiescat)
            [36921] = [EvenImmune(Status(PldRequiescat, 30f, 4), Status(3019, 30f))],                 // Imperator (Lv96 upgrade)
            // Divine Might first, else a Requiescat stack.
            [7384]  = [TankSpend([PldDivineMight, PldRequiescat])],    // Holy Spirit
            [16458] = [TankSpend([PldDivineMight, PldRequiescat])],    // Holy Circle
            [16460] = [EvenImmune(Status(3827, 30f)), TankMp(400)],                 // Atonement → Supplication Ready + MP
            [36918] = [EvenImmune(Status(3828, 30f)), TankMp(400)],                 // Supplication → Sepulchre Ready + MP
            [36919] = [TankMp(400)],                                    // Sepulchre → MP
            // Confiteor route (Lv90): step drives the Confiteor→Blade of Faith→Truth→Valor button swap.
            [16459] = [EvenImmune(AtLevel(90, Gauge(PldConfiteorStep, 1)))],        // Confiteor → step 1 (Blade of Faith)
            [25748] = [EvenImmune(Gauge(PldConfiteorStep, 1))],                     // Blade of Faith → step 2 (Blade of Truth)
            [25749] = [EvenImmune(Gauge(PldConfiteorStep, 1))],                     // Blade of Truth → step 3 (Blade of Valor)
            [25750] = [EvenImmune(AtLevel(100, Status(3831, 30f))), Gauge(PldConfiteorStep, -3)],   // Blade of Valor → Blade of Honor Ready (Lv100) + ends route
            [23]    = [EnemyStatus(248, 15f)],                          // Circle of Scorn → DoT
            [28]    = [TankStance(79)],                                 // Iron Will
            [32065] = [Remove(79)],                                     // Release Iron Will
            [27]    = [Status(80, 12f, 20), TargetStatus(81, 12f)],         // Cover → Cover + Covered on the target
            // mitigation:
            [30]    = [Status(82, 10f)],                         // Hallowed Ground
            [17]    = [Status(74, 15f)],                         // Sentinel
            [36920] = [Status(3829, 15f), Status(3830, 15f)],    // Guardian → Guardian + Guardian's Will
            [22]    = [Status(77, 10f)],                         // Bulwark
            [3540]  = [TargetStatus(1362, 30f)],                 // Divine Veil
            [7382]  = [Below(82, TargetStatus(1174, 6f)),
                       AtLevel(82, TargetStatus(1174, 8f), TargetStatus(2675, 4f), TargetStatus(2676, 12f))],   // Intervention (+ Knight's Resolve/Benediction on the target)
            [7385]  = [Status(1175, 18f, 0x1444)],                       // Passage of Arms (ends on action/move: PaladinStateHandler)
            [3542]  = [Below(74, Status(1856, 4f)), AtLevel(74, Status(1856, 6f))],   // Sheltron (Enhanced Sheltron)
            [25746] = [Status(2674, 8f), Status(2675, 4f), Status(2676, 12f)],   // Holy Sheltron → Holy Sheltron + Knight's Resolve + Knight's Benediction
        },
        Clears = new()
        {
            [3847] = [ActionId(3538)], [1902] = [ActionId(16460)],
            [3827] = [ActionId(36918)], [3828] = [ActionId(36919)], [3019] = [ActionId(16459)], [3831] = [ActionId(36922)],
            [PldRequiescat] = [ActionId(3541), ActionId(16459), ActionId(25748), ActionId(25749), ActionId(25750)],   // Clemency / Confiteor / Blades
        },
        CostGauges = new()
        {
            [41] = [PldOath],   // Sheltron / Holy Sheltron / Intervention / Cover
        },
        TimedGauges =
        [
            new(JobId.Paladin, PldConfiteorStep, 30f, decay: true, writeTimer: (jgm, v) => jgm->Paladin.ConfiteorComboTimer = (ushort)v, readTimer: jgm => jgm->Paladin.ConfiteorComboTimer),   // Confiteor route
        ],
        AutoAttack = [Gauge(PldOath, 5)],   // Oath Mastery
        StartingResources = [SetGauge(PldOath, 100)],
    };

    // A basic combo step leaves the Confiteor route, as Gunbreaker's leaves its own.
    private static IActionEffect EndConfiteor => SetGauge(PldConfiteorStep, 0);

    // Shared by the tank tables.
    private static IActionEffect TankMp(int amount) => new TankMpEffect(amount);
    private static IActionEffect TankStance(ushort statusId) => new TankStanceEffect(statusId);
    private static IActionEffect TankSpend(ushort[] statusIds, params IActionEffect[] then) => new TankSpendEffect(statusIds, then);
}

// MP the action itself restores, on top of the regen tick.
internal sealed class TankMpEffect(int amount) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer) ManaHandler.Add(ctx.Caster, amount);
    }
}

// A tank stance: permanent until released; "Effect ends upon reuse".
internal sealed class TankStanceEffect(ushort statusId) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.Caster.HasStatus(statusId)) ctx.Caster.RemoveStatus(statusId);
        else new StatusEffect(statusId, 0f).Apply(ctx);
    }
}

// One stack of the first of these the caster holds is spent, then `then` applies; nothing when none is
// held. Runs after the clears, so it sees what the press found (a free spender's last stack).
internal sealed class TankSpendEffect(ushort[] statusIds, IActionEffect[] then) : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    public void Apply(ActionContext ctx)
    {
        foreach (var statusId in statusIds)
        {
            if (!ctx.Caster.HasStatus(statusId)) continue;
            ctx.Caster.RemoveStatus(statusId, stacks: 1);
            ctx.Run(then);
            return;
        }
    }
}
