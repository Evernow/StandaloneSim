using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a player action does client-side, standing in for the firewalled server response.
// Composable: leaf effects (Gauge / Status) do the work; wrappers (Combo / Random) gate
// them. Authored via the factory helpers in JobActions (Gauge(...), Status(...), etc.).
internal interface IActionEffect
{
    void Apply(ActionContext ctx);
}

// Per-dispatch state an effect may need. The caster is the local player for a real press, or
// a bot for its limit break (SimPartyNpc.CastLimitBreak).
internal sealed class ActionContext(uint actionId, ulong targetId, SimCharacter caster, Random rng)
{
    public ulong TargetId { get; } = targetId;
    public uint ActionId { get; } = actionId;
    public SimCharacter Caster { get; } = caster;
    // The job gauge and combo state are the local player's alone.
    public bool CasterIsPlayer => Caster is SimPlayer;
    public Random Rng { get; } = rng;
}

// Leaf: add an amount to a job gauge (ResourceGauge.Add clamps to [0, Max]).
internal sealed unsafe class GaugeEffect(ResourceGauge gauge, int amount) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) gauge.Add(edit.Gauge, amount);
    }
}

// Leaf: set a job gauge to an absolute value, clamped like Add.
internal sealed unsafe class SetGaugeEffect(ResourceGauge gauge, int value) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) gauge.Add(edit.Gauge, value - gauge.Read(edit.Gauge));
    }
}

// Leaf: grant a status to the player for `duration` seconds; statusParam: see SimCharacter.AddStatus.
internal sealed class StatusEffect(ushort statusId, float duration, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        var status = ctx.Caster.AddStatus(statusId, duration, statusParam);
        if (ctx.Caster is ISimPartyMember member) HostReport.RoleStatus([member.Role], statusId, duration, status.StatusParam);
    }
}

// A peer runs no scenario logic: the host decides who lives, from the statuses on its own copy
// of each character. Only the statuses the host acts on (mitigation, knockback immunity) and
// Sprint, which every other client shows, are sent, with what a scenario reacts to: a provoke,
// an enemy's first hit, a cleanse.
internal static class HostReport
{
    public static bool IsReported(ushort statusId)
        => Mitigation.ByStatusId.ContainsKey(statusId) || KnockbackImmunity.IsImmunity(statusId) || statusId == JobActions.SprintStatus;

    public static void RoleStatus(IReadOnlyList<PartyRole> roles, ushort statusId, float duration, int stacks)
    {
        if (IsReported(statusId))
            Plugin.Multiplayer?.ReportAppliedRoleStatus(roles, statusId, duration, (ushort)stacks);
    }

    // True when a host now owns the cleanse.
    public static bool Dispelled(PartyRole role) => Plugin.Multiplayer?.ReportDispelled(role) ?? false;

    public static void Provoked(IReadOnlyList<SimEnemy> enemies) => Plugin.Multiplayer?.ReportProvokedEnemies(enemies);

    public static void Attacked(SimEnemy enemy) => Plugin.Multiplayer?.ReportAttackedEnemy(enemy);

    // What the player's own press took off them (Shake It Off's dispel), which the host's copy
    // would otherwise keep counting.
    public static void OwnStatusesCleared(IReadOnlyList<ushort> statusIds)
    {
        var mitigation = statusIds.Where(Mitigation.ByStatusId.ContainsKey).ToList();
        if (mitigation.Count > 0) Plugin.Multiplayer?.ReportClearedOwnStatuses(mitigation);
    }
}

// Leaf: remove the first dispellable status (Status sheet CanDispel) from each friendly recipient.
// The status is picked at the press and comes off 1.11s later, as the game's does. On a peer the
// host's copy, which holds the statuses, does both.
internal sealed class DispelEffect : IActionEffect
{
    private const float Delay = 1.11f;

    public void Apply(ActionContext ctx)
    {
        foreach (var member in ActionTargets.Friendly(ctx))
            if (member is not ISimPartyMember slot || !HostReport.Dispelled(slot.Role))
                Dispel(member);
    }

    public static void Dispel(SimCharacter member)
    {
        if (member.ActiveStatuses.FirstOrDefault(s => Natives.Data.Status(s.StatusId) is { CanDispel: true }) is not { } status) return;
        void Remove() => member.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
        if (Plugin.Game is { } game) game.Events.Add(Delay, Remove);
        else Remove();
    }
}

// Leaf: the enemy the action hits turns on the caster if it's provokable, and hears who provoked it
// (SimEnemy.Provoked).
internal sealed class ProvokeEffect : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        var enemies = ActionTargets.Hostile(ctx);
        foreach (var enemy in enemies) enemy.Provoke(ctx.Caster);
        HostReport.Provoked(enemies);
    }
}

// Leaf: grant a status to the action's friendly recipients (see ActionTargets).
internal sealed class TargetStatusEffect(ushort statusId, float duration, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        var roles = new List<PartyRole>();
        ushort param = 0;
        foreach (var member in ActionTargets.Friendly(ctx))
        {
            param = member.AddStatus(statusId, duration, statusParam).StatusParam;
            if (member is ISimPartyMember slot) roles.Add(slot.Role);
        }
        HostReport.RoleStatus(roles, statusId, duration, param);
    }
}

// When a staggered status lands: on the caster OnCaster seconds after the action, then on each other
// recipient EachNext seconds after the one before, in party order unless Shuffled.
public readonly record struct StatusLanding(float OnCaster, float EachNext, bool Shuffled = false);

// Leaf: a tank LB3's status, on the friendly recipients at the press unless the zone staggers it
// (IZone.TankLimitBreakLanding).
internal sealed class LimitBreakStatusEffect(ushort statusId, float duration) : IActionEffect
{
    private readonly TargetStatusEffect atThePress = new(statusId, duration);

    public void Apply(ActionContext ctx)
    {
        if (Plugin.Game is not { Zone.TankLimitBreakLanding: { } landing } game)
        {
            atThePress.Apply(ctx);
            return;
        }
        var members = ActionTargets.Friendly(ctx)
            .OrderBy(m => !ReferenceEquals(m, ctx.Caster))
            .ThenBy(_ => landing.Shuffled ? ctx.Rng.Next() : 0)
            .ToList();
        for (var k = 0; k < members.Count; k++)
        {
            var member = members[k];
            game.Events.Add(landing.OnCaster + landing.EachNext * k, () =>
            {
                if (!member.IsAlive()) return;
                member.AddStatus(statusId, duration);
                if (member is ISimPartyMember slot) HostReport.RoleStatus([slot.Role], statusId, duration, 0);
            });
        }
    }
}

// Leaf: debuff the enemies the action hits (Reprisal).
internal sealed class EnemyStatusEffect(ushort statusId, float duration, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        var enemies = ActionTargets.Hostile(ctx);
        ushort param = 0;
        foreach (var enemy in enemies)
            param = enemy.AddStatus(statusId, duration, statusParam).StatusParam;
        // The host takes only mitigation from a peer; a damage over time stays on the peer's screen.
        if (Mitigation.ByStatusId.ContainsKey(statusId)) Plugin.Multiplayer?.ReportAppliedEnemyStatus(enemies, statusId, duration, param);
    }
}

// Wrapper: apply the inner effects only when the action lands as a valid combo continuation.
internal sealed class ComboEffect(IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer || !PlayerCombo.IsActiveContinuation(ctx.ActionId)) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effects only once the player's level reaches the action they unlock. A
// trait's Ready status granted below it would turn a button into an action the player can't use yet.
internal sealed class UnlocksEffect(uint actionId, IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer && Plugin.ObjectTable.LocalPlayer?.Level < Natives.Data.Action(actionId)?.ClassJobLevel) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effects with `chance` probability (procs, e.g. DNC feathers).
internal sealed class RandomEffect(float chance, IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.Rng.NextSingle() >= chance) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}
