using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Top.P4BlueScreen;

// The live boss the AI aims the melee LB3 at.
public sealed class TopP4BlueScreenScenarioObjects
{
    public SimEnemy? Boss { get; set; }
}

public sealed class TopP4BlueScreenState
{
    private readonly PartyRole[][] stackTargets;

    public TopP4BlueScreenScenarioObjects Objects { get; } = new();
    public IReadOnlyList<IReadOnlyList<PartyRole>> StackTargets => stackTargets;
    public IReadOnlyList<PartyRole> SynchronizationDebuggers { get; } = [];
    public PartyRole? MeleeLimitBreakBy { get; }
    public LimitBreakTiming MeleeLimitBreakTiming { get; }

    // The flex setting's sides are the selected strat's: LPDU lines R1 up west where NA has C.
    public TopP4BlueScreenState(Rng rng, TopP4BlueScreenStateOverrides overrides, bool physRangedWest = false)
    {
        PartyRole[][] rolled = [Roll(rng, overrides.FirstStacks, physRangedWest), Roll(rng, overrides.SecondStacks, physRangedWest), Roll(rng, overrides.ThirdStacks, physRangedWest)];
        var synchronization = rng.Shuffle(PerRole.All.ToArray()).Take(4).ToArray();
        stackTargets = overrides.StackTargets?.Select(set => set.ToArray()).ToArray() ?? rolled;
        SynchronizationDebuggers = overrides.SynchronizationDebuggers ?? synchronization;
        MeleeLimitBreakBy = overrides.MeleeLimitBreakBy;
        MeleeLimitBreakTiming = overrides.MeleeLimitBreakTiming ?? LimitBreakTiming.PhaseStart;
    }

    private TopP4BlueScreenState(PartyRole[][] stackTargets, PartyRole? meleeLimitBreakBy, LimitBreakTiming meleeLimitBreakTiming)
    {
        this.stackTargets = stackTargets;
        MeleeLimitBreakBy = meleeLimitBreakBy;
        MeleeLimitBreakTiming = meleeLimitBreakTiming;
    }

    // Two targets per Wave Cannon, in cast order.
    public static TopP4BlueScreenState? FromNetworkReplay(PartyRole[]? stackTargets, PartyRole? meleeLimitBreakBy, LimitBreakTiming meleeLimitBreakTiming)
    {
        if (stackTargets is not { Length: 6 } || !Enum.IsDefined(meleeLimitBreakTiming)) return null;
        if (meleeLimitBreakBy is { } by && !Enum.IsDefined(by)) return null;
        var sets = stackTargets.Chunk(2).ToArray();
        return sets.All(IsPair) ? new TopP4BlueScreenState(sets, meleeLimitBreakBy, meleeLimitBreakTiming) : null;
    }

    // A target already dead as the markers go out is swapped for a living player.
    public void Retarget(int set, PartyRole[]? targets)
    {
        if (set < 0 || set >= stackTargets.Length || targets is null || !IsPair(targets)) return;
        stackTargets[set] = targets.ToArray();
    }

    public static bool IsWest(PartyRole role, bool physRangedWest = false)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA
           || role == (physRangedWest ? PartyRole.PhysRangedDps : PartyRole.CasterDps);

    private static bool IsPair(PartyRole[] targets)
        => targets is [var a, var b] && Enum.IsDefined(a) && Enum.IsDefined(b) && a != b;

    private static PartyRole[] Roll(Rng rng, StackSplit? split, bool physRangedWest)
    {
        var west = PerRole.All.Where(r => IsWest(r, physRangedWest)).ToArray();
        var east = PerRole.All.Where(r => !IsWest(r, physRangedWest)).ToArray();
        return split switch
        {
            StackSplit.OnePerSide => [rng.NextObj(west), rng.NextObj(east)],
            StackSplit.OneSide => rng.Shuffle(rng.NextBool() ? west : east).Take(2).ToArray(),
            _ => rng.Shuffle(PerRole.All.ToArray()).Take(2).ToArray(),
        };
    }
}
