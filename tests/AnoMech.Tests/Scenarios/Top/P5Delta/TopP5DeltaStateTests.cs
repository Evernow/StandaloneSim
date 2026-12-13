using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P5Delta;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Tests;

// Near and Distant World always land one on each blue pair (slots 0-1 and 2-3), whatever the seats
// asked for, and the eye opens at any of the four cardinals.
public class TopP5DeltaStateTests
{
    private const int Seeds = 400;

    private static readonly PartyRole[] Order =
        [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    [TearDown]
    public void LeaveTheSeats() => PerRole.ForceSeats = false;

    private static TopP5DeltaState Roll(int seed, TopP5DeltaStateOverrides overrides) => new(new Rng(seed), overrides, MainTank);

    [Test]
    public void NearAndFarAreAlwaysOnDifferentBluePairs()
    {
        for (var seed = 0; seed < Seeds; seed++)
        {
            var state = Roll(seed, new TopP5DeltaStateOverrides());
            Assert.That(new[] { state.NearWorldTetherIndex, state.FarWorldTetherIndex }, Is.All.InRange(0, 3), $"seed {seed}");
            Assert.That(state.NearWorldTetherIndex / 2, Is.Not.EqualTo(state.FarWorldTetherIndex / 2), $"seed {seed}");
        }
    }

    // Wherever the roll seats the two who asked, the one not held to its band crosses to the other
    // pair, and both get what they asked for.
    [Test]
    public void NearAndFarAskedForOnOnePairAreSeparated()
    {
        PerRole.ForceSeats = true;
        var overrides = new TopP5DeltaStateOverrides();
        overrides.HelloWorld[MainTank] = HelloWorldOption.Near;
        overrides.HelloWorld[OffTank] = HelloWorldOption.Far;
        Assert.That(overrides.Validate().Problems, Is.Empty);
        for (var seed = 0; seed < Seeds; seed++)
        {
            var state = Roll(seed, overrides);
            Assert.That((state.NearWorldRole, state.FarWorldRole), Is.EqualTo((MainTank, OffTank)), $"seed {seed}");
            Assert.That(state.NearWorldTetherIndex / 2, Is.Not.EqualTo(state.FarWorldTetherIndex / 2), $"seed {seed}");
        }
    }

    // Only Far asked for: it keeps its seat, and Near comes from the other pair.
    [Test]
    public void FarAskedForAlonePushesNearToTheOtherPair()
    {
        PerRole.ForceSeats = true;
        var overrides = new TopP5DeltaStateOverrides { TetherOrder = Order };
        overrides.HelloWorld[RegenHealer] = HelloWorldOption.Far;
        for (var seed = 0; seed < Seeds; seed++)
        {
            var state = Roll(seed, overrides);
            Assert.That(state.FarWorldRole, Is.EqualTo(RegenHealer), $"seed {seed}");
            Assert.That(state.NearWorldTetherIndex, Is.InRange(0, 1), $"seed {seed}");
        }
    }

    // Both held to the close inner pair, so the run can't honour both, and the settings say so.
    [Test]
    public void NearAndFarHeldToOnePairIsAConflict()
    {
        PerRole.ForceSeats = true;
        var overrides = new TopP5DeltaStateOverrides();
        overrides.HelloWorld[MainTank] = HelloWorldOption.Near;
        overrides.HelloWorld[OffTank] = HelloWorldOption.Far;
        overrides.Tether[MainTank] = PlayerTetherAssignment.CloseInner;
        overrides.Tether[OffTank] = PlayerTetherAssignment.CloseInner;
        Assert.That(overrides.Validate().Problems, Has.One.Contains("Near and Far tethers"));
    }

    [Test]
    public void TheEyeOpensAtEveryCardinal()
    {
        var eyes = Enumerable.Range(0, Seeds).Select(seed => Roll(seed, new TopP5DeltaStateOverrides()).EyeSpawn).ToHashSet();
        Assert.That(eyes, Is.EquivalentTo(Direction.Cardinal));
    }

    [Test]
    public void ReplayStateRefusesWhatNoRollGives()
    {
        uint[] fists = [BNpcBaseId.RocketPunchYellow, BNpcBaseId.RocketPunchBlue, BNpcBaseId.RocketPunchBlue, BNpcBaseId.RocketPunchYellow,
                        BNpcBaseId.RocketPunchYellow, BNpcBaseId.RocketPunchBlue, BNpcBaseId.RocketPunchBlue, BNpcBaseId.RocketPunchYellow];
        bool[] arms = [true, false, true, false, true, false];
        TopP5DeltaState? Replay(PartyRole[]? order = null, uint[]? fistColors = null, bool[]? armRotations = null,
                                float eye = 0f, int monitor = 0, int far = 2)
            => TopP5DeltaState.FromNetworkReplay(order ?? Order, fistColors ?? fists, monitor, true, true, eye, true,
                                                 armRotations ?? arms, RegenHealer, OffTank, far);

        Assert.That(Replay(eye: MathF.PI / 2)?.EyeSpawn, Is.EqualTo(Direction.E));
        Assert.That(Replay(eye: 0.3f), Is.Null, "an eye between the cardinals");
        Assert.That(Replay(eye: float.NaN), Is.Null, "no eye");
        Assert.That(Replay(order: Order[..7]), Is.Null, "seven seats");
        Assert.That(Replay(order: [.. Order[..7], MainTank]), Is.Null, "a seat twice");
        Assert.That(Replay(fistColors: [.. fists[..7], BNpcBaseId.OmegaHelper]), Is.Null, "a fist that isn't one");
        Assert.That(Replay(armRotations: arms[..5]), Is.Null, "five arms");
        Assert.That(Replay(monitor: 4), Is.Null, "a monitor off the close pairs");
        Assert.That(Replay(far: -1), Is.Null, "no Distant World slot");
    }
}
