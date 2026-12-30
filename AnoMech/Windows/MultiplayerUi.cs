using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Scenarios;
using AnoMech.Multiplayer;
using AnoMech.Network;
using AnoMech.Offline;
using AnoMech.Scenarios;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Utility;

namespace AnoMech.Windows;

// The multiplayer parts of the main window: the setup screen it switches to, the session strip
// under the scenario header, and the session's Start button and scenario settings.
internal sealed class MultiplayerUi
{
    internal static readonly Vector4 GoodColor = new(0.4f, 0.9f, 0.4f, 1f);
    internal static readonly Vector4 WarnColor = new(1f, 0.7f, 0.3f, 1f);
    internal static readonly Vector4 BadColor = new(1f, 0.4f, 0.4f, 1f);
    internal static readonly Vector4 MutedColor = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 CodeColor = new(1f, 0.85f, 0.3f, 1f);
    // Hidden until EmbeddedRelay is backed by a real server.
    private static bool ShowEmbeddedServer => false;
    internal const string LockedWhileRunning = "Locked while the fight is running -- changes apply to the next start.";

    private static readonly Vector4 HintColor = new(0.75f, 0.75f, 0.75f, 1f);

    private enum Attempt { None, Join, Host }

    private readonly Plugin plugin;
    private readonly MultiplayerManager mp;
    private string joinCode = "";
    private string? embeddedError;
    // Shown until the code is edited.
    private (string Typed, string Message)? codeError;
    // Connection errors and session-end reasons go under whichever of Join or Host was used last.
    private Attempt lastAttempt;
    private Attempt blockedByServer;
    private string? partyOpenedFor;
    private string nameText = "";
    private bool nameBoxActive;

    internal MultiplayerUi(Plugin plugin)
    {
        this.plugin = plugin;
        mp = Plugin.Multiplayer;
    }

    // ObjectTable.LocalPlayer is main-thread-only, so it's read while drawing, never from a send.
    private static string? CharacterName() => Plugin.ObjectTable.LocalPlayer?.Name.TextValue;

    private OfflineSession? OfflineWorld => plugin.Offline is { Phase: OfflinePhase.InWorld, Loadout: not null } offline ? offline : null;

    private string ChosenName(OfflineSession? offline)
        => PlayerNameInput.Effective(Plugin.Config.MultiplayerName, offline?.Loadout!.Name ?? CharacterName(), mp.DisplayName, offline != null);

    private void UseChosenName() => mp.DisplayName = ChosenName(OfflineWorld);

    // ---- Setup screen ---------------------------------------------------------------------

    internal void DrawSetupScreen(Action back)
    {
        var scale = ImGuiHelpers.GlobalScale;
        if (ImGui.Button("‹ Back")) back();
        ImGui.SameLine();
        ImGui.TextUnformatted("Multiplayer");
        ImGui.Separator();

        if (ShowEmbeddedServer)
        {
            if (ImGui.Button("Run embedded server"))
            {
                UseChosenName();
                embeddedError = mp.HostEmbeddedSession(Plugin.Config.EmbeddedRelayPort);
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Run the server on this PC and host a session on it.");
            if (embeddedError != null) ImGui.TextColored(BadColor, embeddedError);

            ImGui.Spacing();
            ImGui.Separator();
        }
        var server = ReadServer();
        var buttonWidth = MathF.Max(80f * scale,
            MathF.Max(ImGui.CalcTextSize("Host").X, ImGui.CalcTextSize("Join").X) + ImGui.GetStyle().FramePadding.X * 2);

        DrawName(scale);
        ImGui.Spacing();
        ImGui.Separator();
        DrawJoin(server, buttonWidth, scale);
        ImGui.Spacing();
        ImGui.Separator();
        DrawHost(server, buttonWidth);
        ImGui.Spacing();
        ImGui.Separator();
        DrawServer(server);
    }

    // Holds the name in use as real text, since a hint reads as disabled. Saved on every keystroke:
    // ImGui reports no deactivation for a box that stops being drawn (Back, window closed).
    // Cleared, it goes back to the character's once the box is left; offline, to the default name.
    private void DrawName(float scale)
    {
        var config = Plugin.Config;
        var offline = OfflineWorld;
        var character = CharacterName();
        if (!nameBoxActive) nameText = ChosenName(offline);
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Your name");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(180f * scale);
        PushFieldStyle();
        var hint = offline != null ? OfflineLoadouts.DefaultName : character ?? "";
        var maxBytes = offline != null ? OfflineLoadouts.MaxNameLength : PlayerNameInput.MaxBytes;
        if (ImGui.InputTextWithHint("##playername", hint, ref nameText, maxBytes))
        {
            if (offline != null) offline.Rename(nameText);
            else
            {
                config.MultiplayerName = PlayerNameInput.ToSave(nameText, character);
                config.Save();
            }
        }
        nameBoxActive = ImGui.IsItemActive();
        PopFieldStyle();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(offline != null
                ? "Your character's name, over your head and for the others."
                : "What the others see. Clear it to use your character's name.");
    }

    // ImGui draws a hint in TextDisabled, which makes an empty box look disabled.
    private static void PushFieldStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.TextDisabled, HintColor);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f);
    }

    private static void PopFieldStyle()
    {
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();
    }

    // Never disabled, and Join works as soon as anything is typed: a box and button that only
    // wake up on a valid code read as switched off. What's wrong shows under them on press.
    private void DrawJoin(ServerView server, float buttonWidth, float scale)
    {
        ImGui.TextUnformatted("Join a session");
        ImGui.TextDisabled("Type the code the host sent you.");
        ImGui.SetNextItemWidth(130f * scale);
        PushFieldStyle();
        var enter = ImGui.InputTextWithHint("##joincode", "6-character code", ref joinCode, 128,
            ImGuiInputTextFlags.CharsUppercase | ImGuiInputTextFlags.EnterReturnsTrue);
        var tidy = ImGui.IsItemDeactivatedAfterEdit();
        PopFieldStyle();
        if (tidy && SessionCodeInput.Read(joinCode).Code is { } code) joinCode = code;

        ImGui.SameLine();
        var canPress = SessionCodeInput.CanPressJoin(joinCode);
        ImGui.BeginDisabled(!canPress);
        var join = ImGui.Button("Join", new Vector2(buttonWidth, 0));
        ImGui.EndDisabled();
        if (!canPress && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(SessionCodeInput.Empty);
        if (join || enter) PressJoin(server);

        if (blockedByServer == Attempt.Join && server.Problem is { } serverProblem) Wrapped(BadColor, serverProblem);
        else if (codeError is { } shown && shown.Typed == joinCode) Wrapped(BadColor, shown.Message);
        else if (lastAttempt != Attempt.Host) DrawLastOutcome();
    }

    private void PressJoin(ServerView server)
    {
        lastAttempt = Attempt.Join;
        blockedByServer = Attempt.None;
        if (SessionCodeInput.Read(joinCode).Code is { } tidied) joinCode = tidied;
        var group = server.Group;
        // The server has listed every member of its group, so a code naming none of them is mistyped.
        var press = SessionCodeInput.OnJoin(joinCode, server.Problem == null,
            code => group is null || !RelayGroups.Confirmed || group.Member(RelayWire.CodeServer(code)) is not null);
        codeError = press.Problem is { } problem ? (joinCode, problem) : null;
        if (press.BlockedByServer) blockedByServer = Attempt.Join;
        if (press.Code is not { } joining) return;
        UseChosenName();
        embeddedError = null;
        mp.JoinSession(RelayGroups.JoinUrl(group, joining, server.Url), joining);
    }

    private void DrawHost(ServerView server, float buttonWidth)
    {
        ImGui.TextUnformatted("Host a session");
        ImGui.TextDisabled("You get a code to send to the others.");
        if (ImGui.Button("Host", new Vector2(buttonWidth, 0))) PressHost(server);

        if (blockedByServer == Attempt.Host && server.Problem is { } serverProblem) Wrapped(BadColor, serverProblem);
        else if (lastAttempt == Attempt.Host) DrawLastOutcome();
    }

    private void PressHost(ServerView server)
    {
        lastAttempt = Attempt.Host;
        codeError = null;
        blockedByServer = server.Problem != null ? Attempt.Host : Attempt.None;
        if (server.Problem != null) return;
        UseChosenName();
        embeddedError = null;
        var group = server.Group;
        mp.HostSession(group is null
            ? [server.Url]
            : RelayGroups.HostOrder(group, Plugin.Config.HostRelayUrl, RelayPings.Of).Select(m => RelayGroups.DialUrl(group, m, server.Url)).ToList());
    }

    // How the last Host or Join ended: it failed to connect, or the session it made ended.
    private void DrawLastOutcome()
    {
        if (mp.ConnectionError is { } err) Wrapped(BadColor, $"Connection failed: {err}");
        else if (mp.SessionEndReason is { } endReason) Wrapped(WarnColor, endReason);
    }

    // Wraps at the window's width, so a long message doesn't widen the auto-sized window.
    internal static void Wrapped(Vector4 color, string text)
    {
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(color, text);
        ImGui.PopTextWrapPos();
    }

    internal const string RelayReadmeUrl = "https://github.com/anomek/AnoMech/blob/master/AnoMech.Relay.Host/README.md";
    private static readonly Vector4 LinkColor = new(0.45f, 0.7f, 1f, 1f);

    internal static void DrawLink(string label, string url) => DrawLink(label, url, () => Util.OpenLink(url));

    internal static void DrawLink(string label, string tooltip, Action open)
    {
        ImGui.TextColored(LinkColor, label);
        if (!ImGui.IsItemHovered()) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, ImGui.GetColorU32(LinkColor));
        ImGui.SetTooltip(tooltip);
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) open();
    }

    // The server Host and Join use, as picked in Settings, and why it can't be used yet.
    private readonly record struct ServerView(string Url, bool Valid, RelayServerStatus.Reachability State, RelayGroupInfo? Group, string? Problem);

    private static ServerView ReadServer()
    {
        var config = Plugin.Config;
        var url = config.ActiveRelayUrl();
        var valid = IsPlausibleRelayUrl(url);
        var (state, needsPassword) = valid ? RelayServerStatus.Of(url) : default;
        var group = valid ? RelayGroups.Current : null;
        if (group is not null) RelayPings.Measure(url, group);
        var problem = !valid ? "Enter your server's address in Settings first."
            : needsPassword && config.TokenForRelay(url).Length == 0 ? "This server needs a password. Enter it in Settings."
            : null;
        return new ServerView(url, valid, state, group, problem);
    }

    // Last and quiet: most players never change it.
    private void DrawServer(ServerView server)
    {
        var config = Plugin.Config;
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled("Server");
        ImGui.SameLine();
        var detailX = ImGui.GetCursorPosX();
        if (server.Valid)
        {
            ImGui.TextDisabled(config.UseCustomRelay ? server.Url : "Default server");
            ImGui.SameLine();
            DrawServerStatus(server.State);
        }
        else ImGui.TextColored(WarnColor, "No address set");
        ImGui.SameLine();
        if (ImGui.Button("Change...")) plugin.OpenSettings();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Choose the server in Settings.");
        ImGui.SetCursorPosX(detailX);
        if (server.Group is not null) DrawHostTarget(server.Group);
        else ImGui.TextDisabled(config.UseCustomRelay ? "Custom server" : DefaultRelay.Location);
        if (server.Valid && server.Problem is { } problem) Wrapped(WarnColor, problem);
    }

    // Where a session hosted now would run.
    private void DrawHostTarget(RelayGroupInfo group)
    {
        var chosen = Plugin.Config.HostRelayUrl;
        var target = RelayGroups.HostOrder(group, chosen, RelayPings.Of)[0];
        ImGui.TextDisabled(RelayGroups.SameServer(target.Url, chosen) ? $"{target.Location}{PingSuffix(target.Url)} (picked in Settings)"
            : RelayPings.Of(target.Url) is not null ? $"Closest: {target.Location}{PingSuffix(target.Url)}"
            : RelayPings.Measuring ? "Finding the closest server..."
            : target.Location);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Sessions you host run on this server. Players who join are connected to it automatically.\n" +
                             "Pick a different server in Settings.");
    }

    internal static string PingSuffix(string url) => RelayPings.Of(url) is { } ms ? $" · {ms:F0} ms" : "";

    internal static void DrawServerStatus(RelayServerStatus.Reachability state)
    {
        switch (state)
        {
            case RelayServerStatus.Reachability.Online:
                ImGui.TextColored(GoodColor, "● Online");
                break;
            case RelayServerStatus.Reachability.Unreachable:
                ImGui.TextColored(BadColor, "● Can't reach");
                if (ImGui.IsItemHovered()) ImGui.SetTooltip("No answer from this server. Check the address, or try again later.");
                break;
            default:
                ImGui.TextColored(MutedColor, "● Checking...");
                break;
        }
    }

    // Fails fast on a blank/garbled field, not reachability. A bare "host:port" parses as an
    // absolute URI on its own (scheme "host"), so "://" is checked first.
    internal static bool IsPlausibleRelayUrl(string url)
    {
        var trimmed = url.Trim();
        if (trimmed.Length == 0) return false;
        if (trimmed.Contains("://", StringComparison.Ordinal))
            return Uri.TryCreate(trimmed, UriKind.Absolute, out var explicitUri)
                && explicitUri.Scheme is "ws" or "wss" or "http" or "https";
        return Uri.TryCreate($"ws://{trimmed}", UriKind.Absolute, out var probe) && !string.IsNullOrEmpty(probe.Host);
    }

    // ---- Session strip --------------------------------------------------------------------

    internal void DrawSessionStrip(PartyPanelWindow partyPanel)
    {
        ImGui.AlignTextToFramePadding();
        DrawConnectionDot();
        ImGui.SameLine();

        var joining = !mp.IsHost && !mp.EverHeardFromHost;
        if (mp.IsHostConnecting || joining)
        {
            ImGui.TextUnformatted(mp.IsHostConnecting ? "Starting session..." : $"Joining {mp.SessionCode}: {JoinProgress()}");
            ImGui.SameLine();
            if (StripButton("Cancel")) LeaveSession();
            return;
        }

        // Once per session, for whoever still has to take a seat there, even if they hid it last time.
        if (mp.MyClaimedRole == null && partyOpenedFor != mp.SessionCode)
        {
            partyOpenedFor = mp.SessionCode;
            partyPanel.RequestOpen();
        }

        if (mp.IsHost)
        {
            ImGui.TextUnformatted("Hosting");
            ImGui.SameLine();
            ImGui.TextColored(CodeColor, mp.SessionCode);
            ImGui.SameLine();
            if (StripButton("Copy code")) ImGui.SetClipboardText(mp.SessionCode);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(Plugin.Config.UseCustomRelay
                    ? "Copy the session code. Others join with it and your server's address."
                    : "Copy the session code. Anyone on the default server can join with it.");
        }
        else
        {
            ImGui.TextUnformatted($"Joined {mp.SessionCode} · host {mp.Session.NameOf(mp.Session.HostId)}");
        }

        ImGui.SameLine();
        if (StripButton($"Party {mp.Session.Names.Count}/8###partyToggle")) partyPanel.ToggleRequested();

        // The session's own: the client's can't begin one without a party, and in the game goes to the server.
        if (mp.InnReadyCheckOffered)
        {
            ImGui.SameLine();
            ImGui.BeginDisabled(mp.InnReadyCheck != null);
            if (StripButton("Ready check")) mp.BeginInnReadyCheck();
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Ask everyone seated whether they're ready.");
        }

        if (mp.Embedded.IsRunning)
        {
            ImGui.SameLine();
            ImGui.TextColored(GoodColor, $"Server :{mp.Embedded.Port}");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Running the server on this PC (port {mp.Embedded.Port}). It stops when you leave.");
        }

        ImGui.SameLine();
        MainWindow.PushSemanticColors(MainWindow.StopColor);
        if (StripButton("Disconnect###leave-session")) LeaveSession();
        MainWindow.PopSemanticColors();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(mp.IsHost
                ? "End the session for everyone and go back to solo play."
                : "Leave the session and go back to solo play. Mid-fight this ends the run for everyone.");
    }

    // Where the join is, and how long until it gives up.
    private string JoinProgress()
    {
        var step = mp.IsReconnecting ? "can't reach the server, retrying"
            : mp.IsWaitingForHost ? "waiting for the host to answer"
            : "connecting to the server";
        return $"{step}... ({mp.JoinElapsedSeconds:F0}/{MultiplayerManager.JoinDeadlineSeconds:F0}s)";
    }

    // One fixed height for every strip button, whatever styling each pushes.
    private static bool StripButton(string label) =>
        ImGui.Button(label, new Vector2(0f, ImGui.GetFrameHeight()));

    private void DrawConnectionDot()
    {
        Vector4 color;
        string tooltip;
        if (mp.IsConnected)
        {
            color = mp.IsEncrypted ? GoodColor : WarnColor;
            tooltip = (RelayGroups.LocationOf(mp.RelayUrl) is { } location ? $"Connected to the server in {location}" : "Connected to the server")
                      + (mp.IsEncrypted ? " (encrypted)."
                         : mp.FellBackToUnencrypted ? " -- NOT encrypted, this server doesn't support wss://."
                         : " -- NOT encrypted.");
            if (!mp.SupportsCompression) tooltip += "\nThis server doesn't support compression.";
        }
        else if (mp.IsReconnecting)
        {
            color = WarnColor;
            tooltip = $"Reconnecting to the server... (attempt {mp.ReconnectAttempt})";
        }
        else if (mp.IsHostConnecting || (!mp.IsHost && !mp.EverHeardFromHost))
        {
            color = MutedColor;
            tooltip = "Connecting...";
        }
        else
        {
            color = BadColor;
            tooltip = "Not connected to the server.";
        }
        if (!mp.IsConnected && mp.ConnectionError is { } err) tooltip += $"\nLast error: {err}";

        ImGui.TextColored(color, "●");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);
    }

    internal void LeaveSession()
    {
        mp.LeaveSession();
        // Leave() assumes a zone was entered.
        if (Plugin.Game.World.Map.IsInInstance) Plugin.Game.Leave();
    }

    // ---- Start ----------------------------------------------------------------------------

    internal void DrawStartButton(Vector2 size, ScenarioSelection? selection)
    {
        if (!mp.IsHost)
        {
            ImGui.BeginDisabled();
            ImGui.Button("Waiting for host###start", size);
            ImGui.EndDisabled();
            return;
        }

        var blocked = StartBlockedReason(selection);
        ImGui.BeginDisabled(blocked != null);
        MainWindow.PushSemanticColors(MainWindow.StartColor);
        if (ImGui.Button($"{(mp.StartWaitingOn != null || mp.IsStartCheckPending ? "Waiting to start..." : "Start")}###start", size))
            mp.StartScenario(selection);
        MainWindow.PopSemanticColors();
        ImGui.EndDisabled();
        if (blocked != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(blocked);
    }

    // Warnings and errors, between the session strip and Start.
    internal void DrawSessionMessages(ScenarioSelection? selection)
    {
        if (mp.IsHostConnecting) return;
        if (!mp.IsHost && !mp.EverHeardFromHost)
        {
            if (mp.ConnectionError is { } joinError) ImGui.TextColored(WarnColor, $"Last attempt: {joinError}");
            return;
        }

        if (!mp.IsConnected)
        {
            ImGui.TextColored(mp.IsReconnecting ? WarnColor : BadColor, mp.IsReconnecting
                ? $"⚠ Reconnecting to the server... (attempt {mp.ReconnectAttempt})"
                : "⚠ Not connected to the server.");
            if (mp.ConnectionError is { } err) ImGui.TextColored(BadColor, $"Last error: {err}");
        }

        // Shown with both checksums rather than as a silently rejected Claim.
        if (!mp.IsHost && mp.IsVersionMismatched(mp.Session.HostId))
        {
            var hostBuild = mp.Session.Builds.GetValueOrDefault(mp.Session.HostId);
            ImGui.TextColored(WarnColor, "⚠ Different AnoMech build than the host -- update before taking a seat.");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Yours: {PluginBuildInfo.Version} ({PluginBuildInfo.ShortChecksum})\nHost: {hostBuild?.Version ?? "?"} ({hostBuild?.ShortChecksum ?? "?"})");
        }

        if (mp.IsHost)
        {
            if (mp.Session.Names.Count <= 1 && !mp.Session.Started)
                ImGui.TextDisabled($"Send the code {mp.SessionCode} to the others so they can join.");
            if (mp.IsStartCheckPending)
                ImGui.TextColored(CodeColor, "Checking everyone's ready...");
            else if (mp.StartWaitingOn is { } waitingOn)
                ImGui.TextColored(CodeColor, $"Waiting for {waitingOn} to settle...");
            else if (mp.StartCheckFailureReason is { } startFail)
                ImGui.TextColored(BadColor, startFail);
            else if (mp.IsConnected && StartBlockedReason(selection) is { } blocked && !mp.Session.Started)
                ImGui.TextColored(WarnColor, $"⚠ {blocked}");
            else if (OwnStartRefusal() is { } own)
                ImGui.TextColored(WarnColor, own);
            else if (mp.RunEndReason is { } runEnd)
                ImGui.TextColored(WarnColor, $"Last run ended: {runEnd}");
        }
        else if (mp.IsConnected && !mp.Session.Started && mp.MyClaimedRole == null && !mp.IsVersionMismatched(mp.Session.HostId))
        {
            ImGui.TextColored(WarnColor, "⚠ Take a seat in the Party panel to play.");
        }
        else if (OwnStartRefusal() is { } own)
        {
            ImGui.TextColored(WarnColor, own);
        }
        else if (mp.RunEndReason is { } runEnd)
        {
            ImGui.TextColored(WarnColor, $"Last run ended: {runEnd}");
        }
    }

    // What keeps this client out of a run, shown before anyone presses Start; a settle passes by itself.
    private string? OwnStartRefusal()
        => mp.IsConnected && !mp.Session.Started && !mp.StartEndsOwnPose && ZoneControl.StartBlockedReason(out var settling) is { } blocked && settling == null
            ? $"⚠ You can't start a run yet: {blocked}."
            : null;

    internal string? StartBlockedReason(ScenarioSelection? selection)
    {
        if (!mp.IsConnected) return "Not connected to the server.";
        if (selection is not { Scenario: { SupportsMultiplayer: true } scenario })
            return "Select a multiplayer-supported scenario.";
        if (selection.Strat is null) return "No strat available for the selected scenario/region.";
        var conflicts = scenario.SettingsConflicts;
        if (conflicts.Count > 0)
            return $"The fight can't produce these settings together:\n{string.Join("\n", conflicts)}";
        if (mp.Session.ClaimedBy.Values.Any(mp.IsVersionMismatched))
            return "A player is on a different plugin build -- everyone needs to match.";
        if (mp.MyClaimedRole == null) return "Take a seat in the Party panel first.";
        // A connected person without a seat would be left behind at Start.
        var seated = mp.Session.ClaimedBy.Values.ToHashSet();
        if (mp.Session.Names.Keys.FirstOrDefault(id => !seated.Contains(id)) is var unseated && unseated != Guid.Empty)
            return $"{mp.Session.NameOf(unseated)} hasn't taken a seat.";
        return null;
    }

    // ---- Scenario settings ----------------------------------------------------------------

    // The host edits the scenario as in solo play; everyone else sees what the host forced.
    // Speed is deliberately absent: a session always runs at 1x.
    internal void DrawScenarioSettings(IScenario scenario)
    {
        if (!mp.IsHost)
        {
            var lines = mp.Session.ScenarioSettings;
            ImGui.TextDisabled(lines.Count == 0 ? "Set by the host -- everything random." : "Set by the host:");
            foreach (var line in lines) ImGui.BulletText(line);
            return;
        }
        if (!scenario.SupportsMultiplayer)
        {
            ImGui.TextDisabled("This scenario doesn't support multiplayer.");
            return;
        }
        ImGui.BeginGroup();
        ImGui.BeginDisabled(mp.Session.Started);
        RollsPanel.Draw(scenario);
        ImGui.EndDisabled();
        ImGui.EndGroup();
        if (mp.Session.Started && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(LockedWhileRunning);
        DrawAssignMechanicsButton(scenario, mp.Session.Started, LockedWhileRunning);
        scenario.DrawMultiplayerSettings();
    }

    private const string MechanicsPopupId = "Mechanics###AnoMechAssignMechanics";

    // The mechanic a given player carries (a number, an Accretion, a tether) is a different
    // question from the fight-wide rolls, so it gets its own dialog.
    private static void DrawAssignMechanicsButton(IScenario scenario, bool locked, string lockedReason)
    {
        if (!scenario.HasPerPlayerSettings) return;
        ImGui.BeginDisabled(locked);
        if (ImGui.Button("Assign specific mechanics to players")) ImGui.OpenPopup(MechanicsPopupId);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(locked
                ? lockedReason
                : $"Choose which mechanic each player gets in {scenario.Name}. Anyone left on Auto gets the fight's own roll.");

        if (!ImGui.BeginPopup(MechanicsPopupId)) return;
        ImGui.TextUnformatted($"{scenario.Name}: mechanics per player");
        ImGui.TextDisabled(PerRole.SeatsActive
            ? "Pick a seat, then what that player gets. Anyone left on Auto gets the fight's own roll."
            : "Yours only. Anything left on Auto gets the fight's own roll.");
        ImGui.Separator();
        scenario.DrawPerPlayerSettings();
        ImGui.Separator();
        if (ImGui.Button("Done")) ImGui.CloseCurrentPopup();
        ImGui.EndPopup();
    }
}
