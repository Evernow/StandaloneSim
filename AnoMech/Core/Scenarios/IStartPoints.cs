using System.Collections.Generic;

namespace AnoMech.Core.Scenarios;

// A moment of a phase that a run can begin at. Covers: what a run of that part alone plays.
public record StartPoint(string Label, float Start, string Covers);

// Once the part a run began at is over.
public enum AfterStart { Stop, Repeat, KeepGoing }

public readonly record struct StartPick(int Picked, AfterStart Then);

// The settings of a scenario that plays a whole phase or one part of it. Implement All and Picked
// explicitly: settings sync goes by the public properties.
public interface IStartPoints
{
    // The whole phase first.
    IReadOnlyList<StartPoint> All { get; }
    int Picked { get; set; }
    AfterStart Then { get; set; }

    StartPick Pick { get => new(Picked, Then); set => (Picked, Then) = (value.Picked, value.Then); }
    StartPoint Start => All[Picked];
    // How far the whole phase's clock is ahead of the run's. 0 where the run's begins at the start's time itself.
    float ClockAhead => Start.Start;
    bool PlaysOnePart => Picked > 0 && Then != AfterStart.KeepGoing;
}
