using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.Ass;

// Shadowcaster Zeless Gah, the last boss of Another Sil'dihn Subterrane (normal). Positions are
// scenario-local: world minus the arena's centre (289, 533, -105). North is -Z.
public static class AssConstants
{
    public const byte Level = 90;

    public const uint DirectorEventId = 0x80039089;

    public static class Arena
    {
        public static readonly Vector3 Center = new(289f, 533f, -105f);
        public const float HalfWidth = 15f;
        public const float HalfLength = 20f;
    }

    // The NA preset "Zeless": A, C, 1 and 3 only.
    public static IReadOnlyList<Waymark> ZelessWaymarks =>
    [
        new(WaymarkSlot.A,     new Vector3(-0.094f, 0f, -15.053f)),
        new(WaymarkSlot.C,     new Vector3( 0.013f, 0f,  14.944f)),
        new(WaymarkSlot.One,   new Vector3(-6.589f, 0f,  -8.344f)),
        new(WaymarkSlot.Three, new Vector3( 6.582f, 0f,   8.15f)),
    ];

    public static class BgmId
    {
        public const ushort Zeless = 883;
    }

    // MapEffect slots of the director's snapshot.
    public static class MapEffectSlot
    {
        // The fire around the arena goes up as the room seals, 7.4 s before the first Infern Brand, and
        // out once the boss is dead.
        public const byte FireWall = 2;
        public const uint FireWallUp = 0x00080004;
        public const uint FireWallOut = 0x00020001;
    }

    public static class BNpcBaseId
    {
        public const uint Zeless = 14762;
        public const uint Laser = 14764;
        public const uint Beacon = 14766;
        public const uint BallOfFire = 14768;
        public const uint ArcaneFont = 14770;
    }

    public static class BNpcNameId
    {
        public const uint Zeless = 11393;
        public const uint InfernBrand = 11394;
        public const uint Beacon = 11395;
        public const uint BallOfFire = 11396;
        public const uint ArcaneFont = 11397;
    }

    public static class LayoutId
    {
        public const uint Zeless = 0x8E2BED;
        public const uint Laser = 0x8E2BEE;
        public const uint Beacon = 0x8E2BEF;
        public const uint BallOfFire = 0x8E2BF0;
        public const uint ArcaneFont = 0x8E2BF1;
    }

    // Retail's lasers and beacons: drawn only through their show/hide timelines.
    public const uint PropDisplayFlags = 0x20008;

    public const uint PortalEObjId = 2013025;
    public const ushort PortalTimelineState = 2;
    public const uint PortalArg2Base = 0x40;

    public static class ActionId
    {
        public const uint AutoAttack = 0x368;
        public const uint JumpToTheCentre = 0x74BE;
        public const uint ShowOfStrength = 0x74AF;
        public const uint FiresteelFracture = 0x74AD;
        public const uint InfernBrand = 0x7491;
        public const uint CrypticPortal = 0x7494;
        public const uint FiresteelStrike = 0x74B0;
        public const uint FiresteelStrikeFirst = 0x74B1;
        public const uint FiresteelStrikeSecond = 0x74B2;
        public const uint Burn = 0x7490;
        public const uint BlessedBeacon = 0x74B3;
        public const uint BlessedBeaconFirst = 0x74B4;
        public const uint BlessedBeaconSecond = 0x74B5;
        public const uint CrypticFlames = 0x74B6;
        public const uint LaserBreak = 0x74B7;
        public const uint WrongLaser = 0x74B8;
        public const uint BigBurst = 0x74B9;
        public const uint BlazingBenifice = 0x74A6;
        public const uint CastShadow = 0x749A;
        public const uint CastShadowFast = 0x749C;
        public const uint CastShadowSlow = 0x749E;
        public const uint InfernWave = 0x74BA;
        public const uint InfernWaveCone = 0x74BB;
        public const uint Banishment = 0x74BC;
        public const uint InfernWard = 0x7496;
        public const uint Brandfire = 0x74BD;
        public const uint TrespassersPyre = 0x7499;
        public const uint PureFire = 0x749F;
        public const uint PureFirePuddle = 0x74A1;
    }

    public static class StatusId
    {
        public const ushort FirstBrand = 0xCC4;
        public const ushort FirstFlame = 0xCC8;
        // The number a laser or beacon shows, by its param.
        public const ushort Counter = 0x95D;
        // Banishment's own portal, which way by its param.
        public const ushort PlayerPortal = 0xB9A;
        public const ushort CallOfThePortal = 0xCCC;
        public const ushort RiteOfPassage = 0xCCD;
        public const ushort ForbiddenPassageShort = 0xCCE;
        public const ushort ForbiddenPassage = 0xCCF;
        public const ushort MagicVulnerabilityUp = 0xB7D;

        public static ushort Brand(int number) => (ushort)(FirstBrand + number - 1);
        public static ushort Flame(int number) => (ushort)(FirstFlame + number - 1);
    }

    public static class CounterParam
    {
        public const ushort Unbreakable = 0x1C1;
        public const ushort SouthWallFirst = 0x1C2;
        public const ushort EastWallFirst = 0x1C6;
        public const ushort Beacon = 0x1CC;
        public const ushort Warded = 0x1F3;
    }

    // Banishment's own portal: which way Rite of Passage carries each.
    public static class PlayerPortalParam
    {
        public const ushort NorthA = 0x1CD;
        public const ushort NorthB = 0x1CE;
        public const ushort SouthA = 0x1D2;
        public const ushort SouthB = 0x1D3;
    }

    public static class TimelineId
    {
        public const ushort LaserShow = 0x1E44;
        public const ushort LaserHide = 0x1E3A;
        public const ushort BeaconShow = 0x1E43;
        public const ushort BeaconHide = 0x1E39;
        public const ushort BallSink = 0x24E7;
        public const ushort BallRise = 0x11D2;
        public const ushort FontSink = 0x24E2;
        public const ushort FontRise = 0x11D6;
        // Banishment's rides: the warp ActorControl 0xF1 retail sends each rider plays it.
        public const ushort PortalWarp = 8488;
    }

    // EObj beat states (state, bitmask), as retail plays them on a portal.
    public static class PortalBeat
    {
        public static readonly (uint State, uint Mask) Clockwise = (0x40, 0x80);
        public static readonly (uint State, uint Mask) CounterClockwise = (0x100, 0x200);
        public static readonly (uint State, uint Mask) ClockwiseEnding = (0x400, 0x800);
        public static readonly (uint State, uint Mask) CounterClockwiseEnding = (0x1000, 0x2000);
        public static readonly (uint State, uint Mask) ArrowsGone = (0x10, 0x20);
        public static readonly (uint State, uint Mask) Gone = (0x4, 0x8);
    }

    // A beacon "lights" (AnimationState slot 0 = 1) when it is next to fire.
    public const byte BeaconLitSlot = 0;

    public const uint FontActivateState = 8;

    public static Vector3 Local(float worldX, float worldZ) => new(worldX - 289f, 0f, worldZ + 105f);

    // Rotation 0 faces south (+Z).
    public static Vector3 Direction(float rotation) => new(MathF.Sin(rotation), 0f, MathF.Cos(rotation));
}
