using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using AnoMech.Offline;

namespace AnoMech.OfflineApp;

internal static class Program
{
    private const string Title = AppFolder.Name;
    private const string AppModeVariable = "ANOMECH_OFFLINE_APP";
    private static readonly TimeSpan InjectorTimeout = TimeSpan.FromMinutes(3);

    [STAThread]
    private static int Main(string[] args)
    {
        // --check does everything but start the game, and records what it would have run.
        var check = args.Contains("--check");
        Application.EnableVisualStyles();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        try
        {
            Run(check, args.Contains(Updater.UpdatedArgument));
            return 0;
        }
        catch (Exception e)
        {
            var message = e is LaunchException ? e.Message : $"{e.GetType().Name}: {e.Message}";
            if (check) File.WriteAllText(Path.Combine(AppFolder.Root, "launch-check.txt"), message);
            else MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static void Run(bool check, bool justUpdated)
    {
        var data = Directory.CreateDirectory(AppFolder.Root).FullName;
        var pidFile = Path.Combine(data, "game.pid");
        if (StillRunning(pidFile)) throw new LaunchException($"{Title} is already running.");
        if (!check && Updater.Offer(Title, justUpdated)) return;

        var plugin = Path.Combine(AppFolder.Plugins("plugin"), "AnoMech.dll");
        if (!File.Exists(plugin)) throw new LaunchException("This build has no AnoMech plugin inside it.");

        var bootPlugin = Path.Combine(AppFolder.Plugins("boot"), "AnoMechOfflineBoot.dll");
        if (!File.Exists(bootPlugin)) throw new LaunchException("This build has no startup plugin inside it.");

        var install = XivLauncherInstall.Find();

        var progressName = $"AnoMechOffline.Progress.{Environment.ProcessId}";
        if (check)
        {
            var planned = Prepare(install, data, plugin, bootPlugin, progressName, out _);
            File.WriteAllLines(Path.Combine(data, "launch-check.txt"), planned.ArgumentList.Prepend(planned.FileName));
            return;
        }

        using var progress = LoadingProgress.Create(progressName);
        using var window = new LoadingWindow(progress, install.UserFolder, () =>
        {
            var start = Prepare(install, data, plugin, bootPlugin, progressName, out var logs);
            progress.Reach(LoadingStep.StartingDalamud);
            return Start(start, pidFile, logs);
        });
        Application.Run(window);
        if (window.Failure is { } failure) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static ProcessStartInfo Prepare(XivLauncherInstall install, string data, string plugin, string bootPlugin, string progressName, out string logs)
    {
        var userFolder = Path.Combine(data, "game-user");
        GameUserData.Copy(install.UserFolder, userFolder);
        var profile = DalamudProfile.Write(Path.Combine(data, "dalamud"), plugin, bootPlugin, install.DalamudVersion);
        logs = Directory.CreateDirectory(Path.Combine(data, "logs")).FullName;

        var start = new ProcessStartInfo(Path.Combine(install.Dalamud, "Dalamud.Injector.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = install.Dalamud,
        };
        foreach (var argument in new[]
                 {
                     "launch",
                     "--mode=entrypoint",
                     $"--game={install.GameExe}",
                     $"--dalamud-working-directory={install.Dalamud}",
                     $"--dalamud-configuration-path={profile.ConfigurationPath}",
                     $"--dalamud-plugin-directory={profile.PluginDirectory}",
                     $"--dalamud-asset-directory={install.Assets}",
                     $"--dalamud-client-language={install.Language}",
                     $"--logpath={logs}",
                     // No login, and every lobby address on this PC.
                     "--fake-arguments",
                     "--",
                     $"UserPath={userFolder}",
                 })
            start.ArgumentList.Add(argument);
        start.Environment["DALAMUD_RUNTIME"] = install.Runtime;
        start.Environment["DOTNET_ROOT"] = install.Runtime;
        start.Environment[AppModeVariable] = userFolder;
        start.Environment[LoadingProgress.Variable] = progressName;
        return start;
    }

    // The game's process id, once Dalamud's injector has opened it.
    private static int? Start(ProcessStartInfo start, string pidFile, string logs)
    {
        using var injector = Process.Start(start) ?? throw new LaunchException("Dalamud's injector didn't start.");
        var output = injector.StandardOutput.ReadToEndAsync();
        if (!injector.WaitForExit(InjectorTimeout))
            throw new LaunchException($"The game didn't open in time. Details are in {logs}.");
        if (injector.ExitCode != 0)
            throw new LaunchException($"The game couldn't be started (Dalamud injector exit code {injector.ExitCode}). Details are in {logs}.");
        var pid = GamePid(output.Result);
        if (pid is { } id) File.WriteAllText(pidFile, id.ToString(CultureInfo.InvariantCulture));
        return pid;
    }

    private static int? GamePid(string injectorOutput)
    {
        foreach (var line in injectorOutput.Split('\n'))
        {
            if (!line.TrimStart().StartsWith('{')) continue;
            using var json = JsonDocument.Parse(line);
            if (json.RootElement.TryGetProperty("pid", out var pid)) return pid.GetInt32();
        }
        return null;
    }

    // The launcher rewrites the folders a running game of its own is using.
    private static bool StillRunning(string pidFile)
    {
        if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile), out var pid)) return false;
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName.Equals("ffxiv_dx11", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

internal sealed class LaunchException(string message) : Exception(message);
