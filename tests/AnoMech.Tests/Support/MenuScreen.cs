using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Multiplayer;
using AnoMech.Windows;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;

namespace AnoMech.Tests;

// The menu and its side panels on a real ImGui screen, drawn by Dalamud's own window code, so a
// click or a key press does what it does in game. The menu's contents are left out: their icons
// need Dalamud's font service.
internal sealed unsafe class MenuScreen : IDisposable
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    // Dalamud's focus management, which closes on Escape, and no fades, which need the game's renderer.
    private const int DrawFlags = 2 | 8;
    private const float FrameSeconds = 1f / 60f;
    private static readonly Type HostType = typeof(Window).Assembly.GetType("Dalamud.Interface.Windowing.WindowHost", throwOnError: true)!;
    private static readonly MethodInfo DrawWindow = HostType.GetMethod("DrawInternal", Any)!;
    private static int* keysHeld;

    private readonly PluginServicesState services = new();
    private readonly ImGuiContextPtr context;
    private readonly object[] hosts;
    private readonly object parameters;
    private readonly Menu menu;
    private readonly FakeGame fake;

    public Plugin Plugin { get; }
    public Game Game { get; }
    // As the offline cover does over the title screen.
    public bool Covered { set => menu.Covered = value; }

    public MenuScreen(bool offlineApp, Configuration? config = null)
    {
        ProvideKeys();
        context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(1920, 1080);
        io.DeltaTime = FrameSeconds;
        io.BackendFlags |= ImGuiBackendFlags.HasGamepad;
        io.Fonts.AddFontDefault();
        io.Fonts.Build();

        fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), config ?? new Configuration());
        DalamudServices.Install(nameof(Plugin.Game), Game = new Game());
        DalamudServices.Install(nameof(Plugin.Practice), new PracticeLoop(Game));
        DalamudServices.Install(nameof(Plugin.Multiplayer), new MultiplayerManager());
        DalamudServices.Install(nameof(Plugin.LogManager), new LogManager());
        DalamudServices.Install(nameof(Plugin.DataManager), new NoSheets());
        Plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
        menu = offlineApp ? new Menu(Plugin) { CanClose = false } : new Menu(Plugin);
        // Clear of the side panels, which go to the corner while the menu draws no contents.
        menu.Position = new Vector2(900, 300);
        menu.PositionCondition = ImGuiCond.Appearing;
        menu.TitleBarButtons.Clear();
        typeof(Plugin).GetProperty("MainWindow", Any)!.SetValue(Plugin, menu);

        hosts = new Window[] { menu, menu.ScenarioPanel, menu.PartyPanel }
            .Select(w => Activator.CreateInstance(HostType, BindingFlags.Instance | BindingFlags.NonPublic, null, [w], null)!).ToArray();
        parameters = Activator.CreateInstance(DrawWindow.GetParameters()[0].ParameterType)!;
        parameters.GetType().GetProperty("Flags")!.SetValue(parameters, Enum.ToObject(HostType.GetNestedType("WindowDrawFlags", Any)!, DrawFlags));
        Frames();
    }

    public void Dispose()
    {
        ImGui.DestroyContext(context);
        services.Dispose();
    }

    public bool MenuShown => Shown(menu.WindowName);
    public bool MenuMinimized => MenuShown && Find(menu.WindowName).Collapsed;
    public bool MenuExpanded => MenuShown && !Find(menu.WindowName).Collapsed;
    public bool MenuHasX => OnScreen().HasCloseButton;
    // Dalamud keeps Escape from the game while a window that closes on it has focus.
    public bool EscapeReachesTheGame => !menu.RespectCloseHotkey;
    public bool ScenariosShown => Shown("###AnoMechScenarioPanel");
    public bool PartyShown => Shown("###AnoMechPartyPanel");

    // Whether every frame until now showed the menu; a blink counts as gone.
    public bool MenuNeverLeft { get; private set; } = true;
    public bool ScenariosNeverLeft { get; private set; } = true;

    public void Watch() => MenuNeverLeft = ScenariosNeverLeft = true;

    public void Frames(int count = 4)
    {
        for (var i = 0; i < count; i++)
        {
            ImGui.NewFrame();
            foreach (var host in hosts) DrawWindow.Invoke(host, [parameters, null]);
            ImGui.Render();
            foreach (var host in hosts)
                if (HostType.GetField("lastError", Any)!.GetValue(host) is Exception error) throw new InvalidOperationException("A window failed to draw", error);
            MenuNeverLeft &= MenuShown;
            ScenariosNeverLeft &= ScenariosShown;
        }
    }

    // One of the plugin's own frames, for a run that has to play on.
    public void Play(float seconds)
    {
        for (var i = 0; i < seconds / FrameSeconds; i++)
            fake.Frame(FrameSeconds, delta =>
            {
                Natives.Tick(delta);
                Game.Tick(delta);
            });
        Frames();
    }

    // Where ImGui puts the X, at the title bar's right end.
    public void ClickX()
    {
        var bar = OnScreen().TitleBarRect();
        Click(new Vector2(bar.Max.X - ImGui.GetStyle().FramePadding.X - ImGui.GetFontSize() / 2f, (bar.Min.Y + bar.Max.Y) / 2f));
    }

    // Its left end, where the arrow that minimizes is.
    public void ClickArrow()
    {
        var bar = OnScreen().TitleBarRect();
        Click(new Vector2(bar.Min.X + ImGui.GetStyle().FramePadding.X + ImGui.GetFontSize() / 2f, (bar.Min.Y + bar.Max.Y) / 2f));
    }

    // The other way to minimize. Unlike a press on the arrow, it leaves nothing selected, and
    // Dalamud's gamepad close waits for that.
    public void DoubleClickTitle()
    {
        var bar = OnScreen().TitleBarRect();
        Click((bar.Min + bar.Max) / 2f, times: 2);
    }

    private void Click(Vector2 at, int times = 1)
    {
        var io = ImGui.GetIO();
        io.AddMousePosEvent(at.X, at.Y);
        Frames();
        for (var i = 0; i < times; i++)
        {
            io.AddMouseButtonEvent(0, true);
            Frames();
            io.AddMouseButtonEvent(0, false);
            Frames();
        }
        io.AddMousePosEvent(-1f, -1f);
        // Until the next click can't make a double click with this one.
        Frames(30);
    }

    public void PressEscape()
    {
        keysHeld[1] = 1;
        Frames();
        keysHeld[1] = 0;
        Frames();
    }

    public void PressGamepadClose()
    {
        var io = ImGui.GetIO();
        io.AddKeyEvent(ImGuiKey.GamepadFaceRight, true);
        Frames();
        io.AddKeyEvent(ImGuiKey.GamepadFaceRight, false);
        Frames();
    }

    public void Type(string command)
    {
        var parts = command.Split(' ', 2);
        typeof(Plugin).GetMethod("OnCommand", Any)!.Invoke(Plugin, [parts[0], parts.ElementAtOrDefault(1) ?? ""]);
        Frames();
    }

    public void PressInstallerButton()
    {
        Plugin.ToggleMainUi();
        Frames();
    }

    public void ArriveInInn()
    {
        menu.OpenForInn();
        Frames();
    }

    // Without the game's sheets, no zone counts as an inn.
    public void LeaveInn()
    {
        typeof(Plugin).GetMethod("OnTerritoryChanged", Any)!.Invoke(Plugin, [0u]);
        Frames();
    }

    public void HostSession()
    {
        void Set(string property, object value) => typeof(MultiplayerManager).GetProperty(property)!.SetValue(Plugin.Multiplayer, value);
        Set(nameof(MultiplayerManager.IsHost), true);
        Set(nameof(MultiplayerManager.SessionCode), "K7MPQX");
        Frames();
    }

    private static ImGuiWindowPtr Find(string name) => ImGuiP.FindWindowByName(name);

    private ImGuiWindowPtr OnScreen()
        => MenuShown ? Find(menu.WindowName) : throw new InvalidOperationException("The menu isn't on screen.");

    private static bool Shown(string name)
    {
        var window = Find(name);
        return !window.IsNull && window.Active && !window.Hidden;
    }

    // Dalamud reads Escape from the game's memory, through a service that can be given only once.
    private static void ProvideKeys()
    {
        if (keysHeld != null) return;
        var dalamud = typeof(Window).Assembly;
        var service = dalamud.GetType("Dalamud.Service`1", throwOnError: true)!;
        void Provide(object instance) => service.MakeGenericType(instance.GetType()).GetMethod("Provide", Any)!.Invoke(null, [instance]);
        Provide(Activator.CreateInstance(dalamud.GetType("Dalamud.IoC.Internal.ServiceContainer", throwOnError: true)!, nonPublic: true)!);

        var keys = RuntimeHelpers.GetUninitializedObject(dalamud.GetType("Dalamud.Game.ClientState.Keys.KeyState", throwOnError: true)!);
        var held = (int*)NativeMemory.AllocZeroed(256, sizeof(int));
        var index = (byte*)NativeMemory.AllocZeroed(256);
        index[(int)VirtualKey.ESCAPE] = 1;
        keys.GetType().GetField("bufferBase", Any)!.SetValue(keys, (nint)held);
        keys.GetType().GetField("indexBase", Any)!.SetValue(keys, (nint)index);
        Provide(keys);
        // Asking for any other service would wait forever; now it fails at once.
        ((CancellationTokenSource)dalamud.GetType("Dalamud.ServiceManager", throwOnError: true)!.GetField("UnloadCancellationTokenSource", Any)!.GetValue(null)!).Cancel();
        keysHeld = held;
    }

    private sealed class NoSheets : IDataManager
    {
        public ClientLanguage Language => ClientLanguage.English;
        public GameData GameData => null!;
        public ExcelModule Excel => null!;
        public bool HasModifiedGameDataFiles => false;
        public ExcelSheet<T> GetExcelSheet<T>(ClientLanguage? language = null, string? name = null) where T : struct, IExcelRow<T> => null!;
        public SubrowExcelSheet<T> GetSubrowExcelSheet<T>(ClientLanguage? language = null, string? name = null) where T : struct, IExcelSubrow<T> => null!;
        public FileResource? GetFile(string path) => null;
        public T? GetFile<T>(string path) where T : FileResource => null;
        public Task<T> GetFileAsync<T>(string path, CancellationToken cancellationToken) where T : FileResource => throw new FileNotFoundException(path);
        public bool FileExists(string path) => false;
    }

    private sealed class Menu(Plugin plugin) : MainWindow(plugin)
    {
        public bool Covered { get; set; }

        public override bool DrawConditions() => !Covered && base.DrawConditions();

        public override void Draw() => ImGui.Dummy(new Vector2(600, 400));
    }
}
