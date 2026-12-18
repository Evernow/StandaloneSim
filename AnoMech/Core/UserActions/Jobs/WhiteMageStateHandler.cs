using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// White Mage's server state: the Lily that fills only in combat, the spells Thin Air and Freecure make
// free, Temperance's party aura, and Liturgy of the Bell's second press, which the client shows only
// while the bell (an object the sim can't spawn) stands. Runs between ManaHandler and JobActionHandler:
// Thin Air and Freecure are read before the clears end them.
internal sealed unsafe class WhiteMageStateHandler : IUserActionHandler
{
    private const uint CureII = 135, Liturgy = 25862, LiturgyAgain = 28509;
    private const ushort Freecure = 155, ThinAir = 1217, Temperance = 1872, TemperanceAura = 1873, LiturgyStatus = 2709;
    private const float LilySeconds = 20f, TemperanceRadius = 50f;
    private const int SecretOfTheLily = 52, MaxLilies = 3;

    private readonly ManaBeforePress mana = new();
    private float lilyTimer;

    public void OnScenarioStart() => lilyTimer = 0f;

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.WhiteMage || Plugin.Game?.Player is not { } player) return;
        mana.Track(player);
        HealerParty.SyncAura(player, Temperance, TemperanceAura, TemperanceRadius);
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

    // The client's cost doesn't cover these (RSR's HasEnoughMP special-cases both), so the server
    // gives back what was charged. Freecure covers Cure II first, leaving Thin Air for the next spell.
    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.WhiteMage || Plugin.Game?.Player is not { } player) return;
        if (Natives.Data.Action(actionId) is not { PrimaryCostType: ManaHandler.MpCostType, PrimaryCostValue: > 0 }) return;
        if (actionId == CureII && player.HasStatus(Freecure))
        {
            mana.Refund(player, actionId);
            return;
        }
        if (!player.HasStatus(ThinAir)) return;
        mana.Refund(player, actionId);
        player.RemoveStatus(ThinAir);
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

// The player's MP just before a press, to give back what ManaHandler charged for it when the server
// makes the action free. MP only moves between presses on the regen tick, which runs before Track.
internal sealed class ManaBeforePress
{
    private uint before;

    public void Track(SimCharacter player)
    {
        if (player.Proxy is { Exists: true } chara) before = chara.Mana;
    }

    public void Refund(SimCharacter player, uint actionId)
    {
        if (player.Proxy is not { Exists: true } chara) return;
        var cost = Natives.PlayerActionState.MpCost(actionId);
        // MP left means the whole cost came off; at 0 it took only what there was.
        var spent = chara.Mana > 0 ? cost : Math.Min(cost, before);
        ManaHandler.Add(player, (int)spent);
    }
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
