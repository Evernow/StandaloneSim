using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ass.CrypticPortal;

// The four portals the Balls of Fire sit on: north and south always, and one of two west/east pairs,
// each with its arrow. Only these layouts have been seen, so the roll draws among them.
public sealed record FireballPortals(string Label, bool PairA, bool WestCw, bool NorthCw, bool SouthCw, bool EastCw) : IRollValue
{
    public static readonly FireballPortals A1 = new("A: ccw ccw ccw ccw", true, false, false, false, false);
    public static readonly FireballPortals A2 = new("A: cw cw cw ccw", true, true, true, true, false);
    public static readonly FireballPortals A3 = new("A: ccw cw cw ccw", true, false, true, true, false);
    public static readonly FireballPortals A4 = new("A: cw ccw cw ccw", true, true, false, true, false);
    public static readonly FireballPortals A5 = new("A: ccw cw cw cw", true, false, true, true, true);
    public static readonly FireballPortals A6 = new("A: ccw cw ccw cw", true, false, true, false, true);
    public static readonly FireballPortals B1 = new("B: cw ccw ccw ccw", false, true, false, false, false);
    public static readonly FireballPortals B2 = new("B: ccw ccw ccw cw", false, false, false, false, true);
    public static readonly FireballPortals B3 = new("B: cw cw ccw ccw", false, true, true, false, false);
    public static readonly FireballPortals B4 = new("B: cw ccw ccw cw", false, true, false, false, true);
    public static readonly FireballPortals B5 = new("B: cw cw cw cw", false, true, true, true, true);
    public static readonly FireballPortals B6 = new("B: ccw ccw cw cw", false, false, false, true, true);

    public static readonly IReadOnlyList<FireballPortals> All = [A1, A2, A3, A4, A5, A6, B1, B2, B3, B4, B5, B6];

    // West, north, south, east.
    public IReadOnlyList<PortalSpot> Portals =>
    [
        new(new Vector3(-5f, 0f, PairA ? 10f : -10f), MathF.PI / 2f, WestCw),
        new(new Vector3(0f, 0f, -15f), 0f, NorthCw),
        new(new Vector3(0f, 0f, 15f), MathF.PI, SouthCw),
        new(new Vector3(5f, 0f, PairA ? -10f : 10f), -MathF.PI / 2f, EastCw),
    ];
}

public sealed class AssCrypticPortalRolls : RollsDefinition<AssCrypticPortalRolls>
{
    public static readonly Roll<FireballPortals> Portals = Roll.AnyOf<FireballPortals>().Ui("Portals");

    public static readonly Assignment<JumpTarget> Jumps = Roll.Assign(JumpTarget.First, JumpTarget.Second).Ui("Firesteel Strike");
}

public static class AssCrypticPortalRollsExtensions
{
    extension(Rolls<AssCrypticPortalRolls> rolls)
    {
        public FireballPortals Portals => rolls.Get(AssCrypticPortalRolls.Portals);
        public Assigned<JumpTarget> Jumps => rolls.Get(AssCrypticPortalRolls.Jumps);
    }
}
