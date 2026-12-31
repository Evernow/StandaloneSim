using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.UserActions;

// The server's ActionEffect for the player's own actions, which the sim firewall eats: replayed so
// the client plays the action landing (the hit on its target) and, for a linear combo step, carries
// the Type-0x1B marker that advances the client's own combo. Combo routes (Gnashing Fang etc.) use
// a separate system. Dedup of queued/re-entrant executions is UserActions' job, so OnAction only
// sees actual, once-per-execution calls.
internal sealed class ActionEffectHandler : IUserActionHandler
{
    // The server's animation lock: an instant's, and what is left after a hard cast's bar.
    public const float InstantLock = 0.6f, CastLock = 0.1f;

    // The actions whose own animation holds the player for another time, as instants.
    private static readonly Dictionary<uint, float> InstantLocks = new()
    {
        [2259] = 0.35f, [2261] = 0.35f, [2263] = 0.35f,     // Ten, Chi, Jin
        [18805] = 0.35f, [18806] = 0.35f, [18807] = 0.35f,  // their mudra forms
        [7419] = 0.8f,                                      // Between the Lines
        [34684] = 0.8f,                                     // Smudge
        [25835] = 0.75f,                                    // Crimson Cyclone
        [7493] = 0.8f,                                      // Hissatsu: Yaten
        [112] = 0.8f,                                       // Repelling Shot
        [16146] = 0.7f, [16147] = 0.5f, [16150] = 0.77f,    // Gnashing Fang, Savage Claw, Wicked Talon
        [25753] = 1.15f,                                    // Primal Rend
        [37008] = 0.7f,                                     // Aetherial Shift
        [197] = 1.93f, [198] = 3.86f,                       // Shield Wall, Stronghold
        [4240] = 3.86f, [17105] = 3.86f,                    // Land Waker, Gunmetal Soul
        [24295] = 0.7f,                                     // Icarus
        [92] = 0.8f, [16478] = 0.8f, [94] = 0.8f, [96] = 0.8f,   // Jump, High Jump, Elusive Jump, Dragonfire Dive
        [16480] = 1.5f,                                     // Stardiver
        [24401] = 0.8f, [24402] = 0.8f,                     // Hell's Ingress, Hell's Egress
        // UNVERIFIED from here.
        [155] = 0.8f,                                       // Aetherial Manipulation
        [7515] = 0.8f,                                      // Displacement
        [2262] = 0.8f,                                      // Shukuchi
        [24403] = 0.8f,                                     // Regress
        [199] = 3.86f, [4241] = 3.86f,                      // Last Bastion, Dark Force
    };

    // The same after a cast bar: the limit breaks.
    private static readonly Dictionary<uint, float> CastLocks = new()
    {
        [206] = 2.1f, [207] = 5.13f,                        // Healing Wind, Breath of the Earth
        [200] = 3.86f, [201] = 3.86f,                       // Braver, Bladedance
        [4238] = 3.1f, [4239] = 3.1f,                       // Big Shot, Desperado
        [203] = 3.1f, [204] = 5.1f,                         // Skyshard, Starstorm
        [202] = 3.7f, [17106] = 3.7f,                       // Final Heaven, Crimson Lotus
        // UNVERIFIED from here.
        [4242] = 3.7f, [4243] = 3.7f, [7861] = 3.7f, [24858] = 3.7f,   // Dragonsong Dive, Chimatsuri, Doom of the Living, the End
        [4244] = 3.7f, [4245] = 3.7f,                       // Sagittarius Arrow, Satellite Beam
        [205] = 8.1f, [4246] = 8.1f, [7862] = 8.1f,         // Meteor, Teraflare, Vermilion Scourge
        [208] = 8.1f, [4247] = 8.1f, [4248] = 8.1f, [24859] = 8.1f,    // Pulse of Life, Angel Feathers, Astral Stasis, Techne Makre
    };

    // The lock the server's ActionEffect starts for `actionId`, used instantly or at the end of its cast.
    // A limit break missing above takes its role's.
    public static float AnimationLock(uint actionId, bool cast)
    {
        if ((cast ? CastLocks : InstantLocks).TryGetValue(actionId, out var seconds)) return seconds;
        if (LimitBreakHandler.IsLimitBreak(actionId)) return LimitBreakHandler.FinisherLock(actionId);
        return cast ? CastLock : InstantLock;
    }

    // Reads the press's combo role first of all handlers, before a state handler spends what decides it
    // (Meikyo Shisui's last stack).
    internal sealed class ComboReader : IUserActionHandler
    {
        public uint ActionId { get; private set; }
        public ComboRole Role { get; private set; }

        public void OnAction(ActionType actionType, uint actionId)
        {
            ActionId = actionType == ActionType.Action ? actionId : 0;
            Role = actionType == ActionType.Action ? PlayerCombo.RoleOf(actionId) : ComboRole.None;
        }
    }

    public ComboReader Reader { get; } = new();

    private uint castAction;

    public void OnCastStart(ActionType actionType, uint actionId) => castAction = actionId;

    public void OnCastInterrupted(ActionType actionType, uint actionId) => castAction = 0;

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        var press = ActionResult.Collecting is { } answered && answered.ActionId == actionId ? answered.Press : null;
        var cast = press?.HardCast ?? castAction == actionId;
        if (castAction == actionId || press is null) castAction = 0;
        if (actionType != ActionType.Action) return;
        var role = Reader.ActionId == actionId ? Reader.Role : PlayerCombo.RoleOf(actionId);

        var player = Natives.PlayerActionState.Self;
        if (!player.Exists) return;
        // SourceSequence makes the client treat it as that action resolving.
        var target = DeliveryTarget(player, targetId);
        var result = ActionResult.Collecting is { } collecting && collecting.ActionId == actionId ? collecting : null;
        // An attack that hits nobody names nobody, which ends the client's combo.
        var missed = result?.Reached == HitNeed.Nothing;
        var marker = missed ? null : PlayerCombo.MarkerOf(actionId, role);
        var targets = result?.Build(target, marker) ?? [];
        // An action the result has nothing for still lands so its hit plays on the target; a combo
        // step also carries its marker.
        if (targets.Count == 0 && !missed)
            targets = [marker is { } step ? new ActionEffectTarget(target, [ActionEffectEntry.ActionMarker(step)]) : new ActionEffectTarget(target)];
        var sequence = player.ReceiveActionEffect(new ActionEffectData(
            actionId, ActionType.Action, AnimationLock(actionId, cast), (ushort)actionId, 0, 0, player.Rotation, player.Position,
            AnimationTarget: target, Targets: targets, SourceSequence: press?.Sequence ?? Natives.PlayerActionState.LastActionSequence));
        result?.Confirm(sequence, direct: true);
    }

    // A second action of the server's own that a press sets off, with no sequence of the client's. Only for one
    // that comes while the player can't be casting yet: the client ends their cast on it and leaves them casting
    // for good. What goes off later has a body of its own (PartyPets.PutDown).
    internal static void Follow(uint actionId, Placement? at = null, double potencyScale = 1.0)
    {
        if (Plugin.Game?.Player is not { } source || Natives.PlayerActionState.Self is not { Exists: true } player) return;
        using var result = ActionResult.Begin(source, actionId, 0, potencyScale: potencyScale, at: at);
        var targets = result.Build(player.GameObjectId, null);
        var sequence = player.ReceiveActionEffect(new ActionEffectData(
            actionId, ActionType.Action, 0f, (ushort)actionId, 0, 0, player.Rotation, player.Position, AnimationTarget: player.GameObjectId, Targets: targets));
        result.Confirm(sequence, direct: true);
    }

    // What the action was used on (a plugin's heal on a party member while an enemy is targeted), else
    // the player's target; the player itself when neither is a registered BattleChara the client could
    // deliver to.
    private static GameObjectId DeliveryTarget(IBattleCharaProxy player, ulong targetId)
    {
        var used = (uint)targetId;
        if (used == player.EntityId) return player.GameObjectId;
        if (used is not (0 or InvalidEntityId) && Natives.BattleCharas.IsInCharacterManager(used)) return new GameObjectId { ObjectId = used, Type = 0 };
        if (Plugin.TargetManager?.Target is not { } target || !Natives.BattleCharas.IsInCharacterManager(target.EntityId))
            return player.GameObjectId;
        return target.GameObjectId;
    }

    private const uint InvalidEntityId = 0xE0000000;
}
