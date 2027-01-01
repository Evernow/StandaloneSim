using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.SimObjects;

// Common base for anything in the simulated world that has a BattleChara behind it
public abstract class SimCharacter : ISimObject, IPositioned
{
    // createMotion gets the character itself, which a derived constructor can't hand its base.
    private protected SimCharacter(Coordinates coordinates, Func<SimCharacter, CharacterMotion> createMotion)
    {
        Coordinates = coordinates;
        Motion = createMotion(this);
        Casting = new SimCast(this, coordinates);
    }

    // Authoritative list of statuses for character. In-game status list can be be little different and it's ok by design.
    private readonly List<SimStatus> statusList = [];

    // A status on it holds the others' timers (SimStatus.HoldingOtherTimers); set each tick before they run.
    internal bool StatusTimersHeld { get; private set; }

    // Null once the character has no native object to stand for (despawned).
    internal abstract IBattleCharaProxy? Proxy { get; }

    private protected CharacterMotion Motion { get; }

    internal SimCast Casting { get; }

    protected readonly Coordinates Coordinates;

    public virtual bool IsActive => Proxy is { Exists: true };

    // True while the character is rooted by an in-progress action (cast bar up or
    // release animation still playing): an ordered walk holds in place until it ends.
    // Types that simulate casts (SimEnemy) override it.
    public virtual bool AnimationLock => false;

    public GameObjectId GameObjectId => Proxy?.GameObjectId ?? default;
    public float HitboxRadius => Proxy?.HitboxRadius ?? 0f;
    public uint EntityId => Proxy?.EntityId ?? 0u;

    // For an NPC that wears this character's look (TEA's Fate Projections).
    public NpcAppearance? Appearance => FullAppearance is { } full ? full with { Extras = null } : null;

    // With the second dyes, the glasses and how the helmet is worn.
    public NpcAppearance? FullAppearance => Proxy?.Appearance;

    public virtual void Tick(float deltaSeconds)
    {
        StatusTimersHeld = statusList.Any(s => s.IsActive && s.HoldsOtherTimers);
        statusList.Update(deltaSeconds);
        FlushStatusList();
        RunRanOut();
        Casting.Tick(deltaSeconds);
        var gates = new MotionGates(this.IsAlive(), MovementLocked, AnimationLock, SpeedFactor());
        Motion.Tick(deltaSeconds, gates);
        StratPath?.Tick(deltaSeconds, gates);
        confusedChaseHold = MathF.Max(0f, confusedChaseHold - deltaSeconds);
    }

    internal void TickFrozen(float deltaSeconds)
    {
        foreach (var status in statusList) status.TickFrozen(deltaSeconds);
        statusList.RemoveAll(s => !s.IsActive);
        FlushStatusList();
        RunRanOut();
    }

    private float confusedChaseHold;

    // A confused character (ActorControl.Confused) chases its nearest ally; this stands the chase
    // still for a while, as a mechanic's own pause. A forced move in flight holds it too.
    public void HoldConfusedChase(float seconds) => confusedChaseHold = MathF.Max(confusedChaseHold, seconds);

    internal bool OnTheMove => Motion.IsMoving;

    // How long their walk lets them stand still on the way, and whether they do for a spell.
    internal float TimeToSpare { get; set; }
    internal bool StandsToCast { get; set; }

    internal bool ConfusedChaseHeld => confusedChaseHold > 0f || Motion.IsForcedMoving;


    public virtual void Despawn()
    {
        EndStatuses(null);
        Motion.Clear();
    }

    // Set by whoever seats or spawns the character in a world.
    internal SimEvents? SimEvents { get; set; }

    private void EndStatuses(StatusLossReason? reason, Func<ushort, bool>? keep = null)
    {
        foreach (var status in statusList.Where(s => keep?.Invoke(s.StatusId) != true)) status.End(reason);
        statusList.RemoveAll(s => keep?.Invoke(s.StatusId) != true);
    }

    // -------------------------
    // Location Subsystem
    // -------------------------

    // What mechanics and the AI read, like the server's position; CharacterMotion says where each
    // kind of character gets it.
    public Vector3 Position => ReadAs?.Position ?? Motion.Position;
    public float Rotation => ReadAs?.Rotation ?? Motion.Rotation;

    // Where they really are, on the screen of whoever plays them.
    internal Placement Live => new(Motion.Position, Motion.Rotation);

    // What Position and Rotation say in its place, for a player whose ping is simulated and for
    // anyone while a cast is decided late (EnemyActionHandler).
    internal Placement? ReadAs { get; set; }

    // Where Position was until this frame, when they walked here from it: a runner's jumps from send to
    // send, and what they ran through on the way.
    internal Vector3? WalkedFrom { get; private set; }

    private protected void ReadAsSent(SendHistory sends, double time)
    {
        var before = ReadAs?.Position;
        var now = sends.At(time);
        ReadAs = now;
        WalkedFrom = before is { } from && from != now.Position && sends.WalkedTo(time) ? from : null;
    }

    private protected void ReadAsSet(Placement? at)
    {
        ReadAs = at;
        WalkedFrom = null;
    }

    // A player judged as late as their ping would have it; null for everyone else, and while off.
    internal virtual PingTiming? Ping => null;

    // Where a scenario takes a spot at a time measured on a player's own screen: the delay of the
    // one who recorded it is in that time already.
    internal virtual Vector3 RecordedSpot => Position;

    // A move, a turn or an action the server knew of within `seconds` before it decides now.
    internal virtual bool Stirred(float seconds) => false;

    // Yalms (XZ) between Position and the model at the start of the last tick.
    public float ModelDivergence => Motion.ModelDivergence;
    public float MaxModelDivergence => Motion.MaxModelDivergence;

    // Teleport: an ActorSetPos.
    public void SetPosition(Vector3 position)
    {
        Motion.SetPosition(position);
        ReadWhereSet();
    }

    public void SetPosition(Placement placement)
    {
        Motion.SetPlacement(placement);
        ReadWhereSet();
    }

    public void SetRotation(float rotation)
    {
        Motion.SetPlacement(new Placement(Motion.Position, rotation));
        ReadWhereSet();
    }

    // A move of the sim's own, made while a cast is decided late, counts at once.
    private void ReadWhereSet()
    {
        if (ReadAs is not null && Ping is null) ReadAs = Live;
    }

    // Set on a party seat for the length of a run (SimParty.TraceStratPaths).
    internal StratPath? StratPath { get; set; }

    public void TurnTo(float rotation)
    {
        Motion.TurnTo(rotation);
        StratPath?.TurnTo(rotation);
    }
    public void Face(Vector3? target)
    {
        if (target is not { } t) return;
        Motion.Face(t);
        StratPath?.Face(t);
    }
    public void Face(IPositioned? target) => Face(target?.Position);

    // While a status locks movement only forced moves run (a forced Follow included); an AI order
    // is dropped, not deferred.
    public void MoveTo(Vector3 target, float speed = 6f, float? finalRotation = null)
    {
        if (!this.IsAlive() || MovementLocked) return;
        Motion.MoveTo(target, speed, finalRotation);
        StratPath?.MoveTo(target, speed, finalRotation);
    }
    public void MoveTo(Placement p) => MoveTo(p.Position);
    public void StopMoving()
    {
        Motion.Stop();
        StratPath?.Stop();
    }

    public void Intercept(SimTether? tether, float margin = 3f)
    {
        if (MovementLocked) return;
        Motion.Intercept(tether, margin);
        StratPath?.Intercept(tether, margin);
    }
    public bool IsIntercepting => Motion.IsIntercepting;
    public Vector3? MoveDestination => Motion.Destination;

    // An AI order; a mechanic that takes control uses ForceFollow. A null or dead target releases it.
    public void Follow(SimCharacter? target = null, float speed = 6f)
    {
        if (MovementLocked && target.IsAlive()) return;
        Motion.Follow(target, speed);
        StratPath?.Follow(target, speed);
    }

    // Forced movement says what the mechanic does; the motion sends what retail shows for this kind
    // of character. Each call below names the replay packets it stands for and what the sim sends:
    // the local player gets the packet retail sends the pushed player; a bot gets what a replay shows
    // for another player, ActorMoves its own client reports (flag 0x08 on a slide). A KO'd character
    // isn't moved.

    // Replay: ActionEffect entry 0x1F on the target, value = Knockback row; for a Direction 6 row
    // also ActorControlSelf 0xE1 to the pushed player; for an NPC, the NPC knockback packet. Usually
    // reached through an EnemyAction's Knockback(knockbackId) effect, which also puts the entry in
    // the ActionEffect.
    // Sim: player - nothing (the client slides itself from the entry), or 0xE1 for Direction 6;
    // bot - ActorMove slide with flag 0x08; NPC - the NPC knockback packet.
    public void Knockback(Vector3 source, uint knockbackRow)
    {
        if (Natives.Data.Knockback(knockbackRow) is { } row) Force(new ForcedMove.Knockback(source, row));
    }

    // Replay: ActorControlSelf 0xE1 to the pushed player with no Knockback entry in the
    // ActionEffect; p1 heading, p2 distance x10000, p3 duration x10000. Away from a caster through
    // an EnemyAction's Push(distance, speed) effect (UMAD Vacuum Wave).
    // Sim: player - 0xE1; bot - ActorMove slide with flag 0x08; NPC - the NPC knockback packet.
    public void Push(float heading, float distance, float durationSeconds)
        => Force(new ForcedMove.Push(heading, distance, durationSeconds));

    public void Push(Vector3 source, float distance, float durationSeconds)
        => Force(new ForcedMove.PushAway(source, distance, durationSeconds));

    // Replay: ActorControl 0xF1 on the carried character, p1/p2 the quantized destination (UMAD P1
    // arrows); chained carries ~1s apart, each after the first following 0xE5 WarpEnd.
    // Sim: 0xF1 for player and bot alike; no ActorMove while it plays.
    public void CarryTo(Vector3 destination, ushort? timeline = null, bool countsAtOnce = false) => Force(new ForcedMove.Carry(destination, timeline, countsAtOnce));

    // Replay (M12S's wind meteors): ActorControl 0xDC on the thrown character, sent to everyone: p1/p2
    // the quantized destination, p3 the GimmickJump row, | 0x10000 with no floor there. Their own client
    // moves them again 2.5s later; the others get 0xE5 WarpEnd at 2.6-2.8s and nothing in between.
    // Sim: 0xDC for player and bot alike, on every client's copy of a player too; no ActorMove while it
    // plays, and no WarpEnd (UNVERIFIED that a copy doesn't miss it).
    public void LaunchTo(Vector3 from, Vector3 destination, uint gimmickJump, bool pastTheEdge = false)
        => Force(new ForcedMove.Launch(from, destination, gimmickJump, pastTheEdge));

    // Replay (FRU P2 Frost Armor): ActorControl 0xDF on every sliding player, p1/p2 the quantized
    // destination and the slide's heading, p4 ActionTimeline icefloor_short.
    // Sim: 0xDF for a bot, with no ActorMove while it plays; the local player's client ignores it
    // and slides them itself, off their movement input.
    public void IceSlideTo(Vector3 destination, float durationSeconds) => Force(new ForcedMove.IceSlide(destination, durationSeconds));

    // The character's own run along a world heading (Placement.Rotation convention), straight
    // through anything in the way: Memory Loss runs its holder along their facing into the wall.
    // Replay: only the holder's own movement. Live: PlayerStateFlags condition 29 with the status,
    // after which the client runs its player by itself.
    // Sim: player - nothing, the condition comes with the status (SimPlayer); under the debug bot
    // it is steered; bot and NPC - ActorMoves at `speed` without the knockback flag.
    public void Walk(float heading, float distance, float speed)
    {
        if (distance > 0f && speed > 0f) Force(new ForcedMove.Walk(heading, distance, speed));
    }

    // A mechanic's snap, which a remote player's own client has to make; SetPosition is the
    // engine-side one. Replay and sim: ActorSetPos.
    public void TeleportTo(Placement placement) => ForceNow(new ForcedMove.Teleport(placement));

    // Replay (TEA's Ordained statuses): ActorControlSelf 0x602 to the marched player about every
    // 0.25s, the next point on a straight line with its heading and speed, then 0x603 at the end;
    // another player's march is ActorMoves. Sim: player - those ActorControlSelfs (UNVERIFIED how
    // the client walks on them); bot - ActorMoves; a remote player - its own client marches it.
    public void MarchTo(Vector3 destination, float speed) => Force(new ForcedMove.March(destination, speed));

    // Replay (UMAD P1 Confusion): the confused player's own movement, nothing that names the
    // target. Live, never in a replay: forced-move end + follow {target, 1} to the confused player
    // about every 0.1s, which only turns them; what walks them in retail is UNVERIFIED. A null or
    // dead target releases it, which always applies.
    // Sim: player - forced-move end + approach {range, target}, which the client walks itself;
    // bot - ActorMoves of the navigator's chase.
    public void ForceFollow(SimCharacter? target, float speed = 6f)
    {
        if (this.IsAlive() || target is null) ForceNow(new ForcedMove.Follow(target.IsAlive() ? target : null, speed));
    }

    private void Force(ForcedMove move)
    {
        if (this.IsAlive()) ForceNow(move);
    }

    private void ForceNow(ForcedMove move)
    {
        Motion.Force(move);
        OnForced(move);
        StratPath?.Force(move);
    }

    // An action's knockback or push, which moves the strat path only where the action would have caught it
    // (EnemyActionHandler).
    internal void TakePush(ForcedMove move)
    {
        if (this.IsAlive()) Motion.Force(move);
    }

    private protected virtual void OnForced(ForcedMove move) { }

    internal bool WalksWith(INavigated walker) => ReferenceEquals(Motion, walker);


    public void AttachLockonVfx(uint lockonId) => ActorControl.HeadMarker(lockonId);

    // FIXME: minor, keep track of tethers and slots attached to character
    public bool HasTetherInSlot0(ushort tetherId)
        => Proxy is { Exists: true } chara && chara.GetTetherId(0) == tetherId;

    // -------------------------
    // Status Subsystem
    // -------------------------

    // New, or refreshed in place: a positive duration restarts the countdown, nothing is lost, and the
    // gain is announced again, as retail does on a reapply.
    // statusParam: for a stacking status (sheet MaxStacks > 0), the stacks to add, default 1, capped
    // at MaxStacks; for any other status, its param (a transformation, a VFX variant…), default 0.
    // sourceObject tells apart same-id instances from different appliers (UMAD P1 Tele-portent applies
    // the same id twice with separate expiries).
    // During a player action's resolve (ActionResult.Collecting) the gain rides in its ActionEffect
    // instead of a separate GainEffect.
    public SimStatus AddStatus(ushort statusId, float duration = 0f, ushort? statusParam = null, GameObjectId sourceObject = default)
    {
        var result = ActionResult.Collecting;
        var inActionEffect = result is { IsCollecting: true } && !SimOnlyStatus.Is(statusId);
        var status = AddStatus(statusId, duration, statusParam, sourceObject, announceGain: !inActionEffect, hidden: false, listed: true, appliedBy: null);
        if (inActionEffect) result!.NoteStatusGain(this, status);
        return status;
    }

    // More time for one it holds: the client is shown the new time, and no gain.
    internal SimStatus LengthenStatus(SimStatus status, float duration)
        => AddStatus(status.StatusId, duration, SimStatus.IsStacking(status.StatusId) ? (ushort)0 : status.StatusParam, status.SourceObject,
            announceGain: false, hidden: false, listed: true, appliedBy: null);

    // One the action's packet doesn't name: it only appears in the status list.
    internal SimStatus AddStatusUnnamed(ushort statusId, float duration)
        => AddStatus(statusId, duration, null, default, announceGain: false, hidden: false, listed: true, appliedBy: null);

    // A new param for one it holds, its time running on.
    internal void ChangeStatusParam(SimStatus status, ushort param)
    {
        if (!status.IsActive || status.StatusParam == param) return;
        status.Refresh(0f, param);
        if (status.Slot >= 0 && !status.Hidden) statusListChanged = true;
    }

    // An action's effect: its ActionEffect carries the gain unless announceGain, and `hidden` keeps a
    // new status out of the status list until SimStatus.Reveal; refreshing one the client already
    // shows ignores it. listed false: the client learns of it from the action's EffectResult, with no
    // status list.
    internal SimStatus AddStatusFromAction(ushort statusId, float duration, ushort? statusParam, bool hidden, bool announceGain, bool listed,
        EnemyAction action, SimCharacter caster)
        => AddStatus(statusId, duration, statusParam, default, announceGain, hidden, listed, (action, caster));

    private SimStatus AddStatus(ushort statusId, float duration, ushort? statusParam, GameObjectId sourceObject, bool announceGain, bool hidden,
        bool listed, (EnemyAction Action, SimCharacter Caster)? appliedBy)
    {
        Core.DiagnosticLog.Info($"[SimCharacter] AddStatus: {DiagnosticName} gets status {statusId} (duration={duration:F1}, statusParam={statusParam?.ToString() ?? "default"}, source=0x{sourceObject.ObjectId:X}).");
        // Its time runs from the tick that adds it, which an event clock set back doesn't move.
        if (duration > 0f && SimEvents is { Late: > 0f and var late }) duration = MathF.Max(0.001f, duration - late);
        var existing = FindStatus(statusId, sourceObject);
        var previous = existing?.Stacks ?? 0;
        var param = SimStatus.IsStacking(statusId)
            ? (ushort)Math.Clamp(previous + (statusParam ?? 1), 1, (int)Natives.Data.Status(statusId)!.MaxStacks)
            : statusParam ?? 0;
        var status = existing ?? SpawnStatus(statusId, duration, param, sourceObject, announceGain, hidden, listed);
        if (existing is not null)
        {
            existing.Refresh(duration, param);
            if (existing.Slot >= 0 && !existing.Hidden)
            {
                if (listed) statusListChanged = true;
                if (announceGain && !unannouncedGains.Contains(existing)) unannouncedGains.Add(existing);
            }
        }
        SimEvents?.Raise(new StatusAdded(this, statusId, (ushort)status.Stacks, (ushort)previous, appliedBy?.Action, appliedBy?.Caster));
        return status;
    }

    // For logging: the party role when available, else the type name.
    private string DiagnosticName => (this as ISimPartyMember)?.Role.ToString() ?? GetType().Name;

    // One the spawn packet already carried: tracked like any other, with nothing sent for it.
    private protected void AddStatusFromSpawn(ushort statusId, ushort statusParam, uint sourceEntityId)
        => statusList.Add(new SimStatus(this, statusId, 0f, statusParam, sourceEntityId == 0xE0000000 ? default : new GameObjectId { ObjectId = sourceEntityId }, FreeStatusSlot(statusId), hidden: false));

    // One a multiplayer peer's client shows from the host's own list: read here like any other, and
    // sent nowhere, so it takes no slot.
    internal SimStatus ShowStatus(ushort statusId, ushort stacks, float remaining, GameObjectId sourceObject)
    {
        var status = new SimStatus(this, statusId, remaining, stacks, sourceObject, slot: -1, hidden: false);
        statusList.Add(status);
        return status;
    }

    // One a multiplayer peer's own press applied: the gain comes with that player's action, or on its own
    // (MultiplayerManager.OnPeerGained), so it is only listed here.
    internal SimStatus AddReportedStatus(ushort statusId, float duration, ushort? statusParam)
        => AddStatus(statusId, duration, statusParam, default, announceGain: false, hidden: false, listed: true, appliedBy: null);

    // A status of the same exclusion group gives up its slot to the new one, with no loss of its own,
    // once the new one shows.
    private SimStatus SpawnStatus(ushort statusId, float duration, ushort param, GameObjectId sourceObject, bool announceGain, bool hidden,
        bool listed)
    {
        var replaced = ExcludedBy(statusId);
        var slot = replaced is { Slot: >= 0 } ? replaced.Slot : FreeStatusSlot(statusId);
        var status = new SimStatus(this, statusId, duration, param, sourceObject, slot, hidden, replaced, listed);
        statusList.Add(status);
        if (status.Slot < 0 || hidden) return status;
        if (listed) statusListChanged = true;
        if (announceGain) unannouncedGains.Add(status);
        return status;
    }

    private const int StatusSlots = 60;

    private SimStatus? ExcludedBy(ushort statusId)
        => Natives.Data.Status(statusId) is { ExclusionGroup: not 0 and var group }
            ? statusList.FirstOrDefault(s => s.IsActive && s.StatusId != statusId && Natives.Data.Status(s.StatusId)?.ExclusionGroup == group)
            : null;

    // The lowest free slot, as the server fills them. Ids without a sheet row get none: the party
    // list and nameplates look the row up.
    private int FreeStatusSlot(ushort statusId)
    {
        if (SimOnlyStatus.Is(statusId) || Natives.Data.Status(statusId) is null) return -1;
        for (var slot = 0; slot < StatusSlots; slot++)
            if (!statusList.Any(s => s.IsActive && s.Slot == slot))
                return slot;
        return -1;
    }

    private bool statusListChanged;
    private readonly List<SimStatus> unannouncedGains = [];

    internal void StatusListChanged(SimStatus? gained = null)
    {
        statusListChanged = true;
        if (gained is not null && !unannouncedGains.Contains(gained)) unannouncedGains.Add(gained);
    }

    private readonly List<SimStatus> ranOut = [];

    internal void QueueRanOut(SimStatus status) => ranOut.Add(status);

    // One that throws would otherwise unwind SimParty.Tick and skip the rest of the frame.
    private void RunRanOut()
    {
        if (ranOut.Count == 0) return;
        var due = ranOut.ToArray();
        ranOut.Clear();
        foreach (var status in due)
        {
            try { status.RanOut?.Invoke(); }
            catch (Exception e) { Core.DiagnosticLog.Warn($"[SimCharacter] {DiagnosticName}'s status {status.StatusId} ran out and its handler threw: {e}"); }
        }
    }

    // Once per tick, however many statuses changed. A status removed and re-added within one tick
    // keeps its slot, so the client sees a refresh and doesn't replay the gain effects.
    private void FlushStatusList()
    {
        if (statusListChanged) SendStatusList(HealthNow, Proxy?.Mana ?? 0);
        foreach (var status in unannouncedGains)
            if (status.IsActive)
                ActorControl.GainEffect(status.StatusId, status.StatusParam);
        unannouncedGains.Clear();
    }

    // A gain an action's result collected but couldn't list: its flytext as any other gain's.
    internal void AnnounceGain(SimStatus status)
    {
        if (!unannouncedGains.Contains(status)) unannouncedGains.Add(status);
    }

    // The server's status list after a periodic tick, with the HP it holds.
    internal void ResendStatusList() => SendStatusList(HealthNow, Proxy?.Mana ?? 0);

    // Set while hits take real HP (PartyHealth); null: whatever HP the client shows stays.
    internal Vitals? Vitals { get; set; }

    internal uint HealthNow => Vitals?.Hp ?? Proxy?.Health ?? 0;

    internal void HealthChanged() => statusListChanged = true;

    internal void FillHealth() => SendStatusList(Proxy?.MaxHealth ?? 0, Proxy?.Mana ?? 0);

    // MP goes out on the status list, as the server's does.
    internal void SendMana(uint mana) => SendStatusList(HealthNow, mana);

    // HP no action dealt goes out on the status list, as the server's does.
    private protected void SendHealth(uint health) => SendStatusList(health, Proxy?.Mana ?? 0);

    private void SendStatusList(uint health, uint mana)
    {
        statusListChanged = false;
        if (Proxy is not { } chara) return;
        var slots = new StatusSlot[StatusSlots];
        foreach (var status in statusList)
            if (status.IsActive && status.Slot >= 0 && status.Listed is { } listed)
                slots[status.Slot] = listed;
        var shield = Vitals is { } its ? (float)its.Shield / its.Max : Mitigation.ShieldFraction(statusList.Where(s => s.IsActive).Select(s => s.StatusId));
        chara.ReceiveStatusList(slots, health, mana, (byte)Math.Clamp(shield * 100f, 0f, 100f));
    }

    // The whole status, or `stacks` of it; a non-stacking status, or its last stack, ends it.
    public void RemoveStatus(ushort statusId, int? stacks = null, GameObjectId sourceObject = default)
    {
        if (FindStatus(statusId, sourceObject) is not {} status) return;
        if (stacks is { } count && SimStatus.IsStacking(statusId) && status.Stacks > count)
        {
            status.Refresh(0f, (ushort)(status.Stacks - count));
            if (status.Slot >= 0 && !status.Hidden) statusListChanged = true;
            return;
        }
        Core.DiagnosticLog.Info($"[SimCharacter] RemoveStatus: {DiagnosticName} loses status {statusId}.");
        status.Despawn();
    }

    public SimStatus? FindStatus(ushort statusId, GameObjectId sourceObject = default)
    {
        foreach (var status in statusList)
        {
            if (status.IsActive && status.StatusId == statusId && status.SourceObject == sourceObject)
                return status;
        }
        return null;
    }

    public bool HasStatus(ushort statusId) => FindStatus(statusId) != null;

    // One that counts for a hit: with a simulated ping, a player's own only once the server has it up.
    internal SimStatus? FindProtection(ushort statusId) => FindStatus(statusId) is { } status && Protects(status) ? status : null;
    internal IEnumerable<SimStatus> Protections => statusList.Where(s => s.IsActive && Protects(s));
    private bool Protects(SimStatus status) => Ping is null || status.Landed;

    // What this client shows on the character, for a bot reading its own screen: on a peer the
    // sim's own list holds none of the host's statuses, which reach only its client. A status shows
    // one flush after AddStatus, and a hidden or sim-only one never does.
    public bool ShowsStatus(ushort statusId) => ShownStatus(statusId) is not null;

    public StatusSlot? ShownStatus(ushort statusId) => Proxy is { Exists: true } chara ? chara.FindStatus(statusId) : null;
    private readonly HashSet<Designation> designations = [];

    public void Designate(Designation designation) => designations.Add(designation);

    public bool IsDesignated(Designation designation) => designations.Contains(designation);

    public IReadOnlyList<(ushort StatusId, ushort Stacks, float RemainingTime)> ActiveStatusSnapshot =>
        statusList.Where(s => s.IsActive).Select(s => (s.StatusId, (ushort)s.Stacks, s.RemainingTime)).ToList();

    public IReadOnlyList<SimStatus> ActiveStatuses => statusList.Where(s => s.IsActive).ToList();

    private float SpeedFactor() => MovementSpeed.Factor(statusList);

    // A status's Lock* flags don't stop anyone client-side: the local player only through the
    // server's conditions (SimPlayer), doppels not at all, so the sheet is read here.
    public bool MovementLocked => AnyActiveStatusRow(row => row.LockMovement || row.LockControl) || statusList.Any(HoldsInPlace);
    public bool ActionsLocked => AnyActiveStatusRow(row => row.LockActions || row.LockControl);

    private protected bool AnyActiveStatusRow(Func<StatusRow, bool> predicate)
    {
        foreach (var status in statusList)
        {
            if (status.IsActive && Natives.Data.Status(status.StatusId) is { } row && predicate(row))
                return true;
        }
        return false;
    }

    // Its row locks nothing, but the server holds whoever gets it from the hit, half a second before it shows. They can still act.
    private const ushort FloatingFetters = 2304;
    private static bool HoldsInPlace(SimStatus status) => status is { IsActive: true } and ({ StatusId: FloatingFetters } or { HoldsInPlace: true });

    // Its row locks only actions, but the server raises a condition of its own for it, under which
    // the client runs its player straight ahead instead of holding them. UNVERIFIED in a sim run.
    private const ushort MemoryLoss = 1626;

    // The server's PlayerStateFlags for a player holding these statuses: SimPlayer's own, and a
    // remote seat's, for its owner's client.
    internal (bool Status, bool Control, bool Walk, bool Movement) PlayerAfflictions
    {
        get
        {
            var afflictions = (Status: false, Control: false, Walk: false, Movement: false);
            foreach (var status in statusList)
            {
                if (!status.IsActive || Natives.Data.Status(status.StatusId) is not { } row) continue;
                if (status.StatusId == MemoryLoss) afflictions.Walk = true;
                else afflictions.Status |= row.LockMovement || row.LockActions;
                afflictions.Movement |= HoldsInPlace(status);
                afflictions.Control |= row.LockControl;
            }
            return afflictions;
        }
    }


    // -------------------------
    // Other Subsystem
    // -------------------------

    public void PlayActionTimeline(ushort timelineId) => ActorControl.PlayActionTimeline(timelineId);

    public void VoiceLine(uint voiceLineId) => ActorControl.PlayVoiceLine(voiceLineId);

    public virtual void SetTargetable(bool targetable) => ActorControl.SetTargetable(targetable);

    public bool Dead { get; private set; }

    // Retail's death, all on one tick: 0x50 first for a death no action dealt (wall, falling off).
    protected bool GoDown(bool byEnvironment)
    {
        if (!MarkDead()) return false;
        if (byEnvironment) ActorControl.WallDeath(Proxy?.MaxHealth ?? 0);
        PlayDeath();
        return true;
    }

    // Split from PlayDeath for a death the client animates later than the server records it.
    protected bool MarkDead()
    {
        if (Dead) return false;
        Dead = true;
        Vitals?.Die();
        StopMoving();
        if (Proxy is { Exists: true } chara && chara.GetTetherId(0) != 0) ActorControl.ClearTether();
        return true;
    }

    protected void PlayDeath()
    {
        ActorControl.PlayDeathAnimation();
        ActorControl.SetMode(CharacterModes.Dead);
        EndStatuses(StatusLossReason.Died, LastingBond.Outlives);
        SendStatusList(0, 0);
    }

    protected void Revive()
    {
        if (!Dead) return;
        Dead = false;
        ActorControl.Revive();
        if (Proxy is { } chara) SendStatusList(chara.MaxHealth, chara.MaxMana);
    }

    // A party member outlives the run: back on its feet at full HP, with nothing the run put on it.
    internal virtual void ClearRunState()
    {
        Casting.CallOff();
        EndStatuses(null);
        designations.Clear();
        if (ActorControl.Confused) ActorControl.SetConfused(false);
        confusedChaseHold = 0f;
        Motion.Clear();
        if (Dead) Revive();
        else if (Proxy is { } chara) SendStatusList(chara.MaxHealth, chara.MaxMana);
    }

    private ActorControl? actorControl;
    public ActorControl ActorControl => actorControl ??= new ActorControl(() => Proxy);
}
