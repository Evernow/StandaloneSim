using System;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects.Pets;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.SimObjects;

public sealed class SimStatus : ISimObject
{
    private readonly SimCharacter target;
    private float duration;
    private float elapsed;
    private float startsIn;

    public ushort StatusId { get; }
    public GameObjectId SourceObject { get; }

    // Who the client is told applied it; unlike SourceObject, not part of the status's identity.
    internal GameObjectId? ShownSource { get; set; }

    // Put there by a player's own button or their pet, not by the fight.
    internal bool FromParty { get; private set; }

    public bool IsActive { get; private set; }

    // The percent of a buff that is weaker than its status says (fewer dance steps or codas).
    internal int? Strength { get; set; }

    // What the client is sent: the stack count of a stacking status, the param of any other.
    public ushort StatusParam { get; private set; }

    // A non-stacking status counts as one stack while held.
    public int Stacks => IsStacking(StatusId) ? StatusParam : 1;

    // A stacking status has MaxStacks on its sheet row; a sim-only id has no row.
    internal static bool IsStacking(ushort statusId) => Natives.Data.Status(statusId) is { MaxStacks: > 0 };

    // The StatusManager slot the client shows it in; -1 for a status the client never sees.
    internal int Slot { get; }

    // In effect for the sim but left out of the status list until Reveal, like a status the server
    // only shows the client with the action's EffectResult.
    internal bool Hidden { get; private set; }

    // False from a player's press until the server would have applied it (Landing); once true it stays.
    internal bool Landed { get; private set; } = true;

    // Seconds until its time runs.
    internal float StartsIn => startsIn;

    // What its slot held before a press gave it (again).
    private StatusSlot? before;

    // What the server's list has in its slot; null for nothing. One still to land has its whole time, negative,
    // which the client shows standing still, where the press is listed at once, else what was there before.
    internal StatusSlot? Listed
        => Hidden ? null
            : startsIn <= 0f ? InSlot(RemainingTime)
            : Landing.IsListedAtThePress(StatusId, onPresser: target is ISimPartyMember && AppliedBy == target.GameObjectId.ObjectId) ? InSlot(-RemainingTime)
            : before;

    private uint AppliedBy => (ShownSource ?? SourceObject).ObjectId is var id and not 0 ? id : target.GameObjectId.ObjectId;

    private StatusSlot InSlot(float remaining) => new(StatusId, StatusParam, remaining, (ShownSource ?? SourceObject).ObjectId) { Strength = Strength };

    // Just given: its time runs only `seconds` from now, when the client is told so.
    internal void StartIn(float seconds)
    {
        if (!IsActive || seconds <= 0f) return;
        if (elapsed == 0f && !everTicked) Landed = false;
        startsIn = seconds;
    }

    private bool everTicked;

    // 0 = permanent until removed.
    public float RemainingTime => duration > 0f ? Math.Max(0f, duration - elapsed) : 0f;

    // Once the status has run out, never when it was removed first. Runs after its holder's status
    // pass, since a death it deals clears the list being ticked.
    public Action? RanOut { get; set; }

    // The status of the same exclusion group this one takes the place of when it shows.
    private SimStatus? replaces;

    // False while the client is to learn of it from an EffectResult rather than the status list.
    private bool listed;

    internal SimStatus(SimCharacter target, ushort statusId, float duration, ushort statusParam, GameObjectId sourceObject, int slot, bool hidden,
        SimStatus? replaces = null, bool listed = true)
    {
        this.replaces = replaces;
        this.listed = listed;
        this.target = target;
        this.duration = duration;
        StatusId = statusId;
        SourceObject = sourceObject;
        IsActive = true;
        StatusParam = statusParam;
        Slot = slot;
        Hidden = hidden;
        if (!hidden) Replace();
    }

    private void Replace()
    {
        before = replaces?.Listed;
        replaces?.End(StatusLossReason.Replaced, announceLoss: false, listed);
        replaces = null;
    }

    // Shows `applier` as the status's source, e.g. a boss's own transformation.
    public SimStatus ShownAsFrom(SimCharacter applier)
    {
        ShownSource = applier.GameObjectId;
        FromParty = applier is ISimPartyMember or SimPet;
        return this;
    }

    // While it lasts, every other status on its holder keeps its remaining time; its own runs on
    // (TEA's Temporal Displacement).
    internal bool HoldsOtherTimers { get; private set; }

    public SimStatus HoldingOtherTimers()
    {
        HoldsOtherTimers = true;
        return this;
    }

    // Its holder can't take a step, though its sheet row locks nothing.
    internal bool HoldsInPlace { get; private set; }

    public SimStatus HoldingInPlace()
    {
        HoldsInPlace = true;
        return this;
    }

    internal void Reveal(bool announceGain = false)
    {
        if (!Hidden) return;
        Hidden = false;
        if (IsActive) Replace();
        if (IsActive && Slot >= 0 && listed) target.StatusListChanged(announceGain ? this : null);
        listed = true;
    }

    // Applying it again with these values changes nothing: same param, and either permanent or added
    // this tick (its timer runs, and the status list goes out, only from the character's next tick).
    // A stack or a hidden status always changes.
    internal bool IsUnchangedBy(float duration, ushort statusParam)
        => IsActive && !Hidden && !IsStacking(StatusId) && StatusParam == statusParam
           && (this.duration <= 0f ? duration <= 0f : elapsed == 0f && this.duration == duration);

    internal void Refresh(float duration, ushort statusParam)
    {
        if (duration > 0f)
        {
            if (startsIn <= 0f) before = Listed;
            this.duration = duration;
            elapsed = 0f;
            startsIn = 0f;
            // A press of their own says right after this that it has yet to land.
            if (!Landed && target.Ping is not null)
            {
                Landed = true;
                everTicked = false;
            }
        }
        StatusParam = statusParam;
    }

    public void Tick(float deltaSeconds)
    {
        if (!IsActive || (target.StatusTimersHeld && !HoldsOtherTimers)) return;
        everTicked = true;
        if (startsIn > 0f)
        {
            startsIn -= deltaSeconds;
            if (startsIn > 0f)
            {
                AgeBefore(deltaSeconds);
                return;
            }
            deltaSeconds = -startsIn;
            startsIn = 0f;
            Landed = true;
            if (Slot >= 0 && !Hidden) target.StatusListChanged();
        }
        if (duration <= 0f) return;
        elapsed += deltaSeconds;
        if (elapsed < duration) return;
        End(StatusLossReason.Expired);
        if (RanOut is not null) target.QueueRanOut(this);
    }

    private void AgeBefore(float deltaSeconds)
    {
        if (before is not { RemainingTime: > 0f and var left } held) return;
        before = left > deltaSeconds ? held with { RemainingTime = left - deltaSeconds } : null;
        if (before is null && Slot >= 0) target.StatusListChanged();
    }

    // The run is frozen: a player's own runs on. The fight's stays, its time counting down as the client shows it.
    internal void TickFrozen(float deltaSeconds)
    {
        if (FromParty || startsIn > 0f) Tick(deltaSeconds);
        else if (IsActive && duration > 0f && !target.StatusTimersHeld) elapsed += deltaSeconds;
    }

    public void Despawn() => End(StatusLossReason.Removed);

    // announceLoss false: the client learns of it from a status packet alone, as from an EffectResult.
    // listed false: from the EffectResult alone, with no status list.
    internal void Despawn(bool announceLoss, bool listed = true) => End(StatusLossReason.Removed, announceLoss, listed);

    // A null reason raises nothing: the character itself is going away, or leaving the run.
    internal void End(StatusLossReason? reason, bool announceLoss = true, bool listed = true)
    {
        if (!IsActive) return;
        var shown = Listed is not null;
        IsActive = false;
        if (Slot >= 0 && shown)
        {
            if (listed) target.StatusListChanged();
            if (announceLoss) target.ActorControl.LoseEffect(StatusId, StatusParam, SourceObject);
        }
        if (reason is { } why) target.SimEvents?.Raise(new StatusLost(target, StatusId, (ushort)Stacks, why));
    }
}
