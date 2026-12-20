using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Scenarios.Ass.AssConstants;

namespace AnoMech.Scenarios.Ass.Banishment;

// One strip's two portals: both face east at x -13 and 3, or both west at x -3 and 13, and one of
// them has its arrow into the arena.
public sealed record BanishmentPortals(string Label, bool FacingEast, bool WesternClockwise) : IRollValue
{
    public static readonly BanishmentPortals EastWesternCw = new("East, west one clockwise", true, true);
    public static readonly BanishmentPortals EastEasternCw = new("East, east one clockwise", true, false);
    public static readonly BanishmentPortals WestWesternCw = new("West, west one clockwise", false, true);
    public static readonly BanishmentPortals WestEasternCw = new("West, east one clockwise", false, false);

    public static readonly IReadOnlyList<BanishmentPortals> All = [EastWesternCw, EastEasternCw, WestWesternCw, WestEasternCw];

    public IReadOnlyList<PortalSpot> In(float stripZ)
    {
        var facing = FacingEast ? MathF.PI / 2f : -MathF.PI / 2f;
        float[] xs = FacingEast ? [-13f, 3f] : [-3f, 13f];
        return [new(new Vector3(xs[0], 0f, stripZ), facing, WesternClockwise), new(new Vector3(xs[1], 0f, stripZ), facing, !WesternClockwise)];
    }
}

public sealed record BeaconPair(string Label, float Offset) : IRollValue
{
    public static readonly BeaconPair Outer = new("Outer", 13f);
    public static readonly BeaconPair Inner = new("Inner", 5f);

    public BeaconPair Other => this == Outer ? Inner : Outer;
}

// Each player's own portal: which way Rite of Passage carries them when it runs out.
public sealed record OwnPortal(string Label, ushort Param, float Shift) : IRollValue
{
    public static readonly OwnPortal NorthCw = new("North, clockwise", PlayerPortalParam.NorthB, -10f);
    public static readonly OwnPortal SouthCw = new("South, clockwise", PlayerPortalParam.SouthA, 10f);
    public static readonly OwnPortal NorthCcw = new("North, counter-clockwise", PlayerPortalParam.NorthA, -10f);
    public static readonly OwnPortal SouthCcw = new("South, counter-clockwise", PlayerPortalParam.SouthB, 10f);

    public static readonly IReadOnlyList<OwnPortal> All = [NorthCw, SouthCw, NorthCcw, SouthCcw];
}

public sealed class AssBanishmentRolls : RollsDefinition<AssBanishmentRolls>
{
    public static readonly Roll<BanishmentPortals> NorthPortals = Roll.AnyOf<BanishmentPortals>().Ui("North portals");

    public static readonly Roll<BanishmentPortals> SouthPortals = Roll.AnyOf<BanishmentPortals>().Ui("South portals");

    public static readonly Roll<BeaconPair> FirstBeacons = Roll.OneOf(BeaconPair.Outer, BeaconPair.Inner).Ui("First beacons");

    public static readonly Assignment<OwnPortal> OwnPortals =
        Roll.Assign(OwnPortal.NorthCw, OwnPortal.SouthCw, OwnPortal.NorthCcw, OwnPortal.SouthCcw).Ui("Own portal");
}

public static class AssBanishmentRollsExtensions
{
    extension(Rolls<AssBanishmentRolls> rolls)
    {
        public BanishmentPortals NorthPortals => rolls.Get(AssBanishmentRolls.NorthPortals);
        public BanishmentPortals SouthPortals => rolls.Get(AssBanishmentRolls.SouthPortals);
        public BeaconPair FirstBeacons => rolls.Get(AssBanishmentRolls.FirstBeacons);
        public Assigned<OwnPortal> OwnPortals => rolls.Get(AssBanishmentRolls.OwnPortals);

        public IReadOnlyList<PortalSpot> Portals => [.. rolls.NorthPortals.In(AssBanishmentScenario.NorthStripZ), .. rolls.SouthPortals.In(AssBanishmentScenario.SouthStripZ)];

        // The portal in each strip whose arrow points into the arena; the other throws outside it.
        public PortalSpot NorthLink => rolls.NorthPortals.In(AssBanishmentScenario.NorthStripZ).Single(p => ZelessGeometry.InArena(p.Destination));
        public PortalSpot SouthLink => rolls.SouthPortals.In(AssBanishmentScenario.SouthStripZ).Single(p => ZelessGeometry.InArena(p.Destination));
    }
}
