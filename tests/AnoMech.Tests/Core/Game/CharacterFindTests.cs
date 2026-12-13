using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Points around a source at the origin facing north, whose right is east: side 1 is its left
// (west), -1 its right (east).
public class CharacterFindTests
{
    private static readonly Placement FacingNorth = new(Vector3.Zero, MathF.PI);
    private static readonly IPositioned WestNear = IPositioned.From(new Vector3(-2f, 0f, 3f));
    private static readonly IPositioned WestFar = IPositioned.From(new Vector3(-15f, 0f, -8f));
    private static readonly IPositioned East = IPositioned.From(new Vector3(6f, 0f, 1f));

    private static CharacterFind<IPositioned> Find() => new([WestNear, WestFar, East]);

    [Test]
    public void OnSideTakesEveryoneOnThatSideAndNoOneElse()
    {
        Assert.That(Find().OnSide(FacingNorth, 1), Is.EqualTo(new[] { WestNear, WestFar }));
        Assert.That(Find().OnSide(FacingNorth, -1), Is.EqualTo(new[] { East }));
    }

    [Test]
    public void OnSideSkipsTheExcluded()
        => Assert.That(Find().OnSide(FacingNorth, 1, exclude: WestFar), Is.EqualTo(new[] { WestNear }));

    [Test]
    public void OnSideNFillsUpFromTheOtherSide()
    {
        var picked = Find().OnSideN(new Rng(1), FacingNorth, -1, count: 2);
        Assert.That(picked, Has.Count.EqualTo(2));
        Assert.That(picked[0], Is.EqualTo(East));
        Assert.That(picked[1], Is.Not.EqualTo(East));
    }
}
