using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.CrypticPortal.AssCrypticPortalScenario;

namespace AnoMech.Scenarios.Ass.CrypticPortal;

public sealed class AssCrypticPortalAi : IScenarioAi<Rolls<AssCrypticPortalRolls>>
{
    public string Name => "NA PF";
    public string Group => "NA";

    private const float BurnClearance = 12.6f;

    // Hector's spots: tank and healer at the side walls of their own half, melee and ranged at the north
    // and south walls, stepping in to the middle of a side wall when both of theirs burn. Medians of where
    // the party stood in 64 pulls.
    private static readonly Vector3[] TankSpots = [new(-14f, 0f, -10.4f), new(14f, 0f, -10.4f)];
    private static readonly Vector3[] HealerSpots = [new(-13.9f, 0f, 9.5f), new(13.9f, 0f, 9.5f)];
    private static readonly Vector3[] MeleeSpots = [new(-5f, 0f, -19.2f), new(5f, 0f, -19.2f), new(-9.4f, 0f, 0f), new(9.4f, 0f, 0f)];
    private static readonly Vector3[] RangedSpots = [new(-5.6f, 0f, 18.7f), new(5.6f, 0f, 18.7f), new(-8.4f, 0f, -0.2f), new(8.4f, 0f, -0.2f)];

    private Rolls<AssCrypticPortalRolls> rolls = null!;
    private SimWorld world = null!;
    private Vector3 bossLanding;

    public void Run(Rolls<AssCrypticPortalRolls> rollsParam, SimWorld worldParam)
    {
        rolls = rollsParam;
        world = worldParam;
        var ai = new AiManager(world);
        ai.Move(18.5f, () => ByRole(SpreadSpots()), jitter: 0f);
        world.Events.Add(SecondLeapAt + 0.05f, RememberWhereTheBossLanded);
        ai.Move(SecondLeapAt + 0.85f, () => ByRole(CleaveSpots()), jitter: 0f);
        ai.Move(SecondCleaveAt + 0.6f, () => ByRole(FractureSpots()));
    }

    private static Vector3[] Spots(PartyRole role) => role switch
    {
        PartyRole.MainTank => TankSpots,
        PartyRole.RegenHealer => HealerSpots,
        PartyRole.MeleeDpsA => MeleeSpots,
        _ => RangedSpots,
    };

    private Dictionary<PartyRole, Vector3> SpreadSpots()
    {
        var burns = rolls.Portals.Portals.Select(p => p.Destination).ToList();
        float Clearance(Vector3 spot) => burns.Min(burn => Vector3.Distance(spot, burn));
        return AssZone.Instance.SeatOrder.ToDictionary(seat => seat, seat =>
        {
            var spots = Spots(seat);
            return spots.FirstOrDefault(spot => Clearance(spot) >= BurnClearance, spots.MaxBy(Clearance));
        });
    }

    private PartyRole? Leapt(JumpTarget jump) => rolls.Jumps.Holders(jump) is [var role] ? role : null;

    private void RememberWhereTheBossLanded()
    {
        if (Leapt(JumpTarget.Second) is { } second && world.Party.Get(second) is { } member) bossLanding = member.Position;
    }

    private Dictionary<PartyRole, Vector3> CleaveSpots()
        => Leapt(JumpTarget.First) is { } first && Leapt(JumpTarget.Second) is { } second
            ? BlessedBeaconLineup.Spots(world, AssZone.Instance.SeatOrder, first, second, bossLanding)
            : [];

    private Dictionary<PartyRole, Vector3> FractureSpots()
    {
        var towardCentre = bossLanding.LengthSquared() > 0.01f ? Vector3.Normalize(-bossLanding) : new Vector3(0f, 0f, -1f);
        var seats = AssZone.Instance.SeatOrder;
        var spots = new Dictionary<PartyRole, Vector3> { [PartyRole.MainTank] = ZelessGeometry.Clamp(bossLanding + 4f * towardCentre, 1f) };
        var others = seats.Where(role => role != PartyRole.MainTank).ToList();
        for (var i = 0; i < others.Count; i++)
            spots[others[i]] = ZelessGeometry.Clamp(bossLanding + 3f * ZelessGeometry.Rotate(towardCentre, (i + 1) * MathF.PI / 2f), 0.5f);
        return spots;
    }

    private static IAiMove ByRole(IReadOnlyDictionary<PartyRole, Vector3> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var p) ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
