using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Dark Knight's gauge timers and the effects that hang off another action: Darkside (Edge/Flood add
// 30 s to the gauge timer, to at most 60 s; Shadowbringer reads it), Dark Arts (set when The Blackest
// Night's barrier is used up, spent by the next Edge/Flood in place of its MP), each Blood Weapon stack
// a weaponskill or spell spends (Blood and MP), and Living Shadow's timer. Both timers are written every
// frame, as the server's countdown.
internal sealed unsafe class DarkKnightStateHandler : IUserActionHandler
{
    private const uint LivingShadow = 16472, BlackestNight = 7393, SaltedEarth = 3639, SaltAndDarkness = 25755, SaltAndDarknessHit = 25756;
    private static readonly uint[] EdgeAndFlood = [16466, 16467, 16469, 16470];
    private const ushort BlackestNightStatus = 1178, BloodWeapon = 742;
    private const float DarksideSeconds = 30f, DarksideMaxSeconds = 60f;
    // The timer starts once the shadow is out.
    private const float ShadowSeconds = 22f, ShadowDelay = 0.71f;
    private const int BloodWeaponBlood = 10, BloodWeaponBloodLevel = 66, BloodWeaponMp = 600, MaxBlood = 100;
    // A barrier gone with more left than this was used up; one that ran out had a frame's worth at most.
    private const float UsedUpSeconds = 0.1f;

    private float darkside, shadow, shadowDue;
    private Placement patch;
    private readonly List<(SimCharacter Holder, SimStatus Barrier, float Left)> barriers = [];

    public void OnScenarioStart()
    {
        darkside = shadow = shadowDue = 0f;
        barriers.Clear();
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.DarkKnight || Plugin.Game?.Player is not { } player) return;
        var g = JobGaugeEdit.Snapshot().DarkKnight;
        (darkside, shadow) = (g.DarksideTimer / 1000f, g.ShadowTimer / 1000f);
        patch = player.Placement();
        TrackBarriers(player);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.DarkKnight || Plugin.Game?.Player is not { } player) return;
        if (Natives.Data.Action(actionId) is { ActionCategory: 2 or 3 }) SpendBloodWeapon(player);
        if (EdgeAndFlood.Contains(actionId)) EdgeOrFlood();
        else if (actionId == LivingShadow) shadowDue = ShadowDelay;
        else if (actionId == BlackestNight) TrackBarriers(player);
        else if (actionId == SaltedEarth) patch = player.Placement();
        else if (actionId == SaltAndDarkness) Plugin.Game?.World.PressEvents.Add(0f, () => ActionEffectHandler.Follow(SaltAndDarknessHit, patch));
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.DarkKnight) return;
        WatchBarriers();
        if (shadowDue > 0f && (shadowDue -= deltaSeconds) <= 0f) shadow = ShadowSeconds;
        if (darkside <= 0f && shadow <= 0f) return;
        darkside = MathF.Max(darkside - deltaSeconds, 0f);
        shadow = MathF.Max(shadow - deltaSeconds, 0f);
        WriteTimers();
    }

    private static void SpendBloodWeapon(SimPlayer player)
    {
        // The one stack that waits for a hit: on the first enemy named, whatever befalls the others.
        if (!player.HasStatus(BloodWeapon) || !Hit.FirstBit) return;
        player.RemoveStatus(BloodWeapon, stacks: 1);
        ManaHandler.Add(player, BloodWeaponMp);
        if (Natives.PlayerActionState.Level < BloodWeaponBloodLevel) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->DarkKnight.Blood = (byte)Math.Min(edit.Gauge->DarkKnight.Blood + BloodWeaponBlood, MaxBlood);
    }

    // Dark Arts is spent in place of the MP: the client's cost is 0 while it holds.
    private void EdgeOrFlood()
    {
        if (Hit.Bit) darkside = MathF.Min(darkside + DarksideSeconds, DarksideMaxSeconds);
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        edit.Gauge->DarkKnight.DarkArtsState = 0;
        Write(edit.Gauge);
    }

    private void TrackBarriers(SimPlayer player)
    {
        if (Plugin.Game is not { } game) return;
        foreach (var member in game.World.Party.ActiveMembers())
            if (member.FindStatus(BlackestNightStatus) is { } barrier && barrier.ShownSource == player.GameObjectId
                && !barriers.Any(b => ReferenceEquals(b.Barrier, barrier)))
                barriers.Add((member, barrier, barrier.RemainingTime));
    }

    private void WatchBarriers()
    {
        var usedUp = false;
        for (var i = barriers.Count - 1; i >= 0; i--)
        {
            var (holder, barrier, left) = barriers[i];
            if (barrier.IsActive)
            {
                barriers[i] = (holder, barrier, barrier.RemainingTime);
                continue;
            }
            barriers.RemoveAt(i);
            usedUp |= left > UsedUpSeconds && holder.IsActive && !holder.Dead;
        }
        if (!usedUp) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->DarkKnight.DarkArtsState = 1;
    }

    private void WriteTimers()
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) Write(edit.Gauge);
    }

    private void Write(JobGaugeManager* jgm)
    {
        jgm->DarkKnight.DarksideTimer = (ushort)MathF.Ceiling(darkside * 1000f);
        jgm->DarkKnight.ShadowTimer = (ushort)MathF.Ceiling(shadow * 1000f);
    }
}
