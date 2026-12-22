using System.Collections.Generic;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P5Delta;

public sealed class TopP5DeltaLpduAi : TopP5DeltaAi
{
    public override string Name => "LPDU";
    public override string Group => "EU";
    public override IReadOnlyList<PartyRole>? SeatOrder => TopZone.PhysRangedIsR1;
}
