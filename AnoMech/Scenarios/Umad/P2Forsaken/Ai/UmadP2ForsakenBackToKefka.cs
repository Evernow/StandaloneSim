using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Umad.P2Forsaken.Ai;

internal static class UmadP2ForsakenBackToKefka
{
    private const float LastTowersDone = 110.7f, InReach = 3f;
    private static readonly PartyRole[] Melee = [PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB];

    public static void Run(SimWorld world)
    {
        if (world.Numbers is null) return;
        var ai = new AiManager(world);
        foreach (var role in Melee) ai.Move(LastTowersDone, () => AiMove.Single(role, CloserIn(world.Party.Get(role))));
    }

    private static Vector2? CloserIn(SimCharacter? who)
        => who is { Position: var at } && new Vector2(at.X, at.Z) is var from && from.Length() > InReach ? Vector2.Normalize(from) * InReach : null;
}
