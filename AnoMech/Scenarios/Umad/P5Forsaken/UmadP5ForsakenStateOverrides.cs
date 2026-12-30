using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

public sealed class UmadP5ForsakenStateOverrides
{
    // Whoever each of the four stacks lands on; null = someone new each time.
    public PartyRole? StackTarget { get; set; }
}
