using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Umad.P5Orchestra;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;
using static AnoMech.Tests.KefkaPart;

namespace AnoMech.Tests;

// The phase as a whole, on its own clock: 0 as Kefka can first be hit.
public class UmadP5KefkaScenarioTests
{
    private const float DiesAt = 224.4f, LeavesAt = 224.64f, EverybodyDiesAt = 226.7f;
    // Into a run that starts at Forsaken.
    private const float FullAt = 44.6f;

    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    private static IEnumerable<TestCaseData> LaterStarts()
        => Enum.GetValues<UmadP5Part>().Where(p => p > UmadP5Part.UltimaRepeater).Select(p => new TestCaseData(p).SetArgDisplayNames(UmadP5KefkaPractice.Of(p).Label));

    // What the client does for a player's: the action's own effects, then what it spends.
    private static Action<ScenarioProbe> PressesLimitBreak(PartyRole role, float runTime, int level = 3) => p =>
    {
        if (!p.Crossed(runTime)) return;
        var user = p.Member(role)!;
        var action = LimitBreakHandler.ActionId(PartyPresets.Standard[(int)role].ClassJob, level);
        JobActions.ApplyEffects(user, action, (ulong)user.GameObjectId, Random.Shared);
        LimitBreakHandler.Resolve(p.World, user, action, level, LimitBreakHandler.Aim(user, null, null));
    };

    // ScenarioCatalogTests has a few seeds; this has as many as asked for.
    [Test]
    public void BotsAloneBeatTheWholePhase([ValueSource(nameof(Strats))] int strat)
    {
        var first = TestContext.Parameters.Get("PracticeFrom", 100);
        for (var seed = first; seed < first + TestContext.Parameters.Get("PracticeSeeds", 3); seed++)
        {
            var pull = KefkaPull.Play(strat, seed, UmadP5Part.WholePhase);
            Assert.That(pull.Run.Passed, () => $"seed {seed}: {pull.Run}");
            Assert.That(pull.Looks[^1].Dead, Is.True, $"seed {seed}: he's still standing");
        }
    }

    [Test]
    public void TheCelestriadTowersLeaveWithTheirAnimation()
    {
        const float lastSoak = 26.17f, noticed = 0.1f;
        var standing = new Dictionary<uint, (float Seen, float? Leaves, uint? With)>();
        var begins = 0f;
        KefkaPull.Play(0, 1, UmadP5Part.Celestriad, AfterStart.KeepGoing, stopAt: KefkaPart.StartOf(UmadP5Part.Celestriad) + 40f, does: p =>
        {
            if (begins == 0f && KefkaPull.Kefka(p) is { IsCasting: true }) begins = p.Time;
            var towers = p.World.Children.OfType<SimEventObject>().Where(o => o is { IsAlive: true, EObjRowId: EObjId.CelestriadFireTower or EObjId.CelestriadIceTower or EObjId.CelestriadLightningTower }).Select(o => o.Position).ToHashSet();
            foreach (var tower in ((FakeEventObjects)AnoMech.Core.Native.Interfaces.Natives.EventObjects).Standing.Where(o => towers.Contains(p.World.Coordinates.ToLocal(o.Position))))
            {
                var before = standing.GetValueOrDefault(tower.EntityId);
                standing[tower.EntityId] = (p.Time, before.Leaves ?? (tower.Exit is null ? null : p.Time), tower.Exit);
            }
        });
        Assert.That(standing, Has.Count.EqualTo(9));
        Assert.Multiple(() =>
        {
            foreach (var (seen, leaves, with) in standing.Values)
            {
                Assert.That(with, Is.EqualTo(EObjState.CelestriadTowerExit));
                Assert.That(leaves - begins, Is.EqualTo(lastSoak + 3.2f).Within(noticed), "it starts to leave");
                Assert.That(seen - leaves, Is.EqualTo(1.28f).Within(noticed), "how long that takes it");
            }
        });
    }

    [Test]
    public void KefkaStandsThereBeforeHeCanBeHit()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.WholePhase, stopAt: 12f);
        Assert.Multiple(() =>
        {
            Assert.That(pull.LookAt(-3f).Targetable, Is.False);
            Assert.That(pull.Looks.First(l => l.Targetable).Time, Is.EqualTo(0f).Within(0.05f));
            Assert.That(pull.On(-1f), Is.Null);
            Assert.That(pull.On(1f), Is.EqualTo(MainTank));
            Assert.That(pull.HitsOf(ActionId.UltimaRepeaterHit).Select(h => h.Time), Is.EqualTo(new[] { 8.22f, 8.93f, 9.64f, 10.31f }).Within(0.05f));
            Assert.That(pull.HitsOf(ActionId.UltimaRepeaterHit).Select(h => h.Hit.Hits.Count), Has.All.EqualTo(8));
        });
    }

    [Test]
    public void HeLosesHpAllPhaseAndDiesJustBeforeTheEnrage()
    {
        var seen = KefkaPull.Play(0, 1, UmadP5Part.WholePhase).Looks;
        Assert.Multiple(() =>
        {
            Assert.That(seen[0].Hp, Is.EqualTo(1f).Within(0.001f));
            Assert.That(seen.Zip(seen.Skip(1)).Select(pair => pair.Second.Hp - pair.First.Hp), Has.All.LessThanOrEqualTo(0f), "HP coming back");
            Assert.That(seen.First(s => s.Hp <= 0f).Time, Is.EqualTo(DiesAt).Within(0.1f));
            Assert.That(seen.Last(s => s.Hp > 0f).Hp, Is.LessThan(0.02f), "just before that");
        });
    }

    [TestCaseSource(nameof(LaterStarts))]
    public void ALaterStartHasHisHpTheGaugeAndHisTargetWhereTheWholePhaseDoes(UmadP5Part part)
    {
        var (whole, alone) = (KefkaPull.Play(0, 1, UmadP5Part.WholePhase), KefkaPull.Play(0, 1, part, AfterStart.KeepGoing));
        foreach (var after in new[] { 1.5f, 5f, 15f })
        {
            var time = StartOf(part) + after;
            var (expected, actual) = (whole.LookAt(time), alone.LookAt(time));
            Assert.That(actual.Hp, Is.EqualTo(expected.Hp).Within(0.025f), $"HP {after} s in");
            Assert.That(actual.Bars, Is.EqualTo(expected.Bars).Within(0.05f), $"the gauge {after} s in");
            if (after < 6f) Assert.That(actual.On, Is.EqualTo(expected.On), $"whom he's on {after} s in");
        }
    }

    [Test]
    public void TheGaugeIsFullBeforeForsakenNullAndTheMeleeSpendsIt()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.WholePhase);
        Assert.Multiple(() =>
        {
            Assert.That(pull.LookAt(100f).Bars, Is.LessThan(2.6f));
            Assert.That(pull.LookAt(190f).Bars, Is.EqualTo(3f));
            Assert.That(pull.LookAt(206f).Bars, Is.LessThan(0.3f));
        });
    }

    // -- The enrage --

    [Test]
    public void WithoutTheLimitBreakHeOutlastsForsakenNull([Values(MeleeDpsA, MeleeDpsB)] PartyRole melee)
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, person: melee, does: KefkaPull.Walks(melee), pin: o => o.MeleeDpsBLimitBreaks = melee == MeleeDpsB);
        Told(pull, melee, "You didn't use the limit break on Kefka.");
        Assert.Multiple(() =>
        {
            Assert.That(pull.Run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EquivalentTo(PerRole.All.Select(r => (r, (uint?)ActionId.ForsakenNull))));
            Assert.That(pull.Run.Deaths.Select(d => d.Time - pull.ToRunClock(0f)), Has.All.EqualTo(EverybodyDiesAt).Within(0.1f));
            Assert.That(pull.Looks.Last(l => l.Targetable).Time, Is.EqualTo(LeavesAt).Within(0.1f), "he can be hit until then");
        });
    }

    [Test]
    public void ThePlayersOwnLimitBreakBeatsHim([Values(MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps)] PartyRole presser)
    {
        // Whoever else would have pressed finds the gauge empty.
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, person: presser, does: KefkaPull.All(KefkaPull.Walks(presser), PressesLimitBreak(presser, FullAt)));
        Assert.That(pull.Run.Deaths, Is.Empty);
        Assert.That(pull.Looks[^1].Dead, Is.True);
    }

    [Test]
    public void AHealersOrTanksLimitBreakIsWasted([Values(MainTank, ShieldHealer)] PartyRole presser)
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, person: presser, does: KefkaPull.All(KefkaPull.Walks(presser), PressesLimitBreak(presser, FullAt)));
        Assert.That(pull.Run.Deaths.Count, Is.EqualTo(8));
        Told(pull, presser, "You used the limit break, and beating Kefka takes a DPS one.");
    }

    [Test]
    public void ALimitBreakUsedLongBeforeItWasFullIsWhyHeOutlastsForsakenNull()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, AfterStart.KeepGoing, MeleeDpsA, KefkaPull.All(KefkaPull.Walks(MeleeDpsA), PressesLimitBreak(MeleeDpsA, 5f, level: 2)));
        Told(pull, MeleeDpsA, "You used the limit break before it was full.");
    }

    [Test]
    public void ALimitBreakThatLandsAfterHeShouldHaveDiedIsTooLate()
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, person: MeleeDpsA, does: KefkaPull.All(KefkaPull.Walks(MeleeDpsA), PressesLimitBreak(MeleeDpsA, DiesAt - StartOf(UmadP5Part.Forsaken) + 0.2f)));
        Told(pull, MeleeDpsA, "You used the limit break too late.");
    }

    private static void Told(KefkaPull pull, PartyRole role, string what)
    {
        Assert.That(pull.Run.FirstReviewProblem(), Is.Null);
        var review = pull.Run.Review!;
        Assert.That(review.Mistakes[0].By, Is.EqualTo(new[] { role }));
        Assert.That(Voice.Render(review.Mistakes[0].What, role, review.Seats), Is.EqualTo(what));
    }

    // -- What nobody can know yet --

    private static TestCaseData Secret(string name, float shows, Action<UmadP5KefkaStateOverrides> one, Action<UmadP5KefkaStateOverrides> other) => new TestCaseData(shows, one, other).SetArgDisplayNames(name);

    private static readonly TestCaseData[] Secrets =
    [
        Secret("whom the first Holies hit in Orchestra 1", StartOf(UmadP5Part.OrchestraOne) + 7.38f, o => HealersFirst(o.Orchestra1, true), o => HealersFirst(o.Orchestra1, false)),
        Secret("whom the first Holies hit in Orchestra 2", StartOf(UmadP5Part.OrchestraTwo) + 7.38f, o => HealersFirst(o.Orchestra2, true), o => HealersFirst(o.Orchestra2, false)),
        Secret("where the first fire comes from", 99.7f, o => (o.Exaflares.LeftOrder, o.Exaflares.RightOrder) = ((ExaFlareOrder)1, (ExaFlareOrder)1), o => (o.Exaflares.LeftOrder, o.Exaflares.RightOrder) = ((ExaFlareOrder)2, (ExaFlareOrder)2)),
        Secret("who the Forsaken stacks land on", 159.6f, o => o.Forsaken.StackTarget = MainTank, o => o.Forsaken.StackTarget = CasterDps),
    ];

    private static void HealersFirst(UmadP5OrchestraStateOverrides o, bool first)
        => (o.Holy[RegenHealer], o.Holy[ShieldHealer]) = first ? (OrchestraHoly.First, OrchestraHoly.First) : (OrchestraHoly.Second, OrchestraHoly.Second);

    [TestCaseSource(nameof(Secrets))]
    public void NoBotKnowsAnythingBeforeItShows(float shows, Action<UmadP5KefkaStateOverrides> one, Action<UmadP5KefkaStateOverrides> other)
    {
        foreach (var strat in Strats)
        {
            var (first, second) = (KefkaPull.Play(strat, 77, UmadP5Part.WholePhase, stopAt: shows, pin: one).Looks[^1], KefkaPull.Play(strat, 77, UmadP5Part.WholePhase, stopAt: shows, pin: other).Looks[^1]);
            Assert.That(PerRole.All.Select(r => Vector2.Distance(first.At[r], second.At[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }

    // -- Settings and replays --

    [Test]
    public void SettingsOfPartsTheRunDoesntReachArentListed()
    {
        var scenario = new UmadP5KefkaScenario();
        var overrides = (UmadP5KefkaStateOverrides)scenario.SettingsOverrides;
        (overrides.Flood.NeSwFirst, overrides.Forsaken.StackTarget, overrides.MeleeDpsBLimitBreaks) = (true, CasterDps, true);
        overrides.Practice = UmadP5Part.Forsaken;
        var forsaken = scenario.SettingsSummary;
        overrides.Practice = UmadP5Part.Flood;
        var flood = scenario.SettingsSummary;
        overrides.Practice = UmadP5Part.WholePhase;
        Assert.That(scenario.SettingsSummary, Has.Count.GreaterThan(forsaken.Count).And.Count.GreaterThan(flood.Count));
        Assert.That(forsaken.Intersect(flood), Is.SubsetOf(new[] { scenario.SettingsSummary[0] }));
    }

    [Test]
    public void MalformedReplayStateIsRefused()
    {
        var rng = new Rng(1);
        using var party = new SeatedParty();
        var clean = new UmadP5KefkaState(rng, party.World.Party, new UmadP5KefkaStateOverrides());
        UmadP5KefkaState? Replay(UmadP5Part practice = UmadP5Part.WholePhase, int orchestras = 2, PartyRole melee = MeleeDpsA, bool flood = true, bool towers = true, bool fire = true)
            => UmadP5KefkaState.FromNetworkReplay(practice, false, flood ? clean.Flood : null, clean.Orchestras.Take(orchestras).ToList(), towers ? clean.Celestriad : null, fire ? clean.Exaflares : null, clean.Forsaken, melee, 0);

        Assert.That(Replay(), Is.Not.Null);
        Assert.That(Replay(practice: (UmadP5Part)99), Is.Null);
        Assert.That(Replay(orchestras: 1), Is.Null);
        Assert.That(Replay(melee: CasterDps), Is.Null);
        Assert.That(Replay(flood: false), Is.Null);
        Assert.That(Replay(towers: false), Is.Null);
        Assert.That(Replay(fire: false), Is.Null);
        Assert.That(UmadP5OrchestraState.FromNetworkReplay([MeleeDpsA], 0), Is.Null);
        Assert.That(UmadP5OrchestraState.FromNetworkReplay(null, 0), Is.Null);
        Assert.That(UmadP5OrchestraState.FromNetworkReplay([MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps], 0), Is.Null);
    }
}
