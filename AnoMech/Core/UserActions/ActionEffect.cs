using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;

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
    // Where an area the action's row gives is centred: the caster, or the pet a job's order sends.
    public SimCharacter AreaCentre { get; init; } = caster;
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
        var status = ctx.Caster.AddStatus(statusId, duration, statusParam).ShownAsFrom(ctx.Caster);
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
            param = member.AddStatus(statusId, duration, statusParam).ShownAsFrom(ctx.Caster).StatusParam;
            if (member is ISimPartyMember slot) roles.Add(slot.Role);
        }
        HostReport.RoleStatus(roles, statusId, duration, param);
    }
}

// Wrapper: an order its pet carries out. The inner effects land when the owner's pet plays
// `petActionId` (PartyPets.WhenActs), in that action's ActionEffect, its area around the pet; at once
// around the owner where no pet here acts (a multiplayer peer).
internal sealed class PetActionEffect(uint petActionId, IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        void Land(SimCharacter centre)
        {
            var landed = new ActionContext(petActionId, ctx.TargetId, ctx.Caster, ctx.Rng) { AreaCentre = centre };
            foreach (var effect in inner) effect.Apply(landed);
        }
        if (Plugin.Game?.World.Party.Pets.WhenActs(ctx.Caster, petActionId, Land) != true) Land(ctx.Caster);
    }
}

// A fairy order's status on the members around the fairy, shown from the Scholar: Eos's action and
// status, or Seraph's while she is out; nothing with no fairy.
internal sealed class FairyOrderEffect(uint eosAction, ushort eosStatus, uint seraphAction, ushort seraphStatus, float duration) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (FairyOf(ctx.Caster) is not { } fairy) return;
        var seraph = fairy == PetKind.Seraph;
        new PetActionEffect(seraph ? seraphAction : eosAction, [new TargetStatusEffect(seraph ? seraphStatus : eosStatus, duration)]).Apply(ctx);
    }

    // The player's as their client holds it (PetInfo); anyone else's as the sim has it out.
    private static PetKind? FairyOf(SimCharacter caster)
    {
        if (caster is SimPlayer)
            return Natives.PlayerActionState.PetRow switch
            {
                var row when row == PetIdentities.Of(PetKind.Eos).Row => PetKind.Eos,
                var row when row == PetIdentities.Of(PetKind.Seraph).Row => PetKind.Seraph,
                _ => null,
            };
        return Plugin.Game?.World.Party.Pets.KindOf(caster) is var kind and (PetKind.Eos or PetKind.Seraph) ? kind : null;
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
                member.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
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
        foreach (var enemy in ActionTargets.Hostile(ctx))
            enemy.AddStatus(statusId, duration, statusParam).ShownAsFrom(ctx.Caster);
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
        if (ctx.CasterIsPlayer && Natives.PlayerActionState.Level < Natives.Data.Action(actionId)?.ClassJobLevel) return;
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

// Wrapper: apply the inner effects only from `level` on (a trait's level), or only below it. A bot
// counts as level 100, as its presses always have.
internal sealed class LevelEffect(int level, bool from, IActionEffect[] inner) : IActionEffect
{
    public const int BotLevel = 100;

    public void Apply(ActionContext ctx)
    {
        var casterLevel = ctx.CasterIsPlayer ? Natives.PlayerActionState.Level : BotLevel;
        if (casterLevel >= level != from) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Leaf: lengthen a status on the caster by `seconds`, to at most `cap`; grant it for `seconds` when absent
// unless `extendOnly` (Inner Release's Surging Tempest).
internal sealed class ExtendStatusEffect(ushort statusId, float seconds, float cap, bool extendOnly = false) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.Caster.FindStatus(statusId) is { } status)
        {
            // A stacking status keeps its stacks: AddStatus adds the param to them.
            var param = SimStatus.IsStacking(statusId) ? (ushort)0 : status.StatusParam;
            ctx.Caster.AddStatus(statusId, MathF.Min(status.RemainingTime + seconds, cap), param).ShownAsFrom(ctx.Caster);
        }
        else if (!extendOnly) ctx.Caster.AddStatus(statusId, MathF.Min(seconds, cap)).ShownAsFrom(ctx.Caster);
    }
}

// Leaf: take a status off the caster (a stance released).
internal sealed class RemoveStatusEffect(ushort statusId) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.Caster.RemoveStatus(statusId);
}

// Leaf: run another action's recast on by `seconds`, as the server's recast reductions do.
internal sealed class ReduceRecastEffect(uint actionId, float seconds) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        var state = Natives.PlayerActionState;
        state.AdvanceRecast(state.RecastGroup(actionId), seconds);
    }
}
