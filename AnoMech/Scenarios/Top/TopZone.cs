using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top;

public sealed class TopZone : IZone
{
    public static readonly TopZone Instance = new();
    public static readonly FightOpening Opening = new(0x3D5C);
    public static readonly Phase P1 = new(Instance, "P1", 77, BgmId.TopP1, attacks: new(656));
    public static readonly Phase P2 = new(Instance, "P2", 78, BgmId.TopP2,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [0x0A] = 1 }, attacks: new(656));
    // Starts on P2's kill, in P2's sky and track; the scenario brings in P3's.
    public static readonly Phase P3Intermission = new(Instance, "P3", 78, BgmId.TopP2,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [0x01] = 1, [0x0A] = 1 }, attacks: new(656));
    public static readonly Phase P3 = new(Instance, "P3", 79, BgmId.TopP3, attacks: new(656));
    // Starts on P3's last moments: P3's sky, and P3's track plays on.
    public static readonly Phase P4 = new(Instance, "P4", 79, BgmId.TopP3, attacks: new(683));
    public static readonly Phase P5 = new(Instance, "P5", 174, BgmId.TopP5, attacks: new(684));
    // UNVERIFIED: P6's list by the attacks in it; no recording reaches P6.
    private static readonly AttackList P6Attacks = new(686);
    // The arena edge is down through P5's last cutscene; Alpha Omega raises it as it begins.
    public static readonly Phase P6Opening = new(Instance, "P6", 175, BgmId.TopP6, init: RaiseArenaEdge,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [0x00] = 4 }, attacks: P6Attacks);
    public static readonly Phase P6 = new(Instance, "P6", 175, BgmId.TopP6, attacks: P6Attacks);
    // Past Cosmo Meteor, on the arena it leaves.
    public static readonly Phase P6AfterCosmoMeteor = new(Instance, "P6", 175, BgmId.TopP6,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [0x15] = 1 }, attacks: P6Attacks);

    public string Name => "The Omega Protocol";
    public uint TerritoryId => 1122;
    public Vector3 Origin => new(100f, 0f, 100f);
    public FightNumbers? Numbers => TopDamage.Numbers;
    public IReadOnlyList<MitPlan> MitPlans => TopPlans.All;

    public IReadOnlyList<WaymarkLayout> WaymarkPresets { get; } =
        [new WaymarkLayout("Ring", Core.Game.WaymarkPresets.Ring(13.63f))];

    public DutyInitData DutyInitData => TopReplayData.DutyInitData;

    public IReadOnlyList<EnemySpawnConfig> StandingActors { get; } =
        [new(BNpcBaseId.OpticalUnit, BNpcNameId.OpticalUnit, Level, LayoutId: BNpcLayoutId.OpticalUnit, Placement: new(new Vector3(0.15f, 0f, -0.6f), 0f))];

    // TOP's NA strats call the caster R1 and the physical ranged R2; the EU and JP ones say the opposite.
    public IReadOnlyList<PartyRole> SeatOrder { get; } =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer,
        PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.CasterDps, PartyRole.PhysRangedDps,
    ];

    public static readonly IReadOnlyList<PartyRole> PhysRangedIsR1 = PerRole.All;

    public StatusLanding? TankLimitBreakLanding => new StatusLanding(1.34f, 0.1335f, Shuffled: true);

    public void Run(SimWorld world) => world.EnforceArenaBoundary(new CircleArena(Geometry.ArenaRadius));

    private static void RaiseArenaEdge(SimWorld world) => world.Events.Add(0.04f, () => world.Map.AddEffect(0x00020001, 0x00));
}
