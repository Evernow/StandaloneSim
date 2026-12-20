using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ass.CrypticFlames;

// The south wall's laser numbers, west to east. Each number's east-wall laser crosses its south-wall
// one on the south-west to north-east diagonal.
public sealed record LaserOrder(string Label, int[] WestToEast) : IRollValue
{
    public static readonly LaserOrder A = new("1 2 4 3", [1, 2, 4, 3]);
    public static readonly LaserOrder B = new("3 4 2 1", [3, 4, 2, 1]);
    public static readonly LaserOrder C = new("1 4 3 2", [1, 4, 3, 2]);
    public static readonly LaserOrder D = new("2 3 4 1", [2, 3, 4, 1]);

    public static readonly IReadOnlyList<LaserOrder> All = [A, B, C, D];

    public static readonly float[] Offsets = [-3f, -1f, 1f, 3f];
}

public sealed record WestMirrors(string Label, float[] Zs) : IRollValue
{
    public static readonly WestMirrors North = new("West mirrors north", [-15f, -5f, 5f]);
    public static readonly WestMirrors South = new("West mirrors south", [-5f, 5f, 15f]);

    public static readonly IReadOnlyList<WestMirrors> All = [North, South];
}

public sealed record NorthMirrors(string Label, float[] Xs) : IRollValue
{
    public static readonly NorthMirrors West = new("North mirrors west", [-10f, 0f]);
    public static readonly NorthMirrors East = new("North mirrors east", [0f, 10f]);

    public static readonly IReadOnlyList<NorthMirrors> All = [West, East];
}

public sealed record FirstMirrors(string Label, bool West) : IRollValue
{
    public static readonly FirstMirrors WestWall = new("West wall first", true);
    public static readonly FirstMirrors NorthWall = new("North wall first", false);
}

// A mirror on its wall: west ones face east, north ones south; each fires a line both ways.
public readonly record struct Mirror(Vector3 Position, float Facing)
{
    public bool RunsEastWest => MathF.Abs(MathF.Sin(Facing)) > 0.5f;
}

public sealed class AssCrypticFlamesRolls : RollsDefinition<AssCrypticFlamesRolls>
{
    public static readonly Roll<LaserOrder> Order = Roll.AnyOf<LaserOrder>().Ui("Laser numbers");
    public static readonly Roll<WestMirrors> West = Roll.AnyOf<WestMirrors>().Ui("West mirrors");
    public static readonly Roll<NorthMirrors> North = Roll.AnyOf<NorthMirrors>().Ui("North mirrors");
    public static readonly Roll<FirstMirrors> First = Roll.AnyOf<FirstMirrors>().Ui("First mirrors");
    public static readonly Roll<CastShadowFans> Fans = Roll.AnyOf<CastShadowFans>().Ui("Cast Shadow");

    public static readonly Assignment<BrandNumber> Brands =
        Roll.Assign(BrandNumber.First, BrandNumber.Second, BrandNumber.Third, BrandNumber.Fourth).Ui("Brand");
}

public static class AssCrypticFlamesRollsExtensions
{
    extension(Rolls<AssCrypticFlamesRolls> rolls)
    {
        public LaserOrder Order => rolls.Get(AssCrypticFlamesRolls.Order);
        public WestMirrors West => rolls.Get(AssCrypticFlamesRolls.West);
        public NorthMirrors North => rolls.Get(AssCrypticFlamesRolls.North);
        public FirstMirrors First => rolls.Get(AssCrypticFlamesRolls.First);
        public CastShadowFans Fans => rolls.Get(AssCrypticFlamesRolls.Fans);
        public Assigned<BrandNumber> Brands => rolls.Get(AssCrypticFlamesRolls.Brands);

        public IReadOnlyList<InfernLaser> Lasers =>
        [
            .. LaserOrder.Offsets.Select((x, i) => new InfernLaser(true, x, rolls.Order.WestToEast[i])),
            .. LaserOrder.Offsets.Select((x, i) => new InfernLaser(false, -x, rolls.Order.WestToEast[i])),
        ];

        public IReadOnlyList<Mirror> WestWallMirrors => [.. rolls.West.Zs.Select(z => new Mirror(new Vector3(-15f, 0f, z), MathF.PI / 2f))];
        public IReadOnlyList<Mirror> NorthWallMirrors => [.. rolls.North.Xs.Select(x => new Mirror(new Vector3(x, 0f, -20f), 0f))];
        public IReadOnlyList<Mirror> FirstSet => rolls.First.West ? rolls.WestWallMirrors : rolls.NorthWallMirrors;
        public IReadOnlyList<Mirror> SecondSet => rolls.First.West ? rolls.NorthWallMirrors : rolls.WestWallMirrors;
    }
}
