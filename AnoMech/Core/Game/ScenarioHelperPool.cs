using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// A fight's invisible AoE casters, spawned up front: the engine creates a packet actor a few frames
// after its spawn, so a pool is spawned well ahead of its first cast. The battle log names their
// hits by nameId.
public sealed class ScenarioHelperPool
{
    private readonly SimWorld world;
    private readonly EnemySpawnConfig config;
    private readonly SimEnemy?[] helpers;
    private readonly Placement[] placements;
    private int next;

    public ScenarioHelperPool(SimWorld world, uint bnpcBaseId, uint nameId, int count)
    {
        this.world = world;
        config = new EnemySpawnConfig(bnpcBaseId, nameId, Level: 1, Targetable: false, EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper);
        helpers = new SimEnemy?[count];
        placements = new Placement[count];
        for (var i = 0; i < count; i++) helpers[i] = world.SpawnEnemy(config);
    }

    public int Count => helpers.Length;

    // Round-robin past any helper still casting or playing its last hit, so none is moved
    // mid-effect, or still being created; when every one is, the next in turn is taken anyway.
    public SimEnemy? Next(Placement placement)
    {
        for (var i = 0; i < helpers.Length; i++)
        {
            var index = (next + i) % helpers.Length;
            if (helpers[index] is { AnimationLock: true } or { PacketSpawnPending: true }) continue;
            next = index + 1;
            return At(index, placement);
        }
        return At(next++ % helpers.Length, placement);
    }

    public SimEnemy? At(int index, Placement placement)
    {
        placements[index] = placement;
        return At(index);
    }

    // At its last placement; one the engine dropped, or that went away, is spawned again there.
    // Null while the engine is still creating it.
    public SimEnemy? At(int index)
    {
        var helper = helpers[index];
        if (helper is null or { PacketSpawnFailed: true } or { IsActive: false })
        {
            helper?.Despawn();
            helper = helpers[index] = world.SpawnEnemy(config with { Placement = placements[index] });
        }
        if (helper is { PacketSpawnPending: true })
        {
            DiagnosticLog.Warn($"[HelperPool] {helper.DisplayName} {index} is still awaiting its packet actor -- skipped this frame.");
            return null;
        }
        helper?.SetPosition(placements[index]);
        return helper;
    }
}
