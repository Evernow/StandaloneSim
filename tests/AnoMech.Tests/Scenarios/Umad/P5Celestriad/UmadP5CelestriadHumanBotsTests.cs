using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Tests.WalkedPull;

namespace AnoMech.Tests;

// The bots wait for the towers to light, then go, stop short of the middle of theirs and only step out for Earth,
// when real players do. The expected places and moments are medians over real pulls.
public class UmadP5CelestriadHumanBotsTests
{
    private static readonly float[] Lit = [9.05f, 15.06f, 21.01f], GoOff = [15.06f, 21.11f, 27.10f];
    private static readonly float[] ChoiceBegins = [10.11f, float.NaN, 22.26f];

    private static readonly Dictionary<int, (WalkedPull Walk, UmadP5CelestriadState State)> walked = [];

    private static IEnumerable<int> Pulls => Enumerable.Range(0, 48);

    private static WalkedPull Play(int pull, Action<UmadP5CelestriadStateOverrides>? pins = null, Action<ScenarioProbe>? people = null, float? stopAt = null)
        => WalkedPull.Play(typeof(UmadP5KefkaScenario), 0, 900 + pull, KefkaPart.Celestriad(pins), stopAt, null, people);

    private static (WalkedPull Walk, UmadP5CelestriadState State) Walk(int pull)
    {
        if (walked.TryGetValue(pull, out var known)) return known;
        UmadP5CelestriadState? state = null;
        var walk = Play(pull, people: p => state ??= KefkaPart.Rolled(p)?.Celestriad);
        Assert.That(walk.Run.Passed, Is.True, $"pull {pull}: {walk.Run}");
        return walked[pull] = (walk, state!);
    }

    private static Vector3 TowerTakenBy(PartyRole role, int pull, int set)
        => Walk(pull).State.SetActiveTowers[set].Select(t => Walk(pull).State.AllTowers[t].Position).MinBy(t => Vector3.Distance(t, Walk(pull).Walk.At(role, GoOff[set] - 0.1f)));

    // Yalms past the tower's middle, seen from the boss.
    private static float Past(PartyRole role, int pull, int set, float time)
    {
        var tower = TowerTakenBy(role, pull, set);
        return Vector3.Dot(Walk(pull).Walk.At(role, time) - tower, Vector3.Normalize(tower));
    }

    private static List<float> OverEveryone(Func<PartyRole, int, float> measure, Func<int, bool>? pulls = null)
        => Pulls.Where(pulls ?? (_ => true)).SelectMany(p => PerRole.All.Select(r => measure(r, p))).ToList();

    [TestCase(0, 9.9f)]
    [TestCase(1, 16.9f)]
    [TestCase(2, 23.2f)]
    public void EachGoesAMomentAfterTheTowersLight(int set, float median)
    {
        var leaves = OverEveryone((r, p) => Walk(p).Walk.LeavesAfter(r, Lit[set] + 0.2f));
        Assert.That(leaves.Min(), Is.GreaterThan(Lit[set] + 0.4f), "too soon to have seen it");
        Assert.That(Median(leaves), Is.EqualTo(median).Within(0.6f));
        Assert.That(Pulls.Average(p => PerRole.All.Max(r => Walk(p).Walk.LeavesAfter(r, Lit[set] + 0.2f)) - PerRole.All.Min(r => Walk(p).Walk.LeavesAfter(r, Lit[set] + 0.2f))), Is.GreaterThan(0.6f), "first to last in a party");
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void TheyStopShortOfTheTowersMiddleUnlessItsEarth(int set)
    {
        bool Earth(int pull) => Walk(pull).State.AeroVariant[set] == CatastrophicChoice.Earth;
        var hit = GoOff[set] - 0.2f;
        Assert.That(Median(OverEveryone((r, p) => Past(r, p, set, hit), p => !Earth(p))), Is.EqualTo(-1.8f).Within(0.3f));
        if (set != 1) Assert.That(Median(OverEveryone((r, p) => Past(r, p, set, hit), Earth)), Is.EqualTo(1.8f).Within(0.3f));
    }

    [Test]
    public void PartnersStandBesideEachOther()
        => Assert.That(Median(Pulls.SelectMany(p => Enumerable.Range(0, 3).SelectMany(set => PerRole.All.Select(r =>
            PerRole.All.Where(o => o != r && TowerTakenBy(o, p, set) == TowerTakenBy(r, p, set)).Min(o => Vector3.Distance(Walk(p).Walk.At(r, GoOff[set] - 0.2f), Walk(p).Walk.At(o, GoOff[set] - 0.2f))))))), Is.EqualTo(0.5f).Within(0.25f));

    // The same pull with something else to come looks the same until it shows.
    [Test]
    public void NoBotKnowsTheTowersOrTheChoiceBeforeTheyShow()
    {
        foreach (var pull in Enumerable.Range(0, 6))
        {
            WalkedPull With(float until, Action<UmadP5CelestriadStateOverrides> change) => Play(pull, pins =>
            {
                (pins.DoubleOrder, pins.SectorOrder, pins.FixedLitTowers) = (CelestriadElementOrder.FireIceLightning, CelestriadElementOrder.FireLightningIce, true);
                (pins.Set1, pins.Set3) = (CatastrophicVariantOverride.Aero, CatastrophicVariantOverride.Aero);
                change(pins);
            }, stopAt: until + 0.5f);
            void SameUntil(float shows, Action<UmadP5CelestriadStateOverrides> change, string what)
                => Assert.That(With(shows, change).FarthestFrom(With(shows, _ => { }), shows + 0.4f), Is.LessThan(0.01f), what);

            SameUntil(Lit[0], pins => pins.DoubleOrder = CelestriadElementOrder.IceFireLightning, "which element doubles first");
            SameUntil(ChoiceBegins[0], pins => pins.Set1 = CatastrophicVariantOverride.Earth, "the first choice");
            SameUntil(Lit[1], pins => pins.DoubleOrder = CelestriadElementOrder.FireLightningIce, "which element doubles second");
            SameUntil(ChoiceBegins[2], pins => pins.Set3 = CatastrophicVariantOverride.Earth, "the last choice");
        }
    }
}
