using System.Linq;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Sage's server state: the MP the Eukrasian forms spend, and the Soteria stack each Kardia heal uses.
internal sealed class SageStateHandler : IUserActionHandler
{
    // The Eukrasian forms' cost type: MP at the same scale as type 3 (job guide: E. Diagnosis 800, E. Dosis
    // III 400), which ManaHandler doesn't charge and nothing modifies.
    private const byte EukrasianMpCostType = 70;
    private const ushort Kardia = 2604, Kardion = 2605, Soteria = 2610;

    // The spells whose tooltip carries "Restores HP to targets under the effect of Kardion granted by you".
    private static bool HealsKardion(uint actionId) => actionId is
        24283 or 24306 or 24312 or   // Dosis I-III
        24289 or 24307 or 24313 or   // Phlegma I-III
        24297 or 24315 or            // Dyskrasia I-II
        24304 or 24316 or            // Toxikon I-II
        24318;                       // Pneuma

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Sage || Plugin.Game?.Player is not { } player) return;
        if (Natives.Data.Action(actionId) is { PrimaryCostType: EukrasianMpCostType } row)
            ManaHandler.Add(player, -row.PrimaryCostValue * 100);
        if (HealsKardion(actionId) && player.HasStatus(Kardia) && KardionHeld(player))
            player.RemoveStatus(Soteria, stacks: 1);
    }

    private static bool KardionHeld(Core.SimObjects.SimPlayer player)
        => Plugin.Game?.World.Party.ActiveMembers().Any(m => m.FindStatus(Kardion) is { } s && s.ShownSource == player.GameObjectId) ?? false;
}
