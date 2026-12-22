using System;
using AnoMech.Core;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Multiplayer;

// Offline mode only. The host's Start holds every client's input, from the start check until that
// client's run is up, at most StartHoldSeconds: nothing new begins while whatever would keep someone
// out (a cast, a jump, the last action) passes. The run starts once it has for everyone; what still
// stands after StartCheckReplyMaxWaitSeconds refuses it. In the real game a client never blocks the
// player's input, and only a settle is waited out.
public sealed partial class MultiplayerManager
{
    public const float StartHoldSeconds = 3f;
    // Past this a client's entry goes ahead, and the zone's own check says why if it still can't.
    private const float HeldEntryMaxSeconds = 10f;

    // Offline mode controls the client: no server sees what it does.
    public Func<bool> IsOfflineMode { get; set; } = () => Offline.OfflineSession.InWorld;

    // A pose never passes by itself, and a held player can't move out of it: the Start jumps them out.
    public bool StartEndsOwnPose => IsOfflineMode() && Natives.Emotes.OwnLoop.Mode != NormalMode;

    // Seconds the hold has left; null when this client's input isn't held.
    public float? StartHoldLeft { get; private set; }

    private (Action Enter, float Waited)? heldEntry;

    // A client can look free between a pose's end and the jump out of it counting as one, so that jump
    // is waited out from its press. Any jump is, until its landing has settled.
    private const float JumpSeconds = 0.8f;
    private const float LandingSettleSeconds = 0.5f;
    private float ownJumpLeft;

    // The player's own override on the notice.
    public void ReleaseStartHold() => EndStartHold("the player let go");

    private void BeginStartHold()
    {
        if (!IsOfflineMode()) return;
        if (StartEndsOwnPose)
        {
            var jumped = Natives.PlayerInput.Jump();
            if (jumped) ownJumpLeft = JumpSeconds + LandingSettleSeconds;
            DiagnosticLog.Info($"[Multiplayer] Start: {(jumped ? "jumping out of an emote" : "the client refused the jump out of an emote")}.");
        }
        StartHoldLeft = StartHoldSeconds;
        Natives.PlayerInput.InputHeld = true;
        DiagnosticLog.Info($"[Multiplayer] Start: holding this client's input for up to {StartHoldSeconds:F0}s.");
    }

    private void EndStartHold(string why)
    {
        if (StartHoldLeft == null) return;
        StartHoldLeft = null;
        Natives.PlayerInput.InputHeld = false;
        DiagnosticLog.Info($"[Multiplayer] Start: input hold ended ({why}).");
    }

    private void TickStartHold(float deltaSeconds)
    {
        ownJumpLeft = Natives.PlayerInput.IsJumping ? LandingSettleSeconds : MathF.Max(0f, ownJumpLeft - deltaSeconds);
        if (StartHoldLeft is not { } left) return;
        if ((left -= deltaSeconds) <= 0f) EndStartHold($"{StartHoldSeconds:F0}s passed");
        else StartHoldLeft = left;
    }

    // The host's own part of the check. Answered last, so that its entry follows while it's still clear.
    private void AnswerOwnStartCheck()
    {
        if (pendingStartResponses is not { } pending || !pending.Contains(MyPeerId)) return;
        Natives.Zone.EndSpeedBuffs();
        var reason = CheckOwnStartReadiness(out var settling);
        if (reason == null ? pending.Count > 1 : settling != null && startCheckTimer < StartCheckReplyMaxWaitSeconds) return;
        OnStartCheckAnswer(MyPeerId, reason);
    }

    // A restart inside the zone waits for no jump, as it waits for nothing else.
    private string? OwnEntryBlock(out string? settling)
    {
        if (Natives.Zone.StartBlockedReason(out settling) is { } blocked) return blocked;
        if (!IsOfflineMode() || Natives.Zone.IsActive || ownJumpLeft <= 0f) return null;
        return settling = "a jump";
    }

    // The hold can end between a client's answer and its entry, and its player be busy again.
    private string? HeldEntryBlock() => IsOfflineMode() ? OwnEntryBlock(out _) : null;

    private void EnterOnceClear(Action enter)
    {
        if (HeldEntryBlock() is not { } waiting)
        {
            enter();
            return;
        }
        DiagnosticLog.Info($"[Multiplayer] Start: entering once this passes: {waiting}.");
        heldEntry = (enter, 0f);
    }

    private void TickHeldEntry(float deltaSeconds)
    {
        if (heldEntry is not { } held) return;
        var waited = held.Waited + deltaSeconds;
        if (HeldEntryBlock() != null && waited < HeldEntryMaxSeconds)
        {
            heldEntry = (held.Enter, waited);
            return;
        }
        heldEntry = null;
        held.Enter();
    }
}
