using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3Monitors;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public class TopP3MonitorsStateTests
{
    private static readonly PartyRole[] Monitors = [MainTank, OffTank, CasterDps];
    private static readonly bool[] Sides = [true, false, true];
    private static readonly float[] Lags = [0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.1f, 0.2f, 0.3f];

    [Test]
    public void MonitorsNeverAllFireTheSameWay()
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var state = new TopP3MonitorsState(new Rng(seed), new SimParty(), new TopP3MonitorsStateOverrides());
            Assert.That(state.MonitorSides.Distinct().Count(), Is.EqualTo(2), $"seed {seed}");
        }
    }

    [Test]
    public void EveryLagIsWithinItsStagger()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var state = new TopP3MonitorsState(new Rng(seed), new SimParty(), new TopP3MonitorsStateOverrides());
            Assert.That(state.DepartureLags, Has.Count.EqualTo(8).And.All.InRange(0f, TopP3MonitorsState.MaxDepartureLag));
            Assert.That(state.SettleLags, Has.Count.EqualTo(8).And.All.InRange(0f, TopP3MonitorsState.MaxSettleLag));
        }
    }

    [Test]
    public void AReplayOfTheHostsRollIsTaken()
    {
        var state = TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, Lags, Lags);
        Assert.That(state, Is.Not.Null);
        Assert.That(state!.BossSide, Is.EqualTo(CleaveSide.Left));
        Assert.That(state.Monitors, Is.EqualTo(Monitors));
        Assert.That(state.MonitorSides, Is.EqualTo(new[] { CleaveSide.Left, CleaveSide.Right, CleaveSide.Left }));
        Assert.That(state.DepartureLags, Is.EqualTo(Lags));
    }

    [Test]
    public void AReplayNoRollCouldMakeIsRefused()
    {
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, [MainTank, MainTank, CasterDps], Sides, Lags, Lags), Is.Null, "a seat twice");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, [MainTank, OffTank, (PartyRole)12], Sides, Lags, Lags), Is.Null, "no such seat");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, [MainTank, OffTank], Sides, Lags, Lags), Is.Null, "two monitors");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, [true, false], Lags, Lags), Is.Null, "two sides");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, [.. Lags[..7]], Lags), Is.Null, "seven lags");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, [.. Lags[..7], float.NaN], Lags), Is.Null, "a NaN lag");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, [.. Lags[..7], -0.1f], Lags), Is.Null, "a negative lag");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, Lags, [.. Lags[..7], 0.5f]), Is.Null, "a settle past its stagger");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, null, Sides, Lags, Lags), Is.Null, "no monitors");
        Assert.That(TopP3MonitorsState.FromNetworkReplay(true, Monitors, Sides, null, Lags), Is.Null, "no lags");
    }
}
