using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

public class CompassTests
{
    private const float Tolerance = 1e-4f;

    [TestCase(0f, 0f, -10f)]
    [TestCase(90f, 10f, 0f)]
    [TestCase(180f, 0f, 10f)]
    [TestCase(270f, -10f, 0f)]
    [TestCase(-90f, -10f, 0f)]
    public void BearingsGoClockwiseFromNorth(float bearing, float x, float z)
    {
        var point = Compass.Point(10f, bearing);
        Assert.That(point.X, Is.EqualTo(x).Within(Tolerance));
        Assert.That(point.Y, Is.EqualTo(z).Within(Tolerance));
    }

    // The same convention as the scenarios' Direction, which turns north onto its bearing.
    [Test]
    public void ItNamesTheSpotsDirectionDoes()
    {
        foreach (var direction in Direction.All)
        {
            var degrees = direction.RadiansFromNorth * 180f / MathF.PI;
            var turned = direction.Apply(new Vector3(0f, 0f, -10f));
            Assert.That(Vector2.Distance(Compass.Point(10f, degrees), new Vector2(turned.X, turned.Z)), Is.LessThan(Tolerance), direction.Name());
            Assert.That(Compass.Turn(Compass.Bearing(new Vector2(turned.X, turned.Z)), degrees), Is.EqualTo(0f).Within(Tolerance), direction.Name());
        }
    }

    [TestCase(10f, 30f, 20f)]
    [TestCase(350f, 10f, 20f)]
    [TestCase(10f, 350f, -20f)]
    [TestCase(0f, 180f, -180f)]
    [TestCase(180f, 0f, -180f)]
    [TestCase(-1000f, 0f, -80f)]
    public void ATurnIsTheShortestWayRound(float from, float to, float turn)
    {
        Assert.That(Compass.Turn(from, to), Is.EqualTo(turn).Within(Tolerance));
    }
}
