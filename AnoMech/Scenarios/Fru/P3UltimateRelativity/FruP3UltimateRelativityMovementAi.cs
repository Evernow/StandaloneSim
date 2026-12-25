using System;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P3UltimateRelativity.FruP3UltimateRelativityState;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public abstract class FruP3UltimateRelativityMovementAi : IScenarioAi<FruP3UltimateRelativityState>, IRelativityStrat
{
    private const float ReactsToTheArrow = 0.3f;
    private const float StopsMovingForTheStunAt = 51f;
    private const float ShellCrusherHits = 59.2f;

    private const float JustShortOfTheHourglass = 8.8f;
    private const float FireOut = 16.4f;
    private const float FireSway = 1.7f;
    private const float DpsEruptionOut = 9f;
    private const float SupportEruptionOut = 8.6f;
    private const float ReturnInTheMiddleOut = 1.55f;
    private const float ReturnScatter = 0.15f;
    private const float AcrossTheMiddle = -1f;
    private const float FacingOutAcrossTheMiddle = -1.6f;
    private const float CutShortByTheStunOut = 5.4f;

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract int NorthClock { get; }
    public abstract string WhichIsNorth { get; }
    public abstract int HourglassClock(PartyRole role);
    public abstract string WhyHourglass(PartyRole role);

    protected abstract float GathersFrom { get; }
    protected abstract float GathersTo { get; }
    protected virtual bool KnowsTheirHourglass(PartyRole role) => true;

    protected FruP3UltimateRelativityState State { get; private set; } = null!;
    protected SimWorld World { get; private set; } = null!;
    private SeatWalks walks = null!;

    public virtual void Run(FruP3UltimateRelativityState state, SimWorld world)
    {
        State = state;
        World = world;
        walks = new SeatWalks(world);
        world.Events.Add(StopsMovingForTheStunAt, FaceOutwardForShadoweye);
        var noise = new Rng(state.BotPacing).Fork("fru-p3-ultimate-relativity-ai");
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, noise.Fork(role.ToString()));
    }

    public void Tick(FruP3UltimateRelativityState state, SimWorld world, float delta) => walks.Tick();

    private void LayOutTheWalk(PartyRole role, Rng pace)
    {
        var walk = walks.For(role, pace);
        walk.Leave(0.3f, 3.5f, Middle, 4.2f);
        walk.Leave(GathersFrom, GathersTo, Middle, 0.75f);
        switch (FireWave(State.Debuff(role)))
        {
            case 0: WalkWithShortFire(walk, role, pace); break;
            case 1: WalkWithMediumFire(walk, role, pace); break;
            default: WalkWithLongFire(walk, role, pace); break;
        }
        walk.Rest(StopsMovingForTheStunAt);
        if (State.DarkEruption(role)) walk.Leave(56.2f, 57.2f, Middle, 0.5f, inPlaceBy: ShellCrusherHits - 0.4f);
        else walk.Leave(56.4f, 58.6f, Middle, 0.5f, inPlaceBy: ShellCrusherHits - 0.4f);
    }

    private void WalkWithShortFire(SeatWalk walk, PartyRole role, Rng pace)
    {
        if (State.HasFire(role, 0))
        {
            var nearTheHourglass = JustShortOfTheHourglass + pace.NextSingle(-1.3f, 1.3f);
            walk.Leave(16.1f, 18.3f, () => KnowsTheirHourglass(role) ? At(role, nearTheHourglass) : Middle());
            TakeTheFireOut(walk, role, pace, 19f, 21.7f, 0);
            walk.Leave(23.2f, 24.4f, () => EruptionReturn(role), ReturnScatter);
        }
        else walk.Leave(24.2f, 25.4f, () => EruptionReturn(role), ReturnScatter, inPlaceBy: ReturnAt(earlyReturn: true) - 0.5f);
        walk.Leave(28.65f, 29.8f, Middle, 0.7f);
        BaitTheLaser(walk, role, 34.15f, 35.6f, 1);
        walk.Leave(38.75f, 39.5f, () => At(role, AcrossTheMiddle), 0.9f);
        walk.Leave(43.6f, 46.5f, () => At(role, FacingOutAcrossTheMiddle), 0.9f);
    }

    private void WalkWithMediumFire(SeatWalk walk, PartyRole role, Rng pace)
    {
        if (State.DarkEruption(role)) walk.Leave(24f, 25.5f, () => EruptionReturn(role), ReturnScatter, inPlaceBy: ReturnAt(earlyReturn: true) - 0.5f);
        else walk.Leave(24.2f, 26.3f, () => At(role, ReturnInTheMiddleOut), ReturnScatter);
        if (State.DarkEruption(role)) TakeTheFireOut(walk, role, pace, 29.3f, 31.3f, 1);
        else TakeTheFireOut(walk, role, pace, 28.8f, 30.4f, 1);
        walk.Leave(33.2f, 34.4f, Middle, 0.7f);
        BaitTheLaser(walk, role, 44.2f, 46.3f, 2);
        walk.Leave(49.75f, 50.35f, () => At(role, CutShortByTheStunOut), 1.2f);
    }

    private void WalkWithLongFire(SeatWalk walk, PartyRole role, Rng pace)
    {
        BaitTheLaser(walk, role, 24.1f, 25.7f, 0);
        walk.Leave(28.75f, 29.5f, Middle, 0.7f);
        walk.Leave(34.3f, 35.8f, () => At(role, ReturnInTheMiddleOut), ReturnScatter);
        if (State.HasFire(role, 2))
        {
            TakeTheFireOut(walk, role, pace, 38.95f, 40.6f, 2);
            walk.Leave(43.1f, 44.5f, () => At(role, FacingOutAcrossTheMiddle), 0.9f);
        }
        else
        {
            walk.Leave(38.9f, 40.5f, () => At(role, AcrossTheMiddle), 0.8f);
            walk.Leave(43.6f, 46.5f, () => At(role, FacingOutAcrossTheMiddle), 0.9f);
        }
    }

    private void TakeTheFireOut(SeatWalk walk, PartyRole role, Rng pace, float from, float to, int wave)
    {
        var (radius, sideways) = (FireOut + pace.NextSingle(-FireSway, FireSway), pace.NextSingle(-0.3f, 0.3f));
        walk.Leave(from, to, () => KnowsTheirHourglass(role) ? At(role, radius, sideways) : Middle(), inPlaceBy: FireAt(wave) - 0.3f);
    }

    private void BaitTheLaser(SeatWalk walk, PartyRole role, float from, float to, int wave)
        => walk.Leave(from, to, () => World.Events.Elapsed < LaserStartAt(wave) + ReactsToTheArrow ? At(role, JustShortOfTheHourglass) : Bait(role), 0.25f, inPlaceBy: LaserHitAt(wave, 0) - 0.35f);

    private void FaceOutwardForShadoweye()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (World.Party.Get(role) is { } member && member.IsAlive())
            {
                member.StopMoving();
                member.Face(member.Position + Direction(role) * 100f);
            }
    }

    public Vector3? FireSpot(PartyRole role, int wave)
        => State.HasFire(role, wave) ? At(role, FireOut) : wave == 2 && FireWave(State.Debuff(role)) != 1 ? At(role, AcrossTheMiddle) : Middle();

    public Vector3? BaitSpot(PartyRole role, int wave)
    {
        if (Wave(HourglassClock(role)) == wave) return Bait(role);
        if (wave == 2) return At(role, FacingOutAcrossTheMiddle);
        if (State.EarlyReturn(role) != (wave == 0)) return Middle();
        return State.DarkEruption(role) ? EruptionReturn(role) : At(role, ReturnInTheMiddleOut);
    }

    private Vector3 EruptionReturn(PartyRole role) => At(role, role.IsDps() ? DpsEruptionOut : SupportEruptionOut);

    private Vector3 Bait(PartyRole role) => At(role, 9.8f, State.Clockwise(HourglassClock(role)) ? -1.6f : 1.6f);

    private static Vector3 Middle() => Vector3.Zero;

    private Vector3 Direction(PartyRole role) => State.Direction(HourglassClock(role));

    private Vector3 At(PartyRole role, float out_, float clockwise = 0f)
    {
        var direction = Direction(role);
        return direction * out_ + new Vector3(-direction.Z, 0f, direction.X) * clockwise;
    }
}
