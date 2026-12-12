using System;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Offline;

// In a real inn the server answers the player's own actions: combos, gauges, procs, buffs. Offline
// there's no server, so the sim answers them as it does in a run, with a party of just the player.
// It all goes as a run's zone starts to load, so nothing from the inn carries into the run, whose
// start then clears recasts and the gauge as it does online.
internal sealed unsafe class OfflineInnActions : IDisposable
{
    private bool standing;

    public OfflineInnActions() => Plugin.Game.InstanceEntering += Leave;

    public void Tick(bool inWorld)
    {
        if (!inWorld || Plugin.Game.Zone != null || !Natives.BattleCharas.LocalPlayer.Exists) Leave();
        // Again once the party reaps a player whose character went away.
        else if (!standing || Plugin.Game.Player == null) Stand();
    }

    private void Stand()
    {
        var job = Natives.BattleCharas.LocalPlayer.ClassJob;
        Plugin.Game.World.SeatParty(new LocalPartyProvider { Solo = true }.Roster(job));
        Natives.UserActions.OutsideSim = true;
        standing = true;
    }

    private void Leave()
    {
        if (!standing) return;
        standing = false;
        // A run's own reset: recasts, gauge and each job's held state. Before the party goes,
        // while the module still runs here.
        Natives.UserActions.OnScenarioStart();
        Natives.UserActions.OutsideSim = false;
        // Takes the statuses the inn gave off the player.
        Plugin.Game.World.DespawnParty();
        var actions = ActionManager.Instance();
        if (actions == null) return;
        actions->Combo.Timer = 0f;
        actions->Combo.Action = 0;
    }

    public void Dispose()
    {
        Plugin.Game.InstanceEntering -= Leave;
        Leave();
    }
}
