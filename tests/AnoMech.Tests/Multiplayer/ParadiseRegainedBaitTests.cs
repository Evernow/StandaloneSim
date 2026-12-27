using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Each client's bot steps clear of the lines as its own screen shows them, whoever's client aimed them from the wrong spot.
public class ParadiseRegainedBaitTests
{
    private const PartyRole Host = PartyRole.MeleeDpsA;
    // Long enough for the host to see it over the line.
    private const float WrongFor = 0.7f;

    [Test]
    public void BaitsALittleOffKillNobody([Range(0, 2)] int strat, [Values(0.0, 0.125)] double oneWay)
    {
        var plan = ParadiseStrat(strat);
        var link = TestRelay.Perfect with { Name = $"{oneWay * 2000:F0} ms ping", UploadLatency = oneWay, DownloadLatency = oneWay, DownloadJitter = oneWay * 0.25 };
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), strat, 1, new PlayerSeat(Host), PerRole.All.Where(r => r != Host).Select(r => new PlayerSeat(r)).ToList(), peerLink: link,
            beforeFrame: client =>
            {
                if (client.IsHost && client.Game.Catalog.Scenarios.OfType<FruP5PandoraScenario>().Single() is { StartPoints.Picked: 0 } pandora)
                {
                    pandora.StartPoints!.Picked = (int)P5Practice.ParadiseRegainedOne;
                    client.Multiplayer.PublishScenarioSettings(pandora);
                }
                var round = plan.BaitsRound(client.Seat);
                if (client.Game.ActiveScenario is null || client.Game.World.Events.Elapsed - LinesAt(round) is not (> -WrongFor and < 0f)) return;
                var bait = plan.LineSpot(client.Seat, round)!.Value;
                client.Game.World.Party.Get(client.Seat)!.SetPosition(Vector3.Transform(bait, Matrix4x4.CreateRotationY(-MathF.Sign(bait.X) * MathF.PI / 10f)));
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, () => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s")));
    }
}
