using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

// The sign each puts on themselves in the One Ace plan: by where they stand once those who swap have swapped. The
// attack signs stack south-east and the others south-west; every second one takes a defamation.
internal static class M12sOneAceSigns
{
    private const float AtTheirPlaces = 275f, LastCall = 301f, From = 8f;

    private static readonly string[] Compass = ["north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west"];
    // Clockwise from north.
    private static readonly Sign[] Signs = [Sign.Attack4, Sign.Attack1, Sign.Attack3, Sign.Attack2, Sign.Bind1, Sign.Ignore1, Sign.Bind2, Sign.Ignore2];

    private static readonly Dictionary<(M12sPart, string), SelfMarkMacro> made = [];

    // Its times are those of a run from that start.
    public static SelfMarkMacro For(M12sPart start, string waymarks)
    {
        if (made.TryGetValue((start, waymarks), out var known)) return known;
        return made[(start, waymarks)] = Macro(start, WaymarkPlaces(waymarks));
    }

    public static void PressAll(SimWorld world, M12sState state)
    {
        var macro = For(state.Part, "");
        macro.PressAll(world, role => M12sDream.CopyOf(state.Rolls, role) is { } copy ? macro.Families[M12sDreamPlans.AfterTheSwap(copy)] : null, "one-ace-self-marks");
    }

    private static SelfMarkMacro Macro(M12sPart start, string[] at)
    {
        float On(float time) => M12sState.OnTheRunClock(start, time);
        var picture = new SelfMarkSpots($"the real one{at[0][Compass[0].Length..]}", Enumerable.Range(0, 8).ToDictionary(place => Signs[place], place => place),
        [
            new([], $"first {at[2]} swaps with {at[7]}, and {at[4]} with {at[5]}"),
            new([Signs[0], Signs[1], Signs[2], Signs[3]], "stack south-east"),
            new([Signs[4], Signs[5], Signs[6], Signs[7]], "stack south-west"),
            new([Signs[1], Signs[5]], "1st defamation: north-east, north-west"),
            new([Signs[3], Signs[7]], "2nd defamation: north-east, north-west"),
        ]);
        return new SelfMarkMacro(On(AtTheirPlaces), On(LastCall), picture, Enumerable.Range(0, 8).Select(Family).ToArray());

        SelfMarkFamily Family(int place)
        {
            var (sign, slams) = (Signs[place], place % 2 == 0);
            var quarter = $"{Compass[place & ~1]} or {Compass[place | 1]}";
            var (stack, burst) = place < 4 ? ("south-east", "north-east") : ("south-west", "north-west");
            var over = On(M12sIdyllicDream.BurstsAt[^1] + 0.5f);
            return new SelfMarkFamily(char.ToUpperInvariant(at[place][0]) + at[place][1..], sign.ToString().ToLowerInvariant(), [],
            [
                new(sign,
                [
                    new($"Take the {(slams ? "stack" : "defamation")} tether, {quarter}", On(M12sIdyllicDream.LocksAt), "whichever of the two it is"),
                    slams ? new($"Stack {stack}", over, "both times") : new($"{(place % 4 == 1 ? "1st" : "2nd")} defamation, {burst}", over, $"stack {stack}"),
                ]),
            ], At: M12sUnderstudy.At(Direction.All[place], From).Position);
        }
    }

    // Each place, with the waymark that's there.
    private static string[] WaymarkPlaces(string layout)
    {
        var marks = M12sWaymarks.All.FirstOrDefault(l => l.Name == layout)?.Markers ?? [];
        return Enumerable.Range(0, 8).Select(place => marks.Where(m => Direction.Snap(m.Offset).Index() == place).MaxBy(m => m.Offset.Length()) is { } mark
            ? $"{Compass[place]} ({MechanicReview.MarkName(mark.Slot)})" : Compass[place]).ToArray();
    }
}
