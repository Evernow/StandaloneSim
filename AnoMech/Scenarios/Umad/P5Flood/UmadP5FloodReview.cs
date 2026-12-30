using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Flood;

public interface IFloodStrat
{
    Vector3 PartySpot(int wave);
}

public sealed class UmadP5FloodReview(Pull pull, UmadP5FloodState state, IFloodStrat strat) : UmadReview(pull)
{
    private const int Waves = UmadP5Flood.TickCount, Everybody = 8;
    private const float StackReach = 6f, LaneWidth = 10f, LaneLength = 40f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Flood", "A cast bar on Kefka. Eight wide lanes cross the arena on the diagonals and go off two at a time, four waves in a row.", "lanes", "lane", "wave", "waves"),
        Name("Chaotic Flood", "A stack that lands with every wave, each time on another healer or DPS. It needs all eight people."),
        Name("Kefka", "The boss of this phase."),
    ];

    private static float WaveAt(int wave) => UmadP5Flood.WaveAt(wave);
    private static float StackAt(int wave) => UmadP5Flood.StackAt(wave);

    // Quarters turned since the start, in the direction the party turns.
    private static int Turns(int wave) => Math.Max(0, wave - 1);
    private static Vector2 Quarter(int quarter) => ((quarter % 4 + 4) % 4) switch { 0 => new(0f, -1f), 1 => new(1f, 0f), 2 => new(0f, 1f), _ => new(-1f, 0f) };
    private Vector2 QuarterAfter(int turns) => Quarter(state.StartQuadrant + (state.RotationClockwise ? turns : -turns));
    private string Side(int turns) => Dir(QuarterAfter(turns));
    private int TurnsAt(Vector2 at) => Enumerable.Range(0, 4).MaxBy(turns => Vector2.Dot(at, QuarterAfter(turns)));
    private string Way => Clockwise(state.RotationClockwise);

    protected override Vector2? Planned(PartyRole role, float time)
    {
        for (var wave = 0; wave < Waves; wave++)
            if (time <= WaveAt(wave) + 0.05f) return Flat(strat.PartySpot(wave));
        return Flat(strat.PartySpot(Waves - 1));
    }

    protected override void Describe()
    {
        Fact("Start", $"{Side(0)} of Kefka");
        Fact("Turn", $"{Way}, {Side(1)} and then {Side(2)}");
        for (var i = 0; i < Waves; i++)
        {
            var wave = i;
            Step($"Wave {wave + 1}", WaveAt(wave), wave switch
            {
                0 => $"The first two lanes go off. The {Side(0)} side is safe.",
                1 => $"The next two. The {Side(0)} side is still safe.",
                _ => $"A quarter {Way}, onto the floor that wave {wave - 1} hit.",
            }, r => $"{You(r)} {Was(r)} {Place(At(r, WaveAt(wave)))}{(StackOf(wave) is { } stack ? stack.Hits.Contains(r) ? " and in the stack" : " and not in the stack" : "")}.");
        }
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Vector2.Zero, White) { Label = "Kefka" });
        for (var wave = 0; wave < Waves; wave++)
        {
            foreach (var lane in LanesOf(wave, Orange)) Draw(lane with { From = UmadP5Flood.TelegraphAt(wave), Until = WaveAt(wave), Filled = false });
            if (StackOf(wave)?.Aimed is { } holder) Tag(StackAt(wave) - 0.4f, StackAt(wave) + 0.4f, holder, Yellow, "stack");
        }
    }

    private PullHit? StackOf(int wave) => Pull.HitsOf(ActionId.ChaoticFlood).FirstOrDefault(h => MathF.Abs(h.Time - StackAt(wave)) < 0.3f);

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.ChaoticFlood => Yellow,
        ActionId.FloodAOE => Orange,
        _ => null,
    };

    private IEnumerable<MapMark> LanesOf(int wave, uint color) => UmadP5Flood.LanesOf(state, wave)
        .Select(lane => new MapMark(MarkKind.Rect, 0f, 0f, Flat(lane.Position), color) { Angle = lane.Rotation, Width = LaneWidth, Size = LaneLength, Filled = true });

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.FloodAOE)) return InAWave(f);
        return f.Is(ActionId.ChaoticFlood) ? OutOfTheStack(f) : null;
    }

    // The stack lands a moment before the wave, so a missed turn costs the stack first.
    private Finding? OutOfTheStack(Failure f)
    {
        var wave = WaveOf(f, StackAt);
        if (f.Hit.Aimed is not { } holder || DeadBy(f.HitTime).Count > 0) return SharedHit(f, Everybody, "Chaotic Flood", r => StackMove(r, wave));
        var by = Short(f.Hit, holder, Everybody).By;
        return by.Count > 0 && by.All(r => At(r, f.HitTime).Length() > 1f && TurnsAt(At(r, f.HitTime)) != Turns(wave)) ? WrongTurn(f, by, wave, $"Chaotic Flood landed on {You(holder)} with the {Nth(wave)} wave. It needs {Everybody} people and got {f.Hit.Hits.Count}.")
            : SharedHit(f, Everybody, "Chaotic Flood", r => StackMove(r, wave));
    }

    private static int WaveOf(Failure f, Func<int, float> at) => Enumerable.Range(0, Waves).MinBy(wave => MathF.Abs(at(wave) - f.HitTime));

    private enum Slip { WrongStart, TooEarly, Late, WrongWay, TooFar }

    private Finding? InAWave(Failure f)
    {
        var wave = WaveOf(f, WaveAt);
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        return by.Count == 0 ? null : WrongTurn(f, by, wave, "One of its lanes ran through there, and any lane kills.");
    }

    private Finding WrongTurn(Failure f, IReadOnlyList<PartyRole> by, int wave, string how)
    {
        var slips = by.ToDictionary(r => r, r => SlipOf(r, wave));
        foreach (var (role, slip) in slips) NoteKind(role, slip);
        var same = slips.Values.Distinct().Count() == 1 ? slips[by[0]] : (Slip?)null;
        var what = same switch
        {
            Slip.WrongStart => $"{You(by)} started {Place(At(by[0], f.HitTime))} of Kefka, and the {Nth(wave)} wave goes through there.",
            Slip.TooEarly => $"{You(by)} turned {Side(Turns(wave) + 1)} too early.",
            Slip.Late => $"{You(by)} {Was(by)} still {Side(Turns(wave) - 1)} of Kefka when the {Nth(wave)} wave went off.",
            Slip.WrongWay => $"{You(by)} turned the wrong way, {Place(At(by[0], f.HitTime))} instead of {Side(Turns(wave))}.",
            Slip.TooFar => $"{You(by)} went {Place(At(by[0], f.HitTime))} instead of {Side(Turns(wave))}.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} {Side(Turns(wave))} of Kefka when the {Nth(wave)} wave went off.",
        };
        return Blame(f.HitTime, by, what, how, by.Select(r => TurnMove(r, wave, slips[r])));
    }

    private Slip SlipOf(PartyRole role, int wave)
    {
        var turns = TurnsAt(At(role, WaveAt(wave)));
        if (Turns(wave) == 0) return turns == 1 && WasIn(role, 0, wave) ? Slip.TooEarly : Slip.WrongStart;
        if (turns == Turns(wave) - 1) return Slip.Late;
        if (turns == Turns(wave) + 1 && WasIn(role, Turns(wave), wave)) return Slip.TooEarly;
        return (turns - Turns(wave) + 5) % 4 == 3 && WasIn(role, Turns(wave) - 1, wave) ? Slip.WrongWay : Slip.TooFar;
    }

    private bool WasIn(PartyRole role, int turns, int wave)
        => Enumerable.Range(1, 20).Any(i => At(role, WaveAt(wave) - 0.1f * i) is var at && at.Length() > 1f && TurnsAt(at) == turns);

    // -- What to do instead --

    private string Turning => $"As soon as the second wave has gone off, turn a quarter {Way} around Kefka, to the {Side(1)} side, and when the third has gone off, one more quarter the same way, to the {Side(2)} side.";
    private string HowTheWavesGo => $"The lanes show on the floor in the order they go off, two at a time. The first two pairs leave the same side of Kefka free, so everyone starts there. The third wave covers that side, but it leaves the floor the first wave hit, and the fourth leaves the floor the second one hit. This time that was {Side(0)}, then {Side(1)}, then {Side(2)}.";

    private Fix TurnMove(PartyRole role, int wave, Slip slip) => Do(role, WaveAt(wave), slip switch
    {
        Slip.WrongStart => $"Start on the {Side(0)} side of Kefka, a few steps from the middle and together with the party. That's the side the first two pairs of lanes both miss, so stay there for two waves. {Turning}",
        Slip.TooEarly when Turns(wave) == 0 => $"The {Side(0)} side was right. Stay there until the second wave has gone off too, and only then turn a quarter {Way} around Kefka, to the {Side(1)} side. When the third has gone off, turn one more quarter the same way, to the {Side(2)} side.",
        Slip.TooEarly => $"Turn only one quarter for each wave. After the second wave you go to the {Side(1)} side of Kefka, and you stay there until the third one has gone off. Then turn one more quarter {Way}, to the {Side(2)} side.",
        Slip.Late when Turns(wave) == 1 => $"Leave the {Side(0)} side sooner. {Turning}",
        Slip.Late => $"Don't stop on the {Side(1)} side. The moment the third wave has gone off, turn one more quarter {Way} around Kefka, to the {Side(2)} side. The waves are only a second apart, so stay a few steps from the middle, where a quarter turn is a short walk.",
        Slip.WrongWay => $"Turn {Way}. From the {Side(Turns(wave) - 1)} side that's to the {Side(Turns(wave))} side of Kefka, onto the floor that was hit two waves ago.",
        _ => $"Be on the {Side(Turns(wave))} side of Kefka for the {Nth(wave)} wave. You start {Side(0)} and stay there for two waves. {Turning}",
    }, HowTheWavesGo) with { Pictures = [.. TurnPictures(role, wave)] };

    private Fix StackMove(PartyRole role, int wave) => Do(role, StackAt(wave), $"Stay close to the party the whole time, a few steps from Kefka, and turn around him together with everyone else. You start {Side(0)} and stay there for two waves. {Turning}",
        $"Chaotic Flood lands together with every wave, each time on another healer or DPS. It reaches {Yalms(StackReach)} and needs all eight, so it goes wrong as soon as one person is somewhere else.");

    private IEnumerable<Picture> TurnPictures(PartyRole role, int wave)
    {
        var stood = At(role, WaveAt(wave));
        IEnumerable<MapMark> Mark(int at) => at == wave ? [BigX(stood)] : [];
        Vector2 Party(int at) => Flat(strat.PartySpot(at));
        yield return WholeFloor("The first two waves", $"Both miss the {Side(0)} side.", Party(0), LanesOf(0, Orange), LanesOf(1, Yellow), wave < 2 ? [BigX(stood)] : []);
        yield return WholeFloor("The third wave", "Onto the floor the first one hit.", Party(2), LanesOf(2, Orange), WalkAround(Party(1), Party(2)), Mark(2));
        yield return WholeFloor("The fourth wave", "Onto the floor the second one hit.", Party(3), LanesOf(3, Orange), WalkAround(Party(2), Party(3)), Mark(3));
    }
}
