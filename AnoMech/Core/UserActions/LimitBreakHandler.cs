using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// Sends the party the server's limit break ActorControls: one as the cast starts, one when it
// resolves, which empties the gauge. A cast interrupted before the slidecast window never
// resolves, so it costs nothing. What the limit break does is an ordinary JobActions row; what it
// hits is the run's (SimWorld.OnLimitBreakLanded). Runs with the module off: mechanics are built
// on limit breaks.
internal sealed class LimitBreakHandler : IUserActionHandler
{
    private const uint LimitBreakCategory = 9;

    // How long before its bar ends a player's limit break lands; UNVERIFIED below LB3.
    public const float EffectLead = 0.53f;

    // LogMessage 579, "Cannot execute at this time." UNVERIFIED: no message names limit breaks.
    private const uint Refusal = 579;

    public bool RunsWhenDisabled => true;

    public static bool IsLimitBreak(uint actionId)
        => Natives.Data.Action(actionId)?.ActionCategory == LimitBreakCategory;

    public static bool IsBeingCast(SimParty party)
        => party.AllMembers().Any(m => m.Proxy is { IsCasting: true } chara && IsLimitBreak(chara.CastActionId));

    public uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast, uint native)
        => native == 0 && actionType == ActionType.Action && Plugin.Game is { ActiveScenario.OneLimitBreakAtATime: true } game
           && IsLimitBreak(actionId) && IsBeingCast(game.World.Party) ? Refusal : null;

    // level 1-3; 0 when the job has none at that level.
    public static uint ActionId(uint classJob, int level)
    {
        if (Natives.Data.ClassJob(classJob) is not { } job) return 0;
        return level switch
        {
            1 => job.LimitBreak1,
            2 => job.LimitBreak2,
            3 => job.LimitBreak3,
            _ => 0,
        };
    }

    // 1-3; 0 when the action is none of the job's limit breaks.
    public static int LevelOf(uint classJob, uint actionId)
    {
        for (var level = 1; level <= 3; level++)
            if (actionId != 0 && ActionId(classJob, level) == actionId) return level;
        return 0;
    }

    // The animation lock a limit break's effect starts, UNVERIFIED below LB3, by its kind: a tank's is
    // instant, a caster's ground-targeted, a healer's aimed at its user.
    public static float FinisherLock(uint actionId) => Natives.Data.Action(actionId) switch
    {
        { CastSeconds: <= 0f } => 3.86f,
        { TargetArea: true } or { CanTargetSelf: true } => 8.1f,
        _ => 3.7f,
    };

    internal static void StartCast(SimParty party, SimCharacter user, uint actionId)
    {
        foreach (var member in party.AllMembers()) member.ActorControl.LimitBreakCast(actionId, member == user);
    }

    // The client's handler empties the HUD gauge; Land spends the party's.
    internal static void ResolveCast(SimParty party, SimCharacter user, uint actionId, int level)
    {
        var role = (user as ISimPartyMember)?.Role;
        var group = role != null && role == party.ThirdHealer ? Group(PartyRole.RegenHealer, level) : Group(role, level);
        foreach (var member in party.AllMembers()) member.ActorControl.LimitBreakResolve(actionId, member == user, group);
    }

    internal static void Land(SimWorld world, SimCharacter user, uint actionId, int level, LimitBreakAim aim)
    {
        world.Party.LimitBreak.Spend(level);
        if (user is ISimPartyMember member) world.RunLimitBreakRules(new LimitBreakLanding(user, member.Role, actionId, level, aim));
    }

    internal static void Resolve(SimWorld world, SimCharacter user, uint actionId, int level, LimitBreakAim aim)
    {
        ResolveCast(world.Party, user, actionId, level);
        Land(world, user, actionId, level, aim);
    }

    // An area-targeted limit break goes down on the target's point, else under the target, else
    // under its user; any other is used on the target, else on its user.
    internal static (SimCharacter? At, Vector3? Location) Target(SimCharacter user, uint actionId, CastTarget target)
        => Natives.Data.Action(actionId)?.TargetArea == true
            ? (null, target.Location ?? target.Character?.Position ?? user.Position)
            : (target.Character ?? user, null);

    // `location` scenario-local.
    internal static LimitBreakAim Aim(SimCharacter user, SimCharacter? target, Vector3? location)
    {
        var from = target is null ? user.Placement() : user.Placement().Face(target.Position);
        return new LimitBreakAim(from.Position, from.Rotation, location);
    }

    // The server's 0x48 p3. Only tank LB1-3, physical-DPS LB3 and magic LB3 were observed; the
    // non-tank LB1/LB2 values are UNVERIFIED.
    private static uint Group(PartyRole? role, int level) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => level == 1 ? 18u : 37u,
        PartyRole.RegenHealer or PartyRole.ShieldHealer or PartyRole.CasterDps => 80u,
        _ => 36u,
    };

    public void OnCastStart(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || !IsLimitBreak(actionId)) return;
        if (Plugin.Game?.World.Party is not { Player: { } player } party) return;
        StartCast(party, player, actionId);
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (actionType != ActionType.Action || !IsLimitBreak(actionId)) return;
        if (Plugin.Game?.World is not { Party.Player: { } player } world) return;
        var level = LevelOf(player.Proxy.ClassJob, actionId);
        if (level == 0) level = world.Party.LimitBreak.FilledBars;
        var target = world.Party.AllMembers().Concat(world.Children.OfType<SimCharacter>())
            .FirstOrDefault(c => c.IsActive && (ulong)c.GameObjectId == targetId);
        Resolve(world, player, actionId, level, Aim(player, target, location is { } at ? world.Coordinates.ToLocal(at) : null));
        DiagnosticLog.Info($"[LimitBreak] {Natives.Data.ActionName(actionId)} ({actionId}) resolved -- the gauge is spent.");
    }
}
