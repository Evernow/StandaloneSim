using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P5Delta;

public sealed class TopP5DeltaLpduAi : TopP5DeltaAi
{
    public override string Name => "LPDU";
    public override string Group => "EU";
    public override IReadOnlyList<PartyRole>? SeatOrder => TopZone.PhysRangedIsR1;

    private const float BlueWallX = -13f;
    private const float FistSpread = 2.5f;
    private const float WideSpread = 6.5f;

    protected override IAiMove TetherPrePosition()
    {
        return AiMove.Create(
            new(-8f, -4f),
            new(-8f, 4f),
            new(BlueWallX, -FistSpread),
            new(BlueWallX, FistSpread),
            new(4f, -6f),
            new(4f, 6f),
            new(9.5f, -10f),
            new(9.5f, 10f)
        )
        .Assignments(state.TetherOrder)
        .ApplyPositions(TurnWithTheEye);
    }

    protected override IAiMove FistResolveSlots()
    {
        return AiMove.Create(
            new Vector2(BlueWallX, -WideSpread),
            new Vector2(BlueWallX, WideSpread),
            null,
            null,
            new Vector2(8.5f, -10f),
            new Vector2(8.5f, 10f),
            null,
            null
        )
        .Assignments(state.TetherOrder)
        .ApplySwaps(Swap01, Swap45)
        .ApplyPositions(TurnWithTheEye);
    }

    protected override IAiMove TetherResolveStep()
    {
        return AiMove.Create(
            new Vector2(BlueWallX, -FistSpread),
            new Vector2(BlueWallX, FistSpread),
            null, null, null, null, null, null
        )
        .Assignments(state.TetherOrder)
        .ApplySwaps(Swap01)
        .ApplyPositions(TurnWithTheEye);
    }
}
