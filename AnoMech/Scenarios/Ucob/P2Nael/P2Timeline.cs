using System.Collections.Generic;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public enum P2Start
{
    Heavensfall,
    BahamutsFavor,
    Cauterize,
    LastQuotes,
}

public enum NaelMove
{
    LunarDynamo,
    IronChariot,
    ThermionicBeam,
    RavenDive,
    MeteorStream,
    DalamudDive,
}

// One of Nael's quotes: its NpcYell row and the two moves it calls, in order.
public sealed record P2Quote(ushort Yell, NaelMove First, NaelMove Second) : IRollValue
{
    public string Label => $"{Name(First)} then {Name(Second)}";

    private static string Name(NaelMove move) => move switch
    {
        NaelMove.LunarDynamo => "In",
        NaelMove.IronChariot => "Out",
        NaelMove.ThermionicBeam => "Stack",
        NaelMove.RavenDive => "Spread",
        NaelMove.MeteorStream => "Meteors",
        _ => "Dive",
    };

    public static readonly P2Quote InOut = new(UcobConstants.NpcYellId.InOut, NaelMove.LunarDynamo, NaelMove.IronChariot);
    public static readonly P2Quote InStack = new(UcobConstants.NpcYellId.InStack, NaelMove.LunarDynamo, NaelMove.ThermionicBeam);
    public static readonly P2Quote StackOut = new(UcobConstants.NpcYellId.StackOut, NaelMove.ThermionicBeam, NaelMove.IronChariot);
    public static readonly P2Quote StackIn = new(UcobConstants.NpcYellId.StackIn, NaelMove.ThermionicBeam, NaelMove.LunarDynamo);
    public static readonly P2Quote SpreadOut = new(UcobConstants.NpcYellId.SpreadOut, NaelMove.RavenDive, NaelMove.IronChariot);
    public static readonly P2Quote SpreadIn = new(UcobConstants.NpcYellId.SpreadIn, NaelMove.RavenDive, NaelMove.LunarDynamo);
    public static readonly P2Quote MeteorDive = new(UcobConstants.NpcYellId.MeteorDive, NaelMove.MeteorStream, NaelMove.DalamudDive);
    public static readonly P2Quote DiveStack = new(UcobConstants.NpcYellId.DiveStack, NaelMove.DalamudDive, NaelMove.ThermionicBeam);

    public static readonly IReadOnlyList<P2Quote> Loop = [InOut, InStack, StackOut, StackIn, SpreadOut, SpreadIn];
    public static readonly IReadOnlyList<P2Quote> All = [.. Loop, MeteorDive, DiveStack];
}

// Fight time 0 is Nael turning targetable.
public static class P2Timeline
{
    // From the pull, at a typical pace.
    public const float SincePull = 155.1f;
    public const float TwintaniaLeaves = -21.93f;
    public const float MusicChanges = -16.67f;
    // Twintania's is still fading out.
    public const float MusicStarts = MusicChanges + 1.5f;
    public const float Heavensfall = -13.55f;
    public static readonly float[] ThermionicBursts = [-9.58f, -5.43f];
    public static readonly float[] MeteorStreams = [-8.03f, -4.91f];
    public const float NaelPlaced = -2.06f;
    public const float DalamudDive = -2.01f;
    public static readonly float[] ClawSets = [0.14f, 36.72f, 73.00f, 139.5f];
    public const float ClawInterval = 0.805f;
    public const int ClawsPerSet = 5;
    public const float BahamutsFavor = 6.19f;
    public const float DamageUpAfterFavor = 3.8f;
    public const float DragonsArrive = 6.46f;
    public static readonly float[] ChainLightnings = [16.20f, 41.33f, 60.47f, 87.61f];
    public const float ThunderstruckAfterChain = 1.03f;
    public const float ThunderstruckSeconds = 5f;
    public const float SplashAfterChain = 6.06f;
    public static readonly float[] QuoteYells = [17.3f, 45.7f, 79.1f];
    public static readonly float[][] QuoteMoves = [[22.40f, 25.50f], [50.80f, 53.90f], [84.20f, 87.30f]];
    public static readonly float[][] LoopQuoteMoves = [[156.6f, 159.7f], [167.9f, 171.0f]];
    public const float YellBeforeMove = 5.1f;
    public static readonly float[] Iceballs =
    [
        19.20f, 21.25f, 23.31f, 25.36f, 34.49f, 36.54f, 38.59f, 40.65f,
        60.80f, 62.85f, 64.90f, 66.95f, 82.09f, 84.14f, 86.19f, 88.24f,
        96.38f, 97.50f, 98.61f, 99.73f, 100.84f, 101.96f, 103.07f, 104.19f,
    ];
    // Four rounds of four, then all eight: each round on the next four of one fixed order.
    public static int IceballOrderIndex(int iceball) => iceball < 16 ? iceball % 8 : iceball - 16;
    public static readonly float[] Fireballs = [28.25f, 43.40f, 69.57f, 90.74f];
    public const float TetherBeforeFireball = 5.10f;
    public static readonly float[] Deathstorms = [26.29f, 55.42f, 91.56f];
    public const float DoomAfterDeathstorm = 1.03f;
    public static readonly float[][] DoomSeconds = [[6f, 10f], [6f, 10f, 16f], [6f, 10f, 16f]];
    public static readonly float[][] Wings = [[26.35f, 30.50f], [54.67f, 58.82f, 62.97f], [91.13f, 95.28f, 99.43f]];
    public const float WingsLandsAfterCast = 2.99f;
    public const float CleanseAfterLanding = 0.9f;
    public const float CleanseWorksAfterShowing = 1.1f;
    public const float CleanseLasts = 11.3f;
    public static readonly float[] Ravensbeaks = [108.44f, 175.18f];
    public const float RavensbeakLandsAfterCast = 3.97f;
    // The soonest she attacks again after one lands.
    public const float AttacksAfterRavensbeak = 1f;
    public const float DivebombQuote = 117.65f;
    public static readonly float[] DivebombMarks = [117.65f, 121.66f, 125.67f];
    public static readonly float[] Hypernovas = [122.77f, 124.33f, 125.99f, 127.56f];
    public static readonly float[] Cauterizes = [124.9f, 128.85f, 132.8f];
    public const float CauterizeLandsAfterCast = 3.97f;
    public const float HypernovaPuddleShows = 1.35f;
    public const float HypernovaPuddleBurns = 1.75f;
    public const float HypernovaPuddleLasts = 11.7f;
    public const float AttacksStopForDive = 121.9f;
    public const float AttacksResumeAfterDive = 137.3f;
    public const float NaelLeavesForDive = 130.1f;
    public const float DivebombQuoteFirstMove = 132.2f;
    public static float DivebombQuoteSecondMove(P2Quote quote) => quote.First == NaelMove.MeteorStream ? 135.35f : 134.4f;
    public const float Push = 201.0f;
    public const float LeaveTimelineAfterPush = 0.09f;
    public const float DragonsGoneAfterPush = 2.18f;
    public const float NaelGoneAfterPush = 2.6f;

    public const float BurstLandsAfterCast = 3f;
    public const float RavensbeakLandsAfterCastPlusSwap = RavensbeakLandsAfterCast + 0.2f;
    // Nael lands this short of the player she dives on, on the side she came from.
    public const float RavenLandsShort = 3.06f;

    internal static readonly LimitGaugeFills LimitGauge = new(MusicChanges, 20_180f, []);
    // A tank's, for the divebombs' last wave.
    public const float LimitBreakLands = 128.7f;

    private const float TradesAfterDive = 5f;

    // The first as the music changes, after Twintania has gone; each other one as the last hit before it has landed.
    public static float OriginOf(P2Start start) => start switch
    {
        P2Start.BahamutsFavor => TradesAfterDive,
        P2Start.Cauterize => 112.65f,
        P2Start.LastQuotes => 143.3f,
        _ => MusicChanges,
    };

    // A part played alone stops where the next one starts.
    public static float EndOf(P2Start start, bool keepsGoing) => keepsGoing || start == P2Start.LastQuotes ? float.MaxValue : OriginOf(start + 1);

    public static (float From, float Until) Run(P2Start start, bool keepsGoing) => (OriginOf(start), EndOf(start, keepsGoing));

    public static bool Plays(P2Start start, bool keepsGoing, float at) => at >= OriginOf(start) && at < EndOf(start, keepsGoing);

    // Each Ravensbeak leaves its tank weak to her next attacks, so the tanks trade after every one.
    public static readonly IReadOnlyList<TankStretch> Tanks = [new("Dalamud Dive", Until: TradesAfterDive), new("Ravensbeak", TradesAfterDive)];

    public static readonly IReadOnlyList<StartPoint> Starts =
    [
        new("Whole phase", 0f, "Heavensfall to Nael leaving."),
        new("Heavensfall", 0f, "Heavensfall, the Thermionic Bursts and Meteor Streams, and Nael diving onto her tank."),
        new("Bahamut's Favor", OriginOf(P2Start.BahamutsFavor) - MusicChanges, "Her dragons arriving, then three quotes with Chain Lightning, Doom, ice and fire in between, until Ravensbeak."),
        new("Cauterize", OriginOf(P2Start.Cauterize) - MusicChanges, "The five dragons' divebombs and the quote after them, until the last Bahamut's Claw."),
        new("Last quotes", OriginOf(P2Start.LastQuotes) - MusicChanges, "Two more quotes and Ravensbeak, until Nael leaves."),
    ];
}
