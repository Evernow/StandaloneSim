using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Both of them: after Act 2 and after Curtain Call.
public class M12sSplattershedTests
{
    [TestCase(M12sPart.Act2, 177f)]
    [TestCase(M12sPart.CurtainCall, 279f)]
    public void WhoeverIsStillVulnerableFromABurstDies(M12sPart part, float at)
        => From(part, CasterDps, _ => { }).At(On(at, part), p => p.Member(CasterDps)!.AddStatus(StatusId.MagicVulnerabilityUp, 5f)).ShouldKill(ActionId.SplattershedHits, CasterDps).ShouldKillNoOneElse();
}
