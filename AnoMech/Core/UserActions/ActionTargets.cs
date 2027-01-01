using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Game;

namespace AnoMech.Core.UserActions;

// Who a player action lands on, read from the Action sheet. The sheet does not say which side an
// action affects (Reprisal and Heart of Light differ only in radius), so the caller picks Friendly or
// Hostile.
internal static class ActionTargets
{
    public static IReadOnlyList<SimCharacter> Friendly(ActionContext ctx)
    {
        if (Plugin.Game is not { } game || !TryGetAction(ctx.ActionId, out var action)) return [];
        var members = game.World.Party.ActiveMembers();
        switch (action.CastType)
        {
            case CastType.SingleTarget:
                var target = members.FirstOrDefault(m => (ulong)m.GameObjectId == ctx.TargetId);
                if (target != null && !ReferenceEquals(target, ctx.Caster) && action.CanTargetParty) return [target];
                return action.CanTargetSelf ? [ctx.Caster] : [];
            case CastType.Circle:
                // Cure III and Deployment Tactics go around the one they are aimed at.
                var aimed = action.CanTargetParty ? members.FirstOrDefault(m => (ulong)m.GameObjectId == ctx.TargetId) : null;
                return members.Where(m => InRange(ctx.At?.Position ?? (aimed ?? ctx.AreaCentre).Position, m, action.EffectRange)).ToList();
            default:
                Plugin.Log.Warning($"ActionTargets: action {ctx.ActionId} has unsupported CastType {action.CastType}; applied to the caster only");
                return [ctx.Caster];
        }
    }

    public static IReadOnlyList<SimEnemy> Hostile(ActionContext ctx) => Hostile(ctx.Caster, ctx.ActionId, ctx.TargetId);

    // The enemies hit, the target first, the rest by distance: the single target; a circle on the enemy it
    // is aimed at, else on the caster; a cone or line from the caster toward the target. A ground spot's
    // hits are its ticks', never the press's. The target the client let the action at is hit whatever the
    // sim thinks of it. closesIn: a pet's rush reaches its target wherever it stood when it was sent.
    // at: a circle that goes off somewhere else.
    public static IReadOnlyList<SimEnemy> Hostile(SimCharacter caster, uint actionId, ulong targetId, bool closesIn = false, Placement? at = null)
    {
        if (Plugin.Game is not { } game) return [];
        var enemies = game.World.Children.OfType<SimEnemy>().Where(e => e.IsActive).ToList();
        var main = enemies.FirstOrDefault(e => (ulong)e.GameObjectId == targetId);
        if (!TryGetAction(actionId, out var action) || action.CastType == CastType.SingleTarget || AutoAttackHandler.IsAutoAttack(actionId))
            return main is null ? [] : [main];
        var circle = action.CastType is CastType.Circle or CastType.Circle2;
        // A press around the player names whoever they have targeted all the same.
        if (circle && !action.CanTargetHostile) main = null;
        var cone = action.CastType is CastType.Cone or CastType.Cone2;
        var from = at is { } place ? place : main is null ? caster.Placement() : circle ? main.Placement() : caster.Placement().Face(main.Position);
        var shape = new AoeQuery(actionId, from, size: cone ? ConeHalfAngle(action.EffectRange) : null, casterHitboxRadius: caster.HitboxRadius);
        var hits = enemies.Where(e => (ReferenceEquals(e, main) || Hittable(e)) && shape.SignedDistance(e.Position) is { } d && d <= e.HitboxRadius).ToList();
        if (main is not null && (circle || closesIn) && !hits.Contains(main)) hits.Add(main);
        return hits.OrderBy(e => !ReferenceEquals(e, main)).ThenBy(e => (e.Position - caster.Position).LengthSquared()).ToList();
    }

    // The client can only list what CharacterManager holds. Whether an enemy can be hit is what the client
    // shows: a multiplayer guest runs no scenario to know it from.
    public static bool Hittable(SimCharacter who)
        => who.IsActive && (who is not SimEnemy enemy || IsTargetable(enemy)) && Natives.BattleCharas.IsInCharacterManager(who.EntityId);

    private const byte TargetableBits = 0x3;

    private static bool IsTargetable(SimEnemy enemy) => ((enemy.Proxy?.TargetableStatus ?? 0) & TargetableBits) == TargetableBits;

    // No sheet holds a player's cone: over 12,000 hits and misses, the 12-yalm ones are 90 degrees wide
    // and the 8- and 15-yalm ones 120.
    private static float ConeHalfAngle(byte range) => range == 12 ? MathF.PI / 4f : MathF.PI / 3f;

    private static bool TryGetAction(uint actionId, [NotNullWhen(true)] out ActionRow? action)
        => (action = Natives.Data.Action(actionId)) != null;

    // An AoE reaches a target whose hitbox edge is inside it, not just its centre.
    private static bool InRange(Vector3 centre, SimCharacter target, float range)
    {
        var dx = target.Position.X - centre.X;
        var dz = target.Position.Z - centre.Z;
        var reach = range + target.HitboxRadius;
        return dx * dx + dz * dz <= reach * reach;
    }
}
