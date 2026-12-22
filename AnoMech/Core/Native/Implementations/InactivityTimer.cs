using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class InactivityTimer : IInactivityTimer
{
    // The module's other timers are the AFK status and the AFK logout, which are the real game's.
    public void Reset()
    {
        var timers = InputTimerModule.Instance();
        if (timers != null) timers->ContentInputTimer = 0f;
    }
}
