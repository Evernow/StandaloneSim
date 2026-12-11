using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;

namespace AnoMech.Offline;

// The offline app's one loading screen, from the launcher to the inn. The launcher, the startup
// plugin and AnoMech each mark the step the start has reached in a block the launcher shares.
internal enum LoadingStep { Copying, StartingDalamud, StartingGame, LoadingGraphics, LoadingAnoMech, EnteringInn, Arriving, Done }

internal sealed class LoadingProgress : IDisposable
{
    public const string Variable = "ANOMECH_OFFLINE_PROGRESS";

    // Seconds each step took on a start of about 18 s; a slower PC creeps through them.
    private static readonly double[] Usual = [0.5, 3.8, 0.6, 10.0, 0.8, 0.8, 1.2];
    private static readonly double Total = Usual.Sum();
    // Of a step's share, how much its usual time fills; the rest only creeps.
    private const double OnTime = 0.85;

    private readonly MemoryMappedFile file;
    private readonly MemoryMappedViewAccessor view;

    private LoadingProgress(MemoryMappedFile file)
    {
        this.file = file;
        view = file.CreateViewAccessor(0, sizeof(int));
    }

    public static LoadingProgress Create(string name) => new(MemoryMappedFile.CreateNew(name, sizeof(int)));

    // The launcher's block, in a game it started; null in any other.
    public static LoadingProgress? Open()
    {
        var name = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(name)) return null;
        try
        {
            return new LoadingProgress(MemoryMappedFile.OpenExisting(name));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    public LoadingStep Step => (LoadingStep)view.ReadInt32(0);

    // Steps only go forward: one reported late can't take the screen back.
    public void Reach(LoadingStep step)
    {
        if ((int)step > view.ReadInt32(0)) view.Write(0, (int)step);
    }

    public void Dispose()
    {
        view.Dispose();
        file.Dispose();
    }

    public static string Label(LoadingStep step) => step switch
    {
        LoadingStep.Copying => "Copying your settings",
        LoadingStep.StartingDalamud => "Starting Dalamud",
        LoadingStep.StartingGame => "Starting the game",
        LoadingStep.LoadingGraphics => "Loading the game's graphics",
        LoadingStep.LoadingAnoMech => "Loading AnoMech",
        LoadingStep.EnteringInn => "Entering the inn",
        _ => "Arriving",
    };

    public static int Number(LoadingStep step) => Math.Min((int)step, Usual.Length - 1) + 1;

    public static int Steps => Usual.Length;

    // How far along the whole start `step` is, `seconds` after it began.
    public static float Fraction(LoadingStep step, double seconds)
    {
        if (step >= LoadingStep.Done) return 1f;
        var usual = Usual[(int)step];
        var into = seconds <= usual
            ? OnTime * seconds
            : usual * (OnTime + (1 - OnTime) * (1 - Math.Exp(-(seconds - usual) / usual)));
        return (float)((Usual.Take((int)step).Sum() + into) / Total);
    }
}

// What a loading screen draws: the step it last read and a bar that never goes back.
internal sealed class LoadingDisplay
{
    private LoadingStep step = LoadingStep.Copying;
    private long since = Stopwatch.GetTimestamp();
    private float shown;

    public LoadingStep Step => step;

    public float Update(LoadingStep now)
    {
        if (now != step)
        {
            step = now;
            since = Stopwatch.GetTimestamp();
        }
        shown = Math.Max(shown, LoadingProgress.Fraction(step, Stopwatch.GetElapsedTime(since).TotalSeconds));
        return shown;
    }
}
