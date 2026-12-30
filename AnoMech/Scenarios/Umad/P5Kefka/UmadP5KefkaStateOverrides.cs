using System.Collections.Generic;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;

namespace AnoMech.Scenarios.Umad.P5Kefka;

public sealed class UmadP5KefkaStateOverrides : IStartPoints
{
    public UmadP5Part Practice { get; set; }
    public AfterStart Then { get; set; }
    IReadOnlyList<StartPoint> IStartPoints.All => UmadP5KefkaPractice.All;
    int IStartPoints.Picked { get => (int)Practice; set => Practice = (UmadP5Part)value; }

    public UmadP5FloodStateOverrides Flood { get; set => field = value ?? new(); } = new();
    public UmadP5OrchestraStateOverrides Orchestra1 { get; set => field = value ?? new(); } = new();
    public UmadP5CelestriadStateOverrides Celestriad { get; set => field = value ?? new(); } = new();
    public UmadP5ExaflaresStateOverrides Exaflares { get; set => field = value ?? new(); } = new();
    public UmadP5OrchestraStateOverrides Orchestra2 { get; set => field = value ?? new(); } = new();
    public UmadP5ForsakenStateOverrides Forsaken { get; set => field = value ?? new(); } = new();

    // Whose LB3 goes out during Forsaken Null.
    public bool MeleeDpsBLimitBreaks { get; set; }

    internal UmadP5OrchestraStateOverrides Orchestra(int round) => round == 0 ? Orchestra1 : Orchestra2;

    internal bool Plays(UmadP5Part part) => UmadP5KefkaPractice.Plays(Practice, Then == AfterStart.KeepGoing, part);

    // Only the parts the run comes to can clash.
    public SettingsConflicts Validate()
    {
        var conflicts = new SettingsConflicts();
        if (Plays(UmadP5Part.OrchestraOne)) Orchestra1.Validate(conflicts);
        if (Plays(UmadP5Part.Celestriad)) Celestriad.Validate(conflicts);
        if (Plays(UmadP5Part.OrchestraTwo)) Orchestra2.Validate(conflicts);
        return conflicts;
    }
}
