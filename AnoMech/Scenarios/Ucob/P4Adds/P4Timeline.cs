using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ucob.P2Nael;

namespace AnoMech.Scenarios.Ucob.P4Adds;

public enum P4Start
{
    LiquidHell1,
    Busters,
    LiquidHell2,
}

// Nael's quotes here are three moves long.
public sealed record P4Quote(ushort Yell, NaelMove First, NaelMove Second, NaelMove Third) : IRollValue
{
    public string Label => string.Join(", ", Moves.Select(Name));

    public IReadOnlyList<NaelMove> Moves => [First, Second, Third];

    public bool StartsIn => First == NaelMove.LunarDynamo;

    private static string Name(NaelMove move) => move switch
    {
        NaelMove.LunarDynamo => "In",
        NaelMove.IronChariot => "Out",
        NaelMove.ThermionicBeam => "Stack",
        _ => "Spread",
    };

    public static readonly P4Quote OutStackSpread = new(UcobConstants.NpcYellId.OutStackSpread, NaelMove.IronChariot, NaelMove.ThermionicBeam, NaelMove.RavenDive);
    public static readonly P4Quote OutSpreadStack = new(UcobConstants.NpcYellId.OutSpreadStack, NaelMove.IronChariot, NaelMove.RavenDive, NaelMove.ThermionicBeam);
    public static readonly P4Quote InSpreadStack = new(UcobConstants.NpcYellId.InSpreadStack, NaelMove.LunarDynamo, NaelMove.RavenDive, NaelMove.ThermionicBeam);
    public static readonly P4Quote InOutSpread = new(UcobConstants.NpcYellId.InOutSpread, NaelMove.LunarDynamo, NaelMove.IronChariot, NaelMove.RavenDive);

    public static readonly IReadOnlyList<P4Quote> All = [OutStackSpread, OutSpreadStack, InSpreadStack, InOutSpread];
}

// Seconds from Bahamut's Favor on the adds, a script that never varies.
// Casts are when the bar appears; anything without one is its effect.
public static class P4Timeline
{
    public const float Targetable = 1.42f;
    public const float NaelAttacks = 1.42f;
    public const float TwintaniaAttacks = 2.45f;
    public const float AutoAttackInterval = 3.03f;

    public static readonly float[] Plummets = [9.58f, 66.31f];
    public static readonly float[] ClawSets = [9.58f, 66.34f];
    public const float ClawInterval = 0.8f;
    public const int ClawsPerSet = 5;
    public static readonly float[] LiquidHells = [12.88f, 75.59f];
    public const float LiquidHellInterval = 1.16f;
    public const int LiquidHellDrops = 5;
    public static readonly float[] Generates = [18.72f, 81.45f];
    public const float GenerateMarkLead = 0.09f;
    public const int OrbsPerGenerate = 3;
    public static readonly float[] Twisters = [23.89f, 41.04f, 86.63f, 103.77f];
    // The bar's end, where the spots lock.
    public const float TwisterLocksAfterCast = 1.7f;
    public const int TwistersPerCast = 4;
    public static readonly float[] Quotes = [28.61f, 91.3f];
    private static readonly float[] QuoteMoves = [5.08f, 8.19f, 11.26f];
    // Thermionic Beam comes a moment later than the other moves would.
    private const float BeamLag = 0.13f;
    public static readonly float[] Megaflares = [49.07f, 126f];
    public static readonly float[] DeathSentences = [58.19f, 113.92f];
    public static readonly float[] Ravensbeaks = [58.22f, 114.86f];
    public const float BusterLandsAfterCast = 3.97f;
    // The soonest an add attacks again after its buster lands.
    public const float AttacksAfterBuster = 1f;
    // How long a tank waits after the first of a pair of busters lands to take the other's add.
    public const float SwapAfterBuster = 0.25f;

    public static float MoveAt(P4Quote quote, int loop, int move)
        => Quotes[loop] + QuoteMoves[move] + (quote.Moves[move] == NaelMove.ThermionicBeam ? BeamLag : 0f);

    // The slowest real kill's: Nael at 0 HP. The gauge fills half a second later, and Teraflare no
    // longer waits for either add.
    public const float NaelFalls = 146.97f;
    public const float DiesAfterFalling = 1.93f;
    // UNVERIFIED how long the last one's own death animation takes.
    private const float GoesDown = 2f;
    public const float FuryAfterFall = 0.09f;
    // Closer together than this, the second one never gets to cast.
    public const float FuryNeeds = 0.5f;
    public const float NaelTalksAfterFall = 1.03f;
    public const float GaugeFull = 147.45f;

    // Long enough for the party to come in from where it appears.
    internal static readonly LimitGaugeFills LimitGauge = new(0f, 4540f, [(40.2f, 1500f), (54.2f, 1500f), (62.3f, 1500f)]);

    private const float OpeningLead = 3f;

    // Each comes as the last hit before it has landed.
    public static float OriginOf(P4Start start) => start switch
    {
        P4Start.Busters => 55f,
        P4Start.LiquidHell2 => 69.6f,
        _ => -OpeningLead,
    };

    // A part played alone stops where the next one starts, and the last with both adds down: Teraflare
    // is already on the way into the next phase.
    public static float EndOf(P4Start start, bool keepsGoing, float lastFalls)
        => keepsGoing || start == P4Start.LiquidHell2 ? lastFalls + DiesAfterFalling + GoesDown : OriginOf(start + 1);

    public static readonly IReadOnlyList<StartPoint> Starts =
    [
        new("Whole phase", 0f, "Twintania and Nael together, until both have fallen."),
        new("Liquid Hell 1", 0f, "Liquid Hell, Hatch, Twister, a quote, Twister again and Megaflare, until Megaflare lands."),
        new("Death Sentence and Ravensbeak", OriginOf(P4Start.Busters) + OpeningLead, "Both tankbusters and the trade, until the last Bahamut's Claw."),
        new("Liquid Hell 2", OriginOf(P4Start.LiquidHell2) + OpeningLead, "The second loop and the busters after it, until both adds have fallen."),
    ];

    // Each pair of busters leaves both tanks weak to the add that hit them, so they trade after every pair.
    public static readonly IReadOnlyList<TankStretch> Tanks = [new("Twintania and Nael") { Takes = "has Twintania first" }];

    public static (float From, float Until) Run(P4Start start, bool keepsGoing) => (OriginOf(start), EndOf(start, keepsGoing, NaelFalls));

    public static bool Plays(P4Start start, bool keepsGoing, float at) => at >= OriginOf(start) && at < EndOf(start, keepsGoing, NaelFalls);

    // How many times the tanks have traded adds by `t`.
    public static int SwapsBy(float t) => DeathSentences.Count(cast => t >= cast + BusterLandsAfterCast + SwapAfterBuster);

    // An add's HP, straight down to when it falls.
    public static float HpAt(float t, float falls) => Math.Clamp(1f - (t - Targetable) / (falls - Targetable), 0f, 1f);
}
