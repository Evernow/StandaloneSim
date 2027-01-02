using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob;

// Nael's four copies, who carry every Meteor Stream: they stand hidden for the whole run, and each
// lands on its player for that one attack, whose own animation shows and hides it.
internal sealed class NaelCopies(SimWorld world)
{
    private const int Count = 4;

    private readonly List<SimEnemy> copies = [];

    public void Stand()
    {
        for (var i = 0; i < Count; i++)
            if (world.SpawnEnemy(new EnemySpawnConfig(
                    BNpcBaseId: BNpcBaseId.NaelGeminus,
                    NameId: BNpcNameId.NaelGeminus,
                    Level: Level,
                    Targetable: false,
                    EnemyList: EnemyListMode.Never,
                    Visibility: SpawnVisibility.HiddenUntilShown,
                    Placement: Backstage)) is { } copy)
                copies.Add(copy);
    }

    public void Dive(int copy, SimCharacter on)
    {
        if (copy >= copies.Count) return;
        copies[copy].TeleportTo(new Placement(on.Position, MathF.Atan2(-on.Position.X, -on.Position.Z)));
        copies[copy].Cast(Actions.MeteorStream, on);
    }
}
