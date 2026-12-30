using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ass;

// A part's own clock, `zero` seconds after the run's: its Infern Brand is always at BrandAt.
public sealed class ZelessClock(SimWorld world, float zero)
{
    public const float BrandAt = 5f;

    public float Now => world.Events.Elapsed - zero;

    public float OnTheRunClock(float time) => zero + time;

    public void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(OnTheRunClock(time) - world.Events.Elapsed, action, file, line);
}

// One Infern Brand of the fight and all it brings.
public abstract class ZelessPart
{
    protected SimWorld World { get; private set; } = null!;
    protected ZelessFight Fight { get; private set; } = null!;
    protected ZelessClock Clock { get; private set; } = null!;

    public virtual int Lasers => 0;
    public virtual int Beacons => 0;

    public abstract IReadOnlyList<Roll> Rolls { get; }

    public abstract void Draw(Rng rng, RollPins pins, PartyRole player, IReadOnlyCollection<PartyRole> seats);

    public void Schedule(SimWorld world, ZelessFight fight, ZelessClock clock)
    {
        World = world;
        Fight = fight;
        Clock = clock;
        Schedule();
    }

    protected abstract void Schedule();

    // The strat's movement for the rolls drawn, or for the host's on a guest. goesOn: another part follows.
    public abstract void RunBots(SimWorld world, ZelessClock clock, bool goesOn);

    public virtual void Tick() { }

    public virtual void OnStatusLost(StatusLost lost) { }

    protected void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => Clock.At(time, action, file, line);
}

public abstract class ZelessPart<TRolls> : ZelessPart where TRolls : RollsDefinition<TRolls>
{
    protected Rolls<TRolls> Drawn { get; set; } = null!;

    public override IReadOnlyList<Roll> Rolls => RollsDefinition<TRolls>.All;

    public override void Draw(Rng rng, RollPins pins, PartyRole player, IReadOnlyCollection<PartyRole> seats)
        => Drawn = RollsDefinition<TRolls>.Draw(rng, pins, player, seats);
}
