using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.M12s;

// Who takes which of the eight Lindschrats' tethers, by the place of their own copy.
internal static class M12sDreamPlans
{
    // Clockwise from north: whether they take a shared slam, and in which quarter, each a cardinal and the intercardinal
    // after it.
    private static readonly Dictionary<IdyllicDreamPlan, (bool Slam, int Quarter)[]> Picks = new()
    {
        [IdyllicDreamPlan.TrueNorth] = [(true, 0), (true, 1), (true, 2), (true, 3), (false, 0), (false, 1), (false, 2), (false, 3)],
        [IdyllicDreamPlan.Caro] = [(false, 0), (true, 0), (true, 1), (false, 1), (false, 2), (true, 2), (true, 3), (false, 3)],
        [IdyllicDreamPlan.OneAce] = [(true, 0), (false, 0), (false, 3), (false, 1), (false, 2), (true, 2), (true, 3), (true, 1)],
    };

    // The plan without what only its defamations have to do with.
    public static IdyllicDreamPlan Tethers(this IdyllicDreamPlan plan) => plan switch
    {
        IdyllicDreamPlan.TrueNorthUptime => IdyllicDreamPlan.TrueNorth,
        IdyllicDreamPlan.CaroUptime => IdyllicDreamPlan.Caro,
        _ => plan,
    };

    public static bool TakesASlam(IdyllicDreamPlan plan, int copy) => Picks[plan.Tethers()][copy].Slam;

    public static int QuarterOf(IdyllicDreamPlan plan, int copy) => Picks[plan.Tethers()][copy].Quarter;

    // Where One Ace has the player of each copy stand, by the place of the copy.
    public static int AfterTheSwap(int copy) => 2 * QuarterOf(IdyllicDreamPlan.OneAce, copy) + (TakesASlam(IdyllicDreamPlan.OneAce, copy) ? 0 : 1);

    public static int LindschratOf(IdyllicDreamPlan plan, int copy, bool cardinalsHoldStacks)
    {
        var (slam, quarter) = Picks[plan.Tethers()][copy];
        return 2 * quarter + (slam == cardinalsHoldStacks ? 0 : 1);
    }

    // For the four with tethers from north to southeast, or for the other four. Caro uptime's stacks are anywhere from
    // beside him to a little south of that.
    public static (Vector3 Stack, Vector3 Burst, Vector3 Waits) PlacesOf(IdyllicDreamPlan plan, bool east, float caroUptimeStacksAt = 2.6f)
    {
        var (stack, burst, waits, across) = plan switch
        {
            IdyllicDreamPlan.TrueNorth => (new Vector3(0f, 0f, -7.7f), new Vector3(19f, 0f, 0f), new Vector3(0f, 0f, -16f), true),
            IdyllicDreamPlan.Caro => (new(7.3f, 0f, 0f), new(0f, 0f, -19f), new(14f, 0f, 0f), true),
            IdyllicDreamPlan.TrueNorthUptime => (new(6.6f, 0f, 0.3f), new(12.9f, 0f, -13.7f), new(0f, 0f, 7.8f), false),
            IdyllicDreamPlan.CaroUptime => (new(5.8f, 0f, caroUptimeStacksAt), new(12.9f, 0f, -13.7f), new(0f, 0f, 7.8f), false),
            _ => (new(5.6f, 0f, 5.8f), new(12.9f, 0f, -13.7f), new(0f, 0f, 7.8f), false),
        };
        return (Here(stack), Here(burst), Here(waits));

        Vector3 Here(Vector3 at) => east ? at : across ? -at : at with { X = -at.X };
    }

    // Whom each of the eight is after when everybody does it right.
    public static PartyRole?[] AsPlanned(IdyllicDreamPlan plan, Rolls<M12sRolls> rolls)
    {
        var after = new PartyRole?[8];
        foreach (var role in Enum.GetValues<PartyRole>())
            if (M12sDream.CopyOf(rolls, role) is { } copy) after[LindschratOf(plan, copy, rolls.CardinalsHoldStacks)] = role;
        return after;
    }
}
