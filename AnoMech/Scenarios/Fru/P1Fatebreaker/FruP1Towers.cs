using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// A last line from north to south, and three towers on one side of it that take one to four players each.
public static class FruP1Towers
{
    private const float LineAt = 128.08f;

    // On the east side; north, middle and south.
    private static readonly Vector3[] EastTowers = [new(13.106f, 0f, -9.177f), new(16f, 0f, 0f), new(13.106f, 0f, 9.177f)];

    public static Vector3 Tower(Direction side, int tower) => side == Direction.E ? EastTowers[tower] : EastTowers[tower] with { X = -EastTowers[tower].X };

    internal static void Schedule(FruP1Script script)
    {
        var (world, rolls) = (script.World, script.State.Rolls);
        FruP1FatebreakerScenario.LeapToTheCentre(script, 125.46f);
        script.At(LineAt - 0.05f, script.BossFacesNorth);
        script.At(LineAt, () =>
        {
            if (script.Boss is not { } boss) return;
            var from = new Vector3(0f, 0f, Actions.FatebreakerLineStartsBehind);
            boss.Cast(rolls.LastLine.TowersStrike, from);
            boss.CastFromHelper(rolls.LastLine.TowersFollowUp, from, new Placement(Vector3.Zero, MathF.PI));
            for (var tower = 0; tower < 3; tower++)
                boss.CastFromHelper(rolls.LastLine.Towers[rolls.TowerSizes[tower] - 1], at: new Placement(Tower(rolls.TowerSide, tower), 0f));
        });
        script.At(134.48f, () => script.Boss?.VoiceLine(VoiceLineId.BurntStrikeTowers));
    }

    internal static void Resolve(FruP1FatebreakerState state, Core.SimObjects.SimWorld world, ActionResolved resolved)
    {
        var line = state.Rolls.LastLine;
        for (var players = 1; players <= line.Towers.Count; players++)
            Core.Game.Towers.ResolveTower(world, resolved, line.Towers[players - 1].ActionId, line.TowerFailure, players);
    }
}
