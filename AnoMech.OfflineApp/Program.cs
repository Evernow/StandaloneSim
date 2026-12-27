using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnoMech.Offline;
using AnoMech.PlayerPlugins;

namespace AnoMech.OfflineApp;

internal static class Program
{
    private const string Title = AppFolder.Name;
    private const string AppModeVariable = "ANOMECH_OFFLINE_APP";
    // What nothing in the game may change, besides the game's own settings (OfflineFileGuard).
    private const string KeepVariable = "ANOMECH_OFFLINE_KEEP";
    private const string OfflineChoicesFile = "offline.json";
    private const string LoadStateKey = "LoadRequiredState";
    // Dalamud's PluginLoadState: 0 once drawing is up, 1 from the first framework tick, 2 any time.
    private const int FrameworkTick = 1;
    private static readonly TimeSpan InjectorTimeout = TimeSpan.FromMinutes(3);
    private const string LauncherLockFile = "launcher.lock";
    // An updated or restarted launcher starts while the one before it is still closing.
    private static readonly TimeSpan Handover = TimeSpan.FromSeconds(10);
    private const string RestartedArgument = "--restarted";

    private sealed record OpenGame(int Process, SteamInputWatch? SteamInput, string Settings);

    [STAThread]
    private static int Main(string[] args)
    {
        // --check does everything but start the game, and records what it would have run.
        var check = args.Contains("--check");
        try
        {
            Run(check, args.Contains(Updater.UpdatedArgument), args.Contains(RestartedArgument));
            return 0;
        }
        catch (Exception e)
        {
            var message = e is LaunchException ? e.Message : $"{e.GetType().Name}: {e.Message}";
            if (check) File.WriteAllText(Path.Combine(AppFolder.Root, "launch-check.txt"), message);
            else Dialogs.Error(Title, message);
            return 1;
        }
    }

    private static void Run(bool check, bool justUpdated, bool restarted)
    {
        var data = Directory.CreateDirectory(AppFolder.Root).FullName;
        OpenGame? game;
        using (var launcher = ClaimLauncher(data, justUpdated || restarted) ?? throw new LaunchException($"{Title} is already starting."))
        {
            var pidFile = Path.Combine(data, "game.pid");
            if (StillRunning(pidFile)) throw new LaunchException($"{Title} is already running.");
            try
            {
                if (!check) Splash.Show();
                if (!check && !restarted && Updater.Offer(Title, justUpdated)) return;
                // Back after an update dialog the player said no to.
                if (!check) Splash.Show();
                game = Launch(check, data, pidFile);
            }
            finally
            {
                Splash.Close();
            }
        }
        if (game == null) return;
        // Past the loading screen, until the game closes; a second launch meanwhile is told the game is running.
        PlayerPluginFiles.OfferRestart(game.Settings);
        WaitFor(game.Process);
        game.SteamInput?.WaitForGame();
        if (PlayerPluginFiles.EndRestartOffer(game.Settings) && Updater.Exe is { Length: > 0 } exe)
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { RestartedArgument } });
    }

    private static void WaitFor(int game)
    {
        try
        {
            using var process = Process.GetProcessById(game);
            process.WaitForExit();
        }
        // It has closed already.
        catch (ArgumentException) { }
    }

    private static OpenGame? Launch(bool check, string data, string pidFile)
    {
        // Off the UI thread, so the start-up window keeps moving while the plugins are written out.
        var (install, gameData, plugin, bootPlugin) = Gui.Wait(Unpack);

        if (!check) LauncherLog.Start(Path.Combine(gameData, "logs"));
        var progressFile = Path.Combine(gameData, $"progress-{Environment.ProcessId}");
        if (check)
        {
            var planned = Prepare(install, gameData, plugin, bootPlugin, progressFile, out _);
            File.WriteAllLines(Path.Combine(data, "launch-check.txt"), planned.ArgumentList.Prepend(planned.FileName));
            return null;
        }

        var settings = Path.Combine(gameData, "dalamud", "pluginConfigs", "AnoMech");
        using var progress = LoadingProgress.Create(progressFile, PlayerPluginFiles.Read<PickedPlugins>(settings, PlayerPluginFiles.Picked) is { On: true, Names.Count: > 0 });
        Gui.Start();
        int? opened = null;
        SteamInputWatch? steamInput = null;
        PlayerPluginFiles.EndRestartOffer(settings);
        using var window = new LoadingWindow(progress, install.UserFolder, () =>
        {
            var start = Prepare(install, gameData, plugin, bootPlugin, progressFile, out var logs);
            progress.Reach(LoadingStep.StartingDalamud);
            opened = Start(start, install, progressFile, pidFile, logs);
            if (opened is { } pid) steamInput = SteamInputWatch.Start(pid, logs);
            return opened;
        });
        window.Run();
        if (window.Failure is { } failure)
        {
            steamInput?.Dispose();
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
        return opened is { } running ? new OpenGame(running, steamInput, settings) : null;
    }

    private static (XivLauncherInstall Install, string GameData, string Plugin, string BootPlugin) Unpack()
    {
        var install = XivLauncherInstall.Find();
        var gameData = Directory.CreateDirectory(install.GameData).FullName;

        var plugin = Path.Combine(AppFolder.Plugins(gameData, "plugin"), "AnoMech.dll");
        if (!File.Exists(plugin)) throw new LaunchException("This build has no AnoMech plugin inside it.");
        LoadOnFirstTick(Path.ChangeExtension(plugin, ".json"));

        var bootPlugin = Path.Combine(AppFolder.Plugins(gameData, "boot"), "AnoMechOfflineBoot.dll");
        if (!File.Exists(bootPlugin)) throw new LaunchException("This build has no startup plugin inside it.");
        return (install, gameData, plugin, bootPlugin);
    }

    private static ProcessStartInfo Prepare(XivLauncherInstall install, string data, string plugin, string bootPlugin, string progressFile, out string logs)
    {
        var userFolder = Path.Combine(data, "game-user");
        GameUserData.Copy(install.UserFolder, userFolder);
        var dalamud = Path.Combine(data, "dalamud");
        var apiLevel = Version.TryParse(install.DalamudVersion, out var version) ? version.Major : 0;
        var brought = new PlayerPluginCopies(install.XivLauncher, dalamud, apiLevel, install.ForGame).Bring();
        var profile = DalamudProfile.Write(dalamud, install.ForGame(plugin), install.ForGame(bootPlugin), brought, install.DalamudVersion,
                                           Path.Combine(install.XivLauncher, "dalamudConfig.json"));
        SeedOfflineChoices(install.PluginConfigs, Path.Combine(dalamud, "pluginConfigs"));
        logs = Directory.CreateDirectory(Path.Combine(data, "logs")).FullName;

        string[] arguments =
        [
            "launch",
            "--mode=entrypoint",
            $"--game={install.ForGame(install.GameExe)}",
            $"--dalamud-working-directory={install.ForGame(install.Dalamud)}",
            $"--dalamud-configuration-path={install.ForGame(profile.ConfigurationPath)}",
            $"--dalamud-plugin-directory={install.ForGame(profile.PluginDirectory)}",
            $"--dalamud-asset-directory={install.ForGame(install.Assets)}",
            $"--dalamud-client-language={install.Language}",
            $"--logpath={install.ForGame(logs)}",
            // No login, and every lobby address on this PC.
            "--fake-arguments",
            "--",
            $"UserPath={install.ForGame(userFolder)}",
        ];
        var environment = new Dictionary<string, string>
        {
            ["DALAMUD_RUNTIME"] = install.ForGame(install.Runtime),
            ["DOTNET_ROOT"] = install.ForGame(install.Runtime),
            [AppModeVariable] = install.ForGame(userFolder),
            [LoadingProgress.Variable] = install.ForGame(progressFile),
            [KeepVariable] = string.Join('|', install.PlayerFiles.Select(install.ForGame)),
        };
        var injector = Path.Combine(install.Dalamud, "Dalamud.Injector.exe");
        if (install.Wine != null)
            return OwnWinePrefix.For(install.Wine, Path.Combine(data, "wineprefix"))
                .Start(injector, arguments, environment, install.Dalamud, Path.Combine(logs, "injector-output.log"));

        var start = new ProcessStartInfo(injector)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = install.Dalamud,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in environment) start.Environment[key] = value;
        return start;
    }

    // Dalamud loads AnoMech once the game first draws, which the game takes its time to do; from the
    // game's first tick AnoMech loads while that goes on, and waits for the title screen itself.
    private static void LoadOnFirstTick(string manifest)
    {
        if (JsonNode.Parse(File.ReadAllText(manifest)) is not JsonObject json) return;
        if (json[LoadStateKey]?.GetValue<int>() == FrameworkTick) return;
        json[LoadStateKey] = FrameworkTick;
        File.WriteAllText(manifest, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    // The first time, offline mode starts from the choices made in the game's own AnoMech, so it
    // picks the character the player already chose there.
    private static void SeedOfflineChoices(string from, string to)
    {
        var source = Path.Combine(from, "AnoMech", OfflineChoicesFile);
        var target = Path.Combine(to, "AnoMech", OfflineChoicesFile);
        if (File.Exists(target) || !File.Exists(source)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // The game's process id, once Dalamud's injector has opened it.
    private static int? Start(ProcessStartInfo start, XivLauncherInstall install, string progressFile, string pidFile, string logs)
    {
        var gamesBefore = install.Wine != null ? LinuxGame.Running() : new HashSet<int>();
        var injector = Process.Start(start) ?? throw new LaunchException("Dalamud's injector didn't start.");
        int? pid;
        if (install.Wine == null)
        {
            using (injector)
            {
                var output = injector.StandardOutput.ReadToEndAsync();
                if (!injector.WaitForExit(InjectorTimeout))
                    throw new LaunchException($"The game didn't open in time. Details are in {logs}.");
                if (injector.ExitCode != 0)
                    throw new LaunchException($"The game couldn't be started (Dalamud injector exit code {injector.ExitCode}). Details are in {logs}.");
                pid = GamePid(output.Result);
            }
        }
        else
        {
            // Inside a container the process stays until the game closes; only the injector's end is waited for.
            var exit = Task.Run(() => InjectorExit(injector));
            if (!exit.Wait(InjectorTimeout))
                throw new LaunchException($"The game didn't open in time. Details are in {logs}.");
            if (exit.Result != 0)
                throw new LaunchException($"The game couldn't be started (Dalamud injector exit code {exit.Result}). Details are in {logs}.");
            // The injector reports Wine's own id for the game, not Linux's.
            pid = LinuxGame.Find(LoadingProgress.Variable, install.ForGame(progressFile), gamesBefore);
        }
        if (pid is { } id) File.WriteAllText(pidFile, id.ToString(CultureInfo.InvariantCulture));
        return pid;
    }

    private static int InjectorExit(Process wrapper)
    {
        while (wrapper.StandardOutput.ReadLine() is { } line)
            if (line.StartsWith(Wine.InjectorExitMarker, StringComparison.Ordinal)
                && int.TryParse(line.AsSpan(Wine.InjectorExitMarker.Length), out var code))
                return code;
        wrapper.WaitForExit();
        return wrapper.ExitCode;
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

    // A second launcher, opened while the first is still loading, would rewrite the folders it uses.
    private static FileStream? ClaimLauncher(string data, bool takingOver)
    {
        var path = Path.Combine(data, LauncherLockFile);
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (takingOver && waited.Elapsed < Handover)
            {
                Thread.Sleep(100);
            }
            catch (IOException)
            {
                return null;
            }
        }
    }

    // The launcher rewrites the folders a running game of its own is using.
    private static bool StillRunning(string pidFile)
    {
        if (!File.Exists(pidFile) || !int.TryParse(File.ReadAllText(pidFile), out var pid)) return false;
        try
        {
            using var process = Process.GetProcessById(pid);
            // Under Wine the name keeps its ".exe".
            return process.ProcessName.StartsWith("ffxiv_dx11", StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

internal sealed class LaunchException(string message) : Exception(message);
