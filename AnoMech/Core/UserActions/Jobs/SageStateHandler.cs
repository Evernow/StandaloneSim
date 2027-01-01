using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Sage's server state: the MP the Eukrasian forms spend, the Soteria stack each Kardia heal uses, Pneuma's
// heal, an action of its own, and the Addersting a used-up barrier gives.
internal sealed class SageStateHandler : IUserActionHandler
{
    // The Eukrasian forms' cost type: MP at the same scale as type 3 (job guide: E. Diagnosis 800, E. Dosis
    // III 400), which ManaHandler doesn't charge and nothing modifies.
    private const byte EukrasianMpCostType = 70;
    private const ushort Kardia = LastingBond.Kardia, Kardion = LastingBond.Kardion, Soteria = 2610;
    private const uint KardiaAction = 24285, Pneuma = 24318, PneumaHeal = 27524;
    private const float PneumaHealsAfter = 0.57f;

    private const ushort EukrasianDiagnosis = 2607, DifferentialDiagnosis = 2608, EukrasianPrognosis = 2609;
    private const ushort HallowedGround = 82, Superbolide = 1836;

    private readonly LastingBond kardia = new(Kardia, Kardion);
    private readonly List<SimCharacter> hit = [];

    // Without real HP a barrier has no amount: the first hit uses one up. Eukrasian Diagnosis's goes before
    // Differential Diagnosis's, which gives nothing, and Eukrasian Prognosis's gives only on the Sage.
    public void OnPartyHit(SimCharacter member)
    {
        if (PlayerJob.Current == JobId.Sage && Plugin.Game?.World.Numbers is null && !member.HasStatus(HallowedGround) && !member.HasStatus(Superbolide)) hit.Add(member);
    }

    // A tick later: whoever the hit killed loses theirs unused.
    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current == JobId.Sage && Plugin.Game?.World.Numbers is not null) WatchBarriers();
        if (hit.Count == 0 || Plugin.Game?.Player is not { } player) return;
        foreach (var member in hit)
        {
            if (Barriers.FirstOrDefault(id => member.FindStatus(id) is { } s && s.ShownSource == player.GameObjectId) is not (> 0 and var barrier)) continue;
            member.RemoveStatus(barrier);
            if (barrier == EukrasianDiagnosis || barrier == EukrasianPrognosis && ReferenceEquals(member, player)) JobActions.SgeGiveAddersting();
        }
        hit.Clear();
    }

    // With real HP the hits take them; one gone early on someone still up was used up.
    private void WatchBarriers()
    {
        if (Plugin.Game?.Player is not { } player) return;
        foreach (var member in Plugin.Game.World.Party.ActiveMembers())
            foreach (var id in Barriers)
                if (member.FindStatus(id) is { } its && its.ShownSource == player.GameObjectId && !held.Any(h => ReferenceEquals(h.Barrier, its))) held.Add((member, its, its.RemainingTime));
        for (var i = held.Count - 1; i >= 0; i--)
        {
            var (holder, barrier, left) = held[i];
            if (barrier.IsActive)
            {
                held[i] = (holder, barrier, barrier.RemainingTime);
                continue;
            }
            held.RemoveAt(i);
            if (left > UsedUpSeconds && Plugin.Game.World.Events.Elapsed > turnedToHealing && holder.IsActive && !holder.Dead && (barrier.StatusId == EukrasianDiagnosis || barrier.StatusId == EukrasianPrognosis && ReferenceEquals(holder, player))) JobActions.SgeGiveAddersting();
        }
    }

    private const uint Pepsis = 24301;
    private const float PepsisLands = 1.5f;
    private float turnedToHealing = float.MinValue;

    // One that ran out had a frame's worth at most.
    private const float UsedUpSeconds = 0.1f;
    private readonly List<(SimCharacter Holder, SimStatus Barrier, float Left)> held = [];

    private static readonly ushort[] Barriers = [EukrasianDiagnosis, EukrasianPrognosis, DifferentialDiagnosis];

    public void OnScenarioStart()
    {
        hit.Clear();
        held.Clear();
        turnedToHealing = float.MinValue;
        if (PlayerJob.Current != JobId.Sage) kardia.End();
        else if (Plugin.Game?.Player is { } player) kardia.Restore(player);
    }

    // The spells whose tooltip carries "Restores HP to targets under the effect of Kardion granted by you".
    private static bool HealsKardion(uint actionId) => actionId is
        24283 or 24306 or 24312 or   // Dosis I-III
        24293 or 24308 or 24314 or 37032 or   // Eukrasian Dosis I-III, Eukrasian Dyskrasia
        24289 or 24307 or 24313 or   // Phlegma I-III
        24297 or 24315 or            // Dyskrasia I-II
        24304 or 24316 or            // Toxikon I-II
        Pneuma;

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Sage || Plugin.Game?.Player is not { } player) return;
        if (Natives.Data.Action(actionId) is { PrimaryCostType: EukrasianMpCostType } row)
            ManaHandler.Add(player, -row.PrimaryCostValue * 100);
        if (actionId == KardiaAction) kardia.Name(targetId);
        if (actionId == Pepsis) turnedToHealing = Plugin.Game.World.Events.Elapsed + PepsisLands;
        if (actionId == Pneuma) Plugin.Game.World.PressEvents.Add(PneumaHealsAfter, () => ActionEffectHandler.Follow(PneumaHeal));
        if (HealsKardion(actionId) && Hit.Bit && player.HasStatus(Kardia) && KardionHeld(player))
            player.RemoveStatus(Soteria, stacks: 1);
    }

    private static bool KardionHeld(SimPlayer player)
        => Plugin.Game?.World.Party.ActiveMembers().Any(m => m.FindStatus(Kardion) is { } s && s.ShownSource == player.GameObjectId) ?? false;
}
