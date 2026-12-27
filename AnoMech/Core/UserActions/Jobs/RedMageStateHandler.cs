using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Red Mage's Mana Stacks: any spell but the finisher throws them away as it lands. Weaponskills, abilities
// and a dropped cast keep them. The rest of the gauge is the JobActions table's.
internal sealed unsafe class RedMageStateHandler : IUserActionHandler
{
    private const uint Verflare = 7525, Verholy = 7526;
    private const byte Spell = 2;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.RedMage || actionId is Verflare or Verholy) return;
        if (Natives.Data.Action(actionId)?.ActionCategory != Spell) return;
        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->RedMage.ManaStacks == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->RedMage.ManaStacks = 0;
    }
}
