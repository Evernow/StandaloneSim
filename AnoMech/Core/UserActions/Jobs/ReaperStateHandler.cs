using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Reaper's state beyond the JobActions table: Enshroud's gauge timer and its end (timeout, the last
// Lemure Shroud, Communio), the Soul from an enemy KO'd under the player's Death's Design, Soul Reaver and
// Executioner ending on any other weaponskill or spell,
// and the reaper's own Immortal Sacrifice stack from their Circle of Sacrifice.
internal sealed unsafe class ReaperStateHandler : IUserActionHandler
{
    private const ushort SoulReaver = 2587, Executioner = 3858, Enshrouded = 2593, DeathsDesign = 2586;
    // What Enshroud's end takes with it: the Enhanced Reapings, Oblatio, Perfectio Occulta.
    private static readonly ushort[] EndsWithEnshroud = [Enshrouded, 2590, 2591, 3857, 3859];
    private const int SoulForAKill = 10;
    private const ushort CircleOfSacrifice = 2600, BloodsownCircle = 2972, ImmortalSacrifice = 2592;
    private const uint Enshroud = 24394, Communio = 24398;
    private const float ImmortalSacrificeSeconds = 30f;
    // The client counts it down itself once set.
    private const ushort EnshroudedMs = 30000;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Reaper || Plugin.Game?.Player is not { } player) return;
        var category = Natives.Data.Action(actionId)?.ActionCategory ?? 0;

        // Soulsow too.
        if (category is 2 or 3)
        {
            if (actionId is not (24382 or 24383 or 24384)) player.RemoveStatus(SoulReaver);
            if (actionId is not (36970 or 36971 or 36972)) player.RemoveStatus(Executioner);
        }

        // Feint counts, a press on oneself doesn't.
        if (category is 2 or 3 or 4 && Hit.OnEnemy && player.HasStatus(CircleOfSacrifice) && player.HasStatus(BloodsownCircle))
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

    private readonly HashSet<SimEnemy> doomed = [];

    public void OnScenarioStart() => doomed.Clear();

    private void ReapTheFallen(SimPlayer player)
    {
        var fallen = doomed.RemoveWhere(e => e.Dead);
        if (fallen > 0)
        {
            using var edit = JobGaugeEdit.Begin();
            if (edit.Gauge != null) edit.Gauge->Reaper.Soul = (byte)System.Math.Min(edit.Gauge->Reaper.Soul + fallen * SoulForAKill, 100);
        }
        doomed.Clear();
        foreach (var enemy in Plugin.Game?.World.Children.OfType<SimEnemy>() ?? [])
            if (!enemy.Dead && enemy.FindStatus(DeathsDesign) is { } design && design.ShownSource == player.GameObjectId) doomed.Add(enemy);
    }

    // Enshrouded ran out.
    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Reaper || Plugin.Game?.Player is not { } player) return;
        ReapTheFallen(player);
        if (player.HasStatus(Enshrouded)) return;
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
        foreach (var status in EndsWithEnshroud) player.RemoveStatus(status);
    }
}
