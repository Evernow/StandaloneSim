using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects.Pets;

// Earthly Star and the Liturgic Bell: retail spawns each as its owner's pet, where it was put, and what it
// goes off with is its own action. Never the owner's: the client ends its player's cast on an action of
// theirs it never asked for and leaves them casting for good, and the star's plays its own vanishing.
public sealed partial class PartyPets
{
    private const uint EarthlyStar = 7439, StellarDetonation = 8324, StellarBurst = 7440, StellarExplosion = 7441;
    private const uint LiturgyOfTheBell = 25862, RingTheBell = 28509, BellHeal = 25864;

    private const float PutDownSpawn = 0.2f, StarGrows = 10f, StarStands = 20.13f, BellStands = 20.1f;
    private const float DetonationDelay = 0.09f, RingDelay = 0.13f;
    // From going off to its death; from its owner's death to its despawn.
    private const float StarDies = 1.52f, BellDies = 1.1f, LeavesWithOwner = 2f;
    private const float StarLock = 0.6f, NotThereYet = 0.05f;
    // A bell heals for each stack it has left, and nothing here takes any.
    private const int BellStacks = 5;

    private static bool IsPutDown(Owned o) => (o.Pet?.Kind ?? o.Coming) is { } kind && PetIdentities.Of(kind).PutDown;

    // UNVERIFIED that retail sends the owner no 260 for one.
    private void PutDown(Owned o, PetKind kind, Vector3? location, float standsFor, uint goesOffWith)
    {
        Remove(o);
        var identity = PetIdentities.Of(kind);
        var spot = new Placement(location is { } point ? world!.Coordinates.ToLocal(point) : o.Owner.Position, o.Owner.Rotation + System.MathF.PI);
        (o.Coming, o.PutDownAt, o.WentOff) = (kind, clock, false);
        After(o, PutDownSpawn, () =>
        {
            o.Coming = null;
            if (world is null || SimPet.Spawn(world, identity, o.Owner, LevelOf(o.Owner), popsIn: false, spot) is not { } body)
            {
                DiagnosticLog.Warn($"[PartyPets] {kind} for 0x{o.Owner.EntityId:X} didn't spawn -- it won't go off.");
                return;
            }
            o.Pet = body;
            SendBuddy(o, identity.Row, body.EntityId);
        });
        After(o, standsFor, () => GoOff(o, goesOffWith));
    }

    private void GoOff(Owned o, uint actionId)
    {
        if (o.WentOff || !IsPutDown(o)) return;
        if (o.Pet is not { PacketSpawnPending: false } body)
        {
            After(o, NotThereYet, () => GoOff(o, actionId));
            return;
        }
        o.WentOff = true;
        var bell = body.Kind == PetKind.LiturgicBell;
        if (catchingUpTo is null)
        {
            var spot = body.Placement();
            using var result = ActionResult.Begin(body, actionId, 0, o.Owner, bell ? BellStacks : 1.0, spot);
            body.Act(actionId, bell ? LockHeal : StarLock, null, result, ActionTargets.Friendly(new ActionContext(actionId, 0, body, PartyHealth.Dice) { At = spot }));
        }
        After(o, bell ? BellDies : StarDies, () => Remove(o));
    }

    private void LeaveWithOwner(Owned o)
    {
        if (o.WentOff) return;
        o.Generation++;
        o.WentOff = true;
        After(o, LeavesWithOwner, () => Drop(o));
    }
}
