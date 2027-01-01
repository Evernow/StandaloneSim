using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.EnemyActions;

// Applied to `hits`: those the area caught, after AreaSpec.AdjustTargets, narrowed by any On(...)
// wrapping the effect. Effects run in list order: one listed after a Damage sees who that damage killed.
// This model is very rough approximation on what could be happening on server,
// and is candidate for rework should we want to extend this further.
public interface IEnemyActionEffect
{
    void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits);
}

// Authoring helpers: `using static AnoMech.Core.EnemyActions.EnemyActionEffects;`.
public static class EnemyActionEffects
{
    public static IEnemyActionEffect Damage(Severity? severity = null, Distribution? split = null)
        => Damage(VulnSpec.None, severity, split);

    public static IEnemyActionEffect Damage(VulnSpec vulns, Severity? severity = null, Distribution? split = null)
        => new DamageEffect(vulns, severity ?? Severity.Normal, split ?? Distribution.Each);

    public static VulnSpec VulnerableTo(ushort statusId, float? requiredMitigation = null, int minStacks = 1)
        => VulnSpec.None.VulnerableTo(statusId, requiredMitigation, minStacks);

    public static VulnSpec ProtectedBy(ushort statusId) => VulnSpec.None.ProtectedBy(statusId);

    // Survivors only. atImpact as EnemyActionContext.AddStatus: retail does this for some
    // statuses (Damage Down, Sleep, Confused, HP Penalty, long resistance downs) and not others
    // (vulns, Ruin, Doom, stuns, short resistance downs). It's chosen per status within an action;
    // neither the packet nor any sheet column tells them apart, so read it off a replay. A character
    // outside the party always gets it at impact. statusParam: the status's param where it isn't a
    // stack count (a transformation's row). amplitude: the status's signed amplitude in percent, sent
    // only as its low byte in the gain entry and not applied by the sim: a vuln's extra damage taken
    // (+3000 is ×31), Damage Down's change to damage dealt (-90 is ×0.1). Fixed per fight and
    // status, sometimes per action; resistance downs don't map to a multiplier the same way.
    // inActionEffect: retail lists the gain in the ActionEffect, or (false) announces it with a
    // separate GainEffect when it shows. Read which off a replay.
    public static IEnemyActionEffect ApplyStatus(ushort statusId, float duration, bool atImpact = false, ushort? statusParam = null,
        int amplitude = 0, bool inActionEffect = true)
        => new ApplyStatusEffect(statusId, duration, atImpact, statusParam, amplitude, inActionEffect);

    // A damage over time's amplitude, which retail works out per target. A byte retail never sends,
    // so a replay comparison can tell it apart.
    public const int DamageOverTimeAmplitude = 1;

    // Survivors only. atImpact: taken off with the EffectResult at TimingSpec.ImpactDelay instead of
    // with the ActionEffect; read which off a replay. A character outside the party always loses it
    // at impact.
    // inActionEffect: retail lists the loss in the ActionEffect, or (false) takes the status off
    // with a separate LoseEffect. Read which off a replay. No difference in play; it's there only so
    // the sim sends what retail sends.
    public static IEnemyActionEffect RemoveStatus(ushort statusId, bool atImpact = false, bool inActionEffect = true)
        => new RemoveStatusEffect(statusId, atImpact, inActionEffect);

    // The caster's ModelState / AnimationState slot, changed at impact.
    public static IEnemyActionEffect SetCasterModelState(byte state)
        => new CasterStateEffect(ActionEffectEntry.ModelState(state), caster => caster.ActorControl.SetModelState(state));

    public static IEnemyActionEffect SetCasterAnimationState(byte slot, byte value)
        => new CasterStateEffect(ActionEffectEntry.AnimationState(slot, value), caster => caster.ActorControl.SetAnimationState(slot, value));

    // An all-zero entry retail puts first on the first target's list on most UCOB and TEA casts.
    // Meaning unknown, followed by nothing; there only so the sim sends what retail sends.
    public static IEnemyActionEffect Unknown3D() => new Unknown3DEffect();

    // One more stack of the family's `times` status, or the death (or the family's Doom) it
    // completes. Survivors only.
    public static IEnemyActionEffect ApplyRuin(RuinSpec ruin, int times, float duration)
        => new ApplyRuinEffect(ruin, ruin.StatusId(times), times, duration);

    // Away from the caster, by a Knockback sheet row. Survivors only.
    // `knockbackDelay` is from resolve and used only for bots and NPCs; null = TimingSpec.ImpactDelay.
    // ignoresKbi: false only where retail lets knockback immunity stop it and a strat relies on that.
    // immunityWithPing: retail lets it, but only a player with a simulated ping is given that.
    public static IEnemyActionEffect Knockback(uint knockbackId, float? knockbackDelay = null, bool ignoresKbi = true, bool immunityWithPing = false)
        => new KnockbackEffect((_, _) => Natives.Data.Knockback(knockbackId) is { } kb ? (kb.Distance, kb.Speed) : null, knockbackDelay, ignoresKbi, knockbackId, immunityWithPing);

    // A scripted push away from the caster, which no Knockback row describes. Survivors only.
    // `pushDelay` and `ignoresKbi` as Knockback's.
    public static IEnemyActionEffect Push(float distance, float speed, float? pushDelay = null, bool ignoresKbi = true)
        => new KnockbackEffect((_, _) => (distance, speed), pushDelay, ignoresKbi);


    // A Knockback row's push, for whoever `pushes` lets through (read at resolve).
    public static IEnemyActionEffect Knockback(uint knockbackId, Func<EnemyActionContext, SimCharacter, bool> pushes, float? knockbackDelay = null, bool ignoresKbi = true)
        => new KnockbackEffect((ctx, target) => pushes(ctx, target) && Natives.Data.Knockback(knockbackId) is { } kb ? (kb.Distance, kb.Speed) : null,
            knockbackDelay, ignoresKbi, knockbackId);

    // A scripted push away from the caster, as far as `distance` says for each target (read at
    // resolve; null = not pushed). Survivors only.
    public static IEnemyActionEffect Push(Func<EnemyActionContext, SimCharacter, float?> distance, float speed, float? pushDelay = null, bool ignoresKbi = true)
        => new KnockbackEffect((ctx, target) => distance(ctx, target) is { } d ? (d, speed) : null, pushDelay, ignoresKbi);

    // `onFail` (a kill when none given) applied to those facing wrong: with `lookAway`, whoever has the
    // origin in their front 90° arc; without, whoever has it in their back 90° arc. The rest dodge.
    public static IEnemyActionEffect Gaze(bool lookAway, params IEnemyActionEffect[] onFail)
        => new GazeEffect(lookAway, onFail.Length > 0 ? onFail : [Damage(Severity.Lethal)]);

    // Survivors die at TimingSpec.ImpactDelay with no damage, whatever their mitigation (UCOB and
    // DSR Twister on whoever walks in): not a Damage severity, since retail sends no hit.
    public static IEnemyActionEffect Instakill() => new InstakillEffect();

    // The caster dies by this action (a self-destruct). Its death animation waits for
    // CastSpec.AnimationLock, so set that from a replay.
    public static IEnemyActionEffect DefeatCaster() => new DefeatCasterEffect();

    // Listed as a miss, for those the area caught whom the action spares.
    public static IEnemyActionEffect Dodge() => new DodgeEffect();

    // `effect` applied to the cast's target alone, when the area caught it.
    public static IEnemyActionEffect OnTarget(params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (ctx, hits) => hits.Where(t => ReferenceEquals(t, ctx.Target)));

    // `effect` applied to everyone hit but the cast's target.
    public static IEnemyActionEffect OnOthers(params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (ctx, hits) => hits.Where(t => !ReferenceEquals(t, ctx.Target)));

    // `effect` applied to `who` alone, when the area caught them: the bait of an area its caster
    // fires on itself after turning to them.
    public static IEnemyActionEffect OnOnly(SimCharacter who, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (_, hits) => hits.Where(t => ReferenceEquals(t, who)));

    // `effect` applied to everyone hit but `who`.
    public static IEnemyActionEffect OnAllBut(SimCharacter who, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (_, hits) => hits.Where(t => !ReferenceEquals(t, who)));

    // `effect` applied to the one hit nearest the action's origin: a line stack's front bait.
    public static IEnemyActionEffect OnNearest(params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (ctx, hits) => hits.OrderBy(t => Vector3.DistanceSquared(t.Position, ctx.Origin.Position)).Take(1));

    // `effect` applied to those hit who carry `statusId` when it runs.
    public static IEnemyActionEffect OnHavingStatus(ushort statusId, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (_, hits) => hits.Where(t => t.HasStatus(statusId)));
    // `effect` applied to those hit that `who` picks, picked when it runs.
    public static IEnemyActionEffect On(ITargetAdjustment who, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, who.Adjust);

    // `effect` applied to those hit who don't carry `statusId` when it runs.
    public static IEnemyActionEffect OnLackingStatus(ushort statusId, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (_, hits) => hits.Where(t => !t.HasStatus(statusId)));

    // `effect` applied to the NPCs of `bnpcBaseId` the area caught instead of the party hits (UWU's
    // Razor Plumes, pushed by Super Cyclone).
    public static IEnemyActionEffect OnNpcs(uint bnpcBaseId, params IEnemyActionEffect[] effect)
        => new FilteredEffect(effect, (ctx, _) => ctx.NpcHits.Where(npc => npc.BNpcBaseId == bnpcBaseId));
}

internal sealed class InstakillEffect : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits)
            if (!ctx.IsKilled(target) && target.IsAlive())
                ctx.Instakill(target);
    }
}

internal sealed class DefeatCasterEffect : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        if (ctx.Caster is SimEnemy enemy) enemy.DefeatByOwnAction(ctx.Action);
    }
}

internal sealed class DodgeEffect : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits) ctx.Dodge(target);
    }
}

internal sealed class CasterStateEffect(ActionEffectEntry entry, Action<SimCharacter> apply) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits) => ctx.ChangeCasterState(entry, apply);
}

internal sealed class Unknown3DEffect : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits) => ctx.Unknown3D = true;
}

internal sealed class FilteredEffect(IEnemyActionEffect[] effect, Func<EnemyActionContext, IReadOnlyList<SimCharacter>, IEnumerable<SimCharacter>> select) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var e in effect)
            e.Apply(ctx, select(ctx, hits).ToList());
    }
}

// A hit on someone an earlier hit already kills still shows its own number.
internal sealed class DamageEffect(VulnSpec vulns, Severity severity, Distribution split) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        for (var i = 0; i < hits.Count; i++)
        {
            var target = hits[i];
            if (target is SimEnemy npc)
            {
                ShowNpcDamage(ctx, npc);
                continue;
            }
            var (hit, reason) = split.Assign(ctx, hits, i, target);
            var hitSeverity = hit?.Severity ?? severity;
            var type = DamageType.Of(ctx.Action.ActionId, hitSeverity);
            var cause = DamageCheck.LethalCause(target, hit?.Vulns ?? vulns, hitSeverity, type, ctx, out var needs);
            var worked = cause is null && ctx.Party.Health is { } health
                         && (hitSeverity.Kind is SeverityKind.Normal or SeverityKind.TankBuster or SeverityKind.Lethal || hitSeverity.Kind == SeverityKind.Flat && health.Knows(ctx.Action.ActionId))
                ? health.Work(target, ctx.Caster, ctx.Action.ActionId, type, hits.Count, needs, split.AimedAt(ctx, i, target)) : null;
            ctx.ShowDamage(target, worked?.Amount ?? hitSeverity.FlyTextAmount(kills: cause != null), type);
            if (worked is { } taken) ctx.Hurt(target, taken.Amount, taken.Raw);
            if (cause != null) ctx.Kill(target, Explain(reason, cause));
        }
    }

    // NPCs have no HP in the sim: a nominal number, never a kill. Retail hits a friendly NPC typeless and
    // a hostile one with the sheet's type, whatever the party takes.
    private const uint NpcDamageAmount = 40_000;

    private static void ShowNpcDamage(EnemyActionContext ctx, SimEnemy npc)
        => ctx.ShowDamage(npc, NpcDamageAmount,
            npc.SpawnConfig.IsHostile ? DamageType.Of(Natives.Data.Action(ctx.Action.ActionId)) : DamageType.Typeless);

    // `cause` "" kills with no explanation of its own.
    private static string? Explain(string? reason, string cause)
        => cause.Length == 0 ? reason : reason is null ? cause : $"{reason}; {cause}";
}

internal sealed class ApplyStatusEffect(ushort statusId, float duration, bool atImpact, ushort? statusParam, int amplitude, bool inActionEffect)
    : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits)
            if (!ctx.IsKilled(target) && target.IsAlive())
                ctx.AddStatus(target, statusId, duration, atImpact: atImpact, statusParam: statusParam, amplitude: amplitude,
                    inActionEffect: inActionEffect);
    }
}

internal sealed class RemoveStatusEffect(ushort statusId, bool atImpact, bool inActionEffect) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits)
            if (!ctx.IsKilled(target) && target.IsAlive())
                ctx.RemoveStatus(target, statusId, atImpact, inActionEffect);
    }
}

internal sealed class ApplyRuinEffect(RuinSpec ruin, ushort statusId, int times, float duration) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits)
        {
            if (ctx.IsKilled(target) || !target.IsAlive()) continue;
            if (!ruin.Overloads(target, times))
                ctx.AddStatus(target, statusId, duration);
            else if (ruin.Doom is { } doom)
                Doom(ctx, target, doom.StatusId, doom.Duration);
            else
                ctx.Kill(target, $"{Natives.Data.StatusName(statusId)} overload");
        }
    }

    private void Doom(EnemyActionContext ctx, SimCharacter target, ushort doomId, float doomDuration)
    {
        foreach (var familyId in ruin.StatusIds) target.RemoveStatus(familyId);
        if (ctx.AddStatus(target, doomId, doomDuration) is not { } doom) return;
        var actionId = ctx.Action.ActionId;
        doom.RanOut = () => target.Die(actionId, Natives.Data.StatusName(doomId));
    }
}

internal sealed class GazeEffect(bool lookAway, IEnemyActionEffect[] onFail) : IEnemyActionEffect
{
    // Side-on fails in the real fight; without a simulated ping only facing away does.
    private static bool FailsToLookAt(SimCharacter who, System.Numerics.Vector3 from)
        => who.Ping is null ? who.Placement().IsLookingAwayFrom(from) : !who.Placement().IsLookingAt(from) && who.Placement().DistanceSq(from) > 1e-4f;

    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        var from = ctx.Origin.Position;
        var failed = hits.Where(t => lookAway ? t.Placement().IsLookingAt(from) : FailsToLookAt(t, from)).ToList();
        foreach (var e in onFail)
            e.Apply(ctx, failed);
        foreach (var target in hits.Except(failed))
            ctx.Dodge(target);
    }
}

internal sealed class KnockbackEffect(Func<EnemyActionContext, SimCharacter, (float Distance, float Speed)?> push, float? knockbackDelay, bool ignoresKbi, uint? knockbackRow = null, bool immunityWithPing = false) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        foreach (var target in hits)
        {
            if (ctx.IsKilled(target) || !target.IsAlive()) continue;
            if (push(ctx, target) is { } p)
                ctx.Knockback(target, p.Distance, p.Speed, knockbackDelay, knockbackRow, ignoresKbi && !(immunityWithPing && target.Ping is not null));
        }
    }
}
