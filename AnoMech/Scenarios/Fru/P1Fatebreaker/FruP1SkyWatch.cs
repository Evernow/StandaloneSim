using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Who has come in from the wall since the images raised their arms. Nobody sees more than their own image, so that's
// all there is to tell Utopian Sky's free line by: the one whose two people both stayed out. Every time is the phase's.
internal sealed class FruP1SkyWatch(FruP1FatebreakerState state, Func<PartyRole, Direction> imageOf)
{
    public const float ArmsUp = 32.76f;
    // Out at the wall by then, or in for good.
    private const float OutByThen = 35f;
    // How close to the middle counts as stepped in, and how far from where they stood.
    private const float Inside = 12.5f, AStep = 3f, Elsewhere = 7f;
    private const float OnePairIsEnough = 36.6f;

    private sealed class Person
    {
        public int? Image;
        public Vector2 Stood;
        public float? StepsAt, InsideAt;
    }

    private readonly Dictionary<PartyRole, Person> people = [];
    private readonly HashSet<PartyRole> living = [];
    private readonly (float At, PartyRole By)?[] taken = new (float, PartyRole)?[4];

    // Nobody can wait any longer for one more to step in, or they won't get to the free line.
    public float LastMoment { get; } = new Rng(state.Rolls.BotPacing).Fork("fru-p1-utopian-sky").NextSingle(37.9f, 38.3f);

    // Whoever stepped in from a line first.
    public (float At, PartyRole By)? Taken(int line) => taken[line];

    public void Look(float time, IEnumerable<(PartyRole Role, Vector2 At)> standing)
    {
        if (time < ArmsUp) return;
        living.Clear();
        foreach (var (role, at) in standing)
        {
            living.Add(role);
            if (!people.TryGetValue(role, out var person)) people[role] = person = new Person();
            Look(role, person, at, time);
        }
    }

    private void Look(PartyRole role, Person person, Vector2 at, float time)
    {
        if (person.InsideAt is not null) return;
        if (person.Image is null)
        {
            if (at.Length() < Inside && time < OutByThen) return;
            person.Image = at.Length() >= Inside ? (int)MathF.Round(float.RadiansToDegrees(MathF.Atan2(at.X, -at.Y)) / 45f + 8f) % 8 : imageOf(role).Index();
            person.Stood = at;
        }
        var from = Vector2.Distance(at, person.Stood);
        if (from >= AStep) person.StepsAt ??= time;
        else if (at.Length() > person.Stood.Length()) person.Stood = at;
        if (at.Length() >= Inside && from < Elsewhere) return;
        person.StepsAt ??= time;
        person.InsideAt = time;
        taken[person.Image.Value % 4] ??= (time, role);
    }

    // Whether somebody at that image had begun to step in by then.
    public bool SteppedIn(Direction image, float asOf) => people.Values.Any(p => p.Image == image.Index() && p.StepsAt <= asOf);

    // The line that looks free from what could be seen by then; null while it can't be told yet. With more than one left at
    // the last moment, it's one that isn't free: a raised arm that nobody hears about always costs the party.
    public int? FreeLine(float asOf)
    {
        var lines = Enumerable.Range(0, 4).OrderBy(line => taken[line] is { } step && step.At <= asOf ? step.At : float.MaxValue).ToList();
        var left = lines.Where(line => taken[line] is not { } step || step.At > asOf).ToList();
        if (left.Count <= 1) return lines[^1];
        var pairs = left.Where(line => StillOut(line) && StillOut(line + 4)).ToList();
        if (pairs.Count == 1 && asOf >= OnePairIsEnough) return pairs[0];
        if (asOf < LastMoment) return null;
        return (pairs.Count > 0 ? pairs : left).OrderBy(line => line == state.Rolls.SafeLine.Index() % 4).First();
    }

    private bool StillOut(int image) => people.Any(p => p.Value.Image == image && p.Value.InsideAt is null && living.Contains(p.Key));
}
