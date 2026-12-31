using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sState(Rolls<M12sRolls> rolls, M12sPart part, bool keepsGoing, M12sPlans plans)
{
    // How long after the pull each phase's first cast comes; the phase's times count from it.
    public const float TheFixerAfterPull = 10.2f, ArcadiaAflameAfterPull = 10.1f;

    public Rolls<M12sRolls> Rolls { get; } = rolls;
    public M12sPart Part { get; } = part;
    public bool KeepsGoing { get; } = keepsGoing;
    public M12sPlans Plans { get; } = plans;
    public M12sObjects Objects { get; } = new();

    public bool IsInTheSecondPhase => M12sSettings.IsInTheSecondPhase(Part);
    public SimEnemy? Boss => IsInTheSecondPhase ? Objects.LindwurmII : Objects.Lindwurm;

    public bool Plays(M12sPart part) => M12sSettings.Plays(Part, KeepsGoing, part);

    // A moment of the phase on the run's own clock, which starts where the run does.
    public float OnTheRunClock(float time) => OnTheRunClock(Part, time);

    public static float OnTheRunClock(M12sPart picked, float time)
        => time + (M12sSettings.IsInTheSecondPhase(picked) ? ArcadiaAflameAfterPull : TheFixerAfterPull) - M12sSettings.Of(picked).Start;

    // The other way round: how far into the phase the run is.
    public float PhaseTime(float elapsed) => elapsed - OnTheRunClock(0f);

    // -- Multiplayer: what a peer's shadow of the host's bots needs --

    internal M12sAiReplayStateMessage ToMessage() => new(Part, KeepsGoing, RollsWire.Write(M12sRolls.All, Rolls), Plans);

    internal static M12sState? FromMessage(M12sAiReplayStateMessage msg)
        => System.Enum.IsDefined(msg.Part) && msg.Plans is { } plans && plans.AreKnown && RollsWire.Read(M12sRolls.All, msg.Rolls) is { } values
            ? new M12sState(new Rolls<M12sRolls>(values), msg.Part, msg.KeepsGoing, plans)
            : null;
}
