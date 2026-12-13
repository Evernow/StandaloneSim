using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P5Omega;

namespace AnoMech.Tests;

// Unpinned rolls in a seated party, and the replay a peer rebuilds them from.
public class TopP5OmegaStateTests
{
    private const int Seeds = 200;

    [Test]
    public void SecondHelloWorldMarksItsHoldersThenTheDoubleStacksWhoTookNoMonitor()
    {
        using var party = new SeatedParty();
        for (var seed = 0; seed < Seeds; seed++)
        {
            var state = new TopP5OmegaState(new Rng(seed), party.World.Party, new TopP5OmegaStateOverrides());
            Assert.That(state.HelloWorld2, Is.Unique.And.EquivalentTo(PerRole.All), $"seed {seed}");
            Assert.That(state.HelloWorld2.Take(2), Is.EqualTo(new[] { state.HelloWorldTargets[2], state.HelloWorldTargets[3] }), $"seed {seed}");
            Assert.That(state.HelloWorld2.Skip(2).Take(2),
                Is.EquivalentTo(state.DoubleDynamicTargets.List.Except(state.MonitorTargets.List)), $"seed {seed}");
        }
    }

    [Test]
    public void AReplayOfTheHostsRollRebuildsIt()
    {
        using var party = new SeatedParty();
        var host = new TopP5OmegaState(new Rng(7), party.World.Party, new TopP5OmegaStateOverrides());
        var shadow = Replay(party, host);
        Assert.That(shadow, Is.Not.Null);
        Assert.That(shadow!.HelloWorld2, Is.EqualTo(host.HelloWorld2));
        Assert.That(shadow.MonitorTargets.List, Is.EqualTo(host.MonitorTargets.List));
        Assert.That(shadow.OmegaAttacks, Is.EqualTo(host.OmegaAttacks));
    }

    private static IEnumerable<TestCaseData> BadSecondHelloWorlds()
    {
        yield return new TestCaseData((object)new[] { PartyRole.MainTank }).SetName("{m}(too short)");
        yield return new TestCaseData((object)Enumerable.Repeat(PartyRole.OffTank, 8).ToArray()).SetName("{m}(repeats)");
        yield return new TestCaseData((object)PerRole.All.Take(7).Append((PartyRole)9).ToArray()).SetName("{m}(no such seat)");
    }

    [TestCaseSource(nameof(BadSecondHelloWorlds))]
    public void AReplayWithoutEightDistinctSecondHelloWorldSeatsIsRefused(PartyRole[] helloWorld2)
    {
        using var party = new SeatedParty();
        var host = new TopP5OmegaState(new Rng(7), party.World.Party, new TopP5OmegaStateOverrides());
        Assert.That(Replay(party, host, helloWorld2), Is.Null);
    }

    [Test]
    public void AReplayWithAnUnknownAttackIsRefused()
    {
        using var party = new SeatedParty();
        var host = new TopP5OmegaState(new Rng(7), party.World.Party, new TopP5OmegaStateOverrides());
        Assert.That(Replay(party, host, attacks: [OmegaAttack.Legs, OmegaAttack.Sword, OmegaAttack.Staff, new(0x31, 1)]), Is.Null);
    }

    private static TopP5OmegaState? Replay(SeatedParty party, TopP5OmegaState host, PartyRole[]? helloWorld2 = null, OmegaAttack[]? attacks = null)
        => TopP5OmegaState.FromNetworkReplay(
            party.World.Party, host.HelloWorldTargets.List, host.DoubleDynamicTargets.List, host.MonitorTargets.List,
            host.HelloWorld1JumpOrder.List, host.AttackDirections.Select(d => d.RadiansFromNorth).ToArray(),
            attacks ?? host.OmegaAttacks.ToArray(), host.BettleSpawnDirection.RadiansFromNorth, host.FirstWaveCannonFront,
            host.MonitorSide == MonitorSide.Left, helloWorld2 ?? host.HelloWorld2.ToArray());
}
