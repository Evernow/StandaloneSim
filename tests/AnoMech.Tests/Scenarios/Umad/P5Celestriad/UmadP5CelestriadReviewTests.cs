using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// Whichever set of towers somebody gets wrong, the replay window has to say whether it was the wrong element, the wrong
// one of two, the wrong half, or not being there at all.
public class UmadP5CelestriadReviewTests
{
    private const PartyRole Player = PartyRole.MeleeDpsA;
    private static readonly float[] TowersAt = [15.06f, 21.11f, 27.10f];
    private static readonly string[] Nth = ["first", "second", "third"];

    private sealed record Rolled(UmadP5CelestriadState State, Vector2[] Stood)
    {
        public IReadOnlyList<CelestriadTower> Lit(int set) => State.SetActiveTowers[set].Select(i => State.AllTowers[i]).ToList();
        public CelestriadTower Own(int set) => Lit(set).MinBy(t => Vector2.Distance(Middle(t), Stood[set]))!;
    }

    private static Vector2 Middle(CelestriadTower tower) => new(tower.Position.X, tower.Position.Z);

    private static readonly Dictionary<int, Rolled> rolls = [];

    private static Rolled Roll(int seed)
    {
        if (rolls.TryGetValue(seed, out var known)) return known;
        UmadP5CelestriadState? state = null;
        var stood = new Vector2[TowersAt.Length];
        ScenarioRun.Execute(typeof(UmadP5KefkaScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = Player, WriteArtifactsOnFailure = false, Overrides = KefkaPart.Celestriad(),
            Probe = p =>
            {
                state ??= KefkaPart.Rolled(p)?.Celestriad;
                for (var set = 0; set < TowersAt.Length; set++)
                    if (p.Crossed(TowersAt[set] - 0.1f)) stood[set] = new Vector2(p.Member(Player)!.Position.X, p.Member(Player)!.Position.Z);
            },
        });
        return rolls[seed] = new Rolled(state!, stood);
    }

    private static WrongPull? Goes(int seed, int set, Vector2 to, float early = 4.5f, float after = 0.6f)
        => WrongPull.Play(typeof(UmadP5KefkaScenario), 0, seed, Player, TowersAt[set] - early, TowersAt[set] + after, _ => to, KefkaPart.Celestriad());

    [Test]
    public void AnotherElementsTowerIsNamedWithTheirOwn([Range(0, 2)] int set, [Values(1, 2, 3)] int seed)
    {
        var roll = Roll(seed);
        var (own, other) = (roll.Own(set), roll.Lit(set).First(t => t.Element != roll.Own(set).Element));
        var wrong = Goes(seed, set, Middle(other) * 0.85f);
        Assert.That(wrong, Is.Not.Null, "nobody died");
        Assert.That(wrong!.Mistake.By, Is.EqualTo(new[] { Player }));
        Assert.That(wrong.Told, Does.StartWith("You took "));
        Assert.That(wrong.Tip, Does.Contain($"the {Nth[set]} towers").And.Contain($"the {Name(own.Element)} tower"));
        Assert.That(Vector2.Distance(wrong.Fix.Pictures[^1].At.At, Middle(own)), Is.LessThan(4f), "the picture shows another tower");
    }

    [Test]
    public void TheOtherOfTwoTowersIsCalledThat()
    {
        var found = 0;
        foreach (var seed in Enumerable.Range(1, 6))
            for (var set = 0; set < TowersAt.Length; set++)
            {
                var roll = Roll(seed);
                if (roll.Lit(set).FirstOrDefault(t => t != roll.Own(set) && t.Element == roll.Own(set).Element) is not { } twin) continue;
                if (Goes(seed, set, Middle(twin) * 0.85f) is not { } wrong) continue;
                found++;
                Assert.That(wrong.Told, Does.StartWith($"You took the other lit {Name(twin.Element)} tower"), $"seed {seed}, set {set}");
            }
        Assert.That(found, Is.GreaterThan(0), "nobody ever died of it");
    }

    [Test]
    public void WaitingInTheMiddleIsNotBeingInTheTower([Range(0, 2)] int set, [Values(1, 2, 3)] int seed)
    {
        var wrong = Goes(seed, set, Vector2.Zero, after: -0.05f);
        Assert.That(wrong, Is.Not.Null, "nobody died");
        Assert.That(wrong!.Mistake.By, Is.EqualTo(new[] { Player }));
        Assert.That(wrong.Tip, Does.Contain($"the {Nth[set]} towers light up").Or.Contain($"For the {Nth[set]} towers"));
    }

    [Test]
    public void TheWrongHalfIsNamedByItsColor([Values(0, 2)] int set, [Values(1, 2, 3, 4)] int seed)
    {
        var roll = Roll(seed);
        var earth = roll.State.AeroVariant[set] == CatastrophicChoice.Earth;
        var tower = Middle(roll.Own(set));
        var wrong = Goes(seed, set, tower + Vector2.Normalize(tower) * (earth ? -2.6f : 2.6f));
        Assert.That(wrong?.Told, Does.StartWith(earth ? "You were on the inner half of the tower for a brown" : "You were on the outer half of the tower for a green"));
        Assert.That(wrong!.Tip, Does.StartWith(earth ? "It was brown" : "It was green"));
    }

    private static string Name(CelestriadElement element) => element == CelestriadElement.Fire ? "fire" : element == CelestriadElement.Ice ? "ice" : "lightning";
}
