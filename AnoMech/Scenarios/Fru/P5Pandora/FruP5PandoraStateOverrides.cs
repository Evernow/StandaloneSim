using System.Collections.Generic;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5PandoraStateOverrides : IStartPoints
{
    public P5Practice Practice { get; set; }
    public AfterStart Then { get; set; }
    IReadOnlyList<StartPoint> IStartPoints.All => FruP5PandoraPractice.All;
    int IStartPoints.Picked { get => (int)Practice; set => Practice = (P5Practice)value; }

    // One per round of the phase.
    public FruP5FulgentBladeStateOverrides FulgentBlade1 { get; set => field = value ?? new(); } = new();
    public FruP5ParadiseRegainedStateOverrides ParadiseRegained1 { get; set => field = value ?? new(); } = new();
    public FruP5FulgentBladeStateOverrides FulgentBlade2 { get; set => field = value ?? new(); } = new();
    public FruP5ParadiseRegainedStateOverrides ParadiseRegained2 { get; set => field = value ?? new(); } = new();
    public FruP5FulgentBladeStateOverrides FulgentBlade3 { get; set => field = value ?? new(); } = new();

    // Whose LB3 Pandora's Box gets, and whose goes out during Paradise Lost.
    public bool OffTankLimitBreaks { get; set; }
    public bool MeleeDpsBLimitBreaks { get; set; }

    internal FruP5FulgentBladeStateOverrides FulgentBlade(int round) => round switch { 0 => FulgentBlade1, 1 => FulgentBlade2, _ => FulgentBlade3 };
    internal FruP5ParadiseRegainedStateOverrides ParadiseRegained(int round) => round == 0 ? ParadiseRegained1 : ParadiseRegained2;

    internal bool Plays(P5Practice part) => FruP5PandoraPractice.Plays(Practice, Then == AfterStart.KeepGoing, part);
}
