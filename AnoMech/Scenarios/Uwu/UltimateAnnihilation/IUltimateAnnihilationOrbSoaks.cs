using System.Collections.Generic;

namespace AnoMech.Scenarios.Uwu.UltimateAnnihilation;

// An orb hits everyone in it for the same damage whoever else is there, so how many go in is the strat's call;
// the run fails an orb that goes off with fewer than its strat sends.
public interface IUltimateAnnihilationOrbSoaks
{
    IReadOnlyList<int> SoakersPerOrb { get; }
}
