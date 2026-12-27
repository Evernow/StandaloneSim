using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace AnoMech.Offline;

// The offline app's one loading screen, from the launcher to the inn. The launcher, the startup
// plugin and AnoMech each mark the step the start has reached in a file the launcher makes. A file,
// not a named memory block: under Wine the game's named objects never reach the launcher.
internal enum LoadingStep { Copying, StartingDalamud, StartingGame, LoadingGraphics, LoadingAnoMech, EnteringInn, Arriving, LoadingPlugins, Done }

// Plugins: whether the start ends with loading the player's own. Detail: the one loading now.
internal readonly record struct LoadingState(LoadingStep Step, bool Plugins, string Detail);

internal sealed class LoadingProgress : IDisposable
{
    // The file's path, as the game sees it.
    public const string Variable = "ANOMECH_OFFLINE_PROGRESS";

    // Seconds each step takes on a usual start: about 18 s on Windows, and about a minute under Wine,
    // where DXVK readies the game's shaders anew on every start. A slower PC creeps through them.
    // The last, for the player's plugins, is only there with some turned on.
    private static readonly double[] Usual = UnderWine()
        ? [1.0, 11.0, 4.0, 38.0, 8.8, 2.2, 1.2, 12.0]
        : [0.5, 3.8, 0.6, 10.0, 0.8, 0.8, 1.2, 6.0];
    // Of a step's share, how much its usual time fills; the rest only creeps.
    private const double OnTime = 0.75;

    // The step, whether plugins load, and the detail, padded with zeros.
    private const int PluginsAt = sizeof(int);
    private const int DetailAt = PluginsAt + 1;
    private const int DetailBytes = 96;

    private readonly FileStream file;
    private readonly byte[] value = new byte[DetailAt + DetailBytes];
    private readonly string? removeOnDispose;

    private LoadingProgress(FileStream file, string? removeOnDispose)
    {
        this.file = file;
        this.removeOnDispose = removeOnDispose;
    }

    public static LoadingProgress Create(string path, bool plugins)
    {
        // Unbuffered, so every read sees the game's last write.
        var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete, 1);
        var progress = new LoadingProgress(file, path);
        progress.Write(new LoadingState(LoadingStep.Copying, plugins, ""));
        return progress;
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

    // Steps only go forward: one reported late can't take the screen back.
    public void Reach(LoadingStep step, string detail = "")
    {
        lock (value)
        {
            var now = Read();
            if (step < now.Step || step == now.Step && detail == now.Detail) return;
            Write(now with { Step = step, Detail = detail });
        }
    }

    public LoadingState Read()
    {
        lock (value) return ReadFile();
    }

    private LoadingState ReadFile()
    {
        file.Position = 0;
        if (file.Read(value) != value.Length) return new LoadingState(LoadingStep.Copying, false, "");
        var detail = value.AsSpan(DetailAt);
        var end = detail.IndexOf((byte)0);
        return new LoadingState((LoadingStep)BitConverter.ToInt32(value), value[PluginsAt] != 0, Encoding.UTF8.GetString(end < 0 ? detail : detail[..end]));
    }

    private void Write(LoadingState state)
    {
        Array.Clear(value);
        BitConverter.TryWriteBytes(value, (int)state.Step);
        value[PluginsAt] = state.Plugins ? (byte)1 : (byte)0;
        Encoding.UTF8.GetEncoder().Convert(state.Detail, value.AsSpan(DetailAt), true, out _, out _, out _);
        file.Position = 0;
        file.Write(value);
        file.Flush();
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

    // The line under the bar.
    public static string Line(LoadingState state)
        => $"{Label(state.Step)}{(state.Detail == "" ? "" : $": {state.Detail}")}…  {Math.Min((int)state.Step + 1, Steps(state.Plugins))} of {Steps(state.Plugins)}";

    private static string Label(LoadingStep step) => step switch
    {
        LoadingStep.Copying => "Copying your settings",
        LoadingStep.StartingDalamud => "Starting Dalamud",
        LoadingStep.StartingGame => "Starting the game",
        LoadingStep.LoadingGraphics => "Loading the game's graphics",
        LoadingStep.LoadingAnoMech => "Loading AnoMech",
        LoadingStep.EnteringInn => "Entering the inn",
        LoadingStep.Arriving => "Arriving",
        _ => "Loading your plugins",
    };

    private static int Steps(bool plugins) => plugins ? Usual.Length : Usual.Length - 1;

    // How far along the whole start `step` is, `seconds` after it began.
    public static float Fraction(LoadingStep step, double seconds, bool plugins)
    {
        if ((int)step >= Steps(plugins)) return 1f;
        var usual = Usual[(int)step];
        var into = seconds <= usual
            ? OnTime * seconds
            : usual * (OnTime + (1 - OnTime) * (1 - Math.Exp(-(seconds - usual) / usual)));
        return (float)((Usual.Take((int)step).Sum() + into) / Usual.Take(Steps(plugins)).Sum());
    }
}

// What a loading screen draws: the step it last read and a bar that never goes back. A step that
// ends early moves the bar on in a short glide rather than a jump.
internal sealed class LoadingDisplay
{
    private const double Glide = 0.3;

    private LoadingState state = new(LoadingStep.Copying, false, "");
    private long since = Stopwatch.GetTimestamp();
    private long drawn = Stopwatch.GetTimestamp();
    private float target;
    private float shown;

    public string Line => LoadingProgress.Line(state);

    public float Update(LoadingState now)
    {
        if (now.Step != state.Step) since = Stopwatch.GetTimestamp();
        state = now;
        target = Math.Max(target, LoadingProgress.Fraction(state.Step, Stopwatch.GetElapsedTime(since).TotalSeconds, state.Plugins));
        var frame = Stopwatch.GetElapsedTime(drawn).TotalSeconds;
        drawn = Stopwatch.GetTimestamp();
        shown += (target - shown) * (float)Math.Min(1, frame / Glide);
        return shown;
    }
}
