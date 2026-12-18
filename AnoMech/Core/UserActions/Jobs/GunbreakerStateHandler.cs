using AnoMech.Core.Native.Implementations;

namespace AnoMech.Core.UserActions.Jobs;

// Cartridges over the base cap are lost once Bloodfest, which raised it, ends.
internal sealed unsafe class GunbreakerStateHandler : IUserActionHandler
{
    private const ushort Bloodfest = 5051;

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Gunbreaker || Plugin.Game?.Player is not { } player) return;
        var cap = JobActions.GnbAmmoCap(player.HasStatus(Bloodfest));
        var jgm = JobGaugeEdit.Peek();
        if (jgm == null || jgm->Gunbreaker.Ammo <= cap) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->Gunbreaker.Ammo = (byte)cap;
    }
}
