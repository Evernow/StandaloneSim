using System.Collections.Generic;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P5Sigma;

public sealed class TopP5SigmaLpduAi : TopP5SigmaAi
{
    public override string Name => "LPDU";
    public override string Group => "EU";
    public override IReadOnlyList<PartyRole>? SeatOrder => TopZone.PhysRangedIsR1;
}
