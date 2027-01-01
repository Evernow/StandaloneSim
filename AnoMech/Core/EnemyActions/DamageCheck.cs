using System;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.EnemyActions;

// A hit whose survival rests on the target's mitigation. Judged: the target's own statuses decide
// it; a bot's are never looked at.
internal readonly record struct MitigationNeed(uint ActionId, SimCharacter Target, DamageType Type, float Required, bool Judged);

internal static class DamageCheck
{
    // Every hit judged on mitigation, a bot's included, for the headless test harness.
    public static event Action<MitigationNeed>? NeedsMitigation;

    // Null when the hit is survivable, otherwise why it kills ("" when it simply does). needs: what mitigation
    // it takes, left to their HP where hits take any.
    public static string? LethalCause(SimCharacter target, VulnSpec spec, Severity severity, DamageType type, EnemyActionContext ctx, out float needs)
    {
        needs = 0f;
        if (spec.Protections.Any(id => target.FindProtection(id) != null)) return null;
        if (severity.Kind is SeverityKind.Lethal or SeverityKind.InstantDeath) return MissingProtection(spec) ?? "";
        var vuln = CarriedVulnerability(target, spec);
        if (vuln is { RequiredMitigation: null }) return "had vuln up debuff";
        if (severity.Kind == SeverityKind.TankBuster && !IsTank(target)) return "tank buster";
        var required = MathF.Max(severity.MinMitigation, vuln?.RequiredMitigation ?? 0f);
        needs = required;
        if (required > 0f) NeedsMitigation?.Invoke(new MitigationNeed(ctx.Action.ActionId, target, type, required, ChecksMitigation(target, ctx.Party)));
        if (ctx.Party.Health is not null || Survives(target, ctx.Party, required, type)) return null;
        if (!type.IgnoresInvulnerability)
        {
            if (target.Ping is not null) ctx.HpFloorSaves(target);
        }
        else if (target.Protections.Any(s => Mitigation.ByStatusId.TryGetValue(s.StatusId, out var m) && m.IsInvulnerability)) return "invulnerability doesn't stop this hit";
        return vuln != null ? "not enough mitigation for a hit with vuln up" : "not enough mitigation";
    }

    private static string? MissingProtection(VulnSpec spec)
        => spec.Protections.Count > 0 ? $"no {Natives.Data.StatusName(spec.Protections[0])}" : null;

    public static bool IsTank(SimCharacter target) => target is ISimPartyMember { Role: PartyRole.OffTank or PartyRole.MainTank };

    private static Vulnerability? CarriedVulnerability(SimCharacter target, VulnSpec spec)
    {
        foreach (var vuln in spec.Vulnerabilities)
        {
            if (target.FindStatus(vuln.StatusId) is not { } status || status.Stacks < vuln.MinStacks) continue;
            DiagnosticLog.Info($"[EnemyAction] {(target as ISimPartyMember)?.Role} is hit carrying vuln up {vuln.StatusId}: needs {(vuln.RequiredMitigation is { } required ? $"{required:P0} mitigation" : "nothing, always lethal")}.");
            return vuln;
        }
        return null;
    }

    // Only a human's own statuses are ever checked: a bot always passes. Spends the target's shields.
    private static bool Survives(SimCharacter target, SimParty party, float requiredMitigation, DamageType type)
    {
        if (requiredMitigation <= 0f || !ChecksMitigation(target, party)) return true;
        var effective = Mitigation.Effective(target.Protections.Select(s => s.StatusId), type);
        Mitigation.SpendShields(target);
        var survives = effective >= requiredMitigation - 0.0005f;
        DiagnosticLog.Info($"[EnemyAction] Mitigation check: {(target as ISimPartyMember)?.Role} has {effective:P1} against {type}, needs {requiredMitigation:P1} -- {(survives ? "survives" : "dies")}.");
        return survives;
    }

    private static bool ChecksMitigation(SimCharacter target, SimParty party)
        => Mitigation.Required && target is ISimPartyMember && !party.IsBotDriven(target);
}
