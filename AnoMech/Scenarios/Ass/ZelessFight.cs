using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;
using Actions = AnoMech.Scenarios.Ass.AssActions;

namespace AnoMech.Scenarios.Ass;

// The boss and the props its Infern Brands share, spawned as retail parks them before the pull.
public sealed class ZelessFight
{
    public const float CastShadowSeconds = 4.8f;
    private const float LeapPositionDelay = 1.2f;
    // The jump's effect to where it stands, then to when it has turned north.
    private const float CentreJumpSeconds = 0.94f, FacesNorthAfter = 1.2f;

    // Where retail parks the lasers between uses, outside the room.
    private static readonly Vector3 LaserParking = Local(269f, -127f);

    private readonly SimWorld world;

    public SimEnemy? Boss { get; private set; }
    public IReadOnlyList<SimEnemy> Lasers { get; private set; } = [];
    public IReadOnlyList<SimEnemy> Beacons { get; private set; } = [];
    public ZelessAggro Aggro { get; }

    public ZelessFight(SimWorld world)
    {
        this.world = world;
        Aggro = new ZelessAggro(world, () => Boss);
    }

    public void Spawn(Placement bossAt, int lasers, int beacons)
    {
        Boss = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Zeless,
            NameId: BNpcNameId.Zeless,
            Level: Level,
            Targetable: true,
            Placement: bossAt,
            LayoutId: LayoutId.Zeless));
        Lasers = Enumerable.Range(0, lasers)
            .Select(_ => world.SpawnEnemy(Prop(BNpcBaseId.Laser, BNpcNameId.InfernBrand, LayoutId.Laser, new Placement(LaserParking, 0f))))
            .OfType<SimEnemy>().ToList();
        Beacons = Enumerable.Range(0, beacons)
            .Select(_ => world.SpawnEnemy(Prop(BNpcBaseId.Beacon, BNpcNameId.Beacon, LayoutId.Beacon, new Placement(Vector3.Zero, MathF.PI))))
            .OfType<SimEnemy>().ToList();
    }

    private static EnemySpawnConfig Prop(uint baseId, uint nameId, uint layoutId, Placement at) => new(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Placement: at,
        DisplayFlags: PropDisplayFlags,
        LayoutId: layoutId);

    public SimEnemy? SpawnBallOfFire(Vector3 at) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.BallOfFire,
        NameId: BNpcNameId.BallOfFire,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Placement: new Placement(at, MathF.PI),
        LayoutId: LayoutId.BallOfFire));

    public SimEnemy? SpawnArcaneFont(Vector3 at, float rotation) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.ArcaneFont,
        NameId: BNpcNameId.ArcaneFont,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Placement: new Placement(at, rotation),
        LayoutId: LayoutId.ArcaneFont));

    public SimEventObject? SpawnPortal(Vector3 at, float facing, int index) => world.SpawnEventObject(new EventObjectSpawnConfig
    {
        EObjId = PortalEObjId,
        Placement = new Placement(at, facing),
        EventId = DirectorEventId,
        TargetableStatus = 5,
        TimelineState = PortalTimelineState,
        Arg2 = (PortalArg2Base + (uint)index) << 16 | 3,
    });

    public SimCharacter? Tank => world.Party.Get(PartyRole.MainTank) is { } tank && tank.IsAlive() ? tank : null;

    public void ShowOfStrength() => Boss?.Cast(Actions.ShowOfStrength);

    // Before the casts it makes from there; it leaves the tank alone until Aggro.LetGo.
    public void JumpToTheCentre()
    {
        Aggro.HoldStill();
        Boss?.Cast(ActionId.JumpToTheCentre, Vector3.Zero, animationLock: 1.1f);
        world.Events.Add(CentreJumpSeconds, () =>
        {
            if (Boss is { } boss) boss.SetPosition(new Placement(Vector3.Zero, boss.Rotation));
        });
        world.Events.Add(FacesNorthAfter, () => Boss?.TurnTo(MathF.PI));
    }

    public void FiresteelFracture()
    {
        if (Tank is { } tank) Boss?.Cast(Actions.FiresteelFracture, tank);
    }

    public void InfernBrand() => Boss?.Cast(ActionId.InfernBrand, animationLock: 2.1f);

    // The boss lands on its target, and the leap's blast goes off around them.
    // The leap's effect carries its landing spot, and the client flies the boss there; retail moves
    // the boss itself 1.2 s later (replays: 1.20-1.21 s). Moved with the effect, it jumped from
    // where it should have landed.
    public void Leap(SimCharacter? target, EnemyAction action)
    {
        if (Boss is not { } boss || target is null || !target.IsAlive()) return;
        var landing = target.Position;
        boss.Cast(action, target);
        world.Events.Add(LeapPositionDelay, () => boss.SetPosition(new Placement(landing, boss.Rotation)));
    }

    public void BlessedBeacon(SimCharacter? target, EnemyAction action)
    {
        if (target is not null && target.IsAlive()) Boss?.Cast(action, target);
    }

    public void CastShadow(CastShadowFans fans)
    {
        if (Boss is not { } boss) return;
        boss.Cast(ActionId.CastShadow, animationLock: 2.1f);
        foreach (var heading in fans.FastHeadings) boss.CastFromHelper(Actions.CastShadowFast, at: new Placement(boss.Position, heading));
        foreach (var heading in fans.SlowHeadings) boss.CastFromHelper(Actions.CastShadowSlow, at: new Placement(boss.Position, heading));
    }

    public void ArmBeacons()
    {
        foreach (var beacon in Beacons) beacon.AddStatus(StatusId.Counter, statusParam: CounterParam.Beacon);
    }

    public static void LightBeacon(SimEnemy beacon) => beacon.SetAnimationState(BeaconLitSlot, 1);

    // A lit beacon turns a cone on each of its two nearest. The cone's helper only faces the player:
    // the client draws the cone from whoever the effect targets, so it can't name them.
    public void FireBeacon(SimEnemy beacon)
    {
        var targets = LivingMembers().OrderBy(m => Vector3.DistanceSquared(m.Position, beacon.Position)).Take(2).ToList();
        foreach (var target in targets)
            beacon.CastFromHelper(Actions.InfernWaveCone, at: new Placement(beacon.Position, 0f).Face(target.Position));
        beacon.SetAnimationState(BeaconLitSlot, 0);
        beacon.RemoveStatus(StatusId.Counter);
    }

    public static void Activate(IEnumerable<SimEnemy?> fonts) { foreach (var font in fonts) font?.Activate(FontActivateState); }

    public static void FireMirrors(IEnumerable<SimEnemy?> fonts) { foreach (var font in fonts) font?.Cast(Actions.BlazingBenifice); }

    // A laser or beacon taken to its spot for a mechanic and shown.
    public static void Place(SimEnemy? prop, Placement at, ushort showTimeline)
    {
        prop?.SetPosition(at);
        prop?.PlayActionTimeline(showTimeline);
    }

    // A ball or font sent through its portal: it sinks, comes up at the far end.
    public static void SinkThroughPortal(SimEnemy? prop, ushort timeline) => prop?.PlayActionTimeline(timeline);

    public static void RiseFromPortal(SimEnemy? prop, Vector3 at, ushort timeline)
    {
        if (prop is null) return;
        prop.SetPosition(new Placement(at, prop.Rotation));
        prop.PlayActionTimeline(timeline);
    }

    public static void PlayBeat(IEnumerable<SimEventObject?> portals, (uint State, uint Mask) beat)
    {
        foreach (var portal in portals) portal?.PlayBeat(beat.State, beat.Mask);
    }

    public IEnumerable<SimCharacter> LivingMembers() => world.Party.ActiveMembers().Where(m => m.IsAlive());
}

// Where a portal sends what goes in: 10y to one side of the way it faces.
public readonly record struct PortalSpot(Vector3 Position, float Facing, bool Clockwise)
{
    public const float Throw = 10f;

    public Vector3 Destination => Position + Throw * AssConstants.Direction(Facing + (Clockwise ? -MathF.PI / 2f : MathF.PI / 2f));

    public (uint State, uint Mask) ArrowBeat => Clockwise ? PortalBeat.Clockwise : PortalBeat.CounterClockwise;
    public (uint State, uint Mask) EndingBeat => Clockwise ? PortalBeat.ClockwiseEnding : PortalBeat.CounterClockwiseEnding;
}

public static class ZelessGeometry
{
    public static bool InArena(Vector3 p, float margin = 0f)
        => MathF.Abs(p.X) <= Arena.HalfWidth - margin && MathF.Abs(p.Z) <= Arena.HalfLength - margin;

    public static Vector3 Clamp(Vector3 p, float margin)
        => new(Math.Clamp(p.X, -Arena.HalfWidth + margin, Arena.HalfWidth - margin), 0f,
               Math.Clamp(p.Z, -Arena.HalfLength + margin, Arena.HalfLength - margin));

    // Every half-yard inside the room, `margin` from its walls.
    public static IEnumerable<Vector3> Grid(float margin, float step = 0.5f)
    {
        for (var x = -Arena.HalfWidth + margin; x <= Arena.HalfWidth - margin + 0.001f; x += step)
            for (var z = -Arena.HalfLength + margin; z <= Arena.HalfLength - margin + 0.001f; z += step)
                yield return new Vector3(x, 0f, z);
    }

    // Rotation of the way from `from` to `to`; 0 is south.
    public static float Heading(Vector3 from, Vector3 to) => MathF.Atan2(to.X - from.X, to.Z - from.Z);

    public static float AngleBetween(float a, float b)
    {
        var d = MathF.IEEERemainder(a - b, 2f * MathF.PI);
        return MathF.Abs(d);
    }

    public static Vector3 Rotate(Vector3 v, float radians)
    {
        var (s, c) = MathF.SinCos(radians);
        return new Vector3(v.X * c + v.Z * s, 0f, -v.X * s + v.Z * c);
    }

    public static Vector2 Xz(Vector3 v) => new(v.X, v.Z);
}
