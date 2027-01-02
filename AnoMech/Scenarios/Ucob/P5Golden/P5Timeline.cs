using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Ucob.P5Exaflares;

namespace AnoMech.Scenarios.Ucob.P5Golden;

public enum P5Start
{
    MornAfah1,
    AkhMorn1,
    Exaflares1,
    MornAfah2,
    Exaflares2,
    AkhMorn3,
    Exaflares3,
    AkhMorn4,
    Exaflares4,
    Enrage,
}

// Seconds from the first Morn Afah's cast, a script that never varies.
// Casts are when the bar appears; anything without one is its effect.
public static class P5Timeline
{
    // From the pull, at a typical pace.
    public const float SincePull = 816f;
    // Both adds down.
    public const float AddsFall = -62.3f;
    public const float GoldenGimmick = -8.51f;
    public const float BahamutLands = -3.16f;
    public const float MusicStarts = -1.42f;
    public const float Targetable = -0.09f;
    public const float AutoAttackInterval = 3f;

    public static readonly float[] MornAfahs = [0f, 55.07f, 88.4f, 138.16f, 189f];
    public const float MornAfahLandsAfterCast = 5.97f;
    public static readonly float[] AttacksAfterMornAfah = [3f, 3f, 0.95f, 3f, 3f];

    public static readonly float[] AkhMorns = [8.15f, 39.65f, 102.54f, 152.28f];
    public const float AkhMornLandsAfterCast = 3.97f;
    public const int FirstAkhMornHits = 3;
    // From the first hit; each cast takes one more than the last.
    private static readonly float[] LaterHits = [2.1f, 3.17f, 4.24f, 5.31f, 6.38f];
    public const float AttacksAfterAkhMorn = 1f;

    // How long after the last hit of an Akh Morn the next one's tank provokes.
    private const float TradesAfterAkhMorn = 2.2f;

    public static readonly IReadOnlyList<TankStretch> Tanks = [AkhMorn(0), AkhMorn(1), AkhMorn(2), AkhMorn(3)];

    private static TankStretch AkhMorn(int index)
        => new($"Akh Morn {index + 1}", index == 0 ? float.MinValue : AkhMornEnds(index - 1) + TradesAfterAkhMorn, AkhMornEnds(index)) { Invulnerable = true };

    public static (float From, float Until) Run(P5Start start, bool keepsGoing) => (OriginOf(start), EndOf(start, keepsGoing));

    public static readonly float[] Exaflares = [20.48f, 69.21f, 118.96f, 169.79f];

    public const float Enrage = 197.15f;
    public const float EnrageLandsAfterCast = 10.04f;
    // From the first hit, one player each.
    public static readonly float[] EnrageHits = [0f, 2.19f, 3.39f, 4.58f, 5.72f, 6.87f, 8.07f];
    // From a hit to its player going down.
    public const float EnrageKillsAfter = 0.89f;

    // The slowest real kill's.
    public const float BahamutFalls = 215.8f;

    // Filled for the party before he lands; whoever lives through a Morn Afah adds to it.
    internal static readonly LimitGaugeFills LimitGauge = new(-18.85f, 30_000f, [.. MornAfahs.Select(cast => (cast + MornAfahLandsAfterCast, 9000f))]);

    private const float OpeningLead = 9f;

    public static ReadOnlySpan<float> HitsAfterFirst(int akhMorn) => LaterHits.AsSpan(0, FirstAkhMornHits - 1 + akhMorn);

    // The last one begun by then.
    public static int AkhMornAt(float t) => System.Math.Max(0, System.Array.FindLastIndex(AkhMorns, began => began <= t));

    public static float AkhMornEnds(int akhMorn) => AkhMorns[akhMorn] + AkhMornLandsAfterCast + HitsAfterFirst(akhMorn)[^1];

    // What an Exaflare set's own clock reads at its cast.
    public static float SetStarts(int set) => Exaflares[set] - UcobP5ExaflaresState.BossCastAt;

    // Each comes as the last hit before it has landed. A set of Exaflares is still going as the next cast begins.
    private static readonly IReadOnlyList<(string Label, float Origin, string Covers)> Parts =
    [
        ("Morn Afah 1", -OpeningLead, "Bahamut turning golden, then the first Morn Afah."),
        ("Akh Morn 1", 6.2f, "The first Akh Morn, until its third hit."),
        ("Exaflares 1", 15.5f, "The first set of Exaflares and Akh Morn 2, until its fourth hit."),
        ("Morn Afah 2", 49.3f, "The second Morn Afah, until it lands."),
        ("Exaflares 2", 62.2f, "The second set of Exaflares and Morn Afah 3, until it lands."),
        ("Akh Morn 3", 95.2f, "The third Akh Morn, until its fifth hit."),
        ("Exaflares 3", 113.2f, "The third set of Exaflares and Morn Afah 4, until it lands."),
        ("Akh Morn 4", 145.3f, "The fourth Akh Morn, until its sixth hit."),
        ("Exaflares 4", 163.4f, "The last set of Exaflares and Morn Afah 5, until it lands."),
        ("Enrage", 195.2f, "The enrage, one player after another until Bahamut falls."),
    ];

    public static float OriginOf(P5Start start) => Parts[(int)start].Origin;

    public static (uint ActionId, float At) FirstCastOf(P5Start start) => start switch
    {
        P5Start.MornAfah1 => (UcobConstants.ActionId.MornAfah, MornAfahs[0]),
        P5Start.AkhMorn1 => (UcobConstants.ActionId.AkhMorn, AkhMorns[0]),
        P5Start.Exaflares1 => (UcobConstants.ActionId.Exaflare, Exaflares[0]),
        P5Start.MornAfah2 => (UcobConstants.ActionId.MornAfah, MornAfahs[1]),
        P5Start.Exaflares2 => (UcobConstants.ActionId.Exaflare, Exaflares[1]),
        P5Start.AkhMorn3 => (UcobConstants.ActionId.AkhMorn, AkhMorns[2]),
        P5Start.Exaflares3 => (UcobConstants.ActionId.Exaflare, Exaflares[2]),
        P5Start.AkhMorn4 => (UcobConstants.ActionId.AkhMorn, AkhMorns[3]),
        P5Start.Exaflares4 => (UcobConstants.ActionId.Exaflare, Exaflares[3]),
        _ => (UcobConstants.ActionId.MornAfahEnrage, Enrage),
    };

    // A part played alone stops where the next one starts.
    public static float EndOf(P5Start start, bool keepsGoing) => keepsGoing || start == P5Start.Enrage ? float.MaxValue : OriginOf(start + 1);

    public static bool Plays(P5Start start, bool keepsGoing, float at) => at >= OriginOf(start) && at < EndOf(start, keepsGoing);

    public static readonly IReadOnlyList<StartPoint> Starts =
        [new("Whole phase", 0f, "Golden Bahamut to his fall, enrage included."), .. Parts.Select(part => new StartPoint(part.Label, part.Origin + OpeningLead, part.Covers))];

    // Bahamut's HP, straight down to when he falls.
    public static float HpAt(float t) => Math.Clamp(1f - (t - Targetable) / (BahamutFalls - Targetable), 0f, 1f);
}
