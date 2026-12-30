using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.MirrorPortals.AssMirrorPortals;

namespace AnoMech.Scenarios.Ass.MirrorPortals;

public sealed class AssMirrorPortalsAi
{
    private const float TileHalf = 5f;
    private const float SeesTheLandingAfter = 1.2f;
    private const float TileInset = 0.9f;
    private static readonly float[] RowCentres = [-15f, -5f, 5f, 15f];
    private static readonly float[] ColumnCentres = [-10f, 0f, 10f];

    private Rolls<AssMirrorPortalsRolls> rolls = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;
    private Vector3 bossLanding;

    public void Run(Rolls<AssMirrorPortalsRolls> rollsParam, SimWorld worldParam, ZelessClock clock, bool goesOn)
    {
        rolls = rollsParam;
        world = worldParam;
        ai = new AiManager(world);
        ai.Move(clock.OnTheRunClock(StrikeAt + 0.3f), () => ByRole(OuterCornersOfSafeTiles()), jitter: 0f);
        clock.At(SecondLeapAt + 0.05f, RememberWhereTheBossLanded);
        clock.At(SecondLeapAt + SeesTheLandingAfter, LineUpForTheCleaves);
        ai.Move(clock.OnTheRunClock(SecondCleaveAt + 0.6f), () => ByRole(GatherOnTheBoss()));
        if (goesOn) ai.Move(clock.OnTheRunClock(ShowOfStrengthAt + 5.6f), () => ByRole(ZelessIdleSpots.AcrossFrom(bossLanding)));
    }

    private Dictionary<PartyRole, Vector3> OuterCornersOfSafeTiles()
    {
        var hitRows = new[] { rolls.WestPortal.Destination.Z, rolls.EastPortal.Destination.Z };
        var hitColumn = rolls.CentrePortal.Destination.X;
        var safeRows = RowCentres.Where(row => hitRows.All(hit => MathF.Abs(hit - row) > 1f)).OrderBy(row => row).ToArray();
        var safeColumns = ColumnCentres.Where(column => MathF.Abs(hitColumn - column) > 1f).OrderBy(column => column).ToArray();
        var middle = new Vector3(safeColumns.Average(), 0f, safeRows.Average());
        Vector3 OuterCorner(float column, float row)
            => new(column + MathF.Sign(column - middle.X) * (TileHalf - TileInset), 0f, row + MathF.Sign(row - middle.Z) * (TileHalf - TileInset));
        return new Dictionary<PartyRole, Vector3>
        {
            [PartyRole.MainTank] = OuterCorner(safeColumns[0], safeRows[0]),
            [PartyRole.RegenHealer] = OuterCorner(safeColumns[0], safeRows[^1]),
            [PartyRole.MeleeDpsA] = OuterCorner(safeColumns[^1], safeRows[0]),
            [PartyRole.PhysRangedDps] = OuterCorner(safeColumns[^1], safeRows[^1]),
        };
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

    private Dictionary<PartyRole, Vector3> GatherOnTheBoss()
    {
        var towardCentre = bossLanding.LengthSquared() > 0.01f ? Vector3.Normalize(-bossLanding) : new Vector3(0f, 0f, -1f);
        var seats = AssZone.Instance.SeatOrder;
        return seats.Select((role, i) => (role, spot: ZelessGeometry.Clamp(bossLanding + 3f * ZelessGeometry.Rotate(towardCentre, i * MathF.PI / 2f), 1f)))
            .ToDictionary(x => x.role, x => x.spot);
    }

    private static IAiMove ByRole(IReadOnlyDictionary<PartyRole, Vector3> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var p) ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
