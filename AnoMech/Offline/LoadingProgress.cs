using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace AnoMech.Offline;

// The offline app's one loading screen, from the launcher to the inn. The launcher, the startup
// plugin and AnoMech each mark the step the start has reached in a file the launcher makes. A file,
// not a named memory block: under Wine the game's named objects never reach the launcher.
internal enum LoadingStep { Copying, StartingDalamud, StartingGame, LoadingGraphics, LoadingAnoMech, EnteringInn, Arriving, Done }

internal sealed class LoadingProgress : IDisposable
{
    // The file's path, as the game sees it.
    public const string Variable = "ANOMECH_OFFLINE_PROGRESS";

    // Seconds each step takes on a usual start: about 18 s on Windows, and about a minute under Wine,
    // where DXVK readies the game's shaders anew on every start. A slower PC creeps through them.
    private static readonly double[] Usual = UnderWine()
        ? [1.0, 11.0, 4.0, 38.0, 8.8, 2.2, 1.2]
        : [0.5, 3.8, 0.6, 10.0, 0.8, 0.8, 1.2];
    private static readonly double Total = Usual.Sum();
    // Of a step's share, how much its usual time fills; the rest only creeps.
    private const double OnTime = 0.75;

    private readonly FileStream file;
    private readonly byte[] value = new byte[sizeof(int)];
    private readonly string? removeOnDispose;

    private LoadingProgress(FileStream file, string? removeOnDispose)
    {
        this.file = file;
        this.removeOnDispose = removeOnDispose;
    }

    public static LoadingProgress Create(string path)
    {
        // Unbuffered, so every read sees the game's last write.
        var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1);
        file.Write(new byte[sizeof(int)]);
        file.Flush();
        return new LoadingProgress(file, path);
    }

    // The launcher's file, in a game it started; null in any other.
    public static LoadingProgress? Open()
    {
        var path = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            return new LoadingProgress(new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public LoadingStep Step => (LoadingStep)Read();

    // Steps only go forward: one reported late can't take the screen back.
    public void Reach(LoadingStep step)
    {
        if ((int)step <= Read()) return;
        BitConverter.TryWriteBytes(value, (int)step);
        file.Position = 0;
        file.Write(value);
        file.Flush();
    }

    private int Read()
    {
        file.Position = 0;
        return file.Read(value) == value.Length ? BitConverter.ToInt32(value) : 0;
    }

    public void Dispose()
    {
        file.Dispose();
        if (removeOnDispose == null) return;
        try
        {
            File.Delete(removeOnDispose);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    // The launcher on Linux, or the game it started through Wine, which XIVLauncher.Core marks.
    private static bool UnderWine()
        => !OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("XL_WINEONLINUX") == "true";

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

// What a loading screen draws: the step it last read and a bar that never goes back. A step that
// ends early moves the bar on in a short glide rather than a jump.
internal sealed class LoadingDisplay
{
    private const double Glide = 0.3;

    private LoadingStep step = LoadingStep.Copying;
    private long since = Stopwatch.GetTimestamp();
    private long drawn = Stopwatch.GetTimestamp();
    private float target;
    private float shown;

    public LoadingStep Step => step;

    public float Update(LoadingStep now)
    {
        if (now != step)
        {
            step = now;
            since = Stopwatch.GetTimestamp();
        }
        target = Math.Max(target, LoadingProgress.Fraction(step, Stopwatch.GetElapsedTime(since).TotalSeconds));
        var frame = Stopwatch.GetElapsedTime(drawn).TotalSeconds;
        drawn = Stopwatch.GetTimestamp();
        shown += (target - shown) * (float)Math.Min(1, frame / Glide);
        return shown;
    }
}
