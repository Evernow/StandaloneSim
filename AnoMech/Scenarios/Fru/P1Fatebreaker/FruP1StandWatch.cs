using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Where everyone has come to a stop, for the others to stand by. Every time is the phase's.
internal sealed class FruP1StandWatch
{
    private const float LongEnough = 0.3f, AStep = 0.35f;

    private sealed record Stop(float Since, Vector2 From)
    {
        public Vector2 At { get; set; } = From;
        public float Until { get; set; } = float.MaxValue;
    }

    private readonly Dictionary<PartyRole, List<Stop>> stops = [];

    public void Look(float time, IEnumerable<(PartyRole Role, Vector2 At)> everyone)
    {
        foreach (var (role, at) in everyone)
        {
            if (!stops.TryGetValue(role, out var seen)) stops[role] = seen = [];
            if (seen.Count > 0 && Vector2.Distance(seen[^1].From, at) <= AStep)
            {
                seen[^1].At = at;
                continue;
            }
            if (seen.Count > 0 && time - seen[^1].Since < LongEnough) seen.RemoveAt(seen.Count - 1);
            else if (seen.Count > 0) seen[^1].Until = time;
            seen.Add(new Stop(time, at));
        }
    }

    // Null while they walk. notSince: only where they got to after that.
    public Vector2? Standing(PartyRole role, float asOf, float notSince = float.MinValue)
        => stops.GetValueOrDefault(role)?.LastOrDefault(s => s.Since + LongEnough <= asOf && s.Until > asOf && s.Since >= notSince)?.At;
}
