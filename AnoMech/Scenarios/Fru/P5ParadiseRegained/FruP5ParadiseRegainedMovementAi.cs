using System;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public abstract class FruP5ParadiseRegainedMovementAi : IParadiseStrat
{
    private const int Rounds = 4;
    protected const float FirstWingInPlaceBy = 15.2f;
    private const float SecondWingInPlaceBy = 19.1f;

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract string WhyTower(PartyRole role);
    public abstract string FirstWingPlace { get; }

    private protected abstract void WalkToTheFirstWing(SeatWalk walk, PartyRole role);
    protected abstract Vector3 FirstWingSpot(PartyRole role);
    protected abstract Vector3 SecondWingSpot(PartyRole role);
    protected virtual (float From, float To) LeavesForTheSecondTowers(PartyRole role) => IsMelee(role) ? (16.45f, 17.2f) : (16.5f, 17.3f);

    protected FruP5ParadiseRegainedState State { get; private set; } = null!;
    private SeenCruelPaths paths = null!;

    internal void LayOut(FruP5ParadiseRegainedState state, SeatWalks walks, SimWorld world)
    {
        State = state;
        paths = new SeenCruelPaths(world, state);
        for (var round = 0; round < Rounds; round++) paths.Watch(round);
        var noise = new Rng(state.BotPacing).Fork("fru-p5-paradise-regained-ai");
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var pace = noise.Fork(role.ToString());
            LayOutTheWalk(role, walks.Onward(role, pace, state.StartsAt), pace);
        }
    }

    private void LayOutTheWalk(PartyRole role, SeatWalk walk, Rng pace)
    {
        if (!State.PartyIsThere) walk.Leave(0.3f, 3.5f, () => new Vector3(0f, 0f, 1f), 6f);
        WalkToTheFirstWing(walk, role);
        WalkToTheSecondWing(walk, role);
        WalkToTheFirstLines(walk, role, pace);
        for (var round = 0; round < Rounds; round++) StepIntoTheGapAndBackOut(walk, role, round, pace);
    }

    private void WalkToTheSecondWing(SeatWalk walk, PartyRole role)
    {
        Vector3 Spot() => State.Rotate(SecondWingSpot(role));
        if (role == PartyRole.MainTank)
        {
            walk.Leave(16.95f, 17.7f, Spot, State.DarkFirst ? 1.2f : 0.4f);
            if (State.DarkFirst) walk.Leave(20.9f, 21.5f, () => State.Rotate(new Vector3(-0.3f, 0f, -7.3f)), 1f);
        }
        else if (role == PartyRole.OffTank) walk.Leave(16.9f, 17.7f, Spot, 0.4f);
        else if (IsHealer(role)) walk.Leave(16.5f, 17.3f, Spot, 0.9f, inPlaceBy: SecondWingInPlaceBy + 0.2f);
        else
        {
            var (from, to) = LeavesForTheSecondTowers(role);
            walk.Leave(from, to, Spot, 0.45f, inPlaceBy: SecondWingInPlaceBy);
        }
    }

    private void WalkToTheFirstLines(SeatWalk walk, PartyRole role, Rng pace)
    {
        if (role.IsTank())
        {
            walk.Leave(22.95f, 24.8f, () => new Vector3(0f, 0f, -5.5f), 1.4f);
            if (State.Second) walk.Leave(26.3f, 28.8f, ForTheLines(role, 0, pace));
            else walk.Leave(31f, 32.9f, ForTheLines(role, 0, pace));
            return;
        }
        if (State.Second)
        {
            walk.Leave(23.8f, 26.7f, ForTheLines(role, 0, pace));
            return;
        }
        walk.Leave(24.2f, 27.6f, () => new Vector3(StartsWest(role) ? -3.4f : 3.4f, 0f, 5.2f), 1.4f);
        walk.Leave(IsHealer(role) ? 29f : 28f, IsHealer(role) ? 32.4f : 31.4f, ForTheLines(role, 0, pace));
    }

    private void StepIntoTheGapAndBackOut(SeatWalk walk, PartyRole role, int round, Rng pace)
    {
        walk.Leave(State.LinesAt(round) + 0.95f, State.LinesAt(round) + 1.45f, InTheGap(role, round, pace), inPlaceBy: State.EchoAt(round) - 0.15f);
        if (round + 1 == Rounds) return;
        var next = round + 1;
        walk.Leave(State.EchoAt(round) + 0.5f, State.EchoAt(round) + (BaitOrder(role) <= round ? 0.95f : 1.2f), ForTheLines(role, next, pace), inPlaceBy: State.LinesAt(next) - 0.2f);
    }

    private Func<Vector3> ForTheLines(PartyRole role, int round, Rng pace)
    {
        var stretch = pace.NextSingle(BaitOrder(role) == round ? 0.95f : 0.99f, 1f);
        var turn = Matrix4x4.CreateRotationY(pace.NextSingle(-0.3f, 0.3f) * MathF.PI / 180f);
        return () => Vector3.Transform(LineSpotOf(role, round) * stretch, turn);
    }

    private Func<Vector3> InTheGap(PartyRole role, int round, Rng pace)
    {
        var aside = SeatWalk.Somewhere(pace, 0.4f);
        return () => paths.ClearOfTheEcho(round, GapSpotOf(role, round) + aside);
    }

    public int? TowerOf(PartyRole role)
        => Soaks(0, FirstWingSpot(role)) ? 0 : Soaks(1, SecondWingSpot(role)) ? 1 : Soaks(2, SecondWingSpot(role)) ? 2 : null;

    private bool Soaks(int tower, Vector3 spot) => Vector3.Distance(State.Rotate(spot), State.TowerPosition(tower)) <= TowerRadius;

    public int BaitsRound(PartyRole role) => BaitOrder(role);
    public bool StandsWest(PartyRole role, int round) => StartsWest(role) == BaitOrder(role) >= round;

    public Vector3? WingSpot(PartyRole role, int wing) => State.Rotate(wing == 0 ? FirstWingSpot(role) : SecondWingSpot(role));
    public Vector3? LineSpot(PartyRole role, int round) => LineSpotOf(role, round);
    public Vector3? GapSpot(PartyRole role, int round) => GapSpotOf(role, round);

    private static int BaitOrder(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 1,
        PartyRole.PhysRangedDps or PartyRole.CasterDps => 2,
        _ => 3,
    };

    protected static bool IsMelee(PartyRole role) => role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB;
    private static bool IsHealer(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer;

    private static bool StartsWest(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    private static Vector3 LineSpotOf(PartyRole role, int round)
    {
        var order = BaitOrder(role);
        var side = StartsWest(role) == order >= round ? -1f : 1f;
        return ((order - round + Rounds) % Rounds) switch
        {
            0 => new Vector3(side * 4.1f, 0f, 4.25f),
            1 => new Vector3(side * 5.36f, 0f, 4.98f),
            2 => new Vector3(side * 5.31f, 0f, 5.86f),
            _ => new Vector3(side * 5.87f, 0f, 6.01f),
        };
    }

    private static Vector3 GapSpotOf(PartyRole role, int round)
    {
        var order = BaitOrder(role);
        var ownSide = StartsWest(role) ? -1f : 1f;
        if (order < round) return new Vector3(-ownSide * 1.8f, 0f, 8.8f);
        if (order == round) return round + 1 == Rounds ? new Vector3(ownSide * 1f, 0f, 7.7f) : new Vector3(-ownSide * 0.2f, 0f, 8.2f);
        return order == round + 1 ? new Vector3(ownSide * 1.2f, 0f, 7.6f) : new Vector3(ownSide * 2.4f, 0f, 9.3f);
    }
}
