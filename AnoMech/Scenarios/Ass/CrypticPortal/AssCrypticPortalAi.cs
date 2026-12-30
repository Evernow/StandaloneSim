using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.CrypticPortal.AssCrypticPortal;

namespace AnoMech.Scenarios.Ass.CrypticPortal;

public sealed class AssCrypticPortalAi
{
    private const float BurnClearance = 12.6f;
    private const float SeesTheLandingAfter = 1.2f;

    private static readonly Vector3[] TankSpots = [new(-14f, 0f, -10.4f), new(14f, 0f, -10.4f)];
    private static readonly Vector3[] HealerSpots = [new(-13.9f, 0f, 9.5f), new(13.9f, 0f, 9.5f)];
    private static readonly Vector3[] MeleeSpots = [new(-5f, 0f, -19.2f), new(5f, 0f, -19.2f), new(-9.4f, 0f, 0f), new(9.4f, 0f, 0f)];
    private static readonly Vector3[] RangedSpots = [new(-5.6f, 0f, 18.7f), new(5.6f, 0f, 18.7f), new(-8.4f, 0f, -0.2f), new(8.4f, 0f, -0.2f)];

    private Rolls<AssCrypticPortalRolls> rolls = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;
    private Vector3 bossLanding;

    public void Run(Rolls<AssCrypticPortalRolls> rollsParam, SimWorld worldParam, ZelessClock clock, bool goesOn)
    {
        rolls = rollsParam;
        world = worldParam;
        ai = new AiManager(world);
        ai.Move(clock.OnTheRunClock(18.5f), () => ByRole(SpreadSpots()), jitter: 0f);
        clock.At(SecondLeapAt + 0.05f, RememberWhereTheBossLanded);
        clock.At(SecondLeapAt + SeesTheLandingAfter, LineUpForTheCleaves);
        ai.Move(clock.OnTheRunClock(SecondCleaveAt + 0.6f), () => ByRole(FractureSpots()));
        if (goesOn) ai.Move(clock.OnTheRunClock(FractureAt + 5.6f), () => ByRole(ZelessIdleSpots.AcrossFrom(bossLanding)));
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

    private void LineUpForTheCleaves()
    {
        if (Leapt(JumpTarget.First) is { } first && Leapt(JumpTarget.Second) is { } second)
            new BlessedBeaconAi(world, ai, first, second).LineUp(bossLanding, SecondCleaveAt - SecondLeapAt - SeesTheLandingAfter);
    }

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
