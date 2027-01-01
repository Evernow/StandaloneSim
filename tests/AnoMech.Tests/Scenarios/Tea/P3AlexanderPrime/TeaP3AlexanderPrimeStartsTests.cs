using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// What a part's settings and lobby show, and every part with everyone on a client of their own.
public class TeaP3AlexanderPrimeStartsTests
{
    private static readonly ConnectionProfile FarAway = TestRelay.Perfect with { Name = "250 ms ping", UploadLatency = 0.125, DownloadLatency = 0.125, DownloadJitter = 0.03 };

    private static readonly string[] OfInception = ["Restraining order tank", "Alexander prime north", "Sacrament spot", "Orb", "Debuff"];
    private static readonly string[] OfWormhole = ["Brute justice north west", "Puddles mirrored", "Number", "Enumeration"];

    [TearDown]
    public void TearDown() => PerRole.ForceSeats = false;

    private static IEnumerable<P3Practice> Parts => Enum.GetValues<P3Practice>().Where(p => p != P3Practice.WholePhase);

    private static TeaP3AlexanderPrimeScenario EverythingSet(P3Practice practice, AfterStart then)
    {
        var scenario = new TeaP3AlexanderPrimeScenario();
        var o = (TeaP3AlexanderPrimeStateOverrides)scenario.SettingsOverrides;
        (o.Practice, o.Then) = (practice, then);
        (o.RestrainingOrderTank, o.AlexanderPrimeNorth, o.SacramentSpot, o.BruteJusticeNorthWest, o.PuddlesMirrored) = (OffTank, true, 3, false, true);
        o.Orb.Set(MainTank, true);
        o.Debuff.Set(MainTank, InceptionDebuff.SharedSentence);
        o.Number.Set(MainTank, 4);
        o.Enumeration.Set(MainTank, true);
        return scenario;
    }

    [TestCase(P3Practice.WholePhase, AfterStart.Stop, true, true)]
    [TestCase(P3Practice.ChasteningHeatOne, AfterStart.Stop, false, false)]
    [TestCase(P3Practice.ChasteningHeatOne, AfterStart.KeepGoing, true, true)]
    [TestCase(P3Practice.Inception, AfterStart.Repeat, true, false)]
    [TestCase(P3Practice.Inception, AfterStart.KeepGoing, true, true)]
    [TestCase(P3Practice.ChasteningHeatTwo, AfterStart.Stop, false, false)]
    [TestCase(P3Practice.ChasteningHeatTwo, AfterStart.KeepGoing, false, true)]
    [TestCase(P3Practice.Wormhole, AfterStart.Stop, false, true)]
    [TestCase(P3Practice.MegaHolyAndDivineJudgment, AfterStart.Stop, false, false)]
    public void TheLobbyListsOnlyTheSettingsOfWhatIsPlayed(P3Practice practice, AfterStart then, bool inception, bool wormhole)
    {
        var scenario = EverythingSet(practice, then);
        var listed = scenario.SettingsSummary.Skip(1).Select(line => line.Split(':')[0]);
        Assert.That(listed, Is.EquivalentTo((inception ? OfInception : []).Concat(wormhole ? OfWormhole : [])));
        Assert.That(scenario.HasPerPlayerSettings, Is.EqualTo(inception || wormhole), "the button that gives mechanics to players");
    }

    // Two players on number 4: no start for what has numbers, and nothing in the way of what hasn't.
    [Test]
    public void SettingsOfAPartThatIsNotPlayedNeverHoldUpTheStart([Values] P3Practice practice)
    {
        PerRole.ForceSeats = true;
        var scenario = EverythingSet(practice, AfterStart.Stop);
        var o = (TeaP3AlexanderPrimeStateOverrides)scenario.SettingsOverrides;
        o.Debuff.Clear();
        o.Enumeration.Clear();
        (o.Number[MainTank], o.Number[OffTank]) = (4, 4);
        Assert.That(scenario.SettingsConflicts, practice is P3Practice.WholePhase or P3Practice.Wormhole ? Has.Count.EqualTo(1) : Is.Empty);
    }

    private static IEnumerable<TestCaseData> EveryStart()
        => from part in Parts from strat in new[] { 0, 1 } select new TestCaseData(part, strat).SetArgDisplayNames(part.ToString(), strat == 0 ? "NAUR" : "LPDU");

    // The last guest only joins once the host has already started and ended a pull. With seed 1 two bots bring their
    // Plasmaspheres together, in the whole phase as well.
    [TestCaseSource(nameof(EveryStart))]
    public void EverySeatOnItsOwnClientLives(P3Practice part, int strat)
    {
        PartyRole[] hosts = [MeleeDpsA, MainTank, ShieldHealer, OffTank];
        var host = hosts[((int)part + strat) % hosts.Length];
        var guests = PerRole.All.Where(r => r != host).Select(r => new PlayerSeat(r)).ToList();
        var run = MultiplayerRun.Play(typeof(TeaP3AlexanderPrimeScenario), strat, 2, new PlayerSeat(host), guests, peerLink: FarAway,
            before: [(typeof(TeaP3AlexanderPrimeScenario), 5f)], lastJoinsAfter: 1, start: new StartPick((int)part, AfterStart.Stop));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, () => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s")));
    }
}
