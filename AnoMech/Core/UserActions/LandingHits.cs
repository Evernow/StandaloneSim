using System;
using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

// What a hit in flight does as it lands. Not on Game.Events, which a player who keeps attacking would keep
// from ever running dry, and the end of a run waits for that.
internal sealed class LandingHits
{
    private readonly List<(float Left, Action Land)> inFlight = [];

    public void Add(float seconds, Action land) => inFlight.Add((seconds, land));

    public void Clear() => inFlight.Clear();

    public void Tick(float deltaSeconds)
    {
        for (var i = 0; i < inFlight.Count; i++) inFlight[i] = (inFlight[i].Left - deltaSeconds, inFlight[i].Land);
        while (inFlight.FindIndex(h => h.Left <= 0f) is >= 0 and var due)
        {
            var land = inFlight[due].Land;
            inFlight.RemoveAt(due);
            land();
        }
    }
}
