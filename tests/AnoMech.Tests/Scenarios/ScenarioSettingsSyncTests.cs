using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P2PartySynergy;
using AnoMech.Scenarios.Top.P5Omega;
using AnoMech.Scenarios.Top.P5Sigma;

namespace AnoMech.Tests;

// A peer takes the host's pinned settings as they were set, and refuses values this build can't use.
public class ScenarioSettingsSyncTests
{
    private sealed class Overrides
    {
        public Direction? North { get; set; }
        public bool? Flag { get; set; }
    }

    [Test]
    public void APinnedDirectionReachesThePeer()
    {
        var json = ScenarioSettingsSync.Serialize(new Overrides { North = Direction.SW, Flag = true });
        var peer = new Overrides();

        Assert.That(ScenarioSettingsSync.Apply(peer, json!), Is.True);
        Assert.That(peer.North, Is.EqualTo(Direction.SW));
        Assert.That(peer.Flag, Is.True);
    }

    [TestCase("""{"North":{"RadiansFromNorth":1e999}}""")]
    [TestCase("""{"North":{"RadiansFromNorth":"NaN"}}""")]
    public void ADirectionThatIsNoNumberNeverLands(string json)
    {
        var peer = new Overrides { North = Direction.N };

        ScenarioSettingsSync.Apply(peer, json);

        Assert.That(peer.North, Is.EqualTo(Direction.N));
    }

    [Test]
    public void APinnedSigmaGlitchReachesThePeerWithTheRest()
    {
        var host = new TopP5SigmaStateOverrides
        {
            NewNorthA = Direction.SE,
            CloseFarTether = GlitchType.Far,
            TowerNorthFlip = true,
            SpinnerRotation = Rotation.CounterClockwise,
            OmegaFForm = OmegaAttack.Legs,
        };
        host.HelloWorld[PartyRole.OffTank] = HelloWorldOption.Near;
        var json = ScenarioSettingsSync.Serialize(host);
        var peer = new TopP5SigmaStateOverrides();

        Assert.That(json, Is.Not.Null);
        Assert.That(ScenarioSettingsSync.Apply(peer, json!), Is.True);
        Assert.That(peer.CloseFarTether, Is.SameAs(GlitchType.Far));
        Assert.That(peer.NewNorthA, Is.EqualTo(Direction.SE));
        Assert.That(peer.TowerNorthFlip, Is.True);
        Assert.That(peer.SpinnerRotation, Is.SameAs(Rotation.CounterClockwise));
        Assert.That(peer.OmegaFForm, Is.SameAs(OmegaAttack.Legs));
        Assert.That(peer.HelloWorld[PartyRole.OffTank], Is.EqualTo(HelloWorldOption.Near));
    }

    [Test]
    public void APinnedPartySynergyGlitchReachesThePeerWithTheRest()
    {
        var host = new TopP2PartySynergyStateOverrides
        {
            NewNorthA = Direction.W,
            Glitch = GlitchType.Mid,
            AttackM = OmegaAttack.Shield,
            AttackF = OmegaAttack.Staff,
        };
        host.Stack[PartyRole.CasterDps] = true;
        var json = ScenarioSettingsSync.Serialize(host);
        var peer = new TopP2PartySynergyStateOverrides();

        Assert.That(json, Is.Not.Null);
        Assert.That(ScenarioSettingsSync.Apply(peer, json!), Is.True);
        Assert.That(peer.Glitch, Is.SameAs(GlitchType.Mid));
        Assert.That(peer.NewNorthA, Is.EqualTo(Direction.W));
        Assert.That(peer.AttackM, Is.SameAs(OmegaAttack.Shield));
        Assert.That(peer.AttackF, Is.SameAs(OmegaAttack.Staff));
        Assert.That(peer.Stack[PartyRole.CasterDps], Is.True);
    }

    // A name this build has no value for, or a record the host built itself.
    [TestCase("\"Up\"")]
    [TestCase("""{"Mul":5,"ActionId":123}""")]
    public void AMonitorSideThatIsNoNamedValueNeverLands(string monitorSide)
    {
        var peer = new TopP5OmegaStateOverrides { MonitorSide = MonitorSide.Left, FirstWaveCannonFront = false };

        Assert.That(ScenarioSettingsSync.Apply(peer, $$"""{"MonitorSide":{{monitorSide}},"FirstWaveCannonFront":true}"""), Is.True);
        Assert.That(peer.MonitorSide, Is.SameAs(MonitorSide.Left));
        Assert.That(peer.FirstWaveCannonFront, Is.True);
    }
}
