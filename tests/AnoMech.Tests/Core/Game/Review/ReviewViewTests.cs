using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The replay window's own sentences, as each seat reads them.
public class ReviewViewTests
{
    private static PullDeath Death(PartyRole role, float time) => new(time, role, "", null, null);

    private static readonly Mistake MeleesMistake = new(5f, 1, [MeleeDpsA], $"{Voice.You(MeleeDpsA)} moved.", "",
        [new Fix(MeleeDpsA, $"Stay with {Voice.You(MainTank)}.", "It's a stack.", default)]) { Deaths = [Death(MeleeDpsA, 5.4f)] };

    private static PullReview Review(params Mistake[] mistakes) => new()
    {
        Scenario = "", Strat = "", Length = 12f,
        Seats = PerRole.All.Select(r => new PullSeat(r, null)).ToArray(),
        Steps = new[] { ("A", 1f), ("B", 5f), ("C", 9f), ("D", 20f) }.Select(s => new ReviewStep(s.Item1, s.Item2, "", Enumerable.Repeat("", 8).ToArray())).ToArray(),
        Facts = Enumerable.Range(0, 8).Select(_ => Array.Empty<ReviewFact>()).ToArray(),
        Mistakes = mistakes, Deaths = mistakes.SelectMany(m => m.Deaths).ToArray(),
        Track = EveryoneOnTheirSpot((0f, Alive: true)),
    };

    private static PullTrack EveryoneOnTheirSpot(params (float Time, bool Alive)[] frames)
        => new(Convert.ToBase64String(frames.SelectMany(f => Enumerable.Range(0, 80).Select(i => (byte)(i % 10 == 9 && f.Alive ? 1 : 0))).ToArray()),
            Convert.ToBase64String(frames.SelectMany(f => BitConverter.GetBytes(f.Time)).ToArray()));

    [Test]
    public void TheSmallLineSaysWhetherThePullWiped()
    {
        Assert.That(new ReviewView(Review(MeleesMistake), MainTank).Line, Is.EqualTo("You wiped."));
        Assert.That(new ReviewView(Review(MeleesMistake) with { GodMode = true }, MainTank).Line, Is.EqualTo("1 mistake."));
        Assert.That(new ReviewView(Review(MeleesMistake, MeleesMistake) with { Deaths = [] }, MainTank).Line, Is.EqualTo("2 mistakes."));
    }

    [Test]
    public void DeathsAreGroupedByTimeAndToldFromYourSeat()
    {
        var wipe = MeleesMistake with { Deaths = [Death(MeleeDpsA, 5.4f), Death(MainTank, 5.4f), .. PerRole.All.Where(r => r is not (MeleeDpsA or MainTank)).Select(r => Death(r, 9.13f))] };
        Assert.That(new ReviewView(Review(wipe), MainTank).WhoDied(wipe), Is.EqualTo("Died: Melee 1 and you at 5.4s. Everyone else at 9.1s.").Or.EqualTo("Died: you and Melee 1 at 5.4s. Everyone else at 9.1s."));
        Assert.That(new ReviewView(Review(wipe) with { GodMode = true }, CasterDps).WhoDied(wipe), Does.StartWith("Would have died: "));
        var all = MeleesMistake with { Deaths = PerRole.All.Select(r => Death(r, 5.4f)).ToArray() };
        Assert.That(new ReviewView(Review(all), MainTank).WhoDied(all), Is.EqualTo("Died: Everyone at 5.4s."));
        var again = all with { Deaths = [.. all.Deaths, .. PerRole.All.Select(r => Death(r, 8.2f))] };
        Assert.That(new ReviewView(Review(again) with { GodMode = true }, MainTank).WhoDied(again), Is.EqualTo("Would have died: Everyone at 5.4s and 8.2s."));
        Assert.That(new ReviewView(Review(), MainTank).WhoDied(MeleesMistake with { Deaths = [] }), Is.Null);
    }

    [Test]
    public void EachStepIsMarkedByHowItWent()
    {
        var late = MeleesMistake with { Deaths = [Death(MeleeDpsA, 9.5f)] };
        var view = new ReviewView(Review(late), MainTank);
        Assert.That(Enumerable.Range(0, 4).Select(view.MarkOf), Is.EqualTo(new[] { StepMark.Fine, StepMark.Mistake, StepMark.Deaths, StepMark.NotReached }));
    }

    [Test]
    public void AStepAfterEveryoneDiedWasNeverReached()
    {
        var view = new ReviewView(Review(MeleesMistake) with { Track = EveryoneOnTheirSpot((0f, Alive: true), (7f, Alive: false)) }, MainTank);
        Assert.That(Enumerable.Range(0, 4).Select(view.MarkOf), Is.EqualTo(new[] { StepMark.Fine, StepMark.Mistake, StepMark.NotReached, StepMark.NotReached }));
    }

    [Test]
    public void TheMapHasTheFloorOfItsOwnMoment()
    {
        var (first, round, square) = (new ReviewFloor(0f, 20f, 15f), new ReviewFloor(100f, 0f, 0f), new ReviewFloor(200f, 10f, 10f));
        var review = Review() with { Floors = [first, round, square] };
        Assert.That(new[] { -3f, 0f, 99f, 100f, 150f, 200f, 900f }.Select(review.FloorAt), Is.EqualTo(new[] { first, first, first, null, null, square, square }));
        Assert.That(Review().FloorAt(5f), Is.Null);
    }

    [Test]
    public void WhoeverSlippedReadsWhatToDoAndEveryoneElseReadsWhoseItWas()
    {
        var theirs = new ReviewView(Review(MeleesMistake), MeleeDpsA).Instead(MeleesMistake);
        Assert.That(theirs.Select(i => (i.Title, i.Instead, i.Why)), Is.EqualTo(new[] { ("What to do instead", "Stay with the Main Tank.", "It's a stack.") }));

        var mine = new ReviewView(Review(MeleesMistake), MainTank).Instead(MeleesMistake);
        Assert.That(mine.Select(i => i.Title), Is.EqualTo(new[] { "What to do instead", "What Melee 1 should have done" }));
        Assert.That(mine[0].Instead, Is.EqualTo("Nothing. You were where you belonged."));
    }

    // What the window underlines, each with what hovering it says.
    private static string[] Explained(string text, params ReviewName[] names)
        => new ReviewView(Review() with { Names = names }, MainTank).Parts(text).Where(p => p.Name is not null).Select(p => $"{p.Text}: {p.Name!.Meaning}").ToArray();

    private static readonly ReviewName Stone = new("Frigid Stone", "A spread marker.", []), Puddle = new("ice puddle", "Slippery.", ["puddle"]), Return = new("Return", "Pulls you back.", []);

    [Test]
    public void AFightsOwnNamesAreExplainedWhereverTheyStand()
    {
        Assert.That(Explained("You had a Frigid Stone. Frigid Stones hit your puddle.", Stone, Puddle),
            Is.EqualTo(new[] { "Frigid Stone: A spread marker.", "Frigid Stones: A spread marker.", "puddle: Slippery." }));
        Assert.That(Explained("Ice puddles stay.", Puddle), Is.EqualTo(new[] { "Ice puddles: Slippery." }), "at the start of a sentence, and the longer name wins");
        Assert.That(Explained("When you return, puddled ground is safe.", Puddle, Return), Is.Empty, "other words that only look like one");
    }

    [Test]
    public void ExplainingNamesNeverChangesTheText()
    {
        const string text = "Ice puddle, puddles and Frigid Stone";
        var parts = new ReviewView(Review() with { Names = [Stone, Puddle] }, MainTank).Parts(text);
        Assert.That(string.Concat(parts.Select(p => p.Text)), Is.EqualTo(text));
        Assert.That(new ReviewView(Review(), MainTank).Parts(text).Single().Text, Is.EqualTo(text), "a mechanic with no names of its own");
    }
}
