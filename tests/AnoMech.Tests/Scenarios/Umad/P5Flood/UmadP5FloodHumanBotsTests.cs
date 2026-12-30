using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Tests.WalkedPull;

namespace AnoMech.Tests;

// The bots gather, turn and stand as loosely as real players do, each at a moment of their own. The expected places
// and moments are medians over real pulls.
public class UmadP5FloodHumanBotsTests
{
    private const float FirstWave = 7.15f, SecondWave = 8.17f, ThirdWave = 9.19f, FourthWave = 10.21f;
    private const float BothLinesShown = 2.12f;

    private static readonly Dictionary<int, WalkedPull> walked = [];

    // Every line, direction and lead, eight times each.
    private static IEnumerable<int> Pulls => Enumerable.Range(0, 64);

    private static void Pin(UmadP5FloodStateOverrides pins, int pull)
    {
        pins.LineNeSw = (pull & 1) == 0 ? FloodDirection.Forward : FloodDirection.Reversed;
        pins.LineNwSe = (pull & 2) == 0 ? FloodDirection.Forward : FloodDirection.Reversed;
        pins.NeSwFirst = (pull & 4) == 0;
    }

    private static WalkedPull Play(int pull, Action<ScenarioProbe>? people = null, float? stopAt = null, int seed = -1)
        => WalkedPull.Play(typeof(UmadP5KefkaScenario), 0, seed < 0 ? 300 + pull : seed, KefkaPart.Flood(o => Pin(o, pull)), stopAt, (PartyRole)(pull / 8 % 8), people);

    private static WalkedPull Walk(int pull)
    {
        if (walked.TryGetValue(pull, out var known)) return known;
        var walk = Play(pull);
        Assert.That(walk.Run.Passed, Is.True, $"pull {pull}: {walk.Run}");
        return walked[pull] = walk;
    }

    private static List<float> OverEveryone(Func<WalkedPull, PartyRole, float> measure)
        => Pulls.SelectMany(p => PerRole.All.Select(r => measure(Walk(p), r))).ToList();

    [TestCase(FirstWave, 3.5f, 0.6f)]
    [TestCase(FourthWave, 3.7f, 1.1f)]
    public void ThePartyStandsAsFarOutAndAsLooselyAsPeopleDo(float time, float fromTheMiddle, float apart)
    {
        Assert.That(Median(Pulls.Select(p => Walk(p).PartyAt(time - 0.05f).Length())), Is.EqualTo(fromTheMiddle).Within(0.4f));
        Assert.That(Median(OverEveryone((w, r) => w.FromTheParty(r, time - 0.05f))), Is.EqualTo(apart).Within(0.3f));
    }

    [Test]
    public void EachTurnsAtAMomentOfTheirOwnAroundTheSecondWave()
    {
        var leaves = OverEveryone((w, r) => w.LeavesAfter(r, FirstWave + 0.2f));
        Assert.That(leaves, Has.All.InRange(FirstWave + 0.4f, SecondWave + 0.4f));
        Assert.That(Median(leaves), Is.EqualTo(8.05f).Within(0.2f));
        Assert.That(Pulls.Average(p => PerRole.All.Max(r => Walk(p).LeavesAfter(r, FirstWave + 0.2f)) - PerRole.All.Min(r => Walk(p).LeavesAfter(r, FirstWave + 0.2f))), Is.InRange(0.2f, 0.6f), "first to last in a party");
    }

    [Test]
    public void NoBotKnowsWhereToStandBeforeBothLinesShow()
    {
        var pulls = Enumerable.Range(0, 8).Select(p => Play(p, stopAt: 3.5f, seed: 77)).ToList();
        Assert.That(pulls.Select(p => p.FarthestFrom(pulls[0], BothLinesShown + 0.4f)), Has.All.LessThan(0.01f));
        Assert.That(pulls.Skip(1).Max(p => p.FarthestFrom(pulls[0], 3.4f)), Is.GreaterThan(1f), "but they do go once they show");
    }

    // Straight from the first quarter to where the third wave spares them.
    [TestCase(FirstWave + 0.1f, TestName = "Turning right after the first wave is fine")]
    [TestCase(SecondWave + 0.1f, TestName = "Turning right after the second wave is fine")]
    public void TurningAnyTimeBetweenTheFirstAndTheThirdWaveIsFine(float leaves)
    {
        foreach (var pull in Enumerable.Range(0, 8))
        {
            var usual = Walk(pull);
            foreach (var role in PerRole.All)
            {
                var (from, to) = (usual.PartyAt(FirstWave - 0.05f), usual.PartyAt(ThirdWave - 0.05f));
                var run = Play(pull, p =>
                {
                    if (p.Time is < FirstWave - 0.3f or > ThirdWave || p.Member(role) is not { } member) return;
                    var walkedYalms = MathF.Min(6f * MathF.Max(p.Time - leaves, 0f), Vector3.Distance(from, to));
                    member.StopMoving();
                    member.SetPosition(from + Vector3.Normalize(to - from) * walkedYalms);
                });
                Assert.That(run.Run.Passed, Is.True, $"{role}, pull {pull}: {run.Run}");
            }
        }
    }
}
