using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Exaflares;

public interface IExaflaresStrat
{
    Vector3 SpotFor(PartyRole role, int wave);
    Vector3 SpreadSpotOf(PartyRole role);
}

public sealed class UmadP5ExaflaresReview(Pull pull, UmadP5ExaflaresState state, IExaflaresStrat strat) : UmadReview(pull)
{
    private const int Waves = 6, Bursts = 6;
    private const float BurstRadius = 6f, SpreadRadius = 5f, SpreadAt = 25.09f, LastFireAt = 22.65f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Chaos End", "A cast bar on Kefka. Six times, two lines of fire roll across the arena, one pair right after the other. After the last pair everyone is hit at once and needs room."),
        Name("line", "Fire that starts at the edge and bursts its way straight across the arena. An arrow on the floor shows where it starts and which way it rolls. Only the moment of a burst kills, the flames it leaves don't.", "lines"),
        Name("gap", "The strip between the two lines of a pair, wide enough for the whole party. It's in the middle, or on one side of it.", "gaps"),
        Name("spread", "The hit on everyone after the last fire. Its circles are 5 yalms wide, and two on one person kill.", "spread out"),
        Name("Kefka", "The boss of this phase, in the middle."),
    ];

    private static bool FromTheLeft(int wave) => wave % 2 == 0;
    private static float ShowsAt(int wave) => 3f + 2.5f * wave;
    private static float BurstAt(int wave, int burst) => ShowsAt(wave) + 4.582f + 0.513f * burst;
    private static int WaveAt(float time) => Math.Clamp((int)MathF.Round((time - ShowsAt(0) - 4.582f - 1.28f) / 2.5f), 0, Waves - 1);
    private static string From(int wave) => FromTheLeft(wave) ? "northwest" : "northeast";

    private int[] LinesOf(int wave) => (FromTheLeft(wave) ? state.LeftOrder : state.RightOrder).Skip(wave / 2 * 2).Take(2).ToArray();
    private static Vector2 Start(int wave, int line) => FromTheLeft(wave) ? new(-35f + 5f * line, -5f * line) : new(5f * line, -35f + 5f * line);
    private static Vector2 Rolls(int wave) => FromTheLeft(wave) ? new(5f, 5f) : new(-5f, 5f);
    private static Vector2 Across(int wave) => Vector2.Normalize(FromTheLeft(wave) ? new(1f, -1f) : new(1f, 1f));

    // How far beside the middle, along Across.
    private static float Beside(int wave, Vector2 at) => Vector2.Dot(at, Across(wave));
    private float GapOf(int wave) => LinesOf(wave).Average(line => Beside(wave, Start(wave, line)));
    private bool InTheGap(int wave, Vector2 at) => MathF.Abs(Beside(wave, at) - GapOf(wave)) < MathF.Abs(Beside(wave, Start(wave, LinesOf(wave)[0])) - GapOf(wave)) - BurstRadius;
    private string GapPlace(int wave) => MathF.Abs(GapOf(wave)) < 1f ? "through the middle" : $"on the {Dir(Across(wave) * GapOf(wave))} side of Kefka";

    protected override Vector2? Planned(PartyRole role, float time)
        => time > LastFireAt ? Flat(strat.SpreadSpotOf(role)) : Flat(strat.SpotFor(role, Enumerable.Range(0, Waves).FirstOrDefault(w => time <= BurstAt(w, Bursts - 1), Waves - 1)));

    protected override void Describe()
    {
        for (var i = 0; i < Waves; i++)
        {
            var wave = i;
            Step($"Fire {wave + 1}", BurstAt(wave, 2), $"Two lines from the {From(wave)}. The gap between them runs {GapPlace(wave)}.",
                r => $"{You(r)} {Was(r)} {(InTheGap(wave, At(r, BurstAt(wave, 2))) ? "in the gap" : "outside the gap")}.");
            foreach (var line in LinesOf(wave))
            {
                Arrow(ShowsAt(wave), BurstAt(wave, 0), Start(wave, line), Start(wave, line) + Rolls(wave) * 1.6f, Orange);
                for (var burst = 0; burst < Bursts; burst++) Circle(BurstAt(wave, burst) - 0.15f, BurstAt(wave, burst) + 0.35f, Start(wave, line) + Rolls(wave) * (burst + 1), BurstRadius, Orange);
            }
        }
        Step("Spread", SpreadAt, "Everyone is hit at once. Circles must not overlap.",
            r => Everyone.Where(o => o != r && Alive(o, SpreadAt)).MinBy(o => Vector2.Distance(At(o, SpreadAt), At(r, SpreadAt))) is var near ? $"{You(r)} {Was(r)} {AwayFrom(Vector2.Distance(At(near, SpreadAt), At(r, SpreadAt)), near)}." : "");
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Vector2.Zero, White) { Label = "Kefka" });
        foreach (var role in Everyone) Circle(SpreadAt - 0.8f, SpreadAt + 0.3f, role, SpreadRadius, Yellow);
    }

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.ExaflareHit)) return InTheFire(f);
        return f.Is(ActionId.ExaflareSpread) ? TwoOnOne(f, "the spread", SpreadMove) : null;
    }

    private enum Slip { LeftTooEarly, StillCrossing, RanThrough, WrongSide }

    private Finding? InTheFire(Failure f)
    {
        var wave = WaveAt(f.HitTime);
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (by.Count == 0) return null;
        var slips = by.ToDictionary(r => r, r => SlipOf(r, wave, f.HitTime));
        foreach (var (role, slip) in slips) NoteKind(role, slip);
        var same = slips.Values.Distinct().Count() == 1 ? slips[by[0]] : (Slip?)null;
        var what = same switch
        {
            Slip.LeftTooEarly => $"{You(by)} left the gap before the {Nth(wave)} fire had rolled past.",
            Slip.StillCrossing => $"{You(by)} {Was(by)} still on {Their(by)} way into the gap when the {Nth(wave)} fire came through.",
            Slip.RanThrough => $"{You(by)} ran through a line of the {Nth(wave)} fire while it was rolling.",
            Slip.WrongSide => $"{You(by)} {Was(by)} outside the gap of the {Nth(wave)} fire.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} in the gap of the {Nth(wave)} fire.",
        };
        return Blame(f.HitTime, by, what, $"Its two lines came from the {From(wave)}, and a burst reaches {Yalms(BurstRadius)}.", by.Select(r => GapMove(r, wave, slips[r])));
    }

    private Slip SlipOf(PartyRole role, int wave, float time)
    {
        var was = Enumerable.Range(1, 12).Select(i => InTheGap(wave, At(role, time - 0.2f * i))).ToList();
        if (was[..6].Contains(true)) return Slip.LeftTooEarly;
        var (before, at) = (MathF.Abs(Beside(wave, At(role, time - 1f)) - GapOf(wave)), MathF.Abs(Beside(wave, At(role, time)) - GapOf(wave)));
        if (at < before - 1.5f) return Slip.StillCrossing;
        return was.Contains(true) ? Slip.RanThrough : Slip.WrongSide;
    }

    // -- What to do instead --

    private const string HowThePairsCome = "The pairs come from the northwest and the northeast in turn, and a new one shows while the last is still rolling. The two lines of a pair always leave a gap between them, so you only ever need to find that one gap. Two gaps cross each other, and where they cross you're safe from both pairs.";

    private Fix GapMove(PartyRole role, int wave, Slip slip)
    {
        var find = $"The arrows from the {From(wave)} left a gap {GapPlace(wave)}.";
        var along = wave == 0 ? "" : $" Get there along the gap you're already in, the one from the {From(wave - 1)}, because the lines beside it are still rolling.";
        return Do(role, BurstAt(wave, 0), slip switch
        {
            Slip.LeftTooEarly => $"{find} You were in it, so stay until its fire has rolled past you. When you move on to the next gap, move along this one and not sideways out of it.",
            Slip.StillCrossing => $"{find} Set off as soon as the two arrows show, and stop between them.{along}",
            Slip.RanThrough => $"{find} Don't cross a line that is still rolling.{(wave == 0 ? " Wait until the burst has passed you." : along)}",
            _ => $"{find} Look for the two arrows on the floor and stand between them, with the party.{along}",
        }, HowThePairsCome) with { Pictures = [.. GapPictures(role, wave)] };
    }

    private Fix SpreadMove(PartyRole role) => Do(role, SpreadAt, $"When the last fire has rolled past, go out to your own place, {Ground(Flat(strat.SpreadSpotOf(role)))}. {(role.IsTank() || role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB ? "Tanks and melee stay close to Kefka, on different sides of him." : "Healers and ranged go far out, near the edge.")} If somebody is already there, take the nearest place with nobody within 6 yalms.",
        "After the last fire Kefka casts Chaos End again and hits everyone at once. There are no fixed places, so watch where the people beside you go. There isn't much time for it, so go right away.")
        with { Pictures = [WholeFloor("The spread", "You were at the X. The circles are the others.", Flat(strat.SpreadSpotOf(role)),
            Everyone.Where(r => r != role && Alive(r, SpreadAt)).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, At(r, SpreadAt), Yellow) { Size = SpreadRadius, Label = ShortName(r) }), [BigX(At(role, SpreadAt))])] };

    private IEnumerable<MapMark> FireLines(int wave, uint color) => LinesOf(wave).Select(line => new MapMark(MarkKind.Rect, 0f, 0f, Start(wave, line), color)
        { Angle = MathF.Atan2(Rolls(wave).X, Rolls(wave).Y), Width = 2f * BurstRadius, Size = 45f, Filled = true });

    private IEnumerable<Picture> GapPictures(PartyRole role, int wave)
    {
        var spot = Flat(strat.SpotFor(role, wave));
        var stood = At(role, BurstAt(wave, 2));
        if (wave > 0) yield return WholeFloor($"Before: the fire from the {From(wave - 1)}", "The gap you come from.", Flat(strat.SpotFor(role, wave - 1)), FireLines(wave - 1, Yellow));
        yield return WholeFloor($"The {Nth(wave)} fire, from the {From(wave)}", $"Its gap runs {GapPlace(wave)}.", spot, FireLines(wave, Orange), wave == 0 ? [] : StepFrom(Flat(strat.SpotFor(role, wave - 1)), spot), [BigX(stood)]);
    }
}
