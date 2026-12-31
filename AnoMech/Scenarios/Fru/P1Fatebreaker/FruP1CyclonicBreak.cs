using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// A cone at each player, the same eight again, then twice more turned clockwise.
internal static class FruP1CyclonicBreak
{
    private const float Turn = MathF.PI / 8f;
    private static readonly PartyRole[] PairsLandOn = [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    // conesAt: the first of them.
    public static void Schedule(FruP1Script script, CyclonicBreakKind kind, Func<SimEnemy?> from, float conesAt)
    {
        var cones = new List<Placement>();
        script.At(conesAt, () =>
        {
            if (from() is not { } caster) return;
            foreach (var member in script.World.Party.ActiveMembers().Where(m => m.IsAlive()))
                cones.Add(new Placement(caster.Position, caster.Placement().Face(member.Position).Rotation));
            Throw(caster, Actions.CyclonicBreakFirst, cones, 0);
        });
        for (var wave = 1; wave <= 3; wave++)
        {
            var turns = wave - 1;
            script.At(conesAt + 2.06f * wave, () => Throw(from(), Actions.CyclonicBreakRest, cones, turns));
        }
        script.At(conesAt + 2.11f, () =>
        {
            var pairs = kind == CyclonicBreakKind.Pairs;
            foreach (var (role, member) in script.World.Party.FilledSlots().Where(s => s.member.IsAlive()))
                if (!pairs) from()?.CastFromHelper(Actions.CyclonicBreakSinsmite, member, member.Placement());
                else if (PairsLandOn.Contains(role)) from()?.CastFromHelper(Actions.CyclonicBreakSinsmoke, member);
        });
    }

    private static void Throw(SimEnemy? caster, EnemyAction action, List<Placement> cones, int turns)
    {
        foreach (var cone in cones) caster?.CastFromHelper(action, at: cone with { Rotation = cone.Rotation - Turn * turns });
    }
}
