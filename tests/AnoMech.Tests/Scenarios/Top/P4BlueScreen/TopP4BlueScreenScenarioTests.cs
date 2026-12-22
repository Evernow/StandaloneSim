using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P4BlueScreen;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Every roll is pinned and the melee LB3 is off. West light party MT (-13.4,-5.5), C (-14.2,0.1),
// RH (-12.3,5.4), M1 (-9.9,9.9); east OT (12.8,-5.2), R (13.8,0), SH (12.3,5.3), M2 (9.4,9.4). The
// stacks are at (-4.8,13.5) and (4.8,13.5).
//
//   23.72 lingering lines aimed at everyone's lineup spot, landing at 28.72; 24.25 proteans.
//   29.20 line stacks on MT (west: MT C RH M1) and OT (east: OT R SH M2).
//   31.36 Wave Repeater's 6y circle; its rings 6-12 at 33.76, 12-18 at 35.81, 18-24 at 37.87.
//   39.30 stacks on M1 and C, both west: M1 crosses east and M2 west.
//   49.55 stacks on R and SH, both east: SH crosses west and M1 east.
public class TopP4BlueScreenScenarioTests
{
    private const int Lpdu = 1;
    private const int JpElemental = 2;

    // LPDU, and JP Elemental with D3 as the physical ranged, line up MT R RH M1 west and OT C SH M2
    // east, so M1 and C (second stacks) and R and SH (third) are one per side and nobody crosses.
    [TestCase(Lpdu)]
    [TestCase(JpElemental)]
    public void LpduLinesPhysRangedUpWestAndSplitsByItsOwnSides(int strat)
    {
        var x = new Dictionary<(float, PartyRole), float>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), strat, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            StopAt = 52f,
            Overrides = o => Pin((TopP4BlueScreenStateOverrides)o),
            Probe = p =>
            {
                foreach (var time in new[] { 20f, 39.2f, 49.4f })
                    if (p.Crossed(time))
                        foreach (var role in PerRole.All)
                            if (p.Member(role) is { } member) x[(time, role)] = member.Position.X;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(x[(20f, PhysRangedDps)], Is.LessThan(-10f), "R lines up west");
            Assert.That(x[(20f, CasterDps)], Is.GreaterThan(10f), "C lines up east");
            foreach (var time in new[] { 39.2f, 49.4f })
            {
                foreach (var role in new[] { MainTank, PhysRangedDps, RegenHealer, MeleeDpsA })
                    Assert.That(x[(time, role)], Is.LessThan(0f), $"{role} stacks west at {time}");
                foreach (var role in new[] { OffTank, CasterDps, ShieldHealer, MeleeDpsB })
                    Assert.That(x[(time, role)], Is.GreaterThan(0f), $"{role} stacks east at {time}");
            }
        });
    }

    // "Both on one side (flex)" has to put both stacks on one of LPDU's own sides, so two players cross.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(6)]
    public void LpduFlexSettingAlwaysMakesSomeoneCross(int seed)
    {
        var lineup = new Dictionary<PartyRole, bool>();
        var crossed = 0;
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), Lpdu, seed, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            StopAt = 30f,
            Overrides = o => ((TopP4BlueScreenStateOverrides)o).FirstStacks = StackSplit.OneSide,
            Probe = p =>
            {
                if (p.Crossed(20f))
                    foreach (var role in PerRole.All)
                        if (p.Member(role) is { } member) lineup[role] = member.Position.X < 0f;
                if (p.Crossed(29.1f))
                    foreach (var role in PerRole.All)
                        if (p.Member(role) is { } member && (member.Position.X < 0f) != lineup[role]) crossed++;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(crossed, Is.EqualTo(2));
    }

    private static readonly Vector2 OutsideArena = new(0, 20.5f);
    private const float BossHitboxRadius = 12.5f;

    internal static void Pin(TopP4BlueScreenStateOverrides o)
    {
        o.StackTargets = [[MainTank, OffTank], [MeleeDpsA, CasterDps], [PhysRangedDps, ShieldHealer]];
        o.SynchronizationDebuggers = [MainTank, ShieldHealer, MeleeDpsB, CasterDps];
        o.MeleeLimitBreakTiming = LimitBreakTiming.Off;
    }

    private static NegativeRun<TopP4BlueScreenScenario> BlueScreen(PartyRole player)
        => Negative<TopP4BlueScreenScenario>(player).Overrides<TopP4BlueScreenStateOverrides>(Pin);

    [Test]
    public void DiesWalkingIntoWall()
        => BlueScreen(RegenHealer)
            .TeleportAt(5f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer);

    [Test]
    public void DiesStandingInOwnLingeringLine()
        => BlueScreen(RegenHealer)
            .FreezeAt(23.9f)
            .ShouldKill(ActionId.P4WaveCannonProteanAoe, RegenHealer);

    // MT's vacated lineup spot: the line stays where it was aimed.
    [Test]
    public void LingeringLineStaysWhereItWasAimed()
        => BlueScreen(OffTank)
            .TeleportAt(25.0f, to: new(-13.4f, -5.5f))
            .ShouldKill(ActionId.P4WaveCannonProteanAoe, OffTank);

    // On MT's bearing, 7y out: each is in the other's protean.
    [Test]
    public void OverlappingProteansKillBoth()
        => BlueScreen(RegenHealer)
            .TeleportAt(24.0f, to: new(-6.48f, -2.66f))
            .ShouldKill(ActionId.P4WaveCannonProtean, MainTank, RegenHealer);

    // South, between both stacks and clear of every lingering line.
    [Test]
    public void LeavingTheStackKillsTheRest()
        => BlueScreen(PhysRangedDps)
            .TeleportAt(27.5f, to: new(0, 18))
            .ShouldKill(ActionId.P4WaveCannonStack, OffTank, ShieldHealer, MeleeDpsB);

    // After the lingering lines land, inside both stack lines: west has 4 with C, east 5.
    [Test]
    public void StandingInBothStacksDies()
        => BlueScreen(CasterDps)
            .TeleportAt(28.85f, to: new(0, 4))
            .ShouldKill(ActionId.P4WaveCannonStack, CasterDps);

    [Test]
    public void DiesToWaveRepeaterCircle()
        => BlueScreen(MeleeDpsA)
            .TeleportAt(30.5f, to: new(0, 2))
            .ShouldKill(ActionId.WaveRepeater1, MeleeDpsA);

    [Test]
    public void DiesToFirstRing()
        => BlueScreen(MeleeDpsA)
            .TeleportAt(32.5f, to: new(0, 9))
            .ShouldKill(ActionId.WaveRepeater2, MeleeDpsA);

    // After the second proteans, which go out at 34.40.
    [Test]
    public void DiesToSecondRing()
        => BlueScreen(MeleeDpsA)
            .TeleportAt(34.6f, to: new(0, 15))
            .ShouldKill(ActionId.WaveRepeater3, MeleeDpsA);

    [Test]
    public void DiesToThirdRing()
        => BlueScreen(MeleeDpsA)
            .TeleportAt(36.0f, to: new(0, 19))
            .ShouldKill(ActionId.WaveRepeater4, MeleeDpsA);

    // On M1's lineup spot for the second proteans: each is in the other's.
    [Test]
    public void SecondProteansOverlapKillBoth()
        => BlueScreen(RegenHealer)
            .TeleportAt(34.0f, to: new(-9.9f, 9.9f))
            .ShouldKill(ActionId.P4WaveCannonProtean, RegenHealer, MeleeDpsA);

    // MT dies after its marker: its stack still goes off, on someone living. Three are left in the
    // west stack, and an east target doubles the east line, so it kills wherever it lands.
    [Test]
    public void StackOnADeadTargetGoesOnSomeoneLiving()
        => BlueScreen(RegenHealer)
            .At(28f, p => p.Member(MainTank)?.Die(SimCharacterDeathExtensions.Environment, "test"))
            .Seed(1)
            .ShouldKill(TheEnvironment, MainTank)
            .ShouldKillSomeone(ActionId.P4WaveCannonStack);

    [Test]
    public void BotsKeepOutOfTheBossHitboxButUnderTheRepeater()
    {
        var closest = new Dictionary<PartyRole, (float Distance, float At)>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 2, new ScenarioRunOptions
        {
            PlayerRole = RegenHealer,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP4BlueScreenStateOverrides)o),
            Probe = p =>
            {
                if (p.Time is < 4f or > 64.4f or (> 34.4f and < 38.5f)) return;
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OmegaFinal) is not { } boss) return;
                foreach (var role in PerRole.All)
                {
                    if (p.Member(role) is not { } member) continue;
                    var distance = Vector2.Distance(new(member.Position.X, member.Position.Z), new(boss.Position.X, boss.Position.Z));
                    if (!closest.TryGetValue(role, out var c) || distance < c.Distance) closest[role] = (distance, p.Time);
                }
            },
        });

        Assert.That(run.Passed, run.ToString);
        Assert.That(closest.Keys, Is.EquivalentTo(PerRole.All));
        var inside = closest.Where(kv => kv.Value.Distance < BossHitboxRadius).ToList();
        Assert.That(inside, Is.Empty, () => string.Join(", ", inside.Select(kv => $"{kv.Key} {kv.Value.Distance:F2}y at {kv.Value.At:F2}")));
    }

    [Test]
    public void LinesAreTheirOwnHelpersAnimationTarget()
    {
        var rows = new List<Dictionary<string, string>>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = RegenHealer,
            StopAt = 30f,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP4BlueScreenStateOverrides)o),
            Finished = fake => rows.AddRange(fake.Timeline.RunRows),
        });

        Assert.That(run.Passed, run.ToString);
        foreach (var line in new[] { ActionId.P4WaveCannonProtean, ActionId.P4WaveCannonProteanAoe, ActionId.P4WaveCannonStack })
        {
            var effects = Abilities(rows, line);
            Assert.That(effects, Is.Not.Empty, $"{line} went out");
            Assert.That(effects.Where(r => r["target"] != r["actor"]), Is.Empty, $"{line} animates on its own helper");
        }
        var markers = Abilities(rows, ActionId.P4WaveCannonStackTarget);
        Assert.That(markers, Has.Count.EqualTo(2));
        Assert.That(markers.Where(r => r["target"] == r["actor"]), Is.Empty, "the marker plays on its player");
    }

    [Test]
    public void BlueScreenHitsTheWholePartyAndKillsNoOne()
    {
        var rows = new List<Dictionary<string, string>>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 4, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsB,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP4BlueScreenStateOverrides)o),
            Finished = fake => rows.AddRange(fake.Timeline.RunRows),
        });

        Assert.That(run.Passed, run.ToString);
        Assert.That(Abilities(rows, ActionId.BlueScreenAoe).Single()["detail"], Does.StartWith("hits=8"));
    }

    // The bots' jobs make M2 (MNK) the guide's pick over M1 (DRG). It is used on the boss, from
    // wherever M2 stands.
    [TestCase(LimitBreakTiming.PhaseStart, 9.78f)]
    [TestCase(LimitBreakTiming.BlueScreen, 57.03f)]
    public void GuidesMeleeLimitBreakLandsOnTheBoss(LimitBreakTiming timing, float pressedAt)
    {
        var landings = LimitBreakLandings(timing);

        var (at, landing, boss) = landings.Single();
        Assert.That(landing.Role, Is.EqualTo(MeleeDpsB));
        Assert.That(landing.Level, Is.EqualTo(3));
        Assert.That(at, Is.EqualTo(pressedAt + 4.5f - 0.53f).Within(ScenarioRun.FrameSeconds + 1e-3f));
        Assert.That(landing.Aim.Location, Is.Null, "used on a target, not on the ground");
        var toBoss = MathF.Atan2(boss.X - landing.Aim.Origin.X, boss.Z - landing.Aim.Origin.Z);
        Assert.That(MathF.Abs(MathF.IEEERemainder(landing.Aim.Heading - toBoss, MathF.Tau)), Is.LessThan(1e-3f), "aimed at the boss");
    }

    [Test]
    public void TheForcedSeatUsesTheMeleeLimitBreak()
    {
        var landings = LimitBreakLandings(LimitBreakTiming.PhaseStart, by: MeleeDpsA);

        Assert.That(landings.Select(l => (l.Landing.Role, l.Landing.Level)), Is.EqualTo(new[] { (MeleeDpsA, 3) }));
    }

    [Test]
    public void NoMeleeLimitBreakWithoutAMeleeJob()
        => Assert.That(LimitBreakLandings(LimitBreakTiming.PhaseStart, jobs: new() { [MeleeDpsA] = JobId.Bard, [MeleeDpsB] = JobId.Machinist }), Is.Empty);

    [Test]
    public void NoMeleeLimitBreakWhenItIsOff()
        => Assert.That(LimitBreakLandings(LimitBreakTiming.Off), Is.Empty);

    // The caster's own LB3 lands first; the gauge fills again, but only to two bars, so there is no
    // LB3 left for the melee.
    [Test]
    public void AnEarlierLimitBreakCallsOffTheMeleeOne()
    {
        var landings = LimitBreakLandings(LimitBreakTiming.PhaseStart, during: p =>
        {
            if (p.Crossed(1f)) p.World.Party.UseLimitBreak(CasterDps, new Vector3(0f, 0f, 10f), mechanic: true);
            if (p.Crossed(8f)) p.World.Party.LimitBreak.Set(2f);
        });

        Assert.That(landings.Select(l => l.Landing.Role), Is.EqualTo(new[] { CasterDps }));
    }

    // The host's markers swap a target who died for a living player; the peer's shadow follows, once.
    [Test]
    public void ARepickedStackTargetReachesThePeersAi()
    {
        MpMessage? replay = null;
        var updates = new List<MpMessage?>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 5, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            StopAt = 22f,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP4BlueScreenStateOverrides)o),
            Probe = p =>
            {
                var scenario = (TopP4BlueScreenScenario)p.Game.Catalog.Scenarios.Single(s => s is TopP4BlueScreenScenario);
                if (p.Crossed(1f)) replay = scenario.BuildReplayStateMessage();
                if (p.Crossed(5f)) updates.Add(scenario.BuildMidRunUpdateMessage());
                if (p.Crossed(20f)) p.Member(MainTank)?.Die(SimCharacterDeathExtensions.Environment, "test");
                if (p.Crossed(21.5f))
                {
                    updates.Add(scenario.BuildMidRunUpdateMessage());
                    updates.Add(scenario.BuildMidRunUpdateMessage());
                }
            },
        });

        Assert.That(run.Failure, Is.Null);
        Assert.That(updates[0], Is.Null, "nothing to send before the markers");
        var update = updates[1] as TopP4BlueScreenStackTargetsUpdateMessage;
        Assert.That(update, Is.Not.Null);
        Assert.That(update!.Set, Is.Zero);
        Assert.That(update.Targets, Has.Length.EqualTo(2).And.Not.Contains(MainTank).And.Contains(OffTank));
        Assert.That(updates[2], Is.Null, "sent once");

        var msg = (TopP4BlueScreenAiReplayStateMessage)replay!;
        var shadow = TopP4BlueScreenState.FromNetworkReplay(msg.StackTargets, msg.MeleeLimitBreakBy, msg.MeleeLimitBreakTiming)!;
        Assert.That(shadow.StackTargets[0], Is.EqualTo(new[] { MainTank, OffTank }));
        new TopP4BlueScreenScenario().ApplyMidRunUpdate(shadow, update);
        Assert.That(shadow.StackTargets[0], Is.EqualTo(update.Targets));
    }

    [Test]
    public void ReplayStateRefusesWhatNoRollGives()
    {
        PartyRole[] good = [MainTank, OffTank, MeleeDpsA, CasterDps, PhysRangedDps, ShieldHealer];
        Assert.That(TopP4BlueScreenState.FromNetworkReplay(good, MeleeDpsA, LimitBreakTiming.BlueScreen), Is.Not.Null);
        Assert.That(TopP4BlueScreenState.FromNetworkReplay(good[..4], null, LimitBreakTiming.PhaseStart), Is.Null);
        Assert.That(TopP4BlueScreenState.FromNetworkReplay([MainTank, MainTank, .. good[2..]], null, LimitBreakTiming.PhaseStart), Is.Null);
        Assert.That(TopP4BlueScreenState.FromNetworkReplay([(PartyRole)9, .. good[1..]], null, LimitBreakTiming.PhaseStart), Is.Null);
        Assert.That(TopP4BlueScreenState.FromNetworkReplay(good, (PartyRole)9, LimitBreakTiming.PhaseStart), Is.Null);
        Assert.That(TopP4BlueScreenState.FromNetworkReplay(good, null, (LimitBreakTiming)7), Is.Null);
    }

    // Each as it lands, with where the boss stood then.
    private static List<(float At, LimitBreakLanding Landing, Vector3 Boss)> LimitBreakLandings(
        LimitBreakTiming timing, PartyRole? by = null, Dictionary<PartyRole, JobId>? jobs = null, Action<ScenarioProbe>? during = null)
    {
        var landings = new List<(float, LimitBreakLanding, Vector3)>();
        var run = ScenarioRun.Execute(typeof(TopP4BlueScreenScenario), 0, 6, new ScenarioRunOptions
        {
            PlayerRole = RegenHealer,
            WriteArtifactsOnFailure = false,
            Jobs = jobs ?? new Dictionary<PartyRole, JobId>(),
            Overrides = o =>
            {
                var overrides = (TopP4BlueScreenStateOverrides)o;
                Pin(overrides);
                overrides.MeleeLimitBreakTiming = timing;
                overrides.MeleeLimitBreakBy = by;
            },
            Probe = p =>
            {
                if (p.Crossed(0.5f))
                    p.World.OnLimitBreakLanded(landing => landings.Add((p.Time, landing, Boss(p)?.Position ?? Vector3.Zero)));
                during?.Invoke(p);
            },
        });
        Assert.That(run.Passed, run.ToString);
        return landings;
    }

    private static SimEnemy? Boss(ScenarioProbe p)
        => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OmegaFinal);

    private static List<Dictionary<string, string>> Abilities(IEnumerable<Dictionary<string, string>> rows, uint actionId)
        => rows.Where(r => r["kind"] == "ability" && r["id"] == actionId.ToString(CultureInfo.InvariantCulture)).ToList();
}
