using System.Numerics;
using AnoMech.Multiplayer;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// While a multiplayer start holds this client's input (offline mode): how long for, and the player's
// way out of it.
internal sealed class StartHoldNotice : Window
{
    private readonly MultiplayerManager mp;

    public StartHoldNotice(MultiplayerManager mp)
        : base("##AnoMechStartHold",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.mp = mp;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = true;
    }

    public override bool DrawConditions() => mp.StartHoldLeft != null;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X * 0.5f, viewport.Size.Y * 0.22f), ImGuiCond.Always, new Vector2(0.5f, 0.5f));
    }

    public override void Draw()
    {
        if (mp.StartHoldLeft is not { } left) return;
        ImGui.TextUnformatted($"Starting -- holding your controls ({left:F1}s)");
        ImGui.SameLine();
        if (ImGui.SmallButton("Let me move")) mp.ReleaseStartHold();
    }
}
