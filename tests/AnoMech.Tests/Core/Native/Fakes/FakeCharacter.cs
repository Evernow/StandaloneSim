using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Tests;

// The native BattleChara behind a FakeBattleChara proxy: plain fields, plus the parts the engine
// advances on its own every frame (cast bar, server carry).
internal sealed class FakeCharacter(uint entityId, string name)
{
    // The real carry stands still this long, then has arrived by CarrySettledSeconds.
    private const float CarryStartDelay = 0.2f;
    private const float CarrySettledSeconds = 0.9f;

    public uint EntityId { get; } = entityId;
    public GameObjectId GameObjectId => new() { ObjectId = EntityId, Type = 0 };
    public string Name { get; set; } = name;
    public byte ClassJob { get; set; }
    // What the spawn named: its owner, SubKind (2 a pet, 5 a combatant) and ObjectType.
    public uint OwnerId { get; set; } = 0xE0000000;
    public byte SubKind { get; set; }
    public uint ObjectType { get; set; }
    public uint BaseId { get; set; }
    public uint ModelCharaId { get; set; }
    // Its weapons, gear and customize: a spawn's own, or a test's for a player.
    public AnoMech.Core.SimObjects.NpcAppearance? Appearance { get; set; }
    // A doppel's: the real player's look it was spawned in.
    public AnoMech.Core.Game.Party.PlayerLook? Look { get; set; }

    // Its CharacterModes and ModeParam, as AC 0x02 left them: a held emote loop.
    public (byte Mode, byte Param) Loop { get; set; } = (1, 0);
    // As AC 0x00 left a player's copy.
    public bool WeaponDrawn { get; set; }
    // The local player's in-combat flag, as ActorControl 0x04 sets it.
    public bool InCombat { get; set; }

    public Vector3 Position { get; set; }
    public float Rotation { get; set; }
    public float HitboxRadius { get; set; }

    public uint Health { get; set; }
    // An enemy's, as its last status list gave it.
    public uint ListedHealth { get; set; }
    public uint MaxHealth { get; set; }
    public uint Mana { get; set; }
    public uint MaxMana { get; set; }
    public byte TargetableStatus { get; set; }
    public GameObjectId TargetId { get; set; }
    public byte ModelState { get; set; }
    public bool HasDrawObject { get; set; }
    public bool IsDrawObjectVisible { get; set; }
    // What fades and loading leave of it: both whole but in a test.
    public float Opacity { get; set; } = 1f;
    public bool PartsLoaded { get; set; } = true;
    private float hiddenFor;

    public void Hide(float seconds) => (hiddenFor, Opacity) = (seconds, 0f);
    // How far beside the character its model stands.
    public float ModelStandsOff { get; set; }
    public Dictionary<byte, ushort> Tethers { get; } = new();
    // By id and source: one id applied by two sources is two entries, as in the status list. The spawn
    // packet names no source as 0xE0000000, the status list as 0.
    public static uint StatusSource(uint entityId) => entityId == 0xE0000000 ? 0 : entityId;
    public Dictionary<(ushort StatusId, uint Source), AnoMech.Core.Native.Interfaces.StatusSlot> Statuses
        => StatusSlots.Where(s => s.StatusId != 0).GroupBy(s => (s.StatusId, StatusSource(s.SourceEntityId))).ToDictionary(g => g.Key, g => g.First());

    // The StatusManager's slots, as status lists and EffectResults write them.
    public AnoMech.Core.Native.Interfaces.StatusSlot[] StatusSlots { get; } = new AnoMech.Core.Native.Interfaces.StatusSlot[60];
    // How long ago each slot was written: the client counts a timer down by itself between packets.
    public float[] StatusAges { get; } = new float[60];

    public bool IsCasting { get; set; }
    public uint CastActionId { get; set; }
    public float CurrentCastTime { get; set; }
    public float TotalCastTime { get; set; }

    // The local player's limit break gauge, as its HUD shows it.
    public AnoMech.Core.Native.Interfaces.LimitBreakBars LimitBreak { get; set; }

    private Vector3 carryStart;
    private Vector3? carryDestination;
    private float carryElapsed;

    public void StartCarry(Vector3 destination, float rotation)
    {
        glideRemaining = 0f;
        carryStart = Position;
        carryDestination = destination;
        carryElapsed = 0f;
        Rotation = rotation;
    }

    // A launch as GimmickJump row 30 flies it: it slows down over the ground until it's there, about 20y
    // up halfway, and past an edge it falls on until something puts it back.
    private const float LaunchArrivesAfter = 2.3f, LaunchPeaksAt = 1.21f, LaunchLandsAt = 2.42f, LaunchHeight = 20f, LaunchFallSpeed = 24f;
    private Vector3 launchStart;
    private Vector3? launchDestination;
    private bool launchedPastTheEdge;
    private float launchElapsed;

    public void StartLaunch(Vector3 destination, bool pastTheEdge)
    {
        glideRemaining = 0f;
        launchStart = Position;
        launchDestination = destination;
        launchedPastTheEdge = pastTheEdge;
        launchElapsed = 0f;
    }

    private void FlyLaunch(float deltaSeconds)
    {
        if (launchDestination is not { } destination) return;
        launchElapsed += deltaSeconds;
        var left = 1f - MathF.Min(1f, launchElapsed / LaunchArrivesAfter);
        var fromTheTop = launchElapsed / LaunchPeaksAt - 1f;
        var landed = launchElapsed >= LaunchLandsAt;
        var up = !landed ? LaunchHeight * (1f - fromTheTop * fromTheTop) : launchedPastTheEdge ? (LaunchLandsAt - launchElapsed) * LaunchFallSpeed : 0f;
        Position = Vector3.Lerp(launchStart, destination, 1f - left * left) + new Vector3(0f, up, 0f);
        if (landed && !launchedPastTheEdge) launchDestination = null;
    }

    // The client's ActorMove handling: a straight walk from where the model is to the packet's
    // position over 1s, or a snap when every axis is within 1/32y.
    private const float GlideSeconds = 1f;
    private const float GlideSnapDistance = 0.03125f;
    private Vector3 glideStep;
    private float glideRemaining;

    public void StartGlide(Vector3 target, float rotation)
    {
        Rotation = rotation;
        var delta = target - Position;
        if (MathF.Abs(delta.X) < GlideSnapDistance && MathF.Abs(delta.Y) < GlideSnapDistance && MathF.Abs(delta.Z) < GlideSnapDistance)
        {
            Position = target;
            glideRemaining = 0f;
            return;
        }
        glideStep = delta / GlideSeconds;
        glideRemaining = GlideSeconds;
    }

    // UNVERIFIED: how long the client slides; the packet carries no duration.
    public void StartSlide(Vector3 destination, float rotation) => StartGlide(destination, rotation);

    // The local player's own slide across Thin Ice.
    public void StartSlide(Vector3 destination, float rotation, float seconds)
    {
        Rotation = rotation;
        glideStep = (destination - Position) / seconds;
        glideRemaining = seconds;
    }

    public bool Sliding => glideRemaining > 0f;

    public void Teleport(Vector3 position, float rotation)
    {
        Position = position;
        Rotation = rotation;
        glideRemaining = 0f;
        launchDestination = null;
    }

    private Vector3 pushStart;
    private Vector3 pushOffset;
    private float pushDuration;
    private float pushElapsed;

    public void StartPush(float heading, float distance, float durationSeconds)
    {
        glideRemaining = 0f;
        pushStart = Position;
        pushOffset = new Vector3(MathF.Sin(heading), 0f, MathF.Cos(heading)) * distance;
        pushDuration = MathF.Max(0.01f, durationSeconds);
        pushElapsed = 0f;
    }

    // Straight at each step's point at its speed, and let go there, whether or not an end follows.
    // UNVERIFIED: the snap to the end point.
    private Vector3? marchPoint;
    private float marchSpeed;

    public void StartMarch(Vector3 point, float heading, float speed)
    {
        glideRemaining = 0f;
        marchPoint = point;
        marchSpeed = speed;
        Rotation = heading;
    }

    public void EndMarch(Vector3 point, float heading)
    {
        marchPoint = null;
        Position = point;
        Rotation = heading;
    }

    private void WalkMarch(float deltaSeconds)
    {
        if (marchPoint is not { } point) return;
        var away = point - Position;
        var gap = away.Length();
        var step = marchSpeed * deltaSeconds;
        if (gap > step)
        {
            Position += away / gap * step;
            return;
        }
        Position = point;
        marchPoint = null;
    }

    // The client walks a forced follow at run speed and stops at the target's hitbox edge.
    private const float RunSpeed = 6f;
    public FakeCharacter? ForcedFollowTarget { get; private set; }

    public void StartForcedFollow(FakeCharacter? target) => ForcedFollowTarget = target;

    private void WalkForcedFollow(float deltaSeconds)
    {
        if (ForcedFollowTarget is not { } target) return;
        var away = new Vector2(target.Position.X - Position.X, target.Position.Z - Position.Z);
        var gap = away.Length() - HitboxRadius - target.HitboxRadius;
        if (gap <= 0f) return;
        var dir = away / away.Length();
        var step = dir * MathF.Min(gap, RunSpeed * deltaSeconds);
        Position += new Vector3(step.X, 0f, step.Y);
        Rotation = MathF.Atan2(dir.X, dir.Y);
    }

    // The engine's own per-frame update, which runs after the plugin's.
    public void Tick(float deltaSeconds)
    {
        if (hiddenFor > 0f && (hiddenFor -= deltaSeconds) <= 0f) Opacity = 1f;
        for (var slot = 0; slot < StatusAges.Length; slot++) StatusAges[slot] += deltaSeconds;
        WalkForcedFollow(deltaSeconds);
        WalkMarch(deltaSeconds);
        FlyLaunch(deltaSeconds);
        if (glideRemaining > 0f)
        {
            var dt = MathF.Min(deltaSeconds, glideRemaining);
            Position += glideStep * dt;
            glideRemaining -= dt;
        }

        if (IsCasting)
        {
            CurrentCastTime = MathF.Min(CurrentCastTime + deltaSeconds, TotalCastTime);
            // UNVERIFIED: whether the engine drops IsCasting at a full bar or only on the
            // ActionEffect; SimCast reads the full CurrentCastTime either way.
            if (CurrentCastTime >= TotalCastTime) IsCasting = false;
        }

        if (pushDuration > 0f)
        {
            pushElapsed += deltaSeconds;
            var t = Math.Clamp(pushElapsed / pushDuration, 0f, 1f);
            Position = pushStart + pushOffset * (1f - (1f - t) * (1f - t));
            if (t >= 1f) pushDuration = 0f;
        }

        if (carryDestination is { } destination)
        {
            carryElapsed += deltaSeconds;
            var t = Math.Clamp((carryElapsed - CarryStartDelay) / (CarrySettledSeconds - CarryStartDelay), 0f, 1f);
            var eased = 1f - (1f - t) * (1f - t) * (1f - t);
            Position = Vector3.Lerp(carryStart, destination, eased);
            if (t >= 1f) carryDestination = null;
        }
    }
}
