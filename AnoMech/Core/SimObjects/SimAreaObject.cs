using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.SimObjects;

// AreaId: the VFX sheet row the client draws. Radius: how large, in yalms.
public sealed record AreaObjectSpawnConfig(uint AreaId, float Radius, uint OwnerId, Placement Placement);

// A circle a player's own action leaves on the ground (Ley Lines), one of the EventObjectManager pool's 40.
// Only this client shows it.
public sealed class SimAreaObject : ISimObject
{
    private IEventObjectProxy? obj;

    private SimAreaObject(IEventObjectProxy obj) => this.obj = obj;

    public bool IsActive => obj != null;

    internal static SimAreaObject? Spawn(AreaObjectSpawnConfig config, Coordinates coordinates)
        => Natives.EventObjects.SpawnArea(config, coordinates.ToGlobal(config.Placement)) is { } spawned ? new SimAreaObject(spawned) : null;

    public void Tick(float deltaSeconds) { }

    public void Despawn()
    {
        var released = obj;
        obj = null;
        released?.Despawn();
    }
}
