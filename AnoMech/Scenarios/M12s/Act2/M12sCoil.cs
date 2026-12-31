using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The ring Lindwurm lies in from Cruel Coil to Constrictor, its one gap, and what comes at which place in it.
// Turn 0 is how he coils up: his head, and so the gap, is where the roll says, and every turn takes both on a
// quarter counter-clockwise.
internal static class M12sCoil
{
    public const int LastTurn = 7;
    // How long after a turn begins the ring is shut, its two hits come, and the new gap is there.
    public const float Shuts = 0.31f, Hits = 0.4f, HitsAgain = 0.98f, Opens = 1.52f;
    public const float Gone = 166.39f;

    private static readonly float[] Turns = [130.65f, 135.62f, 140.58f, 145.54f, 150.52f, 155.47f, 160.42f];
    private static readonly float[] Spotlights = [115.7f, 117.7f, 119.69f, 121.69f];
    private static readonly float[] BlobTowers = [139.44f, 144.45f, 149.46f, 154.45f];

    public static readonly IReadOnlyList<int> Places = [1, 2, 3, 4];

    public static float TurnAt(int turn) => Turns[turn - 1];

    // How many turns had begun by then.
    public static int TurnsBy(float time) => Turns.Count(t => t <= time);

    public static Direction Gap(Rolls<M12sRolls> rolls, int turn) => rolls.CruelCoilFrom.Rotate(-2 * turn);

    public static byte OpenAt(Direction gap) => (byte)(MapEffect.CoilOpenNorth + gap.Index());

    public static float Facing(Direction side) => MathF.PI - side.RadiansFromNorth;

    // The spotlights, and later the towers, where four of the vessels are.
    public static float SpotlightAt(int place) => Spotlights[place - 1];
    public static float BlobTowerAt(int place) => BlobTowers[place - 1];

    public static Vector3 Blob(Rolls<M12sRolls> rolls, int place)
    {
        var first = rolls.FirstBlob.Apply(new Vector3(0f, 0f, -1f));
        var (east, south) = (MathF.Sign(first.X), MathF.Sign(first.Z));
        return place switch
        {
            1 => new Vector3(east * 4f, 0f, south * 4f),
            2 => new Vector3(-east * 4f, 0f, -south * 4f),
            3 => new Vector3(-east * 15f, 0f, south * 10f),
            _ => new Vector3(east * 15f, 0f, -south * 10f),
        };
    }

    // The pair with that number is chained together, and its alpha leaves by the gap of this turn.
    public static float ChainedAt(int number) => 136.6f + 5f * (number - 1);
    public static int LeavesByTurn(int number) => number + 1;

    // Whose tower that one is, blob or chain: never the pair's that has just broken its chain.
    public static int SoakedBy(int tower) => (tower + 1) % 4 + 1;
}
