using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Ping;

namespace AnoMech.Tests.PingSimulation;

// What the server knows of someone who stands, runs, stops, turns or is moved, some time later.
public class SendHistoryTests
{
    private const float Frame = 1f / 60f;
    private const float RunSpeed = 6f;

    private SendHistory history = null!;
    private Placement at;
    private double now;

    [SetUp]
    public void SetUp()
    {
        history = new SendHistory();
        now = 0;
        at = new Placement(Vector3.Zero, 0f);
        Stand(1f);
    }

    private void Stand(float seconds) => Go(seconds, 0f);
    private void Run(float seconds) => Go(seconds, RunSpeed);

    private void Go(float seconds, float speed)
    {
        for (var i = 0; i < MathF.Round(seconds / Frame); i++)
        {
            at = at with { Position = at.Position + new Vector3(speed * Frame, 0f, 0f) };
            history.Sample(at, now += Frame);
        }
    }

    private float Known(float ago) => history.At(now - ago).Position.X;

    [Test]
    public void AStopIsKnownAfterTheLookBackAndNotBefore()
    {
        Run(0.5f);
        Stand(0.1f);
        Assert.That(Known(0.16f), Is.LessThan(at.Position.X - 0.5f));
        Stand(0.1f);
        Assert.That(Known(0.16f), Is.EqualTo(at.Position.X).Within(1e-4f));
    }

    [Test]
    public void SomeoneRunningIsNeverKnownAheadOfWhereTheyWere()
    {
        for (var i = 0; i < 120; i++)
        {
            Run(Frame);
            var were = at.Position.X - RunSpeed * 0.16f;
            Assert.That(Known(0.16f), Is.LessThanOrEqualTo(MathF.Max(0f, were) + RunSpeed * Frame + 1e-3f));
            Assert.That(Known(0.16f), Is.GreaterThanOrEqualTo(were - RunSpeed * 0.4f));
        }
    }

    [Test]
    public void AnActionTellsTheSpotItWasPressedAt()
    {
        Run(0.2f);
        history.Send(at);
        var pressed = at.Position.X;
        Run(0.1f);
        Assert.That(Known(0.1f), Is.EqualTo(pressed).Within(RunSpeed * Frame + 1e-3f));
    }

    [Test]
    public void ATurnOnTheSpotIsTold()
    {
        at = at with { Rotation = 2f };
        Stand(0.1f);
        Assert.That(history.At(now - 0.05).Rotation, Is.EqualTo(2f));
        Assert.That(history.At(now - 0.15).Rotation, Is.EqualTo(0f));
    }

    [Test]
    public void AMoveTheServerMadeIsKnownAtOnce()
    {
        at = at with { Position = new Vector3(0f, 0f, 15f) };
        history.Sample(at, now += Frame);
        Assert.That(history.At(now - 0.3).Position.Z, Is.EqualTo(15f));
    }

    [Test]
    public void StandingStillIsNothingToTell()
    {
        Assert.That(history.SentBetween(now - 0.6, now - 0.1), Is.False);
        Run(0.1f);
        Stand(0.2f);
        Assert.That(history.SentBetween(now - 0.6, now - 0.1), Is.True);
    }
}
