using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ass.FinalBrand;

// A beacon of the diamond, and the way from the centre out to it.
public sealed record BeaconSide(string Label, float X, float Z) : IRollValue
{
    public const float Ring = 8f;

    public static readonly BeaconSide North = new("North", 0f, -1f);
    public static readonly BeaconSide East = new("East", 1f, 0f);
    public static readonly BeaconSide South = new("South", 0f, 1f);
    public static readonly BeaconSide West = new("West", -1f, 0f);

    // Clockwise from north.
    public static readonly IReadOnlyList<BeaconSide> All = [North, East, South, West];

    public Vector3 Outward => new(X, 0f, Z);

    public Vector3 Beacon => Outward * Ring;

    public bool OnNorthSouthAxis => X == 0f;

    public BeaconSide Turned(int quarters) => All[(All.ToList().IndexOf(this) + quarters + 4) % 4];

    public BeaconSide Opposite => Turned(2);
}

// The third beacon, a quarter turn from the first.
public sealed record ThirdBeacon(string Label, int Quarters) : IRollValue
{
    public static readonly ThirdBeacon Clockwise = new("Clockwise", 1);
    public static readonly ThirdBeacon CounterClockwise = new("Counterclockwise", -1);

    public static readonly IReadOnlyList<ThirdBeacon> All = [Clockwise, CounterClockwise];
}

public sealed class AssFinalBrandRolls : RollsDefinition<AssFinalBrandRolls>
{
    public static readonly Roll<BeaconSide> First = Roll.AnyOf<BeaconSide>().Ui("First beacon");
    public static readonly Roll<ThirdBeacon> Third = Roll.AnyOf<ThirdBeacon>().Ui("Third beacon");
    public static readonly Roll<CastShadowFans> Fans = Roll.AnyOf<CastShadowFans>().Ui("Cast Shadow");
    public static readonly Assignment<BrandNumber> Brands =
        Roll.Assign(BrandNumber.First, BrandNumber.Second, BrandNumber.Third, BrandNumber.Fourth).Ui("Brand");
}

public static class AssFinalBrandRollsExtensions
{
    // How far out each number's wire runs: #1 and #2 on the side of the beacon that picks the wall's
    // order, #3 and #4 across the centre.
    public static float WireOffset(int number) => number switch { 1 => 3f, 2 => 5f, 3 => -3f, _ => -5f };

    extension(Rolls<AssFinalBrandRolls> rolls)
    {
        public BeaconSide FirstBeacon => rolls.Get(AssFinalBrandRolls.First);
        public ThirdBeacon Third => rolls.Get(AssFinalBrandRolls.Third);
        public BeaconSide ThirdBeaconSide => rolls.FirstBeacon.Turned(rolls.Third.Quarters);
        public CastShadowFans Fans => rolls.Get(AssFinalBrandRolls.Fans);
        public Assigned<BrandNumber> Brands => rolls.Get(AssFinalBrandRolls.Brands);

        public IReadOnlyList<BeaconSide> FiringOrder => [rolls.FirstBeacon, rolls.FirstBeacon.Opposite, rolls.ThirdBeaconSide, rolls.ThirdBeaconSide.Opposite];

        // Every pull numbered the wires from whichever of its two beacons comes first: the south wall's
        // from the east or west one, the east wall's from the north or south one.
        public IReadOnlyList<InfernLaser> Lasers
        {
            get
            {
                var eastWest = rolls.FirstBeacon.OnNorthSouthAxis ? rolls.ThirdBeaconSide : rolls.FirstBeacon;
                var northSouth = rolls.FirstBeacon.OnNorthSouthAxis ? rolls.FirstBeacon : rolls.ThirdBeaconSide;
                return [.. Enumerable.Range(1, 4).Select(n => new InfernLaser(true, eastWest.X * WireOffset(n), n)),
                    .. Enumerable.Range(1, 4).Select(n => new InfernLaser(false, northSouth.Z * WireOffset(n), n))];
            }
        }
    }
}
