using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Network;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    // ---- Message pump -------------------------------------------------------

    // Queued and drained in Tick rather than one Framework.Run per message: Dalamud's task
    // scheduler doesn't run pending tasks in insertion order, and wire order matters.
    private readonly ConcurrentQueue<(MpMessage Message, bool IsFromHost, uint SenderId, Guid SenderPeerId, long ArrivedAt)> pendingMessages = new();
    private int pendingMessageCount;
    private long droppedQueuedMessages;
    // When the message being dispatched came in: a Start's or ping's clock is the host's from
    // then, and the wait for the frame that takes it, a hitch's included, is the host's time too.
    private long dispatchingArrivedAt;

    private void OnMessageReceivedOffThread(MpMessage message, bool isFromHost, uint senderId, Guid senderPeerId)
    {
        if (Interlocked.Increment(ref pendingMessageCount) > NetGuard.MaxQueuedMessages)
        {
            Interlocked.Decrement(ref pendingMessageCount);
            if (Interlocked.Increment(ref droppedQueuedMessages) % 1000 == 1)
                DiagnosticLog.Warn($"[Multiplayer] Inbound queue is over {NetGuard.MaxQueuedMessages} deep -- dropping messages (total {Interlocked.Read(ref droppedQueuedMessages)}).");
            return;
        }
        pendingMessages.Enqueue((message, isFromHost, senderId, senderPeerId, Time.GetTimestamp()));
    }

    // A poses snapshot directly followed by another is skipped: under a bad connection they back
    // up and would replay as a burst. The packets never are: each is an event.
    private void DrainPendingMessages()
    {
        var budget = NetGuard.MaxMessagesPerDrain;
        while (budget-- > 0 && !peerRunStartPending && pendingMessages.TryDequeue(out var entry))
        {
            Interlocked.Decrement(ref pendingMessageCount);
            NoteTaken(entry.SenderPeerId, entry.ArrivedAt);
            if (entry.Message is RolesSnapshotMessage && pendingMessages.TryPeek(out var next) && next.Message is RolesSnapshotMessage)
                continue;
            if (!TakeFromStream(entry.Message, entry.SenderPeerId)) continue;
            dispatchingArrivedAt = entry.ArrivedAt;
            Dispatch(entry.Message, entry.IsFromHost, entry.SenderId, entry.SenderPeerId);
        }
    }

    // The ReferenceEquals guard drops events from superseded clients, and a manual Leave
    // (which nulls `relay` first) never gets past it.
    private void OnDisconnectedOffThread(IRelayConnection source, Exception? failure)
        => Plugin.Framework.Run(() =>
        {
            if (!ReferenceEquals(relay, source)) return;
            var state = LinkDiagnostics(source);
            source.Dispose();
            relay = null;
            Interlocked.Exchange(ref helloSentMs, 0);
            if (IsHost && SessionCode == null && hostFallbacks.TryDequeue(out var next))
            {
                DiagnosticLog.Warn($"[Multiplayer] Couldn't host at {RelayUrl} ({failure?.Message}) -- trying {next}.");
                HostSessionCore(next);
                return;
            }
            if (!IsHost && !everHeardFromHost && !joinRedirected && SessionCode != null
                && failure is RelaySessionRejectedException { MovedTo: { } movedTo } && RelayGroup.IsRelayAddress(movedTo))
            {
                DiagnosticLog.Info($"[Multiplayer] Session {SessionCode} is at {movedTo} -- joining there.");
                JoinSessionCore(movedTo, SessionCode, redirected: true);
                return;
            }
            disconnectedSinceMs ??= NowMs;
            if (failure != null)
            {
                DiagnosticLog.Warn($"[Multiplayer] Disconnected: {failure.Message} ({state})");
                ConnectionError = failure.Message;
            }
            else
            {
                DiagnosticLog.Info($"[Multiplayer] Disconnected (no failure reported -- socket just closed) ({state}).");
            }
            LobbyChanged?.Invoke();
            BeginReconnect();
        });

    // Others the relay removed alongside a ban (same address). They leave without a
    // SessionEnded, so without this the host would keep them seated. Queued with the messages,
    // so it lands after anything they sent before the ban and a late Hello can't re-seat them.
    private sealed record RelayRemovedPeers(IReadOnlyList<Guid> Removed) : MpMessage;

    private void OnPeersRemovedOffThread(IRelayConnection source, IReadOnlyList<Guid> removed)
        => OnMessageReceivedOffThread(new RelayRemovedPeers(removed), false, 0, Guid.Empty);

    private void Dispatch(MpMessage message, bool isFromHost, uint senderId, Guid senderPeerId)
    {
        // One bad message must not take down the tick.
        try
        {
            DispatchCore(message, isFromHost, senderId, senderPeerId);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Multiplayer] Error handling {message.GetType().Name}: {e}");
        }
    }

    // Host-only: the relay connection each peer was last heard on.
    private readonly Dictionary<Guid, uint> peerConnectionIds = new();

    // How long after a peer registers a leave is treated as having crossed that rejoin. Sized
    // for a network race, not for a player who joins and immediately leaves again.
    private const long RejoinGraceMs = 2000;

    // A peer's report names the host's own enemy by entity id.
    private static SimEnemy? LiveEnemy(uint entityId)
        => Plugin.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.EntityId == entityId);

    // Host-driven state is applied only once this run's zone entry is done; outside one it would
    // act on the real inn.
    private bool PeerInRun => running && PeerInStay;

    // From this run's zone entry until the stay ends: the party stands in the zone between runs too.
    private bool PeerInStay => !IsHost && peerEnteredInstance && Plugin.Game.World.Map.IsInInstance;

    private bool HostInStay => IsHost && InSession && Plugin.Game.Mode == SessionMode.Host
                               && Plugin.Game.World.Map.IsInInstance && Plugin.Game.World.Party.Player != null;

    private void DispatchCore(MpMessage message, bool isFromHost, uint senderId, Guid senderPeerId)
    {
        if (message is RelayRemovedPeers notice)
        {
            if (!IsHost) return;
            foreach (var peerId in notice.Removed)
            {
                if (!Session.Names.ContainsKey(peerId)) continue;
                DiagnosticLog.Info($"[Multiplayer] Relay removed {Session.NameOf(peerId)} ({peerId}) along with a banned player on the same network.");
                RemovePeer(peerId);
            }
            return;
        }
        if (message is IHostOnlyMessage && !isFromHost)
        {
            DiagnosticLog.Warn($"[Multiplayer] Dropped {message.GetType().Name} -- relay says it wasn't from the host.");
            return;
        }
        if (IsHost && message is IPeerMessage { PeerId: var claimedId })
        {
            // The relay stamps each message with the identity it derived from the sender's
            // secret, and RelayWire.Validate already refused a mismatch; checked again here.
            if (claimedId != senderPeerId)
            {
                DiagnosticLog.Warn($"[Multiplayer] Dropped {message.GetType().Name} claiming to be {Session.NameOf(claimedId)} ({claimedId}) from {senderPeerId}.");
                return;
            }
            if (peerConnectionIds.TryGetValue(claimedId, out var bound) && bound != senderId)
                DiagnosticLog.Info($"[Multiplayer] {Session.NameOf(claimedId)} reconnected on connection #{senderId} (was #{bound}).");
            peerConnectionIds[claimedId] = senderId;
            if (bannedPeers.ContainsKey(claimedId))
            {
                // Repeat the kick and the relay ban for a banned client that rejoins or never got it.
                if (message is HelloMessage)
                {
                    _ = Send(new KickMessage(claimedId, Banned: true));
                    _ = relay?.ModerateAsync("ban", claimedId);
                }
                return;
            }
        }
        if (!IsHost && isFromHost)
        {
            lastHostMessageMs = NowMs;
            everHeardFromHost = true;
            hostHeardOnLink = true;
        }

        switch (message)
        {
            case HelloMessage hello when IsHost:
            {
                if (!Session.Names.ContainsKey(hello.PeerId) && Session.Names.Count >= NetGuard.MaxSessionPeers)
                {
                    DiagnosticLog.Warn($"[Multiplayer] Ignoring Hello from {hello.PeerId} -- roster already holds {NetGuard.MaxSessionPeers} peers.");
                    break;
                }
                peerLastSeenMs[hello.PeerId] = NowMs;
                peerLastHelloMs[hello.PeerId] = NowMs;
                answeredPingMs[hello.PeerId] = PingClockMs();
                var build = new PeerBuildInfo(NetGuard.Clean(hello.Version), NetGuard.Clean(hello.Checksum));
                Session.Names[hello.PeerId] = NetGuard.Clean(hello.DisplayName);
                Session.Builds[hello.PeerId] = build;
                Session.Jobs[hello.PeerId] = NetGuard.ClassJob(hello.ClassJob);
                if (NetGuard.Look(hello.Look, Session.NameOf(hello.PeerId)) is { } look) Session.Looks[hello.PeerId] = look;
                else Session.Looks.Remove(hello.PeerId);
                SetDebugBot(hello.PeerId, hello.DebugBot);
                DiagnosticLog.Info($"[Multiplayer] Hello from {hello.PeerId} ({Session.NameOf(hello.PeerId)}), build {build.Version} ({build.ShortChecksum}), mismatch={IsVersionMismatched(hello.PeerId)}, debug bot={hello.DebugBot}.");
                // Before the lobby state, which a fresh join takes as its first message.
                if (stream != null) Transmit(stream.Hello(hello.PeerId, hello.StreamEpoch, hello.StreamReceived));
                BroadcastLobbyState();
                lastRoles = null;
                break;
            }
            case ClaimRoleMessage claim when IsHost:
                peerLastSeenMs[claim.PeerId] = NowMs;
                if (!Enum.IsDefined(claim.Role))
                {
                    DiagnosticLog.Warn($"[Multiplayer] Dropped a claim for role {(int)claim.Role} from {Session.NameOf(claim.PeerId)} -- no such role.");
                    break;
                }
                ApplyClaim(claim.PeerId, claim.Role);
                break;
            case ReleaseRoleMessage release when IsHost:
                peerLastSeenMs[release.PeerId] = NowMs;
                ApplyRelease(release.PeerId);
                break;
            case SelfPoseMessage pose when IsHost:
                peerLastSeenMs[pose.PeerId] = NowMs;
                OnSelfPoseReceived(pose);
                break;
            case PongMessage pong when IsHost:
                peerLastSeenMs[pong.PeerId] = NowMs;
                peerLatencyMs[pong.PeerId] = PingClockMs() - pong.SentAtMs;
                answeredPingMs[pong.PeerId] = Math.Max(answeredPingMs.GetValueOrDefault(pong.PeerId), Math.Min(pong.SentAtMs, PingClockMs()));
                if (stream?.Pong(pong.PeerId, pong.SentAtMs, pong.StreamEpoch, pong.StreamSent, pong.StreamReceived) is { } askPeer) Transmit(askPeer);
                break;
            case StreamGapMessage gap when IsHost:
                if (stream?.Resend(gap.PeerId, gap.From) is not { } again) break;
                NoteResend(gap.PeerId, gap.From, again);
                if (again.Count == 0) break;
                Transmit(again);
                // A resent Start carries the clock it first left with; a ping behind it brings the
                // peer's run up to ours now rather than at the next one.
                pingTimer = PingIntervalSeconds;
                break;
            case StreamGapMessage gap when gap.PeerId == MyPeerId:
                if (stream == null) break;
                var missed = stream.Resend(senderPeerId, gap.From);
                NoteResend(senderPeerId, gap.From, missed);
                Transmit(missed);
                break;
            case StreamLostMessage lost when IsHost:
                DiagnosticLog.Warn($"[Multiplayer] {Session.NameOf(lost.PeerId)} no longer has the messages this host missed -- going on from #{lost.Next}.");
                stream?.Lost(lost.PeerId, lost.Next, lost.Epoch);
                break;
            case StreamLostMessage lost when lost.PeerId == MyPeerId:
                OnHostStreamLost(senderPeerId, lost.Next);
                break;
            case StreamStateMessage state when !IsHost && state.PeerId == MyPeerId:
                if (stream?.State(senderPeerId, state.StreamEpoch, state.Sent, state.Received) is not { Count: > 0 } unheard) break;
                NoteResend(senderPeerId, state.Received + 1, unheard);
                Transmit(unheard);
                break;
            case ActedMessage acted when IsHost:
                OnPeerActed(acted);
                break;
            case PeerAppliedStatusMessage applied when IsHost:
                OnPeerAppliedStatus(applied);
                break;
            // Mitigation reports put statuses on the host's own characters: seated peers only,
            // known ids only, durations clamped.
            case PeerAppliedRoleStatusMessage applied when IsHost:
            {
                var who = Session.NameOf(applied.PeerId);
                if (Session.RoleOf(applied.PeerId) is not { } reporter) break;
                var sprint = applied.StatusId == JobActions.SprintStatus;
                if (!HostReport.IsReported(applied.StatusId))
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported role status {applied.StatusId}, which the host doesn't act on -- dropping.");
                    break;
                }
                var duration = NetGuard.Clamp(applied.Duration, 0f, NetGuard.MaxMitigationSeconds);
                foreach (var role in NetGuard.Cap(applied.Roles, 8).Where(Enum.IsDefined))
                {
                    // Sprint is only ever a player's own.
                    if (sprint && role != reporter) continue;
                    if (Plugin.Game.World.Party.Get(role) is not { } member)
                    {
                        DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported status {applied.StatusId} on role {role}, but that slot is empty -- dropping.");
                        continue;
                    }
                    var status = member.AddReportedStatus(applied.StatusId, duration, applied.Param);
                    if (applied.LandsIn is { } landsIn) status.StartIn(NetGuard.Clamp(landsIn, 0f, MaxLandsIn));
                    if (Plugin.Game.World.Party.Get(reporter) is { } presser) status.ShownAsFrom(presser);
                    DiagnosticLog.Info($"[Multiplayer] Host: applied {who}'s reported status {applied.StatusId} (duration={duration:F1}) to role {role}.");
                }
                break;
            }
            // Only a tank's own provoke, on enemies the host knows.
            case PeerProvokedEnemyMessage provoked when IsHost:
            {
                var who = Session.NameOf(provoked.PeerId);
                if (Session.RoleOf(provoked.PeerId) is not { } role || Plugin.Game.World.Party.Get(role) is not { } member
                    || member is not ISimPartyMember seat) break;
                if (!Enmity.KnowsProvoke(seat.ClassJob))
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported a provoke from role {role}, whose job has no Provoke -- dropping.");
                    break;
                }
                foreach (var entityId in NetGuard.Cap(provoked.Enemies, NetGuard.MaxReportedEnemies))
                {
                    if (LiveEnemy(entityId) is not { } enemy)
                    {
                        DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported provoking unknown enemy 0x{entityId:X} -- dropping.");
                        continue;
                    }
                    enemy.Provoke(member);
                    DiagnosticLog.Info($"[Multiplayer] Host: {who} (role {role}) provoked enemy 0x{entityId:X}.");
                }
                break;
            }
            case PeerAttackedEnemyMessage attacked when IsHost:
            {
                var who = Session.NameOf(attacked.PeerId);
                if (Session.RoleOf(attacked.PeerId) is not { } role || Plugin.Game.World.Party.Get(role) is not { } member) break;
                if (LiveEnemy(attacked.Enemy) is not { } enemy)
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported attacking unknown enemy 0x{attacked.Enemy:X} -- dropping.");
                    break;
                }
                enemy.NoteAttack(member);
                DiagnosticLog.Info($"[Multiplayer] Host: {who} (role {role}) attacked enemy 0x{attacked.Enemy:X}.");
                break;
            }
            case PeerGainedMessage gained when IsHost:
                OnPeerGained(gained);
                break;
            // Only a cleanser's own press.
            case PeerDispelledMessage dispelled when IsHost:
            {
                var who = Session.NameOf(dispelled.PeerId);
                if (Session.RoleOf(dispelled.PeerId) is not { } casterRole || !Enum.IsDefined(dispelled.Role)
                    || Plugin.Game.World.Party.Get(casterRole) is not ISimPartyMember caster) break;
                if (!Esuna.CanCleanse(caster.ClassJob))
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported a cleanse from role {casterRole}, whose job has none -- dropping.");
                    break;
                }
                if (Plugin.Game.World.Party.Get(dispelled.Role) is not { } member)
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported a cleanse on role {dispelled.Role}, but that slot is empty -- dropping.");
                    break;
                }
                if (dispelled.LandsIn is { } landsIn) DispelEffect.Dispel(member, NetGuard.Clamp(landsIn, 0f, MaxLandsIn));
                else DispelEffect.Dispel(member);
                DiagnosticLog.Info($"[Multiplayer] Host: {who} (role {casterRole}) cleansed role {dispelled.Role}.");
                break;
            }
            case PeerClearedRoleStatusMessage { StatusOff: true } off when IsHost:
                OnPeerStatusOff(off);
                break;
            case PeerClearedRoleStatusMessage cleared when IsHost:
            {
                var who = Session.NameOf(cleared.PeerId);
                if (Session.RoleOf(cleared.PeerId) is not { } role) break;
                if (Plugin.Game.World.Party.Get(role) is not { } member)
                {
                    DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported statuses cleared off role {role}, but that slot is empty -- dropping.");
                    break;
                }
                foreach (var statusId in NetGuard.Cap(cleared.StatusIds, Mitigation.ByStatusId.Count))
                {
                    if (!Mitigation.ByStatusId.ContainsKey(statusId))
                    {
                        DiagnosticLog.Warn($"[Multiplayer] Host: {who} reported clearing status {statusId}, which is no known mitigation -- dropping.");
                        continue;
                    }
                    member.RemoveStatus(statusId);
                    DiagnosticLog.Info($"[Multiplayer] Host: {who}'s own press cleared status {statusId} off role {role}.");
                }
                break;
            }

            case LobbyStateMessage lobby when !IsHost:
                Session.ApplyLobbyState(lobby);
                TagBotSeats();
                NoteHelloAcknowledged();
                ApplyHostScenarioSettings();
                ApplyHostActionSettings();
                LobbyChanged?.Invoke();
                // A StartMessage lost on the way still starts a peer that has entered;
                // OnStartReceived is idempotent.
                if (lobby.Started && MyClaimedRole != null)
                    OnStartReceived(lobby.Clock, lobby.ArenaRadius);
                break;
            case EnterMessage enter when !IsHost:
                OnEnterReceived(enter);
                break;
            case EnteredMessage entered when IsHost:
                if (pendingEntered?.Remove(entered.PeerId) == true)
                    DiagnosticLog.Info($"[Multiplayer] {Session.NameOf(entered.PeerId)} is in the zone ({pendingEntered.Count} to go).");
                if (HostInStay) ResendSocialState();
                break;
            case StartMessage start when !IsHost:
                OnStartReceived(start.Clock, start.ArenaRadius);
                break;
            case GamePacketsMessage packets when !IsHost:
                OnGamePacketsReceived(packets);
                break;
            case ReadyCheckRequestMessage request when IsHost:
                OnReadyCheckRequest(request);
                break;
            case ReadyCheckMessage check when !IsHost:
                ShowReadyCheck(check);
                break;
            case StartCheckMessage when !IsHost:
                // Asked ahead of this run's end (StopAndStart): the Start behind it holds.
                if (!PeerInRun) BeginStartHold();
                startCheckReplyWaited = 0f;
                AnswerStartCheck(0f);
                break;
            case StartCheckResponseMessage resp when IsHost:
                DiagnosticLog.Info($"[Multiplayer] StartCheck reply from {Session.NameOf(resp.PeerId)}: ready={resp.Ready}{(resp.Reason is { } r ? $" ({NetGuard.Clean(r)})" : "")}.");
                OnStartCheckAnswer(resp.PeerId, resp.Ready ? null : NetGuard.Clean(resp.Reason) is { Length: > 0 } cleaned ? cleaned : "not ready");
                break;
            // Ending the run beats simulating around a player who never entered.
            case StartAbortMessage abort when IsHost:
            {
                var who = Session.NameOf(abort.PeerId);
                var reason = $"{who} couldn't start: {NetGuard.Clean(abort.Reason)}";
                DiagnosticLog.Warn($"[Multiplayer] {reason} -- ending the run for everyone.");
                if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
                BroadcastRunEnded(returnedToInn: true, reason);
                break;
            }
            case RolesSnapshotMessage rolesSnap when !IsHost:
                OnRolesSnapshotReceived(rolesSnap);
                break;
            case RoleKilledMessage killed when !IsHost:
                OnRoleKilledReceived(killed);
                break;
            case PullReviewMessage reviewed when !IsHost:
                OnPullReviewReceived(reviewed);
                break;
            case KnockbackMessage kb when !IsHost:
                OnKnockbackReceived(kb);
                break;
            case TeleportMessage teleport when !IsHost:
                OnTeleportReceived(teleport);
                break;
            case PushMessage push when !IsHost:
                OnPushReceived(push);
                break;
            case CarryMessage carry when !IsHost:
                OnCarryReceived(carry);
                break;
            case LaunchMessage launch when !IsHost:
                OnLaunchReceived(launch);
                break;
            case FollowMessage follow when !IsHost:
                OnFollowReceived(follow);
                break;
            case MarchMessage march when !IsHost:
                OnMarchReceived(march);
                break;
            case WalkMessage walk when !IsHost:
                OnWalkReceived(walk);
                break;
            case EndMessage end when !IsHost:
                OnEndReceived(end);
                break;
            case PingMessage ping when !IsHost:
            {
                var (epoch, sent, received) = stream?.PongFields(senderPeerId) ?? (0, 0, -1);
                Transmit(new PongMessage(MyPeerId, ping.SentAtMs, epoch, sent, received));
                var ours = NetGuard.Cap(ping.StreamReceived, NetGuard.MaxSessionPeers).FirstOrDefault(c => c?.PeerId == MyPeerId);
                if (stream?.Ping(senderPeerId, ping.StreamSent, ours) is { } askHost) Transmit(askHost);
                if (peerRunStarted && ping.Clock is { } clock) pingClock = (clock, dispatchingArrivedAt);
                break;
            }
            case PeerStatusMessage status when !IsHost:
                peerStatuses.Clear();
                foreach (var (id, entry) in status.Statuses)
                    peerStatuses[id] = entry;
                if (peerStatuses.GetValueOrDefault(MyPeerId)?.LatencyMs is { } roundTrip)
                {
                    roundTripsMs.Enqueue(NetGuard.Clamp(roundTrip, 0f, 4000f));
                    while (roundTripsMs.Count > LeadRoundTrips) roundTripsMs.Dequeue();
                }
                break;
            // The host leaving ends the session for everyone; a departing peer only shrinks
            // the roster.
            case SessionEndedMessage ended when ended.PeerId == Session.HostId && isFromHost:
            {
                var who = Session.NameOf(ended.PeerId); // before LeaveSessionInternal wipes Session
                DiagnosticLog.Info($"[Multiplayer] Host {who} left -- session ending for the whole group.");
                // IsInInstance, not running: a Reset clears running while staying in-instance.
                if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
                LeaveSessionInternal(notifyOthers: false);
                SessionEndReason = $"{who} left -- session ended.";
                LobbyChanged?.Invoke();
                break;
            }
            case SessionEndedMessage ended when IsHost:
            {
                // A leave sent on the way out can still be in flight when the same peer comes
                // back. Right after a Hello it is held until the peer's silence confirms it.
                var sinceHello = NowMs - peerLastHelloMs.GetValueOrDefault(ended.PeerId, long.MinValue / 2);
                if (sinceHello < RejoinGraceMs)
                {
                    DiagnosticLog.Info($"[Multiplayer] Holding a leave from {Session.NameOf(ended.PeerId)} -- they registered {sinceHello}ms ago, so it may have crossed their rejoin.");
                    deferredLeaveMs[ended.PeerId] = NowMs;
                    break;
                }
                RemovePeer(ended.PeerId);
                break;
            }
            // Everyone else learns of it from the lobby state broadcast alongside.
            case KickMessage kick when !IsHost && kick.PeerId == MyPeerId:
                DiagnosticLog.Info($"[Multiplayer] {(kick.Banned ? "Banned" : "Removed")} from the session by the host.");
                if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
                LeaveSessionInternal(notifyOthers: false);
                SessionEndReason = kick.Banned
                    ? "You were banned from the session by the host."
                    : "You were removed from the session by the host.";
                LobbyChanged?.Invoke();
                break;
            // Only a seated peer can end the run for everyone.
            case ResetRequestMessage req when IsHost && Session.RoleOf(req.PeerId) != null:
                DiagnosticLog.Info($"[Multiplayer] {Session.NameOf(req.PeerId)} requested a reset.");
                Plugin.Game.Reset();
                break;
            // IsInInstance, not running: Leave must still work after a Reset.
            case LeaveRequestMessage req when IsHost && Session.RoleOf(req.PeerId) != null:
                DiagnosticLog.Info($"[Multiplayer] {Session.NameOf(req.PeerId)} requested to leave the instance.");
                if (Plugin.Game.World.Map.IsInInstance)
                    Plugin.Game.Leave();
                // Unconditional, or the requester's own Leave button waits forever.
                BroadcastRunEnded(returnedToInn: true);
                break;
            case EmotedMessage emoted when IsHost:
                OnPeerEmoted(emoted);
                break;
            case EmoteLoopMessage loop when IsHost:
                OnPeerEmoteLoop(loop);
                break;
            case PlayerEmotedMessage emoted when !IsHost && PeerInStay:
                ShowEmote(emoted.Role, emoted.EmoteId, emoted.Target, emoted.Silent);
                break;
            case PlayerEmoteLoopMessage loop when !IsHost && PeerInStay:
                HoldLoop(loop.Role, loop.Mode, loop.Param);
                break;
            case MarkingEditMessage edit when IsHost:
                OnPeerMarkingEdit(edit);
                break;
            case MarkingStateMessage marking when !IsHost:
                ApplyMarkingState(marking);
                break;
            case PartyChatMessage chat when IsHost:
                OnPeerChat(chat);
                break;
            case PartyChatLineMessage line when !IsHost:
                ShowChatLine(line.PeerId, line.Text);
                break;
            case AnnouncementMessage announcement when PeerInRun:
                Plugin.Game.World.Announce(NetGuard.Clean(announcement.Text));
                break;
            // Every IMultiplayerReplayable scenario routes through these two cases.
            case MpMessage genericMsg when !IsHost && genericMsg is IScenarioReplayStateMessage:
                pendingGenericReplayState = genericMsg;
                (TryResolveScenario() as IMultiplayerReplayable)?.Hear(genericMsg);
                Plugin.Game.HeardOfTheRun();
                TryStartDebugBotReplay();
                break;
            // Without a shadow state yet, nothing needs the update.
            case MpMessage midRunUpdate when !IsHost && midRunUpdate is IScenarioMidRunUpdateMessage:
                if (debugShadowStateGeneric != null && TryResolveScenario() is IMultiplayerReplayable replayable)
                    replayable.ApplyMidRunUpdate(debugShadowStateGeneric, midRunUpdate);
                break;
        }
    }
}
