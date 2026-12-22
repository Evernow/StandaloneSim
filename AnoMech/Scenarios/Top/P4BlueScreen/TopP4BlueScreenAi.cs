using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Top.P4BlueScreen;

public sealed class TopP4BlueScreenAi(bool lpdu = false, bool jpElemental = false) : IScenarioAi<TopP4BlueScreenState>
{
    public string Name => jpElemental ? "JP Elemental · TRHM per side, D3 west" : lpdu ? "LPDU · TRHM MHRT, R1 west" : "NAUR";
    public string Group => jpElemental ? "JP" : lpdu ? "EU" : "NA";
    public IReadOnlyList<PartyRole>? SeatOrder => lpdu || jpElemental ? TopZone.PhysRangedIsR1 : null;
    public bool PhysRangedWest => lpdu || jpElemental;

    private const float MovePrompt = 0.3f;
    private const float Jitter = 0.15f;

    private static readonly Dictionary<PartyRole, Vector2> LineupSpots = new()
    {
        [PartyRole.MainTank] = new(-13.4f, -5.5f), [PartyRole.CasterDps] = new(-14.2f, 0.1f),
        [PartyRole.RegenHealer] = new(-12.3f, 5.4f), [PartyRole.MeleeDpsA] = new(-9.9f, 9.9f),
        [PartyRole.OffTank] = new(12.8f, -5.2f), [PartyRole.PhysRangedDps] = new(13.8f, 0f),
        [PartyRole.ShieldHealer] = new(12.3f, 5.3f), [PartyRole.MeleeDpsB] = new(9.4f, 9.4f),
    };

    private static readonly Dictionary<PartyRole, Vector2> BlueScreenSpots = new()
    {
        [PartyRole.MainTank] = new(-0.9f, 14.3f), [PartyRole.CasterDps] = new(-3.9f, 16.3f),
        [PartyRole.RegenHealer] = new(-2.8f, 14.2f), [PartyRole.MeleeDpsA] = new(-3.0f, 15.4f),
        [PartyRole.OffTank] = new(6.1f, 11.8f), [PartyRole.PhysRangedDps] = new(0f, 15.7f),
        [PartyRole.ShieldHealer] = new(1.1f, 15.1f), [PartyRole.MeleeDpsB] = new(3.6f, 14.7f),
    };

    private static readonly Vector2 WestStack = new(-4.8f, 13.5f);
    private static readonly Vector2 EastStack = new(4.8f, 13.5f);
    private const float StackHuddle = 0.7f;
    private const float AroundTheBossRadius = 14f;
    private const float MaxStepAroundTheBoss = 30f;
    private const float UnderTheRepeaterRadius = 9.5f;
    private const float BeyondTheRepeaterRadius = 19f;
    private const int NotMelee = 5;

    private TopP4BlueScreenState state = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;

    public void Run(TopP4BlueScreenState s, SimWorld w)
    {
        state = s;
        world = w;
        ai = new AiManager(world);

        LineUp(0.5f);
        MeleeLimitBreakAt(9.78f, LimitBreakTiming.PhaseStart);
        WalkAroundTheBoss(24.40f, LineupSpot, role => StackSpot(0, role));
        WalkAroundTheBoss(29.45f, role => StackSpot(0, role), LineupSpot);
        DuckUnderTheRepeaterOnTheWayToTheStacks(34.45f, 35.90f, 1);
        WalkAroundTheBoss(39.60f, role => StackSpot(1, role), LineupSpot);
        WalkAroundTheBoss(44.80f, LineupSpot, role => StackSpot(2, role));
        StepOutBeyondTheRepeater(51.25f, 2);
        ClumpSouthForBlueScreen(53.25f);
        MeleeLimitBreakAt(57.03f, LimitBreakTiming.BlueScreen);
    }

    private void LineUp(float time)
    {
        foreach (var role in PerRole.All)
            Go(time, role, () => LineupSpot(role));
    }

    private void WalkAroundTheBoss(float time, Func<PartyRole, Vector2> from, Func<PartyRole, Vector2> to)
    {
        foreach (var role in PerRole.All)
        {
            var at = time + MovePrompt;
            var position = from(role);
            var steps = StepsAroundTheBoss(position, to(role)).ToList();
            for (var k = 0; k < steps.Count; k++)
            {
                var step = k;
                ai.Move(at, () => AiMove.Single(role, StepAroundTheBoss(from(role), to(role), step)), jitter: Jitter);
                at += Vector2.Distance(position, steps[k]) / AiManager.RunSpeed;
                position = steps[k];
            }
        }
    }

    private void DuckUnderTheRepeaterOnTheWayToTheStacks(float duck, float stack, int set)
    {
        foreach (var role in PerRole.All)
        {
            Go(duck, role, () => UnderTheRepeater(LineupSpot(role), StackCentre(set, role)));
            Go(stack, role, () => StackSpot(set, role));
        }
    }

    private void StepOutBeyondTheRepeater(float time, int set)
    {
        foreach (var role in PerRole.All)
            Go(time, role, () => Compass.Point(BeyondTheRepeaterRadius, Compass.Bearing(StackSpot(set, role))));
    }

    private void ClumpSouthForBlueScreen(float time)
    {
        foreach (var role in PerRole.All)
            Go(time, role, () => BlueScreenSpots[RangedSidesSwapped(role)]);
    }

    private void MeleeLimitBreakAt(float time, LimitBreakTiming timing)
    {
        if (state.MeleeLimitBreakTiming == timing) world.Events.Add(time, MeleeLimitBreakOnTheBoss);
    }

    private void MeleeLimitBreakOnTheBoss()
    {
        if (!GaugeIsFull() || MeleeLimitBreakSeat() is not { } role) return;
        world.Party.UseLimitBreak(role, state.Objects.Boss, mechanic: true);
    }

    private static bool GaugeIsFull()
        => Natives.LimitBreak.Read() is { BarCount: > 0 } gauge && gauge.CurrentUnits >= gauge.BarCount * gauge.BarUnits;

    private PartyRole? MeleeLimitBreakSeat()
    {
        if (state.MeleeLimitBreakBy is { } forced) return forced;
        var first = MeleePriority(JobOf(PartyRole.MeleeDpsA));
        var second = MeleePriority(JobOf(PartyRole.MeleeDpsB));
        if (Math.Min(first, second) == NotMelee) return null;
        return second < first ? PartyRole.MeleeDpsB : PartyRole.MeleeDpsA;
    }

    private JobId JobOf(PartyRole role) => (JobId)((world.Party.Get(role) as ISimPartyMember)?.ClassJob ?? 0);

    private static int MeleePriority(JobId job) => job switch
    {
        JobId.Ninja or JobId.Monk => 0,
        JobId.Dragoon => 1,
        JobId.Viper => 2,
        JobId.Samurai => 3,
        JobId.Reaper => 4,
        _ => NotMelee,
    };

    private Vector2 LineupSpot(PartyRole role) => LineupSpots[RangedSidesSwapped(role)];

    private PartyRole RangedSidesSwapped(PartyRole role) => !PhysRangedWest ? role : role switch
    {
        PartyRole.CasterDps => PartyRole.PhysRangedDps,
        PartyRole.PhysRangedDps => PartyRole.CasterDps,
        _ => role,
    };

    private Vector2 StackSpot(int set, PartyRole role)
        => StackCentre(set, role) + Compass.Point(StackHuddle, Array.IndexOf(PerRole.All, role) * 45f);

    private Vector2 StackCentre(int set, PartyRole role) => StacksWest(set, role) ? WestStack : EastStack;

    private bool StacksWest(int set, PartyRole role)
    {
        var targets = state.StackTargets[set];
        var westTargets = targets.Count(IsWest);
        if (westTargets == 1) return IsWest(role);
        var crossing = targets.MaxBy(LineupRow);
        if (role == crossing) return westTargets == 0;
        if (role == (westTargets == 2 ? PartyRole.MeleeDpsB : PartyRole.MeleeDpsA)) return westTargets == 2;
        return IsWest(role);
    }

    private bool IsWest(PartyRole role) => TopP4BlueScreenState.IsWest(role, PhysRangedWest);

    private static int LineupRow(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.CasterDps or PartyRole.PhysRangedDps => 1,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => 2,
        _ => 3,
    };

    private static Vector2 StepAroundTheBoss(Vector2 from, Vector2 to, int step)
    {
        var steps = StepsAroundTheBoss(from, to).ToList();
        return steps[Math.Min(step, steps.Count - 1)];
    }

    private static IEnumerable<Vector2> StepsAroundTheBoss(Vector2 from, Vector2 to)
    {
        var start = Compass.Bearing(from);
        var turn = Compass.Turn(start, Compass.Bearing(to));
        var steps = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(turn) / MaxStepAroundTheBoss));
        for (var k = 1; k < steps; k++)
            yield return Compass.Point(AroundTheBossRadius, start + turn * k / steps);
        yield return to;
    }

    private static Vector2 UnderTheRepeater(Vector2 from, Vector2 to)
    {
        var start = Compass.Bearing(from);
        return Compass.Point(UnderTheRepeaterRadius, start + Compass.Turn(start, Compass.Bearing(to)) / 2f);
    }

    private void Go(float time, PartyRole role, Func<Vector2> spot)
        => ai.Move(time + MovePrompt, () => AiMove.Single(role, spot()), jitter: Jitter);
}
