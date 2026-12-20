using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ass.MirrorPortals;

public sealed record SidePortals(string Label, float WestZ) : IRollValue
{
    public static readonly SidePortals WestSouth = new("West portal south", 5f);
    public static readonly SidePortals WestNorth = new("West portal north", -5f);

    public static readonly IReadOnlyList<SidePortals> All = [WestSouth, WestNorth];
}

public sealed record CentreFacing(string Label, float Facing) : IRollValue
{
    public static readonly CentreFacing North = new("Centre faces north", MathF.PI);
    public static readonly CentreFacing East = new("Centre faces east", MathF.PI / 2f);
    public static readonly CentreFacing South = new("Centre faces south", 0f);
    public static readonly CentreFacing West = new("Centre faces west", -MathF.PI / 2f);

    public static readonly IReadOnlyList<CentreFacing> All = [North, East, South, West];
}

public sealed record PortalArrow(string Label, bool Clockwise) : IRollValue
{
    public static readonly PortalArrow Cw = new("Clockwise", true);
    public static readonly PortalArrow Ccw = new("Counterclockwise", false);
}

public sealed class AssMirrorPortalsRolls : RollsDefinition<AssMirrorPortalsRolls>
{
    public static readonly Roll<SidePortals> Sides = Roll.AnyOf<SidePortals>().Ui("Side portals");
    public static readonly Roll<CentreFacing> Centre = Roll.AnyOf<CentreFacing>().Ui("Centre portal");
    public static readonly Roll<PortalArrow> WestArrow = Roll.AnyOf<PortalArrow>().Ui("West arrow");
    public static readonly Roll<PortalArrow> CentreArrow = Roll.AnyOf<PortalArrow>().Ui("Centre arrow");
    public static readonly Roll<PortalArrow> EastArrow = Roll.AnyOf<PortalArrow>().Ui("East arrow");

    public static readonly Assignment<JumpTarget> Jumps = Roll.Assign(JumpTarget.First, JumpTarget.Second).Ui("Firesteel Strike");
}

public static class AssMirrorPortalsRollsExtensions
{
    extension(Rolls<AssMirrorPortalsRolls> rolls)
    {
        public SidePortals Sides => rolls.Get(AssMirrorPortalsRolls.Sides);
        public CentreFacing Centre => rolls.Get(AssMirrorPortalsRolls.Centre);
        public PortalArrow WestArrow => rolls.Get(AssMirrorPortalsRolls.WestArrow);
        public PortalArrow CentreArrow => rolls.Get(AssMirrorPortalsRolls.CentreArrow);
        public PortalArrow EastArrow => rolls.Get(AssMirrorPortalsRolls.EastArrow);
        public Assigned<JumpTarget> Jumps => rolls.Get(AssMirrorPortalsRolls.Jumps);

        public PortalSpot WestPortal => new(new Vector3(-15f, 0f, rolls.Sides.WestZ), MathF.PI / 2f, rolls.WestArrow.Clockwise);
        public PortalSpot CentrePortal => new(Vector3.Zero, rolls.Centre.Facing, rolls.CentreArrow.Clockwise);
        public PortalSpot EastPortal => new(new Vector3(15f, 0f, -rolls.Sides.WestZ), -MathF.PI / 2f, rolls.EastArrow.Clockwise);
        public IReadOnlyList<PortalSpot> Portals => [rolls.WestPortal, rolls.CentrePortal, rolls.EastPortal];
    }
}
