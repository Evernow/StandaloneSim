using System.Numerics;
using AnoMech.Core.Game.Ai;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// During a self-marking strat's run: which macro is this player's until they have a sign, then what
// that sign does next.
internal sealed class SelfMarkCard : Window
{
    private SelfMarkPrompt? prompt;

    public SelfMarkCard()
        : base("##AnoMechSelfMarkCard",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.AlwaysAutoResize)
    {
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = true;
    }

    public override bool DrawConditions() => (prompt = Current()) != null;

    // A guest runs no strat of its own, and its bots and players go by the host's.
    internal static SelfMarkPrompt? Current()
    {
        var game = Plugin.Game;
        if (!Plugin.Config.ShowSelfMarkCard || game.ActiveScenario is null || game.World.Party.Player is not { } me) return null;
        var shown = (game.ActiveStrat ?? Plugin.Multiplayer?.SeatNamingStrat(null)) is ISelfMarkingStrat { SelfMarks: { } macro }
            ? macro.PromptFor(me, game.World.Party.PlayerRole, game.World.Party.SignOn(me), game.Events.Elapsed)
            : null;
        // Someone spectating has nothing to press.
        return game.Spectating && shown is { Press: not null } ? null : shown;
    }

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + viewport.Size * new Vector2(0.5f, 0.66f), ImGuiCond.FirstUseEver, new Vector2(0.5f, 0.5f));
    }

    public override void Draw()
    {
        if (prompt is not { } shown) return;
        var line = ImGui.GetTextLineHeightWithSpacing();
        var tall = line * 2f;
        if (shown is { Mark: { } mark, Job: { } job })
        {
            SelfMarkArt.SignIcon(mark.Sign, tall, tall);
            ImGui.SameLine(0f, 10f * ImGuiHelpers.GlobalScale);
            ImGui.BeginGroup();
            ImGui.TextUnformatted(job.What);
            DrawHow(job);
            ImGui.EndGroup();
        }
        else if (shown is { Press: { } family })
        {
            if (shown.Debuff is { } debuff) SelfMarkArt.DebuffIcon(debuff.StatusId, tall, tall);
            else SelfMarkArt.SignIcon(family.Marks[0].Sign, tall, tall);
            ImGui.SameLine(0f, 10f * ImGuiHelpers.GlobalScale);
            ImGui.BeginGroup();
            ImGui.TextUnformatted("Mark yourself");
            ImGui.TextDisabled(SelfMarkArt.Macro(family));
            ImGui.EndGroup();
        }
    }

    private static void DrawHow(SelfMarkJob job)
    {
        if (job.How is { } how) ImGui.TextDisabled(job.GivesTo is null ? how : $"{how}, then");
        if (job.GivesTo is not { } next) return;
        var line = ImGui.GetTextLineHeight();
        ImGui.SameLine();
        SelfMarkArt.SignIcon(next, line, line);
        ImGui.SameLine();
        ImGui.TextDisabled("takes it");
    }
}
