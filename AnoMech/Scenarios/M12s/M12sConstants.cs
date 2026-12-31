using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

public static class M12sConstants
{
    public const byte Level = 100;

    // The duty's, for what its event objects answer to.
    public const uint DirectorEventId = 0x800375D1;

    public static class Geometry
    {
        public const float FloorHalfWidth = 20f;
        public const float FloorHalfDepth = 15f;
        public const float StageRadius = 20f;
        // Each of the four platforms Act 3 leaves is a square that wide.
        public const float PlatformHalfWidth = 5f;
    }

    public static class WeatherId
    {
        public const byte Lindwurm = 2;
        public const byte LindwurmII = 105;
        public const byte Dreaming = 106;
        public const byte InAVision = 107;
    }

    public static class BgmId
    {
        public const ushort Lindwurm = 20241;
        public const ushort LindwurmII = 20242;
    }

    public static class DirectorId
    {
        // Arg1: which parts of the floor are there to stand on. Goes along with each map effect that changes it.
        public const uint Floor = 0x8000000D;
        public const uint WholeFloor = 0x1;
        public const uint OnlyCardinalPlatforms = 0x1F1;
        public const uint HolesAtTheCorners = 0x1E01;
        public const uint OnlyIntercardinalPlatforms = 0xF;
        public const uint HolesAtTheCardinals = 0x1E001;
        public const uint Stage = 0x20000;
        public const uint SplitStage = 0x60000;

        public const uint BattleTalk = 0x80000027;
        public const uint BattleTalkSheet = 0x330A;
    }

    // Packet flags: low16 = state, high16 = timeline.
    public static class MapEffect
    {
        public const byte Floor = 0x00;
        public const uint OnlyCardinalPlatforms = 0x00020001;
        public const uint HolesAtTheCorners = 0x00200010;
        public const uint CornersClose = 0x00080004;
        public const uint OnlyIntercardinalPlatforms = 0x02000100;
        public const uint HolesAtTheCardinals = 0x08000400;
        public const uint CardinalsClose = 0x10000004;

        // Where each floor snake dives in, then where each comes out, in the order they do.
        public const byte FirstDiveIntercardinals = 0x0B;
        public const byte FirstDiveCardinals = 0x10;
        public const byte FirstRiseIntercardinals = 0x15;
        public const byte FirstRiseCardinals = 0x1A;
        public const uint SnakeHoleShow = 0x00010001;
        public const uint SnakeHoleHide = 0x00040004;

        public const byte Vision = 0x01;
        public const uint VisionBegins = 0x00080010;
        public const uint VisionStarts = 0x00200040;
        public const uint VisionShows = 0x00800100;
        public const uint VisionEnds = 0x02000400;
        public const uint VisionCleared = 0x08000010;
        public const uint VisionOver = 0x10000001;

        public const byte StageEdge = 0x1F;
        public const byte StageMiddle = 0x20;
        public const uint StageMiddleShow = 0x00020001;
        public const uint StageMiddleHide = 0x00080004;
        public const byte StageSplit = 0x21;
        public const uint StageSplitWarning = 0x00200010;
        public const uint StageSplits = 0x00800040;
        public const uint StageSplitsAgain = 0x02000040;
        public const uint StageWhole = 0x01000001;

        // The eight meteor towers.
        public const byte FirstTower = 0x22;
        public const uint TowerShow = 0x00020001;
        public const uint TowerSoaked = 0x00200010;
        public const uint TowerEmpty = 0x00400001;
        public const uint TowerHide = 0x00080004;
        // What the coil leaves to run into: all the way round but for its gap, or shut.
        public const byte CoilOpenNorth = 0x02;
        public const byte CoilShut = 0x0A;
        public const uint CoilShow = 0x00010001;
        public const uint CoilHide = 0x00040004;
    }

    public static class BNpcNameId
    {
        public const uint Lindwurm = 14378;
        public const uint LindwurmII = 14379;
        public const uint Lindschrat = 14380;
        public const uint Luzzelwurm = 14469;
        public const uint BloodVessel = 14381;
        public const uint ManaSphere = 14382;
        public const uint Understudy = 14383;
        public const uint TemporalTear = 14384;
    }

    public static class BNpcBaseId
    {
        public const uint Lindwurm = 19195;
        public const uint Head = 19196;
        // The floor snakes of Act 3, by which way they dive.
        public const uint FloorSnake = 19197;
        public const uint FloorSnakeB = 19239;
        public const uint FloorSnakeC = 19240;
        public const uint AutoAttacker = 19198;
        public const uint BloodVessel = 19199;
        public const uint PurpleOrb = 19200;
        public const uint GreenOrb = 19201;
        public const uint LindwurmII = 19202;
        public const uint Luzzelwurm = 19203;
        public const uint Lindschrat = 19204;
        public const uint BlackHole = 19205;
        public const uint WaterSphere = 19206;
        public const uint WindSphere = 19207;
        public const uint ThunderSphere = 19208;
        public const uint FireSphere = 19209;
        public const uint Understudy = 19210;
        public const uint TemporalTear = 19211;
        // What a clone leaves standing where it splits in two.
        public const uint Silhouette = 19241;
        // What is left of Lindwurm.
        public const uint Heart = 19217;
    }

    public static class LayoutId
    {
        public const uint Lindwurm = 0xB8C45C;
        public const uint Head = 0xB8C45D;
        public const uint FloorSnake = 0xB8C45E;
        public const uint FloorSnakeB = 0xB8D96A;
        public const uint FloorSnakeC = 0xB8D96B;
        public const uint BloodVessel = 0xB8C460;
        public const uint PurpleOrb = 0xB8C461;
        public const uint GreenOrb = 0xB8C462;
        public const uint LindwurmII = 0xB8C465;
        public const uint Luzzelwurm = 0xB8C466;
        public const uint Lindschrat = 0xB8C467;
        public const uint BlackHole = 0xB8C468;
        public const uint WaterSphere = 0xB8C469;
        public const uint WindSphere = 0xB8C46A;
        public const uint ThunderSphere = 0xB8C46B;
        public const uint FireSphere = 0xB8C46C;
        public const uint Understudy = 0xB8C46D;
        public const uint Silhouette = 0xB8D97E;
        public const uint Heart = 0xB8CD13;
        public const uint VesselNorth = 0xB8A82E;
        public const uint VesselEast = 0xB8A831;
        public const uint VesselSouth = 0xB8A833;
        public const uint VesselWest = 0xB8A836;
        public const uint VesselExtraEast = 0xB8A838;
        public const uint VesselExtraWest = 0xB8A839;
        // Act 1's vessels that burst: those that leave the northeast free, then the northwest.
        public static readonly uint[] BurstingLeavesNortheast = [0xB8A828, 0xB8A829, 0xB8A82A, 0xB8A82B, 0xB8A82C];
        public static readonly uint[] BurstingLeavesNorthwest = [0xB8A823, 0xB8A824, 0xB8A825, 0xB8A826, 0xB8A827];
        public const uint TemporalTear = 0xB8C46E;
        // The meteors', in the order of their towers' map effects.
        public static readonly IReadOnlyList<uint> Meteors = [0xB8B152, 0xB8B155, 0xB8B156, 0xB8B157, 0xB8B158, 0xB8B159, 0xB8B15A, 0xB8B15B];
        // The bursting ones, by where they are.
        public const uint NorthwestVessel = 0xB8A82D;
        public const uint NortheastVessel = 0xB8A82F;
        public const uint WestVessel = 0xB8A830;
        public const uint MiddleVessel = 0xB8A832;
        public const uint EastVessel = 0xB8A834;
        public const uint SouthwestVessel = 0xB8A835;
        public const uint SoutheastVessel = 0xB8A837;
    }

    public static class EObjId
    {
        public const uint BurstingVessel = 0x1EBF29;
        public const uint WindMeteor = 0x1EBF25;
        public const uint DarkMeteor = 0x1EBF26;
        public const uint EarthMeteor = 0x1EBF27;
        public const uint FireMeteor = 0x1EBF28;
    }

    public static class ActionId
    {
        // First phase
        public const uint TheFixer = 46295;
        public const uint LindwurmAutoAttack = 46291;
        public const uint MortalSlayerRaises = 47044;
        public const uint MortalSlayer = 46229;
        public const uint MortalSlayerSpread = 46230;
        public const uint MortalSlayerTank = 46232;
        public const uint MortalSlayerEnds = 47045;
        public const uint GrotesquerieAct1 = 48829;
        public const uint GrotesquerieAct2 = 48830;
        public const uint GrotesquerieAct3 = 48831;
        public const uint GrotesquerieCurtainCall = 48832;
        public const uint PhagocyteSpotlight = 46238;
        public const uint PhagocyteSpotlightAct2 = 46262;
        public const uint RavenousReach = 46185;
        public const uint RavenousReachWest = 46234;
        public const uint RavenousReachEast = 46235;
        public const uint RavenousReachCone = 46237;
        public const uint RavenousReachBiteA = 46953;
        public const uint RavenousReachBiteB = 46954;
        public const uint RavenousReachEnds = 46190;
        public const uint DramaticLysisSpread = 46250;
        public const uint FourthWallFusionStack = 46254;
        public const uint HemorrhagicProjection = 46255;
        public const uint Burst = 46239;
        public const uint VisceralBurst = 46294;
        public const uint FourthWallFusionBurst = 47545;
        public const uint CruelCoilA = 46264;
        public const uint CruelCoilB = 46265;
        public const uint CruelCoilC = 46266;
        public const uint CruelCoilD = 46267;
        public const uint CruelCoilBinds = 46194;
        public const uint Skinsplitter = 46268;
        public const uint SkinsplitterRing = 46398;
        public const uint CruelCoilHits = 46273;
        public const uint RoilingMassAlpha = 46263;
        public const uint RoilingMassBeta = 46259;
        public const uint DramaticLysisChain = 46260;
        public const uint DramaticLysisChainRing = 46261;
        public const uint UnmitigatedExplosionTower = 46258;
        public const uint ConstrictorA = 46269;
        public const uint ConstrictorB = 46270;
        public const uint ConstrictorC = 46271;
        public const uint ConstrictorD = 46272;
        public const uint ConstrictorHits = 46274;
        public const uint SplattershedAct2 = 47556;
        public const uint SplattershedCurtainCall = 47555;
        public const uint SplattershedHits = 47558;
        public const uint FeralFission = 48649;
        public const uint BringDownTheHouseCast = 48650;
        public const uint GrandEntranceA = 46240;
        public const uint GrandEntranceB = 46241;
        public const uint GrandEntranceC = 46242;
        public const uint GrandEntranceRise = 46243;
        public const uint BringDownTheHouse20 = 46244;
        public const uint BringDownTheHouse15 = 46245;
        public const uint BringDownTheHouse10 = 46246;
        public const uint DramaticLysisMetamitosis = 46256;
        public const uint MetamitosisArrow = 46257;
        public const uint Metamitosis = 47395;
        public const uint SplitScourgeCast = 46247;
        public const uint SplitScourge = 46251;
        public const uint VenomousScourge = 46248;
        public const uint CellShedding = 46252;
        public const uint CellDeath = 46253;
        public const uint SlaughtershedFists = 46278;
        public const uint SlaughtershedSnakes = 46275;
        public const uint SlaughtershedHits = 44489;
        public const uint ArmsSnakesWestFirst = 46283;
        public const uint ArmsFistsWestFirst = 46284;
        public const uint ArmsSnakesEastFirst = 46285;
        public const uint ArmsFistsEastFirst = 46286;
        public const uint SlaughtershedSpread = 46292;
        public const uint SlaughtershedStack = 46293;
        public const uint RaptorKnucklesWestCast = 46287;
        public const uint RaptorKnucklesEastCast = 46288;
        public const uint RaptorKnuckles = 47559;
        public const uint SerpentineScourgeWestCast = 46289;
        public const uint SerpentineScourgeEastCast = 46290;
        public const uint SerpentineScourge = 47548;
        public const uint RefreshingOverkill = 46392;
        public const uint RefreshingOverkillSurvived = 46393;
        public const uint RefreshingOverkillEnrage = 46394;
        public const uint TheFixerEnrage = 45767;

        // Second phase
        public const uint LindwurmIIAutoAttack = 46367;
        public const uint ArcadiaAflame = 46376;
        public const uint Reposition = 46297;
        public const uint Replication = 46296;
        public const uint WingedScourgeA = 46298;
        public const uint WingedScourgeB = 46299;
        public const uint WingedScourge = 46300;
        public const uint TopTierSlamCast = 46301;
        public const uint TopTierSlam = 46302;
        public const uint MightyMagicCast = 46303;
        public const uint MightyMagic = 46304;
        public const uint SnakingKick = 46375;
        public const uint DoubleSobat = 46368;
        public const uint DoubleSobatThenAhead = 46369;
        public const uint DoubleSobatThenLeft = 46370;
        public const uint DoubleSobatThenBehind = 46371;
        public const uint DoubleSobatThenRight = 46372;
        public const uint DoubleSobatSecond = 46373;
        public const uint EsotericFinisher = 46374;
        public const uint Staging = 46305;
        public const uint StagingPlaces = 46306;
        public const uint FirefallSplashCast = 46307;
        public const uint FirefallSplash = 46308;
        public const uint ScaldingWaves = 46309;
        public const uint ScaldingWavesReenacted = 47329;
        public const uint ManaBurstCast = 46310;
        public const uint ManaBurst = 46311;
        public const uint HeavySlam = 46312;
        public const uint GrotesquerieCast = 46313;
        public const uint GrotesquerieFacing = 46314;
        public const uint HemorrhagicProjectionClone = 46315;
        public const uint HemorrhagicProjectionReenacted = 47394;
        public const uint GrotesquerieReenacted = 46321;
        public const uint Reenactment = 46316;
        public const uint FirefallSplashReenacted = 46317;
        public const uint ManaBurstReenactedCast = 46318;
        public const uint HeavySlamReenactedCast = 46319;
        public const uint ManaBurstReenacted = 48099;
        public const uint HeavySlamReenacted = 48733;
        public const uint UnmitigatedImpact = 46320;
        public const uint NetherwrathNear = 46382;
        public const uint NetherwrathFar = 46383;
        public const uint TimelessSpite = 46384;
        public const uint MutatingCells = 46341;
        public const uint MutatingCellsPlaces = 46342;
        public const uint DramaticLysisRight = 46343;
        public const uint UnmitigatedExplosionWrong = 46344;
        public const uint BloodMana = 46331;
        public const uint HolePulses = 46332;
        public const uint HoleSwallows = 48304;
        public const uint SphereFliesOut = 46333;
        public const uint BloodyBurst = 46334;
        public const uint SphereGoesIn = 46335;
        public const uint BloodWakening = 46336;
        public const uint LindwurmsWater = 46337;
        public const uint LindwurmsAero = 46338;
        public const uint StraightforwardThunder = 46339;
        public const uint SidewaysFire = 46340;
        public const uint NetherworldNear = 46379;
        public const uint NetherworldFar = 46380;
        public const uint WailingWave = 46381;
        public const uint IdyllicDream = 46345;
        public const uint TwistedVision = 48098;
        public const uint PowerGusherSidewaysPreview = 46351;
        public const uint PowerGusherStraightPreview = 46352;
        public const uint SnakingKickPreview = 46353;
        public const uint SnakingKickPlatformPreview = 48303;
        public const uint PowerGusherOmen = 46354;
        public const uint PowerGusherSidewaysMotion = 46355;
        public const uint PowerGusherStraightMotion = 46356;
        public const uint SnakingKickMotion = 46357;
        public const uint PowerGusher = 46358;
        public const uint SnakingKickCircle = 48789;
        public const uint PowerGusherSidewaysFromTear = 46362;
        public const uint PowerGusherStraightFromTear = 46363;
        public const uint LindwurmsMeteor = 46322;
        public const uint Downfall = 46323;
        public const uint ArcadianArcanumCast = 46377;
        public const uint ArcadianArcanum = 47577;
        public const uint ManaBurstVisionCast = 46359;
        public const uint ManaBurstVision = 46360;
        public const uint HeavySlamVision = 46361;
        public const uint CosmicKiss = 46324;
        public const uint UnmitigatedExplosionTowerEmpty = 46325;
        public const uint LindwurmsDark = 46326;
        public const uint LindwurmsStone = 46327;
        public const uint LindwurmsGlare = 46328;
        public const uint PyreticWurm = 46329;
        public const uint LindwurmsThunder = 46330;
        public const uint TemporalCurtain = 46364;
        public const uint IntoTheTear = 46365;
        public const uint OutOfTheTear = 46366;
        public const uint FinalReplication = 46188;
        public const uint ArcadianHell = 46387;
        public const uint ArcadianHellFour = 46388;
        public const uint ArcadianHellEight = 46389;
        public const uint ArcadianHellEnrage = 46391;
        public const uint ArcadianHellEnrageClones = 48833;
        public const uint ArmySlayerSpread = 46231;
        public const uint ArmySlayerTank = 46233;
        public const uint LeadsIntoAct1 = 47579;
        public const uint FloorSnakeLeaves = 46447;
        public const uint FloorSnakeBLeaves = 46448;
        public const uint FloorSnakeCLeaves = 46449;
        public const uint HeadsLeave = 46201;
    }

    public static class StatusId
    {
        public const ushort PoisonResistanceDown = 3935;
        public const ushort MagicVulnerabilityUp = 2941;
        public const ushort DamageDown = 2911;
        public const ushort FireResistanceDown = 2937;
        public const ushort DarkResistanceDown = 3323;

        public const ushort BurstingGrotesquerie = 4761;
        public const ushort SharedGrotesquerie = 4762;
        public const ushort DirectedGrotesquerie = 4976;
        // Shows which way a Directed Grotesquerie sprays; its param says it.
        public const ushort DirectionShown = 3558;

        public const ushort BondsOfFleshAlpha = 4752;
        public const ushort UnbreakableFleshAlpha = 4753;
        public const ushort BondsOfFleshBeta = 4754;
        public const ushort UnbreakableFleshBeta = 4755;
        public const ushort FirstInLine = 3004;
        public const ushort SecondInLine = 3005;
        public const ushort ThirdInLine = 3006;
        public const ushort FourthInLine = 3451;

        public const ushort HotBlooded = 4768;
        public const ushort MutationAlpha = 4769;
        public const ushort MutatingCells = 4770;
        public const ushort MutationBeta = 4771;
        public const ushort LindwurmsPortent = 4765;
        public const ushort FarawayPortent = 4766;
        public const ushort NearbyPortent = 4767;
        public const ushort LightResistanceDown = 4164;
        public const ushort Doom = 3364;
        // The barrier a bard's leaves on somebody with nothing to cleanse.
        public const ushort WardensPaean = 866;
        public const ushort SustainedDamage = 4149;
        public const ushort DirectionalDisregard = 3808;
        // On Lindwurm II with EE0 while the middle of the stage is gone.
        public const ushort OnBothPlatforms = 4435;
        public const ushort Reenacting = 2056;
        public const ushort Bind = 2518;
        // On each orb, from Lindwurm: its param says where behind him the client hangs it.
        public const ushort HangsBehindLindwurm = 3792;
        // On Lindwurm while part of him is elsewhere; its param says which.
        public const ushort LindwurmsShape = 3913;
        public const ushort RottingFlesh = 4763;
        public const ushort MitoticPhase = 4764;
        public const ushort FateOfTheWurm = 4772;
        public const ushort HallowedGround = 82;
        public const ushort Holmgang = 409;
        public const ushort LivingDead = 810;
        public const ushort Superbolide = 1836;

        // Hit in this moment by an orb that had nobody to go at.
        public const ushort HitByANobodysOrb = SimOnlyStatus.First + 0;
        // Nobody stood on an orb's side because of them, or the last one went off and they had none.
        public const ushort OwesAnOrb = SimOnlyStatus.First + 1;
    }

    public static class KnockbackId
    {
        public const uint RaptorKnuckles = 98;
    }

    public static class GimmickJumpId
    {
        public const uint WindMeteor = 30;
    }

    public static class LockonId
    {
        public const uint Stack = 0xA1;
        public const uint Spread = 0x158;
        public const uint SlaughtershedStack = 0x13D;
        public const uint SlaughtershedSpread = 0x177;
        public const uint CellShedding = 0x291;
        public const uint TankLaser = 0x256;
        // Act 2's, five seconds before the chain.
        public const uint Chain = 0x291;
    }

    public static class TetherId
    {
        public const ushort Flesh = 0x16E;
        public const ushort HemorrhagicProjection = 0x16F;
        public const ushort ManaBurst = 0x170;
        public const ushort HeavySlam = 0x171;
        public const ushort FirefallSplash = 0x176;
        public const ushort Locked = 0x175;
    }

    // ActionTimeline rows.
    public static class TimelineId
    {
        public const ushort CloneAppears = 0x1E46;
        public const ushort CloneFades = 0x11E2;
        public const ushort CloneGoes = 0x11DE;
        public const ushort CloneReturns = 0x11D2;
        public const ushort UnderstudyFades = 0x2686;
        public const ushort UnderstudyReturns = 0x25ED;
        public const ushort HoleAppears = 0x248C;
        public const ushort HoleVanishes = 0x250A;
        // Replication's: a small wurm comes out of the boss, turns up at each clone's place, and becomes the clone.
        public const ushort WurmComesOut = 0x24E0;
        public const ushort WurmArrives = 0x11D5;
        public const ushort WurmTurnsIntoClone = 0x24DE;
        // A clone splits: itself and its silhouette, and the two that come out of it.
        public const ushort CloneSplits = 0x11DD;
        public const ushort CopyComesOut = 0x11D3;
        // How those who are Down for the Count lie there.
        public const ushort VesselAppears = 0x2488;
        // The faceless one, as it becomes its player.
        public const ushort UnderstudyChanges = 0x1E3C;
        public const ushort HeadRises = 0x11D3;
    }
}
