using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Implementations.Interop;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Feedback;
using AnoMech.Multiplayer;
using AnoMech.PingSimulation;
using AnoMech.Windows;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using CSFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;
using OfflineApp = AnoMech.Offline.OfflineApp;

namespace AnoMech;

public sealed class Plugin : IAsyncDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static ISigScanner SigScanner { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInterop { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IToastGui ToastGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IDutyState DutyState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static ITitleScreenMenu TitleScreenMenu { get; private set; } = null!;
    [PluginService] internal static IKeyState KeyState { get; private set; } = null!;
    [PluginService] internal static INamePlateGui NamePlateGui { get; private set; } = null!;

    private const string CommandName = "/anomech";
    private const string CommandAlias = "/ano";
    private bool commandsRegistered;

    internal static Configuration Config { get; private set; } = null!;
    internal static Game Game { get; private set; } = null!;
    internal static PracticeLoop Practice { get; private set; } = null!;
    internal static PullHistory Pulls { get; private set; } = null!;
    internal static MultiplayerManager Multiplayer { get; private set; } = null!;
    internal static PingSetting Ping { get; private set; } = null!;
    internal RunController Runs { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("AnoMech");

    // Plugin-lifetime singletons, static like the PluginServices above so sim code reaches them
    // without a Plugin reference.
    internal static LogManager LogManager { get; private set; } = null!;
    private ConfigWindow ConfigWindow { get; init; }
    private MainWindow MainWindow { get; init; }
    internal PullReviewWindow PullReviewWindow { get; private set; } = null!;
    internal FeedbackWindow FeedbackWindow { get; private set; } = null!;
    private FailureBanner? FailureBanner { get; init; }
    internal Offline.OfflineSession? Offline { get; private set; }
    private Dalamud.Interface.IReadOnlyTitleScreenMenuEntry? offlineTitleEntry;
#if DEBUG
    private DamageDebugWindow DamageDebugWindow { get; init; }
#endif

    private OpcodeUpdater? opcodeUpdater;
    private PlayerPlugins.FightFollower? fightFollower;
    private CodeWarmup? codeWarmup;
    private PlayLog? playLog;
    private BodyLog? bodyLog;
    private bool systemLogged;

    public Plugin()
    {
        // First, so every subsequent construction step's own logging is captured from the start.
        DiagnosticLog.Initialize();
        try
        {
            Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
            RenamedScenarios.Update(Config);

            LogManager = new LogManager();
            if (Config.EnableEventLogging) LogManager.Open();

            GameNatives.Install();
            opcodeUpdater = new OpcodeUpdater();
            Game = new Game();
            fightFollower = new PlayerPlugins.FightFollower(Game);
            codeWarmup = new CodeWarmup(fightFollower.CodeFor);
            PluginInterface.ActivePluginsChanged += OnPluginsChanged;
            Practice = new PracticeLoop(Game) { AutoDisableAutoRestart = Config.AutoDisableAutoRestart };
            Pulls = new PullHistory(Game);
            Multiplayer = new MultiplayerManager();
            Ping = new PingSetting(Config, new NetworkPingProbe());
            Runs = new RunController(Game, Multiplayer);
            playLog = new PlayLog(Game);
            playLog.WentWrong += Multiplayer.LogLink;
            playLog.WatchForHangs();
            bodyLog = new BodyLog(Game);
            if (Config.EnableUserActions) Natives.UserActions.Enable();
            ConfigWindow = new ConfigWindow(this);
            MainWindow = new MainWindow(this);
            Practice.Picks = () => MainWindow.Picks;

            windowSystem.AddWindow(ConfigWindow);
            windowSystem.AddWindow(MainWindow);
            windowSystem.AddWindow(MainWindow.ScenarioPanel);
            windowSystem.AddWindow(MainWindow.PartyPanel);
            windowSystem.AddWindow(MainWindow.RotationWindow);
            windowSystem.AddWindow(MainWindow.MitPlan);
            PullReviewWindow = new PullReviewWindow(Pulls, MainWindow);
            windowSystem.AddWindow(PullReviewWindow);
            FeedbackWindow = new FeedbackWindow(new FeedbackSender(DefaultRelay.FeedbackUrl), () =>
            {
                bodyLog?.LogEveryone("Feedback sent", inDetail: true);
                return PlayerFeedback.Gather(MainWindow.Selection);
            });
            windowSystem.AddWindow(FeedbackWindow);
            FailureBanner = new FailureBanner();
            windowSystem.AddWindow(FailureBanner);
            windowSystem.AddWindow(new StartHoldNotice(Multiplayer));
            windowSystem.AddWindow(new InnReadyCheckWindow(Multiplayer));
            windowSystem.AddWindow(new SelfMarkCard());
            windowSystem.AddWindow(new MitPlanStrip());
#if DEBUG
            DamageDebugWindow = new DamageDebugWindow(this);
            windowSystem.AddWindow(DamageDebugWindow);
#endif

            if (Config.OpenSimMenuOnInn && ZoneControl.IsInInn())
                MainWindow.OpenForInn();

            StartOffline();

            CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
            {
                HelpMessage = "Open AnoMech. Subcommands: config, mp, start, reset, leave, offline, feedback"
            });
            CommandManager.AddHandler(CommandAlias, new CommandInfo(OnCommand)
            {
                HelpMessage = "Alias for /anomech"
            });
            commandsRegistered = true;

            PluginInterface.UiBuilder.Draw += windowSystem.Draw;
            PluginInterface.UiBuilder.Draw += DrawOfflineCover;
            Framework.Update += OnFrameworkUpdate;

            PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
            PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
            ClientState.TerritoryChanged += OnTerritoryChanged;
            ClientState.Logout += OnLogout;
            DutyState.DutyStarted += OnDutyStarted;
            DutyState.DutyWiped += OnDutyWiped;
            DutyState.DutyCompleted += OnDutyCompleted;

            // Initialize Pointers
            EventObjectManagerPointers.Initialize();
            GameMainPointers.Initialize();
            ModelContainerPointers.Initialize();
            PacketDispatcherPointers.Initialize();
            ResolvedStringPointers.Initialize();
            TerritoryResidentPointers.Initialize();

            Log.Information($"===A cool log message from {PluginInterface.Manifest.Name}===");
            // The diagnostic log's own header is written before any hook exists, so it alone
            // doesn't prove a load succeeded.
            DiagnosticLog.Info("[Plugin] constructed OK -- all hooks and pointers initialized.");
        }
        catch (Exception)
        {
            // Dalamud never disposes an instance whose constructor threw; the log writer's open
            // handle would then block every later load from rotating the active log.
            Log.Warning("[Plugin] Load failed during construction -- tearing down partial state.");
            try
            {
                Dispose();
            }
            catch (Exception teardown)
            {
                Log.Warning($"[Plugin] Partial teardown after failed load threw: {teardown.Message}");
            }
            throw;
        }
    }

    public Task LoadAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Dalamud keeps this plugin's services and hooks until this completes, so an unload during a
    // stay leaves it as the Leave button does and frames tick on until the guarded lift is done.
    public async ValueTask DisposeAsync()
    {
        var since = Stopwatch.GetTimestamp();
        try
        {
            while (!await Framework.RunOnFrameworkThread(() => DisposeOnceOutOfStay(since)))
                await Framework.DelayTicks(1);
        }
        catch (OperationCanceledException)
        {
            // The game began closing mid-wait.
            await Framework.RunOnFrameworkThread(Dispose);
        }
    }

    // Leaving and the check share one callback, so no tick can start another stay in between.
    // The lift dies by itself well inside the timeout when it can't verify the inn.
    private bool DisposeOnceOutOfStay(long since)
    {
        if (ZoneControl.Current is { } zone && !Framework.IsFrameworkUnloading
            && Stopwatch.GetElapsedTime(since) < UnloadLiftTimeout)
        {
            if (zone.IsActive)
            {
                Log.Information("[Plugin] Unloaded during a stay -- leaving it before teardown.");
                Game?.LeaveNow();
                zone.Revert();
            }
            if (zone.GuardArmed) return false;
        }
        Dispose();
        return true;
    }

    private static readonly TimeSpan UnloadLiftTimeout = TimeSpan.FromSeconds(10);

    // Null-tolerant throughout: the constructor's failure path calls this on a half-built
    // instance, where anything past the throwing step was never assigned.
    private void Dispose()
    {
        try
        {
            DisposeSubsystems();
        }
        finally
        {
            // Dalamud disposes this plugin's hooks once Dispose returns or throws, so a run must be
            // stopped or lifted by then even when a step above threw. A no-op after a clean Game.Dispose.
            ZoneControl.Current?.Dispose();
        }

        // Last, so it captures every other subsystem's teardown logging before the DLL unloads.
        DiagnosticLog.Shutdown();
    }

    private void DisposeSubsystems()
    {
        Offline?.CloseGameIfStarted();
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.Draw -= DrawOfflineCover;
        Framework.Update -= OnFrameworkUpdate;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
        ClientState.TerritoryChanged -= OnTerritoryChanged;
        ClientState.Logout -= OnLogout;
        DutyState.DutyStarted -= OnDutyStarted;
        DutyState.DutyWiped -= OnDutyWiped;
        DutyState.DutyCompleted -= OnDutyCompleted;

        windowSystem.RemoveAllWindows();

        TimelineDebug.Shutdown();
        playLog?.Dispose();
        bodyLog?.Dispose();
        Multiplayer?.Dispose();
        Ping?.Dispose();
        Game?.Dispose();
        fightFollower?.Dispose();
        PluginInterface.ActivePluginsChanged -= OnPluginsChanged;
        codeWarmup?.Dispose();
        if (offlineTitleEntry != null) TitleScreenMenu.RemoveEntry(offlineTitleEntry);
        Offline?.Dispose();
        Natives.Dispose();
        opcodeUpdater?.Dispose();
        LogManager?.Dispose();
        ConfigWindow?.Dispose();
        MainWindow?.Dispose();
        FeedbackWindow?.Dispose();
        FailureBanner?.Dispose();
#if DEBUG
        DamageDebugWindow?.Dispose();
#endif

        if (commandsRegistered)
        {
            CommandManager.RemoveHandler(CommandName);
            CommandManager.RemoveHandler(CommandAlias);
        }
    }

    private void OnPluginsChanged(IActivePluginsChangedEventArgs args) => codeWarmup?.OnPluginsChanged();

    private unsafe void OnFrameworkUpdate(IFramework framework)
    {
        // FrameDeltaTime, not framework.UpdateDelta: UpdateDelta is wall-clock
        // truncated to whole ms, so summing it drifts. FrameDeltaTime is the
        // full-precision delta the game ticks its own animations with.
        var fw = CSFramework.Instance();
        if (fw == null) return;
        playLog?.FrameBegins();
        // First: the zone guard must run when Game.Tick is paused or throwing.
        Natives.Tick(fw->FrameDeltaTime);
        // Both ticks reach code driven by whatever a relay sent; neither may take the frame
        // pump down.
        try { Runs.Tick(); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Runs.Tick threw: {e}"); }
        try { Game.Tick(fw->FrameDeltaTime); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Game.Tick threw: {e}"); }
        try { fightFollower?.Tick(fw->FrameDeltaTime); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] FightFollower.Tick threw: {e}"); }
        try { codeWarmup?.Follow(Game.Zone != null || MainWindow.IsOpen && ZoneControl.IsInInn() ? MainWindow.SelectedScenario : null, Game.Zone != null); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] CodeWarmup.Follow threw: {e}"); }
#if DEBUG
        try { DamageDebugWindow.Instance?.Tick(fw->FrameDeltaTime); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] DamageDebugWindow.Tick threw: {e}"); }
#endif
        try
        {
            // Every frame, not just while the settings are drawn: peers read what the host has
            // selected whether or not its window is open.
            if (Multiplayer.SessionCode != null)
            {
                Multiplayer.PublishSelectedScenario(MainWindow.SelectedScenario, MainWindow.Selection?.Strat);
                Multiplayer.PublishScenarioSettings(MainWindow.SelectedScenario);
            }
            Multiplayer.Tick(fw->FrameDeltaTime);
        }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Multiplayer.Tick threw: {e}"); }
        try
        {
            Offline?.Tick();
            // Under the cover the title menu still takes keys.
            if (Offline is { CoversTitle: true })
                foreach (var key in KeyState.GetValidVirtualKeys()) KeyState[key] = false;
        }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Offline.Tick threw: {e}"); }
        try { FollowPlay(); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] The play log threw: {e}"); }
    }

    private void FollowPlay()
    {
        if (!systemLogged && DiagnosticLog.Persists)
        {
            systemLogged = true;
            DiagnosticLog.Info($"[Plugin] Runs on {HostSystem.Describe()}.");
            // In the normal game, which plugins they use is nobody's business.
            if (OfflineApp.Active)
                DiagnosticLog.Info($"[Plugin] With plugins {string.Join(", ", PluginInterface.InstalledPlugins.Where(p => p.IsLoaded).Select(p => $"{p.Name} {p.Version}"))}.");
        }
        playLog?.Tick();
        bodyLog?.Tick();
        playLog?.Follow("The menu", MainWindow.IsOpen, "open", "closed");
        playLog?.Follow("\"What happened\"", PullReviewWindow.IsOpen, "open", "closed");
        playLog?.Follow("The feedback form", FeedbackWindow.IsOpen, "open", "closed");
        playLog?.Follow("Auto-restart", Practice.AutoRestart);
    }

    private void DrawOfflineCover() => Offline?.Panel.DrawCover();

    // Offline mode is optional: whatever goes wrong setting it up must not cost the plugin its load.
    private void StartOffline()
    {
        try
        {
            Offline = new Offline.OfflineSession(() => MainWindow.IsOpen = true);
            var icon = TextureProvider.GetFromManifestResource(typeof(Plugin).Assembly, "AnoMech.OfflineIcon.png");
            offlineTitleEntry = TitleScreenMenu.AddEntry("AnoMech offline mode", icon, () => MainWindow.IsOpen = true);
            if (Offline.PlayerPlugins is not { } plugins) return;
            var window = new PlayerPluginsWindow(plugins);
            windowSystem.AddWindow(window);
            ConfigWindow.Offer(window);
        }
        catch (Exception e)
        {
            Log.Warning($"[Plugin] Offline mode is unavailable: {e.Message}");
        }
    }

    private void OnTerritoryChanged(uint territory)
    {
        if (PluginTerritory.Following) return;
        ZoneControl.NoteTerritoryChanged(territory);
        var row = DataManager.GetExcelSheet<TerritoryType>()?.GetRowOrDefault(territory);
        var isInn = row?.TerritoryIntendedUse.RowId == 2; // TerritoryIntendedUse.Inn
        if (!isInn)
        {
            var name = row?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
            LogManager.LogEnterInstance(territory, name);
        }

        if (!isInn)
        {
            MainWindow.IsOpen = false;
            return;
        }
        if (Config.OpenSimMenuOnInn)
            MainWindow.OpenForInn();
    }

    private void OnLogout(int type, int code) => ZoneControl.NoteLogout(type, code);

    private void OnDutyStarted(IDutyStateEventArgs args)
        => LogManager.LogCombatStart(args.TerritoryType.RowId);

    private void OnDutyWiped(IDutyStateEventArgs args)
        => LogManager.LogCombatEnd(args.TerritoryType.RowId, wipe: true);

    private void OnDutyCompleted(IDutyStateEventArgs args)
        => LogManager.LogCombatEnd(args.TerritoryType.RowId, wipe: false);

    private void OnCommand(string command, string args)
    {
        switch (args.Trim())
        {
            case "config":
                ConfigWindow.Toggle();
                break;
            case "mp":
            case "multiplayer":
                MainWindow.OpenMultiplayer();
                break;
            case "start":
                Runs.Start(MainWindow.Selection, solo: false);
                break;
            case "start solo":
                Runs.Start(MainWindow.Selection, solo: true);
                break;
            case "reset":
                Runs.Reset();
                break;
            case "leave":
                Runs.Leave();
                break;
            case "offline":
                MainWindow.Show();
                break;
            case "feedback":
                FeedbackWindow.Open();
                break;
            default:
                MainWindow.ShowOrPutAway();
                break;
        }
    }

    public void ToggleConfigUi() => ConfigWindow.Toggle();
    public void ToggleMainUi() => MainWindow.ShowOrPutAway();

    public void OpenSettings()
    {
        ConfigWindow.IsOpen = true;
        ConfigWindow.BringToFront();
    }
}
