using System;
using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// The server's side of the player's MP: what each press spends, and the regen tick that gives it back.
internal sealed class ManaHandler : IUserActionHandler
{
    public const byte MpCostType = 3;
    public const float TickSeconds = 3f;

    private float tickTimer;

    public void OnScenarioStart() => tickTimer = 0f;

    // Before JobActionHandler, which ends the statuses (Thin Air) and moves the gauge (Astral Fire)
    // the client's cost reads.
    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || Plugin.Game?.Player is not { } player) return;
        if (Natives.Data.Action(actionId) is not { PrimaryCostType: MpCostType }) return;
        Add(player, -(int)Natives.PlayerActionState.MpCost(actionId));
    }

    public bool StopsWithTime => false;

    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player) return;
        tickTimer += deltaSeconds;
        if (tickTimer < TickSeconds) return;
        tickTimer -= TickSeconds;
        if (player.Dead) return;
        Add(player, ManaRegen.PerTick(player));
    }

    public static void Add(SimCharacter character, int amount)
    {
        if (amount == 0 || character.Proxy is not { Exists: true } chara) return;
        var mana = Math.Clamp((long)chara.Mana + amount, 0, chara.MaxMana);
        // The packet names all of it, also what doesn't fit.
        if (amount > 0) ActionResult.Collecting?.NoteMpGain(character, amount);
        if (mana != chara.Mana) character.SendMana((uint)mana);
    }
}

// What one server tick restores: the base rate, what the job's gauge does to it, and the statuses
// that add their own (JobActions' tables).
internal static class ManaRegen
{
    // Out of combat the often-quoted 600 is unconfirmed; the sim's runs are in combat throughout.
    public const int InCombat = 200, OutOfCombat = 600;

    public static int PerTick(SimCharacter player)
    {
        var state = Natives.PlayerActionState;
        var rate = InCombatNow() ? InCombat + PietyBonus(state.Level, state.Piety) : OutOfCombat;
        if (JobActions.ManaRate(PlayerJob.Current)?.Invoke(rate) is { } adjusted) rate = adjusted;
        foreach (var (statusId, amount) in JobActions.ManaPerTick)
            if (player.HasStatus(statusId)) rate += amount;
        return rate;
    }

    // What Piety above the level's base adds to an in-combat tick: floor(150 * (PIE - MAIN) / DIV), MAIN
    // and DIV being the level's modifiers. Every job has the base unless its gear adds Piety, so in
    // practice only healers gain. Levels between the ultimates' get none.
    public static int PietyBonus(byte level, int piety)
    {
        (int Main, int Div)? modifiers = level switch
        {
            70 => (292, 900),   // UNVERIFIED: 70-90's; 100's are the published ones.
            80 => (340, 1300),
            90 => (390, 1900),
            100 => (440, 2780),
            _ => null,
        };
        return modifiers is { } m && piety > m.Main ? 150 * (piety - m.Main) / m.Div : 0;
    }

    private static bool InCombatNow() => Plugin.Game?.World.Party.InCombat ?? false;
}
