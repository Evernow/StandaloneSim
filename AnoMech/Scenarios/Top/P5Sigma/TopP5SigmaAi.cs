using System.Collections.Generic;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Scenarios.Top.P5Sigma;

public class TopP5SigmaAi : IScenarioAi<TopP5SigmaState>
{
    public virtual string Name => "Standard";
    public virtual string Group => "NA";
    public virtual IReadOnlyList<PartyRole>? SeatOrder => null;

    protected TopP5SigmaState state = null!;
    protected RoleList markingsOrder = null!;

    public void Run(TopP5SigmaState s, SimWorld world)
    {
        state = s;
        var ai = new AiManager(world);

        markingsOrder = BuildMarkingsOrder(world.Party);

        ai.Move(0.5f, InitialPositions);
        ai.Move(14.1f, Lineup);
        ai.Move(20f, WaveCannonSpread, arrivalTime: 29f);
        ai.Move(32f, KnockbackPrePosition);
        ai.Move(36f, KnockbackPosition, jitter: 0.1f, arrivalTime: 39.5f);
        ai.Move(41.5f, TowerPositions, jitter: 0.1f);
        ai.Automarker(43.5f, MarkerMapping);
        ai.Move(44f, InitialPositions, jitter: 3f);
        ai.Move(50f, RearLasersPrePosition, arrivalTime: 56.5f);
        ai.Move(58f, AdjustForLegs, arrivalTime: 60.5f);
        ai.Move(62f, HelloWorldPositions, arrivalTime: 67f);
        ai.Move(73f, InitialPositions);
    }

    private PartyRole[] JumpOrderLedByADynamisHolder()
    {
        var jumpers = state.HelloWorldJumpOrder.List;
        var first = jumpers.FirstOrDefault(state.DynamisTargets.Contains, jumpers[0]);
        return [first, .. jumpers.Where(role => role != first)];
    }

    protected virtual RoleList BuildMarkingsOrder(SimParty party)
    {
        var handBait = state.HandBait;
        var hWJumpsOrder = JumpOrderLedByADynamisHolder();
        return new(party, [handBait[0], hWJumpsOrder[0], handBait[1], hWJumpsOrder[1],
                        hWJumpsOrder[2], hWJumpsOrder[3], state.HelloWorldTargets[0], state.HelloWorldTargets[1]]);
    }

    protected virtual IReadOnlyList<PartyRole> OmegaFOrder() => markingsOrder.List;

    private IAiMove InitialPositions()
    {
        return AiMove.Create(
            new(-2.10f, -5.08f),
            new(2.10f, -5.08f),
            new(-0.7f, 5.7f),
            new(-0.7f, 6.5f),
            new(-0.7f, 7.3f),
            new(0.7f, 5.7f),
            new(0.7f, 6.5f),
            new(0.7f, 7.3f)
        ).NaturalOrder();
    }

    protected virtual IAiMove Lineup()
    {
        return AiMove.Create(
            new(-2, -18), new(2, -18),
            new(-2, -15), new(2, -15),
            new(-2, -13), new(2, -13),
            new(-2, -11), new(2, -11)
        )
        .Assignments(state.Order.List)
        .ApplyPositions(state.NewNorthA.Apply);
    }

    private IAiMove WaveCannonSpread()
    {
        return AiMove.Create(
            new(0f, -12.5f),
            new(8.8f, -8.8f),
            new(12.5f, 0f),
            new(8.8f, 8.8f),
            new(0f, 12.5f),
            new(-8.8f, 8.8f),
            new(-12.5f, 0f),
            new(-8.8f, -8.8f)
        )
        .Assignments(WaveCannonAssignments())
        .ApplyPositions(FarGlitchWaveCannonAdjustment, state.NewNorthA.Apply);
    }

    protected virtual IReadOnlyList<PartyRole> WaveCannonAssignments()
    {
        return [
            state.FullPair(0).left,
            state.HalfPair(1).baiting,
            state.FullPair(1).right,
            state.HalfPair(0).marked,
            state.FullPair(0).right,
            state.HalfPair(1).marked,
            state.FullPair(1).left,
            state.HalfPair(0).baiting,
        ];
    }

    private IAiMove KnockbackPrePosition()
    {
        return AiMove.Create(
            new(0f, -4f),
            new(2.8f, -2.8f),
            new(4f, 0f),
            new(2.8f, 2.8f),
            new(0f, 4f),
            new(-2.8f, 2.8f),
            new(-4f, 0f),
            new(-2.8f, -2.8f)
        )
        .Assignments(WaveCannonAssignments())
        .ApplySwaps(AbsoluteToRelativeClockSpot);
    }


    private IAiMove KnockbackPosition()
    {
        return (state.GlitchType == GlitchType.Mid
                    ? AiMove.Create(
                        new(-1.5f, 0.7f),
                        new(-0.7f, -1.5f),
                        new(-0.7f, 1.5f),
                        new(0.7f, -1.5f),
                        new(0.7f, 1.5f),
                        new(-1.5f, 0.7f),
                        new(1.5f, 0.7f),
                        new(1.5f, 0.7f)
                    )
                    : AiMove.Create(
                        new (-1.8f, 0),
                        new (0, -1.8f),
                        new (-1.2f, 1.2f),
                        new (0, -1.8f),
                        new (1.2f, 1.2f),
                        new (-1.2f, 1.2f),
                        new(1.8f, 0),
                        new (1.2f, 1.2f)
                    )
               )
               .Assignments(WaveCannonAssignments())
               .ApplySwaps(AbsoluteToRelativeClockSpot)
               .ApplyPositions(state.AdjustedNorthA.Apply);
    }

    private IAiMove TowerPositions()
    {
        return (state.GlitchType == GlitchType.Mid
                    ? AiMove.Create(
                        new(-15.7f, 6.5f),
                        new(-6.5f, -15.7f),
                        new(-6.5f, 15.7f),
                        new(6.5f, -15.7f),
                        new(6.5f, 15.7f),
                        new(-15.7f, 6.5f),
                        new(15.7f, 6.5f),
                        new(15.7f, 6.5f)
                    )
                    : AiMove.Create(
                        new (-19f, -1),
                        new (1, -19f),
                        new (-13.7f, 13.1f),
                        new (-1, -19f),
                        new (13.1f, 13.7f),
                        new (-13.1f, 13.7f),
                        new(19f, -1),
                        new (13.7f, 13.1f)
                    )
               )
               .Assignments(WaveCannonAssignments())
               .ApplySwaps(AbsoluteToRelativeClockSpot)
               .ApplyPositions(state.AdjustedNorthA.Apply);
    }

    protected virtual Dictionary<PartyRole, Sign> MarkerMapping()
    {
        return new Dictionary<PartyRole, Sign>()
        {
            [markingsOrder[0]] = Sign.Bind1,
            [markingsOrder[1]] = Sign.Attack1,
            [markingsOrder[2]] = Sign.Bind2,
            [markingsOrder[3]] = Sign.Attack2,
            [markingsOrder[4]] = Sign.Attack3,
            [markingsOrder[5]] = Sign.Attack4,
            [markingsOrder[6]] = Sign.Triangle,
            [markingsOrder[7]] = Sign.Cross,
        };
    }

    private IAiMove RearLasersPrePosition()
    {
        return AiMove.Create(
            new(7.5f, -17),
            new(7.5f, -17),
            new(7.5f, -17),
            new(-7.5f, 17),
            new(-7.5f, 17),
            new(-7.5f, 17),
            new(-7.5f, 17),
            new(-7.5f, 17)
        )
        .Assignments(OmegaFOrder())
        .ApplyPositions(SpinnerRotation, state.NewNorthB.Apply);
    }

    private IAiMove AdjustForLegs()
    {
        return state.OmegaFAttack == OmegaAttack.Staff
            ? AiMove.Create().NaturalOrder()
            : AiMove.Create(
                new(2f, -18f),
                new(2f, -18f),
                new(2f, -18f),
                new (-2f, 18f),
                new (-2f, 18f),
                new (-2f, 18f),
                new (-2f, 18f),
                new (-2f, 18f)
            )
            .Assignments(OmegaFOrder())
            .ApplyPositions(SpinnerRotation, state.NewNorthB.Apply);
    }


    private IAiMove HelloWorldPositions()
    {
        return AiMove.Create(
            new(-13.5f, -14.2f),
            new(0, -19.5f),
            new(13.5f, -14.2f),
            new(19.5f, 0),
            new(18.9f, 5),
            new(0, 19.5f),
            new(10f, 0),
            new(0f, 10f)
        )
        .Assignments(markingsOrder.List)
        .ApplyPositions(SpinnerRotation, state.NewNorthB.Apply);
    }

    private void AbsoluteToRelativeClockSpot(IAiRoles s)
    {
        s.Offset(-state.NewNorthA.Index());
    }

    private void FarGlitchWaveCannonAdjustment(IAiPositions move)
    {
        if (state.GlitchType == GlitchType.Far)
        {
            move.Multiply(1.5f);
        }
    }

    private void SpinnerRotation(IAiPositions move)
    {
        move.MultiplyX(state.SpinnerRotation.Mul);
    }
}
