using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Reaper's state beyond the JobActions table: Enshroud's gauge timer and its end (timeout, the last
// Lemure Shroud, Communio), Soul Reaver and Executioner ending on any other weaponskill or magic attack,
// and the reaper's own Immortal Sacrifice stack from their Circle of Sacrifice.
internal sealed unsafe class ReaperStateHandler : IUserActionHandler
{
    private const ushort SoulReaver = 2587, Executioner = 3858, Enshrouded = 2593;
    private const ushort CircleOfSacrifice = 2600, BloodsownCircle = 2972, ImmortalSacrifice = 2592;
    private const uint Enshroud = 24394, Communio = 24398, ArcaneCircle = 24405, Soulsow = 24387;
    private const float ImmortalSacrificeSeconds = 30f;
    // The client counts it down itself once set.
    private const ushort EnshroudedMs = 30000;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Reaper || Plugin.Game?.Player is not { } player) return;
        var category = Natives.Data.Action(actionId)?.ActionCategory ?? 0;

        // Soulsow grants a status; the traits name weaponskills and magic attacks.
        if (category is 2 or 3 && actionId != Soulsow)
        {
            if (actionId is not (24382 or 24383 or 24384)) player.RemoveStatus(SoulReaver);
            if (actionId is not (36970 or 36971 or 36972)) player.RemoveStatus(Executioner);
        }

        if (category is 2 or 3 or 4 && actionId != ArcaneCircle && player.HasStatus(CircleOfSacrifice) && player.HasStatus(BloodsownCircle))
        {
            player.AddStatus(ImmortalSacrifice, ImmortalSacrificeSeconds, 1).ShownAsFrom(player);
            player.RemoveStatus(CircleOfSacrifice);
        }

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Reaper;
        switch (actionId)
        {
            case Enshroud: g->EnshroudedTimeRemaining = EnshroudedMs; break;
            case Communio: EndEnshroud(g, player); break;
            // The last Lemure Shroud ends it.
            case 24395 or 24396 or 24397 when g->LemureShroud == 0: EndEnshroud(g, player); break;
        }
    }

    // Enshrouded ran out.
    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Reaper || Plugin.Game?.Player is not { } player || player.HasStatus(Enshrouded)) return;
        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->Reaper.LemureShroud == 0 && peek->Reaper.VoidShroud == 0 && peek->Reaper.EnshroudedTimeRemaining == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) EndEnshroud(&edit.Gauge->Reaper, player);
    }

    private static void EndEnshroud(ReaperGauge* g, SimPlayer player)
    {
        g->LemureShroud = 0;
        g->VoidShroud = 0;
        g->EnshroudedTimeRemaining = 0;
        player.RemoveStatus(Enshrouded);
    }
}
