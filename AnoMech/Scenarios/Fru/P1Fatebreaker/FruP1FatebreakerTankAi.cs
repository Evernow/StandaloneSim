using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

internal sealed class FruP1FatebreakerTankAi(FruP1FatebreakerState state, SimWorld world, Rng pacing)
{
    private const float FirstTrail = 11.97f, SecondTrail = 117.99f, Lands = 4.98f;
    private const float SeesTheMark = 0.3f;

    private static readonly (float Share, float Seconds)[] AfterTheFirstTrail =
        [(0f, 0.35f), (0.05f, 0.45f), (0.25f, 0.85f), (0.5f, 1.7f), (0.75f, 2.6f), (0.95f, 3.7f), (1f, 4.4f)];

    private static readonly (float Share, float Seconds)[] AfterTheSecondTrail =
        [(0f, 0.4f), (0.05f, 0.75f), (0.25f, 1.05f), (0.5f, 1.35f), (0.75f, 1.8f), (0.95f, 3.5f), (1f, 4.4f)];

    private static readonly (float Share, float Seconds)[] BeforeTheFirstLands =
        [(0f, 4.4f), (0.05f, 4.1f), (0.25f, 2.4f), (0.5f, 1.5f), (0.75f, 1f), (0.95f, 0.6f), (1f, 0.5f)];

    private static readonly (float Share, float Seconds)[] BeforeTheSecondLands =
        [(0f, 4.7f), (0.05f, 4.6f), (0.25f, 4.1f), (0.5f, 3.6f), (0.75f, 3f), (0.95f, 1.3f), (1f, 0.8f)];

    private readonly FruProvoke provoke = new(world, () => state.Objects.Fatebreaker);
    private readonly AiManager ai = new(world);
    private readonly Rng mainTank = pacing.Fork(nameof(MainTank)), offTank = pacing.Fork(nameof(OffTank));

    public void LayOut()
    {
        var (first, second, sees) = (FruProvoke.Drawn(offTank, AfterTheFirstTrail), FruProvoke.Drawn(offTank, AfterTheSecondTrail), offTank.NextSingle(0.4f, 1.2f));
        var (firstGoes, secondGoes) = (FruProvoke.Drawn(mainTank, BeforeTheFirstLands), FruProvoke.Drawn(offTank, BeforeTheSecondLands));
        if (state.Plays(P1Practice.CyclonicBreak)) Take(state.Tanks.First, MainTank, FirstTrail, firstGoes, first, sees);
        if (state.Plays(P1Practice.LastTowers)) Take(state.Tanks.Second, state.Tanks.HasHimBetween, SecondTrail, secondGoes, second, sees);
    }

    private void Take(P1Trail plan, PartyRole tank, float castAt, float goesBefore, float presses, float sees) => world.Events.Add(state.OnTheRunClock(castAt + SeesTheMark), () =>
    {
        PartyRole? hasHim = provoke.Has(MainTank) ? MainTank : provoke.Has(OffTank) ? OffTank : null;
        if (hasHim is not { } marked) return;
        var asPlanned = marked == tank;
        if (asPlanned && plan != P1Trail.MitigatedThenSwap) After(Lands - goesBefore, () => GoInvulnerable(marked));
        if (!asPlanned || plan != P1Trail.InvulnerableAndKeepsHim) After(presses, () => provoke.Press(OtherTank(marked)));
        else After(Lands + sees, () =>
        {
            if (provoke.Has(marked) && !FruInvulnerability.Shows(world.Party.Get(marked))) provoke.Press(OtherTank(marked));
        });
    });

    private void After(float sinceTheCast, System.Action act) => world.Events.Add(System.MathF.Max(0f, sinceTheCast - SeesTheMark), act);

    private void GoInvulnerable(PartyRole tank)
    {
        if (world.Party.Get(tank) is ISimPartyMember { ClassJob: var job } && FruInvulnerability.ActionOf(job) is { } action) ai.UseAction(0f, tank, action);
    }

    private static PartyRole OtherTank(PartyRole tank) => tank == MainTank ? OffTank : MainTank;
}
