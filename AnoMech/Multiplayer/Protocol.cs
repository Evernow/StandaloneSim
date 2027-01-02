using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.M12s;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Dsr.P3Nidhogg;
using AnoMech.Scenarios.Dsr.P6WrothFlames;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P4BlueScreen;
using AnoMech.Scenarios.Top.P6AlphaOmega;
using AnoMech.Scenarios.Umad.P1TeleTrouncing;
using AnoMech.Scenarios.Umad.P2Forsaken;
using AnoMech.Scenarios.Umad.P3BlackHole;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Multiplayer;

// Wire format; the relay is a per-session broadcaster that knows nothing of it. Positions are
// flattened to floats: System.Text.Json doesn't serialize Vector3's fields without a converter.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "t", UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FallBackToBaseType)]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(LobbyStateMessage), "lobby")]
[JsonDerivedType(typeof(ClaimRoleMessage), "claim")]
[JsonDerivedType(typeof(ReleaseRoleMessage), "release")]
[JsonDerivedType(typeof(EnterMessage), "enter")]
[JsonDerivedType(typeof(EnteredMessage), "entered")]
[JsonDerivedType(typeof(StartMessage), "start")]
[JsonDerivedType(typeof(StartCheckMessage), "startCheck")]
[JsonDerivedType(typeof(StartCheckResponseMessage), "startCheckResponse")]
[JsonDerivedType(typeof(StartAbortMessage), "startAbort")]
[JsonDerivedType(typeof(SelfPoseMessage), "pose")]
[JsonDerivedType(typeof(GamePacketsMessage), "packets")]
[JsonDerivedType(typeof(RolesSnapshotMessage), "rolesSnapshot")]
[JsonDerivedType(typeof(RoleKilledMessage), "killed")]
[JsonDerivedType(typeof(PullReviewMessage), "pullReview")]
[JsonDerivedType(typeof(KnockbackMessage), "knockback")]
[JsonDerivedType(typeof(TeleportMessage), "teleport")]
[JsonDerivedType(typeof(PushMessage), "push")]
[JsonDerivedType(typeof(CarryMessage), "carry")]
[JsonDerivedType(typeof(LaunchMessage), "launch")]
[JsonDerivedType(typeof(FollowMessage), "follow")]
[JsonDerivedType(typeof(MarchMessage), "march")]
[JsonDerivedType(typeof(WalkMessage), "walk")]
[JsonDerivedType(typeof(EndMessage), "end")]
[JsonDerivedType(typeof(PingMessage), "ping")]
[JsonDerivedType(typeof(PongMessage), "pong")]
[JsonDerivedType(typeof(PeerStatusMessage), "status")]
[JsonDerivedType(typeof(SessionEndedMessage), "sessionEnded")]
[JsonDerivedType(typeof(ResetRequestMessage), "resetRequest")]
[JsonDerivedType(typeof(LeaveRequestMessage), "leaveRequest")]
[JsonDerivedType(typeof(AiReplayStateMessage), "aiReplayState")]
[JsonDerivedType(typeof(P2AiReplayStateMessage), "p2AiReplayState")]
[JsonDerivedType(typeof(P2LockonsUpdateMessage), "p2LockonsUpdate")]
[JsonDerivedType(typeof(AnnouncementMessage), "announcement")]
[JsonDerivedType(typeof(P4AiReplayStateMessage), "p4AiReplayState")]
[JsonDerivedType(typeof(TopP6AlphaOmegaAiReplayStateMessage), "topP6AlphaOmegaAiReplayState")]
[JsonDerivedType(typeof(TopP1ProgramLoopAiReplayStateMessage), "topP1ProgramLoopAiReplayState")]
[JsonDerivedType(typeof(TopP2PartySynergyAiReplayStateMessage), "topP2PsAiReplayState")]
[JsonDerivedType(typeof(TopP3IntermissionAiReplayStateMessage), "topP3IntermissionAiReplayState")]
[JsonDerivedType(typeof(TopP3HelloWorldAiReplayStateMessage), "topP3HelloWorldAiReplayState")]
[JsonDerivedType(typeof(TopP5SigmaAiReplayStateMessage), "topP5SigmaAiReplayState")]
[JsonDerivedType(typeof(TopP5OmegaAiReplayStateMessage), "topP5OmegaAiReplayState")]
[JsonDerivedType(typeof(TopP3MonitorsAiReplayStateMessage), "topP3MonitorsAiReplayState")]
[JsonDerivedType(typeof(UltimatePredationAiReplayStateMessage), "ultimatePredationAiReplayState")]
[JsonDerivedType(typeof(TopP5DeltaAiReplayStateMessage), "topP5DeltaAiReplayState")]
[JsonDerivedType(typeof(TopP4BlueScreenAiReplayStateMessage), "topP4BlueScreenAiReplayState")]
[JsonDerivedType(typeof(UmadP3LimitCutAiReplayStateMessage), "umadP3LimitCutAiReplayState")]
[JsonDerivedType(typeof(UmadP1TeleTrouncingAiReplayStateMessage), "umadP1TeleTrouncingAiReplayState")]
[JsonDerivedType(typeof(UmadP5KefkaAiReplayStateMessage), "umadP5KefkaAiReplayState")]
[JsonDerivedType(typeof(UcobP5ExaflaresAiReplayStateMessage), "ucobP5ExaflaresAiReplayState")]
[JsonDerivedType(typeof(UcobAiReplayStateMessage), "ucobAiReplayState")]
[JsonDerivedType(typeof(UltimateSuppressionAiReplayStateMessage), "ultimateSuppressionAiReplayState")]
[JsonDerivedType(typeof(TeaP1LivingLiquidAiReplayStateMessage), "teaP1LivingLiquidAiReplayState")]
[JsonDerivedType(typeof(TeaI1LimitCutAiReplayStateMessage), "teaI1LimitCutAiReplayState")]
[JsonDerivedType(typeof(TeaP2BjCcAiReplayStateMessage), "teaP2BjCcAiReplayState")]
[JsonDerivedType(typeof(TeaI2TemporalStasisAiReplayStateMessage), "teaI2TemporalStasisAiReplayState")]
[JsonDerivedType(typeof(TeaP3AlexanderPrimeAiReplayStateMessage), "teaP3AlexanderPrimeAiReplayState")]
[JsonDerivedType(typeof(TeaP4PerfectAlexanderAiReplayStateMessage), "teaP4PerfectAlexanderAiReplayState")]
[JsonDerivedType(typeof(FruP1FatebreakerAiReplayStateMessage), "fruP1FatebreakerAiReplayState")]
[JsonDerivedType(typeof(FruP2DiamondDustAiReplayStateMessage), "fruP2DiamondDustAiReplayState")]
[JsonDerivedType(typeof(FruP2LightRampantAiReplayStateMessage), "fruP2LightRampantAiReplayState")]
[JsonDerivedType(typeof(FruP3ApocalypseAiReplayStateMessage), "fruP3ApocalypseAiReplayState")]
[JsonDerivedType(typeof(FruP3UltimateRelativityAiReplayStateMessage), "fruP3UltimateRelativityAiReplayState")]
[JsonDerivedType(typeof(FruP4CrystallizeTimeAiReplayStateMessage), "fruP4CrystallizeTimeAiReplayState")]
[JsonDerivedType(typeof(FruP4DarklitDragonsongAiReplayStateMessage), "fruP4DarklitDragonsongAiReplayState")]
[JsonDerivedType(typeof(FruP5PandoraAiReplayStateMessage), "fruP5PandoraAiReplayState")]
[JsonDerivedType(typeof(M12sAiReplayStateMessage), "m12sAiReplayState")]
[JsonDerivedType(typeof(TopP5DeltaBeyondDefenseUpdateMessage), "topP5DeltaBeyondDefenseUpdate")]
[JsonDerivedType(typeof(FruP4CrystallizeTimeDragonPuddlesUpdateMessage), "fruP4CrystallizeTimeDragonPuddlesUpdate")]
[JsonDerivedType(typeof(TopP4BlueScreenStackTargetsUpdateMessage), "topP4BlueScreenStackTargetsUpdate")]
[JsonDerivedType(typeof(DsrP3NidhoggAiReplayStateMessage), "dsrP3NidhoggAiReplayState")]
[JsonDerivedType(typeof(DsrP3NidhoggDiveTowersUpdateMessage), "dsrP3NidhoggDiveTowersUpdate")]
[JsonDerivedType(typeof(DsrP5WrathOfTheHeavensAiReplayStateMessage), "dsrP5WrathOfTheHeavensAiReplayState")]
[JsonDerivedType(typeof(DsrP5DeathOfTheHeavensAiReplayStateMessage), "dsrP5DeathOfTheHeavensAiReplayState")]
[JsonDerivedType(typeof(DsrP6WrothFlamesAiReplayStateMessage), "dsrP6WrothFlamesAiReplayState")]
[JsonDerivedType(typeof(DsrP7ExaflaresEdgeAiReplayStateMessage), "dsrP7ExaflaresEdgeAiReplayState")]
[JsonDerivedType(typeof(AssZelessAiReplayStateMessage), "assZelessAiReplayState")]
[JsonDerivedType(typeof(UwuP3TitanGaolsAiReplayStateMessage), "uwuP3TitanGaolsAiReplayState")]
[JsonDerivedType(typeof(UltimateAnnihilationAiReplayStateMessage), "ultimateAnnihilationAiReplayState")]
[JsonDerivedType(typeof(UltimateAnnihilationHazardsUpdateMessage), "ultimateAnnihilationHazardsUpdate")]
// Under its first name, which deployed relays pass from a peer (RelayWire.PeerMessageTypes).
[JsonDerivedType(typeof(PeerAppliedStatusMessage), "peerAppliedEnemyStatus")]
[JsonDerivedType(typeof(PeerAppliedRoleStatusMessage), "peerAppliedRoleStatus")]
[JsonDerivedType(typeof(PeerDispelledMessage), "peerDispelled")]
[JsonDerivedType(typeof(PeerProvokedEnemyMessage), "peerProvokedEnemy")]
[JsonDerivedType(typeof(PeerAttackedEnemyMessage), "peerAttackedEnemy")]
[JsonDerivedType(typeof(PeerClearedRoleStatusMessage), "peerClearedRoleStatus")]
[JsonDerivedType(typeof(KickMessage), "kick")]
[JsonDerivedType(typeof(ActedMessage), "acted")]
[JsonDerivedType(typeof(PeerGainedMessage), "peerGained")]
[JsonDerivedType(typeof(StreamStateMessage), "streamState")]
[JsonDerivedType(typeof(StreamGapMessage), "streamGap")]
[JsonDerivedType(typeof(StreamLostMessage), "streamLost")]
[JsonDerivedType(typeof(EmotedMessage), "emoted")]
[JsonDerivedType(typeof(EmoteLoopMessage), "emoteLoop")]
[JsonDerivedType(typeof(PlayerEmotedMessage), "playerEmoted")]
[JsonDerivedType(typeof(PlayerEmoteLoopMessage), "playerEmoteLoop")]
[JsonDerivedType(typeof(MarkingEditMessage), "markingEdit")]
[JsonDerivedType(typeof(MarkingStateMessage), "markingState")]
[JsonDerivedType(typeof(PartyChatMessage), "partyChat")]
[JsonDerivedType(typeof(PartyChatLineMessage), "partyChatLine")]
[JsonDerivedType(typeof(ReadyCheckRequestMessage), "readyCheckRequest")]
[JsonDerivedType(typeof(ReadyCheckMessage), "readyCheck")]
public abstract record MpMessage
{
    // Its place in the sender's stream (SessionStream); 0 outside it.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Seq { get; init; }

    // On a peer's numbered message, or its StreamLost, which of its streams it's about: each join
    // starts a new one.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Epoch { get; init; }
}

// Sent outside the sender's stream: never numbered, kept or sent again. Only the newest one
// matters (poses, pings, statuses), or it keeps the stream itself in step.
internal interface IUnsequencedMessage;

// Host -> PeerId, answering the Hello of its stream StreamEpoch: the host's latest message (where
// a fresh join starts) and the last of that stream's the host has taken.
public sealed record StreamStateMessage(Guid PeerId, long StreamEpoch, long Sent, long Received) : MpMessage, IHostOnlyMessage, IUnsequencedMessage;

// How far the host has taken one peer's stream, named by its epoch: a peer that joined again only
// trusts what is about its current one.
public sealed record StreamCursor(Guid PeerId, long Epoch, long Received);

// The sender lacks the other end's messages from From on. From a peer, PeerId is the sender;
// from the host, the peer whose stream it is.
public sealed record StreamGapMessage(Guid PeerId, long From) : MpMessage, IPeerMessage, IUnsequencedMessage;

// The answer to a StreamGap that can't be filled any more: go on from Next. PeerId as StreamGap's.
public sealed record StreamLostMessage(Guid PeerId, long Next) : MpMessage, IPeerMessage, IUnsequencedMessage;

// Only the host legitimately sends these; DispatchCore drops one the relay says came from
// elsewhere. A relay without "senderIdentity" can't attest, and the tag then defaults to
// trusted.
internal interface IHostOnlyMessage;

// A peer may send these, naming itself: the only types RelayWire.PeerMessageTypes takes from a
// peer, and the host drops one whose PeerId isn't its sender.
internal interface IPeerMessage
{
    Guid PeerId { get; }
}

// One generic Dispatch case per interface instead of one per scenario (see IMultiplayerReplayable).
internal interface IScenarioReplayStateMessage : IHostOnlyMessage;
internal interface IScenarioMidRunUpdateMessage : IHostOnlyMessage;

// Peer -> host on connect. Version/Checksum catch a build mismatch before it desyncs. Stream*: the
// peer's stream (a new epoch for each join) and how far it has taken the host's, -1 if not yet.
// DebugBot: the peer's own debug bot plays its seat.
// Look: the player's character as their client draws it, for their copy on everyone else's.
public sealed record HelloMessage(Guid PeerId, string DisplayName, string Version, string Checksum, byte ClassJob = 0,
    long StreamEpoch = 0, long StreamSent = 0, long StreamReceived = -1, bool DebugBot = false, PlayerLook? Look = null) : MpMessage, IPeerMessage, IUnsequencedMessage;

public sealed record PeerBuildInfo(string Version, string Checksum)
{
    public string ShortChecksum => Checksum.Length >= 6 ? Checksum[..6] : Checksum;
}

// Full state, so a client that missed an update self-heals and a late joiner resolves the same
// scenario/strat/waymark and clock. ScenarioSettings is the display summary; ScenarioSettingsJson
// is the same overrides for a peer to actually apply (see ScenarioSettingsSync). ResolveOwnActions
// and RequireTankMitigation are the host's, which every peer follows; on when absent, so a peer
// keeps resolving and reporting its own presses. ArenaRadius, with Clock: the ring the host's run
// fences, which a peer only measures its own player against: its own copy is lowered at once.
// DebugBots: the players, the host included, whose own debug bot plays their seat. Looks: each
// player's character, which their copy wears. MitPlanMode: the host's, off when absent.
public sealed record LobbyStateMessage(
    Guid HostId,
    Dictionary<PartyRole, Guid> ClaimedBy,
    Dictionary<Guid, string> Names,
    Dictionary<Guid, PeerBuildInfo> Builds,
    Dictionary<Guid, byte> Jobs,
    bool Started,
    int ScenarioIndex,
    int SelectedAi,
    int SelectedWaymark,
    List<string>? ScenarioSettings = null,
    string? ScenarioSettingsJson = null,
    RunClockState? Clock = null,
    bool ResolveOwnActions = true,
    bool RequireTankMitigation = true,
    float? ArenaRadius = null,
    List<Guid>? DebugBots = null,
    Dictionary<Guid, PlayerLook>? Looks = null,
    MitPlanMode MitPlanMode = MitPlanMode.Off,
    string? MitSheet = null) : MpMessage, IHostOnlyMessage;

// The host's event clock when the message left. A peer starts its run from it instead of from
// zero, which would leave it behind by the host's load time plus the travel time. FrameSeconds is
// the host's average frame, part of the lead the peer takes on top.
public sealed record RunClockState(float EventClock, float FrameSeconds);

public sealed record ClaimRoleMessage(Guid PeerId, PartyRole Role) : MpMessage, IPeerMessage;
public sealed record ReleaseRoleMessage(Guid PeerId) : MpMessage, IPeerMessage;

// The named peer leaves on receipt. Banned: the host also drops everything it sends afterwards,
// a fresh Hello included, until unbanned.
public sealed record KickMessage(Guid PeerId, bool Banned = false) : MpMessage, IHostOnlyMessage;

// After the start check: everyone zones in and sets the run's stage (Game.PrepareRun), answering
// with EnteredMessage; the host starts once all have.
public sealed record EnterMessage : MpMessage, IHostOnlyMessage;

public sealed record EnteredMessage(Guid PeerId) : MpMessage, IPeerMessage;

// ArenaRadius as LobbyStateMessage's.
public sealed record StartMessage(RunClockState? Clock = null, float? ArenaRadius = null) : MpMessage, IHostOnlyMessage;

// Sent before StartMessage; every claimed peer answers, so "can't start" reaches the host
// instead of the peer's own start refusing it unseen.
public sealed record StartCheckMessage : MpMessage, IHostOnlyMessage;

public sealed record StartCheckResponseMessage(Guid PeerId, bool Ready, string? Reason) : MpMessage, IPeerMessage;

// The start check is advisory (a host can skip it, and state changes in between), so the
// receiver re-checks on Start; the host then ends the run for everyone and names the reason.
public sealed record StartAbortMessage(Guid PeerId, string Reason) : MpMessage, IPeerMessage;

// Peer -> host. Applied to that peer's SimNetworkPuppet and republished in the next Roles list.
// VX/VZ: the player's own velocity over the ground, so the others' copies carry on at their pace
// between poses and know when they stopped. Jumping: their own client has them in a jump.
// WeaponDrawn: they hold it out there.
public sealed record SelfPoseMessage(Guid PeerId, float X, float Y, float Z, float Rotation, float VX, float VZ, bool Jumping, bool WeaponDrawn = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SimulatedPing? Ping = null) : MpMessage, IPeerMessage, IUnsequencedMessage;

// Ms: the ping this player simulates. Shown: the host's run time their screen showed as they stood
// there, null until they know it. Acted: they pressed an action since the last one.
public sealed record SimulatedPing(int Ms, float? Shown, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Acted = false);

// The players' seats, the host's own included, where the host has them. WeaponDrawn null: a seat
// whose player hasn't sent a pose yet.
public sealed record RoleState(PartyRole Role, float X, float Y, float Z, float Rotation, float VX, float VZ, bool Jumping, bool? WeaponDrawn = null);

public sealed record RolesSnapshotMessage(List<RoleState> Roles) : MpMessage, IHostOnlyMessage, IUnsequencedMessage;

// Peer -> host: an emote the player's own client played. The host shows it on its copy of them and
// passes it on as a PlayerEmotedMessage. Target: the seat it was aimed at. Silent: without its
// chat line.
public sealed record EmotedMessage(Guid PeerId, ushort EmoteId, PartyRole? Target = null, bool Silent = false) : MpMessage, IPeerMessage;

// Peer -> host: the emote loop the player's own client holds them in (CharacterModes EmoteLoop or
// InPositionLoop and its ModeParam), or Normal once it ends.
public sealed record EmoteLoopMessage(Guid PeerId, byte Mode, byte Param) : MpMessage, IPeerMessage;

// Host -> everyone: Role's player emoted, or holds this loop. The host's own, and each peer's.
public sealed record PlayerEmotedMessage(PartyRole Role, ushort EmoteId, PartyRole? Target = null, bool Silent = false) : MpMessage, IHostOnlyMessage;

public sealed record PlayerEmoteLoopMessage(PartyRole Role, byte Mode, byte Param) : MpMessage, IHostOnlyMessage;

// Where a waymark stands, world space.
public sealed record WaymarkSpot(float X, float Y, float Z);

// A sign put on Target (a PacketActor: a seat, or an actor the host spawned; None takes it off).
public sealed record SignEdit(Sign Sign, uint Target);

// Spot null takes the waymark away.
public sealed record WaymarkEdit(WaymarkSlot Slot, WaymarkSpot? Spot);

// Peer -> host: the signs and waymarks the player changed on their own client since its last frame.
public sealed record MarkingEditMessage(Guid PeerId, List<SignEdit>? Signs = null, List<WaymarkEdit>? Waymarks = null) : MpMessage, IPeerMessage;

// Host -> everyone, whenever its client's change: every sign (by Sign, each on a PacketActor) and
// every waymark (by WaymarkSlot, null where none stands), player-placed and the sim's alike.
public sealed record MarkingStateMessage(List<uint> Signs, List<WaymarkSpot?> Waymarks) : MpMessage, IHostOnlyMessage;

// A line a peer typed in Multiplayer chat; the host shows it and passes it to everyone as a line.
public sealed record PartyChatMessage(Guid PeerId, string Text) : MpMessage, IPeerMessage;
public sealed record PartyChatLineMessage(Guid PeerId, string Text) : MpMessage, IHostOnlyMessage;

// One per Game.PartyMemberKilled; the recipient kills whatever holds that role locally.
public sealed record RoleKilledMessage(PartyRole Role, string Cause) : MpMessage, IHostOnlyMessage;

// One per Game.RunReviewed; each recipient reads it from its own seat.
public sealed record PullReviewMessage(PullReview Review) : MpMessage, IHostOnlyMessage;

// One per knockback on a SimNetworkPuppet, applied to whoever holds that role locally. Row: the
// Knockback sheet row, whose ActionEffect entry that seat's own client applies itself.
public sealed record KnockbackMessage(PartyRole Role, float SourceX, float SourceY, float SourceZ, uint Row) : MpMessage, IHostOnlyMessage;

// The other forced movements a scenario applies to a party member, each from the matching
// ForcedMove on a SimNetworkPuppet. Push takes DurationSeconds when > 0, else Distance / Speed;
// Follow with a null TargetRole releases the follow; March walks to (X, Y, Z) at Speed; Walk is the
// player's own run at Speed. A Carry's Timeline is the one its character plays, null for the plain
// warp.
public sealed record TeleportMessage(PartyRole Role, float X, float Y, float Z, float Rotation) : MpMessage, IHostOnlyMessage;
public sealed record PushMessage(PartyRole Role, float Heading, float Distance, float Speed, float DurationSeconds) : MpMessage, IHostOnlyMessage;
public sealed record CarryMessage(PartyRole Role, float X, float Y, float Z,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ushort? Timeline = null) : MpMessage, IHostOnlyMessage;
// Unlike the others, for every client: each flies its own copy of the thrown player.
public sealed record LaunchMessage(PartyRole Role, float FromX, float FromY, float FromZ, float X, float Y, float Z, uint GimmickJump, bool PastTheEdge)
    : MpMessage, IHostOnlyMessage;
public sealed record FollowMessage(PartyRole Role, PartyRole? TargetRole, uint TargetEnemy, float Speed) : MpMessage, IHostOnlyMessage;
public sealed record MarchMessage(PartyRole Role, float X, float Y, float Z, float Speed) : MpMessage, IHostOnlyMessage;
public sealed record WalkMessage(PartyRole Role, float Heading, float Distance, float Speed) : MpMessage, IHostOnlyMessage;

// ReturnedToInn distinguishes Reset() (stays in-zone) from Leave() (unloads); both clear
// ActiveScenario identically. Reason is set only when the group couldn't otherwise explain
// the end (see StartAbortMessage).
public sealed record EndMessage(bool ReturnedToInn, string? Reason = null) : MpMessage, IHostOnlyMessage;

// Every PingIntervalSeconds, lobby included. SentAtMs is the host's own clock and only the
// host compares it. StreamSent: the host's latest message; StreamReceived: how far it has taken
// each peer's. Clock: the run's, while one is up.
public sealed record PingMessage(long SentAtMs, long StreamSent = 0, List<StreamCursor>? StreamReceived = null, RunClockState? Clock = null)
    : MpMessage, IHostOnlyMessage, IUnsequencedMessage;

public sealed record PongMessage(Guid PeerId, long SentAtMs, long StreamEpoch = 0, long StreamSent = 0, long StreamReceived = -1) : MpMessage, IPeerMessage, IUnsequencedMessage;

public sealed record PeerStatusEntry(float? LatencyMs, float SecondsSinceLastSeen);

public sealed record PeerStatusMessage(Dictionary<Guid, PeerStatusEntry> Statuses) : MpMessage, IHostOnlyMessage, IUnsequencedMessage;

// From whoever clicks Leave session. Ends the session for everyone only when
// PeerId == Session.HostId; a departing peer is just dropped from the roster.
public sealed record SessionEndedMessage(Guid PeerId) : MpMessage, IPeerMessage;

// Peer -> host. The host resets its authoritative run, which reaches everyone via EndMessage.
public sealed record ResetRequestMessage(Guid PeerId) : MpMessage, IPeerMessage;

// Peer -> host: end the run for everyone; the session stays up. SessionEndedMessage instead
// disconnects the sender.
public sealed record LeaveRequestMessage(Guid PeerId) : MpMessage, IPeerMessage;

// The host's per-run rolls, the subset UmadP3BlackHoleAi reads (UmadP3BlackHoleState
// .FromNetworkReplay). ThunderSet1/2 carry the host's real plan so a debug-bot peer
// self-applies the right kit.
public sealed record AiReplayStateMessage(
    PartyRole[] Roles, PartyRole[] StackTargets, uint[] SlapAttacks,
    float[] KefkaPositionRadians, uint ImplosionAttack,
    ThunderIIIAssignment ThunderSet1, ThunderIIIAssignment ThunderSet2) : MpMessage, IScenarioReplayStateMessage;

// The whole P2 state surface: every field is a plain value and 7 Ai variants read different subsets.
public sealed record P2AiReplayStateMessage(
    EndAttack[] EndAttacks, float NewNorthRadians, int Rotation, Dictionary<PartyRole, uint> Lockons) : MpMessage, IScenarioReplayStateMessage;

// Lockons are reassigned mid-run by ReapplyLockons (host-only); a stale replay lookup would
// miss and throw inside EventScheduler.Tick, killing every later scheduled move.
public sealed record P2LockonsUpdateMessage(Dictionary<PartyRole, uint> Lockons) : MpMessage, IScenarioMidRunUpdateMessage;

// Replay of SimWorld.Announce: a scenario's own mid-run message to the party.
public sealed record AnnouncementMessage(string Text) : MpMessage, IHostOnlyMessage;

// The subset UmadP4KefkaSaysAi reads (UmadP4KefkaSaysState.FromNetworkReplay); MysteryCast
// reduced to its three scalars.
public sealed record P4AiReplayStateMessage(
    int[] MysteryBlizzardOffset, int[] MysteryLightningOffset, float[] MysteryLightningOrientation,
    bool Wave1First, PartyRole[] Wave1, bool Wave1True, PartyRole[] Wave2, bool Wave2True,
    bool InfernoIsTrue, bool TsunamiIsTrue, PartyRole[] Wave3, bool[] Wounds,
    bool Antilight0IsWhite, float NeoExdeathDirectionRadians) : MpMessage, IScenarioReplayStateMessage;

// The whole UmadP3LimitCutState roll: first clone spot and walk direction, the eight numbers,
// who carries Headwind, the intercardinal the bosses are held at, and the Umbra Smash bait.
public sealed record UmadP3LimitCutAiReplayStateMessage(
    int StartSpot, bool Clockwise, PartyRole[] Numbers, PartyRole[] Headwinds, int BossSpot, PartyRole BaitRole,
    ThunderIIIAssignment ThunderPlan) : MpMessage, IScenarioReplayStateMessage;

// The whole UmadP1TeleTrouncingState roll, parallel arrays indexed by Roles. Spots derive from
// Debuffs on receipt.
public sealed record UmadP1TeleTrouncingAiReplayStateMessage(
    bool DpsGetsDifferent, bool DpsGetsConfused,
    PartyRole[] Roles, TelePortentDirection[] FirstDirections, TelePortentDirection[] SecondDirections, bool[] Polarity,
    PartyRole ConfettiStackSupport, PartyRole ConfettiStackDps,
    bool GazeInverted, bool FireIsStack, bool FireIsLie, PartyRole FireStackSupport, PartyRole FireStackDps,
    int ThunderRealOffset, bool ThunderOrientationFlipped, bool ThunderIsLie) : MpMessage, IScenarioReplayStateMessage;

// The subset UmadP5KefkaAi reads, mechanic by mechanic.
public sealed record UmadP5KefkaAiReplayStateMessage(
    UmadP5Part Practice, bool KeepsGoing, UmadP5FloodRound Flood, UmadP5OrchestraRound[] Orchestras, UmadP5CelestriadRound Celestriad,
    UmadP5ExaflaresRound Exaflares, int ForsakenBotPacing, PartyRole LimitBreaker, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

public sealed record UmadP5FloodRound(bool NeSwReversed, bool NwSeReversed, bool NeSwFirst, int StartQuadrant, bool RotationClockwise, int BotPacing);
public sealed record UmadP5OrchestraRound(PartyRole[] HolyOrder, int BotPacing);

// Elements and the Catastrophic Choice travel as indices into UmadP5CelestriadState's own fixed
// orders; -1 is "free"/"none". Tower indices index AllTowers, which is fixed for a run.
// TowerElementOrder carries the NE/S/NW sector permutation.
public sealed record UmadP5CelestriadRound(
    int[] DoubleElement, Dictionary<PartyRole, int> PlayerDebuffElement, int[][] SetActiveTowers, int[] AeroVariant, int[] TowerElementOrder, int BotPacing);

public sealed record UmadP5ExaflaresRound(int[] LeftOrder, int[] RightOrder, int BotPacing);

// The start, whether it goes on past that part, every roll of the phase's own definition (RollsWire), and
// how the bot tanks play it.
public sealed record UcobAiReplayStateMessage(int Start, bool KeepsGoing, int[][] Rolls, int[] Tanks) : MpMessage, IScenarioReplayStateMessage;

// The set's travel direction plus the order its six lanes fire in; everything else about the
// pattern is derived from those two.
public sealed record UcobP5ExaflaresAiReplayStateMessage(
    float DirectionRadians, float[] LaneOrder) : MpMessage, IScenarioReplayStateMessage;

// Who has what. The state's other fields are live SimCharacter handles the peer resolves from
// its own party, and LightPillarPlacement is host-only (the Ai never reads it).
public sealed record UltimateSuppressionAiReplayStateMessage(
    PartyRole LightPillar, PartyRole[] MistralSongs, PartyRole[] Eruptions,
    PartyRole Gaol, PartyRole FlamingCrush, int[] SuppressionSpotOrder) : MpMessage, IScenarioReplayStateMessage;

// Every roll; the Hand mechanics are decided live and the peer reads them off the Hand.
public sealed record TeaP1LivingLiquidAiReplayStateMessage(
    int FirstOpenSide, int SecondOpenSide, int FirstCalmTornado, int SecondCalmTornado,
    bool FirstHandOrbFromEarlier, bool SecondHandOrbFromEarlier, int UntetheredTornado, bool MainTankHoldsEarlierTether,
    PartyRole[] Throttled) : MpMessage, IScenarioReplayStateMessage;

// The numbers and the first Hawk Blaster axis; a dead number's retarget is the host's alone.
public sealed record TeaI1LimitCutAiReplayStateMessage(PartyRole[] Numbers, int FirstBlasterAxis) : MpMessage, IScenarioReplayStateMessage;

// Every roll; water's later holders are picked live and the peer reads them off its own screen.
// Nisi and Judgment: a letter per role in PartyRole order, -1 for none.
public sealed record TeaP2BjCcAiReplayStateMessage(
    bool NisiOnDps, int[] Nisi, int[] Judgment, PartyRole FirstWater, PartyRole FirstLightning, int ChakramAxis,
    PartyRole[] Enumerations, PartyRole IceTank, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

// Debuffs: one per role in PartyRole order (StasisDebuff).
public sealed record TeaI2TemporalStasisAiReplayStateMessage(bool BruteJusticeEast, int[] Debuffs) : MpMessage, IScenarioReplayStateMessage;

// Every roll; the chakrams' and Incinerating Heat's targets are picked live and the peer reads them
// off its own screen. Aggravated Assault is the two DPS left over.
public sealed record TeaP3AlexanderPrimeAiReplayStateMessage(
    P3Practice Practice, bool KeepsGoing, PartyRole[] OrbHolders, PartyRole RestrainingOrderTank, PartyRole RestrainingOrderDps, PartyRole SharedSentence,
    bool AlexanderPrimeNorth, int SacramentSpot, bool BruteJusticeNorthWest, bool PuddlesMirrored, PartyRole[] Numbers,
    PartyRole[] Enumerations) : MpMessage, IScenarioReplayStateMessage;

// Every roll; the spreads a death leaves are re-aimed live and the peer reads them off its own
// screen. Clones are in projection-id order, BetaClones by BetaRole.
public sealed record TeaP4PerfectAlexanderAiReplayStateMessage(
    P4Practice Practice, bool KeepsGoing, PartyRole LightBeacon, PartyRole DarkBeacon, PartyRole[] LightFollowers, bool FinalWordMotionFirst,
    bool OpticalSpreadFirst, PartyRole[] OpticalStackTargets, PartyRole[] AlphaClones, bool AlphaFirstMotion, bool AlphaSecondMotion,
    int AlphaSafeClone, PartyRole[] BetaClones, bool BetaOpticalStack, int BetaOpticalClone, int BetaDonutClone, int[][] JudgmentOrders,
    PartyRole[] GraceTargets, int BotSeed) : MpMessage, IScenarioReplayStateMessage;

// What TopP6AlphaOmegaAi reads: the rolls its moves follow, the LB3 owners it can't derive from the
// others, and each seat's stagger.
public sealed record TopP6AlphaOmegaAiReplayStateMessage(
    P6Practice Practice, bool KeepsGoing, bool[] ArrowsInFirst, int[] ExaflareStarts, int[] ExaflareTurns, PartyRole[] FlareTargets,
    PartyRole LeftDiveTank, PartyRole MeteorMiddleHealer, PartyRole FirstWaveCannonInvuln, PartyRole CosmoMemoryTank,
    PartyRole MagicNumber1Healer, PartyRole FirstMelee, PartyRole? EnrageMelee, float[] Reactions) : MpMessage, IScenarioReplayStateMessage;

// The subset TopP1ProgramLoopAi reads; the tower sets travel flattened, two cardinals per set.
public sealed record TopP1ProgramLoopAiReplayStateMessage(
    PartyRole[] InLine, int[] TowerCardinals, int[] TowerShifts) : MpMessage, IScenarioReplayStateMessage;

// The whole state surface. GlitchType holds a Predicate (not JSON-friendly); it and
// OmegaAttack travel as a bool naming the static instance.
public sealed record TopP2PartySynergyAiReplayStateMessage(
    PartyRole[] Order, PartyRole[] Stacks, float NewNorthARadians, float NewNorthBRadians,
    float AttackDirRadians, bool GlitchIsFar, bool AttackMIsSword, bool AttackFIsStaff) : MpMessage, IScenarioReplayStateMessage;

// Everything TopP3IntermissionAi reads: who holds what, which hands come first, and each seat's
// reaction rolls, so every client's bots leave when the host's do.
public sealed record TopP3IntermissionAiReplayStateMessage(PartyRole[] Debuffs, bool FirstHandsNorth, float[] Reactions) : MpMessage, IScenarioReplayStateMessage;

// The whole state surface the Ai reads; tower layouts travel as parallel arrays, one entry per patch.
public sealed record TopP3HelloWorldAiReplayStateMessage(
    PartyRole[] Pairs, bool DefamationIsRed, bool[] Intercardinal, int[] RedStart) : MpMessage, IScenarioReplayStateMessage;

// The subset TopP5SigmaAi reads; GlitchType/OmegaAttack/Rotation travel as bools naming the
// static instance (see TopP5SigmaState.FromNetworkReplay).
public sealed record TopP5SigmaAiReplayStateMessage(
    PartyRole[] Order, PartyRole[] DynamisTargets, PartyRole[] HelloWorldTargets, PartyRole[] HandBait,
    PartyRole[] HelloWorldJumpOrder,
    float NewNorthARadians, float NewNorthBRadians, bool TowerNorthFlipped, bool GlitchIsFar,
    bool SpinnerIsClockwise, bool OmegaFIsStaff, int FirstMissing, int SecondMissing) : MpMessage, IScenarioReplayStateMessage;

// The subset TopP5OmegaAi reads. MonitorSide travels as a bool; MonitorTargets and HelloWorld2
// are the host's already-resolved picks.
public sealed record TopP5OmegaAiReplayStateMessage(
    PartyRole[] HelloWorldTargets, PartyRole[] DoubleDynamicTargets, PartyRole[] MonitorTargets,
    PartyRole[] HelloWorld1JumpOrder, float[] AttackDirectionsRadians,
    OmegaAttack[] OmegaAttacks, float BettleSpawnDirectionRadians, bool FirstWaveCannonFront,
    bool MonitorIsLeft, PartyRole[] HelloWorld2) : MpMessage, IScenarioReplayStateMessage;

// What TopP3MonitorsAi reads: each CleaveSide travels as a bool naming the static instance, and
// the lags are indexed by PartyRole.
public sealed record TopP3MonitorsAiReplayStateMessage(
    bool BossIsLeft, PartyRole[] Monitors, bool[] MonitorsAreLeft, float[] DepartureLags, float[] SettleLags) : MpMessage, IScenarioReplayStateMessage;

// The subset TopP5DeltaAi reads; Side/ArmRotation travel as bools, the eye as its radians from north.
// BeyondDefenseTarget is resolved at t=35.7s and follows in TopP5DeltaBeyondDefenseUpdateMessage.
public sealed record TopP5DeltaAiReplayStateMessage(
    PartyRole[] TetherOrder, uint[] FistColors, int PlayerMonitorIndex, bool PlayerMonitorSideIsLeft,
    bool OmegaMonitorSideIsLeft, float EyeSpawnRadians, bool SwivelCannonSideIsLeft, bool[] ArmRotatesClockwise,
    PartyRole FarWorldRole, PartyRole NearWorldRole, int FarWorldTetherIndex) : MpMessage, IScenarioReplayStateMessage;

public sealed record TopP5DeltaBeyondDefenseUpdateMessage(PartyRole BeyondDefenseTarget) : MpMessage, IScenarioMidRunUpdateMessage;

// The subset TopP4BlueScreenAi reads: the line-stack targets, two per Wave Cannon in cast order, and
// who uses the melee LB3 and when.
public sealed record TopP4BlueScreenAiReplayStateMessage(
    PartyRole[] StackTargets, PartyRole? MeleeLimitBreakBy, LimitBreakTiming MeleeLimitBreakTiming) : MpMessage, IScenarioReplayStateMessage;

// A Wave Cannon's targets once a dead one was swapped for a living player as the markers went out.
public sealed record TopP4BlueScreenStackTargetsUpdateMessage(int Set, PartyRole[] Targets) : MpMessage, IScenarioMidRunUpdateMessage;

// The four boss placements plus the three positions the Ai's live tie-break RNG resolved on
// the host, so a replayed Ai can't land on a different-but-valid safe spot.
public sealed record UltimatePredationAiReplayStateMessage(
    float GarudaX, float GarudaY, float GarudaZ, float GarudaRotation,
    float TitanX, float TitanY, float TitanZ, float TitanRotation,
    float IfritX, float IfritY, float IfritZ, float IfritRotation,
    float UltimaX, float UltimaY, float UltimaZ, float UltimaRotation,
    float SafeCardinalX, float SafeCardinalY, float SafeCardinalZ, float SafeCardinalRotation,
    float SafeFirstSetX, float SafeFirstSetY, float SafeFirstSetZ, float SafeFirstSetRotation,
    float SafeSecondSetX, float SafeSecondSetY, float SafeSecondSetZ, float SafeSecondSetRotation) : MpMessage, IScenarioReplayStateMessage;

// Every roll of FruP1FatebreakerRolls. BoundOfFaith, FallOfFaith and FallOfFaithFires go by the order of the tethers.
public sealed record FruP1FatebreakerAiReplayStateMessage(
    P1Practice Practice, bool KeepsGoing, bool FirstPairs, bool SkyStacks, int SafeLine, bool[] FirstEndSwings, bool FiresOnTanks,
    bool SecondPairs, bool TurnIsFire, bool SmallOrbsWest, PartyRole[] BoundOfFaith, PartyRole[] FallOfFaith, bool[] FallOfFaithFires,
    bool LastLineIsFire, bool TowersWest, int TowerSizes, int BotPacing, P1Trail FirstTrail, P1Trail SecondTrail, bool TogetherForTheSecondMark) : MpMessage, IScenarioReplayStateMessage;

// The whole FruP2DiamondDustState roll.
public sealed record FruP2DiamondDustAiReplayStateMessage(
    int FirstIcicle, bool SupportsMarked, bool Axe, int MirrorOctant, bool Stillness, int GazeOctant, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

// The subset FruP2LightRampantAi reads: the conga's eight slots, which orbs go first and Banish's
// kind. Lightsteeped stacks it reads off the party as this client shows them.
public sealed record FruP2LightRampantAiReplayStateMessage(PartyRole[] Slots, bool NorthOrbsFirst, bool Pairs, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

// The subset FruP3ApocalypseAi reads; WaterDurations is indexed by PartyRole.
public sealed record FruP3ApocalypseAiReplayStateMessage(int[] WaterDurations, int Rotation, bool Clockwise, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

// The subset FruP3UltimateRelativityAi reads; Debuffs is indexed by PartyRole.
public sealed record FruP3UltimateRelativityAiReplayStateMessage(
    RelativityDebuff[] Debuffs, bool DpsIce, int North, int ClockwiseMask, int BotPacing, PartyRole[]? PressOrder = null) : MpMessage, IScenarioReplayStateMessage;

// The subset FruP4CrystallizeTimeAi reads; Debuffs is indexed by PartyRole. The heads' puddles
// follow as they drop (FruP4CrystallizeTimeDragonPuddlesUpdateMessage).
public sealed record FruP4CrystallizeTimeAiReplayStateMessage(
    CrystallizeDebuff[] Debuffs, bool SlowNorthwest, CrystallizeCorner Corner, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

public sealed record DragonPuddleState(PartyRole Catcher, float X, float Y, float Z);

// Every puddle still down, by the player whose catch dropped it.
public sealed record FruP4CrystallizeTimeDragonPuddlesUpdateMessage(List<DragonPuddleState> Puddles) : MpMessage, IScenarioMidRunUpdateMessage;

// The subset FruP4DarklitDragonsongAi reads, with the Somber Dance bait the host's strat picked.
public sealed record FruP4DarklitDragonsongAiReplayStateMessage(
    PartyRole[] LineupOrder, int TetherWaterIndex, int FreeWaterIndex, bool EastWing, PartyRole? SomberTank, int BotPacing,
    DarklitFreeDpsNorth FreeDpsNorth = DarklitFreeDpsNorth.Lineup) : MpMessage, IScenarioReplayStateMessage;

// Rolls: every roll of M12sRolls (RollsWire).
public sealed record M12sAiReplayStateMessage(M12sPart Part, bool KeepsGoing, int[][] Rolls, M12sPlans Plans) : MpMessage, IScenarioReplayStateMessage;

// The subset FruP5PandoraAi reads, round by round.
public sealed record FruP5PandoraAiReplayStateMessage(
    P5Practice Practice, bool KeepsGoing, FruP5FulgentBladeRound[] FulgentBlades, FruP5ParadiseRegainedRound[] ParadisesRegained,
    PartyRole TankLimitBreaker, PartyRole MeleeLimitBreaker, int BotPacing) : MpMessage, IScenarioReplayStateMessage;

public sealed record FruP5FulgentBladeRound(int PositionIndex, int RotationIndex, bool Mirrored, int BotPacing);
public sealed record FruP5ParadiseRegainedRound(int Rotation, bool DarkFirst, int BotPacing);

// Peer -> host: a status this player's own press put on one of the host's enemies or on a seat, new
// or changed; or, Ended, that it came off a seat before its time. The host holds every client's copy
// of them; Periodic carries what its ticks take from the press. Target names an actor as a GamePacket
// does; Duration 0 lasts until it's ended; Param is the status's whole param (its stacks); Strength is
// SimStatus's; Duration runs from LandsIn seconds on.
public sealed record PeerAppliedStatusMessage(Guid PeerId, uint Target, ushort StatusId, float Duration, ushort Param, PeriodicNumbers? Periodic = null,
    int? Strength = null, bool Ended = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? LandsIn = null) : MpMessage, IPeerMessage;

// PeriodicTicks.Snapshot's numbers; Crit is the crit stat its crit damage scales with.
public sealed record PeriodicNumbers(bool Heal, long Base, int Level, int Crit, float CritRate, float DirectHitRate, double Multiplier);

// Party counterpart, the peer's own role included: a peer's presses land only on its own
// client, and the host decides who lives from the statuses on its own copies.
public sealed record PeerAppliedRoleStatusMessage(Guid PeerId, List<PartyRole> Roles, ushort StatusId, float Duration, ushort Param = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? LandsIn = null) : MpMessage, IPeerMessage;

// Peer -> host: this player's cleanse (Esuna) landed on Role; the host's copy picks what comes off.
public sealed record PeerDispelledMessage(Guid PeerId, PartyRole Role,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? LandsIn = null) : MpMessage, IPeerMessage;

// Peer -> host: this player provoked these enemies, by host entity id.
public sealed record PeerProvokedEnemyMessage(Guid PeerId, List<uint> Enemies) : MpMessage, IPeerMessage;

// Peer -> host: this player's first attack on this enemy, by host entity id, landed.
public sealed record PeerAttackedEnemyMessage(Guid PeerId, uint Enemy) : MpMessage, IPeerMessage;

// Peer -> host: statuses the peer's own press took off its own role (a dispel), which the host's
// copy would otherwise keep counting; or, StatusOff, the one it ended itself (/statusoff), whose
// applier Source names as a GamePacket names an actor, PacketActor.None for any.
public sealed record PeerClearedRoleStatusMessage(Guid PeerId, List<ushort> StatusIds, bool StatusOff = false, uint Source = 0) : MpMessage, IPeerMessage;

// Peer -> host: a step of this player's own action (IUserActions.Acted), which the host shows on
// the peer's seat for the rest of the party. Target names an actor as a GamePacket does; Location
// is an area-targeted action's world-space ground point; Gave PlayerAction's. Before: the press called a pet
// before the run started.
public sealed record ActedMessage(Guid PeerId, PlayerActionStep Step, ActionType ActionType, uint ActionId, uint Target, float CastSeconds,
    float? LocationX = null, float? LocationY = null, float? LocationZ = null, List<EffectTargetPacket>? Gave = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CalledBefore? Before = null) : MpMessage, IPeerMessage;

// Age: seconds ago. Strikes and Kamaitachi: what Bunshin's shadow has left.
public sealed record CalledBefore(float Age, int Strikes, bool Kamaitachi);

// Peer -> host: this player's client was told of a gain its own press gave Target outside any ActionEffect
// (a song's, or more of them than one holds), for the rest of the party's to be told.
public sealed record PeerGainedMessage(Guid PeerId, uint Target, ushort StatusId, ushort Param) : MpMessage, IPeerMessage;

public sealed record DsrP3NidhoggAiReplayStateMessage(
    Dictionary<PartyRole, int> Order, Dictionary<PartyRole, JumpKind> Jump, int[] OrdersWithArrows,
    bool[] OutFirst, int[] CounterTowerSoakers, int TetherTower) : MpMessage, IScenarioReplayStateMessage;

// Dive from Grace towers by order, as x,y,z triples, once each round's jumps land: they go where the
// jumpers stood, which only the host knows.
public sealed record DsrP3NidhoggDiveTowersUpdateMessage(Dictionary<int, float[]> Towers) : MpMessage, IScenarioMidRunUpdateMessage;

// Directions travel as their Direction.All index.
public sealed record DsrP5WrathOfTheHeavensAiReplayStateMessage(
    int Vedrfolnir, bool GrinnauxWithVedrfolnir, RolledAssignment Main, RolledAssignment Drops, RolledAssignment AltarFlare) : MpMessage, IScenarioReplayStateMessage;

// Directions travel as their Direction.All index, the eye as its eighths clockwise. The circles go
// to the Dooms the peer's own screen shows farthest apart, as the host's do.
public sealed record DsrP5DeathOfTheHeavensAiReplayStateMessage(
    int Darkscale, bool GuerriqueWithDarkscale, int Thordan, int EyeEighthsClockwise, RolledAssignment Doom, RolledAssignment NonDoomMarkers)
    : MpMessage, IScenarioReplayStateMessage;

// The subset DsrP6WrothFlamesAi reads; Flames is indexed by PartyRole, SecondWave a Direction.All index.
public sealed record DsrP6WrothFlamesAiReplayStateMessage(WrothFlame[] Flames, int SecondWave, bool HotWing, int CauterizeLane)
    : MpMessage, IScenarioReplayStateMessage;

public sealed record DsrP7ExaflaresEdgeAiReplayStateMessage(bool FlamesOfAscalon, int Layout) : MpMessage, IScenarioReplayStateMessage;

// The rolls of each Infern Brand the run comes to; null for the others.
public sealed record AssZelessAiReplayStateMessage(ZelessPractice Practice, bool KeepsGoing, AssCrypticPortalRound? CrypticPortal, AssCrypticFlamesRound? CrypticFlames,
    AssBanishmentRound? Banishment, AssMirrorPortalsRound? MirrorPortals, AssFinalBrandRound? FinalBrand) : MpMessage, IScenarioReplayStateMessage;

// An index into FireballPortals.All, and who each leap lands on.
public sealed record AssCrypticPortalRound(int Portals, PartyRole FirstLeap, PartyRole SecondLeap);

// Indexes into each roll's All list, which mirrors fire first, and each role's Brand number (0: none).
public sealed record AssCrypticFlamesRound(int Order, int West, int North, bool FirstWest, int Fans, int[] Brands);

// Indexes into BanishmentPortals.All per strip, and each role's OwnPortal.All index (-1: no portal).
public sealed record AssBanishmentRound(int NorthPortals, int SouthPortals, bool OuterFirst, int[] OwnPortals);

// Indexes into SidePortals.All and CentreFacing.All, each portal's arrow, and who each leap lands on.
public sealed record AssMirrorPortalsRound(int Sides, int Centre, bool WestClockwise, bool CentreClockwise, bool EastClockwise,
    PartyRole FirstLeap, PartyRole SecondLeap);

// The first beacon's index into BeaconSide.All, which way the third turns from it, the fans, and each role's Brand number (0: none).
public sealed record AssFinalBrandRound(int First, bool ThirdClockwise, int Fans, int[] Brands);

// The subset UwuP3TitanGaolsAi reads; the jump in eighths clockwise from north.
public sealed record UwuP3TitanGaolsAiReplayStateMessage(int FirstJumpEighths, int SafeSide, PartyRole[] GaolTargets)
    : MpMessage, IScenarioReplayStateMessage;

public sealed record UltimateAnnihilationAiReplayStateMessage(PartyRole SearingWindTarget, bool IfritSouthWest) : MpMessage, IScenarioReplayStateMessage;

// Every puddle so far as x, z, radius, landing time, and the orbs still up: the puddles drop where
// the host's random picks stood.
public sealed record UltimateAnnihilationHazardsUpdateMessage(float[] Puddles, int UnpoppedOrbs) : MpMessage, IScenarioMidRunUpdateMessage;

// Peer -> host: the peer's player began a ready check (Ready null) or answered one.
public sealed record ReadyCheckRequestMessage(Guid PeerId, bool? Ready) : MpMessage, IPeerMessage;

// Host -> peers, as the server tells a party: Member began a ready check (Ready null) asking
// Members, or answered it.
public sealed record ReadyCheckMessage(PartyRole Member, bool? Ready, PartyRole[]? Members = null) : MpMessage, IHostOnlyMessage;
