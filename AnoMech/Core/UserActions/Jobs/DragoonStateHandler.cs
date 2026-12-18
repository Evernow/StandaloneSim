using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Life of the Dragon's countdown: the server runs the gauge timer Geirskogul sets (JobActions' Dragoon
// table) and ends the state at 0, and Starcross Ready with it (Enhanced Stardiver).
internal sealed unsafe class DragoonStateHandler : IUserActionHandler
{
    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Dragoon) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Dragoon;
        if (g->LotdTimer <= 0 && g->LotdState == 0) return;

        var ms = g->LotdTimer - deltaSeconds * 1000f;
        if (ms > 0f)
        {
            g->LotdTimer = (short)ms;
            return;
        }
        g->LotdTimer = 0;
        g->LotdState = 0;
        Plugin.Game?.Player?.RemoveStatus(JobActions.DrgStarcrossReady);
    }
}
