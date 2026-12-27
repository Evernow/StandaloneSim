using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// The circle an action leaves where the player stood: its buff holds inside, and the client draws its edge
// once `appears` seconds have passed.
internal sealed class GroundCircle(uint areaId, float radius, float appears)
{
    private Vector3? centre;
    private float? appearsIn;
    private readonly List<SimAreaObject> drawn = [];

    // One moved leaves the old one drawn until both go.
    public void Lay(Vector3 at)
    {
        centre = at;
        appearsIn = appears;
    }

    public void Lift()
    {
        centre = null;
        appearsIn = null;
        foreach (var area in drawn) area.Despawn();
        drawn.Clear();
    }

    // By where they stand, hitboxes apart.
    public bool Holds(SimPlayer player)
    {
        if (centre is not { } c) return false;
        var dx = player.Position.X - c.X;
        var dz = player.Position.Z - c.Z;
        return dx * dx + dz * dz <= radius * radius;
    }

    public void Tick(SimPlayer player, float deltaSeconds)
    {
        if (centre is not { } at || appearsIn is not { } left) return;
        appearsIn = left - deltaSeconds;
        if (appearsIn > 0f) return;
        appearsIn = null;
        if (Plugin.Game?.World.SpawnAreaObject(new AreaObjectSpawnConfig(areaId, radius, player.EntityId, new Placement(at, 0f))) is { } area) drawn.Add(area);
    }
}
