using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    // ---- Peer: what our own presses put on the host's characters ----------

    // The host holds the one copy of its enemies every client shows, and of the seats: a status our
    // press put on one goes to it, again whenever it changes, with the numbers its ticks take. Our own
    // copies of them show nothing, but for our own seat's (PeerProxy), and tick for nobody.
    private readonly Dictionary<SimStatus, (uint Target, float Ends, ushort Param, PeriodicTicks.Snapshot? Snapshot)> reportedStatuses = new();

    // Past a frame's countdown: the status was applied again.
    private const float RefreshSlack = 0.001f;

    private void ReportOwnStatuses()
    {
        if (replay is not { } r || relay is not { IsConnected: true } || !peerRunStarted) return;
        var periodic = PeriodicTicks.Active.Where(s => s.Source is SimPlayer).ToDictionary(s => s.Status);
        foreach (var gone in reportedStatuses.Keys.Where(s => !s.IsActive).ToList())
        {
            reportedStatuses.Remove(gone, out var seen);
            ReportEndedStatus(gone, seen.Target, permanent: seen.Ends <= 0f);
        }
        foreach (var (actor, enemy) in r.Enemies)
            foreach (var status in enemy.ActiveStatuses)
                ReportOwnStatus((uint)actor, status, periodic.GetValueOrDefault(status));
        foreach (var (role, member) in Plugin.Game.World.Party.FilledSlots())
            foreach (var status in member.ActiveStatuses)
                if (periodic.ContainsKey(status) || GoesByState(status))
                    ReportOwnStatus(PacketActor.Seat(role), status, periodic.GetValueOrDefault(status));
    }

    // The others are reported as they are given (HostReport), and shown on our seat only from the host.
    private static bool GoesByState(SimStatus status) => status.FromParty && !HostReport.IsReported(status.StatusId);

    // An enemy's copy has permanent statuses from its spawn; a press puts only timed ones on it.
    private void ReportOwnStatus(uint target, SimStatus status, PeriodicTicks.Snapshot? snapshot)
    {
        var onSeat = PacketActor.IsSeat(target, out var role);
        if (status.Slot < 0 || status.Hidden || !onSeat && status.RemainingTime <= 0f) return;
        var remaining = status.RemainingTime;
        var ends = remaining > 0f ? remaining + status.StartsIn : 0f;
        var fresh = !reportedStatuses.TryGetValue(status, out var seen) || ends > seen.Ends + RefreshSlack
                    || status.StatusParam != seen.Param || !ReferenceEquals(snapshot, seen.Snapshot);
        reportedStatuses[status] = (target, ends, status.StatusParam, snapshot);
        if (!fresh) return;
        if (role == MyClaimedRole && onSeat && GoesByState(status)) peerNatives?.LocalPlayer.ShowOwn(status.StatusId);
        var numbers = snapshot is null ? null
            : new PeriodicNumbers(snapshot.Heal, snapshot.Base, snapshot.Level, snapshot.Stats.Crit, snapshot.CritRate, snapshot.DirectHitRate, snapshot.Multiplier);
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting status {status.StatusId} ({remaining:F1}s{(numbers is null ? "" : ", ticking")}) on the host's actor 0x{target:X}.");
        _ = Send(new PeerAppliedStatusMessage(MyPeerId, target, status.StatusId, remaining, status.StatusParam, numbers, status.Strength,
            LandsIn: status.StartsIn > 0f ? status.StartsIn : null));
    }

    // Used up or taken off a seat; one that runs out does so on the host's copy too, as one on an enemy
    // does. Given again the same frame, it's only refreshed.
    private void ReportEndedStatus(SimStatus status, uint target, bool permanent)
    {
        if (!PacketActor.IsSeat(target, out var role) || !permanent && status.RemainingTime <= 0f) return;
        if (Plugin.Game.World.Party.Get(role)?.ActiveStatuses.Any(s => s.StatusId == status.StatusId && s.FromParty) == true) return;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting the end of status {status.StatusId} on the host's actor 0x{target:X}.");
        _ = Send(new PeerAppliedStatusMessage(MyPeerId, target, status.StatusId, 0f, 0, Ended: true));
    }

    // The client asks the server to end a status on our player; the host's copy of our seat holds
    // the one every client shows.
    private void OnStatusOffRequested(uint statusId, uint sourceId)
    {
        if (IsHost || !running || !peerRunStarted || replay is not { } r || statusId > ushort.MaxValue) return;
        var source = r.HostActorOfObject(sourceId);
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting /statusoff of status {statusId} (source actor 0x{source:X}) to host.");
        _ = Send(new PeerClearedRoleStatusMessage(MyPeerId, [(ushort)statusId], StatusOff: true, Source: source));
    }

    // ---- Host: a peer's statuses on its characters ------------------------

    private void OnPeerAppliedStatus(PeerAppliedStatusMessage applied)
    {
        var who = Session.NameOf(applied.PeerId);
        if (Session.RoleOf(applied.PeerId) is not { } role || Plugin.Game.World.Party.Get(role) is not { } member) return;
        var statusId = applied.StatusId;
        if (SimOnlyStatus.Is(statusId) || Natives.Data.Status(statusId) is null)
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported status {statusId}, which no client lists -- dropping.");
            return;
        }
        var onSeat = PacketActor.IsSeat(applied.Target, out _);
        // Only a heal over time ticks on a seat, and only damage over time on an enemy.
        if (HostCharacterOf(applied.Target) is not { IsActive: true } target || applied.Periodic is { } ticks && ticks.Heal != onSeat)
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported status {statusId} on actor 0x{applied.Target:X}, which can't take it -- dropping.");
            return;
        }
        if (applied.Ended)
        {
            // Another player's of the same kind may have taken its place since.
            if (!onSeat || target.FindStatus(statusId) is not { } held || held.ShownSource != member.GameObjectId) return;
            target.RemoveStatus(statusId);
            DiagnosticLog.Info($"[Multiplayer] Host: {who}'s status {statusId} came off actor 0x{applied.Target:X}.");
            return;
        }
        if (!(applied.Duration > 0f) && !(onSeat && applied.Duration == 0f))
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported status {statusId} with no duration ({applied.Duration}) -- dropping.");
            return;
        }
        var duration = applied.Duration;
        if (duration > NetGuard.MaxPlayerStatusSeconds)
        {
            DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported status {statusId} for {duration:F1}s -- capped at {NetGuard.MaxPlayerStatusSeconds}s.");
            duration = NetGuard.MaxPlayerStatusSeconds;
        }
        // The report is the status's whole param; AddStatus adds stacks to what's there.
        var param = SimStatus.IsStacking(statusId) ? (ushort)Math.Max(applied.Param - (target.FindStatus(statusId)?.Stacks ?? 0), 0) : applied.Param;
        var status = target.AddReportedStatus(statusId, duration, param).ShownAsFrom(member);
        target.ChangeStatusParam(status, applied.Param);
        if (applied.LandsIn is { } landsIn) status.StartIn(NetGuard.Clamp(landsIn, 0f, MaxLandsIn));
        status.Strength = applied.Strength;
        if (applied.Periodic is { } numbers && member is ISimPartyMember seat)
            PeriodicTicks.Add(ReportedSnapshot(who, target, status, member, seat.ClassJob, numbers));
        DiagnosticLog.Info($"[Multiplayer] Host: applied {who}'s reported status {statusId} (duration={duration:F1}{(applied.Periodic is null ? "" : ", ticking")}) to actor 0x{applied.Target:X}.");
    }

    private static PeriodicTicks.Snapshot ReportedSnapshot(string who, SimCharacter target, SimStatus status, SimCharacter member, byte classJob, PeriodicNumbers n)
    {
        float Rate(float value) => NetGuard.Clamp(value, 0f, 1f);
        var level = Math.Clamp(n.Level, 1, NetGuard.MaxLevel);
        var baseAmount = Math.Clamp(n.Base, 0, NetGuard.MaxPeriodicBase);
        var multiplier = double.IsFinite(n.Multiplier) ? Math.Clamp(n.Multiplier, 0.0, NetGuard.MaxPeriodicMultiplier) : 1.0;
        if (baseAmount != n.Base || multiplier != n.Multiplier)
            DiagnosticLog.Warn($"[Multiplayer] Host: {who}'s tick numbers for status {status.StatusId} (base {n.Base}, x{n.Multiplier}) capped at base {baseAmount}, x{multiplier}.");
        var stats = DamageModel.StatsOf(member, classJob, level) with { Crit = Math.Clamp(n.Crit, 0, NetGuard.MaxSubstat) };
        return new PeriodicTicks.Snapshot(target, status, member, n.Heal, baseAmount, stats, level, Rate(n.CritRate), n.Heal ? 0f : Rate(n.DirectHitRate), multiplier);
    }

    // Only one the Status sheet lets its holder end, on the reporter's own seat.
    private void OnPeerStatusOff(PeerClearedRoleStatusMessage off)
    {
        var who = Session.NameOf(off.PeerId);
        if (Session.RoleOf(off.PeerId) is not { } role || Plugin.Game.World.Party.Get(role) is not { } member) return;
        var source = off.Source == PacketActor.None ? UserActions.InvalidEntityId : HostCharacterOf(off.Source)?.EntityId ?? UserActions.InvalidEntityId;
        foreach (var statusId in NetGuard.Cap(off.StatusIds, 1))
        {
            if (Natives.Data.Status(statusId) is not { CanStatusOff: true })
            {
                DiagnosticLog.Warn($"[Multiplayer] Host: {who} asked to end status {statusId}, which its holder can't -- dropping.");
                continue;
            }
            UserActions.EndStatus(member, statusId, source);
            DiagnosticLog.Info($"[Multiplayer] Host: {who} ended status {statusId} on role {role}.");
        }
    }
}
