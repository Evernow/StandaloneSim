using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;

namespace AnoMech.Scenarios.Ass;

public sealed class AssZone : IZone
{
    public static readonly AssZone Instance = new();
    public static readonly FightOpening Pull = new(AssConstants.BNpcBaseId.Zeless);
    public static readonly FightOpening Sealed = new(AssConstants.BNpcBaseId.Zeless, ArenaChanges: new ArenaChange(MapEffectSlot.FireWall, MapEffectSlot.FireWallUp));
    public static readonly IReadOnlyDictionary<byte, ushort> SealedArena = new Dictionary<byte, ushort> { [MapEffectSlot.FireWall] = unchecked((ushort)MapEffectSlot.FireWallUp) };
    public static readonly Phase Zeless = new(Instance, "Boss 3", null, BgmId.Zeless, attacks: new(647, AttackList.InPlaceOfTheZones));

    public string Name => "Another Sil'dihn Subterrane";
    public DutyKind Kind => DutyKind.Criterion;
    public uint TerritoryId => 1075;
    public Vector3 Origin => Arena.Center;

    public IReadOnlyList<WaymarkLayout> WaymarkPresets { get; } = [new WaymarkLayout("Zeless", ZelessWaymarks)];

    public DutyInitData DutyInitData => AssReplayData.DutyInitData;
    public FightNumbers? Numbers => AssDamage.Numbers;
    public IReadOnlyList<MitPlan> MitPlans => AssPlans.All;

    // A four-player dungeon: one tank, one healer, a melee and a ranged.
    public IReadOnlyList<PartyRole> SeatOrder { get; } =
        [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps];

    // The room's walls stop players short of these; the fence only catches a teleport gone wrong.
    public void Run(SimWorld world)
        => world.EnforceArenaBoundary(new RectArena(Arena.HalfWidth, Arena.HalfLength), "Went past the arena's edge.");
}
