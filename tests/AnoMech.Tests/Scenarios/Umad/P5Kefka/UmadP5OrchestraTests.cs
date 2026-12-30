using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Umad.P5Orchestra;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;
using static AnoMech.Tests.KefkaPart;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// The first hits land at 7.38, the second at 10.55, Surprise Flare and Surprise Holy at 14.11.
public class UmadP5OrchestraTests
{
    private const float FirstHits = 7.38f, SecondHits = 10.55f, MarksGoOff = 14.11f;

    private static readonly UmadP5Part[] Rounds = [UmadP5Part.OrchestraOne, UmadP5Part.OrchestraTwo];
    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    private static NegativeRun<UmadP5KefkaScenario> Orchestra(PartyRole player, OrchestraHoly? holy = null, int strat = 0)
        => Negative<UmadP5KefkaScenario>(player, strat).Overrides<object>(From(UmadP5Part.OrchestraOne, pin: o => o.Orchestra1.Holy[player] = holy));

    [Test]
    public void EverybodyTakesExactlyOneHoly([ValueSource(nameof(Rounds))] UmadP5Part round, [ValueSource(nameof(Strats))] int strat, [Range(1, 6)] int seed)
    {
        var pull = KefkaPull.Play(strat, seed, round);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var holies = pull.HitsOf(ActionId.Holy);
        Assert.Multiple(() =>
        {
            Assert.That(holies.Select(h => h.Hit.Hits.Single()), Is.EquivalentTo(PerRole.All.Where(r => !r.IsTank())));
            Assert.That(holies.Select(h => h.Time - StartOf(round)), Is.EqualTo(new[] { FirstHits, FirstHits, FirstHits, SecondHits, SecondHits, SecondHits }).Within(0.05f));
            Assert.That(pull.HitsOf(ActionId.Flare).SelectMany(h => h.Hit.Hits), Is.EquivalentTo(new[] { MainTank, OffTank }));
            Assert.That(pull.HitsOf(ActionId.ChaoticFlare).Single().Hit.Hits, Is.EquivalentTo(new[] { MainTank, OffTank }));
        });
    }

    [Test]
    public void EverybodyGetsTheFirstHolyEquallyOften()
    {
        var first = Enumerable.Range(1, 600).SelectMany(seed => new UmadP5OrchestraState(new(seed), RegenHealer, new()).HolyOrder.Take(3)).CountBy(r => r).ToDictionary();
        Assert.That(PerRole.All.Where(r => !r.IsTank()).Select(r => first[r]), Has.All.InRange(240, 360));
    }

    [Test]
    public void WhoeverHadTheFirstHolyAndStaysInDiesToTheSecond([ValueSource(nameof(Strats))] int strat)
        => Orchestra(RegenHealer, OrchestraHoly.First, strat).Seed(1).StrayFrom(FirstHits + 0.1f, SecondHits + 0.2f, _ => new Vector2(0f, 0.5f))
            .ShouldKill(ActionId.Holy, RegenHealer)
            .WindowSays("too close to Kefka for the second Holies").WindowSays("run away from Kefka right after it");

    [Test]
    public void WhoeverHadNoHolyAndStaysOutSendsItToTheTanks([ValueSource(nameof(Strats))] int strat)
        => Orchestra(PhysRangedDps, OrchestraHoly.Second, strat).StrayFrom(FirstHits + 0.1f, SecondHits + 0.2f, _ => new Vector2(-15f, 7f))
            .ShouldKill(ActionId.Holy, MainTank, OffTank)
            .WindowSays("didn't go in to Kefka for the second Holies").WindowSays("the second one is yours");

    [Test]
    public void ANonTankInAFlareDies()
        => Orchestra(MeleeDpsA).StrayFrom(5f, FirstHits + 0.2f, _ => new Vector2(-6f, -10f)).ShouldKill(ActionId.Flare, MeleeDpsA).WindowSays("Only a tank lives through a Flare.");

    [Test]
    public void ANonTankInTheSharedFlareDies()
        => Orchestra(MeleeDpsA, OrchestraHoly.First).StrayFrom(FirstHits + 0.1f, SecondHits + 0.2f, _ => new Vector2(-2f, -12.5f)).ShouldKill(ActionId.ChaoticFlare, MeleeDpsA).WindowSays("in the tanks' shared Flare");

    [Test]
    public void AnyoneButATankTooFarNorthDiesToSurpriseFlare([Values(RegenHealer, CasterDps)] PartyRole player)
        => Orchestra(player).StrayFrom(SecondHits + 0.2f, MarksGoOff + 0.2f, _ => new Vector2(7f, 2f)).ShouldKill(ActionId.FlareDiffusion, player)
            .WindowSays("too far north when Surprise Flare went off").WindowSays("run away from Kefka and the tanks");

    [Test]
    public void ATankWhoKeepsSurpriseFlareInTheMiddleKillsTheParty()
        => Orchestra(MainTank).StrayFrom(SecondHits + 0.2f, MarksGoOff + 0.2f, _ => new Vector2(0f, -4f))
            .ShouldKill(ActionId.FlareDiffusion, PerRole.All.Where(r => !r.IsTank()).ToArray())
            .WindowSays("Surprise Flare went off while you were").WindowSays("run straight to the north wall");

    [Test]
    public void NobodyLivesNextToSurpriseHoly()
        => Orchestra(MainTank).Seed(1).StrayFrom(SecondHits + 0.2f, MarksGoOff + 0.2f, _ => new Vector2(0f, -14.3f)).ShouldKill(ActionId.ChaoticHoly, MainTank)
            .WindowSays("right next to the Off Tank").WindowSays("run straight to the north wall");

    [Test]
    public void AHolyOnTwoPeopleIsBlamedOnWhoStoodTooClose()
        => Negative<UmadP5KefkaScenario>(ShieldHealer).Overrides<object>(From(UmadP5Part.OrchestraOne, pin: o => (o.Orchestra1.Holy[ShieldHealer], o.Orchestra1.Holy[RegenHealer]) = (OrchestraHoly.Second, OrchestraHoly.First)))
            .StrayFrom(5f, FirstHits + 0.2f, _ => new Vector2(-1.5f, 10f))
            .ShouldKill(ActionId.Holy, MainTank, OffTank).WindowSays("too close to Healer 1").WindowSays("one person too few");
}
