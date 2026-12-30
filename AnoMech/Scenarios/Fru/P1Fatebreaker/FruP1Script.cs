using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// The phase's own clock, for the scripts of its mechanics.
internal sealed class FruP1Script(SimWorld world, FruP1FatebreakerState state, FruP1FatebreakerAggro aggro)
{
    private P1Practice part;

    public SimWorld World => world;
    public FruP1FatebreakerState State => state;
    public FruP1FatebreakerObjects Objects => state.Objects;
    public FruP1FatebreakerAggro Aggro => aggro;
    public SimEnemy? Boss => state.Objects.Fatebreaker;

    public void Begin(P1Practice next) => part = next;

    public static float Apart(SimCharacter a, SimCharacter b) => Vector2.Distance(new(a.Position.X, a.Position.Z), new(b.Position.X, b.Position.Z));

    public void BossFacesNorth()
    {
        if (Boss is { } boss) boss.Face(boss.Position - Vector3.UnitZ);
    }

    // At a moment of the phase, unless the run doesn't play that part or starts later.
    public void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (state.Plays(part) && state.OnTheRunClock(time) is >= 0f and var at) world.Events.Add(at, action, file, line);
    }
}
