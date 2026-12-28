using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Pandora's Box as its own start plays it, 95 s into the phase: cast at 1.51, hits at 13.2. A tank LB3
// reaches the party 1.34 to 2.3 s after its press, and stays 8 s.
public class FruP5PandoraScenarioTests
{
    private const float BoxHits = 13.2f;
    private const float AkhMornHits = 34.47f;
    private const float DiesAt = 268.1f;

    private static float StartOf(P5Practice part) => FruP5PandoraPractice.Of(part).PhaseTime;

    private static NegativeRun<FruP5PandoraScenario> Box(PartyRole player, Action<FruP5PandoraStateOverrides>? pin = null)
        => Negative<FruP5PandoraScenario>(player).Overrides<object>(From(P5Practice.PandorasBox, pin: pin)).FreezeAt(1f);

    // What the client does for a player's: the action's own effects, then what it spends.
    private static void PressLimitBreak(ScenarioProbe p, PartyRole role, int level)
    {
        var user = p.Member(role)!;
        var action = LimitBreakHandler.ActionId(PartyPresets.Standard[(int)role].ClassJob, level);
        JobActions.ApplyEffects(user, action, (ulong)user.GameObjectId, Random.Shared);
        LimitBreakHandler.Resolve(p.World, user, action, level, LimitBreakHandler.Aim(user, null, null));
    }

    [Test]
    public void PandorasBoxKillsEveryoneWithoutATankLimitBreak()
        => Box(MainTank).BlamedOn(MainTank)
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays("You didn't use your limit break for Pandora's Box.");

    [Test]
    public void TheOffTanksLimitBreakIsTheOneThatsMissingWhenItsTheirs()
        => Box(OffTank, o => o.OffTankLimitBreaks = true).BlamedOn(OffTank)
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays("You didn't use your limit break for Pandora's Box.");

    [Test]
    public void ATankWhoDiedBeforePandorasBoxTookItsLimitBreakWithThem([Values(MainTank, OffTank)] PartyRole tank)
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = tank, WriteArtifactsOnFailure = false, Overrides = From(P5Practice.PandorasBox, pin: o => o.OffTankLimitBreaks = tank == OffTank),
            Takeovers = [new Takeover(1f, null), new Takeover(BoxHits - 2.2f, new Vector2(0f, 20.3f))],
        });
        Assert.That(run.FirstReviewProblem(), Is.Null);
        var mistake = run.Review!.Mistakes.Single();
        Assert.That(mistake.By, Is.EqualTo(new[] { tank }));
        Assert.That(Voice.Render(mistake.How, tank, run.Review.Seats), Does.EndWith("You would have had the limit break for Pandora's Box."));
    }

    [TestCase(1.7f, "too early for Pandora's Box.")]
    [TestCase(BoxHits - 1.2f, "too late for Pandora's Box.")]
    public void ALimitBreakPressedAtTheWrongTimeDoesntCoverPandorasBox(float at, string says)
        => Box(MainTank).BlamedOn(MainTank)
            .At(at, p => PressLimitBreak(p, MainTank, 3))
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays(says);

    // The shield reaches two seats before it hits.
    [Test]
    public void ALimitBreakThatReachesOnlySomeOfThePartySavesOnlyThem()
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank, Overrides = From(P5Practice.PandorasBox), WriteArtifactsOnFailure = false, Takeovers = [new Takeover(1f, null)],
            Probe = p => { if (p.Crossed(BoxHits - 1.34f - 0.2f)) PressLimitBreak(p, MainTank, 3); },
        });
        Assert.That(run.Deaths.Where(d => d.ActionId == ActionId.PandorasBox).Select(d => d.Role).Distinct().Count(), Is.InRange(5, 7));
        Assert.That(run.FirstReviewProblem(), Is.Null);
        Assert.That(run.Review!.Mistakes[0].By, Is.EqualTo(new[] { MainTank }));
    }

    // The shield is gone from whoever got it first.
    [TestCase(3.1f)]
    [TestCase(3.5f)]
    public void ALimitBreakWhoseShieldRanOutOnSomeOfThePartyWasTooEarlyForThem(float at)
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank, Overrides = From(P5Practice.PandorasBox), WriteArtifactsOnFailure = false, Takeovers = [new Takeover(1f, null)],
            Probe = p => { if (p.Crossed(at)) PressLimitBreak(p, MainTank, 3); },
        });
        Assert.That(run.Deaths.Where(d => d.ActionId == ActionId.PandorasBox).Select(d => d.Role).Distinct().Count(), Is.InRange(1, 7));
        Assert.That(run.FirstReviewProblem(), Is.Null);
        var (review, mistake) = (run.Review!, run.Review!.Mistakes[0]);
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { MainTank }));
            Assert.That(Voice.Render(mistake.What, MainTank, review.Seats), Is.EqualTo("You used your limit break too early for Pandora's Box."));
            Assert.That(Voice.Render(mistake.How, MainTank, review.Seats), Does.StartWith("Its shield had already run out for you"));
            Assert.That(mistake.Fixes[0].Instead, Does.Contain("wait with it"));
        });
    }

    // Its bar is up when the tank wants to press, and it never lands or lands after the hit. Once it's
    // gone the tank still presses, too late for most.
    [TestCase(MeleeDpsA, 8.5f, 3f)]
    [TestCase(CasterDps, 8.5f, 3f)]
    [TestCase(MeleeDpsA, 9.3f, 0f)]
    public void AnotherLimitBreaksCastKeepsTheTankFromUsingTheirs(PartyRole caster, float at, float cancelledAfter)
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 2, new ScenarioRunOptions
        {
            PlayerRole = caster, Overrides = From(P5Practice.PandorasBox), WriteArtifactsOnFailure = false, Takeovers = [new Takeover(1f, null)],
            Probe = p =>
            {
                if (p.Crossed(at)) Natives.PlayerInput.PressLimitBreakThree((ulong)p.Member(caster)!.GameObjectId, caster == CasterDps ? p.World.Coordinates.ToGlobal(new Vector3()) : null);
                if (cancelledAfter > 0f && p.Crossed(at + cancelledAfter)) ((FakeBattleCharas)Natives.BattleCharas).Player.IsCasting = false;
            },
        });
        Assert.That(run.Deaths.Where(d => d.ActionId == ActionId.PandorasBox).Select(d => d.Role).Distinct().Count(), Is.GreaterThan(4));
        Assert.That(run.FirstReviewProblem(), Is.Null);
        var (review, mistake) = (run.Review!, run.Review!.Mistakes[0]);
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { caster }));
            Assert.That(Voice.Render(mistake.What, caster, review.Seats), Does.StartWith("You started your limit break during Pandora's Box, so the Main Tank").And.EndsWith("couldn't use the tank one in time."));
            Assert.That(mistake.Fixes[0].Instead, Does.StartWith("Leave the limit break alone until Pandora's Box has hit."));
        });
    }

    // The tank is the player here, and presses again and again while somebody else's bar is up.
    [Test]
    public void ThePlayersOwnPressIsRefusedWhileAnotherLimitBreakIsBeingCast()
    {
        var (ordered, presses, taken) = (false, 0, 0);
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 2, new ScenarioRunOptions
        {
            PlayerRole = MainTank, Overrides = From(P5Practice.PandorasBox), WriteArtifactsOnFailure = false, Takeovers = [new Takeover(1f, null)],
            Probe = p =>
            {
                if (p.Crossed(9.3f)) ordered = p.World.Party.UseLimitBreak(MeleeDpsA, p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.Pandora), mechanic: true);
                foreach (var at in new[] { 9.5f, 10.5f, 11.5f, 12.5f })
                    if (p.Crossed(at) && ++presses > 0 && Natives.PlayerInput.PressLimitBreakThree((ulong)p.Member(MainTank)!.GameObjectId, null)) taken++;
            },
        });
        Assert.That((ordered, presses, taken), Is.EqualTo((true, 4, 0)));
        Assert.That(run.FirstReviewProblem(), Is.Null);
        var (review, mistake) = (run.Review!, run.Review!.Mistakes[0]);
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { MeleeDpsA }));
            Assert.That(Voice.Render(mistake.What, MainTank, review.Seats), Does.EndWith("started their limit break during Pandora's Box, so you couldn't use the tank one in time."));
        });
    }

    // Long gone when the tank should press, so it's no excuse.
    [Test]
    public void ABarThatWasGoneInTimeIsntWhyAPlayerNeverPressed()
        => Box(MainTank).BlamedOn(MainTank)
            .At(6f, p => p.Member(MeleeDpsA)!.Casting.NativeCast(LimitBreakHandler.ActionId(PartyPresets.Standard[(int)MeleeDpsA].ClassJob, 3), ActionType.Action, 0f, 4.5f, interruptible: true))
            .At(9f, p => p.Member(MeleeDpsA)!.Casting.Cancel(CastCancelReason.Silent))
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays("You didn't use your limit break for Pandora's Box.");

    [Test]
    public void ATankKeptFromPressingByACancelledLimitBreakPressesOnceItCan()
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsA, Overrides = From(P5Practice.PandorasBox), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (p.Crossed(6.7f)) Natives.PlayerInput.PressLimitBreakThree((ulong)p.Member(MeleeDpsA)!.GameObjectId, null);
                if (p.Crossed(10f)) ((FakeBattleCharas)Natives.BattleCharas).Player.IsCasting = false;
            },
        });
        Assert.That(run.Deaths, Is.Empty);
    }

    [Test]
    public void TheLastStepNamesWhoeverTookTheMeleesLimitBreak()
    {
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = RegenHealer, WriteArtifactsOnFailure = false, Overrides = From(P5Practice.ParadiseLost),
            Takeovers = [new Takeover(13f, null), new Takeover(17f, new Vector2(0f, 20.3f))],
            Probe = p => { if (p.Crossed(14.1f)) PressLimitBreak(p, RegenHealer, 3); },
        });
        var review = run.Review!;
        Assert.That(Voice.Render(review.Steps.Single(s => s.Name == "Paradise Lost").Results[(int)MeleeDpsA], RegenHealer, review.Seats),
            Does.StartWith("You had used the limit break, so the gauge wasn't full for Melee 1"));
    }

    [Test]
    public void SomeoneElsesLimitBreakLeavesNoneForPandorasBox()
        => Negative<FruP5PandoraScenario>(MeleeDpsA).Overrides<object>(From(P5Practice.PandorasBox)).FreezeAt(1f).BlamedOn(MeleeDpsA)
            .At(6f, p => PressLimitBreak(p, MeleeDpsA, 3))
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays("You used your limit break, and Pandora's Box needs a tank's.");

    [Test]
    public void ALimitBreakSpentInAnEarlierMechanicIsWhatKillsThemAtPandorasBox()
        => Negative<FruP5PandoraScenario>(CasterDps).Overrides<object>(From(P5Practice.PolarizingStrikesOne, AfterStart.KeepGoing)).BlamedOn(CasterDps)
            .At(20f, p => PressLimitBreak(p, CasterDps, 2))
            .ShouldKill(ActionId.PandorasBox, PerRole.All)
            .WindowSays("You used your limit break before Pandora's Box.");

    private static IEnumerable<TestCaseData> LaterStarts()
        => Enum.GetValues<P5Practice>().Where(p => p > P5Practice.FulgentBladeOne).Select(p => new TestCaseData(p).SetArgDisplayNames(FruP5PandoraPractice.Of(p).Label));

    private static IReadOnlyList<(float Time, float Hp, float Gauge)> Watch(P5Practice part, AfterStart then)
    {
        var seen = new List<(float, float, float)>();
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            Overrides = From(part, then),
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora) is not { } pandora) return;
                var gauge = Natives.LimitBreak.Read();
                seen.Add((p.Time + StartOf(part), pandora.Dead ? 0f : pandora.HpFraction, gauge is { BarUnits: > 0 } bars ? (float)bars.CurrentUnits / bars.BarUnits : 0f));
            },
        });
        Assert.That(run.Passed, run.ToString);
        return seen;
    }

    // Retail's: the party can act 5.5 s before her first cast, and hit her a moment later.
    [Test]
    public void ThePhaseOpensAsTheCutsceneEnds([Values(P5Practice.WholePhase, P5Practice.FulgentBladeOne)] P5Practice start)
    {
        (float? targetable, float? casts) = (null, null);
        List<PullHit> swings = [];
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = 7f, Overrides = From(start),
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora) is not { } pandora) return;
                if (pandora.Targetable) targetable ??= p.Time;
                if (pandora is { IsCasting: true, CastActionId: ActionId.FulgentBlade }) casts ??= p.Time;
                if (p.Crossed(6.9f)) swings = p.World.SimEvents.Recorder!.Pull.HitsOf(ActionId.PandoraAutoAttack).ToList();
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(targetable, Is.EqualTo(0.24f).Within(0.05f), "she can be hit");
            Assert.That(casts, Is.EqualTo(5.5f).Within(0.05f), "she casts Fulgent Blade");
            Assert.That(swings.Select(h => h.Time), Has.Exactly(2).EqualTo(4.07f).Within(0.05f), "her first swing");
            Assert.That(swings.SelectMany(h => h.Hits), Is.EquivalentTo(new[] { MainTank, OffTank }));
        });
    }

    [Test]
    public void SheLosesHpAllPhaseAndDiesJustBeforeTheEnrage()
    {
        var seen = Watch(P5Practice.WholePhase, AfterStart.Stop);
        Assert.Multiple(() =>
        {
            Assert.That(seen[0].Hp, Is.EqualTo(1f).Within(0.001f));
            Assert.That(seen.Zip(seen.Skip(1)).Select(pair => pair.Second.Hp - pair.First.Hp), Has.All.LessThanOrEqualTo(0f), "HP coming back");
            Assert.That(seen.First(s => s.Hp <= 0f).Time, Is.EqualTo(DiesAt).Within(0.1f));
            Assert.That(seen.Last(s => s.Hp > 0f).Hp, Is.LessThan(0.02f), "just before that");
        });
    }

    [TestCaseSource(nameof(LaterStarts))]
    public void ALaterStartHasHerHpAndTheGaugeWhereTheWholePhaseDoes(P5Practice part)
    {
        var (whole, alone) = (Watch(P5Practice.WholePhase, AfterStart.Stop), Watch(part, AfterStart.KeepGoing));
        foreach (var after in new[] { 1f, 5f, 20f })
        {
            var time = StartOf(part) + after;
            var (expected, actual) = (whole.First(s => s.Time >= time), alone.First(s => s.Time >= time));
            Assert.That(actual.Hp, Is.EqualTo(expected.Hp).Within(0.025f), $"HP {after} s in");
            Assert.That(actual.Gauge, Is.EqualTo(expected.Gauge).Within(0.05f), $"the gauge {after} s in");
        }
    }

    [TestCaseSource(nameof(LaterStarts))]
    public void ALaterStartOpensWithNothingLeftOverFromBeforeIt(P5Practice part)
    {
        var shown = ShownRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions { Overrides = From(part) });
        var swings = shown.Of("ability", ActionId.PandoraAttack).Select(ShownRun.Time).ToList();
        var looks = shown.Of("map_effect", MapEffect.PandoraArena).Select(r => r["detail"]).ToList();
        Assert.Multiple(() =>
        {
            foreach (var hit in shown.Of("ability", ActionId.PandoraAutoAttack).Select(ShownRun.Time))
                Assert.That(swings.Any(swing => hit - swing is > 0f and < 1f), $"a hit on the tanks {hit:F2} s in without her swing");
            Assert.That(looks.FirstOrDefault() ?? "", Does.Not.EndWith($"0x{MapEffect.PandoraArenaAfterBox:X}"), "the arena fades back from a look it never had");
        });
    }

    [Test]
    public void TheGaugeIsFullForPandorasBoxAndAgainForParadiseLost()
    {
        var seen = Watch(P5Practice.WholePhase, AfterStart.Stop);
        float GaugeAt(float time) => seen.First(s => s.Time >= time).Gauge;
        Assert.That(GaugeAt(101f), Is.EqualTo(3f));
        Assert.That(GaugeAt(107f), Is.LessThan(0.2f), "used on Pandora's Box");
        Assert.That(GaugeAt(259f), Is.LessThan(2.8f), "still filling");
        Assert.That(GaugeAt(259.5f), Is.EqualTo(3f));
        Assert.That(GaugeAt(267f), Is.LessThan(0.2f), "used on Paradise Lost");
    }

    // Everything of a later round, dealt before the pull, that nobody can see yet when the time comes.
    private static readonly TestCaseData[] Secrets =
    [
        new TestCaseData(StartOf(P5Practice.FulgentBladeTwo) + 9.7f, (Action<FruP5PandoraStateOverrides>)(o => o.FulgentBlade2.PositionIndex = 2)).SetArgDisplayNames("where the second blades are"),
        new TestCaseData(StartOf(P5Practice.ParadiseRegainedTwo) + 7.6f, (Action<FruP5PandoraStateOverrides>)(o => o.ParadiseRegained2.Rotation = 2)).SetArgDisplayNames("where the second towers are"),
        new TestCaseData(StartOf(P5Practice.FulgentBladeThree) + 9.7f, (Action<FruP5PandoraStateOverrides>)(o => o.FulgentBlade3.PositionIndex = 2)).SetArgDisplayNames("where the third blades are"),
    ];

    [TestCaseSource(nameof(Secrets))]
    public void NoBotKnowsALaterRoundBeforeItShows(float shows, Action<FruP5PandoraStateOverrides> other)
    {
        for (var strat = 0; strat < new FruP5PandoraScenario().AiStrats.Count; strat++)
        {
            var (one, another) = (PartyAt(strat, shows, null), PartyAt(strat, shows, other));
            Assert.That(PerRole.All.Select(r => Vector2.Distance(one[r], another[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }

    // The same pull with one round pinned elsewhere, as far as `time`.
    private static Dictionary<PartyRole, Vector2> PartyAt(int strat, float time, Action<FruP5PandoraStateOverrides>? change)
    {
        var at = new Dictionary<PartyRole, Vector2>();
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, 77, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = Opens + time,
            Overrides = From(P5Practice.WholePhase, pin: o =>
            {
                (o.FulgentBlade2.PositionIndex, o.ParadiseRegained2.Rotation, o.FulgentBlade3.PositionIndex) = (0, 0, 0);
                change?.Invoke(o);
            }),
            Probe = p => { foreach (var role in PerRole.All) at[role] = p.Member(role)!.Position is var stood ? new(stood.X, stood.Z) : default; },
        });
        return at;
    }

    // The same mistake in the same pattern is told the same way in every round.
    [Test]
    public void AMistakeInALaterRoundIsExplainedLikeInTheFirst()
    {
        static WrongPull StayForAThirdHit(float roundStarts, Action<object> pins)
        {
            var wrong = WrongPull.Play(typeof(FruP5PandoraScenario), 0, 1, MainTank, roundStarts + 24.5f, roundStarts + 27.5f, _ => new Vector2(-1.3f, 10.3f), pins);
            Assert.That(wrong, Is.Not.Null, "nobody died");
            return wrong!;
        }

        var later = StartOf(P5Practice.FulgentBladeTwo);
        var first = StayForAThirdHit(Opens, FulgentBlade(o => (o.PositionIndex, o.RotationIndex, o.Mirrored) = (0, 0, false)));
        var second = StayForAThirdHit(Opens + later, From(P5Practice.WholePhase, pin: o => (o.FulgentBlade2.PositionIndex, o.FulgentBlade2.RotationIndex, o.FulgentBlade2.Mirrored) = (0, 0, false)));
        var steps = second.Review.Steps;
        Assert.Multiple(() =>
        {
            Assert.That(second.Told, Is.EqualTo(first.Told));
            Assert.That(second.Tip, Is.EqualTo(first.Tip));
            Assert.That(second.Mistake.Time - later, Is.EqualTo(first.Mistake.Time).Within(0.1f));
            Assert.That(steps[second.Mistake.Step].Name, Is.EqualTo(first.Review.Steps[first.Mistake.Step].Name));
            Assert.That(steps[second.Mistake.Step].Time, Is.EqualTo(second.Mistake.Time).Within(2f));
            Assert.That(steps.Count(s => s.Name.StartsWith("Fulgent Blade 2: ")), Is.EqualTo(1), "where the second round begins");
            Assert.That(steps.Where(s => s.Name.StartsWith("Fulgent Blade 3")), Is.Empty, "a round the pull never got to");
            Assert.That(steps.Zip(steps.Skip(1)).Select(pair => pair.Second.Time - pair.First.Time), Has.All.GreaterThanOrEqualTo(0f), "steps out of order");
        });
    }

    // Strips still roll across the outside of the arena when the next part of the phase has begun.
    [TestCase(P5Practice.WholePhase, P5Practice.FulgentBladeOne)]
    [TestCase(P5Practice.WholePhase, P5Practice.FulgentBladeTwo)]
    [TestCase(P5Practice.WholePhase, P5Practice.FulgentBladeThree)]
    [TestCase(P5Practice.FulgentBladeOne, P5Practice.FulgentBladeOne)]
    [TestCase(P5Practice.FulgentBladeTwo, P5Practice.FulgentBladeTwo)]
    [TestCase(P5Practice.FulgentBladeThree, P5Practice.FulgentBladeThree)]
    public void AStripAfterAkhMornIsExplainedInEveryRound(P5Practice start, P5Practice round)
    {
        var begins = MathF.Max(StartOf(round), 0f) - StartOf(start);
        Pull? clean = null;
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 2, new ScenarioRunOptions { PlayerRole = PhysRangedDps, Overrides = From(start), StopAt = begins + 42f, Probe = p => clean ??= p.World.SimEvents.Recorder?.Pull });
        var floor = (from far in new[] { 10f, 14f, 18.5f } from step in Enumerable.Range(0, 72) select Vector2.Transform(new Vector2(0f, far), Matrix3x2.CreateRotation(step * MathF.PI / 36f))).ToList();
        var late = clean!.HitsOf(ActionId.PathOfLightRest, ActionId.PathOfDarknessRest).Where(h => h.Time > begins + AkhMornHits + 0.2f && floor.Any(at => Inside(h, at))).DistinctBy(h => MathF.Round(h.Time)).ToList();
        Assert.That(late, Has.Count.GreaterThan(1));
        foreach (var strip in late)
        {
            var inIt = floor.First(at => Inside(strip, at));
            var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 2, new ScenarioRunOptions
            {
                PlayerRole = PhysRangedDps, WriteArtifactsOnFailure = false, Overrides = From(start), Takeovers = [new Takeover(strip.Time - 0.3f, inIt)], StopAt = begins + 48f,
            });
            Assert.That(run.Deaths, Has.Count.EqualTo(1), $"at {strip.Time - begins:F2}, {inIt}");
            Assert.That(run.FirstReviewProblem(), Is.Null);
            var review = run.Review!;
            var mistake = review.Mistakes.Single();
            Assert.Multiple(() =>
            {
                Assert.That(mistake.By, Is.EqualTo(new[] { PhysRangedDps }));
                Assert.That(Voice.Render(mistake.What, PhysRangedDps, review.Seats), Is.EqualTo("You were in the way of the last strips after Akh Morn."));
                Assert.That(review.Steps[mistake.Step].Name, Does.EndWith("Akh Morn"));
                Assert.That(mistake.Fixes[0].Instead, Does.StartWith("When both stacks have gone off, stay in the middle, close to Pandora,"));
                Assert.That(mistake.Fixes[0].Pictures.Single().At.At.Length(), Is.LessThan(9f), "close to her");
            });
        }
    }

    private static bool Inside(PullHit strip, Vector2 at)
        => Enumerable.Range(0, 4).All(side => strip.Covers(at + Vector2.Transform(new Vector2(0.5f, 0f), Matrix3x2.CreateRotation(side * MathF.PI / 2f))));

    [Test]
    public void SettingsOfRoundsTheRunDoesntReachArentListed()
    {
        var scenario = new FruP5PandoraScenario();
        var overrides = (FruP5PandoraStateOverrides)scenario.SettingsOverrides;
        (overrides.FulgentBlade1.PositionIndex, overrides.FulgentBlade3.PositionIndex, overrides.OffTankLimitBreaks) = (1, 2, true);
        overrides.Practice = P5Practice.FulgentBladeThree;
        Assert.That(string.Join('\n', scenario.SettingsSummary), Does.Contain("Fulgent Blade 3").And.Not.Contain("Fulgent Blade 1").And.Not.Contain("LB3"));
    }

    [Test]
    public void MalformedReplayStateIsRefused()
    {
        var clean = new FruP5PandoraState(new Rng(1), new FruP5PandoraStateOverrides());
        FruP5PandoraState? Replay(P5Practice practice = P5Practice.WholePhase, int blades = 3, int paradises = 2, PartyRole tank = MainTank, PartyRole melee = MeleeDpsA)
            => FruP5PandoraState.FromNetworkReplay(practice, false, clean.FulgentBlades.Take(blades).ToList(), clean.ParadisesRegained.Take(paradises).ToList(), tank, melee, 0);

        Assert.That(Replay(), Is.Not.Null);
        Assert.That(Replay(practice: (P5Practice)99), Is.Null);
        Assert.That(Replay(blades: 2), Is.Null);
        Assert.That(Replay(paradises: 1), Is.Null);
        Assert.That(Replay(tank: RegenHealer), Is.Null);
        Assert.That(Replay(melee: CasterDps), Is.Null);
    }
}
