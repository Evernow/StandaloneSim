using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedJpAi : IScenarioAi<FruP5ParadiseRegainedState>, IParadiseStrat
{
    public string Name => "JP · Mana";
    public string Group => "JP";

    private const float MainTankNorth = 5.8f;

    private FruP5ParadiseRegainedState state = null!;

    public void Run(FruP5ParadiseRegainedState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world);
        var paths = new SeenCruelPaths(world);
        ai.Move(2f, () => ByRole(StackUnderFirstTower), jitter: 0f, arrivalTime: 8.3f);
        ai.Move(10f, () => ByRole(role => WingSpot(role, 0)), jitter: 0f, arrivalTime: TowerHitAt(0));
        ai.Move(16.5f, () => ByRole(role => WingSpot(role, 1)), jitter: 0f, arrivalTime: TowerHitAt(1));
        ai.Move(25.5f, () => ByRole(PolarizingPreposition), jitter: 0f, arrivalTime: 30f);
        ai.Move(30f, () => ByRole(role => LineSpot(role, 0, dodged: false)), jitter: 0f, arrivalTime: LinesAimedAt(0));
        for (var round = 0; round < 4; round++)
        {
            var r = round;
            if (r > 0) ai.Move(LinesAt(r) - 1.4f, () => ByRole(role => LineSpot(role, r, dodged: false)), jitter: 0f, arrivalTime: LinesAimedAt(r));
            paths.Watch(r);
            ai.Move(LinesAt(r) + 1.2f, () => ByRole(role => paths.ClearOfTheEcho(r, LineSpot(role, r, dodged: true))), jitter: 0f, arrivalTime: EchoAt(r));
        }
    }

    public string WhyTower(PartyRole role)
        => $"Healers take the first tower. With the {(state.DarkFirst ? "dark" : "light")} wing first, both melee take the one ahead on the {(state.DarkFirst ? "right" : "left")} "
           + $"and both ranged the one ahead on the {(state.DarkFirst ? "left" : "right")}, as you look at her from the first one";
    public string FirstWingPlace => $"almost straight across from it, a little toward the tower ahead on your {(state.DarkFirst ? "left" : "right")}";

    public int? TowerOf(PartyRole role)
        => Soaks(0, FirstWingSpot(role)) ? 0 : Soaks(1, SecondWingSpot(role)) ? 1 : Soaks(2, SecondWingSpot(role)) ? 2 : null;

    private bool Soaks(int tower, Vector3 spot) => Vector3.Distance(state.Rotate(spot), state.TowerPosition(tower)) <= TowerRadius;

    public int BaitsRound(PartyRole role) => BaitOrder(role);
    public bool StandsWest(PartyRole role, int round) => StartsWest(role) == BaitOrder(role) >= round;

    private static float LinesAimedAt(int round) => LinesAt(round) - 0.1f;

    private Vector3? StackUnderFirstTower(PartyRole role) => state.Rotate(new Vector3(((int)role - 3.5f) * 0.35f, 0f, 7f));

    private float FirstCleavedSide => state.DarkFirst ? 1f : -1f;

    public Vector3? WingSpot(PartyRole role, int wing) => state.Rotate(wing == 0 ? FirstWingSpot(role) : SecondWingSpot(role));
    public Vector3? LineSpot(PartyRole role, int round) => LineSpot(role, round, dodged: false);
    public Vector3? GapSpot(PartyRole role, int round) => LineSpot(role, round, dodged: true);

    private Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(-FirstCleavedSide * 1.55f, 0f, -MainTankNorth),
        PartyRole.OffTank => state.DarkFirst ? new(0f, 0f, 1f) : new(10f, 0f, 10f),
        PartyRole.RegenHealer => new(-0.65f, 0f, 7f),
        PartyRole.ShieldHealer => new(0.65f, 0f, 7f),
        PartyRole.MeleeDpsA => new(-FirstCleavedSide * 7.2f, 0f, 2.4f),
        PartyRole.MeleeDpsB => new(-FirstCleavedSide * 7.8f, 0f, 2.9f),
        PartyRole.PhysRangedDps => new(-FirstCleavedSide * 7.3f, 0f, 3.1f),
        _ => new(-FirstCleavedSide * 7.7f, 0f, 2.3f),
    };

    private Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, state.DarkFirst ? -14f : -1f),
        PartyRole.OffTank => new(state.DarkFirst ? -6.0622f : 6.0622f, 0f, 3.5f),
        PartyRole.RegenHealer => new(-0.65f, 0f, -7.5f),
        PartyRole.ShieldHealer => new(0.65f, 0f, -7.5f),
        PartyRole.MeleeDpsA => new(FirstCleavedSide * 5f, 0f, -4.5f),
        PartyRole.MeleeDpsB => new(FirstCleavedSide * 5.2f, 0f, -4.7f),
        PartyRole.PhysRangedDps => new(-FirstCleavedSide * 5f, 0f, -4.5f),
        _ => new(-FirstCleavedSide * 5.2f, 0f, -4.7f),
    };

    private static int BaitOrder(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 1,
        PartyRole.PhysRangedDps or PartyRole.CasterDps => 2,
        _ => 3,
    };

    private static bool StartsWest(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    private static Vector3? PolarizingPreposition(PartyRole role)
        => BaitOrder(role) == 0 ? new Vector3(0f, 0f, -3.5f) : LineSpot(role, 0, dodged: false);

    private static Vector3 LineSpot(PartyRole role, int round, bool dodged)
    {
        var order = BaitOrder(role);
        var crossed = dodged ? order <= round : order < round;
        var sign = StartsWest(role) != crossed ? -1f : 1f;
        if (!dodged)
        {
            var depth = order == round ? 4f : 6f;
            return new Vector3(sign * depth, 0f, depth);
        }
        var next = order == Math.Min(round + 1, 3);
        return new Vector3(sign * (next ? 0.6f : 1.8f), 0f, next ? 6.2f : 8.5f);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
