using System.Globalization;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ucob;
using AnoMech.Scenarios.Ucob.P1Twintania;
using AnoMech.Scenarios.Ucob.P2Nael;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using AnoMech.Scenarios.Ucob.P4Adds;
using AnoMech.Scenarios.Ucob.P5Golden;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Tests;

// Every way the window lets a host have the bots take UCoB's tankbusters, in every region's hands.
public class UcobTankTests
{
    private const TankWay Mt = TankWay.MainTank, Ot = TankWay.OffTank, Both = TankWay.Together;

    // Who a phase's `Id` should hit: from the picks, how many came before it, and the fight time.
    private sealed record Buster(uint Id, Func<TankWay[], int, float, TankWay> Takes);

    private sealed record Phase(Type Scenario, float Origin, TankWay[][] Picks, Buster[] Busters);

    private static readonly int[] FlareStretches = [0, 1, 2, 2, 2, 3, 3, 4, 4, 4, 5], FlattenStretches = [0, 1, 3, 5];

    private static readonly Phase[] Phases =
    [
        new(typeof(UcobP1TwintaniaScenario), 0f, [[Mt], [Ot]], [new(ActionId.DeathSentence, (p, i, _) => InTurns(p[0], i))]),
        new(typeof(UcobP2NaelScenario), P2Timeline.MusicChanges, [[Mt, Mt], [Mt, Ot], [Ot, Mt], [Ot, Ot]], [new(ActionId.DalamudDive, (p, i, t) => i == 0 ? p[0] : InTurns(p[1], P2Timeline.Ravensbeaks.Count(beak => t > beak))), new(ActionId.Ravensbeak, (p, i, _) => InTurns(p[1], i))]),
        new(typeof(UcobP3BahamutScenario), 0f, [[Mt, Mt, Mt, Mt, Mt, Mt], [Ot, Ot, Ot, Ot, Ot, Ot], [Mt, Ot, Mt, Ot, Mt, Ot], [Ot, Mt, Ot, Mt, Ot, Mt], [Mt, Mt, Ot, Ot, Mt, Mt], [Ot, Ot, Mt, Mt, Ot, Ot]], [new(ActionId.FlareBreath, (p, i, _) => p[FlareStretches[i]]), new(ActionId.Flatten, (p, i, _) => p[FlattenStretches[i]])]),
        new(typeof(UcobP4AddsScenario), 0f, [[Mt], [Ot]], [new(ActionId.DeathSentence, (p, i, _) => InTurns(p[0], i)), new(ActionId.Ravensbeak, (p, i, _) => InTurns(p[0], i + 1))]),
        new(typeof(UcobP5GoldenScenario), 0f, [[Both, Both, Both, Both], [Both, Mt, Ot, Both], [Mt, Ot, Both, Both], [Ot, Mt, Both, Both], [Both, Both, Mt, Ot], [Both, Both, Ot, Mt]], [new(ActionId.AkhMorn, (p, i, _) => p[i])]),
    ];

    private static TankWay InTurns(TankWay first, int before) => before % 2 == 0 ? first : first == Mt ? Ot : Mt;

    private static IEnumerable<TestCaseData> Ways()
        => from strat in Enumerable.Range(0, 3) from phase in Phases from picks in phase.Picks select new TestCaseData(phase.Scenario, strat, picks).SetArgDisplayNames(phase.Scenario.Name, $"{strat}", string.Join("-", picks));

    [TestCaseSource(nameof(Ways))]
    public void TheTanksTakeThemAsPickedAndEveryoneLives(Type phase, int strat, TankWay[] picks)
    {
        var tanks = new Dictionary<string, TankWay>();
        var run = ScenarioRun.Execute(phase, strat, 4177 + strat, new ScenarioRunOptions
        {
            Settings = s =>
            {
                for (var i = 0; i < picks.Length; i++) ((UcobTankPicks)s)[i] = picks[i];
            },
            Probe = p =>
            {
                if (p.Member(MainTank) is { } main) tanks[main.EntityId.ToString("X8", CultureInfo.InvariantCulture)] = Mt;
                if (p.Member(OffTank) is { } off) tanks[off.EntityId.ToString("X8", CultureInfo.InvariantCulture)] = Ot;
            },
        });
        Assert.That(run.Passed, run.ToString());
        var played = Phases.Single(p => p.Scenario == phase);
        foreach (var buster in played.Busters)
        {
            var rows = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.Where(r => r["kind"] == "ability" && r["id"] == buster.Id.ToString(CultureInfo.InvariantCulture)).ToList();
            // JP's whole party takes the last Dalamud Dive under a limit break.
            var hits = rows.Select(r => ShownRun.Hits(r).Select(id => tanks.TryGetValue(id, out var tank) ? $"{tank}" : "someone else").ToHashSet())
                .Select(hit => hit.Count switch { 1 => hit.Single(), 2 => $"{Both}", _ => "everyone" });
            Assert.That(rows, Is.Not.Empty);
            Assert.That(hits, Is.EqualTo(rows.Select((r, i) => ShownRun.Hits(r).Length == 8 ? "everyone" : $"{buster.Takes(picks, i, ShownRun.Time(r) + played.Origin)}")), $"action {buster.Id}");
        }
    }

    private static IEnumerable<TestCaseData> WaysWithRealDamage()
        => from mode in new[] { MitPlanMode.Flexible, MitPlanMode.Strict } from phase in Phases from picks in phase.Picks select new TestCaseData(phase.Scenario, picks, mode).SetArgDisplayNames(phase.Scenario.Name, string.Join("-", picks), $"{mode}");

    // Whoever takes a buster presses for it, and the sheet asks for nothing else.
    [TestCaseSource(nameof(WaysWithRealDamage))]
    public void BothTanksLiveThroughRealDamageAsPicked(Type phase, TankWay[] picks, MitPlanMode mode)
    {
        var run = MitPlanTests.Play(phase, 0, 2, mode, set: s =>
        {
            for (var i = 0; i < picks.Length; i++) ((UcobTankPicks)s)[i] = picks[i];
        });
        Assert.That(run.Passed, run.ToString());
    }

    private static IEnumerable<Type> Scenarios() => Phases.Select(p => p.Scenario);

    // What the plan goes by: every tankbuster is on the tank it says, and none is missing. Plummet's cone can catch the other
    // tank as well, and JP's whole party takes a Dalamud Dive under a limit break.
    [Test]
    public void ThePlanKnowsWhoTakesWhat([ValueSource(nameof(Scenarios))] Type phase, [Values(0, 1, 2)] int strat, [Values(1, 2)] int seed)
    {
        IReadOnlyList<TankHit>? rolled = null;
        var took = new List<(float At, uint Action, PartyRole Who)>();
        MitPlanTests.Play(phase, strat, seed, MitPlanMode.Flexible, p =>
        {
            if (rolled is not null || p.World.Party.Health is not { } health) return;
            rolled = p.Game.ActiveScenario!.RolledTankHits;
            health.Taken += h => took.Add((p.World.Events.Elapsed, h.ActionId, ((ISimPartyMember)h.Who).Role));
        }, god: true);
        Assert.That(rolled, Is.Not.Null.And.Not.Empty);
        foreach (var hit in rolled!)
            Assert.That(took.Where(h => h.Action == hit.ActionId && MathF.Abs(h.At - hit.At) < 1.3f).Select(h => h.Who), Has.Member(hit.Seat), $"{Natives.Data.ActionName(hit.ActionId)} at {hit.At:F1}");
        bool OnTanksAlone((float At, uint Action, PartyRole Who) hit) => took.Where(h => h.Action == hit.Action && MathF.Abs(h.At - hit.At) < 0.3f).All(h => h.Who.IsTank());
        foreach (var hit in took.Where(h => h.Action != ActionId.Plummet && rolled.Any(r => r.ActionId == h.Action) && OnTanksAlone(h)))
            Assert.That(rolled.Any(r => r.ActionId == hit.Action && r.Seat == hit.Who && MathF.Abs(r.At - hit.At) < 1.3f), $"{Natives.Data.ActionName(hit.Action)} on {hit.Who} at {hit.At:F1}");
    }

    [TestCaseSource(nameof(Ways))]
    public void AGuestTakesTheHostsPicks(Type phase, int strat, TankWay[] picks)
    {
        static UcobTankPicks Fresh(Type type) => (UcobTankPicks)((IScenario)Activator.CreateInstance(type)!).SettingsOverrides!;
        var (host, guest) = (Fresh(phase), Fresh(phase));
        for (var i = 0; i < picks.Length; i++) host[i] = picks[i];
        Assert.That(ScenarioSettingsSync.Apply(guest, ScenarioSettingsSync.Serialize(host)!), Is.True);
        Assert.That(Enumerable.Range(0, picks.Length).Select(i => guest[i]), Is.EqualTo(picks));
    }

    [TestCaseSource(nameof(Ways))]
    public void TheLobbySaysWhoTakesWhat(Type phase, int strat, TankWay[] picks)
    {
        var scenario = (IScenario)Activator.CreateInstance(phase)!;
        var picked = (UcobTankPicks)scenario.SettingsOverrides!;
        for (var i = 0; i < picks.Length; i++) picked[i] = picks[i];
        AnoMech.Windows.ScenarioSettings.SettingsGrid.Strat = scenario.AiStrats[strat];
        try
        {
            var lines = scenario.SettingsSummary.Skip(scenario.StartPoints is null ? 0 : 1).ToList();
            string? duty = null;
            if (phase == typeof(UcobP1TwintaniaScenario)) duty = "Healer out of the first Fireball: H1";
            if (phase == typeof(UcobP3BahamutScenario)) duty = "Tank limit break: OT";
            Assert.That(lines, Has.Count.EqualTo(picks.Length + (duty is null ? 0 : 1)));
            if (duty is not null) Assert.That(lines[^1], Is.EqualTo(duty));
            for (var i = 0; i < picks.Length; i++) Assert.That(lines[i], Does.Contain(picks[i] switch { Mt => ": MT ", Ot => ": OT ", _ => ": Both tanks " }));
        }
        finally { AnoMech.Windows.ScenarioSettings.SettingsGrid.Strat = null; }
    }

    [Test]
    public void TheHealerPickedStaysOutOfTheFirstFireball([Values(0, 1, 2)] int strat, [Values(null, RegenHealer, ShieldHealer)] PartyRole? picked, [Values(1, 2, 3)] int seed)
    {
        var shown = ShownRun.Execute(typeof(UcobP1TwintaniaScenario), strat, seed, new ScenarioRunOptions { Settings = s => ((UcobTankPicks)s).Duty = picked, StopAt = 24f });
        Assert.That(shown.Run.Passed, shown.Run.ToString());
        var fireball = shown.Of("ability", ActionId.Fireball).First();
        var marked = shown.SeatOf(shown.Of("ac").First(r => r["id"] == "0x22" && r["p"].StartsWith($"0x{LockonId.Fireball:X},"))["actor"]);
        var under = ShownRun.Hits(fireball).Select(shown.SeatOf).ToList();
        var outside = picked ?? RegenHealer;
        Assert.That(under, marked == outside ? Has.Member(outside) : Has.No.Member(outside));
        Assert.That(under, Has.No.Member(MainTank).And.No.Member(OffTank).And.Count.GreaterThanOrEqualTo(5));
    }

    [Test]
    public void TheTankPickedUsesTheLimitBreak([Values(0, 1, 2)] int strat, [Values(null, MainTank, OffTank)] PartyRole? picked)
    {
        var shown = ShownRun.Execute(typeof(UcobP3BahamutScenario), strat, 1, new ScenarioRunOptions { Settings = s => ((UcobTankPicks)s).Duty = picked });
        Assert.That(shown.Run.Passed, shown.Run.ToString());
        string[] limitBreaks = ["199", "4240", "4241", "17105"];
        var pressed = shown.Of("ability").Where(r => limitBreaks.Contains(r["id"])).Select(r => shown.SeatOf(r["actor"]));
        Assert.That(pressed, Is.EqualTo(new[] { picked ?? OffTank, picked ?? OffTank }));
    }

    [Test]
    public void ATankWhoForgetsTheirLimitBreakLosesEveryone([Values(MainTank, OffTank)] PartyRole tank)
    {
        var run = ScenarioRun.Execute(typeof(UcobP3BahamutScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = tank, WriteArtifactsOnFailure = false, Settings = s => ((UcobTankPicks)s).Duty = tank,
            Takeovers = [new Takeover(0.1f, null)],
        });
        Assert.That(run.Deaths.Select(d => d.Role).Distinct().Count(), Is.EqualTo(8), run.ToString());
        Assert.That(Voice.Render(run.Review!.Mistakes[0].What, tank, run.Review.Seats), Is.EqualTo("You didn't use your limit break for Calamitous Blaze."));
    }

    // Blackfire: right after the beam the party splits up, too far apart for one shield.
    [Test]
    public void AScholarShieldsEveryoneBeforeBlackfireSplitsThem([Values(0, 2)] int strat)
    {
        const float beam = 86.4f, apart = 89f;
        const ushort galvanize = 297;
        var runs = 0;
        for (var seed = 1; seed <= 4; seed++)
        {
            var most = 0;
            MitPlanTests.Play(typeof(UcobP3BahamutScenario), strat, seed, MitPlanMode.Strict, p =>
            {
                if (p.Time > beam && p.Time < apart) most = Math.Max(most, Enum.GetValues<PartyRole>().Count(r => p.Member(r)?.HasStatus(galvanize) == true));
            }, jobs: new Dictionary<PartyRole, JobId> { [ShieldHealer] = JobId.Scholar });
            if (most >= 7) runs++;
        }
        Assert.That(runs, Is.GreaterThanOrEqualTo(3));
    }

    [Test]
    public void OnlyASeatThatCanHaveItIsHeard()
    {
        var stretches = P1Timeline.Tanks;
        Assert.That(UcobTanks.FromWire(stretches, [0, (int)ShieldHealer], P1Timeline.FireballHealer)?.Duty, Is.EqualTo(ShieldHealer));
        foreach (int[] sent in new[] { new[] { 0 }, [0, (int)MainTank], [0, 99], [0, (int)ShieldHealer, 0] }) Assert.That(UcobTanks.FromWire(stretches, sent, P1Timeline.FireballHealer), Is.Null);
    }
}
