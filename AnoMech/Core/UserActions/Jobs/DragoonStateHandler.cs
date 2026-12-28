using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Life of the Dragon's end: Geirskogul sets the gauge timer (JobActions' Dragoon table), which the client
// counts down itself; the server ends the state at 0, and Starcross Ready with it (Enhanced Stardiver).
internal sealed unsafe class DragoonStateHandler : IUserActionHandler
{
    private const uint Geirskogul = 3555;

    private float lifeLeft;

    public void OnScenarioStart() => lifeLeft = 0f;

    public void OnRotationStart()
    {
        if (PlayerJob.Current == JobId.Dragoon) lifeLeft = JobGaugeEdit.Snapshot().Dragoon.LotdTimer / 1000f;
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType == ActionType.Action && actionId == Geirskogul && Hit.Landed) lifeLeft = JobActions.DrgLifeOfTheDragonMs / 1000f;
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Dragoon) return;
        lifeLeft -= deltaSeconds;
        if (lifeLeft > 0f) return;
        lifeLeft = 0f;
        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->Dragoon.LotdTimer <= 0 && peek->Dragoon.LotdState == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        edit.Gauge->Dragoon.LotdTimer = 0;
        edit.Gauge->Dragoon.LotdState = 0;
        Plugin.Game?.Player?.RemoveStatus(JobActions.DrgStarcrossReady);
    }
}
