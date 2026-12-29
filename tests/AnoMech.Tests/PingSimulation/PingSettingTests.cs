using AnoMech.PingSimulation;

namespace AnoMech.Tests.PingSimulation;

public class PingSettingTests
{
    private Configuration config = null!;
    private FakeProbe probe = null!;
    private VirtualClock clock = null!;
    private FakeFramework framework = null!;
    private PingSetting ping = null!;

    [SetUp]
    public void SetUp()
    {
        framework = FakeFramework.Create();
        DalamudServices.Install(nameof(Plugin.Framework), framework);
        ping = new PingSetting(config = new Configuration(), probe = new FakeProbe(), clock = new VirtualClock());
    }

    [TearDown]
    public void TearDown() => ping.Dispose();

    private void Run(double seconds)
    {
        for (var end = clock.Now + seconds; clock.Now < end;)
        {
            clock.AdvanceTo(clock.Now + 0.05);
            framework.RunPending();
        }
    }

    [Test]
    public void OffFromTheStartAndNoServerIsContacted()
    {
        ping.Measure();
        Run(10);
        Assert.That((ping.Enabled, ping.Timing, probe.Asked.Count), Is.EqualTo((false, (AnoMech.Core.Ping.PingTiming?)null, 0)));
    }

    [Test]
    public void SwitchingItOnMeasuresEveryRegionForFiveSecondsAndPicksTheClosest()
    {
        ping.Enable(true);
        Run(4.8);
        Assert.That(ping.Measuring, Is.Not.Null);
        Run(0.5);
        Assert.Multiple(() =>
        {
            Assert.That(ping.Measuring, Is.Null);
            Assert.That(ServerRegion.All.Select(ping.Of), Is.EqualTo(new int?[] { 76, 97, 174, 203 }));
            Assert.That(ping.Choice, Is.EqualTo("NA"));
            Assert.That(probe.Asked.GroupBy(h => h).Select(g => g.Count()), Is.All.EqualTo(10));
        });
    }

    [Test]
    public void TheAverageIsShown()
    {
        var answers = new Queue<double?>([60, 90, null]);
        probe.Answer = _ => answers.TryDequeue(out var ms) ? ms : null;
        probe.Only = ServerRegion.All[0].Host;
        ping.Enable(true);
        Run(6);
        Assert.That(ping.Of(ServerRegion.All[0]), Is.EqualTo(75));
    }

    [Test]
    public void SwitchingItOffStopsThePingsAtOnce()
    {
        ping.Enable(true);
        Run(1);
        ping.Enable(false);
        var asked = probe.Asked.Count;
        Run(10);
        Assert.That((probe.Asked.Count, ping.Measuring, config.MeasuredPings.Count), Is.EqualTo((asked, (PingMeasurement?)null, 0)));
    }

    [Test]
    public void SwitchedOffAndOnAgainOnlyTheNewMeasurementCounts()
    {
        ping.Enable(true);
        Run(2);
        ping.Enable(false);
        probe.Answer = _ => 120;
        ping.Enable(true);
        Run(6);
        Assert.That(ServerRegion.All.Select(ping.Of), Is.All.EqualTo(120));
    }

    [Test]
    public void ThePlayersOwnPickAndItsLastNumberStayWhenItsServerDoesNotAnswer()
    {
        ping.Enable(true);
        Run(6);
        ping.Choose("OCE");
        var before = ping.Ms;
        probe.Answer = host => host == ServerRegion.All[3].Host ? null : 50;
        ping.Measure();
        Run(6);
        Assert.That((ping.Choice, ping.Ms, ping.Silent(ServerRegion.All[3]), ping.Silent(ServerRegion.All[0])), Is.EqualTo(("OCE", (int?)before, true, false)));
    }

    [Test]
    public void WithNoAnswerAtAllNothingIsSimulatedUntilTheyEnterANumber()
    {
        probe.Answer = _ => null;
        ping.Enable(true);
        Run(6);
        Assert.That(ping.Timing, Is.Null);
        ping.Choose(PingSetting.Custom);
        ping.SetCustom(120);
        Assert.That(ping.Ms, Is.EqualTo(120));
    }

    // What was measured in the real game (UNVERIFIED anywhere else).
    [TestCase(76, 0.182f, 0.190f, 0.143f, 0.168f)]
    [TestCase(203, 0.387f, 0.396f, 0.340f, 0.360f)]
    public void ThePingComesToTheMeasuredDelays(int ms, float effectFrom, float effectTo, float lookFrom, float lookTo)
    {
        var timing = AnoMech.Core.Ping.PingTiming.Of(ms);
        Assert.Multiple(() =>
        {
            Assert.That(timing.PressToEffect, Is.InRange(effectFrom, effectTo));
            Assert.That(timing.LookBack, Is.InRange(lookFrom, lookTo));
        });
    }

    private sealed class FakeProbe : IPingProbe
    {
        private static readonly double[] Usual = [76, 97, 174, 203];

        public List<string> Asked { get; } = [];
        public string? Only { get; set; }
        public Func<string, double?> Answer { get; set; } = host => Usual[ServerRegion.All.ToList().FindIndex(r => r.Host == host)];

        public Task<double?> Once(string host, CancellationToken cancel)
        {
            Asked.Add(host);
            return Task.FromResult(Only is null || Only == host ? Answer(host) : null);
        }
    }
}
