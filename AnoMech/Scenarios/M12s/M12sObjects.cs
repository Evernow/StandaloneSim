using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sObjects
{
    public SimEnemy? Lindwurm { get; set; }
    public SimEnemy? LindwurmII { get; set; }
    // Going by what this client shows.
    public SimEnemy? InFight => LindwurmII is { } second && ActionTargets.Hittable(second) ? second : Lindwurm;
    internal M12sDream Dream { get; } = new();
    // The first one's, which do its auto-attacks.
    private readonly List<SimEnemy> heads = [];
    public IReadOnlyList<SimEnemy> Heads => heads;

    // Mutating Cells': the one with two spheres close to it, then the other.
    public IReadOnlyList<M12sHole> Holes { get; set; } = [];

    // Act 3's heads and floor snakes.
    public M12sLindwurmsParts? Parts { get; set; }

    // Out of sight on the middle until it is shown.
    public SimEnemy? SpawnSphere(SimWorld world, uint baseId, uint layoutId, byte animationState = 0) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: BNpcNameId.ManaSphere,
        Level: Level,
        EnemyList: EnemyListMode.InTurn,
        Visibility: SpawnVisibility.HiddenUntilShown,
        LayoutId: layoutId,
        Engaged: false,
        AnimationState: animationState));

    // Each has a place of its own in the arena's layout.
    public static SimEventObject? SpawnBurstingVessel(SimWorld world, Vector3 at, uint layoutId, uint index) => world.SpawnEventObject(new EventObjectSpawnConfig
    {
        EObjId = EObjId.BurstingVessel,
        Placement = new Placement(at, 0f),
        LayoutId = layoutId,
        EventId = DirectorEventId,
        TargetableStatus = 5,
        TimelineState = 4,
        Arg2 = index << 16 | 3,
    });

    private static readonly Placement LindwurmStands = new(new Vector3(0f, 0f, -15f), 0f);
    private static readonly Placement HeadsAre = new(new Vector3(0f, 5.1f, -16.2f), 0f);
    // Where the part before leaves it.
    private static Placement LindwurmIIStandsAt(M12sPart part) => part switch
    {
        M12sPart.Replication2 or M12sPart.IdyllicTowers or M12sPart.ArcadianHell => new(Vector3.Zero, MathF.PI),
        M12sPart.MutatingCells => new(new Vector3(0f, 0f, -8f), MathF.PI),
        M12sPart.IdyllicDream => new(new Vector3(0f, 0f, -1.5f), MathF.PI),
        _ => new(new Vector3(0f, 0f, -7.5f), 0f),
    };

    // Lindwurm II is there from the first phase's pull too, hidden.
    public void SpawnBosses(SimWorld world, M12sState state)
    {
        if (!state.IsInTheSecondPhase) SpawnLindwurm(world, ArmsAt(state.Part), StanceAt(state.Part));
        SpawnLindwurmII(world, hidden: !state.IsInTheSecondPhase, LindwurmIIStandsAt(state.Part));
    }

    // How the part before leaves his arms.
    private static byte? ArmsAt(M12sPart part) => part switch
    {
        M12sPart.Act3 or M12sPart.SecondMortalSlayer => 0xF0,
        M12sPart.CurtainCall => 0xF3,
        _ => 0xFC,
    };

    private static byte StanceAt(M12sPart part) => part == M12sPart.Slaughtershed ? M12sMortalSlayer.OrbsAreOut : (byte)0;

    public void SpawnLindwurm(SimWorld world, byte? arms, byte stance)
    {
        Lindwurm = Boss(world, BNpcBaseId.Lindwurm, BNpcNameId.Lindwurm, LayoutId.Lindwurm, LindwurmStands, hidden: false, arms, stance);
        for (var i = 0; i < 2; i++)
            if (world.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: BNpcBaseId.AutoAttacker, NameId: BNpcNameId.Lindwurm, Level: Level, Targetable: false, EnemyList: EnemyListMode.Never, Placement: HeadsAre,
                    Part: Lindwurm is { } boss ? new PartSpawn(boss.EntityId, CharacterDataFlags: 0) : null)) is { } head)
                heads.Add(head);
    }

    public void SpawnLindwurmII(SimWorld world, bool hidden, Placement at) => LindwurmII = Boss(world, BNpcBaseId.LindwurmII, BNpcNameId.LindwurmII, LayoutId.LindwurmII, at, hidden);

    private static SimEnemy? Boss(SimWorld world, uint baseId, uint nameId, uint layoutId, Placement at, bool hidden, byte? attributes = null, byte stance = 0)
    {
        var boss = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: baseId,
            NameId: nameId,
            Level: Level,
            Targetable: !hidden,
            EnemyList: EnemyListMode.InTurn,
            Visibility: hidden ? SpawnVisibility.HiddenUntilShown : SpawnVisibility.Visible,
            Placement: at,
            InitialModeAttributeFlags: attributes,
            ModelState: stance,
            LayoutId: layoutId));
        if (boss is not null) boss.ShowsWhoHasIt = true;
        boss?.SetVisibleInEnemyList(!hidden);
        return boss;
    }
}
