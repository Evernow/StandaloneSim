using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Ass;

// Where the party waits between mechanics: the tank past the boss, everyone else behind it.
public static class ZelessIdleSpots
{
    public static readonly IReadOnlyDictionary<PartyRole, Vector3> BeforeTheFirstBrand = Party(new(0.1f, 0f, -9.6f), new(0.1f, 0f, 6.3f), new(6.4f, 0f, 0.8f), new(0f, 0f, 9.6f));
    public static readonly IReadOnlyDictionary<PartyRole, Vector3> CloseBehindTheBoss = Party(new(0f, 0f, -9f), new(-0.5f, 0f, 5.3f), new(1.4f, 0f, 3.4f), new(0f, 0f, 6.9f));

    // The tank walks past the centre for the boss to follow them there; the others gather on the side it comes from.
    public static IReadOnlyDictionary<PartyRole, Vector3> AcrossFrom(Vector3 boss)
    {
        var toTank = boss.Length() > 1f ? -Vector3.Normalize(boss with { Y = 0f }) : new Vector3(0f, 0f, -1f);
        Vector3 Turned(float ahead, float aside) => ahead * toTank + aside * new Vector3(-toTank.Z, 0f, toTank.X);
        return Party(Turned(8.5f, 0f), Turned(-6.5f, -1.5f), Turned(-4.5f, 2f), Turned(-8f, 0.8f));
    }

    public static IAiMove ByRole(IReadOnlyDictionary<PartyRole, Vector3> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var p) ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();

    private static Dictionary<PartyRole, Vector3> Party(Vector3 tank, Vector3 healer, Vector3 melee, Vector3 ranged) => new()
    {
        [PartyRole.MainTank] = tank,
        [PartyRole.RegenHealer] = healer,
        [PartyRole.MeleeDpsA] = melee,
        [PartyRole.PhysRangedDps] = ranged,
    };
}
