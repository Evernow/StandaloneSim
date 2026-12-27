using System;
using System.Linq;
using System.Numerics;
using AnoMech.Offline;
using AnoMech.PlayerPlugins;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// Which of the plugins in the player's normal game the app brings along.
internal sealed class PlayerPluginsWindow : Window
{
    private const string AppName = "BakaStandaloneSim";
    private const string NextStart = $"Changes take effect the next time you open {AppName}.";
    private static readonly (string InternalName, string Name)[] Tested =
        [("Splatoon", "Splatoon"), ("BossMod", "BossMod"), ("BossModReborn", "BossMod Reborn"), ("ChibiChaos", "Chibi Chaos")];

    private readonly PlayerPluginLoader plugins;
    private bool showOthers;
    private string filter = "";

    public PlayerPluginsWindow(PlayerPluginLoader plugins) : base("Your Plugins###AnoMechPlayerPlugins")
    {
        this.plugins = plugins;
        Flags = ImGuiWindowFlags.NoCollapse;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 340), MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
        Size = new Vector2(500, 460);
        SizeCondition = ImGuiCond.FirstUseEver;
        showOthers = plugins.Found.Plugins.Any(p => plugins.IsPicked(p.InternalName) && !PlayerPluginLoader.IsTested(p.InternalName));
    }

    // The lines in Settings.
    public void DrawSetting()
    {
        var on = plugins.On;
        if (ImGui.Checkbox("Use plugins from your normal game", ref on))
        {
            plugins.On = on;
            if (on) IsOpen = true;
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Splatoon, BossMod and others, with your settings for them.\nThe plugins in your normal game are only copied, never changed.");
        if (on)
        {
            ImGui.SameLine();
            if (ImGui.Button("Choose plugins")) IsOpen = true;
        }
        DrawNextStart();
    }

    private void DrawNextStart()
    {
        if (!plugins.ChangesWait) return;
        if (!plugins.CanRestart)
        {
            MultiplayerUi.Wrapped(MultiplayerUi.WarnColor, NextStart);
            return;
        }
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(MultiplayerUi.WarnColor, "Changes need a restart.");
        ImGui.SameLine();
        if (ImGui.Button("Restart now") && plugins.AskForRestart())
            OfflineSession.CloseGame("restarting with the plugins the player picked", explainNextTime: false);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Closes {AppName} and opens it again.");
    }

    public override void Draw()
    {
        OnScreen.Keep();
        if (plugins.Found.Problem is { } problem)
        {
            MultiplayerUi.Wrapped(MultiplayerUi.BadColor, $"Your plugins couldn't be read: {problem}");
            return;
        }
        ImGui.BeginDisabled(!plugins.On);
        ImGui.TextUnformatted("Tested here");
        foreach (var (internalName, name) in Tested)
        {
            if (plugins.Found.Plugins.FirstOrDefault(p => p.InternalName == internalName) is { } plugin) DrawPlugin(plugin);
            else
            {
                var no = false;
                ImGui.BeginDisabled();
                ImGui.Checkbox($"{name}###{internalName}", ref no);
                ImGui.SameLine();
                ImGui.TextUnformatted("not in your normal game");
                ImGui.EndDisabled();
            }
        }
        if (plugins.IsPicked("BossMod") && plugins.IsPicked("BossModReborn"))
            MultiplayerUi.Wrapped(MultiplayerUi.WarnColor, "BossMod and BossMod Reborn draw the same things. Pick one of them.");
        // Turning them all off needs one too.
        ImGui.EndDisabled();
        DrawNextStart();
        ImGui.BeginDisabled(!plugins.On);

        ImGui.Separator();
        ImGui.Checkbox("Show my other plugins", ref showOthers);
        if (showOthers) DrawOthers();
        ImGui.EndDisabled();
    }

    private void DrawOthers()
    {
        DrawWarningSign();
        ImGui.SameLine();
        MultiplayerUi.Wrapped(MultiplayerUi.WarnColor, "Nobody has checked that these work here. They may do nothing, or crash the game.");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##filter", "Search", ref filter, 64);
        var height = MathF.Max(120f * ImGuiHelpers.GlobalScale, ImGui.GetContentRegionAvail().Y);
        if (ImGui.BeginChild("others", new Vector2(0, height)))
            foreach (var plugin in plugins.Found.Plugins)
                if (!PlayerPluginLoader.IsTested(plugin.InternalName) && plugin.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)) DrawPlugin(plugin);
        ImGui.EndChild();
    }

    private void DrawPlugin(FoundPlugin plugin)
    {
        var name = plugin.InternalName;
        var on = plugins.IsPicked(name);
        ImGui.BeginDisabled(plugin.Problem != null && !on);
        if (ImGui.Checkbox($"{plugin.Name}###{name}", ref on)) plugins.Pick(name, on);
        ImGui.EndDisabled();
        if (!PlayerPluginLoader.IsTested(name) && plugin.Problem == null)
        {
            ImGui.SameLine();
            DrawWarningSign();
            if (ImGui.IsItemHovered()) ImGui.SetTooltip("Not checked. It may not work here, or may crash the game.");
        }
        ImGui.SameLine();
        switch (plugin.Problem, plugins.StateOf(name))
        {
            case ({ } problem, _):
                ImGui.TextDisabled(problem);
                break;
            case (_, PlayerPluginState.Failed):
                ImGui.TextColored(MultiplayerUi.BadColor, "didn't start");
                break;
            case (_, PlayerPluginState.NextStart):
                ImGui.TextDisabled(on ? "on from the next start" : "off from the next start");
                break;
            default:
                ImGui.TextDisabled(plugin.Version);
                break;
        }
        if (!on || plugin.SettingsCopied is null) return;
        if (plugin.SettingsLeft != SettingsLeft.None)
        {
            ImGui.Indent();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(MultiplayerUi.WarnColor, "Newer settings in your normal game");
            ImGui.Unindent();
        }
        ImGui.SameLine();
        ImGui.BeginDisabled(plugins.CopiesSettings(name));
        if (ImGui.SmallButton($"{(plugins.CopiesSettings(name) ? "Settings copied at the next start" : "Copy settings again")}###copy-{name}")) plugins.CopySettings(name);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(plugin.SettingsLeft switch
            {
                SettingsLeft.ChangedHereToo => "Some of its settings changed both here and in your normal game. The ones here were kept.",
                SettingsLeft.TooLarge => $"Its new settings are too large to copy each time you open {AppName}.",
                _ => $"What you change in your normal game comes here the next time you open {AppName}.\nWhat you change here stays here.",
            } + "\nA new copy replaces what you changed here.");
    }

    private static void DrawWarningSign()
    {
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.TextColored(MultiplayerUi.WarnColor, FontAwesomeIcon.ExclamationTriangle.ToIconString());
        ImGui.PopFont();
    }
}
