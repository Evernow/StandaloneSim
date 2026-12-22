using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Top.P3Monitors;

public sealed class TopP3MonitorsAi(bool automarkers, bool lpdu = false) : IScenarioAi<TopP3MonitorsState>
{
    public string Name => lpdu ? "LPDU · Light PF monitors, RMTHHTMR" : automarkers ? "NA (automarkers)" : "NA";
    public string Group => lpdu ? "EU" : "NA";
    public IReadOnlyList<PartyRole>? SeatOrder => lpdu ? TopZone.PhysRangedIsR1 : null;

    private static readonly PartyRole[] NaConga =
    [
        PartyRole.RegenHealer, PartyRole.CasterDps, PartyRole.MeleeDpsA, PartyRole.MainTank,
        PartyRole.OffTank, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.ShieldHealer,
    ];
    private static readonly PartyRole[] LpduConga =
    [
        PartyRole.PhysRangedDps, PartyRole.MeleeDpsA, PartyRole.MainTank, PartyRole.RegenHealer,
        PartyRole.ShieldHealer, PartyRole.OffTank, PartyRole.MeleeDpsB, PartyRole.CasterDps,
    ];
    private PartyRole[] Conga => lpdu ? LpduConga : NaConga;

    private static readonly Vector2[] NaMonitorSpots = [new(9.5f, -8.4f), new(9.5f, 8.4f), new(-9.9f, 11.6f)];
    private static readonly Vector2[] NaOtherSpots = [new(-1.4f, -18.3f), new(-8f, -12f), new(-16.5f, -4.2f), new(-16.8f, 5f), new(-1.7f, 18.3f)];
    private static readonly Vector2[] LpduMonitorSpots = [new(-9.3f, -12f), new(9.7f, -8.3f), new(9.8f, 8.5f)];
    private static readonly Vector2[] LpduOtherSpots = [new(-1.5f, -18.3f), new(-16.3f, -4.4f), new(-16.5f, 5f), new(-8.5f, 12.5f), new(-1f, 18.4f)];
    private Vector2[] MonitorSpots => lpdu ? LpduMonitorSpots : NaMonitorSpots;
    private Vector2[] OtherSpots => lpdu ? LpduOtherSpots : NaOtherSpots;
    private static readonly Vector2 MainTankBesideOmega = new(-1.5f, -11f);
    private static readonly Vector2 MainTankNorth = new(0f, -15.5f);

    private const float SettleDistance = 2.5f;

    private TopP3MonitorsState state = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;

    public void Run(TopP3MonitorsState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        ai.Move(1.3f, CongaWestOfOmega, jitter: 0.2f);
        foreach (var role in MonitorsNorthToSouth())
            HeadForTheLayout(role, 12.0f, 15.8f);
        foreach (var role in OthersNorthToSouth())
            HeadForTheLayout(role, 12.4f, 16.3f);
        world.Events.Add(17.0f, MonitorsFaceTheirCleaves);
        ai.Move(21.1f, MainTankReturnsToOmega);
        ai.Move(24.2f, MainTankPullsOmegaNorth);

        if (!automarkers) return;
        ai.Automarker(10.8f, MonitorMarkers);
        ai.Automarker(20.4f, () => new Dictionary<PartyRole, Sign>());
    }

    private IAiMove CongaWestOfOmega()
        => AiMove.Create(Conga.Select(role => (Vector2?)CongaSpot(role)).ToArray())
                 .Assignments(Conga);

    private void HeadForTheLayout(PartyRole role, float leave, float settle)
    {
        var spot = LayoutSpot(role);
        var shortOfTheSpot = spot + Vector2.Normalize(CongaSpot(role) - spot) * SettleDistance;
        ai.Move(leave + state.DepartureLags[(int)role], () => AiMove.Single(role, shortOfTheSpot));
        ai.Move(settle + state.SettleLags[(int)role], () => AiMove.Single(role, spot));
    }

    private Vector2 CongaSpot(PartyRole role) => new(-12.8f, -9.8f + 2.8f * Array.IndexOf(Conga, role));

    private Vector2 LayoutSpot(PartyRole role)
    {
        var monitors = MonitorsNorthToSouth();
        var spot = monitors.Contains(role) ? MonitorSpots[monitors.IndexOf(role)] : OtherSpots[OthersNorthToSouth().IndexOf(role)];
        return state.BossSide == CleaveSide.Left ? spot with { X = -spot.X } : spot;
    }

    private void MonitorsFaceTheirCleaves()
    {
        var monitors = MonitorsNorthToSouth();
        for (var i = 0; i < monitors.Count; i++)
            if (world.Party.Get(monitors[i]) is { } member && member.IsAlive())
                member.MoveTo(member.MoveDestination ?? member.Position, AiManager.RunSpeed, FacingToCleave(i));
    }

    private float FacingToCleave(int monitor)
    {
        var awayFromOmegasMonitor = state.BossSide == CleaveSide.Left ? 90f : 270f;
        var cleave = lpdu
            ? monitor switch { 0 => awayFromOmegasMonitor, 1 => 0f, _ => 180f }
            : monitor switch { 0 => 0f, 1 => 180f, _ => awayFromOmegasMonitor };
        var side = state.MonitorSides[state.Monitors.ToList().IndexOf(MonitorsNorthToSouth()[monitor])];
        var facing = side == CleaveSide.Right ? cleave - 90f : cleave + 90f;
        return MathF.PI - facing * MathF.PI / 180f;
    }

    private static IAiMove MainTankReturnsToOmega() => AiMove.Single(PartyRole.MainTank, MainTankBesideOmega);

    private static IAiMove MainTankPullsOmegaNorth() => AiMove.Single(PartyRole.MainTank, MainTankNorth);

    private List<PartyRole> MonitorsNorthToSouth() => Conga.Where(role => state.Monitors.Contains(role)).ToList();

    private List<PartyRole> OthersNorthToSouth() => Conga.Where(role => !state.Monitors.Contains(role)).ToList();

    private Dictionary<PartyRole, Sign> MonitorMarkers()
    {
        var marks = new Dictionary<PartyRole, Sign>();
        Sign[] binds = [Sign.Bind1, Sign.Bind2, Sign.Bind3];
        Sign[] attacks = [Sign.Attack1, Sign.Attack2, Sign.Attack3, Sign.Attack4, Sign.Attack5];
        var monitors = MonitorsNorthToSouth();
        var others = OthersNorthToSouth();
        for (var i = 0; i < monitors.Count; i++) marks[monitors[i]] = binds[i];
        for (var i = 0; i < others.Count; i++) marks[others[i]] = attacks[i];
        return marks;
    }
}
