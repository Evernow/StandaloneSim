using System;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Passage of Arms is channelled: it ends on the paladin's next action, or once they move or turn. The
// status itself is granted from the JobActions table.
internal sealed class PaladinStateHandler : IUserActionHandler
{
    private const uint PassageOfArms = 7385;
    private const ushort PassageOfArmsStatus = 1175;
    // A turn smaller than this is the client settling the facing it sent, not the player turning.
    private const float TurnRadians = 0.01f;

    private float facing;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (PlayerJob.Current != JobId.Paladin || Plugin.Game?.Player is not { } player) return;
        if (actionType == ActionType.Action && actionId == PassageOfArms) facing = Natives.PlayerActionState.Self.Rotation;
        else player.RemoveStatus(PassageOfArmsStatus);
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Paladin || Plugin.Game?.Player is not { } player || !player.HasStatus(PassageOfArmsStatus)) return;
        var self = Natives.PlayerActionState.Self;
        if (Natives.PlayerInput.MovementInputActive || Natives.PlayerInput.IsJumping || Turned(self.Rotation))
            player.RemoveStatus(PassageOfArmsStatus);
    }

    private bool Turned(float rotation)
    {
        var delta = MathF.Abs(rotation - facing) % MathF.Tau;
        return MathF.Min(delta, MathF.Tau - delta) > TurnRadians;
    }
}
