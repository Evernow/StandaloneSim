using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ass;

public sealed class AssZelessAi : IScenarioAi<ZelessParts>
{
    public string Name => "NA PF";
    public string Group => "NA";

    private static readonly Vector3 WhereTheTankPullsFrom = new(0f, 0f, 7.5f);

    public void Run(ZelessParts parts, SimWorld world)
    {
        var ai = new AiManager(world);
        if (parts.FromThePull) PullThenTurnTheBossNorth(ai);
        else ai.Move(0.3f, () => ZelessIdleSpots.ByRole(IdleSpotsBefore(parts.Practice)));
        foreach (var (part, clock, goesOn) in parts.Clocked(world)) part.RunBots(world, clock, goesOn);
    }

    private static void PullThenTurnTheBossNorth(AiManager ai)
    {
        var spots = ZelessIdleSpots.BeforeTheFirstBrand;
        ai.Move(0.3f, () => ZelessIdleSpots.ByRole(spots.ToDictionary(spot => spot.Key, spot => spot.Key == PartyRole.MainTank ? WhereTheTankPullsFrom : spot.Value)));
        ai.Move(2.2f, () => ZelessIdleSpots.ByRole(new Dictionary<PartyRole, Vector3> { [PartyRole.MainTank] = spots[PartyRole.MainTank] }));
    }

    private static IReadOnlyDictionary<PartyRole, Vector3> IdleSpotsBefore(ZelessPractice practice)
        => practice is ZelessPractice.Banishment or ZelessPractice.MirrorPortals ? ZelessIdleSpots.CloseBehindTheBoss : ZelessIdleSpots.AcrossFrom(Vector3.Zero);
}
