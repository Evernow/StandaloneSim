using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// Aetherflow's stacks shown among the player's statuses too, as many as the gauge has.
internal sealed class AetherflowStatusHandler : IUserActionHandler
{
    private const ushort Aetherflow = 304;

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current is not (JobId.Scholar or JobId.Summoner) || Plugin.Game?.Player is not { } player || !player.IsAlive()) return;
        var stacks = JobActions.AetherflowNow;
        var shown = player.FindStatus(Aetherflow);
        if (stacks == (shown?.Stacks ?? 0)) return;
        if (stacks == 0) player.RemoveStatus(Aetherflow);
        else if (shown is null) player.AddStatus(Aetherflow, 0f, (ushort)stacks).ShownAsFrom(player);
        else player.ChangeStatusParam(shown, (ushort)stacks);
    }
}
