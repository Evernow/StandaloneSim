using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// Who is invulnerable for which tankbuster over a whole phase, for every pair of tanks and everything that can be picked.
public class M12sTankPlanTests
{
    private static readonly Dictionary<JobId, float> Recasts = new() { [JobId.Paladin] = 420f, [JobId.Warrior] = 240f, [JobId.DarkKnight] = 300f, [JobId.Gunbreaker] = 360f };

    private static T?[] Picks<T>() where T : struct, Enum => [null, .. Enum.GetValues<T>()];

    private static M12sStrat[] Strats(M12sSettings picked) => [new M12sNaStrat(picked), new M12sEuStrat(picked), new M12sJpStrat(picked)];

    // Seconds into the phase, as far as a run that plays on gets.
    private static List<(string What, float At, PartyRole[] Who)> Invulnerable(M12sSettings picked, M12sPlans plans)
    {
        PartyRole[] Sobat(SobatPlan plan) => plan switch { SobatPlan.MainTank => [MainTank], SobatPlan.OffTank => [OffTank], _ => [] };
        List<(M12sPart Part, string What, float At, PartyRole[] Who)> all =
        [
            (M12sPart.Act1, "Act 1", 83.6f, plans.Act1Busters switch { Act1BusterPlan.BothInvulnerable => [MainTank, OffTank], Act1BusterPlan.OneInvulnerable => [MainTank], _ => [] }),
            (M12sPart.Act3, "Act 3", 215.3f, plans.Heads switch { HeadsPlan.RunInMitigated => [], HeadsPlan.RunInMainTankInvulnerable => [MainTank], HeadsPlan.RunInOffTankInvulnerable => [OffTank], _ => [MainTank, OffTank] }),
            (M12sPart.Replication1, "Double Sobat 1", 58f, Sobat(plans.FirstSobat)),
            (M12sPart.MutatingCells, "Double Sobat 2", 234.3f, Sobat(plans.SecondSobat)),
            (M12sPart.ArcadianHell, "Double Sobat 3", 468.8f, Sobat(plans.ThirdSobat)),
        ];
        return all.Where(a => picked.Plays(a.Part)).Select(a => (a.What, a.At, a.Who)).ToList();
    }

    [Test]
    public void NoTankIsAskedForAnInvulnerabilityThatIsntBack([Values(JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker)] JobId main, [Values(JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker)] JobId off)
    {
        var wrong = new List<string>();
        foreach (var part in Enum.GetValues<M12sPart>())
        foreach (var act1 in Picks<Act1BusterPlan>())
        foreach (var heads in Picks<HeadsPlan>())
        foreach (var one in Picks<SobatPlan>())
        foreach (var two in Picks<SobatPlan>())
        foreach (var three in Picks<SobatPlan>())
        {
            var picked = new M12sSettings { Part = part, Then = AfterStart.KeepGoing, Act1Busters = act1, Heads = heads, FirstSobat = one, SecondSobat = two, ThirdSobat = three };
            foreach (var strat in Strats(picked))
            {
                var plans = M12sPlans.Of(picked, strat.AsUsual, role => role == MainTank ? main : off);
                Assert.That(plans.AreKnown);
                foreach (var tank in new[] { MainTank, OffTank })
                {
                    var used = Invulnerable(picked, plans).Where(u => u.Who.Contains(tank)).ToList();
                    for (var i = 1; i < used.Count; i++)
                        if (used[i].At - used[i - 1].At + 2f < Recasts[tank == MainTank ? main : off]) wrong.Add($"{strat.Group} from {part}, {act1}/{heads}/{one}/{two}/{three}: {tank} for {used[i - 1].What} and {used[i].What}");
                }
            }
        }
        Assert.That(wrong.Take(10), Is.Empty, $"{wrong.Count} plans");
    }

    // Picking one way for a single tankbuster gets that way, where the tank can.
    [Test]
    public void WhatIsPickedIsWhatTheyDo([Values(JobId.Paladin, JobId.Warrior)] JobId main, [Values(JobId.Paladin, JobId.Gunbreaker)] JobId off)
    {
        Assert.Multiple(() =>
        {
            foreach (var part in new[] { M12sPart.Act1, M12sPart.Act3, M12sPart.Replication1, M12sPart.MutatingCells, M12sPart.ArcadianHell })
            foreach (var strat in Strats(new M12sSettings { Part = part }))
            {
                M12sPlans With(M12sSettings picked) { picked.Part = part; return M12sPlans.Of(picked, strat.AsUsual, role => role == MainTank ? main : off); }
                if (part == M12sPart.Act1) foreach (var way in Enum.GetValues<Act1BusterPlan>()) Assert.That(With(new() { Act1Busters = way }).Act1Busters, Is.EqualTo(way), $"{strat.Group} {part}");
                if (part == M12sPart.Act3) foreach (var way in Enum.GetValues<HeadsPlan>()) Assert.That(With(new() { Heads = way }).Heads, Is.EqualTo(way), $"{strat.Group} {part}");
                foreach (var way in new[] { SobatPlan.MainTank, SobatPlan.OffTank, SobatPlan.Both })
                {
                    if (part == M12sPart.Replication1) Assert.That(With(new() { FirstSobat = way }).FirstSobat, Is.EqualTo(way), $"{strat.Group} {part}");
                    if (part == M12sPart.MutatingCells) Assert.That(With(new() { SecondSobat = way }).SecondSobat, Is.EqualTo(way), $"{strat.Group} {part}");
                    if (part == M12sPart.ArcadianHell) Assert.That(With(new() { ThirdSobat = way }).ThirdSobat, Is.EqualTo(way), $"{strat.Group} {part}");
                }
            }
        });
    }

    // What most groups of each region do with nothing picked.
    [TestCase(0, Act1BusterPlan.Mitigated, HeadsPlan.RunInBothInvulnerable)]
    [TestCase(1, Act1BusterPlan.BothInvulnerable, HeadsPlan.RunInMitigated)]
    [TestCase(2, Act1BusterPlan.Mitigated, HeadsPlan.StayOutInvulnerable)]
    public void TheRegionsUsualWay(int strat, Act1BusterPlan act1, HeadsPlan heads)
    {
        var picked = new M12sSettings();
        var plans = M12sPlans.Of(picked, Strats(picked)[strat].AsUsual, role => role == MainTank ? JobId.Warrior : JobId.Paladin);
        Assert.That((plans.Act1Busters, plans.Heads, plans.FirstSobat, plans.SecondSobat, plans.ThirdSobat), Is.EqualTo((act1, heads, SobatPlan.MainTank, SobatPlan.OffTank, SobatPlan.MainTank)));
    }

    // Whoever comes first in the region's order by job has the first and the third, whichever tank they are.
    [TestCase(0, JobId.Warrior, JobId.Gunbreaker, JobId.DarkKnight, JobId.Paladin)]
    [TestCase(1, JobId.Warrior, JobId.Gunbreaker, JobId.DarkKnight, JobId.Paladin)]
    [TestCase(2, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker, JobId.Paladin)]
    public void TheJobsDecideWhoTakesWhichDoubleSobat(int strat, params JobId[] order)
    {
        var picked = new M12sSettings { Part = M12sPart.SecondPhase };
        Assert.Multiple(() =>
        {
            foreach (var main in order)
            foreach (var off in order.Where(job => job != main))
            {
                var plans = M12sPlans.Of(picked, Strats(picked)[strat].AsUsual, role => role == MainTank ? main : off);
                var (first, other) = Array.IndexOf(order, main) < Array.IndexOf(order, off) ? (SobatPlan.MainTank, SobatPlan.OffTank) : (SobatPlan.OffTank, SobatPlan.MainTank);
                Assert.That((plans.FirstSobat, plans.SecondSobat, plans.ThirdSobat), Is.EqualTo((first, other, first)), $"MT {main}, OT {off}");
            }
        });
    }
}
