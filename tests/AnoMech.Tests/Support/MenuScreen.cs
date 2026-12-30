using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Windows;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using ZoneControl = AnoMech.Core.Native.Implementations.ZoneControl;

namespace AnoMech.Tests;

// A player's game with the plugin's windows on screen (PluginWindows), to click and type in.
internal sealed unsafe class MenuScreen : IDisposable
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const float FrameSeconds = PluginWindows.FrameSeconds;

    private readonly PluginServicesState services = new();
    private readonly PluginWindows windows;
    private readonly PluginWindows.Menu menu;
    private readonly FakeGame fake;

    public Plugin Plugin => windows.Plugin;
    public Game Game { get; }
    public IReadOnlyList<Window> Windows => windows.All;

    public JobId Job { set => fake.BattleCharas.Player.ClassJob = (byte)value; }

    // Where each run so far put the player's rotation.
    public IReadOnlyList<RotationStart?> RotationStarts => fake.UserActions.Starts;
    public bool RotationWindowOpen => menu.RotationWindow.IsOpen;
    // As the offline cover does over the title screen.
    public bool Covered { set => menu.Covered = value; }

    public MenuScreen(bool offlineApp, Configuration? settings = null, float height = 1080f, string feedbackRelay = "")
    {
        fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), settings ?? new Configuration());
        DalamudServices.Install(nameof(Plugin.Game), Game = new Game());
        DalamudServices.Install(nameof(Plugin.Pulls), new PullHistory(Game));
        DalamudServices.Install(nameof(Plugin.Multiplayer), new MultiplayerManager());
        Stay = null;
        windows = new PluginWindows(offlineApp, height, feedbackRelay);
        menu = windows.Main;
        Frames();
    }

    public void Dispose()
    {
        Stay = null;
        windows.Dispose();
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
            windows.Draw();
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
        // On the name: farther right stands a button.
        var bar = OnScreen().TitleBarRect();
        Click(new Vector2(bar.Min.X + 2f * (ImGui.GetStyle().FramePadding.X + ImGui.GetFontSize()), (bar.Min.Y + bar.Max.Y) / 2f), times: 2);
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
        Plugin.PullReviewWindow.Show(pull);
        Frames();
    }

    public void PressEscape()
    {
        PluginWindows.EscapeHeld = true;
        Frames();
        PluginWindows.EscapeHeld = false;
        Frames();
    }

    // With the gamepad driving ImGui, as it takes in game: that lets go of the button it stands on, which
    // Dalamud's close waits for.
    public void PressGamepadClose()
    {
        var io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableGamepad;
        io.AddKeyEvent(ImGuiKey.GamepadFaceRight, true);
        Frames();
        io.AddKeyEvent(ImGuiKey.GamepadFaceRight, false);
        Frames();
        io.ConfigFlags &= ~ImGuiConfigFlags.NavEnableGamepad;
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

    // One run of it, over again, in a session whose host picked that strat.
    public void PlayAsGuestOf(IScenario scenario, int strat)
    {
        JoinSession(scenario);
        Plugin.Multiplayer.Session.SelectedAi = strat;
        Game.ZoneIn(scenario.Phase.Zone, SessionMode.Peer);
        Play(1f);
        string? refusal = null;
        Game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider(), null, 0, 1), why => refusal = why);
        Play(0.5f);
        Assert.That(refusal, Is.Null);
        Assert.That(Game.ActiveScenario, Is.EqualTo(scenario));
        Game.Reset();
        Play(0.1f);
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
    // What stands in the feedback window, without the box to write in; nothing when it's closed.
    public IReadOnlyList<ShownText> Feedback => Shown("###AnoMechFeedback") ? ShownText.In(Find("###AnoMechFeedback").DrawList) : [];

    // The file a click last asked the PC's file manager for.
    public string? ShownFile => windows.ShownFile;
    // What a click last put on the clipboard.
    public string Copied => ImGui.GetClipboardText();

    // Into the box, as typed.
    public void WriteFeedback(string words)
    {
        var above = Feedback.Single(t => t.Text.EndsWith('?'));
        Click(new Vector2(above.Min.X + 40f, above.Max.Y + 40f));
        foreach (var letter in words)
        {
            ImGui.GetIO().AddInputCharacter(letter);
            Frames(1);
        }
        Frames();
    }

    // What the dropdown that was clicked offers.
    public IReadOnlyList<ShownText> Dropdown => Shown("##Combo_00") ? ShownText.In(Find("##Combo_00").DrawList) : [];
    public IReadOnlyList<ShownText> Settings => ShownText.In(Find("###AnoMechConfig").DrawList);
    public bool MenuSmall => menu.Compact;
    // The title bar's icon for the feedback form, there while the word isn't.
    public bool FeedbackIcon => menu.TitleBarButtons.Any(button => button.Icon == FontAwesomeIcon.CommentDots);
    public bool InTitleBar(ShownText text) => OnScreen().TitleBarRect() is var bar && text.Min.Y >= bar.Min.Y - 1f && text.Max.Y <= bar.Max.Y + 1f;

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
                if (ImGui.GetCurrentContext().HoveredId is var id and not 0) (places.TryGetValue(id, out var at) ? at : places[id] = []).Add((x, y));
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

    // As picked in Setup.
    public void Select(IScenario scenario, int strat)
    {
        Select(scenario);
        if (scenario.AiStrats.Count > 0) Field("_selectedStratGroup").SetValue(menu, scenario.AiStrats[strat].Group);
        Field("_selectedStrat").SetValue(menu, strat);
        Frames();
        Assert.That(menu.Selection?.Strat, Is.EqualTo(strat), "the picked strat");
    }

    public void Solo(bool on) => Field("_soloMode").SetValue(menu, on);
    public void Spectate(bool on) => Field("_spectate").SetValue(menu, on);

    private static FieldInfo Field(string name) => typeof(MainWindow).GetField(name, Any)!;

    // Everything there is to open, with the scenario's settings unfolded.
    public void OpenEverything()
    {
        foreach (var window in windows.All) window.IsOpen = true;
        menu.ScenarioPanel.Open();
        menu.PartyPanel.RequestOpen();
        if (Plugin.Pulls.Latest is { } pull) Plugin.PullReviewWindow.Show(pull);
        var main = Find(menu.WindowName);
        ImGui.SetInt(new ImGuiStoragePtr(&main.Handle->StateStorage), ImGuiP.GetID(main, "###scenario-config-v3"), 1);
        Frames();
    }

    public bool IsShown<T>() where T : Window => windows.IsShown(windows.All.OfType<T>().Single());

    // The mouse over every place of every window, for what only a tooltip draws.
    public void HoverEverywhere(float step)
    {
        foreach (var window in windows.All)
            foreach (var at in PlacesIn(window, step))
            {
                ImGui.GetIO().AddMousePosEvent(at.X, at.Y);
                Frames(1);
            }
        ImGui.GetIO().AddMousePosEvent(-1f, -1f);
        Frames();
    }

    // Every control of the menu, its lists, the rotation window and the replay, found where the mouse finds it and
    // clicked once; a dropdown is left on its last line. putBack: the menu as it was, before each next one. How many
    // there were. Not Settings: it opens folders and web pages.
    public int ClickEverything(float step, Action putBack)
    {
        var clicked = new HashSet<uint>();
        for (var (pass, before) = (0, -1); pass < 5 && clicked.Count > before; pass++)
        {
            before = clicked.Count;
            foreach (var window in new Window[] { menu, menu.ScenarioPanel, menu.PartyPanel, menu.RotationWindow, Plugin.PullReviewWindow })
                foreach (var at in PlacesIn(window, step))
                {
                    // They could lie over it.
                    foreach (var over in windows.All.Where(w => w is ConfigWindow or PlayerPluginsWindow or FeedbackWindow)) over.IsOpen = false;
                    ImGui.GetIO().AddMousePosEvent(at.X, at.Y);
                    Frames(1);
                    if (!Under(window) || ImGui.GetCurrentContext().HoveredId is not (var id and not 0) || !clicked.Add(id)) continue;
                    Click(at);
                    if (Dropdown is [.., var last]) Click(last);
                    if (ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopup)) Click(new Vector2(1f, 1f));
                    putBack();
                }
        }
        return clicked.Count;
    }

    // Whether the mouse is on that window and no other.
    private static bool Under(Window window)
        => ImGui.GetCurrentContext().HoveredWindow is { IsNull: false } hovered && hovered.RootWindow.ID == Find(window.WindowName).ID;

    private static IEnumerable<Vector2> PlacesIn(Window window, float step)
    {
        for (var y = step / 2f; Shown(window.WindowName) && y < Find(window.WindowName).Size.Y; y += step)
            for (var x = step / 2f; Shown(window.WindowName) && x < Find(window.WindowName).Size.X; x += step)
                yield return Find(window.WindowName).Pos + new Vector2(x, y);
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
}
