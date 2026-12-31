using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Map;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    // ---- Our own player, as the peer's SelfPose and the host's Roles give it -

    // Our player's velocity over the ground. The client walks them after the plugin's update, so a
    // tick sees the walk of the frame before, made in that frame's time.
    private Vector3 ownVelocity;
    private Vector3? ownLastPosition;
    private float ownLastDelta;

    private void TrackOwnVelocity(float deltaSeconds)
    {
        var position = Plugin.Game.World.Party.Player?.Live.Position;
        ownVelocity = position is { } now && ownLastPosition is { } last && ownLastDelta > 0f
            ? new Vector3(now.X - last.X, 0f, now.Z - last.Z) / ownLastDelta
            : Vector3.Zero;
        ownLastPosition = position;
        ownLastDelta = deltaSeconds;
    }

    // A pose that hasn't changed goes out again this often, for whoever missed it.
    private const long PoseRefreshMs = 1000;

    // ---- Peer: reporting our own pose --------------------------------------

    // Backpressure-gated: one in flight at a time. Sent when it changes; a stop changes the
    // velocity, so the others' copies stop with it.
    private Task? pendingSelfPoseSend;
    private SelfPoseMessage? lastSelfPose;
    private long lastSelfPoseMs;

    // A fast client's every frame would fill a slow download on the host's side. Counted up rather
    // than timed since the last one, which would halve the rate of a client just above it.
    private const float MaxPosesPerSecond = 100f;
    private float posesDue;

    // ---- A simulated ping ---------------------------------------------------

    // The host has to know what a player standing still showed it too, soon enough to judge by.
    private const long PingedPoseRefreshMs = 30;
    // The waits on both ends that a round trip doesn't hold: frames, and the packets' own rhythm.
    private const float LinkFramesSeconds = 0.04f;
    private const float MaxLandsIn = 5f;

    // The host's run time this client's screen shows, once the host has said.
    private float shownRunTime;
    private bool shownKnown;
    private int pressesTold;

    // From this client's word to the host acting on it and back, in seconds; 0 as the host or alone.
    internal float HostLinkSeconds => IsHost || !running ? 0f : (roundTripsMs.Count > 0 ? roundTripsMs.Min() : 0f) / 1000f + LinkFramesSeconds;

    private SimulatedPing? OwnPing(SimPlayer player)
        => player.Ping is { } ping ? new SimulatedPing(ping.Ms, shownKnown ? shownRunTime : null, player.Presses != pressesTold) : null;

    private void SendSelfPose()
    {
        if (pendingSelfPoseSend is not (null or { IsCompleted: true })) return;
        var player = Plugin.Game.World.Party.Player;
        if (player == null) return;
        var (at, facing) = player.Live;
        var pose = new SelfPoseMessage(MyPeerId, at.X, at.Y, at.Z, facing,
            ownVelocity.X, ownVelocity.Z, Natives.PlayerInput.IsJumping, Natives.Weapon.OwnDrawn);
        var ping = OwnPing(player);
        if (pose == lastSelfPose && ping is not { Acted: true } && NowMs - lastSelfPoseMs < (ping is null ? PoseRefreshMs : PingedPoseRefreshMs)) return;
        if (posesDue < 1f) return;
        posesDue--;
        lastSelfPose = pose;
        lastSelfPoseMs = NowMs;
        pressesTold = player.Presses;
        pendingSelfPoseSend = Send(ping is null ? pose : pose with { Ping = ping });
    }

    public void ReportAppliedRoleStatus(IReadOnlyList<PartyRole> roles, ushort statusId, float duration, ushort param, float? landsIn = null)
    {
        if (IsHost || relay is not { IsConnected: true } || roles.Count == 0) return;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting applied status {statusId} on roles [{string.Join(",", roles)}] to host.");
        _ = Send(new PeerAppliedRoleStatusMessage(MyPeerId, roles.ToList(), statusId, duration, param, landsIn));
    }

    public void ReportProvokedEnemies(IReadOnlyList<SimEnemy> enemies)
    {
        if (IsHost || relay is not { IsConnected: true } || replay is null || enemies.Count == 0) return;
        var hostIds = enemies.Select(replay.HostActorOf).Where(id => id != PacketActor.None).ToList();
        if (hostIds.Count == 0) return;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting a provoke on the host's enemies [{string.Join(",", hostIds.Select(id => $"0x{id:X}"))}].");
        _ = Send(new PeerProvokedEnemyMessage(MyPeerId, hostIds));
    }

    // One report per enemy per run: only the first attacker matters.
    private readonly HashSet<uint> reportedAttacks = [];

    public void ReportAttackedEnemy(SimEnemy enemy)
    {
        if (IsHost || relay is not { IsConnected: true } || replay is null) return;
        var hostId = replay.HostActorOf(enemy);
        if (hostId == PacketActor.None || !reportedAttacks.Add(hostId)) return;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting a first attack on the host's enemy 0x{hostId:X}.");
        _ = Send(new PeerAttackedEnemyMessage(MyPeerId, hostId));
    }

    // True when the host now owns the cleanse: its copy holds the statuses.
    public bool ReportDispelled(PartyRole role, float? landsIn = null)
    {
        if (IsHost || relay is not { IsConnected: true } || replay is null) return false;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting a cleanse on role {role} to host.");
        _ = Send(new PeerDispelledMessage(MyPeerId, role, landsIn));
        return true;
    }

    public void ReportClearedOwnStatuses(IReadOnlyList<ushort> statusIds)
    {
        if (IsHost || relay is not { IsConnected: true } || statusIds.Count == 0) return;
        DiagnosticLog.Info($"[Multiplayer] Peer: reporting statuses [{string.Join(",", statusIds)}] cleared off our own role to host.");
        _ = Send(new PeerClearedRoleStatusMessage(MyPeerId, statusIds.ToList()));
    }

    // ---- Host: applying a peer's reported pose to their puppet -------------

    private void OnSelfPoseReceived(SelfPoseMessage msg)
    {
        if (!IsHost) return;
        if (Session.RoleOf(msg.PeerId) is not { } role)
        {
            DiagnosticLog.Debug($"[Multiplayer] SelfPose from {msg.PeerId} but they hold no claimed role -- dropping.");
            return;
        }
        if (!NetGuard.TryPosition(msg.X, msg.Y, msg.Z, out var pose)) return;
        if (Plugin.Game.World.Party.Get(role) is SimNetworkPuppet puppet)
        {
            puppet.ApplyNetworkPose(pose, NetGuard.Rotation(msg.Rotation), NetGuard.Velocity(msg.VX, msg.VZ), msg.Jumping);
            puppet.PoseWeaponDrawn = msg.WeaponDrawn;
            if (msg.Ping is { } ping)
                puppet.SimulatePing(PingTiming.Of(ping.Ms), ping.Shown is { } shown ? NetGuard.Clamp(shown, 0f, Plugin.Game.Events.Elapsed) : null,
                    new Placement(pose, NetGuard.Rotation(msg.Rotation)), ping.Acted);
            else if (puppet.Ping is not null) puppet.SimulatePing(null);
        }
        else
            DiagnosticLog.Debug($"[Multiplayer] SelfPose from {Session.NameOf(msg.PeerId)} ({role}) but that slot isn't a SimNetworkPuppet -- dropping.");
    }

    // ---- Peer: entering the host's run --------------------------------------

    // The other players' seats; the rest are the host's bots.
    private HashSet<PartyRole> RemoteSeats() => Session.ClaimedBy.Where(kv => kv.Value != MyPeerId).Select(kv => kv.Key).ToHashSet();

    // Zones in (unless already staying there) and sets the run's stage, as the host does at the
    // same time; answered with EnteredMessage once done.
    private void OnEnterReceived(EnterMessage msg)
    {
        if (IsHost) return;
        if (MyClaimedRole is not { } myRole)
        {
            DiagnosticLog.Warn("[Multiplayer] Host is entering the run, but I never claimed a role -- ignoring.");
            return;
        }
        if (TryResolveScenario() is not { } scenario)
        {
            AbortStart("the host chose a scenario this build doesn't have");
            return;
        }
        var zone = scenario.Phase.Zone;
        var inZone = Plugin.Game.Zone == zone && Plugin.Game.Mode == SessionMode.Peer;
        // The start check is advisory (state changes in between), so refuse here and say why. Offline
        // the entry below waits for what passes.
        if (!inZone && CheckOwnStartReadiness(out var settling) is { } notReady && !(IsOfflineMode() && settling != null))
        {
            AbortStart(notReady);
            return;
        }

        RunEndReason = null;
        DiagnosticLog.Info($"[Multiplayer] Peer entering '{scenario.Name}' as {myRole}.");
        // Our own seed, as each client rolls: a peer's bot replays the host's rolls from its
        // replay state, never from a stream it shares with the host.
        peerRunParams = new RunScenarioParams(scenario, new LobbyPartyProvider(this, isPeer: true), null, Session.SelectedWaymark, NextSeed(),
            Rotation: RotationPicks.For);
        if (peerNatives == null)
        {
            peerNatives = PeerNatives.Install();
            peerNatives.Gained += OnOwnGain;
        }
        if (replay == null)
        {
            replay = new PacketReplay(peerNatives, Plugin.Game.World, myRole);
            replay.Copied += (local, host) => ActorReplayed?.Invoke(local, host);
        }
        replay.MirrorStatuses = scenario is IMultiplayerReplayable { MirrorsHostStatuses: true };
        earlyPackets.Clear();
        reportedAttacks.Clear();
        reportedStatuses.Clear();
        peerEnteredInstance = false;
        peerRunStarted = false;
        peerEntryQueued = true;
        endAfterPeerEntry = null;
        StopDebugBotReplay();
        running = true;
        if (inZone)
        {
            Plugin.Game.PrepareRun(peerRunParams, OnPeerStageSet);
            return;
        }
        EnterOnceClear(() =>
        {
            // Ended while the entry waited: OnPeerStageSet acts on it as on any queued entry.
            if (!running)
            {
                OnPeerStageSet("the run ended before the entry");
                return;
            }
            Plugin.Game.ZoneIn(zone, SessionMode.Peer, refusal =>
            {
                if (refusal != null) OnPeerStageSet(refusal);
                else if (peerRunParams is { } p) Plugin.Game.PrepareRun(p, OnPeerStageSet);
            });
        });
    }

    private void OnPeerStageSet(string? refusal)
    {
        peerEntryQueued = false;
        var end = endAfterPeerEntry;
        endAfterPeerEntry = null;
        if (!running)
        {
            // Ended while the entry was queued: what the end would have done had it come after.
            if (refusal != null) return;
            if (end == false) Plugin.Game.Reset();
            else if (Plugin.Game.World.Map.IsInInstance) LeavePeerStay();
            return;
        }
        if (refusal != null)
        {
            running = false;
            AbortStart(refusal);
            return;
        }
        peerNatives?.TagSeats(Plugin.Game.World.Party, RemoteSeats());
        TagBotSeats();
        peerEnteredInstance = true;
        lastSelfPose = null;
        DiagnosticLog.Info("[Multiplayer] Peer is in the zone with the party seated -- telling the host.");
        foreach (var packet in earlyPackets) replay?.Apply(packet);
        earlyPackets.Clear();
        _ = Send(new EnteredMessage(MyPeerId));
    }

    // Idempotent: a fresh start delivers both LobbyState(Started) and StartMessage. A peer that
    // wasn't there for the Enter waits for the next run: the run so far reached it as packets
    // it never got. A lobby broadcast from before the host's run is up carries no clock.
    private void OnStartReceived(RunClockState? clock, float? arenaRadius)
    {
        if (IsHost || peerRunStarted || clock is null) return;
        if (!running || !peerEnteredInstance || peerRunParams is not { } p) return;
        peerRunStarted = true;
        peerRunStartPending = true;
        // The packets behind this say it afresh.
        shownKnown = false;
        var receivedAt = dispatchingArrivedAt;
        if (peerNatives != null) peerNatives.HostOwnsArena = true;
        // Before the run starts, so its PlacePlayer, and the Reset that ends it, bring our player
        // back inside the host's ring as the host does its own; the host's fence alone kills.
        if (NetGuard.ArenaRadius(arenaRadius) is { } radius)
        {
            Plugin.Game.World.EnforceArenaBoundary(new CircleArena(radius));
            Plugin.Game.World.LowerArenaBoundary();
        }
        Plugin.Game.StartScenario(p, refusal => OnPeerStartResolved(refusal, clock, receivedAt));
    }

    // The clock syncs to the host's once the run is up: starting it sets it to zero.
    private void OnPeerStartResolved(string? refusal, RunClockState clock, long receivedAt)
    {
        peerRunStartPending = false;
        if (!running) return;
        if (refusal != null)
        {
            running = false;
            AbortStart(refusal);
            return;
        }
        hostClockAtStart = clock;
        hostClockReceivedAt = receivedAt;
        eventClockSynced = false;
        pingClock = null;
        DiagnosticLog.Info("[Multiplayer] Peer's run is up -- applying the host's packets and sending SelfPose.");
        lastSelfPose = null;
        peerNatives?.TagSeats(Plugin.Game.World.Party, RemoteSeats());
        TagBotSeats();
        TryStartDebugBotReplay();
    }

    private void OnGamePacketsReceived(GamePacketsMessage msg)
    {
        if (IsHost || !running || replay is null) return;
        var packets = NetGuard.Cap(msg.Packets, NetGuard.MaxPacketsPerMessage);
        if (!peerEnteredInstance)
        {
            if (earlyPackets.Count + packets.Count <= NetGuard.MaxQueuedMessages) earlyPackets.AddRange(packets);
            return;
        }
        if (!Plugin.Game.World.Map.IsInInstance) return;
        if (msg.Clock is { } clock) (shownRunTime, shownKnown) = (NetGuard.Clamp(clock, 0f, 3600f), true);
        foreach (var packet in packets) replay.Apply(packet);
    }

    // Everything the stay put on this client goes before the zone does: the natives the teardown
    // writes through are the real ones again, so the party's despawn and our own player's
    // restore (life, statuses, afflictions) reach the client.
    private void LeavePeerStay()
    {
        replay?.Clear();
        replay = null;
        peerNatives?.Uninstall();
        peerNatives = null;
        peerEnteredInstance = false;
        peerRunStarted = false;
        if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
    }

    // The players' seats as the host has them; a bot's seat moves with its packets instead.
    private void OnRolesSnapshotReceived(RolesSnapshotMessage snap)
    {
        if (!PeerInStay) return;
        foreach (var r in NetGuard.Cap(snap.Roles, Enum.GetValues<PartyRole>().Length))
            if (r.Role != MyClaimedRole && Plugin.Game.World.Party.Get(r.Role) is SimNetworkPuppet puppet
                && NetGuard.TryPosition(r.X, r.Y, r.Z, out var position))
            {
                puppet.ApplyNetworkPose(position, NetGuard.Rotation(r.Rotation), NetGuard.Velocity(r.VX, r.VZ), r.Jumping);
                puppet.PoseWeaponDrawn = r.WeaponDrawn;
            }
    }

    // Forced moves land on our own character only: every other slot is a puppet the host's
    // poses already place, but for a launch and for a body (OtherPlayer).
    private SimCharacter? OwnMember(PartyRole role, string what)
    {
        if (role != MyClaimedRole) return null;
        if (Plugin.Game.World.Party.Get(role) is { } member) return member;
        DiagnosticLog.Debug($"[Multiplayer] {what} for {role} but that slot is empty locally -- dropping.");
        return null;
    }

    private void OnTeleportReceived(TeleportMessage msg)
    {
        if (!PeerInRun) return;
        if (!NetGuard.TryPosition(msg.X, msg.Y, msg.Z, out var position)) return;
        var placement = new Placement(position, NetGuard.Rotation(msg.Rotation));
        // The dead don't follow their poses.
        if (OtherPlayer(msg.Role) is { Dead: true } body) body.LieAt(placement);
        OwnMember(msg.Role, "Teleport")?.TeleportTo(placement);
    }

    private SimNetworkPuppet? OtherPlayer(PartyRole role) => role == MyClaimedRole ? null : Plugin.Game.World.Party.Get(role) as SimNetworkPuppet;

    private void OnLaunchReceived(LaunchMessage msg)
    {
        if (!PeerInRun) return;
        if (!NetGuard.TryPosition(msg.FromX, msg.FromY, msg.FromZ, out var from) || !NetGuard.TryPosition(msg.X, msg.Y, msg.Z, out var to)) return;
        OtherPlayer(msg.Role)?.Fly(new ForcedMove.Launch(from, to, msg.GimmickJump, msg.PastTheEdge));
        OwnMember(msg.Role, "Launch")?.LaunchTo(from, to, msg.GimmickJump, msg.PastTheEdge);
    }

    private void OnCarryReceived(CarryMessage msg)
    {
        if (!PeerInRun) return;
        if (!NetGuard.TryPosition(msg.X, msg.Y, msg.Z, out var destination)) return;
        OwnMember(msg.Role, "Carry")?.CarryTo(destination, msg.Timeline);
    }

    private void OnPushReceived(PushMessage msg)
    {
        if (!PeerInRun) return;
        if (OwnMember(msg.Role, "Push") is not { } member) return;
        var heading = NetGuard.Rotation(msg.Heading);
        var distance = NetGuard.Clamp(msg.Distance, 0f, 200f);
        if (msg.DurationSeconds > 0f)
            member.Push(heading, distance, NetGuard.Clamp(msg.DurationSeconds, 0.01f, 60f));
        else if (msg.Speed > 0f)
            member.Push(heading, distance, distance / NetGuard.Clamp(msg.Speed, 0.01f, 500f));
    }

    private void OnMarchReceived(MarchMessage msg)
    {
        if (!PeerInRun) return;
        if (!NetGuard.TryPosition(msg.X, msg.Y, msg.Z, out var destination)) return;
        OwnMember(msg.Role, "March")?.MarchTo(destination, NetGuard.Clamp(msg.Speed, 0.01f, 50f));
    }

    private void OnWalkReceived(WalkMessage msg)
    {
        if (!PeerInRun) return;
        OwnMember(msg.Role, "Walk")?.Walk(NetGuard.Rotation(msg.Heading), NetGuard.Clamp(msg.Distance, 0f, 200f), NetGuard.Clamp(msg.Speed, 0f, 20f));
    }

    private void OnFollowReceived(FollowMessage msg)
    {
        if (!PeerInRun) return;
        if (OwnMember(msg.Role, "Follow") is not { } me) return;
        var target = msg.TargetRole is { } role ? Plugin.Game.World.Party.Get(role) : replay?.MirrorOfHost(msg.TargetEnemy);
        DiagnosticLog.Info($"[Multiplayer] Peer: {msg.Role} {(target == null ? "released from follow" : $"following {msg.TargetRole?.ToString() ?? $"enemy 0x{msg.TargetEnemy:X}"} at {msg.Speed:F1}y/s")}.");
        // Only forced follows are ever sent (see RemoteMotion.ForceFollow).
        me.ForceFollow(target, NetGuard.Clamp(msg.Speed, 0f, 20f));
    }

    private void OnRoleKilledReceived(RoleKilledMessage msg)
    {
        if (!PeerInRun) return;
        var cause = NetGuard.Clean(msg.Cause);
        DiagnosticLog.Info($"[Multiplayer] {msg.Role} killed: {cause}");
        if (Plugin.Game.World.Party.Get(msg.Role) is ISimPartyMember member)
            Plugin.Game.Kill(member, cause);
        else
            DiagnosticLog.Debug($"[Multiplayer] RoleKilled for {msg.Role} but that slot isn't an ISimPartyMember locally -- dropping.");
    }

    // Not PeerInRun: a run the host ends is reviewed as it goes.
    private void OnPullReviewReceived(PullReviewMessage msg)
    {
        if (MyClaimedRole is not { } role) return;
        if (ReviewGuard.Checked(msg.Review) is not { } review)
        {
            DiagnosticLog.Warn("[Multiplayer] Peer: the host's review of the pull is malformed -- dropping it.");
            return;
        }
        ReviewLog.Write(review, role);
        Plugin.Pulls.Add(review, role, run: null);
    }

    // The hit's ActionEffect already carried the knockback entry, which this client's own player
    // acts on; the forced move holds a debug bot's walk for it, or pushes for a row the client
    // leaves to the server.
    private void OnKnockbackReceived(KnockbackMessage msg)
    {
        if (!PeerInRun) return;
        if (!NetGuard.TryPosition(msg.SourceX, msg.SourceY, msg.SourceZ, out var source)) return;
        OwnMember(msg.Role, "Knockback")?.Knockback(source, msg.Row);
    }

    private void OnEndReceived(EndMessage msg)
    {
        if (IsHost) return;
        DiagnosticLog.Info($"[Multiplayer] Peer received EndMessage (ReturnedToInn={msg.ReturnedToInn}, Reason={msg.Reason ?? "none"}).");
        if (NetGuard.Clean(msg.Reason) is { Length: > 0 } reason) AnnounceRunEnded(reason);
        running = false;
        peerRunStarted = false;
        EndStartHold("the run ended");
        StopDebugBotReplay();
        replay?.Clear();
        // Leave() assumes a zone was entered: an end that beats our queued entry is acted on by
        // OnPeerStageSet once the entry completes.
        if (peerEntryQueued)
        {
            endAfterPeerEntry = msg.ReturnedToInn;
            DiagnosticLog.Info("[Multiplayer] EndMessage received while our zone entry is queued -- acting on it once it completes.");
            return;
        }
        if (!Plugin.Game.World.Map.IsInInstance) return;
        if (msg.ReturnedToInn) LeavePeerStay();
        else Plugin.Game.Reset();
    }
}
