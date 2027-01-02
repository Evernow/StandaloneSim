using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.Ucob;

public class UcobConstants
{
    public const byte Level = 70;
    // Twintania, Nael and Bahamut all run at this, up to touching hitboxes, and set off again
    // once their target is this much further.
    public const float BossRunSpeed = 9f;
    public const float BossSetsOffPast = 0.5f;

    public static class Geometry
    {
        // The edge moves between phases: earlier phases stop knockbacks at ~24.5.
        public const float P5ArenaRadius = 21.8f;
    }

    // "Aether Markers": A/B/C on the rim, D and 1-4 inside. Scenario-local == world here,
    // since the arena centre is the zone origin.
    public static IReadOnlyList<Waymark> AetherWaymarks =>
    [
        new(WaymarkSlot.A,     new Vector3( 20.986f, 0f, -11.020f)),
        new(WaymarkSlot.B,     new Vector3(  9.315f, 0f,  21.971f)),
        new(WaymarkSlot.C,     new Vector3(-19.999f, 0f,  11.772f)),
        new(WaymarkSlot.D,     new Vector3(      0f, 0f,   9.000f)),
        new(WaymarkSlot.One,   new Vector3(      0f, 0f,  -8.000f)),
        new(WaymarkSlot.Two,   new Vector3( -8.000f, 0f,   5.000f)),
        new(WaymarkSlot.Three, new Vector3(  8.000f, 0f,   5.000f)),
        new(WaymarkSlot.Four,  new Vector3(      0f, 0f,   0.000f)),
    ];

    // JP PF's inverted triangle: 1 NW, 2 NE, 3 S, 4 centre, A north, B ENE and C SSW on the rim; no D.
    public static IReadOnlyList<Waymark> JpWaymarks =>
    [
        new(WaymarkSlot.A,     new Vector3(  0.0f, 0f, -9.6f)),
        new(WaymarkSlot.B,     new Vector3( 19.0f, 0f, -7.5f)),
        new(WaymarkSlot.C,     new Vector3( -7.7f, 0f, 19.6f)),
        new(WaymarkSlot.One,   new Vector3( -9.0f, 0f, -6.1f)),
        new(WaymarkSlot.Two,   new Vector3(  9.0f, 0f, -6.1f)),
        new(WaymarkSlot.Three, new Vector3(  0.0f, 0f,  9.0f)),
        new(WaymarkSlot.Four,  new Vector3(  0.0f, 0f,  0.0f)),
    ];

    // EU (LPDU) PF: A/B/C for the neurolinks, 1 centre, 4 north, D/2/3 on the rim for the dragons' dives.
    public static IReadOnlyList<Waymark> LpduWaymarks =>
    [
        new(WaymarkSlot.A,     new Vector3( -7.426f, 0f, -4.275f)),
        new(WaymarkSlot.B,     new Vector3(  7.371f, 0f, -4.194f)),
        new(WaymarkSlot.C,     new Vector3(  0.053f, 0f,  9.175f)),
        new(WaymarkSlot.D,     new Vector3( 19.336f, 0f, -7.212f)),
        new(WaymarkSlot.One,   new Vector3(  0.171f, 0f,  0.210f)),
        new(WaymarkSlot.Two,   new Vector3(  6.693f, 0f, 20.060f)),
        new(WaymarkSlot.Three, new Vector3(-18.469f, 0f,  8.431f)),
        new(WaymarkSlot.Four,  new Vector3(  0.263f, 0f, -7.805f)),
    ];

    // The arena's SharedGroup EObjs (UcobZone), by the layout each binds to; the pieces are only
    // bound, never played.
    public class ArenaLayoutId
    {
        public const uint DeathWall = 0x6C7D48;
        public const uint P5Arena = 0x6D0C52;
        public const uint Piece1 = 0x6C641C;
        public const uint Piece2 = 0x6C0E8A;
        public const uint Piece3 = 0x6C0D4C;
        public const uint Piece4 = 0x6C0D4B;
    }

    // Where every boss stands, hidden, from the pull to its first entrance.
    public static readonly Placement Backstage = new(new Vector3(0f, 0f, -15f), 0f);

    // The client loses whatever an actor is told before it exists, a few frames after its spawn.
    public const float ActorReady = 0.5f;

    public class BNpcBaseId
    {
        public const uint Twintania = 0x1FDF;
        public const uint Oviform = 0x1FE0;
        public const uint NaelDeusDarnus = 0x1FE1;
        // The four copies of her that carry every Meteor Stream.
        public const uint NaelGeminus = 0x1FE2;
        public const uint Firehorn = 0x1FE3;
        public const uint Iceclaw = 0x1FE4;
        public const uint Thunderwing = 0x1FE5;
        public const uint TailOfDarkness = 0x1FE6;
        public const uint FangOfLight = 0x1FE7;
        public const uint BahamutPrime = 0x1FE8;
        // The zone's own helper, as its pool spawns them.
        public const uint Helper = 0x18D6;
    }

    public class BNpcNameId
    {
        public const uint Twintania = 1482;
        public const uint Oviform = 2210;
        public const uint NaelDeusDarnus = 2612;
        public const uint NaelGeminus = 2628;
        public const uint Firehorn = 2630;
        public const uint Iceclaw = 2631;
        public const uint Thunderwing = 2632;
        public const uint FangOfLight = 6957;
        public const uint TailOfDarkness = 6958;
        public const uint BahamutPrime = 3210;
    }

    public class BNpcLayoutId
    {
        public const uint Twintania = 0x6BDC31;
        public const uint Oviform = 0x6BFF5D;
        public const uint BahamutPrime = 0x6BDC32;
        public const uint NaelDeusDarnus = 0x6BDC30;
    }

    public class EObjId
    {
        public const uint Twister = 0x1E8910;
        public const uint LiquidHell = 0x1E88FE;
        public const uint Neurolink = 0x1E88FF;
        public const uint WingsCleanse = 0x1E91D4;
        public const uint HypernovaPuddle = 0x1E91C1;
        public const uint EarthShakerPuddle = 0x1E9663;
    }

    public const uint DirectorEventId = 0x80037569;

    public class Director
    {
        // The server's count toward Teraflare, one update a second: DalamudGauge, how far.
        public const uint Gauge = 0x8000000C;
        public const uint DalamudGauge = 9;
        public const uint GaugeOff = 0xFFFFFFFF;
    }

    public class StatusId
    {
        public const ushort Neurolink = 344;
        // On Twintania herself, from her first neurolink on.
        public const ushort TwintaniasNeurolink = 627;
        public const ushort SlashingResistanceDown = 1272;
        public const ushort ManaHypersensitivity = 1434;
        public const ushort PiercingResistanceDown = 1435;
        // On everyone the Phoenix raised, to the end of the fight.
        public const ushort PhoenixsBlessing = 1436;
        public const ushort DamageUp = 290;
        public const ushort VulnerabilityDown = 350;
        // What an Earth Shaker leaves: a second one kills.
        public const ushort EarthShaken = 1053;
        public const ushort LohsDaih = 1437;
        // Hallowed Ground, Holmgang, Living Dead, Superbolide.
        public static readonly ushort[] Invulnerabilities = [82, 409, 810, 1836];
        public const ushort Doom = 210;
        public const ushort Firescorched = 464;
        public const ushort Icebitten = 465;
        public const ushort Thunderstruck = 466;
        public const ushort LastBastion = 196;
        public const ushort LandWaker = 863;
        public const ushort DarkForce = 864;
        public const ushort GunmetalSoul = 1931;
    }

    public class TetherId
    {
        public const ushort Fireball = 5;
        public const ushort TempestWing = 4;
        // Everyone to the add left standing, while its Fury casts.
        public const ushort Fury = 19;
        // The adds to Bahamut as he lends them his favor.
        public const ushort Favor = 67;
    }

    // Lohs Daih is a Transfiguration status: its param is the Transformation row the boss
    // takes on, not a stack count (param 1 turns him into a toad).
    public const int LohsDaihTransformation = 73;

    public class LockonId
    {
        public const uint Fireball = 117;
        public const uint Generate = 118;
        public const uint Divebomb = 0x14;
        public const uint MegaflareStack = 39;
        public const uint EarthShaker = 40;
        public const uint MegaflareDive = 41;
        public const uint TwistingDive = 42;
        public const uint LunarDive = 119;
    }

    public class ActionTimelineId
    {
        // Twintania's neurolink drop; its EObj follows ~1.3s later.
        public const ushort Neurolink = 0x94;
        public const ushort Hide = 0x1E39;
        public const ushort Show = 0x1E43;
        public const ushort DragonLeaves = 0x8F;
        public const ushort TwintaniaHides = 0x1E3A;
        public const ushort TwintaniaShows = 0x1E44;
        public const ushort BahamutArrives = 0x11D1;
        public const ushort BahamutRises = 0xC90;
        public const ushort BahamutLands = 0x11D2;
        // On a helper in the middle, as Bahamut turns golden.
        public const ushort GoldenGimmick = 0x176F;
    }

    public class WeatherId
    {
        public const byte Twintania = 2;
        public const byte Nael = 21;
        public const byte BahamutPrime = 30;
        public const byte Adds = 31;
        public const byte GoldenBahamut = 32;
    }

    public class BgmId
    {
        public const ushort Twintania = 173;
        public const ushort Nael = 199;
        public const ushort BahamutPrime = 238;
        public const ushort GoldenBahamut = 499;
    }

    // Nael's quotes, in the order she says the two moves.
    public class NpcYellId
    {
        public const ushort InOut = 6492;
        public const ushort InStack = 6493;
        public const ushort StackOut = 6494;
        public const ushort StackIn = 6495;
        public const ushort SpreadOut = 6496;
        public const ushort SpreadIn = 6497;
        public const ushort MeteorDive = 6500;
        public const ushort DiveStack = 6501;
        public const ushort FellruinSpreadIn = 6502;
        public const ushort FellruinInSpread = 6503;
        public const ushort OutStackSpread = 6504;
        public const ushort OutSpreadStack = 6505;
        public const ushort InSpreadStack = 6506;
        public const ushort InOutSpread = 6507;
    }

    public class BattleTalkId
    {
        public const uint NaelFalls = 18101;
    }

    public class KnockbackId
    {
        // UNVERIFIED: the throw DSR's Twister shares.
        public const uint Twister = 111;
        public const uint Heavensfall = 115;
    }

    public class ActionId
    {
        public const uint TwintaniaAutoAttack = 9895;
        public const uint Plummet = 9896;
        public const uint DeathSentence = 9897;
        public const uint Twister = 9898;
        public const uint TwisterBurst = 9899;
        public const uint Fireball = 9900;
        public const uint LiquidHell = 9901;
        public const uint Generate = 9902;
        public const uint Hatch = 9903;
        public const uint DeepHatch = 9904;
        public const uint AethericProfusion = 9905;
        public const uint TwistingDive = 9906;
        public const uint TwinFury = 9907;
        public const uint NaelAutoAttack = 9908;
        public const uint BahamutsClaw = 9909;
        public const uint Ravensbeak = 9910;
        public const uint HeavensfallCast = 9911;
        public const uint Heavensfall = 9912;
        public const uint ThermionicBurst = 9913;
        public const uint Megaflare = 9914;
        public const uint IronChariot = 9915;
        public const uint LunarDynamo = 9916;
        public const uint ThermionicBeam = 9917;
        public const uint RavenDive = 9918;
        public const uint Hypernova = 9919;
        public const uint MeteorStream = 9920;
        public const uint DalamudDive = 9921;
        public const uint BahamutsFavor = 9922;
        public const uint LunarDive = 9923;
        public const uint WhiteFury = 9924;
        public const uint NaelFireball = 9925;
        public const uint Iceball = 9926;
        public const uint ChainLightning = 9927;
        public const uint ChainLightningSplash = 9928;
        public const uint Deathstorm = 9929;
        public const uint WingsOfSalvation = 9930;
        public const uint CauterizeFire = 9931;
        public const uint CauterizeIce = 9932;
        public const uint CauterizeThunder = 9933;
        public const uint CauterizeTail = 9934;
        public const uint CauterizeFang = 9935;
        public const uint AutoAttack = 9936;
        public const uint SeventhUmbralEra = 9937;
        public const uint CalamitousFlame = 9938;
        public const uint CalamitousBlaze = 9939;
        public const uint FlareBreath = 9940;
        public const uint Flatten = 9941;
        public const uint Gigaflare = 9942;
        public const uint TempestWing = 9943;
        public const uint TempestWingSplash = 9944;
        public const uint EarthShaker = 9945;
        public const uint EarthShakerCone = 9946;
        public const uint MegaflareSpread = 9948;
        public const uint MegaflarePuddle = 9949;
        public const uint MegaflareStack = 9950;
        public const uint MegaflareTower = 9951;
        public const uint MegaflareStrike = 9952;
        public const uint MegaflareDive = 9953;
        public const uint QuickmarchTrio = 9954;
        public const uint BlackfireTrio = 9955;
        public const uint FellruinTrio = 9956;
        public const uint HeavensfallTrio = 9957;
        public const uint TenstrikeTrio = 9958;
        public const uint GrandOctet = 9959;
        public const uint BahamutsFavorOnAdds = 9960;
        public const uint AkhMorn = 9962;
        public const uint AkhMornAgain = 9963;
        public const uint MornAfah = 9964;
        public const uint MornAfahEnrage = 9965;
        public const uint MornAfahEnrageAgain = 9966;
        public const uint Exaflare = 9967;       // 0x26EF, boss-body cast, no AOE of its own
        public const uint ExaflareFirst = 9968;  // 0x26F0, helper, 4.0s cast, arrow omen, 6y circle
        public const uint ExaflareRest = 9969;   // 0x26F1, helper, instant, 6y circle
    }
}
