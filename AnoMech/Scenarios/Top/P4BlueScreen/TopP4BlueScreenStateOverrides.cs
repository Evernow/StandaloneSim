using System.Collections.Generic;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P4BlueScreen;

// OneSide puts both line stacks on one light party, so the flex has to happen.
public enum StackSplit { OnePerSide, OneSide }

// The guide has the melee LB3 open the phase, or saved for Blue Screen's cast.
public enum LimitBreakTiming { PhaseStart, BlueScreen, Off }

public sealed class TopP4BlueScreenStateOverrides
{
    public StackSplit? FirstStacks { get; set; }
    public StackSplit? SecondStacks { get; set; }
    public StackSplit? ThirdStacks { get; set; }
    // Null leaves it to the guide's melee priority.
    public PartyRole? MeleeLimitBreakBy { get; set; }
    public LimitBreakTiming? MeleeLimitBreakTiming { get; set; }

    // Headless runs pin the rest of the roll. Internal, so settings sync and the summary skip them.
    internal IReadOnlyList<IReadOnlyList<PartyRole>>? StackTargets { get; set; }
    internal IReadOnlyList<PartyRole>? SynchronizationDebuggers { get; set; }
}
