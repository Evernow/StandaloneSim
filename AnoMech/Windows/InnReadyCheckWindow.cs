using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The session's ready check in the inn: each seat's answer as it comes in, this player's own answer
// while it's awaited, then the result for a few seconds.
internal sealed class InnReadyCheckWindow : Window
{
    private readonly MultiplayerManager mp;

    public InnReadyCheckWindow(MultiplayerManager mp)
        : base("##AnoMechInnReadyCheck",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.mp = mp;
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = true;
    }

    public override bool DrawConditions() => mp.InnReadyCheck != null;

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X * 0.5f, viewport.Size.Y * 0.3f), ImGuiCond.Appearing, new Vector2(0.5f, 0f));
    }

    public override void Draw()
    {
        if (mp.InnReadyCheck is not { } check) return;
        ImGui.TextUnformatted($"Ready check by {Name(check.Starter)}");
        if (ImGui.BeginTable("##ready", 3, ImGuiTableFlags.SizingFixedFit))
        {
            foreach (var (seat, ready) in check.Seats.OrderBy(s => SettingsGrid.SeatIndex(s.Seat)))
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(SettingsGrid.RoleLabel(seat));
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(Name(seat));
                ImGui.TableNextColumn();
                if (ready is not { } answer) ImGui.TextColored(MultiplayerUi.MutedColor, "...");
                else ImGui.TextColored(answer ? MultiplayerUi.GoodColor : MultiplayerUi.BadColor, answer ? "Ready" : "Not ready");
            }
            ImGui.EndTable();
        }
        if (check.AsksYou)
        {
            if (ImGui.Button("Ready")) mp.AnswerInnReadyCheck(true);
            ImGui.SameLine();
            if (ImGui.Button("Not ready")) mp.AnswerInnReadyCheck(false);
        }
        else if (check.Done)
        {
            var ready = check.Seats.Count(s => s.Ready == true);
            ImGui.TextUnformatted(ready == check.Seats.Count ? "Everyone is ready." : $"Ready: {ready}/{check.Seats.Count}");
        }
    }

    private string Name(PartyRole seat) =>
        mp.Session.ClaimedBy.TryGetValue(seat, out var peerId) ? mp.Session.NameOf(peerId) : "bot";
}
