using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

// Each pair of lines where this client's screen shows them, and so where their echo will hit.
internal sealed class SeenCruelPaths(SimWorld world, FruP5ParadiseRegainedState state)
{
    // The lines only show for as long as their 0.2s cast.
    private const float LookEvery = 0.1f;
    private const float LookFor = 1.1f;
    // About what people leave between themselves and a line in real pulls.
    private const float Margin = 0.8f;
    private const float ShortestStep = 0.25f;

    private readonly Dictionary<uint, AoeQuery>[] echoes = [[], [], [], []];

    public void Watch(int round)
    {
        for (var after = 0f; after <= LookFor; after += LookEvery) world.Events.Add(state.StartsAt + state.LinesAt(round) + after, () => Look(round));
    }

    private void Look(int round)
    {
        foreach (var helper in world.Children.OfType<SimEnemy>().Where(e => e.IsCasting && EchoOf(e.CastActionId) is not null))
            echoes[round][helper.CastActionId] = new AoeQuery(EchoOf(helper.CastActionId)!.Value, new Placement(helper.Position, helper.CastRotation));
    }

    private static uint? EchoOf(uint line) => line switch
    {
        ActionId.CruelPathOfLight => ActionId.CruelPathOfLightEcho,
        ActionId.CruelPathOfDarkness => ActionId.CruelPathOfDarknessEcho,
        _ => null,
    };

    // `usual`, or the nearest place to it the echo leaves clear.
    public Vector3 ClearOfTheEcho(int round, Vector3 usual)
    {
        bool Clear(Vector3 spot) => echoes[round].Values.All(echo => echo.SignedDistance(spot) >= Margin);
        if (Clear(usual)) return usual;
        for (var step = ShortestStep; step < Geometry.ArenaRadius; step += ShortestStep)
            if (Around(usual, step).Where(spot => spot.Length() < Geometry.ArenaRadius - 1f && Clear(spot)).Cast<Vector3?>().FirstOrDefault() is { } clear) return clear;
        return usual;
    }

    private static IEnumerable<Vector3> Around(Vector3 middle, float radius)
        => Enumerable.Range(0, 72).Select(i => i * MathF.Tau / 72f).Select(angle => middle + radius * new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)));
}
