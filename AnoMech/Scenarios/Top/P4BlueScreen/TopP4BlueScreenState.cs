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

    public TopP4BlueScreenState(Rng rng, TopP4BlueScreenStateOverrides overrides)
    {
        PartyRole[][] rolled = [Roll(rng, overrides.FirstStacks), Roll(rng, overrides.SecondStacks), Roll(rng, overrides.ThirdStacks)];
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

    public static bool IsWest(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.CasterDps or PartyRole.RegenHealer or PartyRole.MeleeDpsA;

    private static bool IsPair(PartyRole[] targets)
        => targets is [var a, var b] && Enum.IsDefined(a) && Enum.IsDefined(b) && a != b;

    private static PartyRole[] Roll(Rng rng, StackSplit? split)
    {
        var west = PerRole.All.Where(IsWest).ToArray();
        var east = PerRole.All.Where(r => !IsWest(r)).ToArray();
        return split switch
        {
            StackSplit.OnePerSide => [rng.NextObj(west), rng.NextObj(east)],
            StackSplit.OneSide => rng.Shuffle(rng.NextBool() ? west : east).Take(2).ToArray(),
            _ => rng.Shuffle(PerRole.All.ToArray()).Take(2).ToArray(),
        };
    }
}
