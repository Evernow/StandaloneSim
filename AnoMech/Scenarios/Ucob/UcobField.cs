using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob;

// One kind of puddle a drop leaves. Seconds count from the drop's snapshot, except Lasts, which
// counts from when it shows.
public sealed record UcobPuddle(uint EObjId, uint ActionId, float Reach, float Shows, float Burns, float Lasts, string Death)
{
    public const float SteerMargin = 0.1f;
    private const float SteersBeforeBurning = 0.3f;

    // Seconds after it shows: a bot may still run out of or across one that only just did.
    public float SteeredFrom => MathF.Max(0f, Burns - Shows - SteersBeforeBurning);

    public static readonly UcobPuddle LiquidHell = new(UcobConstants.EObjId.LiquidHell, UcobConstants.ActionId.LiquidHell, 6f, 1.25f, 3.1f, 11.8f,
        "stood in a Liquid Hell pool");
    public static readonly UcobPuddle Hypernova = new(UcobConstants.EObjId.HypernovaPuddle, UcobConstants.ActionId.Hypernova, 5f, 1.35f, 3.1f, 11.7f,
        "stood in a Hypernova puddle: keep moving once one lands on you");
    public static readonly UcobPuddle EarthShaker = new(UcobConstants.EObjId.EarthShakerPuddle, UcobConstants.ActionId.EarthShakerCone, 4f, 1.2f, 3.1f, 8.8f,
        "stood in an Earth Shaker's puddle");

    public static readonly IReadOnlyList<UcobPuddle> All = [LiquidHell, Hypernova, EarthShaker];
}

// What UCoB leaves on the floor: neurolinks, puddles and twisters, and the orbs Generate sets off.
internal sealed class UcobField(SimWorld world, Func<SimEnemy?> voice)
{
    public const float NeurolinkReach = 2f;
    public const float TwisterReach = 1f;
    public const float TwisterAvoidRadius = 2f;
    public const float TwistersLockAfterDive = 0.6f;
    public const float TwistersShowAfterLock = 0.65f;
    public const float TwistersStand = 5.75f;
    private const float TwisterDespawnAfterFade = 1.43f;
    public const float OrbSpeed = P1Twintania.P1Timeline.OrbSpeed;
    private const float SpentEObjFadeOut = 1f;
    private const uint FirstEObjArg = 0x50;

    public UcobOrbs Orbs { get; } = new(world, voice);

    private readonly List<Vector3> links = [];
    private readonly List<Drop> drops = [];
    private readonly Twisters twisters = new(world, EObjId.Twister, DirectorEventId, TwistersShowAfterLock, TwisterReach, TwisterAvoidRadius);
    private uint eObjCount;

    private sealed class Drop(UcobPuddle kind, Vector3 spot)
    {
        public UcobPuddle Kind { get; } = kind;
        public Vector3 Spot { get; } = spot;
        public bool Burning { get; set; }
    }

    public void SpawnLink(Vector2 at)
    {
        var spot = Ground(at);
        links.Add(spot);
        SpawnEObj(EObjId.Neurolink, spot);
    }

    public void Leave(UcobPuddle kind, Vector3 spot)
    {
        var drop = new Drop(kind, spot);
        world.Events.Add(kind.Burns, () => drop.Burning = true);
        world.Events.Add(kind.Shows, () =>
        {
            if (SpawnEObj(kind.EObjId, spot) is not { } eObj) return;
            drops.Add(drop);
            CircleObstacle? obstacle = null;
            world.Events.Add(kind.SteeredFrom,
                () => obstacle = world.Obstacles.Add(new CircleObstacle(Flat(spot), kind.Reach + UcobPuddle.SteerMargin)));
            world.Events.Add(kind.Lasts, () =>
            {
                drops.Remove(drop);
                if (obstacle is not null) world.Obstacles.Remove(obstacle);
                eObj.DirectorEObjMod(7);
                world.Events.Add(SpentEObjFadeOut, eObj.Despawn);
            });
        });
    }

    public void LeaveTwisters(IEnumerable<SimCharacter> under)
    {
        twisters.LeaveAt([.. under.Select(m => m.Position)]);
        world.Events.Add(TwistersShowAfterLock + TwistersStand, twisters.Fade);
        world.Events.Add(TwistersShowAfterLock + TwistersStand + TwisterDespawnAfterFade, twisters.Despawn);
    }

    public void Tick()
    {
        twisters.SetOffSteppedInto((stepper, spot) => voice()?.CastFromHelper(Actions.TwisterBurst, stepper, at: new Placement(spot, 0f)));
        Orbs.Tick();
        GrantNeurolinks();
        foreach (var member in Alive().ToList())
            if (drops.FirstOrDefault(d => d.Burning && Distance(member.Position, d.Spot) <= d.Kind.Reach) is { } drop)
                member.Die(drop.Kind.ActionId, drop.Kind.Death);
    }

    // Retail grants Neurolink for as long as one stands in a link, and takes it away as they step out.
    private void GrantNeurolinks()
    {
        foreach (var member in Alive())
        {
            var inside = links.Any(link => Distance(member.Position, link) <= NeurolinkReach);
            var holds = member.HasStatus(StatusId.Neurolink);
            if (inside && !holds) member.AddStatus(StatusId.Neurolink);
            else if (!inside && holds) member.RemoveStatus(StatusId.Neurolink);
        }
    }

    // Each puddle and twister a peer is shown, for as long as the host steers around it.
    public static void RebuildPeerObstacles(ObstacleField obstacles, IEnumerable<SimEventObject> shown)
    {
        foreach (var eObj in shown)
            if (UcobPuddle.All.FirstOrDefault(k => k.EObjId == eObj.EObjRowId) is { } kind)
            {
                if (eObj.Age >= kind.SteeredFrom && eObj.Age < kind.Lasts) obstacles.Add(new CircleObstacle(Flat(eObj.Position), kind.Reach + UcobPuddle.SteerMargin));
            }
            else if (eObj.EObjRowId == EObjId.Twister && eObj.Age < TwistersStand)
                obstacles.Add(new CircleObstacle(Flat(eObj.Position), TwisterAvoidRadius));
    }

    private SimEventObject? SpawnEObj(uint eObjId, Vector3 spot) => world.SpawnEventObject(new EventObjectSpawnConfig
    {
        EObjId = eObjId,
        Placement = new Placement(spot, 0f),
        EventId = DirectorEventId,
        TargetableStatus = 5,
        Arg2 = (FirstEObjArg + eObjCount++) << 16 | 3,
    });

    private IEnumerable<SimCharacter> Alive() => world.Party.ActiveMembers().Where(m => m.IsAlive());

    private static float Distance(Vector3 a, Vector3 b) => Vector2.Distance(Flat(a), Flat(b));

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector3 Ground(Vector2 spot) => new(spot.X, 0f, spot.Y);
}
