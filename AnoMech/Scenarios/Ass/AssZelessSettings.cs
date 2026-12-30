using System.Collections.Generic;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Ass;

public enum ZelessPractice
{
    WholeFight,
    CrypticPortal,
    CrypticFlames,
    Banishment,
    MirrorPortals,
    FinalBrand,
}

public sealed record ZelessPracticeEntry(ZelessPractice Practice, string Label, float Start, string Covers) : StartPoint(Label, Start, Covers);

public sealed class AssZelessSettings : IStartPoints
{
    // Start: seconds since the pull.
    private static readonly ZelessPracticeEntry[] Entries =
    [
        new(ZelessPractice.WholeFight, "Whole fight", 0f, "The pull to Zeless Gah's defeat."),
        new(ZelessPractice.CrypticPortal, "Cryptic Portal", 0f, "The pull and Show of Strength, then the fireballs through their portals, up to Firesteel Fracture."),
        new(ZelessPractice.CrypticFlames, "Cryptic Flames", 71.47f, "The lasers and mirrors with Cast Shadow in between, up to Show of Strength."),
        new(ZelessPractice.Banishment, "Banishment", 123.8f, "Show of Strength, then the two portal rides and Infern Wave, up to Firesteel Fracture."),
        new(ZelessPractice.MirrorPortals, "Mirror Portals", 195.12f, "The mirrors through their portals and Firesteel Strike, up to Show of Strength."),
        new(ZelessPractice.FinalBrand, "Final Brand", 247.98f, "The beacons, lasers, puddles and Cast Shadow all at once, up to the kill."),
    ];

    public ZelessPractice Practice { get; set; }
    public AfterStart Then { get; set; }

    IReadOnlyList<StartPoint> IStartPoints.All => Entries;
    int IStartPoints.Picked { get => (int)Practice; set => Practice = (ZelessPractice)value; }

    internal bool KeepsGoing => Then == AfterStart.KeepGoing;

    public static ZelessPracticeEntry Of(ZelessPractice practice) => Entries[(int)practice];

    public static bool Plays(ZelessPractice practice, bool keepsGoing, ZelessPractice part)
        => practice == ZelessPractice.WholeFight || part == practice || keepsGoing && part > practice;
}
