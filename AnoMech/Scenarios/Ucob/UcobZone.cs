using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Ucob;

public sealed class UcobZone : IZone
{
    public static readonly UcobZone Instance = new();
    public static readonly FightOpening Opening = new(UcobConstants.BNpcBaseId.Twintania, FirstBossStays: true);
    public static readonly Phase P1 = new(Instance, "P1", UcobConstants.WeatherId.Twintania, UcobConstants.BgmId.Twintania);
    public static readonly Phase P2 = new(Instance, "P2", UcobConstants.WeatherId.Nael, UcobConstants.BgmId.Nael);
    public static readonly Phase P3 = new(Instance, "P3", UcobConstants.WeatherId.BahamutPrime, UcobConstants.BgmId.BahamutPrime);
    public static readonly Phase P4 = new(Instance, "P4", UcobConstants.WeatherId.Adds, UcobConstants.BgmId.BahamutPrime,
        init: world => world.Events.Add(ArenaBeatAt, () => Instance.Piece1?.PlayBeat(0x4, 0x8)));
    public static readonly Phase P5 = new(Instance, "P5", UcobConstants.WeatherId.GoldenBahamut, UcobConstants.BgmId.GoldenBahamut,
        init: world =>
        {
            world.EnforceArenaBoundary(new CircleArena(UcobConstants.Geometry.P5ArenaRadius));
            world.Events.Add(ArenaBeatAt, () => Instance.p5Arena?.PlayBeat(4, 0x8));
        }, numbers: UcobDamage.Golden);

    // The arena's SharedGroups are bound to EObjs the server respawns on every wipe reset; unbound,
    // they keep the layout's pre-pull look (the barrier ring, no death wall). A beat only lands once
    // the SharedGroup has attached, about 1s after the spawn.
    private const uint ArenaEObjId = 2007457;
    private const float ArenaBeatAt = 1f;
    private SimEventObject? p5Arena;

    // The floor's crack as Bahamut calls down his adds, and Heavensfall's.
    public SimEventObject? Piece1 { get; private set; }
    public SimEventObject? Piece4 { get; private set; }

    public string Name => "The Unending Coil of Bahamut";
    public uint TerritoryId => 733;
    public Vector3 Origin => new(0f, 0f, 0f);
    public bool CanSpectate => true;
    public FightNumbers? Numbers => UcobDamage.Numbers;
    public IReadOnlyList<MitPlan> MitPlans => UcobPlans.All;
    public StatusLanding? TankLimitBreakLanding => new StatusLanding(1.16f, 0.134f);

    public IReadOnlyList<WaymarkLayout> WaymarkPresets { get; } =
        [
            new WaymarkLayout("Aether Markers", UcobConstants.AetherWaymarks),
            new WaymarkLayout("JP (inverted triangle)", UcobConstants.JpWaymarks),
            new WaymarkLayout("LPDU", UcobConstants.LpduWaymarks),
        ];

    public DutyInitData DutyInitData => UcobReplayData.DutyInitData;

    public IReadOnlyList<EnemySpawnConfig> StandingActors { get; } =
    [
        new(UcobConstants.BNpcBaseId.Twintania, UcobConstants.BNpcNameId.Twintania, UcobConstants.Level,
            LayoutId: UcobConstants.BNpcLayoutId.Twintania, Placement: UcobConstants.Backstage),
        new(UcobConstants.BNpcBaseId.NaelDeusDarnus, UcobConstants.BNpcNameId.NaelDeusDarnus, UcobConstants.Level,
            LayoutId: UcobConstants.BNpcLayoutId.NaelDeusDarnus, Placement: UcobConstants.Backstage),
    ];

    // The zone loads with its default (P1/P3) arena geometry rather than the Golden Bahamut
    // floor — dressing each phase correctly means switching whole native layout layers, which
    // needs engine support this codebase doesn't have yet. Known but not implemented here.
    //
    // TODO: Spotted issue with rendering, arena appears dependent on inn the sim starts in
    public void Run(SimWorld world)
    {
        var deathWall = SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.DeathWall, 0x6BF5D1, 1);
        p5Arena = SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.P5Arena, 0x6D0597, 1);
        Piece1 = SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.Piece1, 0x6D0616, 1);
        SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.Piece2, 0x6B6DD9, 4);
        SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.Piece3, 0x6B6DBB, 1);
        Piece4 = SpawnArenaEObj(world, UcobConstants.ArenaLayoutId.Piece4, 0x6B6CB2, 1);
        world.Events.Add(ArenaBeatAt, () => deathWall?.PlayBeat(4, 0x8));
        // A run stopped in P4 leaves it up.
        world.Map.DirectorUpdate(UcobConstants.Director.Gauge, UcobConstants.Director.DalamudGauge, UcobConstants.Director.GaugeOff);
    }

    private static SimEventObject? SpawnArenaEObj(SimWorld world, uint layoutId, uint gimmickId, ushort timelineState)
        => world.SpawnEventObject(new EventObjectSpawnConfig
        {
            EObjId = ArenaEObjId,
            Placement = new Placement(Vector3.Zero, 0f),
            TargetableStatus = 5,
            LayoutId = layoutId,
            GimmickId = gimmickId,
            TimelineState = timelineState,
        });
}
