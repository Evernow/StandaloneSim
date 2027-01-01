using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sKnownHits
{
    // The EU way repeats the clones in another order: the waves first, then all eight in one slam.
    // The second slam stays, as one that never comes: the plans' rows count them.
    private static readonly IReadOnlyList<KnownHit> P2Eu = [.. M12sHits.P2LindwurmII.Select(h => h switch
    {
        { ActionId: ActionId.HeavySlamReenacted, At: > 164f and < 165f } => h with { At = 168.70f, Struck = 8 },
        { ActionId: ActionId.HeavySlamReenacted, At: > 172f and < 173f } => h with { Struck = 0, Share = 0f },
        { ActionId: ActionId.ScaldingWavesReenacted } => h with { At = 160.97f },
        _ => h,
    }).OrderBy(h => h.At)];

    public static IReadOnlyList<KnownHit> Of(bool inTheSecondPhase, bool theEuWay) => !inTheSecondPhase ? M12sHits.P1Lindwurm : theEuWay ? P2Eu : M12sHits.P2LindwurmII;
}
