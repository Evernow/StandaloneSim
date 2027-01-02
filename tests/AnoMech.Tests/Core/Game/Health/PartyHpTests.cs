using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.M12s;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using AnoMech.Scenarios.Top.P6AlphaOmega;
using AnoMech.Scenarios.Umad.P4KefkaSays;
using AnoMech.Scenarios.Umad.P5Kefka;
using AnoMech.Scenarios.Uwu.UltimateAnnihilation;

namespace AnoMech.Tests;

// The party's HP goes up and down as it does for real groups.
public class PartyHpTests
{
    // Of their max HP, what a hit leaves most people with who aren't tanks.
    private static readonly Dictionary<string, Dictionary<uint, float>> Left = new()
    {
        ["Fru"] = new()
        {
            [40145] = 0.85f, [40149] = 0.59f, [40156] = 0.54f, [40167] = 0.58f, [40170] = 0.81f, [40174] = 0.85f, [40188] = 0.65f, [40197] = 0.45f,
            [40206] = 0.53f, [40209] = 0.76f, [40211] = 0.52f, [40212] = 0.46f, [40217] = 0.45f, [40222] = 0.65f, [40226] = 0.42f, [40239] = 0.48f,
            [40250] = 0.39f, [40266] = 0.57f, [40271] = 0.70f, [40274] = 0.70f, [40277] = 0.68f, [40282] = 0.48f, [40298] = 0.45f, [40306] = 0.49f,
            [40311] = 0.57f, [40312] = 0.55f, [40317] = 0.70f, [40318] = 0.69f, [40326] = 0.40f, [40333] = 0.45f,
        },
        ["Umad"] = new()
        {
            [47778] = 0.60f, [47783] = 0.58f, [47804] = 0.48f, [47805] = 0.45f, [47808] = 0.43f, [47809] = 0.45f, [47810] = 0.43f, [47844] = 0.58f,
            [47850] = 0.48f, [47851] = 0.43f, [47856] = 0.40f, [47858] = 0.59f, [47866] = 0.76f, [47875] = 0.54f, [47892] = 0.45f, [47897] = 0.52f,
            [47904] = 0.52f, [47905] = 0.47f, [47925] = 0.40f, [47926] = 0.47f, [47929] = 0.54f, [47935] = 0.44f, [47939] = 0.46f, [47940] = 0.48f,
            [47941] = 0.48f, [47956] = 0.57f, [49738] = 0.42f, [50722] = 0.43f, [50772] = 0.76f, [50773] = 0.75f,
        },
        ["M12s"] = new()
        {
            [44489] = 0.51f, [46230] = 0.29f, [46237] = 0.62f, [46248] = 0.49f, [46250] = 0.37f, [46254] = 0.35f, [46260] = 0.52f, [46292] = 0.53f,
            [46293] = 0.51f, [46295] = 0.48f, [46302] = 0.41f, [46304] = 0.40f, [46309] = 0.87f, [46312] = 0.55f, [46322] = 0.51f, [46330] = 0.63f,
            [46334] = 0.41f, [46345] = 0.45f, [46360] = 0.61f, [46361] = 0.61f, [46376] = 0.52f, [46381] = 0.57f, [46387] = 0.46f, [47545] = 0.63f,
            [47558] = 0.41f, [47577] = 0.37f, [48733] = 0.52f,
        },
        ["Top"] = new()
        {
            [31492] = 0.59f, [31493] = 0.74f, [31502] = 0.72f, [31503] = 0.74f, [31505] = 0.57f, [31524] = 0.44f, [31535] = 0.73f, [31536] = 0.45f,
            [31538] = 0.80f, [31573] = 0.47f, [31574] = 0.77f, [31575] = 0.80f, [31588] = 0.43f, [31597] = 0.47f, [31604] = 0.37f, [31612] = 0.34f,
            [31614] = 0.78f, [31615] = 0.55f, [31624] = 0.50f, [31626] = 0.53f, [31649] = 0.33f, [31656] = 0.39f, [31658] = 0.35f, [31659] = 0.42f,
            [31670] = 0.38f, [32626] = 0.46f, [32699] = 0.47f, [32788] = 0.49f, [32789] = 0.64f, [33041] = 0.55f,
        },
        ["Tea"] = new()
        {
            [18469] = 0.48f, [18470] = 0.45f, [18484] = 0.57f, [18487] = 0.00f, [18496] = 0.55f, [18497] = 0.61f, [18516] = 0.46f, [18524] = 0.81f,
            [18529] = 0.39f, [18530] = 0.50f, [18539] = 0.44f, [18540] = 0.70f, [18550] = 0.44f, [18551] = 0.69f, [18554] = 0.27f, [18565] = 0.61f,
            [18572] = 0.76f, [18573] = 0.72f, [18580] = 0.46f, [18870] = 0.62f, [18882] = 0.62f, [18883] = 0.51f, [19025] = 0.32f, [19075] = 0.36f,
            [19279] = 0.61f,
        },
        ["Uwu"] = new()
        {
            [11074] = 0.50f, [11080] = 0.74f, [11092] = 0.46f, [11093] = 0.30f, [11101] = 0.64f, [11102] = 0.34f, [11110] = 0.78f, [11130] = 0.68f,
            [11143] = 0.39f, [11145] = 0.51f, [11147] = 0.29f, [11152] = 0.32f, [11189] = 0.56f,
        },
        ["Ucob"] = new()
        {
            [9900] = 0.45f, [9905] = 0.77f, [9912] = 0.64f, [9914] = 0.45f, [9917] = 0.49f, [9918] = 0.83f, [9920] = 0.49f, [9925] = 0.80f,
            [9937] = 0.44f, [9938] = 0.49f, [9939] = 0.59f, [9942] = 0.41f, [9946] = 0.51f, [9948] = 0.60f, [9950] = 0.46f, [9964] = 0.44f,
        },
    };

    private static IEnumerable<TestCaseData> Fights() => Left.Keys.Select(f => new TestCaseData(f).SetArgDisplayNames($"{f}Phases"));

    private sealed record Blow(int Run, float Time, uint Action, PartyRole Who, float Took, float Left);

    private static (List<Blow> Blows, List<(int Run, float Time)> Heals) Play(string fight)
    {
        var blows = new List<Blow>();
        var heals = new List<(int, float)>();
        var run = 0;
        foreach (var type in MitPlanTests.Scenarios().Select(s => s.GetType()).Where(t => t.Namespace!.Contains($".{fight}")))
            for (var seed = 1; seed <= 2; seed++)
            {
                var (hooked, mine) = (false, ++run);
                Func<float> clock = () => 0f;
                void Press(BotHands who, uint action)
                {
                    if (who.Seat.Role is PartyRole.RegenHealer && Potencies.For(who.Seat.ClassJob, action, FightLevel.Now) is { } row && (row.Cure > 0 || row.Hot > 0)) heals.Add((mine, clock()));
                }
                BotHands.Pressed += Press;
                ScenarioRun.Execute(type, 0, seed, new ScenarioRunOptions
                {
                    UserActionsEnabled = true, WriteArtifactsOnFailure = false, Configure = c => c.MitPlanMode = MitPlanMode.Flexible,
                    Probe = p =>
                    {
                        if (hooked || p.World.Party.Health is not { } health) return;
                        hooked = true;
                        clock = () => p.World.Events.Elapsed;
                        health.Taken += h =>
                        {
                            if (h.Raw > 0 && h.Who.Vitals is { } its) blows.Add(new(mine, clock(), h.ActionId, ((ISimPartyMember)h.Who).Role, (h.HpBefore - (float)h.HpAfter) / its.Max, h.HpAfter / (float)its.Max));
                        };
                    },
                });
                BotHands.Pressed -= Press;
            }
        return (blows, heals);
    }

    private static float Middle(IEnumerable<float> of, double at = 0.5) => of.Order().ToList() is { Count: > 0 } all ? all[(int)(at * (all.Count - 1))] : 0f;

    [TestCaseSource(nameof(Fights))]
    public void TheBotsTakeAndHealHitsAsPeopleDo(string fight)
    {
        var (blows, heals) = Play(fight);

        var hits = blows.Where(b => b.Who is not (PartyRole.MainTank or PartyRole.OffTank) && Left[fight].ContainsKey(b.Action) && b.Left > 0.005f).GroupBy(b => b.Action).Where(g => g.Count() >= 5)
            .Select(g => (Action: g.Key, Here: Middle(g.Select(b => b.Left)), Real: Left[fight][g.Key])).ToList();
        var off = hits.Average(h => h.Here - h.Real);
        TestContext.Out.WriteLine($"{hits.Count} hits leave them {off:+0.0%;-0.0%} HP; {string.Join(", ", hits.OrderByDescending(h => MathF.Abs(h.Here - h.Real)).Take(6).Select(h => $"{h.Action} {h.Here:P0} for {h.Real:P0}"))}");

        // From a hit on most of them, with a while until the next, to the pure healer's next heal: the other one's shields are for the next hit.
        var waits = new List<float>();
        // A bleed's next tick is nothing new, and in a quick series they are at it already.
        foreach (var run in blows.Where(b => b.Action != 0).GroupBy(b => b.Run))
        {
            var moments = run.OrderBy(b => b.Time).Aggregate(new List<List<Blow>>(), (all, b) => { if (all.Count == 0 || b.Time - all[^1][0].Time > 0.7f) all.Add([]); all[^1].Add(b); return all; });
            for (var i = 0; i < moments.Count; i++)
            {
                if (i > 0 && moments[i][0].Time - moments[i - 1][0].Time < 1.6f) continue;
                if (moments[i].Where(b => b.Took > 0.25f).Select(b => b.Who).Distinct().Count() < 6 || i + 1 < moments.Count && moments[i + 1][0].Time - moments[i][0].Time < 6f) continue;
                if (heals.Where(h => h.Run == run.Key && h.Time > moments[i][0].Time && h.Time < moments[i][0].Time + 9f).Select(h => h.Time - moments[i][0].Time).DefaultIfEmpty(-1f).Min() is var wait and > 0f) waits.Add(wait);
            }
        }
        TestContext.Out.WriteLine($"{waits.Count} heals after {Middle(waits, 0.1):F1} / {Middle(waits, 0.25):F1} / {Middle(waits):F1} / {Middle(waits, 0.75):F1} s");

        Assert.Multiple(() =>
        {
            Assert.That(hits, Has.Count.GreaterThanOrEqualTo(4));
            // More than real groups, who leave out parts of a sheet.
            Assert.That(off, Is.InRange(-0.08f, 0.13f), "HP left after a hit");
            if (waits.Count < 8) return;
            Assert.That(Middle(waits, 0.25), Is.GreaterThan(0.7f), $"they don't heal the moment it lands: {string.Join(" ", waits.Order().Select(w => $"{w:F1}"))}");
            Assert.That(Middle(waits), Is.LessThan(4f), "nor leave everyone waiting");
            Assert.That(Middle(waits, 0.75) - Middle(waits, 0.25), Is.GreaterThan(0.6f), "and not the same every time");
        });
    }

    // What one hit does to casters and healers, next to what it does to the other damage dealers, before anything they have up.
    [TestCase(typeof(FruP3ApocalypseScenario))]
    [TestCase(typeof(TopP6AlphaOmegaScenario))]
    [TestCase(typeof(M12sP2LindwurmIIScenario))]
    [TestCase(typeof(UmadP4KefkaSaysScenario))]
    public void NobodyHealsAHitBeforeTheyCanHaveSeenIt(Type type)
    {
        var tooSoon = new List<string>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var (hooked, now) = (false, 0f);
            var presses = new List<(PartyRole Who, uint Action, float At)>();
            var (hurt, before) = (new List<(PartyRole Who, float At, float Took)>(), new List<float>());
            void Press(BotHands who, uint action)
            {
                if (BotHands.CastTime(action) == 0f && Potencies.For(who.Seat.ClassJob, action, FightLevel.Now) is { Cure: > 0, Barrier: 0 }) presses.Add((who.Seat.Role, action, now));
            }
            BotHands.Pressed += Press;
            try
            {
                MitPlanTests.Play(type, 0, seed, MitPlanMode.Flexible, p =>
                {
                    now = p.World.Events.Elapsed;
                    if (hooked || p.World.Party.Health is not { } health) return;
                    hooked = true;
                    health.Taken += h =>
                    {
                        if (h.Raw > 0) before.Add(now);
                        if (h.Raw > 0 && h.Who is ISimPartyMember { Role: not (PartyRole.MainTank or PartyRole.OffTank) } who) hurt.Add((who.Role, now, (h.HpBefore - (float)h.HpAfter) / h.Who.Vitals!.Max));
                    };
                });
            }
            finally { BotHands.Pressed -= Press; }
            // Only a hit on its own: in a quick series they are still healing the one before.
            foreach (var hit in hurt.Where(h => h.Took > 0.2f).GroupBy(h => h.At).Where(g => g.Count() >= 5 && before.Count(at => at < g.Key && at > g.Key - 3f) < 3))
                tooSoon.AddRange(presses.Where(p => p.At > hit.Key - 0.3f && p.At < hit.Key + 0.12f).Select(p => $"seed {seed}: {p.Who} {p.Action} {p.At - hit.Key:+0.00;-0.00} s from the hit at {hit.Key:F1}"));
        }

        Assert.That(tooSoon, Is.Empty);
    }

    [TestCase("Fru", 0.944f, 1.059f)]
    [TestCase("M12s", 0.924f, 1.075f)]
    [TestCase("Tea", 0.946f, null)]
    [TestCase("Top", 0.932f, null)]
    [TestCase("Umad", 0.929f, null)]
    [TestCase("Ucob", 0.941f, null)]
    [TestCase("Uwu", 0.933f, null)]
    public void AHitHurtsEachArmourAsMuchAsItReallyDoes(string fight, float magic, float? physical)
    {
        var (spells, blows) = (new List<float>(), new List<float>());
        foreach (var type in MitPlanTests.Scenarios().Select(s => s.GetType()).Where(t => t.Namespace!.Contains($".{fight}")))
        {
            var hits = new List<(float Time, uint Action, JobId Job, uint Raw)>();
            var hooked = false;
            MitPlanTests.Play(type, 0, 1, MitPlanMode.Flexible, p =>
            {
                if (hooked || p.World.Party.Health is not { } health) return;
                hooked = true;
                health.Taken += h => hits.Add((p.World.Events.Elapsed, h.ActionId, (JobId)((ISimPartyMember)h.Who).ClassJob, h.Raw));
            });
            foreach (var at in hits.Where(h => h is { Raw: > 0, Action: not (0 or SimCharacterDeathExtensions.Environment) }).GroupBy(h => (h.Action, MathF.Round(h.Time, 1))))
            {
                var (cloth, light) = (at.Where(h => Wears(h.Job) is "cloth").ToList(), at.Where(h => Wears(h.Job) is "light").ToList());
                if (cloth.Count == 0 || light.Count == 0) continue;
                var kind = DamageType.Of(Natives.Data.Action(at.Key.Action));
                if (kind.IsMagic) spells.Add((float)(cloth.Average(h => h.Raw) / light.Average(h => h.Raw)));
                if (kind.IsPhysical) blows.Add((float)(cloth.Average(h => h.Raw) / light.Average(h => h.Raw)));
            }
        }
        TestContext.Out.WriteLine($"{spells.Count} spells {Middle(spells):F3}, {blows.Count} blows {Middle(blows):F3}");
        Assert.Multiple(() =>
        {
            Assert.That(spells, Has.Count.GreaterThan(3));
            Assert.That(Middle(spells), Is.EqualTo(magic).Within(0.01f), "magic");
            if (physical is { } real) Assert.That(Middle(blows), Is.EqualTo(real).Within(0.015f), "physical");
        });
    }

    private static string Wears(JobId job) => job switch
    {
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage or JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => "cloth",
        JobId.Monk or JobId.Samurai or JobId.Ninja or JobId.Viper or JobId.Bard or JobId.Machinist or JobId.Dancer => "light",
        _ => "",
    };

    // What each debuff takes every three seconds from someone with nothing up, tanks last.
    private static IEnumerable<TestCaseData> Drains()
    {
        TestCaseData Of(Type type, int others, int tanks, params ushort[] debuffs) => new TestCaseData(type, debuffs, others, tanks).SetArgDisplayNames(type.Name, debuffs[0].ToString());
        yield return Of(typeof(FruP1FatebreakerScenario), 84_700, 54_000, 2951);
        yield return Of(typeof(TeaP2BjCcScenario), 680, 680, 2222, 2223, 2137, 2138);
        yield return Of(typeof(UltimateAnnihilationScenario), 790, 790, 1578);
    }

    [TestCaseSource(nameof(Drains))]
    public void ADebuffDrainsWhoeverHasIt(Type type, ushort[] debuffs, int others, int tanks)
    {
        var since = new Dictionary<SimCharacter, float>();
        var (drained, missed, wrong) = (0, new List<string>(), new List<string>());
        var hooked = false;
        for (var seed = 1; seed <= 2; seed++)
        {
            since.Clear();
            hooked = false;
            MitPlanTests.Play(type, 0, seed, MitPlanMode.Flexible, p =>
            {
                foreach (var (role, member) in p.World.Party.FilledSlots())
                    if (!member.IsAlive() || !debuffs.Any(d => member.HasStatus(d))) since.Remove(member);
                    else if (!since.TryAdd(member, p.Time) && p.Time - since[member] > 4.5f)
                    {
                        missed.Add($"seed {seed} {p.Time:F0} {role}");
                        since[member] = p.Time;
                    }
                if (hooked || p.World.Party.Health is not { } health) return;
                hooked = true;
                health.Taken += hit =>
                {
                    if (hit.ActionId != SimCharacterDeathExtensions.Environment || !since.ContainsKey(hit.Who)) return;
                    since[hit.Who] = p.Time;
                    drained++;
                    var role = ((ISimPartyMember)hit.Who).Role;
                    var right = role is PartyRole.MainTank or PartyRole.OffTank ? tanks : others;
                    if (MathF.Abs(hit.Raw / (float)right - 1f) > 0.06f) wrong.Add($"{role} {hit.Raw} for {right}");
                };
            });
        }
        Assert.Multiple(() =>
        {
            Assert.That(drained, Is.GreaterThan(0));
            Assert.That(missed, Is.Empty);
            Assert.That(wrong, Is.Empty);
        });
    }

    // Everything on the sheet, whatever part of the groups uses it there.
    [TestCaseSource(typeof(MitPlanTests), nameof(MitPlanTests.Types))]
    public void BotsPressAllThatIsOnTheSheet(Type type)
    {
        var (asked, pressed, left, forSeveral) = (0, 0, new List<string>(), new List<string>());
        for (var seed = 1; seed <= 2; seed++)
        {
            var presses = new List<(PartyRole Who, uint Action, float At)>();
            IReadOnlyList<MitPress>? plan = null;
            var (now, level) = (0f, 0);
            void Press(BotHands who, uint action) => presses.Add((who.Seat.Role, action, now));
            BotHands.Pressed += Press;
            // Another region's sheet too, where there is one.
            var strat = seed == 2 && MitPlanTests.Scenarios().Single(s => s.GetType() == type).AiStrats.Count > 2 ? 1 : 0;
            MitPlanTests.Play(type, strat, seed, MitPlanMode.Flexible, p =>
            {
                now = p.World.Events.Elapsed;
                if (plan is not null || p.World.Party.Health is null || p.Game.LastRun?.Scenario is not { KnownHits: { } known } its) return;
                var sheet = MitPlans.Chosen(its.Phase.Zone, MitPlans.RegionOf(its.AiStrats[strat]))!;
                level = FightLevel.Now;
                plan = MitSchedule.Of(sheet, sheet.Of(its), known, MitSchedule.PartyOf(p.World), FightLevel.Now, its.StartPoints?.Start.Start ?? 0f).ToList();
            });
            BotHands.Pressed -= Press;
            // Still up, from a press that was first for a hit where it isn't on the sheet.
            bool ForAnExtra(MitPress i) => plan!.Any(p => p is { StillUp: false, Line.Extra: true } && p.Seat == i.Seat && p.Line.Button == i.Line.Button && p.At == i.At);
            foreach (var it in plan!.Where(i => i is { Fits: true, Line.Extra: false, Line.Instead: false } && (!i.StillUp || ForAnExtra(i)) && i.HitAt < now - (i.Line.Button.IsHeal ? 12f : 0f) && i.Line.Button.Reach is MitReach.Party or MitReach.Boss))
            {
                asked++;
                var actions = it.Line.Button.Presses[it.Job].SelectMany(a => new[] { a, MitButton.AtLevel(a, level) }).ToHashSet();
                if (presses.Any(x => x.Who == it.Seat && actions.Contains(x.Action) && x.At > it.At - 20f && x.At < it.HitAt + (it.Line.Button.IsHeal ? 12f : 0.5f))) pressed++;
                else (ForAnExtra(it) ? forSeveral : left).Add($"seed {seed} {it.HitAt:F0} {it.Seat} {it.Line.Button.Name}");
            }
        }
        TestContext.Out.WriteLine($"{pressed} of {asked}; not {string.Join("; ", left)}");
        Assert.Multiple(() =>
        {
            // Someone held or sent away can't.
            Assert.That(asked - pressed, Is.LessThanOrEqualTo(MathF.Max(3f, asked * 0.05f)), string.Join("; ", left.Take(8)));
            Assert.That(forSeveral, Is.Empty);
        });
    }

    // Every fourth spell of the healers is cut short by a step aside, too small to take them off their spot.
    [TestCaseSource(typeof(MitPlanTests), nameof(MitPlanTests.Types))]
    public void ASpellCutShortIsTriedAgain(Type type)
    {
        var (casts, now, level) = (0, 0f, 0);
        var aside = new Dictionary<SimCharacter, float>();
        var toCut = new List<(SimCharacter Body, float At)>();
        var presses = new List<(PartyRole Who, uint Action, float At)>();
        var begun = new Dictionary<SimCharacter, (PartyRole Who, uint Action)>();
        var cut = new List<(PartyRole Who, uint Action, float At)>();
        var starts = new List<(PartyRole Who, uint Action, float At)>();
        IReadOnlyList<MitPress>? plan = null;
        void Press(BotHands who, uint action) => presses.Add((who.Seat.Role, action, now));
        void Begin(BotHands who, uint action)
        {
            begun[who.Body] = (who.Seat.Role, action);
            starts.Add((who.Seat.Role, action, now));
            if (who.Body is SimPartyNpc && ++casts % 4 == 0) toCut.Add((who.Body, now + 0.6f));
        }
        BotHands.Pressed += Press;
        BotHands.Began += Begin;
        ScenarioRun run;
        try
        {
            run = MitPlanTests.Play(type, 0, 1, MitPlanMode.Strict, p =>
            {
                now = p.World.Events.Elapsed;
                foreach (var (body, _) in toCut.Where(c => c.At <= now).ToList())
                {
                    body.MoveTo(body.Position + new Vector3(aside[body] = -aside.GetValueOrDefault(body, 0.25f), 0f, 0f));
                    cut.Add((begun[body].Who, begun[body].Action, now));
                }
                toCut.RemoveAll(c => c.At <= now);
                if (plan is not null || p.World.Party.Health is null || p.Game.LastRun?.Scenario is not { KnownHits: { } known } its) return;
                level = FightLevel.Now;
                var sheet = MitPlans.Chosen(its.Phase.Zone, MitPlans.RegionOf(its.AiStrats[0]))!;
                plan = MitSchedule.Of(sheet, sheet.Of(its), known, MitSchedule.PartyOf(p.World), level, its.StartPoints?.Start.Start ?? 0f).ToList();
            });
        }
        finally
        {
            BotHands.Pressed -= Press;
            BotHands.Began -= Begin;
        }
        // Not done with it before, and with time for another one before the hit it was for.
        bool Done(MitPress i, float by) => presses.Any(x => x.Who == i.Seat && x.Action == MitButton.AtLevel(i.Line.Button.Presses[i.Job][^1], level) && x.At > i.At - 10f && x.At < by);
        var due = cut.SelectMany(c => plan!.Where(i => !i.Line.Extra && i.Seat == c.Who && i.At < c.At + 3f && i.HitAt > c.At + 3.5f && !Done(i, c.At) && i.Line.Button.Presses[i.Job].Any(a => MitButton.AtLevel(a, level) == c.Action)).Take(1).Select(i => (Cut: c, For: i))).ToList();
        // A mechanic may stop the next try as well.
        var never = due.Where(d => !starts.Concat(presses).Any(x => x.Who == d.Cut.Who && x.Action == d.Cut.Action && x.At > d.Cut.At && x.At < d.For.HitAt + (d.For.Line.Button.IsHeal ? 12f : 0.5f))).ToList();
        // What they do next, whatever it is.
        var after = cut.Select(c => starts.Concat(presses).Where(x => x.Who == c.Who && x.At > c.At).Select(x => x.At - c.At).DefaultIfEmpty(99f).Min()).Order().ToList();
        TestContext.Out.WriteLine($"{cut.Count} cut, {due.Count} of them on the sheet; the next one {string.Join(" ", after.Select(a => $"{a:F1}"))} s later");
        Assert.Multiple(() =>
        {
            if (cut.Count > 3) Assert.That(Middle(after), Is.InRange(0.3f, 1.5f), "they go on soon, and not in an instant");
            Assert.That(never.Select(n => $"{n.Cut.At:F1} {n.Cut.Who} {n.For.Line.Button.Name} at {n.For.At:F1} for {n.For.HitAt:F1}, pressed {string.Join(" ", presses.Where(x => x.Who == n.Cut.Who && x.At > n.Cut.At - 8f && x.At < n.For.HitAt + 1f).Select(x => $"{x.Action}@{x.At:F1}"))}"), Is.Empty);
            Assert.That(string.Join("; ", run.Deaths.Where(d => d.Cause.Contains("no HP left") || d.Cause.Contains("not up")).Select(d => $"{d.Time:F1} {d.Role}: {d.Cause}")), Is.Empty);
        });
    }

    // Seraphism makes a scholar's party shield one without a cast time.
    [Test]
    public void AScholarNeverCastsTheirPartyShieldDuringSeraphism()
    {
        var (instant, cast) = (0, new List<string>());
        var clock = 0f;
        void Press(BotHands who, uint action) => instant += action == Accession && who.Body.HasStatus(Seraphism) ? 1 : 0;
        void Begin(BotHands who, uint action)
        {
            if (action == Concitation && who.Body.HasStatus(Seraphism)) cast.Add($"{clock:F1}");
        }
        BotHands.Pressed += Press;
        BotHands.Began += Begin;
        try
        {
            for (var seed = 1; seed <= 3; seed++) MitPlanTests.Play(typeof(UmadP5KefkaScenario), 0, seed, MitPlanMode.Flexible, p => clock = p.Time);
        }
        finally
        {
            BotHands.Pressed -= Press;
            BotHands.Began -= Begin;
        }
        Assert.Multiple(() =>
        {
            Assert.That(cast, Is.Empty);
            Assert.That(instant, Is.GreaterThan(1));
        });
    }

    private const uint Concitation = 37013, Accession = 37016;
    private const ushort Seraphism = 3884;

    // Of two bosses side by side, what weakens one has to be on the one that hits.
    [TestCase(typeof(FruP4CrystallizeTimeScenario))]
    [TestCase(typeof(TeaP2BjCcScenario))]
    public void WhatTheBotsPutOnABossWeakensItsHit(Type type)
    {
        ushort[] weakens = [1193, 1195, 1203];
        var (right, wrong, hooked) = (0, new List<string>(), false);
        MitPlanTests.Play(type, 0, 1, MitPlanMode.Flexible, p =>
        {
            var casters = p.World.Children.OfType<SimEnemy>().Where(e => e.IsCasting).ToDictionary(e => e, e => e.Casting.ActionId);
            foreach (var (boss, action) in casters) lastCast[action] = boss;
            if (hooked || p.World.Party.Health is not { } health) return;
            hooked = true;
            health.Taken += h =>
            {
                if (h.ActionId == EdgeOfOblivion || !lastCast.TryGetValue(h.ActionId, out var boss)) return;
                foreach (var it in weakens.Where(w => p.World.Children.OfType<SimEnemy>().Any(e => e.HasStatus(w))))
                    if (boss.HasStatus(it)) right++;
                    else wrong.Add($"{p.Time:F1} {h.ActionId} {it}");
            };
        });
        TestContext.Out.WriteLine($"{right} right; {string.Join("; ", wrong.Distinct())}");
        Assert.That(right, Is.GreaterThan(7));
        Assert.That(wrong, Is.Empty);
    }

    // The fragment's own, which the party keeps alive.
    private const uint EdgeOfOblivion = 40174;
    private readonly Dictionary<uint, SimEnemy> lastCast = [];

    private const uint CrystallizeTime = 40298;

    // A paladin holding Passage of Arms has the others behind them.
    [Test]
    public void PassageOfArmsCoversTheParty([Values(1, 2)] int seed)
    {
        const ushort holding = 1175, covered = 1176;
        var seen = new List<float>();
        foreach (var type in new[] { typeof(TeaP1LivingLiquidScenario), typeof(TeaP3AlexanderPrimeScenario), typeof(TeaP4PerfectAlexanderScenario) })
        {
            var hooked = false;
            MitPlanTests.Play(type, 0, seed, MitPlanMode.Flexible, p =>
            {
                if (hooked || p.World.Party.Health is not { } health) return;
                hooked = true;
                health.Decided += (who, _) =>
                {
                    var alive = p.World.Party.ActiveMembers().Where(m => m.IsAlive()).ToList();
                    if (!alive.Any(m => m.HasStatus(holding)) || ((ISimPartyMember)who).Role is PartyRole.MainTank or PartyRole.OffTank) return;
                    seen.Add(who.HasStatus(covered) ? 1f : 0f);
                };
            });
        }
        TestContext.Out.WriteLine($"{seen.Count(s => s > 0)} of {seen.Count}");
        Assert.That(seen, Has.Count.GreaterThan(5));
        Assert.That(seen.Average(), Is.GreaterThan(0.7f));
    }
}
