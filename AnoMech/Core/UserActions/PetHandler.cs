using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// The local player's presses as their pet sees them (PartyPets): a summon, an order, a spell its
// demi answers. And the pet hotbar's commands (PetAction, UseAction type 11, and Place's
// ExecuteLocationCommand 1800), which retail sends the server and the firewall drops.
internal sealed class PetHandler : IUserActionHandler
{
    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (Plugin.Game?.World.Party is not { Player: { } player } party) return;
        if (actionType == ActionType.Action) party.Pets.OwnerAction(player, actionId, targetId);
        else if (actionType == ActionType.PetAction) party.Pets.Command(player, actionId, location);
    }
}
