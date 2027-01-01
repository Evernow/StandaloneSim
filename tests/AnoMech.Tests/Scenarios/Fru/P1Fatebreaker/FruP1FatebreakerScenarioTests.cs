using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Windows.ScenarioSettings;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerRolls;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Times are the phase's own: seconds from the first Cyclonic Break's cast, 7.67 s after the pull.
//
// Pinned for the mistakes, in the first strat: pairs both times, Utopian Sky's stacks on the tanks with north to
// south safe and NE, E and SE swinging, small orbs east, Bound of Faith on RH and M1, Fall of Faith on MT (fire,
// west), OT (lightning, east), RH (fire) and SH (lightning), a fire line and the towers east with two in each.
//
//   Bound of Faith: MT OT RH SH at (4,-4.9), M1 M2 R C at (4,4.9).
//   Fall of Faith: MT RH R M1 west, OT SH M2 C east.
//   Towers: RH M1 north, C M2 middle, SH R south.
public class FruP1FatebreakerScenarioTests
{
    // The client creates a spawned enemy this many frames late.
    private static readonly (int, int) ArrivesLate = (10, 10);

    private static float On(float time, P1Practice start = P1Practice.WholePhase)
        => time + FruP1FatebreakerState.FirstCastAfterPull - FruP1FatebreakerSettings.Of(start).Start;

    private static void Pin(RollPins o)
    {
        o.Pin(FirstCyclonicBreak, CyclonicBreakKind.Pairs);
        o.Pin(UtopianSky, UtopianSkyKind.Stacks);
        o.Pin(SafeLine, Direction.N);
        o.Pin(FirstEndSwings, [true, true, true]);
        o.Pin(SinboundFires, Tanks);
        o.Pin(SecondCyclonicBreak, CyclonicBreakKind.Pairs);
        o.Pin(TurnOfTheHeavens, FatebreakerElement.Fire);
        o.Pin(SmallOrbs, Direction.E);
        foreach (var role in new[] { RegenHealer, MeleeDpsA }) o.Pin(BoundOfFaith, role, true);
        foreach (var (role, order) in new[] { (MainTank, 1), (OffTank, 2), (RegenHealer, 3), (ShieldHealer, 4) }) o.Pin(FallOfFaith, role, order);
        o.Pin(FallOfFaithElements, [FatebreakerElement.Fire, FatebreakerElement.Lightning, FatebreakerElement.Fire, FatebreakerElement.Lightning]);
        o.Pin(LastLine, FatebreakerElement.Fire);
        o.Pin(TowerSide, Direction.E);
        o.Pin(Sizes, TowerSizes.All[0]);
    }

    private static NegativeRun<FruP1FatebreakerScenario> Fatebreaker(PartyRole player, Action<RollPins>? tweak = null)
        => Negative<FruP1FatebreakerScenario>(player).Overrides<RollPins>(o =>
        {
            Pin(o);
            tweak?.Invoke(o);
        });

    private static NegativeRun<FruP1FatebreakerScenario> From(P1Practice start, PartyRole player, Action<RollPins>? tweak = null)
        => Fatebreaker(player, tweak).From(new StartPick((int)start, AfterStart.Stop));

    // -- Every roll, cleared by the bots --

    private static void Clears(int strat, P1Practice start, float until, IEnumerable<Action<RollPins>> cases)
    {
        var failed = new List<string>();
        var seed = 0;
        foreach (var pin in cases)
        {
            var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, ++seed, new ScenarioRunOptions
            {
                Start = new StartPick((int)start, AfterStart.Stop), StopAt = On(until, start), Overrides = o => pin((RollPins)o), WriteArtifactsOnFailure = failed.Count == 0,
                PacketSpawnFrames = ArrivesLate,
            });
            if (!run.Passed) failed.Add(run.ToString());
        }
        Assert.That(failed, Is.Empty, $"{failed.Count} of {seed}:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(6))}");
    }

    [Test]
    public void EveryPhaseClearsFromEveryStart([Values(0, 1, 2)] int strat, [Values] P1Practice start)
        => Clears(strat, start, FruP1FatebreakerHealth.DiesAt + 1f, Enumerable.Range(0, TestContext.Parameters.Get("FatebreakerSeeds", 3)).Select(_ => (Action<RollPins>)(_ => { })));

    [Test]
    public void EveryUtopianSkyIsCleared([Values(0, 1, 2)] int strat, [Range(0, 3)] int line)
        => Clears(strat, P1Practice.WholePhase, 48f,
            from swings in Enumerable.Range(0, 8)
            from kind in new[] { UtopianSkyKind.Stacks, UtopianSkyKind.Spread }
            select (Action<RollPins>)(o =>
            {
                o.Pin(SafeLine, Direction.All[line]);
                o.Pin(FirstEndSwings, [(swings & 1) != 0, (swings & 2) != 0, (swings & 4) != 0]);
                o.Pin(UtopianSky, kind);
            }));

    [Test]
    public void EveryPairInBoundOfFaithIsCleared([Values(0, 1, 2)] int strat, [Values] bool smallOrbsWest)
        => Clears(strat, P1Practice.WholePhase, 74f,
            from first in PerRole.All
            from second in PerRole.All.Where(r => r > first)
            select (Action<RollPins>)(o =>
            {
                o.Pin(SmallOrbs, smallOrbsWest ? Direction.W : Direction.E);
                o.Pin(BoundOfFaith, first, true);
                o.Pin(BoundOfFaith, second, true);
            }));

    // Each four in an order of its own, with every combination of elements in turn.
    [Test]
    public void EveryFourInFallOfFaithAreCleared([Values(0, 1, 2)] int strat)
    {
        var fours = PerRole.All.SelectMany(a => PerRole.All.Where(b => b > a).SelectMany(b => PerRole.All.Where(c => c > b).SelectMany(c => PerRole.All.Where(d => d > c).Select(d => new[] { a, b, c, d })))).ToList();
        Clears(strat, P1Practice.FallOfFaith, 110f, fours.Select((four, i) => (Action<RollPins>)(o =>
        {
            var shuffle = new Random(i);
            var order = four.OrderBy(_ => shuffle.Next()).ToArray();
            for (var place = 0; place < 4; place++) o.Pin(FallOfFaith, order[place], place + 1);
            o.Pin(FallOfFaithElements, Enumerable.Range(0, 4).Select(bit => (i >> bit & 1) != 0 ? FatebreakerElement.Fire : FatebreakerElement.Lightning).ToList());
        })));
    }

    [Test]
    public void EveryTowerLayoutIsCleared([Values(0, 1, 2)] int strat, [Values] bool fire)
        => Clears(strat, P1Practice.LastTowers, 142f,
            from sizes in TowerSizes.All
            from side in new[] { Direction.W, Direction.E }
            select (Action<RollPins>)(o =>
            {
                o.Pin(LastLine, fire ? FatebreakerElement.Fire : FatebreakerElement.Lightning);
                o.Pin(TowerSide, side);
                o.Pin(Sizes, sizes);
            }));

    // -- Mistakes --

    [Test]
    public void StayingWhereYourOwnConeWentOffDies()
        => Fatebreaker(MainTank).FreezeAt(On(7.15f)).ShouldKill(ActionId.CyclonicBreakRest, MainTank);

    [Test]
    public void TwoInOneConeDie()
    {
        Vector2 theirs = default;
        Fatebreaker(OffTank)
            .At(On(6.9f), p => theirs = new Vector2(p.Member(MainTank)!.Position.X, p.Member(MainTank)!.Position.Z))
            .At(On(6.95f), p => p.Member(OffTank)!.SetPosition(new Vector3(theirs.X, 0f, theirs.Y)))
            .FreezeAt(On(6.8f))
            .BlamedOn(OffTank)
            .ShouldKill(ActionId.CyclonicBreakFirst, MainTank, OffTank);
    }

    [Test]
    public void StayingUnderASwingingImageDies()
        => Fatebreaker(CasterDps).TeleportAt(On(41.5f), to: new(16, 0)).ShouldKill(ActionId.BlastingZone, CasterDps);

    // Pinned, the images that raise an arm are those of OT, C and M2.
    private static readonly Vector2 ToTheSouthEnd = new(0f, 14.2f), JustInFromTheSouthEast = new(4f, 4f);

    // Two lines look free to everyone else then.
    [Test]
    public void ARaisedArmNobodyHearsAboutCostsTheParty()
        => Fatebreaker(MeleeDpsB).FreezeAt(On(33f)).BlamedOn(MeleeDpsB).ShouldKill(ActionId.BlastingZone, PerRole.All).WindowSays("didn't step in when your image raised its arm");

    [Test]
    public void KnowingBetterYourselfDoesNotHelpTheOthers()
        => Fatebreaker(MeleeDpsB).FreezeAt(On(33f)).TeleportAt(On(41f), ToTheSouthEnd).BlamedOn(MeleeDpsB).ShouldKill(ActionId.BlastingZone, AllBut(MeleeDpsB));

    // Any sooner, and in some pulls everybody still gets off the line.
    [Test]
    public void SteppingInMuchTooLateCostsTheParty()
        => Fatebreaker(MeleeDpsB).FreezeAt(On(33f)).TeleportAt(On(40.8f), JustInFromTheSouthEast).TeleportAt(On(41.3f), ToTheSouthEnd).BlamedOn(MeleeDpsB).ShouldKillSomeone(ActionId.BlastingZone).WindowSays("stepped in too late");

    [Test]
    public void SteppingInFromTheFreeLineCostsTheParty()
        => Fatebreaker(MainTank).TeleportAt(On(33.2f), new(0f, -5f)).BlamedOn(MainTank).ShouldKillSomeone(ActionId.BlastingZone).WindowSays("had its arm down, and so did the one across");

    // The last two with a raised arm step in within a moment of each other there.
    [Test]
    public void TheLineEveryoneWentToIsTheOneExplained()
        => Fatebreaker(MainTank).Seed(374820930).TeleportAt(On(33.2f), new(0f, -5f)).BlamedOn(MainTank).ShouldKillSomeone(ActionId.BlastingZone).WindowSays("had its arm down, and so did the one across");

    // As late as the last one of a real party comes.
    [Test]
    public void EverybodyWaitsForALateStepIn([Values(0, 1, 2)] int strat, [Values(OffTank, MeleeDpsB, CasterDps, ShieldHealer)] PartyRole late, [Values(35.5f, 36.5f, 37.2f)] float at)
    {
        var failed = new List<string>();
        for (var seed = 1; seed <= 6; seed++)
        {
            Vector3 stands = default;
            var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, seed, new ScenarioRunOptions
            {
                PlayerRole = late, StopAt = On(43.5f), WriteArtifactsOnFailure = false, PacketSpawnFrames = ArrivesLate, Takeovers = [new Takeover(On(33.3f), null)],
                Overrides = o => ItsArmIsUp((RollPins)o, strat, late, seed),
                Probe = p =>
                {
                    if (p.Time < On(at) || p.Member(late) is not { StratPath: { } path } player || !player.IsAlive()) return;
                    // In a few steps, then off to the free line at a sprint.
                    if (stands == default) stands = player.Position;
                    var left = (p.Time < On(at + 0.8f) ? stands * 0.4f : path.Position) - player.Position;
                    var step = AiManager.SprintSpeed * ScenarioRun.FrameSeconds;
                    player.SetPosition(left.Length() <= step ? player.Position + left : player.Position + Vector3.Normalize(left) * step);
                },
            });
            if (!run.Passed) failed.Add($"seed {seed}: {run}");
        }
        Assert.That(failed, Is.Empty, string.Join(Environment.NewLine, failed.Take(3)));
    }

    private static void ItsArmIsUp(RollPins pins, int strat, PartyRole whose, int seed)
    {
        var image = ((FruP1FatebreakerMovementAi)new FruP1FatebreakerScenario().AiStrats[strat]).SkyImage(whose).Index();
        var safe = (image + 1 + seed % 3) % 4;
        var random = new Random(seed);
        pins.Pin(SafeLine, Direction.All[safe]);
        pins.Pin(FirstEndSwings, Enumerable.Range(safe + 1, 3).Select(end => end % 4 == image % 4 ? end == image : random.Next(2) == 0).ToArray());
    }

    [Test]
    public void AUtopianSkyStackOneShortKillsTheOtherThree()
        => Fatebreaker(MeleeDpsA).TeleportAt(On(42.4f), to: new(0, 14)).ShouldKill(ActionId.SinboundFire, MainTank, RegenHealer, PhysRangedDps);

    [TestCase(56.7f, 8f, 0f, ActionId.BurntStrikeLightning)]
    [TestCase(58.4f, 0f, 8f, ActionId.Burnout)]
    [TestCase(62.7f, 0f, -4.4f, ActionId.BurntStrikeFire)]
    [TestCase(66.8f, 15f, 0f, ActionId.BrightfireSmall)]
    [TestCase(66.8f, -8f, 0f, ActionId.BrightfireLarge)]
    public void TurnOfTheHeavensKillsWhoeverStandsInIt(float at, float x, float z, uint action)
        => Fatebreaker(MainTank).TeleportAt(On(at), to: new(x, z)).ShouldKill(action, MainTank);

    [Test]
    public void KnockedToTheLargeOrbsDies()
        => Fatebreaker(MainTank).TeleportAt(On(64.8f), to: new(-3f, -5f)).ShouldKill(ActionId.BrightfireLarge, MainTank);

    [Test]
    public void KnockedFromTooFarOutHitsTheWall()
        => Fatebreaker(MainTank).TeleportAt(On(64.8f), to: new(10f, -5f)).ShouldKill(TheEnvironment, MainTank);

    [Test]
    public void ABoundOfFaithStackOneShortKillsTheOtherThree()
        => Fatebreaker(MainTank).TeleportAt(On(71.1f), to: new(0, 16)).ShouldKill(ActionId.BoundOfFaithSinsmoke, OffTank, RegenHealer, ShieldHealer);

    [Test]
    public void AFireInFallOfFaithOneShortKillsTheOtherThree()
        => From(P1Practice.FallOfFaith, MeleeDpsA).TeleportAt(On(98.3f, P1Practice.FallOfFaith), to: new(0, -14)).ShouldKill(ActionId.Sinblaze, MainTank, RegenHealer, PhysRangedDps);

    [Test]
    public void TwoOnOneSideOfALightningInFallOfFaithDie()
        => From(P1Practice.FallOfFaith, MeleeDpsB).At(On(101.5f, P1Practice.FallOfFaith), p => p.Member(MeleeDpsB)!.SetPosition(p.Member(CasterDps)!.Position + new Vector3(0.3f, 0f, 0f)))
            .FreezeAt(On(101.4f, P1Practice.FallOfFaith)).ShouldKill(ActionId.BowShock, MeleeDpsB, CasterDps);

    // -- Fall of Faith's line, and standing by whoever is charged --

    private static readonly float[] FaithTethers = [85.49f, 88.65f, 91.16f, 93.67f], FaithHits = [98.66f, 101.69f, 104.21f, 106.71f];

    // tether: the player's, 0 for none, null for whatever is rolled.
    private static ScenarioRun FallOfFaithWith(PartyRole player, int? tether, int strat, int seed, Action<ScenarioProbe> probe, float until = 109f, IReadOnlyList<Takeover>? takeovers = null, FatebreakerElement? all = null)
        => ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player, Start = new StartPick((int)P1Practice.FallOfFaith, AfterStart.Stop), StopAt = On(until, P1Practice.FallOfFaith), WriteArtifactsOnFailure = false,
            PacketSpawnFrames = ArrivesLate, Probe = probe, Takeovers = takeovers ?? [],
            Overrides = o =>
            {
                var random = new Random(seed);
                var pins = (RollPins)o;
                if (tether > 0) pins.Pin(FallOfFaith, player, tether.Value);
                if (tether == 0)
                    foreach (var (role, order) in PerRole.All.Where(r => r != player).OrderBy(_ => random.Next()).Take(4).Select((r, i) => (r, i + 1))) pins.Pin(FallOfFaith, role, order);
                pins.Pin(FallOfFaithElements, Enumerable.Range(0, 4).Select(_ => all ?? (random.Next(2) == 0 ? FatebreakerElement.Fire : FatebreakerElement.Lightning)).ToList());
            },
        });

    [Test]
    public void ATetheredPlayerIsHeldFromGoingUpUntilJustAfterTheirCharge([Values(1, 2, 3, 4)] int tether)
    {
        var held = new List<float>();
        var run = FallOfFaithWith(MeleeDpsA, tether, 0, tether, p =>
        {
            if (Natives.PlayerInput.MovementHeld) held.Add(p.Time);
        });
        Assert.That(run.Passed, run.ToString());
        IsHeld(held, On(FaithHits[tether - 1], P1Practice.FallOfFaith));
    }

    [Test]
    public void BoundOfFaithHoldsTheTwoItTethers([Values(RegenHealer, MeleeDpsA)] PartyRole player)
    {
        var held = new List<float>();
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = player, StopAt = On(74f), Overrides = o => Pin((RollPins)o), PacketSpawnFrames = ArrivesLate,
            Probe = p =>
            {
                if (Natives.PlayerInput.MovementHeld) held.Add(p.Time);
            },
        });
        Assert.That(run.Passed, run.ToString());
        IsHeld(held, On(71.48f));
    }

    // Everyone runs in for it. A jump that is off the ground by the lift carries on to where it lands; one pressed any later goes nowhere.
    [TestCase(null, 0f, 0.3f)]
    [TestCase(-0.25f, 2.5f, 4.5f)]
    [TestCase(-0.15f, 3f, 5f)]
    [TestCase(-0.05f, 0f, 0.3f)]
    [TestCase(0.05f, 0f, 0.3f)]
    public void AJumpJustBeforeTheLiftGoesFurther(float? pressed, float atLeast, float atMost)
    {
        const float lift = 68.08f;
        Vector3? hit = null, held = null;
        var before = Vector3.Zero;
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsA, StopAt = On(71.9f), Overrides = o => Pin((RollPins)o), PacketSpawnFrames = ArrivesLate, WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                var at = p.Member(MeleeDpsA)!.Position with { Y = 0f };
                if (pressed is { } press && p.Crossed(On(lift + press))) Natives.PlayerInput.Jump();
                if (p.Crossed(On(lift - 0.1f))) before = at;
                if (p.Crossed(On(lift))) hit = at;
                if (p.Crossed(On(lift + 1.2f))) held = at;
                if (p.Time > On(lift + 1.2f) && held is { } there) Assert.That(Vector3.Distance(at, there), Is.LessThan(0.01f), "in the air");
            },
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(Vector3.Distance(before, hit!.Value), Is.GreaterThan(0.4f), "still running in");
        Assert.That(Vector3.Distance(hit.Value, held!.Value), Is.InRange(atLeast, atMost));
    }

    private static void IsHeld(IReadOnlyList<float> held, float charge)
    {
        Assert.That(held, Is.Not.Empty, "never held");
        Assert.That(held[0], Is.EqualTo(charge - 3.4f).Within(0.05f), "goes up");
        Assert.That(held[^1], Is.EqualTo(charge + 0.56f).Within(0.15f), "is let go");
    }

    // A step or two off where they usually stand; the others stand by where they are.
    [Test]
    public void AChargedPlayerAStepOffTheirSpotKillsNobody([Values(0, 1, 2)] int strat, [Values(1, 2, 3, 4)] int tether)
    {
        var failed = new List<string>();
        for (var way = 0; way < 8; way++)
        {
            var (sin, cos) = MathF.SinCos(way * MathF.PI / 4f);
            var off = new Vector2(sin, cos) * 1.6f;
            var from = On(tether <= 2 ? FaithTethers[tether - 1] + 0.5f : FaithHits[tether - 3] + 0.3f, P1Practice.FallOfFaith);
            var walk = Astray.Walk(MainTank, from, On(FaithHits[tether - 1] + 0.7f, P1Practice.FallOfFaith), home => home + off);
            var run = FallOfFaithWith(MainTank, tether, strat, way + 1, walk, takeovers: [new Takeover(from - 1f, null)]);
            if (!run.Passed) failed.Add($"{off}: {run}");
        }
        Assert.That(failed, Is.Empty, $"{failed.Count} of 8:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(2))}");
    }

    // Waiting for the third or fourth, or without a tether. Not inward, which aims a cone at the other side.
    [Test]
    public void AStepOffBesideALightningKillsNobody([Values(0, 1, 2)] int strat, [Values(0, 3, 4)] int tether)
    {
        var failed = new List<string>();
        for (var way = 0; way < 8; way++)
        {
            var degrees = -90f + way * 180f / 7f;
            var (sin, cos) = MathF.SinCos(float.DegreesToRadians(degrees));
            var walk = Astray.Walk(CasterDps, On(94f, P1Practice.FallOfFaith), On(107f, P1Practice.FallOfFaith), home =>
            {
                var outward = strat == 1 ? new Vector2(0f, MathF.Sign(home.Y)) : new Vector2(MathF.Sign(home.X), 0f);
                return home + 0.8f * (outward * cos + new Vector2(outward.Y, outward.X) * sin);
            });
            var run = FallOfFaithWith(CasterDps, tether, strat, way + 1, walk, takeovers: [new Takeover(On(93f, P1Practice.FallOfFaith), null)], all: FatebreakerElement.Lightning);
            if (!run.Passed) failed.Add($"{degrees}: {run}");
        }
        Assert.That(failed, Is.Empty, $"{failed.Count} of 8:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(2))}");
    }

    // Until the fourth tether is out: which end somebody left from is how the others tell the tethers apart.
    [Test]
    public void NobodyStandsOnAnyoneInTheLine([Values(0, 1, 2)] int strat, [Values(0f, 1.4f, -1.4f)] float playerOff)
    {
        var failed = new List<string>();
        for (var seed = 1; seed <= 8; seed++)
        {
            Dictionary<PartyRole, (Vector2 At, float Since)> stands = [];
            var together = new Dictionary<string, float>();
            var player = PerRole.All[seed - 1];
            var alongX = strat != 1;
            var timeToReact = playerOff == 0f ? 0.3f : 1f;
            var walk = Astray.Walk(player, On(84f, P1Practice.FallOfFaith), On(94f, P1Practice.FallOfFaith), home => home + (alongX ? new Vector2(playerOff, 0f) : new Vector2(0f, playerOff)));
            FallOfFaithWith(player, null, strat, seed, p =>
            {
                if (playerOff != 0f) walk(p);
                if (p.Time < On(82f, P1Practice.FallOfFaith) || p.Time > On(94f, P1Practice.FallOfFaith)) return;
                foreach (var role in PerRole.All)
                {
                    var at = new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z);
                    if (!stands.TryGetValue(role, out var last) || Vector2.Distance(last.At, at) > 0.05f) stands[role] = (at, p.Time);
                }
                if (p.Time < On(86.5f, P1Practice.FallOfFaith)) return;
                // Whoever has a tether is about to go.
                var still = stands.Where(s => p.Time - s.Value.Since > timeToReact && !p.Member(s.Key)!.HasStatus(StatusId.Prey)).ToList();
                foreach (var (a, b) in still.SelectMany((a, i) => still.Skip(i + 1).Select(b => (a, b))).Where(pair => Vector2.Distance(pair.a.Value.At, pair.b.Value.At) < 1f))
                    together[$"{a.Key} on {b.Key}"] = p.Time - On(0f, P1Practice.FallOfFaith);
            }, 94f, playerOff == 0f ? [] : [new Takeover(On(83f, P1Practice.FallOfFaith), null)]);
            failed.AddRange(together.Select(t => $"seed {seed}, {player} off by {playerOff}: {t.Key} until {t.Value:F1}"));
        }
        Assert.That(failed, Is.Empty, string.Join(Environment.NewLine, failed.Take(10)));
    }

    [Test]
    public void TheTankHasTimeToPlaceHimBeforeTheFirstTether([Values(0, 1, 2)] int strat)
    {
        float? tethered = null;
        var bled = false;
        FallOfFaithWith(MainTank, null, strat, 1, p =>
        {
            if (p.World.Children.OfType<SimTether>().Any(t => t.IsActive)) tethered ??= p.Time;
            if (p.Time is > 3.5f and < 8f) bled |= p.Member(MainTank)!.HasStatus(StatusId.BurnishedGloryBleeding);
        }, 87f);
        Assert.That(tethered, Is.GreaterThan(8f));
        Assert.That(bled, "Burnished Glory hits everyone on the way in");
    }

    [Test]
    public void ATowerOneShortKillsEveryone()
        => From(P1Practice.LastTowers, MeleeDpsA).TeleportAt(On(138.2f, P1Practice.LastTowers), to: new(8, -14)).ShouldKill(ActionId.FireTowerFailure, PerRole.All);

    // It widens to 10 yalms on either side while the melees are still running to their towers.
    [TestCase(898197430)]
    [TestCase(659792440)]
    public void TheWiderLastLineCatchesNobody(int seed)
    {
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 2, seed);
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void TheLastLineKillsWhoeverStandsInIt()
        => From(P1Practice.LastTowers, MainTank).TeleportAt(On(133.8f, P1Practice.LastTowers), to: new(-3, 0)).ShouldKill(ActionId.BurntStrikeFireTowers, MainTank);

    // Frozen before the bot might go invulnerable for it.
    [Test]
    public void PowderMarkTrailNeedsMitigation()
        => Fatebreaker(MainTank).WithMitigationChecks().FreezeAt(On(12.4f)).ShouldKill(ActionId.PowderMarkTrail, MainTank);

    private const ushort HallowedGround = 82, Guardian = 3829, Rampart = 1191;

    private static NegativeRun<FruP1FatebreakerScenario> MainTankWithNoSwap() => Fatebreaker(MainTank).WithMitigationChecks().FreezeAt(On(12.4f)).BlamedOn(MainTank);

    [Test]
    public void GoingInvulnerableTooEarlyForTheTrailKills()
        => MainTankWithNoSwap().At(On(12f), p => p.Member(MainTank)!.AddStatus(HallowedGround, 10f)).ShouldKill(ActionId.FatebreakerAutoAttack, MainTank).WindowSays("went invulnerable too early");

    // Up just long enough, after the trail, for the other tank to leave him there.
    [Test]
    public void KeepingHimWithoutTheInvulnerabilityKills()
        => MainTankWithNoSwap().At(On(14.4f), p =>
        {
            foreach (var status in new[] { Guardian, Rampart }) p.Member(MainTank)!.AddStatus(status, 6f);
        }).At(On(17.2f), p => p.Member(MainTank)!.AddStatus(HallowedGround, 1.4f)).ShouldKill(ActionId.FatebreakerAutoAttack, MainTank).WindowSays("didn't go invulnerable");

    [Test]
    public void TheOtherBotTankTakesHimWhenTheMarkedOneIsNotInvulnerableAfterAll([Values(1, 2, 3, 4, 5)] int seed)
    {
        PartyRole? on = null;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = MainTank, WriteArtifactsOnFailure = false, StopAt = On(19.4f), PacketSpawnFrames = ArrivesLate, Takeovers = [new Takeover(On(12.4f), null)], Probe = p => on = HeIsOn(p),
        });
        Assert.That(on, Is.EqualTo((PartyRole?)OffTank));
    }

    // -- The tanks --

    private static PartyRole? HeIsOn(ScenarioProbe p) => HeIsOn(p.World);
    private static PartyRole? HeIsOn(SimWorld world) => (world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker && e.ShownTarget is not null)?.ShownTarget as ISimPartyMember)?.Role;

    [TestCase(0, P1Practice.WholePhase, MainTank)]
    [TestCase(0, P1Practice.FallOfFaith, MainTank)]
    [TestCase(0, P1Practice.LastTowers, MainTank)]
    [TestCase(1, P1Practice.WholePhase, MainTank)]
    [TestCase(1, P1Practice.CyclonicBreak, MainTank)]
    [TestCase(1, P1Practice.FallOfFaith, OffTank)]
    [TestCase(1, P1Practice.LastTowers, OffTank)]
    [TestCase(2, P1Practice.WholePhase, MainTank)]
    [TestCase(2, P1Practice.FallOfFaith, OffTank)]
    [TestCase(2, P1Practice.LastTowers, OffTank)]
    public void HeShowsWhomHeIsOnFromTheStart(int strat, P1Practice start, PartyRole on)
    {
        PartyRole? shown = null;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, 5, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PacketSpawnFrames = ArrivesLate, Start = new StartPick((int)start, AfterStart.Stop), StopAt = 0.5f,
            Probe = p => shown = HeIsOn(p),
        });
        Assert.That(shown, Is.EqualTo(on));
    }

    // Nothing picked: what most groups of the region do.
    [TestCase(0, null, null, false)]
    [TestCase(1, null, null, false)]
    [TestCase(1, null, null, true)]
    [TestCase(2, null, null, false)]
    public void BotTanksShareTheTrailsAsTheirRegionDoes(int strat, P1Trail? first, P1Trail? second, bool together)
        => TheTanksDo(strat, first, second, together, strat == 0 ? P1Trail.InvulnerableAndKeepsHim : P1Trail.MitigatedThenSwap, strat == 0 ? P1Trail.MitigatedThenSwap : P1Trail.InvulnerableThenSwap);

    // MT can't be invulnerable twice, so there a pick of that for the second comes to the usual.
    [Test]
    public void BotTanksShareTheTrailsAsPicked([Values(0, 1, 2)] int strat, [Values] P1Trail first, [Values] P1Trail second)
        => TheTanksDo(strat, first, second, false, first, first == P1Trail.InvulnerableAndKeepsHim ? P1Trail.MitigatedThenSwap : second);

    private static void TheTanksDo(int strat, P1Trail? first, P1Trail? second, bool together, P1Trail firstDone, P1Trail secondDone, bool? standTogether = null)
    {
        PartyRole? Invulnerable(ScenarioProbe p) => PerRole.All.Where(r => p.Member(r) is { } m && FruInvulnerability.Shows(m)).Select(r => (PartyRole?)r).SingleOrDefault();
        var seen = new Dictionary<float, (PartyRole? On, PartyRole? Invulnerable)>();
        float? apart = null;
        float[] looks = [16.7f, 22f, 100f, 122.8f, 127f];
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, 5, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PacketSpawnFrames = ArrivesLate, Settings = o => Plan(o, first, second, together),
            Probe = p =>
            {
                foreach (var look in looks)
                    if (p.Time >= On(look) && !seen.ContainsKey(look)) seen[look] = (HeIsOn(p), Invulnerable(p));
                if (p.Crossed(On(139f))) apart = Vector3.Distance(p.Member(MainTank)!.Position, p.Member(OffTank)!.Position);
            },
        });
        var between = firstDone == P1Trail.InvulnerableAndKeepsHim ? MainTank : OffTank;
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString());
            Assert.That(seen[16.7f].Invulnerable, Is.EqualTo(firstDone == P1Trail.MitigatedThenSwap ? null : (PartyRole?)MainTank));
            Assert.That((seen[22f].On, seen[100f].On), Is.EqualTo(((PartyRole?)between, (PartyRole?)between)));
            Assert.That(seen[122.8f].Invulnerable, Is.EqualTo(secondDone == P1Trail.MitigatedThenSwap ? null : (PartyRole?)between));
            Assert.That(seen[127f].On, Is.EqualTo((PartyRole?)(secondDone == P1Trail.InvulnerableAndKeepsHim ? between : between == MainTank ? OffTank : MainTank)));
            Assert.That(apart, standTogether ?? together ? Is.LessThan(1.5f) : Is.GreaterThan(6f));
        });
    }

    private static void Plan(object settings, P1Trail? first, P1Trail? second, bool together)
    {
        var picked = (FruP1FatebreakerSettings)settings;
        (picked.FirstTrail, picked.SecondTrail, picked.SecondMark) = (first, second, together ? P1SecondMark.Together : null);
    }

    [Test]
    public void TanksTogetherForTheSecondMarkIsAnEuChoiceOnly([Values(0, 2)] int strat)
        => TheTanksDo(strat, null, null, together: true, strat == 0 ? P1Trail.InvulnerableAndKeepsHim : P1Trail.MitigatedThenSwap, strat == 0 ? P1Trail.MitigatedThenSwap : P1Trail.InvulnerableThenSwap, standTogether: false);

    [Test]
    public void EveryLastLineIsClearedWithTheTanksTogether([Values] bool fire, [Values] bool west, [Values(1, 2, 3)] int seed)
    {
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 1, seed, new ScenarioRunOptions
        {
            Start = new StartPick((int)P1Practice.LastTowers, AfterStart.Stop), PacketSpawnFrames = ArrivesLate, Settings = o => ((FruP1FatebreakerSettings)o).SecondMark = P1SecondMark.Together,
            Overrides = o =>
            {
                ((RollPins)o).Pin(LastLine, fire ? FatebreakerElement.Fire : FatebreakerElement.Lightning);
                ((RollPins)o).Pin(TowerSide, west ? Direction.W : Direction.E);
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString());
    }

    // Closer to the marked tank than the other tank is.
    // NA's usual would leave him on MT until the second one.
    [Test]
    public void AGuestSeesAndReadsWhatTheHostPickedForTheTanks()
    {
        var seen = new List<PartyRole?>();
        IReadOnlyList<string>? read = null;
        var run = MultiplayerRun.Play(typeof(FruP1FatebreakerScenario), 0, 5, new PlayerSeat(MeleeDpsA), [new PlayerSeat(CasterDps)],
            configure: client =>
            {
                if (client.IsHost) Plan(client.Game.Catalog.Scenarios.OfType<FruP1FatebreakerScenario>().Single().SettingsOverrides!, P1Trail.MitigatedThenSwap, null, false);
            },
            inputs:
            [
                (On(10f), 0, host =>
                {
                    SettingsGrid.Strat = host.Game.ActiveScenario!.AiStrats[0];
                    host.Multiplayer.PublishScenarioSettings(host.Game.ActiveScenario!);
                }),
                (On(22f), 1, peer => seen.Add(HeIsOn(peer.Game.World))),
                (On(100f), 1, peer => seen.Add(HeIsOn(peer.Game.World))),
                (On(127f), 1, peer => read = peer.Multiplayer.Session.ScenarioSettings),
                (On(127f), 1, peer => seen.Add(HeIsOn(peer.Game.World))),
            ]);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(seen, Is.EqualTo(new PartyRole?[] { OffTank, OffTank, MainTank }));
            Assert.That(read, Is.EqualTo(new[] { "Start: Whole phase", "First Powder Mark Trail: MT mitigates, OT provokes", "Second Powder Mark Trail: OT invulns, MT provokes" }));
        });
    }

    [Test]
    public void ABurnMarkTakenByAnyoneButATankKillsThem()
        => Fatebreaker(PhysRangedDps).TeleportAt(On(32.7f), to: new(-6, -17)).ShouldKill(ActionId.BurnMark, PhysRangedDps);

    // Each explosion reaches both tanks when they stand together.
    [Test]
    public void BothBurnMarksOnATankWithNothingUpKill()
        => From(P1Practice.LastTowers, OffTank).WithMitigationChecks().TeleportAt(On(138.8f, P1Practice.LastTowers), to: new(-7.6f, -6f)).ShouldKill(ActionId.BurnMark, OffTank);

    // -- The odds --

    [Test]
    public void OneTowerForFourComesUpInThreePullsOfEight()
    {
        const int pulls = 20000;
        var rng = new Rng(1);
        var came = Enumerable.Range(0, pulls).Select(_ => RollsDefinition<FruP1FatebreakerRolls>.Draw(rng, new RollPins(), MainTank).Get(Sizes)).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count() / (float)pulls);
        Assert.Multiple(() =>
        {
            foreach (var sizes in TowerSizes.All)
                Assert.That(came.GetValueOrDefault(sizes), Is.EqualTo(sizes.North == 4 || sizes.Middle == 4 || sizes.South == 4 ? 0.125f : 0.0893f).Within(0.008f), sizes.Label);
        });
    }
}
