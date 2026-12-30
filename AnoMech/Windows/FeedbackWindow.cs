using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using AnoMech.Core;
using AnoMech.Feedback;
using AnoMech.Multiplayer;
using AnoMech.Network;
using AnoMech.Offline;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// Where a player writes what's wrong or what they'd like, and sees it off.
internal sealed class FeedbackWindow : Window, IDisposable
{
    private const float Width = 440f;
    private const float TextHeight = 130f;

    private const string WhatTheLogsHold = "Logs are notes the sim keeps of what happened, and they help us find the problem. They contain character names, "
                                           + "yours and those of the people you played with, and party chat from multiplayer, including what others wrote.";
    private const string AppLogsAlsoHold = " They also name the plugins you use here.";
    private const string AlwaysSent = "What kind of PC you have, your version of the sim and what you last played are always sent.";

    private const string IssuesUrl = "https://github.com/Evernow/StandaloneSim/issues";
    private const string Email = "danielsuarez369@protonmail.com";
    private const string DiscordName = "Evernow";
    private const string ReadByEveryone = "(everyone can read what you post there)";

    private readonly FeedbackSender sender;
    private readonly Func<PlayerFeedback> gather;
    // The app's own logs go along whole; of the normal game's, only our lines.
    internal bool InOfflineApp { get; init; } = OfflineApp.Active;
    internal Action<string> ShowFile { get; init; } = HostSystem.ShowFile;
    private bool issue = true;
    private bool withLogs = true;
    private int logSpan;
    private string words = "";

    private static readonly (string Label, TimeSpan Span)[] LogSpans =
    [
        ("the past hour", TimeSpan.FromHours(1)),
        ("the past 3 hours", TimeSpan.FromHours(3)),
        ("the past 6 hours", TimeSpan.FromHours(6)),
        ("the past 12 hours", TimeSpan.FromHours(12)),
        ("the past day", TimeSpan.FromDays(1)),
        ("the past 3 days", TimeSpan.FromDays(3)),
        ("the past week", TimeSpan.FromDays(7)),
    ];
    private static readonly string[] LogSpanLabels = [.. LogSpans.Select(span => span.Label)];

    public FeedbackWindow(FeedbackSender sender, Func<PlayerFeedback> gather) : base("Send feedback###AnoMechFeedback")
    {
        this.sender = sender;
        this.gather = gather;
        Flags = ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
                | ImGuiWindowFlags.AlwaysAutoResize;
        var width = Width * ImGuiHelpers.GlobalScale;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(width, 0), MaximumSize = new Vector2(width, float.MaxValue) };
    }

    public void Dispose() => sender.Dispose();

    public void Open()
    {
        IsOpen = true;
        BringToFront();
    }

    // What was sent is done with once it's been seen; what wasn't stays to be tried again.
    public override void OnClose()
    {
        if (sender.State == FeedbackState.Sent) StartOver();
    }

    private void StartOver()
    {
        sender.Reset();
        words = "";
        withLogs = true;
        logSpan = 0;
    }

    public override void PreDraw()
        => ImGui.SetNextWindowPos(ImGui.GetMainViewport().GetCenter(), ImGuiCond.FirstUseEver, new Vector2(0.5f, 0.5f));

    public override void Draw()
    {
        OnScreen.Keep();
        switch (sender.State)
        {
            case FeedbackState.Packing:
                DrawBusy("Packing your logs...", 0f);
                break;
            case FeedbackState.Sending:
                DrawBusy("Sending...", sender.Progress);
                break;
            case FeedbackState.Sent:
                ImGui.TextColored(MultiplayerUi.GoodColor, "Sent. Thank you!");
                if (sender.ReportNumber is { } number) DrawNumber(number);
                DrawMoreInfo();
                ImGui.Spacing();
                if (ImGui.Button("Close")) IsOpen = false;
                ImGui.SameLine();
                if (ImGui.Button("Write another")) StartOver();
                break;
            default:
                DrawForm();
                break;
        }
    }

    private static void DrawNumber(string number)
    {
        ImGui.TextUnformatted($"Your report number is {number}");
        ImGui.SameLine();
        if (ImGui.SmallButton("Copy##number")) ImGui.SetClipboardText(number);
    }

    private static void DrawMoreInfo()
    {
        ImGui.Spacing();
        ImGui.Spacing();
        ImGui.TextWrapped("If you wanna share additional info, feel free to email me, open an issue on GitHub or Discord me.");
        ImGui.Spacing();
        var column = ImGui.GetCursorPosX() + ImGui.CalcTextSize("Discord").X + 2f * ImGui.GetStyle().ItemSpacing.X;
        Row("Email");
        DrawCopyable(Email);
        Row("GitHub");
        MultiplayerUi.DrawLink("Open an issue", IssuesUrl + "/new");
        ImGui.SameLine();
        ImGui.TextColored(MultiplayerUi.MutedColor, ReadByEveryone);
        Row("Discord");
        DrawCopyable(DiscordName);

        void Row(string label)
        {
            ImGui.TextColored(MultiplayerUi.MutedColor, label);
            ImGui.SameLine(column);
        }
    }

    private static void DrawCopyable(string text)
    {
        ImGui.TextUnformatted(text);
        ImGui.SameLine();
        if (ImGui.SmallButton($"Copy##{text}")) ImGui.SetClipboardText(text);
    }

    private void DrawNotSent()
    {
        ImGui.Spacing();
        MultiplayerUi.Wrapped(MultiplayerUi.BadColor, $"{sender.Failure} Nothing was sent, and your text is still here.");
        if (sender.SavedCopy is { } copy)
        {
            ImGui.Spacing();
            ImGui.TextUnformatted("You can send this file to Evernow yourself, it has everything in it:");
            ImGui.TextUnformatted(Path.GetFileName(copy));
            MultiplayerUi.DrawLink("Open the folder with the file", HostSystem.PathOnPc(copy), () => ShowFile(copy));
        }
        ImGui.Spacing();
        MultiplayerUi.DrawLink("Report it on GitHub instead", IssuesUrl);
        ImGui.SameLine();
        ImGui.TextColored(MultiplayerUi.MutedColor, ReadByEveryone);
    }

    private static void DrawContact()
    {
        ImGui.Spacing();
        ImGui.TextColored(MultiplayerUi.MutedColor, "You can also contact Evernow on Discord, or by email:");
        DrawCopyable(Email);
    }

    private void DrawBusy(string doing, float progress)
    {
        ImGui.TextUnformatted(doing);
        ImGui.ProgressBar(progress, new Vector2(-1f, 0f));
        if (ImGui.Button("Cancel")) sender.Cancel();
    }

    private void DrawForm()
    {
        if (ImGui.RadioButton("Something went wrong", issue)) issue = true;
        ImGui.SameLine();
        if (ImGui.RadioButton("I have an idea or a comment", !issue)) issue = false;
        ImGui.Spacing();
        ImGui.TextUnformatted(issue ? "What happened, and what did you expect?" : "What do you like, or what should change?");
        ImGui.InputTextMultiline("##words", ref words, FeedbackWire.MaxDescriptionLength, new Vector2(-1f, TextHeight * ImGuiHelpers.GlobalScale),
            ImGuiInputTextFlags.CallbackEdit, BreakLongLines);

        ImGui.Checkbox("Send my logs from", ref withLogs);
        ImGui.SameLine();
        ImGui.BeginDisabled(!withLogs);
        ImGui.SetNextItemWidth(LogSpanLabels.Max(label => ImGui.CalcTextSize(label).X) + 2f * ImGui.GetStyle().FramePadding.X + ImGui.GetFrameHeight());
        ImGui.Combo("##logSpan", ref logSpan, LogSpanLabels, LogSpanLabels.Length);
        ImGui.EndDisabled();
        MultiplayerUi.Wrapped(MultiplayerUi.MutedColor, InOfflineApp ? WhatTheLogsHold + AppLogsAlsoHold : WhatTheLogsHold);
        ImGui.Spacing();
        MultiplayerUi.Wrapped(MultiplayerUi.MutedColor, AlwaysSent);
        if (sender.State == FeedbackState.Failed)
        {
            DrawNotSent();
        }
        ImGui.Spacing();
        var empty = string.IsNullOrWhiteSpace(words);
        ImGui.BeginDisabled(empty);
        var size = new Vector2(140f, 32f) * ImGuiHelpers.GlobalScale;
        MainWindow.PushSemanticColors(MainWindow.StartColor);
        if (ImGui.Button("Send", size)) Send();
        MainWindow.PopSemanticColors();
        ImGui.EndDisabled();
        if (empty && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Write a few words first.");
        ImGui.SameLine();
        if (ImGui.Button("Cancel", size with { X = 90f * ImGuiHelpers.GlobalScale })) IsOpen = false;
        DrawContact();
    }

    private void Send()
    {
        var (details, logs, keepIn) = gather();
        sender.Send(new FeedbackReport(PlayerFeedback.PluginName, OfflineApp.Version ?? PluginBuildInfo.Version, issue ? "issue" : "feedback", words.Trim(), details), withLogs ? logs : null, LogSpans[logSpan].Span, keepIn);
    }

    // The box doesn't wrap by itself. Turning a space into a line break keeps the text's length, so
    // the cursor stays where it is.
    private static unsafe int BreakLongLines(ImGuiInputTextCallbackDataPtr data)
    {
        var text = new Span<byte>(data.Buf, data.BufTextLen);
        var room = Width * ImGuiHelpers.GlobalScale - 2 * (ImGui.GetStyle().WindowPadding.X + ImGui.GetStyle().FramePadding.X) - ImGui.GetStyle().ScrollbarSize;
        for (var start = 0; start < text.Length;)
        {
            var end = text[start..].IndexOf((byte)'\n') is var length and >= 0 ? start + length : text.Length;
            var line = text[start..end];
            if (ImGui.CalcTextSize(Encoding.UTF8.GetString(line)).X > room)
            {
                var space = -1;
                for (var i = 0; i < line.Length; i++)
                {
                    if (line[i] != ' ') continue;
                    if (space >= 0 && ImGui.CalcTextSize(Encoding.UTF8.GetString(line[..i])).X > room) break;
                    space = i;
                }
                if (space >= 0)
                {
                    text[start + space] = (byte)'\n';
                    data.BufDirty = true;
                    end = start + space;
                }
            }
            start = end + 1;
        }
        return 0;
    }
}
