using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sZone : IZone
{
    public static readonly M12sZone Instance = new();
    // The second phase is a checkpoint: a fight of its own to whoever follows it.
    public static readonly FightOpening Opening = new(BNpcBaseId.Lindwurm), SecondOpening = new(BNpcBaseId.LindwurmII);

    public static readonly Phase P1 = new(Instance, "P1", WeatherId.Lindwurm, BgmId.Lindwurm,
        init: world => world.Map.DirectorUpdate(DirectorId.Floor, DirectorId.WholeFloor), safeGroundOn: told => M12sFloors.SafeGround(told(DirectorId.Floor)));

    // For a run that starts after Act 3 has left holes in the floor.
    public static readonly Phase P1WithHoles = new(Instance, "P1", WeatherId.Lindwurm, BgmId.Lindwurm,
        init: P1.Run, safeGroundOn: P1.SafeGroundOn, startsOn: M12sFloors.BesideAnyHole);

    public static readonly Phase P2 = SecondPhase(WeatherId.LindwurmII, vision: 1);
    // For a run that starts between two visions.
    public static readonly Phase P2Dreaming = SecondPhase(WeatherId.Dreaming, vision: 0x10);

    private static Phase SecondPhase(byte weather, ushort vision) => new(Instance, "P2", weather, BgmId.LindwurmII,
        init: world => world.Map.DirectorUpdate(DirectorId.Floor, DirectorId.Stage),
        arenaMapEffectOverrides: new Dictionary<byte, ushort>
        {
            [MapEffect.Floor] = 0x4000, [MapEffect.Vision] = vision,
            [MapEffect.StageEdge] = 1, [MapEffect.StageMiddle] = 1, [MapEffect.StageSplit] = 1,
        },
        safeGroundOn: P1.SafeGroundOn);

    public string Name => "AAC Heavyweight M4 (Savage)";
    public DutyKind Kind => DutyKind.Savage;
    public uint TerritoryId => 1327;
    public Vector3 Origin => new(100f, 0f, 100f);

    public IReadOnlyList<WaymarkLayout> WaymarkPresets => M12sWaymarks.All;

    public DutyInitData DutyInitData => M12sReplayData.DutyInitData;

    public bool CanSpectate => true;

    public FightNumbers? Numbers => M12sDamage.Numbers;
    public IReadOnlyList<MitPlan> MitPlans => M12sMitPlans.All;
}
