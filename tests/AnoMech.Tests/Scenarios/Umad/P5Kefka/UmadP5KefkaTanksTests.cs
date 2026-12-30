using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;
using static AnoMech.Tests.KefkaPart;

namespace AnoMech.Tests;

// The tanks trade Kefka in each Maddening Orchestra: whoever he isn't on gets Surprise Holy, provokes, and takes that
// and the next two swings alone behind an invulnerability.
public class UmadP5KefkaTanksTests
{
    private const float MarksAt = 8.01f, MarksGoOffAt = 14.11f;
    private const uint HallowedGround = 30;

    private static readonly UmadP5Part[] Orchestras = [UmadP5Part.OrchestraOne, UmadP5Part.OrchestraTwo];
    private static readonly PartyRole[] Tanks = [MainTank, OffTank];
    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    private static PartyRole Taker(UmadP5Part orchestra) => orchestra == UmadP5Part.OrchestraOne ? OffTank : MainTank;
    private static PartyRole Giver(UmadP5Part orchestra) => orchestra == UmadP5Part.OrchestraOne ? MainTank : OffTank;
    private static float[] Swings(UmadP5Part orchestra) => orchestra == UmadP5Part.OrchestraOne ? UmadP5KefkaScenario.SwingsAfterTheFirstOrchestra : UmadP5KefkaScenario.SwingsAfterTheSecondOrchestra;

    private static Action<ScenarioProbe> Provokes(PartyRole role, float runTime) => p =>
    {
        if (p.Crossed(runTime) && p.Member(role) is { } tank) Astray.Provoke(p, tank);
    };

    private static Action<ScenarioProbe> TurnsInvulnerable(PartyRole role, float runTime) => p =>
    {
        if (p.Crossed(runTime) && p.Member(role) is { } tank) JobActions.ApplyEffects(tank, HallowedGround, (ulong)tank.GameObjectId, Random.Shared);
    };

    [Test]
    public void TheTanksTradeKefkaInBothOrchestras([ValueSource(nameof(Strats))] int strat, [Range(1, 4)] int seed)
    {
        var pull = KefkaPull.Play(strat, seed, UmadP5Part.WholePhase);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var changes = pull.Looks.Zip(pull.Looks.Skip(1)).Where(l => l.First.On is not null && l.First.On != l.Second.On && !l.Second.Dead).Select(l => (l.Second.Time, l.Second.On)).ToList();
        Assert.That(changes.Select(c => c.On), Is.EqualTo(new PartyRole?[] { OffTank, MainTank }), string.Join(", ", changes));
        for (var i = 0; i < Orchestras.Length; i++)
            Assert.That(changes[i].Time - StartOf(Orchestras[i]), Is.InRange(MarksAt, MarksGoOffAt - 0.5f));
    }

    [Test]
    public void TheTakerIsAloneWithTheSurpriseHolyAndTheTwoSwingsAfterIt([ValueSource(nameof(Orchestras))] UmadP5Part orchestra, [ValueSource(nameof(Strats))] int strat, [Range(1, 3)] int seed)
    {
        var pull = KefkaPull.Play(strat, seed, orchestra);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var (taker, giver) = (Taker(orchestra), Giver(orchestra));
        PartyRole[] HitAt(uint action, float time) => pull.HitsOf(action).Single(h => MathF.Abs(h.Time - time) < 0.3f).Hit.Hits.ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(HitAt(ActionId.ChaoticHoly, StartOf(orchestra) + MarksGoOffAt), Is.EqualTo(new[] { taker }));
            Assert.That(HitAt(ActionId.FlareDiffusion, StartOf(orchestra) + MarksGoOffAt), Is.SubsetOf(Tanks).And.Contains(giver));
            foreach (var swing in Swings(orchestra).Take(2)) Assert.That(HitAt(ActionId.FellForcesTanks, swing), Is.EqualTo(new[] { taker }), $"at {swing}");
            foreach (var swing in Swings(orchestra).Skip(2)) Assert.That(HitAt(ActionId.FellForcesTanks, swing), Is.EquivalentTo(Tanks), $"at {swing}");
        });
    }

    [Test]
    public void NoTwoPullsHaveTheProvokeAtTheSameMoment()
    {
        var at = Enumerable.Range(1, 12).Select(seed => KefkaPull.Play(0, seed, UmadP5Part.OrchestraOne, stopAt: StartOf(UmadP5Part.OrchestraOne) + 14f).Looks.First(l => l.On == OffTank).Time).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(at.Distinct().Count(), Is.GreaterThan(10));
            Assert.That(at.Max() - at.Min(), Is.GreaterThan(1f), string.Join(", ", at));
        });
    }

    [Test]
    public void ATankWhoNeverProvokesGetsTheOtherOneKilled([ValueSource(nameof(Orchestras))] UmadP5Part orchestra)
    {
        var (taker, giver) = (Taker(orchestra), Giver(orchestra));
        var pull = KefkaPull.Play(0, 1, orchestra, person: taker, does: KefkaPull.Walks(taker));
        Assert.That((pull.Run.Deaths[0].Role, pull.Run.Deaths[0].ActionId), Is.EqualTo((giver, (uint?)ActionId.FellForcesTanks)));
        Told(pull, taker, "You didn't provoke Kefka.", "Provoke Kefka as soon as you see Surprise Holy on you.");
    }

    [Test]
    public void AProvokeThatComesTooLateIsToldAsOne()
    {
        var swing = Swings(UmadP5Part.OrchestraOne)[0] - StartOf(UmadP5Part.OrchestraOne);
        var pull = KefkaPull.Play(0, 1, UmadP5Part.OrchestraOne, person: OffTank, does: KefkaPull.All(KefkaPull.Walks(OffTank), Provokes(OffTank, swing - 0.4f)));
        Told(pull, OffTank, "You provoked Kefka too late.", "You were right to provoke Kefka, but do it sooner");
    }

    [Test]
    public void ProvokingHimBackAfterSurpriseFlareIsThatTanksOwnFault()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.OrchestraOne, person: MainTank, does: KefkaPull.All(KefkaPull.Walks(MainTank), Provokes(MainTank, 15f)));
        Assert.That(pull.Run.Deaths[0].Role, Is.EqualTo(MainTank));
        Told(pull, MainTank, "You provoked Kefka back too early.", "Leave Kefka to the Off Tank");
    }

    // The other tank gets Surprise Holy again, with their invulnerability used up.
    [Test]
    public void TakingKefkaBackBetweenTheTwoOrchestrasIsThatTanksOwnFault()
    {
        var (first, second) = (UmadP5KefkaPractice.PartyIsFree, StartOf(UmadP5Part.OrchestraTwo));
        var pull = KefkaPull.Play(0, 1, UmadP5Part.WholePhase, person: MainTank, does: KefkaPull.All(KefkaPull.Walks(MainTank), Provokes(MainTank, 100f - first)), stopAt: second + 27f);
        Assert.That((pull.Run.Deaths[0].Role, pull.Run.Deaths[0].ActionId), Is.EqualTo((OffTank, (uint?)ActionId.FellForcesTanks)), pull.Run.ToString());
        Told(pull, MainTank, "You provoked Kefka back before this Maddening Orchestra.", "Leave Kefka to the Off Tank");
    }

    [Test]
    public void SurpriseHolyTakesAnInvulnerabilityWhenMitigationIsAskedFor()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.OrchestraOne, person: OffTank, mitigation: true, does: KefkaPull.All(KefkaPull.Walks(OffTank), Provokes(OffTank, 9f)));
        Assert.That((pull.Run.Deaths[0].Role, pull.Run.Deaths[0].ActionId), Is.EqualTo((OffTank, (uint?)ActionId.ChaoticHoly)));
        Told(pull, OffTank, "You had no invulnerability up when Surprise Holy went off.", "Have your invulnerability up before Surprise Holy goes off.");
    }

    [Test]
    public void OneInvulnerabilityCoversSurpriseHolyAndBothSwings()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.OrchestraOne, person: OffTank, mitigation: true, does: KefkaPull.All(KefkaPull.Walks(OffTank), Provokes(OffTank, 9f), TurnsInvulnerable(OffTank, 12.6f)));
        Assert.That(pull.Run.Deaths, Is.Empty);
    }

    // Outside the tank swap nobody takes a swing alone.
    [Test]
    public void ATankMissingFromTheirStackKillsTheOther([ValueSource(nameof(Tanks))] PartyRole away)
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.UltimaRepeater, person: away, does: p => { if (p.Time < 1f) KefkaPull.Walks(away)(p); else if (p.Crossed(12f)) p.Member(away)!.SetPosition(new System.Numerics.Vector3(11f, 0f, -4f)); });
        Assert.That(pull.Run.Deaths[0].ActionId, Is.EqualTo((uint?)ActionId.FellForcesTanks));
        Assert.That(pull.Run.Review!.Mistakes[0].By, Is.EqualTo(new[] { away }));
        Assert.That(pull.Run.FirstReviewProblem(), Is.Null);
    }

    private static void Told(KefkaPull pull, PartyRole role, string what, string instead)
    {
        Assert.That(pull.Run.FirstReviewProblem(), Is.Null);
        var review = pull.Run.Review!;
        Assert.That(review.Mistakes[0].By, Is.EqualTo(new[] { role }));
        Assert.That(Voice.Render(review.Mistakes[0].What, role, review.Seats), Is.EqualTo(what));
        Assert.That(Voice.Render(review.Mistakes[0].Fixes[0].Instead, role, review.Seats), Does.Contain(instead));
    }
}
