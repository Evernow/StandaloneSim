using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Tests.WalkedPull;

namespace AnoMech.Tests;

// The bots move from lane to lane as a loose group, run out along the last lane and fan out for the spread, when and
// where real players do. The expected places and moments are medians over real pulls.
public class UmadP5ExaflaresHumanBotsTests
{
    private const float SpreadHits = 25.09f;
    private static readonly PartyRole[] Near = [PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB];
    private static readonly PartyRole[] Far = [PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    private static readonly Dictionary<int, WalkedPull> walked = [];

    // Every order of the left wall against every order of the right.
    private static IEnumerable<int> Pulls => Enumerable.Range(0, 36);

    private static void Pin(UmadP5ExaflaresStateOverrides pins, int pull)
    {
        (pins.LeftOrder, pins.RightOrder) = ((ExaFlareOrder)(pull % 6 + 1), (ExaFlareOrder)(pull / 6 % 6 + 1));
    }

    private static WalkedPull Play(int pull, Action<ScenarioProbe>? people = null)
        => WalkedPull.Play(typeof(UmadP5KefkaScenario), 0, 1500 + pull, KefkaPart.Exaflares(o => Pin(o, pull)), null, (PartyRole)(pull % 8), people);

    private static WalkedPull Walk(int pull)
    {
        if (walked.TryGetValue(pull, out var known)) return known;
        var walk = Play(pull);
        Assert.That(walk.Run.Passed, Is.True, $"pull {pull}: {walk.Run}");
        return walked[pull] = walk;
    }

    private static List<float> Over(IEnumerable<PartyRole> seats, Func<WalkedPull, PartyRole, float> measure)
        => Pulls.SelectMany(p => seats.Select(r => measure(Walk(p), r))).ToList();

    private static float NearestOther(WalkedPull walk, PartyRole role, float time)
        => PerRole.All.Where(o => o != role).Min(o => Vector3.Distance(walk.At(o, time), walk.At(role, time)));

    [TestCase(10f, 2.0f, 1.6f)]
    [TestCase(15f, 2.0f, 1.6f)]
    [TestCase(20f, 2.2f, 1.8f)]
    public void ThePartyKeepsTogetherLooselyThroughTheLanes(float time, float fromTheMiddle, float nearestOther)
    {
        Assert.That(Median(Over(PerRole.All, (w, r) => w.FromTheParty(r, time))), Is.EqualTo(fromTheMiddle).Within(0.8f));
        Assert.That(Median(Over(PerRole.All, (w, r) => NearestOther(w, r, time))), Is.EqualTo(nearestOther).Within(0.7f));
    }

    [Test]
    public void TanksAndMeleeSpreadAroundTheBossAndTheOthersByTheWall()
    {
        Assert.That(Median(Over(Near, (w, r) => w.At(r, SpreadHits - 0.05f).Length())), Is.EqualTo(9f).Within(0.8f));
        Assert.That(Median(Over(Far, (w, r) => w.At(r, SpreadHits - 0.05f).Length())), Is.EqualTo(17.2f).Within(0.8f));
        var apart = Over(PerRole.All, (w, r) => NearestOther(w, r, SpreadHits - 0.05f));
        Assert.That(apart.Min(), Is.GreaterThan(5.5f));
        Assert.That(Median(apart), Is.EqualTo(9.6f).Within(1.2f));
    }

    [TestCase(22f, 7.6f, 8.7f)]
    [TestCase(23f, 4.6f, 5.4f)]
    [TestCase(24f, 1.9f, 1.7f)]
    public void EachRunsOutForTheSpreadAtAMomentOfTheirOwn(float time, float nearStillHaveToGo, float farStillHaveToGo)
    {
        float ToGo(WalkedPull w, PartyRole r) => Vector3.Distance(w.At(r, time), w.At(r, SpreadHits - 0.05f));
        Assert.That(Median(Over(Near, ToGo)), Is.EqualTo(nearStillHaveToGo).Within(1.8f));
        Assert.That(Median(Over(Far, ToGo)), Is.EqualTo(farStillHaveToGo).Within(1.8f));
    }

    // In these, few of someone's places can be reached in time, and those are all near one another.
    [Test]
    public void EveryoneRunsToAPlaceOfTheirOwn([Values(65, 1010, 1980, 2771)] int pull)
    {
        var walk = Play(pull);
        Assert.That(PerRole.All.Min(r => NearestOther(walk, r, SpreadHits - 0.7f)), Is.GreaterThan(4.5f));
    }

    // Each wave shows 4.58s before its first tile.
    [TestCase(3.0f, ExaFlareOrder.Line14_25_36, ExaFlareOrder.Line25_14_36, true)]
    [TestCase(5.5f, ExaFlareOrder.Line14_25_36, ExaFlareOrder.Line25_14_36, false)]
    [TestCase(8.0f, ExaFlareOrder.Line14_25_36, ExaFlareOrder.Line14_36_25, true)]
    [TestCase(10.5f, ExaFlareOrder.Line14_25_36, ExaFlareOrder.Line14_36_25, false)]
    public void NoBotKnowsAWaveBeforeItsArrowsShow(float shows, ExaFlareOrder one, ExaFlareOrder other, bool left)
    {
        foreach (var seed in Enumerable.Range(60, 8))
        {
            WalkedPull With(ExaFlareOrder order) => WalkedPull.Play(typeof(UmadP5KefkaScenario), 0, seed, KefkaPart.Exaflares(pins =>
            {
                (pins.LeftOrder, pins.RightOrder) = left ? (order, ExaFlareOrder.Line25_14_36) : (ExaFlareOrder.Line25_14_36, order);
            }), shows + 5f);
            var (a, b) = (With(one), With(other));
            Assert.That(a.FarthestFrom(b, shows + 0.4f), Is.LessThan(0.01f), $"seed {seed}");
            Assert.That(a.FarthestFrom(b, shows + 4.9f), Is.GreaterThan(3f), $"seed {seed}: but they do go once it shows");
        }
    }

    // Whoever stands where a bot was going has the place, and the bot finds another while there is time to run to one.
    [Test]
    public void ABotFindsAnotherPlaceWhenAPersonTakesTheirs([Values] PartyRole person)
    {
        foreach (var pull in Enumerable.Range(0, 7))
        {
            var usual = Walk(pull);
            var bot = PerRole.All.Where(r => r != person).ElementAt(pull);
            Vector3? at = null;
            var took = Play(pull, p =>
            {
                if (p.Time < 21.5f || p.Member(person) is not { } member) return;
                var place = usual.At(bot, SpreadHits - 0.05f);
                var here = at ?? member.Position;
                at = here + (Vector3.Distance(here, place) < 0.12f ? place - here : Vector3.Normalize(place - here) * 0.1f);
                member.StopMoving();
                member.SetPosition(at.Value);
            });
            if (Vector3.Distance(took.At(person, SpreadHits - 1.6f), usual.At(bot, SpreadHits - 0.05f)) > 0.5f) continue;
            Assert.That(took.Run.Passed, Is.True, $"{person} on {bot}'s place, pull {pull}: {took.Run}");
        }
    }
}
