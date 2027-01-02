using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

public enum P3Start
{
    Opening,
    Quickmarch,
    Blackfire,
    Fellruin,
    Heavensfall,
    Tenstrike,
    GrandOctet,
}

// Fight time 0 is Bahamut turning targetable. P3 is a fixed script: every pull ran it within 0.05s.
public static class P3Timeline
{
    // From the pull, at a typical pace.
    public const float SincePull = 309.1f;
    public const float NaelLeaves = -16.35f;
    public const float MusicChanges = -15.19f;
    // Nael's is still fading out.
    public const float MusicStarts = MusicChanges + 1.5f;
    public const float BahamutPlaced = -12.16f;
    public const float SeventhUmbralEra = -11.05f;
    public static readonly float[] CalamitousFlames = [-8.07f, -7.00f, -5.93f];
    public const float CalamitousBlaze = -3.04f;

    public const float Quickmarch = 17.39f;
    public const float Blackfire = 58.52f;
    public const float Fellruin = 109.74f;
    public const float Heavensfall = 162.06f;
    public const float Tenstrike = 223.25f;
    public const float GrandOctet = 280.29f;
    // Bahamut's Favor hands the fight to the adds, which P4 starts with.
    public const float Push = 338.6f;

    public static readonly IReadOnlyList<float> Trios = [Quickmarch, Blackfire, Fellruin, Heavensfall, Tenstrike, GrandOctet];

    // The ActionEffects of his busters.
    public static readonly float[] FlareBreaths =
    [
        6.15f,
        Quickmarch + 28.86f,
        Blackfire + 37.85f, Blackfire + 39.95f, Blackfire + 42.05f,
        Fellruin + 33.90f, Fellruin + 48.17f,
        Heavensfall + 48.85f, Heavensfall + 50.95f, Heavensfall + 53.05f,
        Tenstrike + 52.87f,
    ];

    // Cast starts; each lands LandsAfterCast later.
    public static readonly float[] Flattens = [10.25f, Quickmarch + 32.96f, Fellruin + 39.03f, Tenstrike + 45.73f];

    public const float LandsAfterCast = 3.97f;

    // Bahamut's own comings and goings: he hides as each trio starts, and turns targetable again.
    public const float HidesAfterTrio = 6.02f;
    public const float AddsShowAfterTrio = 7.12f;
    public static readonly IReadOnlyList<float> Returns =
        [Quickmarch + 17.53f, Blackfire + 22.6f, Fellruin + 22.5f, Heavensfall + 33.5f, Tenstrike + 25.3f];

    // Until then he stands where he came back, whoever his target is.
    public static readonly IReadOnlyList<float> Follows =
        [Quickmarch + 26.7f, Blackfire + 28.7f, Fellruin + 36.0f, Heavensfall + 39.7f, Tenstrike + 38.6f];

    public static class Qm
    {
        public const float Dives = 8.34f;
        public const float StackMarks = 15.30f;
        public const float Puddles = 15.37f;
        public const float Spread = 16.36f;
        public const float BahamutShows = 16.47f;
        public const float ShakerMarks = 17.60f;
        public const float Tethers = 18.60f;
        public const float Stack = 20.40f;
        public const float Shakers = 22.73f;
        public const float TempestWing = 24.75f;
        public const float TempestSplash = 25.91f;
    }

    public static class Bf
    {
        public const float DiveMark = 8.20f;
        public const float Dive = 8.38f;
        public static readonly float[] LiquidHells = [8.34f, 9.50f, 10.66f, 11.82f, 12.98f];
        public const float Beam = 11.37f;
        public const float TwintaniaHides = 14.2f;
        public const float Towers = 14.36f;
        public const float StackMarks = 15.30f;
        public static readonly float[] Hypernovas = [18.52f, 20.10f, 21.69f, 23.26f];
        public const float Stack = 20.40f;
        public const float BahamutShows = 21.5f;
        public const float Gigaflare = 22.70f;
        public const float NaelHides = 24.8f;
    }

    public static class Fr
    {
        public const float Quote = 8.3f;
        public const float Tethers = 13.30f;
        public const float FirstMove = 13.42f;
        public const float SecondMove = 16.6f;
        public const float Profusion = 15.37f;
        public const float TempestWing = 19.43f;
        public const float NaelHides = 19.7f;
        public const float TempestSplash = 20.59f;
        public const float Gigaflare = 22.56f;
        public const float MeteorStream = 23.75f;
        public const float TwintaniaHides = 24.5f;
    }

    public static class Hf
    {
        public const float DiveMarks = 8.20f;
        public const float Dives = 8.38f;
        public const float Towers = 14.36f;
        public const float HeavensfallCast = 14.86f;
        public const float Puddles = 15.37f;
        public const float Heavensfall = 19.95f;
        // Two opposite slices each, turning one slice at a time.
        public static readonly float[] Bursts = [23.96f, 25.97f, 26.50f, 27.04f, 27.57f, 28.11f, 28.64f, 29.17f];
        public const float BurstLandsAfterCast = 2.98f;
        public static readonly float[] Hypernovas = [25.53f, 27.12f, 28.71f];
        public const float TwintaniaShows = 28.5f;
        public const float FireballMark = 29.70f;
        public const float NaelHides = 30.3f;
        public const float BahamutShows = 32.4f;
        public const float Gigaflare = 33.70f;
        public const float Fireball = 34.77f;
        public const float TwintaniaHides = 36.8f;
        // The floor cracking open and closing again: seconds after Heavensfall, and Piece4's beat.
        public static readonly (float After, uint State, uint Beat)[] Floor =
            [(0f, 0x4, 0x8), (0.5f, 0x10, 0x20), (4.0f, 0x40, 0x80), (5.8f, 0x100, 0x200), (7.6f, 0x400, 0x800), (9.4f, 0x1000, 0x2000), (11.1f, 0x4000, 0x8000)];
    }

    public static class Ts
    {
        public const float TwintaniaShows = 7.14f;
        public static readonly float[] GenerateMarks = [8.20f, 12.40f];
        public static readonly float[] Generates = [8.34f, 12.48f];
        public static readonly float[] MeteorStreams = [12.25f, 13.28f, 14.26f, 15.29f, 16.27f, 17.29f, 18.27f, 19.29f];
        public const float TwintaniaHides = 19.6f;
        public static readonly float[] ShakerMarks = [20.20f, 25.40f];
        public const float BahamutShows = 24.3f;
        public static readonly float[] Shakers = [25.46f, 30.49f];
        public const float Gigaflare = 32.59f;
    }

    public static class Go
    {
        public const float DragonsPlaced = 0.4f;
        // Nael's and the first dragon's; the others every 2s, Bahamut's and Twintania's last.
        public const float LunarMark = 12.30f;
        public static readonly float[] DragonMarks = [12.30f, 14.30f, 16.30f, 18.30f, 20.30f];
        public const float LunarDive = 12.40f;
        public static readonly float[] Cauterizes = [19.45f, 21.50f, 23.55f, 25.60f, 27.65f];
        public const float MegaflareMark = 29.30f;
        public const float MegaflareDive = 29.59f;
        public const float Towers = 35.38f;
        public const float StackMarks = 36.30f;
        public const float TwistingMark = 38.30f;
        public const float TwistingDive = 38.61f;
        public const float Stack = 41.42f;
        // The last twisters are gone, and Bahamut is about to call his adds.
        public const float Over = 48.9f;
    }

    public const float TowerLandsAfterCast = 7.98f;
    public const float PuddleLandsAfterCast = 2.98f;
    public const float GigaflareLandsAfterCast = 5.97f;
    public const float ProfusionLandsAfterCast = 4.98f;

    // Time to look round before a practice start's trio begins, with the busters before it over.
    // Nothing ticks until Calamitous Blaze. A tank's goes before it, and another in Grand Octet.
    internal static readonly LimitGaugeFills LimitGauge = new(
        MusicChanges, 30_000f, [(-3.07f, 9000f), (14.23f, 1500f), (54.32f, 1500f), (138.2f, 1500f), (152.75f, 1500f), (321.73f, 1500f), (322.83f, 1500f)], TicksFrom: CalamitousBlaze);

    private const float PracticeLead = 3f;

    public static float TrioOf(P3Start start) => start == P3Start.Opening ? BahamutPlaced : Trios[(int)start - 1];

    public static float OriginOf(P3Start start) => start == P3Start.Opening ? MusicChanges : TrioOf(start) - PracticeLead;

    // A part played alone stops where the next one starts.
    public static float EndOf(P3Start start, bool keepsGoing) => keepsGoing || start == P3Start.GrandOctet ? GrandOctet + Go.Over : OriginOf(start + 1);

    public static (float From, float Until) Run(P3Start start, bool keepsGoing) => (OriginOf(start), EndOf(start, keepsGoing));

    public static bool Plays(P3Start start, bool keepsGoing, float at) => at >= OriginOf(start) && at < EndOf(start, keepsGoing);

    // Who uses the limit break, for Calamitous Blaze and in Grand Octet.
    public static readonly UcobDuty LimitBreakTank = new("Tank limit break:", PartyRole.OffTank, PartyRole.MainTank, CalamitousBlaze, GrandOctet + Go.Towers);

    // Flare Breath and Flatten between two trios; the tanks trade him while the trio before is being cast.
    public static readonly IReadOnlyList<TankStretch> Tanks =
    [
        Held("Before Quickmarch Trio", float.MinValue, Flattens[0] + LandsAfterCast),
        Held("After Quickmarch Trio", Quickmarch, Flattens[1] + LandsAfterCast),
        Held("After Blackfire Trio", Blackfire, FlareBreaths[4]),
        Held("After Fellruin Trio", Fellruin, FlareBreaths[6]),
        Held("After Heavensfall Trio", Heavensfall, FlareBreaths[9]),
        Held("After Tenstrike Trio", Tenstrike, FlareBreaths[10]),
    ];

    private static TankStretch Held(string label, float trio, float lastBuster) => new(label, trio + HidesAfterTrio, lastBuster) { Takes = "has him" };

    public static readonly IReadOnlyList<StartPoint> Starts =
    [
        new("Whole phase", 0f, "Bahamut's arrival to the end of Grand Octet."),
        new("Seventh Umbral Era", 0f, "Seventh Umbral Era, Calamitous Flame and Blaze, then Flare Breath and Flatten."),
        Part("Quickmarch Trio", P3Start.Quickmarch, "The trio, then Flare Breath and Flatten."),
        Part("Blackfire Trio", P3Start.Blackfire, "The trio, then three Flare Breaths."),
        Part("Fellruin Trio", P3Start.Fellruin, "The trio, then Flare Breath, Flatten and another Flare Breath."),
        Part("Heavensfall Trio", P3Start.Heavensfall, "The trio, then three Flare Breaths."),
        Part("Tenstrike Trio", P3Start.Tenstrike, "The trio, then Flatten and Flare Breath."),
        Part("Grand Octet", P3Start.GrandOctet, "All eight dives, then the towers, the stack and the last dive."),
    ];

    private static StartPoint Part(string label, P3Start start, string covers) => new(label, OriginOf(start) - MusicChanges, covers);
}
