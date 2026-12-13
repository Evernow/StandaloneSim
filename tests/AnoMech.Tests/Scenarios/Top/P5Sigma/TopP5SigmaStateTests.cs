using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P5Sigma;

namespace AnoMech.Tests;

// The unpinned rolls of a full party over many seeds, and a peer's check of the host's rolls
// before its bot plays them.
public class TopP5SigmaStateTests
{
    private const int Seeds = 200;

    [Test]
    public void OmegaMStartsOnAnIntercardinal()
    {
        using var seated = new SeatedParty();
        Assert.That(Rolls(seated.World.Party).Select(s => s.NewNorthA).Distinct(), Is.EquivalentTo(Direction.Intercardinal));
    }

    [Test]
    public void EachSeatTakesOneSign()
    {
        using var seated = new SeatedParty();
        foreach (var state in Rolls(seated.World.Party))
            Assert.That(state.HandBait.List.Concat(state.HelloWorldJumpOrder.List).Concat(state.HelloWorldTargets.List),
                Is.EquivalentTo(PerRole.All));
    }

    [Test]
    public void APeerTakesOnlyRollsItsBotCanPlay()
    {
        using var seated = new SeatedParty();
        var party = seated.World.Party;
        var host = Rolls(party).First();
        TopP5SigmaState? Replay(PartyRole[]? order = null, PartyRole[]? jumpOrder = null, int? secondMissing = null)
            => TopP5SigmaState.FromNetworkReplay(party, order ?? host.Order.List, host.DynamisTargets.List,
                host.HelloWorldTargets.List, host.HandBait.List, jumpOrder ?? host.HelloWorldJumpOrder.List,
                host.NewNorthA.RadiansFromNorth, host.NewNorthB.RadiansFromNorth, host.TowerNorthFlipped,
                host.GlitchType == GlitchType.Far, host.SpinnerRotation == Rotation.Clockwise,
                host.OmegaFAttack == OmegaAttack.Staff, host.FirstMissing, secondMissing ?? host.SecondMissing);

        Assert.That(Replay(), Is.Not.Null);
        Assert.That(Replay(order: host.Order.List[..7]), Is.Null, "a tether pair short");
        Assert.That(Replay(jumpOrder: [.. host.HelloWorldJumpOrder.List[..3], host.HelloWorldJumpOrder[0]]), Is.Null, "a jumper twice");
        Assert.That(Replay(secondMissing: host.FirstMissing ^ 1), Is.Null, "both Wave Cannon skips in one pair");
    }

    private static IEnumerable<TopP5SigmaState> Rolls(SimParty party)
        => Enumerable.Range(0, Seeds).Select(seed => new TopP5SigmaState(new Rng(seed), party, new TopP5SigmaStateOverrides()));
}
