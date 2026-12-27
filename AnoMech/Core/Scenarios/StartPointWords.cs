namespace AnoMech.Core.Scenarios;

public static class StartPointWords
{
    public static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    // The lobby's line for the picked start. Each repeat is a run that stops.
    public static string RunInWords(this IStartPoints starts)
        => starts.Picked == 0 ? $"Start: {starts.Start.Label}"
            : $"Start: {starts.Start.Label} ({Clock(starts.Start.Start)}), then {(starts.PlaysOnePart ? "stop" : "keep going")}";

    // "P6 Alpha Omega: Cosmo Meteor", or "P6 Alpha Omega from Cosmo Meteor" when it keeps going.
    public static string NameWithStart(this IScenario scenario, string name)
        => scenario.StartPoints is not { Picked: > 0 } starts ? name
            : $"{name}{(starts.PlaysOnePart ? ":" : " from")} {starts.Start.Label}";
}
