using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// White Mage's server state: the Lily that fills only in combat, the spell that spends Thin Air, what Temperance
// and Asylum give whoever is in reach, and Liturgy of the Bell's second press, which the client shows only
// while the bell (an object the sim can't spawn) stands, with the heal for the stacks it has left. Runs between
// ManaHandler, whose cost reads Thin Air and Freecure, and JobActionHandler, whose clears end Freecure.
internal sealed unsafe class WhiteMageStateHandler : IUserActionHandler
{
    private const uint CureII = 135, Asylum = 3569, Liturgy = 25862, LiturgyAgain = 28509, LiturgyHeal = 25864;
    private const ushort Freecure = 155, ThinAir = 1217, Temperance = 1872, TemperanceAura = 1873, LiturgyStatus = 2709;
    private const ushort AsylumAura = 1912;
    private const float LilySeconds = 20f, TemperanceRadius = 50f, AsylumRadius = 15f, AuraSeconds = 5f;
    private const float BellHealsAfter = 0.13f;
    private const int SecretOfTheLily = 52, MaxLilies = 3;

    private float lilyTimer;
    private readonly Aura temperance = new(), asylum = new();
    private Placement asylumSpot, bell;

    public void OnScenarioStart()
    {
        lilyTimer = 0f;
        temperance.End();
        asylum.End();
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.WhiteMage || Plugin.Game?.Player is not { } player) return;
        lilyTimer = JobGaugeEdit.Snapshot().WhiteMage.LilyTimer / 1000f;
        asylumSpot = bell = player.Placement();
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.WhiteMage || Plugin.Game?.Player is not { } player) return;
        temperance.TickAura(deltaSeconds, player, Temperance, TemperanceAura, AuraSeconds, TemperanceRadius);
        asylum.TickAura(deltaSeconds, player, JobActions.AsylumStatus, AsylumAura, AuraSeconds, AsylumRadius, asylumSpot);
        if (player.FindStatus(LiturgyStatus) is { } standing) standing.RanOut = () => Ring(standing.Stacks, BellHealsAfter);
        TickLily(deltaSeconds);
    }

    // Trait 196: a Lily every 20 s "engaged in combat"; the ring holds out of combat and empties at 3.
    private void TickLily(float dt)
    {
        if (Natives.PlayerActionState.Level < SecretOfTheLily) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        ref var g = ref jgm->WhiteMage;
        if (g.Lily >= MaxLilies)
        {
            lilyTimer = 0f;
            g.LilyTimer = 0;
            return;
        }
        if (!HealerParty.InCombat) return;
        lilyTimer += dt;
        if (lilyTimer >= LilySeconds)
        {
            lilyTimer -= LilySeconds;
            g.Lily++;
        }
        g.LilyTimer = (short)(g.Lily >= MaxLilies ? 0 : lilyTimer * 1000f);
    }

    // Freecure covers Cure II first, leaving Thin Air for the next spell.
    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.WhiteMage || Plugin.Game?.Player is not { } player) return;
        if (actionId == Asylum) asylumSpot = player.SpotOf(location);
        else if (actionId == Liturgy) bell = player.SpotOf(location);
        else if (actionId == LiturgyAgain && player.FindStatus(LiturgyStatus) is { Stacks: > 0 and var left }) Ring(left, BellHealsAfter);
        if (Natives.Data.Action(actionId) is not { PrimaryCostType: ManaHandler.MpCostType, PrimaryCostValue: > 0 }) return;
        if (actionId == CureII && player.HasStatus(Freecure)) return;
        player.RemoveStatus(ThinAir);
    }

    // The bell's heal for every stack nobody's wounds have spent.
    private void Ring(int stacks, float after)
    {
        var spot = bell;
        Plugin.Game?.World.PressEvents.Add(after, () => ActionEffectHandler.Follow(LiturgyHeal, spot, stacks));
    }

    public uint? AdjustActionId(uint actionId)
        => actionId == Liturgy && BellStands() ? LiturgyAgain : null;

    public uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast)
    {
        if (actionType != ActionType.Action || actionId is not (Liturgy or LiturgyAgain) || !BellStands()) return null;
        return checkRecast && !HealerRecast.Ready(LiturgyAgain) ? null : 0u;
    }

    // The bell lasts exactly as long as its stacks on the White Mage.
    private static bool BellStands()
        => PlayerJob.Current == JobId.WhiteMage && Plugin.Game?.Player is { } player && player.HasStatus(LiturgyStatus);
}

internal static class HealerRecast
{
    // A charge (or the action) is back, as the client counts it.
    public static bool Ready(uint actionId)
    {
        var state = Natives.PlayerActionState;
        var (elapsed, total) = state.Recast(state.RecastGroup(actionId));
        var charges = Math.Max(1, (int)(Natives.Data.Action(actionId)?.MaxCharges ?? 1));
        return total <= 0f || elapsed >= total / charges;
    }
}
