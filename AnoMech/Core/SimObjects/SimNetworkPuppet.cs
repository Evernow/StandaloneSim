using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;

namespace AnoMech.Core.SimObjects;

// A party slot occupied by a real remote player. Same doppel spawn path as SimPartyNpc, but its
// position is the owner's reported pose and orders don't move it (RemoteMotion), so code that
// addresses every slot uniformly skips it the way it skips SimPlayer.
//
// Not a SimPartyNpc subclass: that class is sealed and the two share only a dozen lines.
public sealed class SimNetworkPuppet : SimNpc, ISimPartyMember
{
    private readonly RemoteMotion motion;

    public PartyRole Role { get; set; }
    public byte ClassJob { get; }
    public string DisplayName { get; }

    // The seat's own client plays it with a bot: its player's debug bot, or the host's bot as a
    // peer sees it. Multiplayer keeps it current.
    public bool BotDriven { get; internal set; }

    internal SimNetworkPuppet(IBattleCharaProxy proxy, Coordinates coordinates, PartyRole role, byte classJob, string name)
        : base(proxy, coordinates, self => new RemoteMotion(() => self.Proxy, coordinates, self.ActorControl))
    {
        motion = (RemoteMotion)Motion;
        Role = role;
        ClassJob = classJob;
        DisplayName = name;
    }

    public void ApplyNetworkPose(Vector3 position, float rotation, Vector3 velocity, bool jumping) => motion.ApplyPose(position, rotation, velocity, jumping);

    // Its walk alone, while the rest of the run stands frozen.
    internal void FollowPose(float deltaSeconds) => motion.Tick(deltaSeconds, new MotionGates(this.IsAlive(), MovementLocked, AnimationLock));

    // Their own ping simulation: what their client told the server, by the run time their screen
    // showed as it did.
    private PingTiming? ping;
    private readonly SendHistory sends = new();
    private float judgedAt;

    internal override PingTiming? Ping => ping;

    // Another pose of theirs; timing null: they don't simulate one. shown null: not known yet. acted:
    // they pressed something with it.
    internal void SimulatePing(PingTiming? timing, float? shown = null, Placement pose = default, bool acted = false)
    {
        ping = timing;
        if (timing is null)
        {
            sends.Clear();
            ReadAsSet(null);
            return;
        }
        if (shown is not { } runTime) return;
        if (ActorControl.Confused) sends.Clear();
        sends.Sample(pose, runTime);
        if (acted) sends.Send(pose);
    }

    // As the server has them at that run time, or the last that came of them before it could.
    internal Placement? KnownAt(float runTime)
        => motion.CountsAt is { } there ? new Placement(there, Live.Rotation)
            : ping is { } timing && sends.Any ? sends.At(runTime - timing.LookBack)
            : null;

    // Whether the spot they are shown at is from that run time on their screen, or later.
    internal bool ShowsAsOf(float runTime) => !sends.Any || sends.Clock >= runTime;

    internal bool HeardUpTo(float runTime) => ping is not { } timing || !sends.Any || sends.Clock >= runTime - timing.LookBack;

    internal void JudgeAt(float runTime)
    {
        if (ping is not { } timing) return;
        judgedAt = runTime;
        // The server walks a confused player: it has them where they are.
        if (motion.CountsAt is null && ActorControl.Confused) ReadAsSet(null);
        else if (motion.CountsAt is null && sends.Any) ReadAsSent(sends, runTime - timing.LookBack);
        else ReadAsSet(KnownAt(runTime));
    }

    internal override Vector3 RecordedSpot
        => ping is { } timing && sends.Any ? sends.At(judgedAt - MathF.Max(0f, timing.LookBack - PingTiming.Recorded.LookBack)).Position : base.RecordedSpot;

    internal override bool Stirred(float seconds)
        => ping is { } timing && (sends.SentBetween(judgedAt - timing.LookBack - seconds, judgedAt - timing.LookBack) || Proxy is { IsCasting: true });

    private protected override void OnForced(ForcedMove move)
    {
        if (ping is not null && move is ForcedMove.Teleport teleport) motion.CountAt(teleport.To.Position);
    }

    public Vector3 PosePosition => motion.PosePosition;
    public Vector3 PoseVelocity => motion.PoseVelocity;
    public bool PoseJumping => motion.PoseJumping;

    // The owner's weapon as their last pose had it (null before the first), and as this copy
    // shows it: every copy spawns with it sheathed.
    public bool? PoseWeaponDrawn { get; internal set; }
    internal bool? ShownWeaponDrawn { get; set; }

    // A forced move here only moves the host's copy through the owner's poses; MultiplayerManager
    // drains these to tell the owning peer to apply them to their real character.
    internal IReadOnlyList<ForcedMove> DrainForcedMoves() => motion.DrainForced();

    // On a peer, whose poses of it don't show these: a launch, and where its body is put.
    internal void Fly(ForcedMove.Launch launch) => motion.Fly(launch);
    internal void LieAt(Placement placement) => motion.SetPlacement(placement);

    protected override void OnPacketSpawned(IBattleCharaProxy chara) => ActorControl.ZoneIn();

    public void OnKilled(bool byEnvironment)
    {
        GoDown(byEnvironment);
    }
}
