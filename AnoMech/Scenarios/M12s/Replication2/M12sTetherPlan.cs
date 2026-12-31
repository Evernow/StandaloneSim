using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.M12s;

// Which tether each understudy's place takes, by the ways there are to play it.
internal sealed class M12sTetherPlan
{
    private static readonly CloneAttack?[]
        SlamsFirst = [CloneAttack.Splash, CloneAttack.Slam, CloneAttack.Projection, CloneAttack.Burst, null, CloneAttack.Burst, CloneAttack.Projection, CloneAttack.Slam],
        ConesFirst = [CloneAttack.Splash, CloneAttack.Projection, CloneAttack.Slam, CloneAttack.Burst, null, CloneAttack.Burst, CloneAttack.Slam, CloneAttack.Projection];

    private readonly CloneAttack?[] clockwise;

    private M12sTetherPlan(Direction front, CloneAttack?[] clockwise) => (Front, this.clockwise) = (front, clockwise);

    public Direction Front { get; }

    public static M12sTetherPlan Of(Replication2Plan plan) => plan switch
    {
        Replication2Plan.BananaCodex => new(Direction.W, SlamsFirst),
        Replication2Plan.Ushiko => new(Direction.E, SlamsFirst),
        _ => new(Direction.N, ConesFirst),
    };

    public CloneAttack? Of(Direction place) => clockwise[Front.ClockwiseSteps(place)];
    public bool IsOnTheFirstHalf(Direction place) => Front.ClockwiseSteps(place) < 4;

    // Clockwise from north in the ring of six; null: him, or none.
    public int? CloneFor(Direction place, IReadOnlyList<CloneAttack> ring)
    {
        if (Of(place) is not { } attack || attack == CloneAttack.Splash) return null;
        var front = (int)MathF.Round(float.RadiansToDegrees(Front.RadiansFromNorth));
        var clones = Enumerable.Range(0, ring.Count).Where(i => ring[i] == attack).OrderBy(i => (i * 60 - front + 360) % 360).ToList();
        return IsOnTheFirstHalf(place) ? clones[0] : clones[^1];
    }
}
