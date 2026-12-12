using System.Diagnostics;

namespace AnoMech.OfflineApp;

// The Wine that XIVLauncher.Core runs the game with, its prefix, and the container it runs in, if any:
// a Flatpak, or NixOS's steam-run.
internal sealed record Wine(string Binary, string Prefix, IReadOnlyDictionary<string, string> Environment, string? Flatpak, bool SteamRun)
{
    // Printed once the injector has finished, with its exit code.
    public const string InjectorExitMarker = "@@baka-injector-exit ";
    private const string OutputVariable = "BAKA_INJECTOR_OUTPUT";
    private const string WorkingVariable = "BAKA_WORKING_DIRECTORY";
    private static readonly string[] SyncVariables = ["WINEESYNC", "WINEFSYNC"];

    private bool Contained => Flatpak != null || SteamRun;
    private string Server => Path.Combine(Path.GetDirectoryName(Binary)!, "wineserver");

    public static string WindowsPath(string path) => "Z:" + Path.GetFullPath(path).Replace('/', '\\');

    // The injector writes to a file rather than this app, since the game it starts keeps its output
    // and outlives the app. A container ends with its first process and takes the game down with it,
    // so inside one the shell then stays until the game has closed.
    public ProcessStartInfo Start(string program, IEnumerable<string> arguments, IReadOnlyDictionary<string, string> extra,
                                  string workingDirectory, string outputFile)
    {
        var running = Running();
        var environment = EnvironmentFor(running, extra);
        environment[OutputVariable] = outputFile;
        environment[WorkingVariable] = workingDirectory;

        // A sandbox the game already keeps open needs nothing to hold it.
        var wait = Contained && running == null ? $"[ $status -eq 0 ] && \"{Server}\" -w; " : "";
        var script = $"cd \"${WorkingVariable}\" || exit 1; \"$0\" \"$@\" > \"${OutputVariable}\" 2>&1; status=$?; "
                   + $"echo \"{InjectorExitMarker}$status\"; {wait}exit $status";
        return Contain(running, environment, workingDirectory, ["/bin/sh", "-c", script, Binary, program, .. arguments]);
    }

    // Runs a Wine program to its end, and waits for the prefix's server to stop after it.
    public void Run(string program, IReadOnlyDictionary<string, string> extra, TimeSpan timeout, params string[] arguments)
    {
        var running = Running();
        var environment = EnvironmentFor(running, extra);
        var wait = running == null ? $"\"{Server}\" -w; " : "";
        var script = $"\"$0\" \"$@\"; status=$?; {wait}exit $status";
        var start = Contain(running, environment, Path.GetTempPath(), ["/bin/sh", "-c", script, Binary, program, .. arguments]);
        start.RedirectStandardOutput = false;
        using var process = Process.Start(start) ?? throw new LaunchException($"Wine's {program} didn't start.");
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new LaunchException($"Wine's {program} didn't finish in time.");
        }
        if (process.ExitCode != 0) throw new LaunchException($"Wine's {program} failed (exit code {process.ExitCode}).");
    }

    private FlatpakInstance? Running() => Flatpak != null ? FlatpakInstance.Serving(Flatpak, Prefix) : null;

    private Dictionary<string, string> EnvironmentFor(FlatpakInstance? running, IReadOnlyDictionary<string, string> extra)
    {
        var environment = new Dictionary<string, string>(running?.Environment ?? new Dictionary<string, string>());
        foreach (var (key, value) in Environment) environment[key] = value;
        // A client joins the server only with the server's own sync mode.
        if (running != null)
            foreach (var sync in SyncVariables)
                if (running.Environment.TryGetValue(sync, out var mode)) environment[sync] = mode;
                else environment.Remove(sync);
        foreach (var (key, value) in extra) environment[key] = value;
        return environment;
    }

    private ProcessStartInfo Contain(FlatpakInstance? running, Dictionary<string, string> environment, string workingDirectory, List<string> command)
    {
        if (SteamRun) command.Insert(0, "steam-run");
        // A Flatpak starts from its own environment, so the variables go in by name.
        if (running != null)
            command = ["flatpak", "enter", running.Id, "/usr/bin/env", "-i",
                       .. environment.Select(e => $"{e.Key}={e.Value}"), .. command];
        else if (Flatpak != null)
            command = ["flatpak", "run", $"--command={command[0]}", $"--cwd={workingDirectory}",
                       .. environment.Select(e => $"--env={e.Key}={e.Value}"), Flatpak, .. command.Skip(1)];

        var start = new ProcessStartInfo(command[0])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = workingDirectory,
        };
        foreach (var argument in command.Skip(1)) start.ArgumentList.Add(argument);
        foreach (var (key, value) in environment) start.Environment[key] = value;
        return start;
    }
}
