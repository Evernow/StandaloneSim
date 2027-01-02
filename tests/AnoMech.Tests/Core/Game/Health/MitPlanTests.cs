using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.M12s;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using AnoMech.Scenarios.Top.P6AlphaOmega;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// Every fight's mit sheets, and bots who live by them while hits take real HP.
public class MitPlanTests
{
    internal static IEnumerable<IScenario> Scenarios()
    {
        using var state = new PluginServicesState();
        FakeGame.Install();
        return ScenarioCatalog.Create().Scenarios.Where(s => s is { Phase.Zone: { Numbers: not null, MitPlans.Count: > 0 }, KnownHits: not null }).ToList();
    }

    internal static IEnumerable<TestCaseData> Types() => Scenarios().Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.GetType().Name));
    private static IEnumerable<TestCaseData> Strats() => Scenarios().SelectMany(s => s.AiStrats.Select((a, i) => new TestCaseData(s.GetType(), i).SetArgDisplayNames(s.GetType().Name, $"{a.Group} {a.Name}")));

    private static IScenario Of(Type type) => ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == type);

    internal static ScenarioRun Play(Type type, int strat, int seed, MitPlanMode mode, Action<ScenarioProbe>? probe = null, bool god = false, StartPick? start = null, PartyRole? sits = null, Action<object>? set = null, IReadOnlyDictionary<PartyRole, JobId>? jobs = null) => ScenarioRun.Execute(type, strat, seed,
        new ScenarioRunOptions { UserActionsEnabled = true, GodMode = god, Configure = c => c.MitPlanMode = mode, Probe = probe, Start = start, PlayerRole = sits, Settings = set, Jobs = jobs ?? new Dictionary<PartyRole, JobId>(), WriteArtifactsOnFailure = false });

    private static string Of(IEnumerable<Death> deaths) => string.Join("; ", deaths.Select(d => $"{d.Time:F1} {d.Role}: {d.Cause} ({d.ActionId})"));

    [TestCaseSource(nameof(Strats))]
    public void BotsLiveThroughRealDamage(Type type, int strat)
    {
        for (var seed = 1; seed <= 2; seed++)
        {
            var run = Play(type, strat, seed, MitPlanMode.Flexible);
            Assert.That((run.Failure, Of(run.Deaths)), Is.EqualTo(((string?)null, "")), $"seed {seed}");
        }
    }

    // Runs a bot's healing or mitigation once came too late in.
    [TestCase(typeof(FruP1FatebreakerScenario), 2, 611, MitPlanMode.Flexible)]
    [TestCase(typeof(FruP2DiamondDustScenario), 1, 5, MitPlanMode.Flexible)]
    [TestCase(typeof(FruP3UltimateRelativityScenario), 0, 3, MitPlanMode.Flexible)]
    [TestCase(typeof(FruP4CrystallizeTimeScenario), 1, 7, MitPlanMode.Flexible)]
    [TestCase(typeof(TeaP1LivingLiquidScenario), 0, 603, MitPlanMode.Flexible)]
    [TestCase(typeof(TeaP1LivingLiquidScenario), 1, 206, MitPlanMode.Flexible)]
    [TestCase(typeof(TeaP2BjCcScenario), 0, 306, MitPlanMode.Flexible)]
    [TestCase(typeof(TeaP2BjCcScenario), 2, 308, MitPlanMode.Flexible)]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 0, 504, MitPlanMode.Flexible)]
    [TestCase(typeof(TopP6AlphaOmegaScenario), 1, 505, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP3BlackHoleScenario), 2, 201, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP5KefkaScenario), 0, 421, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP5KefkaScenario), 1, 418, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP5KefkaScenario), 1, 5, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP5KefkaScenario), 1, 19, MitPlanMode.Flexible)]
    [TestCase(typeof(UmadP5KefkaScenario), 1, 3, MitPlanMode.Strict)]
    [TestCase(typeof(UmadP5KefkaScenario), 2, 1203, MitPlanMode.Strict)]
    [TestCase(typeof(UmadP5KefkaScenario), 2, 1207, MitPlanMode.Strict)]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), 0, 5, MitPlanMode.Strict)]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), 0, 22, MitPlanMode.Strict)]
    [TestCase(typeof(M12sP1LindwurmScenario), 2, 4, MitPlanMode.Flexible)]
    [TestCase(typeof(M12sP1LindwurmScenario), 2, 6009, MitPlanMode.Flexible)]
    [TestCase(typeof(M12sP1LindwurmScenario), 2, 6028, MitPlanMode.Flexible)]
    public void NobodyDiesWhereSomeoneOnceDid(Type type, int strat, int seed, MitPlanMode mode)
    {
        var run = Play(type, strat, seed, mode);
        Assert.That((run.Failure, Of(run.Deaths)), Is.EqualTo(((string?)null, "")));
    }

    private static IEnumerable<TestCaseData> ManyRuns() => Strats().SelectMany(s => new[] { MitPlanMode.Flexible, MitPlanMode.Strict }
        .Select(mode => new TestCaseData(s.Arguments[0], s.Arguments[1], mode).SetArgDisplayNames(((Type)s.Arguments[0]!).Name, $"strat {s.Arguments[1]}", mode.ToString())));

    // More runs than every push plays. People's hands differ from run to run, so one in twenty may go wrong.
    [Explicit, TestCaseSource(nameof(ManyRuns))]
    public void BotsLiveThroughManyRuns(Type type, int strat, MitPlanMode mode)
    {
        var died = Enumerable.Range(1, 20).Select(seed => (Seed: seed, Run: Play(type, strat, seed, mode))).Where(r => r.Run.Failure is not null || r.Run.Deaths.Count > 0)
            .Select(r => $"seed {r.Seed}: {r.Run.Failure}{Of(r.Run.Deaths.Take(2))}").ToList();
        TestContext.Out.WriteLine(string.Join("; ", died));
        Assert.That(died, Has.Count.LessThanOrEqualTo(1));
    }

    private static IEnumerable<TestCaseData> StratsWithTankHits() => Scenarios().Where(s => s.KnownHits!.Any(h => h.TanksOnly) && s.Phase.Zone.SeatOrder.Contains(PartyRole.OffTank))
        .SelectMany(s => s.AiStrats.Select((a, i) => new TestCaseData(s.GetType(), i).SetArgDisplayNames(s.GetType().Name, $"{a.Group} {a.Name}")));

    // Some strats hand a hit to whichever tank the player is.
    [TestCaseSource(nameof(StratsWithTankHits))]
    public void BothTanksLiveWithThePlayerAsTheOffTank(Type type, int strat)
    {
        var run = Play(type, strat, 1, MitPlanMode.Flexible, sits: PartyRole.OffTank);
        Assert.That((run.Failure, Of(run.Deaths)), Is.EqualTo(((string?)null, "")));
    }

    // Bots keep to the standard jobs; a player whose seat is played for them brings their own.
    [TestCaseSource(nameof(Types))]
    public void WhoeverIsPlayedForKeepsUpOnTheirOwnJob(Type type)
    {
        var died = new List<string>();
        foreach (var (seat, job) in new[] { (PartyRole.MainTank, JobId.DarkKnight), (PartyRole.MainTank, JobId.Gunbreaker), (PartyRole.RegenHealer, JobId.Astrologian), (PartyRole.ShieldHealer, JobId.Sage) })
            foreach (var mode in new[] { MitPlanMode.Flexible, MitPlanMode.Strict })
            {
                if (!Of(type).Phase.Zone.SeatOrder.Contains(seat)) continue;
                var run = Play(type, 0, 1, mode, sits: seat, jobs: new Dictionary<PartyRole, JobId> { [seat] = job });
                if (run.Failure is not null || run.Deaths.Count > 0) died.Add($"{job}, {mode}: {run.Failure}{Of(run.Deaths.Take(2))}");
            }
        Assert.That(died, Is.Empty);
    }

    private static readonly Type[] TankWays = [typeof(P1Trail), typeof(P1SecondMark), typeof(ThunderIIIAssignment), typeof(Act1BusterPlan), typeof(HeadsPlan), typeof(SobatPlan)];

    private static IEnumerable<TestCaseData> TankSettings() => Scenarios().Where(s => s.SettingsOverrides is not null).SelectMany(s => s.SettingsOverrides!.GetType().GetProperties()
        .Select(p => (Setting: p, Way: Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType)).Where(p => p.Setting.CanWrite && TankWays.Contains(p.Way) && (s.SettingsOverrides is not M12sSettings || p.Way == typeof(SobatPlan) == s is M12sP2LindwurmIIScenario))
        .SelectMany(p => Enum.GetValues(p.Way).Cast<object>().Select(way => new TestCaseData(s.GetType(), p.Setting.Name, way).SetArgDisplayNames(s.GetType().Name, p.Setting.Name, way.ToString()!))));

    // However a setting has the tanks take a hit, the sheet asks for nothing else.
    [TestCaseSource(nameof(TankSettings))]
    public void EveryWayTheTanksCanTakeAHitWorks(Type type, string setting, object way)
    {
        foreach (var mode in new[] { MitPlanMode.Flexible, MitPlanMode.Strict })
            for (var strat = 0; strat < Of(type).AiStrats.Count; strat++)
            {
                var run = Play(type, strat, 1, mode, set: s =>
                {
                    s.GetType().GetProperty(setting)!.SetValue(s, way);
                    if (s is UmadP3BlackHoleStateOverrides both) AsTheMenuAllows(both, setting);
                });
                Assert.That((run.Failure, Of(run.Deaths)), Is.EqualTo(((string?)null, "")), $"{mode}, strat {strat}");
            }
    }

    // The same tank can't use their invulnerability for both sets, nor can both sets be shared: nothing is back by then.
    private static void AsTheMenuAllows(UmadP3BlackHoleStateOverrides both, string chosen)
    {
        static bool Shared(ThunderIIIAssignment way) => way is ThunderIIIAssignment.ShareMtFirst or ThunderIIIAssignment.ShareOtFirst;
        if (both.ThunderSet1 != both.ThunderSet2 && !(Shared(both.ThunderSet1) && Shared(both.ThunderSet2))) return;
        if (chosen == nameof(both.ThunderSet1)) both.ThunderSet2 = ThunderIIIAssignment.OtInvulnsBoth;
        else both.ThunderSet1 = ThunderIIIAssignment.OtInvulnsBoth;
    }

    [TestCaseSource(nameof(Types))]
    public void BotsPressEverythingTheSheetNeeds(Type type)
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var run = Play(type, 0, seed, MitPlanMode.Strict);
            Assert.That((run.Failure, Of(run.Deaths.Where(d => d.Cause.Contains("not up")))), Is.EqualTo(((string?)null, "")), $"seed {seed}");
        }
    }

    private static IEnumerable<TestCaseData> LaterStarts() => Points().Where(p => (int)p.Arguments[1]! > 0);

    [TestCaseSource(nameof(LaterStarts))]
    public void BotsKeepUpFromEveryStart(Type type, int point)
    {
        for (var seed = 1; seed <= 2; seed++)
        {
            var run = Play(type, 0, seed, MitPlanMode.Strict, start: new StartPick(point, default));
            Assert.That((run.Failure, Of(run.Deaths)), Is.EqualTo(((string?)null, "")), $"seed {seed}");
        }
    }

    [TestCaseSource(nameof(Types))]
    public void TheSameSeedPlaysTheSame(Type type)
    {
        List<string> Bars()
        {
            var bars = new List<string>();
            var next = 0f;
            Play(type, 0, 1, MitPlanMode.Flexible, p =>
            {
                if (p.World.Events.Elapsed < next) return;
                next = p.World.Events.Elapsed + 1f;
                bars.Add($"{p.World.Events.Elapsed:F1}: {string.Join(" ", p.World.Party.FilledSlots().Select(s => $"{s.role} {s.member.Proxy?.Health}+{s.member.Vitals?.Shield}"))}");
            });
            return bars;
        }
        var (first, second) = (Bars(), Bars());
        Assert.That(first.Zip(second).FirstOrDefault(b => b.First != b.Second), Is.EqualTo(default((string, string))));
    }

    // The times the plans go by are the ones the fight really has.
    [TestCaseSource(nameof(Types))]
    public void HitsComeWhenThePlanSaysTheyDo(Type type)
    {
        var scenario = Of(type);
        var known = scenario.KnownHits!;
        var hits = new List<(float At, uint Action)>();
        PartyHealth? heard = null;
        Play(type, 0, 5, MitPlanMode.Flexible, p =>
        {
            if (heard is not null || p.World.Party.Health is not { } health) return;
            heard = health;
            health.Taken += h => hits.Add((p.World.Events.Elapsed, h.ActionId));
        }, god: true);
        Assert.That(hits, Is.Not.Empty);
        foreach (var hit in known.Where(k => k.Share >= 0.99f))
            Assert.That(hits.Any(h => h.Action == hit.ActionId && MathF.Abs(h.At - hit.At) < 2.5f), $"{Natives.Data.ActionName(hit.ActionId)} ({hit.ActionId}) at {hit.At}");
    }

    [TestCaseSource(nameof(Types))]
    public void EveryRowIsAHitOfTheFightAndEveryButtonOneThatExists(Type type)
    {
        var scenario = Of(type);
        FakeGame.Install();
        var level = CommonStarts.LevelOf(scenario);
        foreach (var plan in scenario.Phase.Zone.MitPlans)
        {
            var rows = plan.Of(scenario.Name);
            Assert.That(rows, Is.Not.Empty, $"{plan.Name} has nothing for {scenario.Name}");
            Assert.That(plan.Link, Does.StartWith("https://"));
            foreach (var row in rows)
            {
                Assert.That(row.In(scenario.KnownHits!), Is.Not.Null, $"{plan.Name}: {row.Hit}");
                Assert.That(row.Hit, Is.Not.Empty);
                foreach (var line in row.Lines)
                    foreach (var (job, presses) in line.Button.Presses)
                        foreach (var action in presses.Select(a => MitButton.AtLevel(a, level)))
                            Assert.That(Natives.Data.Action(action), Is.Not.Null, $"{line.Button.Name} for {job}");
            }
        }
    }

    // Each region has its own sheet, and what was picked is what's played.
    [Test]
    public void ThePickedSheetIsTheOneInUse()
    {
        using var state = new PluginServicesState();
        FakeGame.Install();
        var config = new Configuration();
        DalamudServices.Install(nameof(Plugin.Config), config);
        foreach (var zone in Scenarios().Select(s => s.Phase.Zone).DistinctBy(z => z.GetType()))
            foreach (var plan in zone.MitPlans)
            {
                config.MitSheets.Clear();
                Assert.That(MitPlans.Chosen(zone, plan.Region)?.Region, Is.EqualTo(plan.Region));
                foreach (var region in Enum.GetValues<MitRegion>())
                {
                    config.MitSheets[MitPlans.Key(zone, region)] = plan.Id;
                    Assert.That(MitPlans.Chosen(zone, region), Is.SameAs(plan));
                }
            }
    }

    // Nobody is low enough to die of these.
    private static readonly uint[] UnderALimitBreak = [AnoMech.Scenarios.Ucob.UcobConstants.ActionId.CalamitousBlaze];

    // Somebody left low who dies of it: "What happened" says how low they were, and to heal them.
    [TestCaseSource(nameof(Types))]
    public void WhatHappenedSaysWhoWasLeftLow(Type type)
    {
        var scenario = Scenarios().First(s => s.GetType() == type);
        var startsAt = scenario.StartPoints?.Start.Start ?? 0f;
        var numbers = scenario.Phase.Zone.Numbers!;
        var hit = scenario.KnownHits!.Where(h => h.At - startsAt > 5f && h is { TanksOnly: false, Share: >= 1f } && !UnderALimitBreak.Contains(h.ActionId) && h.Struck >= scenario.Phase.Zone.SeatOrder.Count && numbers.Hits.TryGetValue(h.ActionId, out var row) && row is { Exact: false, LeavesOne: false }).MaxBy(h => numbers.Hits[h.ActionId].Others)!;
        if (hit is null) Assert.Ignore("No hit of this scenario strikes everyone at once.");
        const PartyRole low = PartyRole.MeleeDpsB;
        var seat = scenario.Phase.Zone.SeatOrder.Contains(low) ? low : PartyRole.MeleeDpsA;
        var run = Play(type, 0, 1, MitPlanMode.Flexible, probe: p =>
        {
            if (p.Time < hit.At - startsAt - 0.8f || p.Time > hit.At - startsAt + 1.5f || p.Member(seat) is not { Dead: false, Vitals: { } its } member) return;
            // The biggest hits take more than full HP: the shields stay there.
            if (numbers.Hits[hit.ActionId].Others < its.Max * 1.5f)
                foreach (var shield in member.ActiveStatuses.Where(s => its.LeftIn(s) > 0).ToList()) shield.Despawn();
            if (its.Hp > its.Max / 10) its.StartAt(its.Max / 10);
        });
        Assert.That(run.Deaths.Select(d => d.Role), Does.Contain(seat));
        if (run.Review is null) Assert.Ignore("No wipe analyzer.");
        var about = run.Review!.Mistakes.FirstOrDefault(m => m.Deaths.Any(d => d.Role == seat));
        Assert.That(about, Is.Not.Null);
        var words = Voice.Render($"{about!.What} {about.How}", seat, run.Review.Seats);
        TestContext.Out.WriteLine($"{words} {string.Join(" / ", about.Fixes.Select(f => f.Instead))}");
        Assert.That(words, Does.Match("still at \\d+% HP"));
        Assert.That(about.By, Is.All.Matches<PartyRole>(r => r is PartyRole.RegenHealer or PartyRole.ShieldHealer));
        Assert.That(about.Fixes.Select(f => f.Role), Is.EquivalentTo(about.By));
        Assert.That(run.FirstReviewProblem(), Is.Null);
    }

    // Nobody loses HP to a bleed before the hit that brought it.
    [TestCaseSource(nameof(Types))]
    public void ABleedStartsWithItsHit(Type type)
    {
        PartyHealth? health = null;
        var now = 0f;
        var coming = new List<(SimCharacter Who, uint Action, float At)>();
        var bled = new Dictionary<SimCharacter, float>();
        var early = new List<string>();
        for (var seed = 1; seed <= 3; seed++)
        {
            (health, now) = (null, 0f);
            coming.Clear();
            bled.Clear();
            Play(type, 0, seed, MitPlanMode.Flexible, p =>
            {
                now = p.Time;
                foreach (var (_, member) in p.World.Party.FilledSlots())
                    if (!member.ActiveStatuses.Any(s => p.World.Numbers!.Bleeds.ContainsKey(s.StatusId))) bled.Remove(member);
                    else bled.TryAdd(member, now);
                if (health is not null || p.World.Party.Health is not { } its) return;
                health = its;
                its.Decided += (who, action) => coming.Add((who, action, now));
                its.Taken += hit =>
                {
                    if (hit.ActionId != SimCharacterDeathExtensions.Environment) coming.RemoveAll(c => c.Who == hit.Who && c.Action == hit.ActionId);
                    else if (bled.TryGetValue(hit.Who, out var since) && coming.Any(c => c.Who == hit.Who && MathF.Abs(c.At - since) < 0.1f && now - c.At < 1.5f)) early.Add($"seed {seed} {now:0.00}");
                };
            });
        }
        Assert.That(early, Is.Empty);
    }

    // Nobody presses a thing.
    [TestCaseSource(nameof(Types))]
    public void OffLeavesEveryonesHpAlone(Type type)
    {
        var seen = new HashSet<(PartyRole, uint)>();
        var run = Play(type, 0, 1, MitPlanMode.Off, p =>
        {
            foreach (var (role, member) in p.World.Party.FilledSlots())
                if (member.Proxy is { Exists: true } proxy && member.IsAlive()) seen.Add((role, proxy.Health));
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(seen.GroupBy(s => s.Item1).Where(g => g.Count() > 1).Select(g => $"{g.Key}: {string.Join(", ", g.Select(s => s.Item2))}"), Is.Empty);
    }

    // Every job that can sit there is given only presses its recasts allow, each in time for its hit.
    [TestCaseSource(nameof(Types))]
    public void APlanFitsTheRecastsOfAnyParty(Type type)
    {
        var scenario = Of(type);
        FakeGame.Install();
        var level = CommonStarts.LevelOf(scenario);
        foreach (var plan in scenario.Phase.Zone.MitPlans)
            foreach (var party in Parties(scenario.Phase.Zone.SeatOrder))
            {
                var presses = MitSchedule.Of(plan, plan.Of(scenario.Name), scenario.KnownHits!, party, level).Where(p => !p.StillUp).ToList();
                foreach (var press in presses.Where(p => !p.Line.Button.IsHeal)) Assert.That(press.At, Is.LessThan(press.HitAt));
                // Shake It Off ends the Warrior's own cooldowns.
                foreach (var shake in presses.Where(p => p.Job == JobId.Warrior && p.Line.Button == MitButton.TankParty))
                    Assert.That(presses.Where(p => p.Fits && p.Seat == shake.Seat && p.At <= shake.At && p.HitAt > shake.At
                        && (p.Line.Button == MitButton.BigMitigation || p.Line.Button == MitButton.ExtraMitigation || p.Line.Button == MitButton.ShortMitigation)).Select(p => $"{p.Line.Button.Name} {p.At:F1} for {p.Row.Hit}, {plan.Name}"), Is.Empty, $"Shake It Off {shake.At:F1}");
                foreach (var same in presses.Where(p => p.Fits).GroupBy(p => (p.Seat, Action: MitButton.AtLevel(p.Line.Button.ActionOf((byte)p.Job), level))))
                {
                    var recast = MitSchedule.RecastOf(party.First(p => p.Seat == same.Key.Seat).Job, level, same.Key.Action);
                    // A shield often goes up long before the hit it is for.
                    var hits = same.OrderBy(p => p.HitAt).ToList();
                    // A button with two charges may go twice in a row, then only as fast as they come back.
                    for (var i = 0; i < hits.Count; i++)
                        for (var j = 0; j <= i - recast.Charges; j++)
                            Assert.That(MathF.Max(hits[i].HitAt - hits[j].HitAt, hits[i].Line.Button.IsShield ? hits[i].At - hits[j].At : 0f), Is.GreaterThan((recast.Seconds - 3f) * (i - j - recast.Charges + 1)), $"{plan.Name}: {same.Key.Seat}'s {Natives.Data.ActionName(same.Key.Action)} at {hits[j].At} and {hits[i].At}");
                }
            }
    }

    private static IEnumerable<TestCaseData> Points() => Scenarios().SelectMany(s => Enumerable.Range(0, s.StartPoints?.All.Count ?? 1)
        .Select(i => new TestCaseData(s.GetType(), i).SetArgDisplayNames(s.GetType().Name, s.StartPoints?.All[i].Label ?? "Start")));

    // A rotation picked for the start leaves nothing the plan needs of its player on recast, nor their gauge short of it.
    [TestCaseSource(nameof(Points))]
    public void EveryStartHasThePlannedButtonsReady(Type type, int point)
    {
        var problems = new List<string>();
        foreach (var party in Parties(Of(type).Phase.Zone.SeatOrder))
            foreach (var (seat, job) in party)
            {
                FakeGame.Install();
                var scenario = Of(type);
                var pick = new StartPick(point, default);
                if (scenario.StartPoints is { } points) points.Pick = pick;
                foreach (var start in CommonStarts.Of(scenario, job)?.Starts ?? [])
                    ScenarioRun.Execute(type, 0, 1, new ScenarioRunOptions
                    {
                        UserActionsEnabled = true, PlayerRole = seat, Jobs = party.ToDictionary(p => p.Seat, p => p.Job), Rotation = new RunRotation(start.Start, null), Start = scenario.StartPoints is null ? null : pick,
                        StopAt = 0.1f, WriteArtifactsOnFailure = false, Configure = c => { c.MitPlanMode = MitPlanMode.Strict; ((FakePlayerActionState)Natives.PlayerActionState).HasJobGauge = true; },
                        Probe = p => { if (p.Crossed(0.05f)) problems.AddRange(NotReady(p, seat, job).Select(x => $"{job}: {x}")); },
                    });
            }
        Assert.That(problems.Distinct(), Is.Empty);
    }

    private static IEnumerable<string> NotReady(ScenarioProbe p, PartyRole seat, JobId job)
    {
        var scenario = p.Game.ActiveScenario!;
        var zone = scenario.Phase.Zone;
        var (state, level, startsAt) = (Natives.PlayerActionState, Natives.PlayerActionState.Level, scenario.StartPoints?.Start.Start ?? 0f);
        var plan = MitPlans.Chosen(zone, MitPlans.RegionOf(scenario.AiStrats[0]))!;
        var presses = MitSchedule.Of(plan, plan.Of(scenario), scenario.KnownHits!, MitSchedule.PartyOf(p.World), level, startsAt).Where(x => x.Seat == seat && x is { StillUp: false, Fits: true })
            .SelectMany(x => x.Line.Button.Presses[job].Skip(x.From).Select(a => (Action: MitButton.AtLevel(a, level), At: Math.Max(0f, x.At - startsAt), For: x.Row.Hit))).OrderBy(x => x.At).ToList();
        foreach (var same in presses.GroupBy(x => state.RecastGroup(x.Action)))
        {
            var (elapsed, total) = state.Recast(same.Key);
            var recast = MitSchedule.RecastOf(job, level, same.First().Action);
            foreach (var (press, n) in same.Select((x, i) => (x, i + 1)))
                if (total > 0f && Math.Min(elapsed + press.At, recast.Full) + 0.2f < (n > recast.Charges ? recast.Seconds : n * recast.Seconds)) yield return $"{Natives.Data.ActionName(press.Action)} not back for {press.For}";
        }
        if (job == JobId.Scholar && presses.Count(x => x.At < 20f && Natives.Data.Action(x.Action)!.PrimaryCostType == 30) is var spent && JobActions.AetherflowNow < Math.Min(3, spent)) yield return $"{spent} Aetherflow needed, {JobActions.AetherflowNow} there";
    }

    private static readonly JobId[][] Tanks = [[JobId.Warrior, JobId.Paladin], [JobId.DarkKnight, JobId.Gunbreaker], [JobId.Paladin, JobId.DarkKnight], [JobId.Gunbreaker, JobId.Warrior]];
    private static readonly JobId[][] Healers = [[JobId.WhiteMage, JobId.Scholar], [JobId.Astrologian, JobId.Sage], [JobId.WhiteMage, JobId.Sage], [JobId.Astrologian, JobId.Scholar], [JobId.WhiteMage, JobId.Astrologian], [JobId.Sage, JobId.Scholar]];
    private static readonly JobId[] Melees = [JobId.Dragoon, JobId.Monk, JobId.Ninja, JobId.Samurai, JobId.Reaper, JobId.Viper];
    private static readonly JobId[] Ranged = [JobId.Bard, JobId.Machinist, JobId.Dancer];
    private static readonly JobId[] Casters = [JobId.BlackMage, JobId.Summoner, JobId.RedMage, JobId.Pictomancer];

    // Every job at least once, every healer pair.
    internal static IEnumerable<IReadOnlyList<(PartyRole Seat, JobId Job)>> Parties(IReadOnlyList<PartyRole> seats)
        => Enumerable.Range(0, 12).Select(i => (IReadOnlyList<(PartyRole, JobId)>)seats.Select(seat => (seat, seat switch
        {
            PartyRole.MainTank => Tanks[i % 4][0],
            PartyRole.OffTank => Tanks[i % 4][1],
            PartyRole.RegenHealer => Healers[i % 6][0],
            PartyRole.ShieldHealer => Healers[i % 6][1],
            PartyRole.MeleeDpsA => Melees[i % 6],
            PartyRole.MeleeDpsB => Melees[(i + 1) % 6],
            PartyRole.PhysRangedDps => Ranged[i % 3],
            _ => Casters[i % 4],
        })).ToList());
}
