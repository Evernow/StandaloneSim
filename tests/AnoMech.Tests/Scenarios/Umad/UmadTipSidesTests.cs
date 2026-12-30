using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// A tip that names a side sends somebody there. So it has to be the side where the same pull, played right, leaves
// them alive, whichever of the two it is.
public class UmadTipSidesTests
{
    private const float SameSide = 42f, TheOtherSide = 85f, InTheMiddle = 2.5f;

    private sealed record Tip(Type Scenario, PartyRole[] Players, float From, float Until, float At, string Cue)
    {
        public Func<Vector2, Vector2> Goes { get; init; } = home => -home;
        // Too late for anyone to make room.
        public PartyRole? JumpsOn { get; init; }
        public Action<object>? Rolls { get; init; }
        public int Strat { get; init; }
    }

    private static readonly Type Kefka = typeof(UmadP5KefkaScenario);

    private static readonly Action<object> AtExaflares = KefkaPart.Exaflares(), AtCelestriad = KefkaPart.Celestriad();

    private static Vector2 AQuarterOn(Vector2 home) => new(-home.Y, home.X);

    // Until: when they turn back. At: the moment the place in the tip is for.
    private static readonly Dictionary<string, Tip> Places = new()
    {
        ["Exaflares, the spread"] = new(Kefka, [CasterDps, MeleeDpsA], 22.7f, 25.3f, 25f, "go out to your own place, ") { JumpsOn = OffTank, Rolls = AtExaflares },
        ["Celestriad, first towers"] = new(Kefka, [MeleeDpsA], 10.5f, 15f, 14.9f, "tower ") { Goes = _ => Vector2.Zero, Rolls = AtCelestriad },
        ["Celestriad, second towers"] = new(Kefka, [MeleeDpsA], 16.6f, 21.05f, 21f, "tower ") { Goes = _ => Vector2.Zero, Rolls = AtCelestriad },
        ["Celestriad, third towers"] = new(Kefka, [MeleeDpsA], 22.6f, 27.05f, 27f, "tower ") { Goes = _ => Vector2.Zero, Rolls = AtCelestriad },
    };

    private static IEnumerable<string> PlaceNames => Places.Keys;

    [TestCaseSource(nameof(PlaceNames))]
    public void ThePlaceInATipIsWhereTheyLive(string name)
    {
        var tip = Places[name];
        var named = new List<Vector2>();
        foreach (var seed in Enumerable.Range(1, 6))
            foreach (var player in tip.Players)
            {
                Takeover? onto = tip.JumpsOn is { } on ? new Takeover(tip.At - 0.2f, PlayedRight(tip.Scenario, tip.Strat, seed, player, tip.Rolls).Pull.At(on, tip.At).At) : null;
                if (WrongPull.Play(tip.Scenario, tip.Strat, seed, player, onto?.At ?? tip.From, tip.Until, onto is { TeleportTo: { } there } ? _ => there : tip.Goes, tip.Rolls, onto) is not { } wrong || !wrong.Tip.Contains(tip.Cue)) continue;
                var lives = PlayedRight(tip.Scenario, tip.Strat, seed, player, tip.Rolls).Pull.At(player, tip.At).At;
                var side = Sides(After(wrong.Tip, tip.Cue))[0];
                ShouldBe(side, lives, $"{name}, seed {seed}, {player}: {wrong.Tip}");
                if (side != Vector2.Zero) named.Add(side);
                if (named.Any(other => Apart(other, side) > TheOtherSide)) return;
            }
        Assert.Fail($"{name}: {(named.Count == 0 ? "nobody was ever told a side" : "only one side ever came up")}");
    }

    // -- Left and right, clockwise, inside and outside: what the tips say outright --

    [Test]
    public void EveryQuarterOfTheFloodIsWhereThePartyLives([Values] bool clockwise, [Range(0, 3)] int start)
    {
        var (neSw, nwSe) = (new[] { FloodDirection.Reversed, FloodDirection.Reversed, FloodDirection.Forward, FloodDirection.Forward }[start], new[] { FloodDirection.Reversed, FloodDirection.Forward, FloodDirection.Forward, FloodDirection.Reversed }[start]);
        var rolls = KefkaPart.Flood(o => (o.LineNeSw, o.LineNwSe, o.NeSwFirst) = (neSw, nwSe, clockwise != (neSw == nwSe)));
        var (pull, _) = PlayedRight(Kefka, 0, 3, MeleeDpsA, rolls);
        var lived = new[] { 1, 2, 3 }.Select(wave => pull.At(MeleeDpsA, UmadP5Flood.WaveAt(wave)).At).ToArray();
        var wrong = WrongPull.Play(Kefka, 0, 3, MeleeDpsA, 7.9f, 9.4f, _ => lived[0], rolls);
        Assert.That(wrong, Is.Not.Null, "nobody died");
        var sides = Sides(wrong!.Tip);
        Assert.That(sides, Has.Count.EqualTo(3), wrong.Tip);
        for (var i = 0; i < 3; i++) ShouldBe(sides[i], lived[i], wrong.Tip);
        Assert.That(IsClockwise(lived[0], lived[1]), Is.EqualTo(Says(wrong.Tip, " clockwise", " counterclockwise") == "left"), wrong.Tip);
    }

    [Test]
    public void TheHalfOfTheTowerInTheTipIsTheOneThatIsntHit([Values(0, 2)] int set)
        => BothComeUp("inner", "outer", seed =>
        {
            var at = new[] { 15.06f, 21.11f, 27.10f }[set];
            var (pull, _) = PlayedRight(Kefka, 0, seed, MeleeDpsA, AtCelestriad);
            var tower = Vector2.Normalize(pull.At(MeleeDpsA, at).At) * 10f;
            var choice = pull.HitsOf(ActionId.CatastrophicChoiceEarth_Resolve, ActionId.CatastrophicChoiceAero_Resolve).MinBy(h => MathF.Abs(h.Time - at))!;
            var innerIsSafe = !choice.Covers(tower * 0.75f);
            Assert.That(choice.Covers(tower * 1.25f), Is.EqualTo(innerIsSafe), "both halves are safe, or neither");
            if (WrongPull.Play(Kefka, 0, seed, MeleeDpsA, at - 4.5f, at + 0.6f, _ => tower * (innerIsSafe ? 1.26f : 0.74f), AtCelestriad) is not { } wrong || !wrong.Tip.Contains(" half of your tower")) return null;
            return (wrong.Tip.Contains("inner half of your tower, the one closer to Kefka") ? "inner" : wrong.Tip.Contains("outer half of your tower, the one closer to the wall") ? "outer" : wrong.Tip, tower, innerIsSafe ? "inner" : "outer");
        });

    // Of two lit towers of one element the pair with a debuff takes the first clockwise, and the elements of a debuff go around clockwise too.
    [Test]
    public void TheFirstTowerClockwiseIsTheirs()
        => BothComeUp("first", "second", seed =>
        {
            for (var set = 0; set < 3; set++)
            {
                var at = new[] { 15.06f, 21.11f, 27.10f }[set];
                var (pull, rolled) = PlayedRight(Kefka, 0, seed, MeleeDpsA, AtCelestriad);
                var state = ((UmadP5KefkaState)rolled).Celestriad;
                var lives = pull.At(MeleeDpsA, at - 0.05f).At;
                var lit = state.SetActiveTowers[set].Select(i => state.AllTowers[i]).ToList();
                var own = lit.MinBy(t => Vector2.Distance(Flat(t.Position), lives))!;
                if (lit.FirstOrDefault(t => t != own && t.Element == own.Element) is not { } twin) continue;
                if (WrongPull.Play(Kefka, 0, seed, MeleeDpsA, at - 4.5f, at + 0.6f, _ => Flat(twin.Position) * 0.85f, AtCelestriad) is not { } wrong || !wrong.Tip.Contains(" one clockwise")) continue;
                return (Says(wrong.Tip, "yours is the first one clockwise", "yours is the second one clockwise") == "left" ? "first" : "second", lives, IsClockwise(Flat(own.Position), Flat(twin.Position)) ? "first" : "second");
            }
            return null;
        });

    [Test]
    public void TheElementsOfADebuffGoAroundClockwise([Values(1, 2, 3, 4)] int seed)
    {
        var rolls = KefkaPart.Celestriad(o => o.Debuff.Set(MeleeDpsA, CelestriadDebuff.Fire));
        var (_, rolled) = PlayedRight(Kefka, 0, seed, MeleeDpsA, rolls);
        var state = ((UmadP5KefkaState)rolled).Celestriad;
        Vector2 Middle(CelestriadElement element) => state.AllTowers.Where(t => t.Element == element).Aggregate(Vector2.Zero, (sum, t) => sum + Flat(t.Position));
        CelestriadElement Took(int set) => state.SetActiveTowers[set].Select(i => state.AllTowers[i]).MinBy(t => Vector2.Distance(Flat(t.Position), PlayedRight(Kefka, 0, seed, MeleeDpsA, rolls).Pull.At(MeleeDpsA, new[] { 15f, 21f, 27f }[set]).At))!.Element;
        var wrong = WrongPull.Play(Kefka, 0, seed, MeleeDpsA, 10.5f, 15f, _ => Vector2.Zero, rolls);
        Assert.That(wrong?.Fix.Why, Does.Contain("Start from the fire towers and go clockwise"));
        Assert.That(IsClockwise(Middle(CelestriadElement.Fire), Middle(Took(0))), Is.True, "the first");
        Assert.That(IsClockwise(Middle(Took(0)), Middle(Took(1))), Is.True, "the second");
        Assert.That(Took(2), Is.EqualTo(CelestriadElement.Fire));
    }

    [Test]
    public void TheFireComesFromTheSideInTheTipAndLeavesTheGapItNames([Range(0, 5)] int fire)
    {
        var bursts = 7.58f + 2.5f * fire;
        var gaps = new List<Vector2>();
        foreach (var seed in Enumerable.Range(1, 12))
        {
            var (pull, _) = PlayedRight(Kefka, 0, seed, MeleeDpsA, AtExaflares);
            var (all, rolls) = TwoLinesOfFire(pull, bursts);
            var passes = all.MinBy(h => Vector2.Distance(h.Centre, pull.At(MeleeDpsA, h.Time).At))!.Time;
            var lived = pull.At(MeleeDpsA, passes).At;
            var line = all.Where(h => MathF.Abs(h.Time - bursts) < 0.2f).Select(h => h.Centre).MinBy(at => at.Length());
            var nearest = line + rolls * -Vector2.Dot(line, rolls);
            if (WrongPull.Play(Kefka, 0, seed, MeleeDpsA, bursts - 0.6f, bursts + 2f, _ => nearest, AtExaflares) is not { } wrong || !wrong.Tip.StartsWith("The arrows from the ")) continue;
            var sides = Sides(wrong.Tip);
            if (MathF.Abs(wrong.Mistake.Time - bursts) > 2.4f) continue;
            ShouldBe(sides[0], -rolls, $"seed {seed}: {wrong.Tip}");
            if (wrong.Tip.Contains("a gap through the middle")) continue;
            Assert.That(Vector2.Dot(sides[1], lived), Is.GreaterThan(1f), $"seed {seed}: {wrong.Tip}");
            Assert.That(all.Any(h => h.Covers(pull.At(MeleeDpsA, h.Time).At)), Is.False, "the party stood in it");
            gaps.Add(sides[1]);
            if (gaps.Any(other => Apart(other, sides[1]) > TheOtherSide)) return;
        }
        Assert.Fail(gaps.Count == 0 ? "nobody was ever told a side" : "the gap was only ever on one side");
    }

    // Other pairs are rolling at the same time, so this one is followed from where it starts.
    private static (List<PullHit> Bursts, Vector2 Rolls) TwoLinesOfFire(Pull pull, float starts)
    {
        const float between = 0.513f, step = 7.071f;
        var fires = pull.HitsOf(ActionId.ExaflareHit).ToList();
        IEnumerable<PullHit> At(float time) => fires.Where(h => MathF.Abs(h.Time - time) < 0.1f);
        List<PullHit> Line(Vector2 from, Vector2 way) => [.. Enumerable.Range(0, 12).SelectMany(i => At(starts + between * i).Where(h => Vector2.Distance(h.Centre, from + way * step * i) < 1f))];
        var corners = new[] { new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) }.Select(Vector2.Normalize);
        var found = corners.Select(way => (Way: way, Lines: At(starts).Where(h => !fires.Any(e => MathF.Abs(h.Time - e.Time - between) < 0.1f && Vector2.Distance(e.Centre, h.Centre - way * step) < 1f)).Select(h => Line(h.Centre, way)).Where(l => l.Count > 4).ToList())).Where(f => f.Lines.Count == 2).ToList();
        Assert.That(found, Has.Count.EqualTo(1), "two lines that start together and roll the same way");
        return ([.. found[0].Lines.SelectMany(l => l)], found[0].Way);
    }

    // -- Reading a tip, and the pull it's about --

    private static readonly string[] Octants = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    private static string After(string text, string cue)
    {
        Assert.That(text, Does.Contain(cue));
        return text[(text.IndexOf(cue, StringComparison.Ordinal) + cue.Length)..];
    }

    // Every place a text names, as the way there from the middle: "between north and northeast" is one, and the middle is no way at all.
    private static List<Vector2> Sides(string text)
    {
        const string Way = "(northeast|northwest|southeast|southwest|north|south|east|west)";
        var sides = new List<Vector2>();
        foreach (Match m in Regex.Matches(text, $@"between {Way}\b[^.]*? and {Way}\b|\b{Way}\b|in the middle"))
            sides.Add(m.Groups[1].Success ? Vector2.Normalize(Toward(m.Groups[1].Value) + Toward(m.Groups[2].Value)) : m.Groups[3].Success ? Toward(m.Groups[3].Value) : Vector2.Zero);
        Assert.That(sides, Is.Not.Empty, $"no side in: {text}");
        return sides;
    }

    private static Vector2 Toward(string octant) => Array.IndexOf(Octants, octant) * MathF.PI / 4f is var turn ? new Vector2(MathF.Sin(turn), -MathF.Cos(turn)) : default;

    private static string Says(string text, string left, string right)
    {
        Assert.That(text.Contains(left), Is.Not.EqualTo(text.Contains(right)), text);
        return text.Contains(left) ? "left" : "right";
    }

    private static void ShouldBe(Vector2 named, Vector2 lives, string tip)
    {
        if (named == Vector2.Zero || lives.Length() < InTheMiddle) Assert.That(named == Vector2.Zero || lives.Length() > 1f, Is.EqualTo(lives.Length() > 1f), tip);
        else Assert.That(Apart(named, lives), Is.LessThan(SameSide), $"{tip} They lived at {lives}.");
    }

    private static float Apart(Vector2 a, Vector2 b) => a == Vector2.Zero || b == Vector2.Zero ? 0f : MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f)) * 180f / MathF.PI;
    private static bool OnTheRight(Vector2 at, Vector2 facing) => Vector2.Dot(at, AQuarterOn(facing)) > 0f;
    private static bool IsClockwise(Vector2 from, Vector2 to) => OnTheRight(to, facing: from);
    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    private static void BothComeUp(string one, string other, Func<int, (string Named, Vector2 At, string True)?> play, int seeds = 12)
    {
        var came = new HashSet<string>();
        foreach (var seed in Enumerable.Range(1, seeds))
        {
            if (play(seed) is not { } seen) continue;
            var named = seen.Named == "left" ? one : seen.Named == "right" ? other : seen.Named;
            Assert.That(named, Is.EqualTo(seen.True), $"seed {seed}, at {seen.At}");
            if (came.Add(named) && came.Count == 2) return;
        }
        Assert.Fail(came.Count == 0 ? "no tip said either" : $"only {came.Single()} ever came up");
    }

    private static readonly Dictionary<(Type, int, int, PartyRole, Delegate?), (Pull, object)> played = [];

    private static (Pull Pull, object State) PlayedRight(Type scenario, int strat, int seed, PartyRole player, Action<object>? rolls = null, Action<ScenarioProbe>? watch = null)
    {
        if (watch is null && played.TryGetValue((scenario, strat, seed, player, rolls), out var known)) return known;
        (Pull?, object?) seen = default;
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player, WriteArtifactsOnFailure = false, Overrides = rolls,
            Probe = p =>
            {
                seen = (seen.Item1 ?? p.World.SimEvents.Recorder?.Pull, seen.Item2 ?? ((dynamic)p.Game.ActiveScenario!).LastState);
                watch?.Invoke(p);
            },
        });
        Assert.That(run.Deaths, Is.Empty, "somebody died with everyone playing the strat");
        var right = (seen.Item1!, seen.Item2!);
        if (rolls is null || rolls.Method.IsStatic && rolls.Target is null) played[(scenario, strat, seed, player, rolls)] = right;
        return right;
    }
}
