using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Windows;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using Lumina;
using Lumina.Data;
using Lumina.Excel;
using ZoneControl = AnoMech.Core.Native.Implementations.ZoneControl;

namespace AnoMech.Tests;

// The menu and its side panels on a real ImGui screen, drawn by Dalamud's own window code, so a
// click or a key press does what it does in game. Of the menu's contents only the rotation's row, the picked
// start, Start and the run options are there: the rest has icons, which need Dalamud's font service.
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
    private readonly PullReviewWindow replay;
    private readonly FakeGame fake;

    public Plugin Plugin { get; }
    public Game Game { get; }

    public JobId Job { set => fake.BattleCharas.Player.ClassJob = (byte)value; }

    // Where each run so far put the player's rotation.
    public IReadOnlyList<RotationStart?> RotationStarts => fake.UserActions.Starts;
    public bool RotationWindowOpen => menu.RotationWindow.IsOpen;
    // As the offline cover does over the title screen.
    public bool Covered { set => menu.Covered = value; }

    public MenuScreen(bool offlineApp, Configuration? config = null, float height = 1080f)
    {
        ProvideKeys();
        context = ImGui.CreateContext();
        ImGui.SetCurrentContext(context);
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(1920, height);
        io.DeltaTime = FrameSeconds;
        io.BackendFlags |= ImGuiBackendFlags.HasGamepad;
        io.Fonts.AddFontDefault();
        io.Fonts.Build();

        fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), config ?? new Configuration());
        DalamudServices.Install(nameof(Plugin.Game), Game = new Game());
        DalamudServices.Install(nameof(Plugin.Practice), new PracticeLoop(Game));
        DalamudServices.Install(nameof(Plugin.Pulls), new PullHistory(Game));
        DalamudServices.Install(nameof(Plugin.Multiplayer), new MultiplayerManager());
        DalamudServices.Install(nameof(Plugin.LogManager), new LogManager());
        DalamudServices.Install(nameof(Plugin.DataManager), new NoSheets());
        DalamudServices.Install(nameof(Plugin.ClientState), DispatchProxy.Create<IClientState, DalamudServices.NullService>());
        Plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
        menu = offlineApp ? new Menu(Plugin) { CanClose = false } : new Menu(Plugin);
        // The scenario list docks to its left; the party panel goes to the corner.
        menu.Position = new Vector2(900, 0);
        menu.PositionCondition = ImGuiCond.Appearing;
        menu.TitleBarButtons.Clear();
        typeof(Plugin).GetProperty("MainWindow", Any)!.SetValue(Plugin, menu);
        typeof(Plugin).GetProperty("Runs", Any)!.SetValue(Plugin, new RunController(Game, Plugin.Multiplayer));
        Stay = null;

        replay = new PullReviewWindow(Plugin.Pulls, menu);
        hosts = new Window[] { menu, menu.ScenarioPanel, menu.PartyPanel, replay }
            .Select(w => Activator.CreateInstance(HostType, BindingFlags.Instance | BindingFlags.NonPublic, null, [w], null)!).ToArray();
        parameters = Activator.CreateInstance(DrawWindow.GetParameters()[0].ParameterType)!;
        parameters.GetType().GetProperty("Flags")!.SetValue(parameters, Enum.ToObject(HostType.GetNestedType("WindowDrawFlags", Any)!, DrawFlags));
        Frames();
    }

    public void Dispose()
    {
        Stay = null;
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

    private static ZoneControl? Stay { set => typeof(ZoneControl).GetProperty("Current", Any)!.SetValue(null, value); }

    // In the arena of the picked scenario, where Start needs nothing of the game.
    public void EnterArena()
    {
        Game.ZoneIn(Picks!.Scenario.Phase.Zone, SessionMode.Local);
        var stay = (ZoneControl)RuntimeHelpers.GetUninitializedObject(typeof(ZoneControl));
        typeof(ZoneControl).GetProperty(nameof(ZoneControl.IsActive))!.SetValue(stay, true);
        Stay = stay;
        Play(1f);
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

    public void OpenReplay(ReviewedPull pull)
    {
        replay.Show(pull);
        Frames();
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

    // A run that stands by then is the session's.
    public void HostSession() => StartSession(asHost: true);

    // A guest of a host who has `scenario` picked.
    public void JoinSession(IScenario scenario)
    {
        Plugin.Multiplayer.Session.ScenarioIndex = Game.Catalog.Scenarios.ToList().IndexOf(scenario);
        StartSession(asHost: false);
    }

    public void LeaveSession()
    {
        typeof(MultiplayerManager).GetProperty(nameof(MultiplayerManager.SessionCode))!.SetValue(Plugin.Multiplayer, null);
        SetInRun(false);
    }

    private void SetInRun(bool inRun)
    {
        foreach (var field in new[] { "running", "hostScenarioStarted" }) typeof(MultiplayerManager).GetField(field, Any)!.SetValue(Plugin.Multiplayer, inRun);
    }

    private void StartSession(bool asHost)
    {
        void Set(string property, object value) => typeof(MultiplayerManager).GetProperty(property)!.SetValue(Plugin.Multiplayer, value);
        Set(nameof(MultiplayerManager.IsHost), asHost);
        Set(nameof(MultiplayerManager.SessionCode), "K7MPQX");
        SetInRun(Game.ActiveScenario != null);
        Frames();
    }

    // The menu's picks as a start; null when they can't start one.
    public RunScenarioParams? Picks => menu.Picks;

    // What stands in the scenario list, and in the menu itself.
    public IReadOnlyList<ShownText> ScenarioList => ShownText.In(Find("###AnoMechScenarioPanel").DrawList);
    public IReadOnlyList<ShownText> Contents => ShownText.In(OnScreen().DrawList);
    // What stands in the replay window.
    public IReadOnlyList<ShownText> Replay => ShownText.In(Find("###AnoMechPullReview").DrawList);
    // What the dropdown that was clicked offers.
    public IReadOnlyList<ShownText> Dropdown => Shown("##Combo_00") ? ShownText.In(Find("##Combo_00").DrawList) : [];
    public bool MenuSmall => menu.Compact;

    // Two controls ImGui takes for one: a click on the later one does nothing. Found by where the mouse
    // finds each of them, as text on a place that isn't in one piece.
    public IReadOnlyList<string> ControlsTakenForOne()
    {
        const float Step = 6f;
        var texts = Contents;
        var (left, right) = (texts.Min(t => t.Min.X) - Step, texts.Max(t => t.Max.X) + Step);
        var (top, bottom) = (texts.Min(t => t.Min.Y) - Step, texts.Max(t => t.Max.Y) + Step);
        var places = new Dictionary<uint, HashSet<(int X, int Y)>>();
        for (var y = 0; top + y * Step < bottom; y++)
            for (var x = 0; left + x * Step < right; x++)
            {
                ImGui.GetIO().AddMousePosEvent(left + x * Step, top + y * Step);
                Frames(1);
                if (context.HoveredId is var id and not 0) (places.TryGetValue(id, out var at) ? at : places[id] = []).Add((x, y));
            }
        ImGui.GetIO().AddMousePosEvent(-1f, -1f);
        Frames();
        return places.Values.Select(Pieces).Where(pieces => pieces.Count > 1).Select(pieces => string.Join(" + ", pieces.Select(Written))).ToList();

        string Written(List<(int X, int Y)> piece) => texts.FirstOrDefault(t => piece.Any(p =>
            left + p.X * Step is var x && top + p.Y * Step is var y && x >= t.Min.X && x <= t.Max.X && y >= t.Min.Y - 3f && y <= t.Max.Y + 3f))?.Text ?? "?";
    }

    private static List<List<(int X, int Y)>> Pieces(HashSet<(int X, int Y)> places)
    {
        var pieces = new List<List<(int X, int Y)>>();
        while (places.Count > 0)
        {
            var piece = new List<(int X, int Y)>();
            var open = new Queue<(int X, int Y)>([places.First()]);
            while (open.TryDequeue(out var at))
            {
                if (!places.Remove(at)) continue;
                piece.Add(at);
                foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) open.Enqueue((at.X + x, at.Y + y));
            }
            pieces.Add(piece);
        }
        return pieces;
    }

    public void Select(IScenario scenario)
    {
        typeof(MainWindow).GetMethod("SelectScenario", Any)!.Invoke(menu, [scenario, false]);
        Frames();
    }

    // Whether the button behind it is lit.
    public bool IsBlue(ShownText text)
    {
        var behind = ShownText.Behind(OnScreen().DrawList, text);
        return (behind >> 16 & 0xFF) > 1.3f * (behind & 0xFF);
    }

    public void Click(ShownText text) => Click((text.Min + text.Max) / 2f);

    public void ScrollScenarios(float notches)
    {
        var io = ImGui.GetIO();
        var window = Find("###AnoMechScenarioPanel");
        io.AddMousePosEvent(window.Pos.X + window.Size.X / 2f, window.Pos.Y + window.Size.Y / 2f);
        Frames();
        io.AddMouseWheelEvent(0f, notches);
        Frames();
        io.AddMousePosEvent(-1f, -1f);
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

        public override void Draw()
        {
            DockScenarioList();
            ImGui.Dummy(new Vector2(600, 0));
            if (SelectedScenario is { } scenario)
            {
                var job = (JobId)Natives.BattleCharas.LocalPlayer.ClassJob;
                if (CommonStarts.Of(scenario, job) != null && SettingsGrid.Begin("##setup"))
                {
                    DrawRotationRow(scenario, job);
                    SettingsGrid.End();
                }
                DrawPickedStart(Compact);
                var inSession = Plugin.Multiplayer.InSession;
                DrawPrimaryActions(Plugin.Game, inSession, new Vector2(96f, 26f));
                if (!inSession) DrawSoloOption(Plugin.Game);
                DrawRunOptions(Plugin.Game, Plugin.Practice, inSession);
            }
            ImGui.Dummy(new Vector2(600, 400));
        }

        // As MainWindow.Draw does before its contents.
        private void DockScenarioList()
        {
            var bar = ImGui.GetFrameHeight();
            typeof(MainWindow).GetProperty(nameof(ScenarioPanelAnchor), Any)!.SetValue(this, ImGui.GetWindowPos() + new Vector2(0f, bar));
            typeof(MainWindow).GetField("_windowChromeHeight", Any)!.SetValue(this, bar);
        }
    }
}
