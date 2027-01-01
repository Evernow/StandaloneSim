using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Feedback;
using AnoMech.PingSimulation;
using AnoMech.Tests.PingSimulation;
using AnoMech.Windows;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Windowing;

namespace AnoMech.Tests;

// Every window of the plugin on an ImGui screen of its own, drawn by Dalamud's own window code: a click or a key
// press does what it does in game, and a window that fails to draw fails the test. In game one that fails before
// it is up takes all the others off the screen, so none may be left out here (EveryWindowTests).
internal sealed unsafe class PluginWindows : IDisposable
{
    public const float FrameSeconds = 1f / 60f;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    // Dalamud's focus management, which closes on Escape, and no fades, which need the game's renderer.
    private const int DrawFlags = 2 | 8;
    private static readonly Type HostType = typeof(Window).Assembly.GetType("Dalamud.Interface.Windowing.WindowHost", throwOnError: true)!;
    private static readonly MethodInfo DrawWindow = HostType.GetMethod("DrawInternal", Any)!;
    private static int* keysHeld;

    private readonly ImGuiContextPtr context;
    private readonly object[] hosts;
    private readonly object parameters;
    private readonly PracticeLoop practice;
    private readonly FailureBanner failure;
    private readonly FeedbackWindow feedback;
    private readonly BroughtPlugins brought = new();

    public Plugin Plugin { get; }
    public Menu Main { get; }
    public IReadOnlyList<Window> All { get; }
    // The file a click last asked the PC's file manager for.
    public string? ShownFile { get; private set; }

    public static bool EscapeHeld { set => keysHeld[1] = value ? 1 : 0; }

    // Of the client whose Game and session Plugin has right now.
    public PluginWindows(bool offlineApp, float height = 1080f, string feedbackRelay = "")
    {
        ProvideServices();
        context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.IniFilename = null;
        // Else it's this PC's own clipboard.
        io.SetClipboardTextFn = (delegate* unmanaged<void*, byte*, void>)&Copy;
        io.GetClipboardTextFn = (delegate* unmanaged<void*, byte*>)&Paste;
        io.DisplaySize = new Vector2(1920, height);
        io.DeltaTime = FrameSeconds;
        io.BackendFlags |= ImGuiBackendFlags.HasGamepad;
        io.Fonts.AddFontDefault();
        io.Fonts.Build();

        DalamudStandIns.Install();
        DalamudServices.Install(nameof(Plugin.Practice), practice = new PracticeLoop(Plugin.Game));
        DalamudServices.Install(nameof(Plugin.LogManager), new LogManager());
        DalamudServices.Install(nameof(Plugin.Ping), new PingSetting(Plugin.Config, new FakeProbe()));
        Plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
        Main = offlineApp ? new Menu(Plugin) { CanClose = false } : new Menu(Plugin);
        // The scenario list docks to its left; the party panel goes to the corner.
        Main.Position = new Vector2(900, 0);
        Main.PositionCondition = ImGuiCond.Appearing;
        practice.Picks = () => Main.Picks;
        var config = new ConfigWindow(Plugin);
        var replay = new PullReviewWindow(Plugin.Pulls, Main);
        feedback = new FeedbackWindow(new FeedbackSender(feedbackRelay), () => PlayerFeedback.Gather(Main.Selection)) { InOfflineApp = offlineApp, ShowFile = file => ShownFile = file };
        failure = new FailureBanner();
        var playerPlugins = new PlayerPluginsWindow(brought.Loader);
        config.Offer(playerPlugins);
        Set("Runs", new RunController(Plugin.Game, Plugin.Multiplayer));
        Set(nameof(MainWindow), Main);
        Set(nameof(ConfigWindow), config);
        Set(nameof(PullReviewWindow), replay);
        Set(nameof(FeedbackWindow), feedback);
        All =
        [
            config, Main, Main.ScenarioPanel, Main.PartyPanel, Main.RotationWindow, Main.MitPlan, replay, feedback, failure,
            new StartHoldNotice(Plugin.Multiplayer), new InnReadyCheckWindow(Plugin.Multiplayer), new SelfMarkCard(), new MitPlanStrip(), playerPlugins,
        ];
        hosts = All.Select(w => Activator.CreateInstance(HostType, BindingFlags.Instance | BindingFlags.NonPublic, null, [w], null)!).ToArray();
        parameters = Activator.CreateInstance(DrawWindow.GetParameters()[0].ParameterType)!;
        parameters.GetType().GetProperty("Flags")!.SetValue(parameters, Enum.ToObject(HostType.GetNestedType("WindowDrawFlags", Any)!, DrawFlags));

        void Set(string property, object value) => typeof(Plugin).GetProperty(property, Any)!.SetValue(Plugin, value);
    }

    public void Dispose()
    {
        feedback.Dispose();
        failure.Dispose();
        brought.Dispose();
        // What the menu last showed names the seats for everyone.
        (SettingsGrid.Zone, SettingsGrid.Strat, SettingsGrid.NamingStrat) = (null, null, null);
        ImGui.DestroyContext(context);
    }

    // One frame of them all.
    public void Draw()
    {
        // Another client of a session may have drawn last.
        DalamudServices.Install(nameof(Plugin.Practice), practice);
        ImGui.SetCurrentContext(context);
        ImGui.NewFrame();
        foreach (var host in hosts) DrawWindow.Invoke(host, BindingFlags.DoNotWrapExceptions, null, [parameters, null], null);
        ImGui.Render();
        foreach (var host in hosts)
            if (HostType.GetField("lastError", Any)!.GetValue(host) is Exception error) throw new InvalidOperationException("A window failed to draw", error);
    }

    public bool IsShown(Window window)
    {
        ImGui.SetCurrentContext(context);
        var shown = ImGuiP.FindWindowByName(window.WindowName);
        return !shown.IsNull && shown.Active && !shown.Hidden;
    }

    private static byte* copied = (byte*)NativeMemory.AllocZeroed(1);

    [UnmanagedCallersOnly]
    private static void Copy(void* user, byte* text)
    {
        var length = (nuint)MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length + 1;
        copied = (byte*)NativeMemory.Realloc(copied, length);
        NativeMemory.Copy(text, copied, length);
    }

    [UnmanagedCallersOnly]
    private static byte* Paste(void* user) => copied;

    // Dalamud's services can each be given only once.
    private static void ProvideServices()
    {
        if (keysHeld != null) return;
        var dalamud = typeof(Window).Assembly;
        var service = dalamud.GetType("Dalamud.Service`1", throwOnError: true)!;
        void Provide(object instance) => service.MakeGenericType(instance.GetType()).GetMethod("Provide", Any)!.Invoke(null, [instance]);
        Provide(Activator.CreateInstance(dalamud.GetType("Dalamud.IoC.Internal.ServiceContainer", throwOnError: true)!, nonPublic: true)!);

        // It reads Escape from the game's memory.
        var keys = RuntimeHelpers.GetUninitializedObject(dalamud.GetType("Dalamud.Game.ClientState.Keys.KeyState", throwOnError: true)!);
        var held = (int*)NativeMemory.AllocZeroed(256, sizeof(int));
        var index = (byte*)NativeMemory.AllocZeroed(256);
        index[(int)VirtualKey.ESCAPE] = 1;
        keys.GetType().GetField("bufferBase", Any)!.SetValue(keys, (nint)held);
        keys.GetType().GetField("indexBase", Any)!.SetValue(keys, (nint)index);
        Provide(keys);
        Provide(DalamudStandIns.FontService());
        // Asking for any other service would wait forever; now it fails at once.
        ((CancellationTokenSource)dalamud.GetType("Dalamud.ServiceManager", throwOnError: true)!.GetField("UnloadCancellationTokenSource", Any)!.GetValue(null)!).Cancel();
        keysHeld = held;
    }

    public sealed class Menu(Plugin plugin) : MainWindow(plugin)
    {
        // As the offline cover does over the title screen.
        public bool Covered { get; set; }

        public override bool DrawConditions() => !Covered && base.DrawConditions();
    }
}
