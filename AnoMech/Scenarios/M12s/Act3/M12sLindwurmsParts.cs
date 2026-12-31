using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// What of him comes through the floor: the two heads, and the snakes that take the floor apart. All there under the
// middle long before, out of sight until each first moves.
public sealed class M12sLindwurmsParts
{
    private static readonly IReadOnlyList<(uint BaseId, uint LayoutId, int Count)> Snakes =
    [
        (BNpcBaseId.FloorSnake, LayoutId.FloorSnake, 3), (BNpcBaseId.FloorSnakeB, LayoutId.FloorSnakeB, 4), (BNpcBaseId.FloorSnakeC, LayoutId.FloorSnakeC, 2),
    ];

    // The west one, which also bites in Ravenous Reach, then the east one.
    public IReadOnlyList<SimEnemy> Heads { get; }
    private readonly IReadOnlyList<SimEnemy> snakes;

    public M12sLindwurmsParts(SimWorld world, SimEnemy? whole)
    {
        Heads = Spawn(world, whole, BNpcBaseId.Head, LayoutId.Head, 2);
        snakes = Snakes.SelectMany(s => Spawn(world, whole, s.BaseId, s.LayoutId, s.Count)).ToList();
    }

    public SimEnemy? Snake(FloorSnakeKind kind, int which)
        => snakes.Where(snake => snake.BNpcBaseId == Snakes[(int)kind].BaseId).ElementAtOrDefault(which);

    public void Despawn()
    {
        foreach (var part in Heads.Concat(snakes)) part.Despawn();
    }

    private static List<SimEnemy> Spawn(SimWorld world, SimEnemy? whole, uint baseId, uint layoutId, int count) => Enumerable.Range(0, count)
        .Select(_ => SpawnOne(world, whole, baseId, layoutId)).OfType<SimEnemy>().ToList();

    public static SimEnemy? SpawnOne(SimWorld world, SimEnemy? whole, uint baseId, uint layoutId) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: BNpcNameId.Lindwurm,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Visibility: SpawnVisibility.HiddenUntilShown,
        Engaged: false,
        LayoutId: layoutId,
        Part: whole is not null ? new PartSpawn(whole.EntityId, CharacterDataFlags: 3, SubKind: 11) : null));
}
