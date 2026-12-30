using System.Collections.Generic;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public enum P1Practice
{
    WholePhase,
    CyclonicBreak,
    FallOfFaith,
    LastTowers,
}

public sealed record P1PracticeEntry(P1Practice Practice, string Label, float Start, string Covers) : StartPoint(Label, Start, Covers);

public sealed class FruP1FatebreakerSettings : IStartPoints
{
    // Start: seconds since the pull.
    private static readonly P1PracticeEntry[] Entries =
    [
        new(P1Practice.WholePhase, "Whole phase", 0f, "The pull to the Fatebreaker's defeat."),
        new(P1Practice.CyclonicBreak, "Cyclonic Break", 0f, "The pull and the first cones, then Powder Mark Trail, Utopian Sky and Turn of the Heavens, up to Burnished Glory."),
        new(P1Practice.FallOfFaith, "Fall of Faith", 85f, "The four tethers and their charges, then Burnished Glory."),
        new(P1Practice.LastTowers, "Towers", 124.2f, "The second Powder Mark Trail, then the last line and its three towers."),
    ];

    public P1Practice Practice { get; set; }
    public AfterStart Then { get; set; }

    // How the bot tanks take it; null is what the picked strat's groups do.
    public P1Trail? FirstTrail { get; set; }
    public P1Trail? SecondTrail { get; set; }
    public P1SecondMark? SecondMark { get; set; }

    IReadOnlyList<StartPoint> IStartPoints.All => Entries;
    int IStartPoints.Picked { get => (int)Practice; set => Practice = (P1Practice)value; }

    internal bool KeepsGoing => Then == AfterStart.KeepGoing;

    internal bool Plays(P1Practice part) => Plays(Practice, KeepsGoing, part);

    public static P1PracticeEntry Of(P1Practice practice) => Entries[(int)practice];

    public static bool Plays(P1Practice practice, bool keepsGoing, P1Practice part)
        => practice == P1Practice.WholePhase || part == practice || keepsGoing && part > practice;
}
