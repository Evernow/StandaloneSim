using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Game;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Client.UI.Shell;
using FFXIVClientStructs.FFXIV.Component.GUI;
using FFXIVClientStructs.FFXIV.Component.Shell;
using Lumina.Excel.Sheets;

namespace AnoMech.Core.Native.Implementations;

// Every chat box entry, plain text and commands alike, goes through ShellCommandModule's
// ExecuteCommandInner; a party line claimed there never reaches the network. Each tab of the chat
// log has a bitset on RaptureLogModule of the log kinds it hides, which LogFilterConfig rebuilds
// from the saved filters on every change; the bitset and a tab's name are never written back.
internal sealed unsafe class Chat : IChat, IChatTabs, IDisposable
{
    // RaptureLogModule: set a log kind's bit in a tab's bitset, which hides it; clear it; clear all.
    private const string HideKindSignature = "48 63 C2 4C 69 C8 ?? ?? ?? ?? 4C 03 C9 41 0F B7 C8 8B D1 83 E1 1F 48 C1 EA 05 49 8B 81 ?? ?? ?? ?? 4C 8D 04 90 B8 01 00 00 00 D3 E0 41 09 00";
    private const string ShowKindSignature = "48 63 C2 4C 69 C8 ?? ?? ?? ?? 4C 03 C9 41 0F B7 C8 8B D1 83 E1 1F 48 C1 EA 05 49 8B 81 ?? ?? ?? ?? 4C 8D 04 90 B8 01 00 00 00 D3 E0 F7 D0 41 21 00";
    private const string ClearKindsSignature = "40 53 48 83 EC 20 48 63 C2 33 D2 48 69 D8 ?? ?? ?? ?? 48 03 D9 44 8B 83 ?? ?? ?? ?? 48 8B 8B ?? ?? ?? ?? 41 0F BA F0 1F 49 C1 E0 02 E8";
    // LogFilterConfig: every tab's bitset from the saved filters.
    private const string RebuildTabsSignature = "48 89 5C 24 18 48 89 6C 24 20 48 89 4C 24 08 56 57 41 54 41 56 41 57 48 83 EC 40 45 33 E4 4C 8B F9 44 89 A1 ?? ?? ?? ?? 4C 39 A1 ?? ?? ?? ?? 0F";
    private const int Tabs = 4;
    // The chat window's refresh for a tab's name: the values it takes and where each goes.
    private const int RefreshValues = 49;
    private const uint TabNameRefresh = 3;
    private const int TabNameValue = 33;
    private const int TabIndexValue = 34;
    // ChangeChatChannel's linkshell and cross-world linkshell ranges.
    private const int FirstLinkshell = 0x13;
    private const int FirstCrossWorldLinkshell = 9;
    private const int LastCrossWorldLinkshell = 16;
    private const int TellChannel = 0;

    private delegate void KindDelegate(RaptureLogModule* module, int tab, ushort kind);
    private delegate void ClearKindsDelegate(RaptureLogModule* module, int tab);
    private delegate void RebuildTabsDelegate(LogFilterConfig* config);

    private readonly Hook<ShellCommandModule.Delegates.ExecuteCommandInner>? commandHook;
    private readonly Hook<RebuildTabsDelegate>? rebuildHook;
    private readonly KindDelegate? hideKind;
    private readonly KindDelegate? showKind;
    private readonly ClearKindsDelegate? clearKinds;
    private readonly IReadOnlySet<string> partyCommands;
    private readonly List<string> own = [];
    private readonly LentChatTab lent;

    private bool claimed;
    private int channelBefore;
    private uint chatWindow;
    private int loggedChannel;
    private int? loggedLentTab;
    private int? loggedOpenTab;

    public Chat()
    {
        lent = new LentChatTab(this);
        partyCommands = PartyCommands();
        try
        {
            hideKind = Marshal<KindDelegate>(Plugin.SigScanner.ScanText(HideKindSignature));
            showKind = Marshal<KindDelegate>(Plugin.SigScanner.ScanText(ShowKindSignature));
            clearKinds = Marshal<ClearKindsDelegate>(Plugin.SigScanner.ScanText(ClearKindsSignature));
            rebuildHook = Plugin.GameInterop.HookFromAddress<RebuildTabsDelegate>(Plugin.SigScanner.ScanText(RebuildTabsSignature), RebuildDetour);
            commandHook = Plugin.GameInterop.HookFromAddress<ShellCommandModule.Delegates.ExecuteCommandInner>(
                ShellCommandModule.Addresses.ExecuteCommandInner.Value, CommandDetour);
            rebuildHook.Enable();
            commandHook.Enable();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Chat] Multiplayer chat unavailable: {e.Message}");
        }
    }

    private static T Marshal<T>(nint address) where T : Delegate => System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<T>(address);

    // The party command's names in the client's language and in English: /p and /party here.
    private static HashSet<string> PartyCommands()
    {
        var names = new List<string> { "/p", "/party" };
        try
        {
            var english = Plugin.DataManager.GetExcelSheet<TextCommand>(ClientLanguage.English);
            var row = english.FirstOrDefault(r => r.Command.ExtractText() == "/party");
            if (row.RowId != 0 && Plugin.DataManager.GetExcelSheet<TextCommand>().GetRowOrDefault(row.RowId) is { } local)
                names.AddRange(new[] { local.Command, local.ShortCommand, local.Alias, local.ShortAlias }.Select(s => s.ExtractText()).Where(s => s.StartsWith('/')));
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Chat] Reading the party command's names threw: {e.Message}");
        }
        return ChatLines.Commands(names);
    }

    public bool Claim(bool on)
    {
        if (on == claimed) return claimed;
        if (commandHook == null || rebuildHook == null || hideKind == null || showKind == null || clearKinds == null) return false;
        var shell = RaptureShellModule.Instance();
        var log = RaptureLogModule.Instance();
        if (!on) claimed = false;
        if (shell == null || log == null) return false;
        if (on)
        {
            channelBefore = shell->ChatType;
            claimed = true;
            chatWindow = ChatWindow() is var window && window != null ? window->Id : 0u;
            loggedOpenTab = Open;
            var names = string.Join(", ", Enumerable.Range(0, Tabs).Select(tab => $"\"{Name(tab)}\""));
            lent.Lend();
            loggedLentTab = lent.Tab;
            ChangeChannel(shell, ChatLines.PartyChannel);
            loggedChannel = shell->ChatType;
            DiagnosticLog.Info($"[Chat] Multiplayer chat on (channel {channelBefore} -> {loggedChannel}; tabs {names}, open {Shown(loggedOpenTab)}, took {Shown(loggedLentTab)}).");
            return true;
        }
        lent.GiveBack();
        if (shell->ChatType == ChatLines.PartyChannel && channelBefore != ChatLines.PartyChannel) ChangeChannel(shell, channelBefore);
        DiagnosticLog.Info("[Chat] Multiplayer chat off.");
        return false;
    }

    public IReadOnlyList<string> TakeOwnLines()
    {
        if (claimed) KeepLent();
        if (own.Count == 0) return [];
        var taken = own.ToArray();
        own.Clear();
        return taken;
    }

    private void KeepLent()
    {
        var shell = RaptureShellModule.Instance();
        if (shell == null || RaptureLogModule.Instance() == null) return;
        lent.Keep();
        // The chat window goes to the saved channel each time it opens.
        if (ChatWindow() is var window && window != null && window->Id != chatWindow)
        {
            chatWindow = window->Id;
            lent.WindowOpened();
            ChangeChannel(shell, ChatLines.PartyChannel);
        }
        if (Open != loggedOpenTab || lent.Tab != loggedLentTab)
        {
            DiagnosticLog.Info($"[Chat] Open tab {Shown(loggedOpenTab)} -> {Shown(Open)}, Multiplayer chat in {Shown(loggedLentTab)} -> {Shown(lent.Tab)}.");
            (loggedOpenTab, loggedLentTab) = (Open, lent.Tab);
        }
        if (shell->ChatType == loggedChannel) return;
        DiagnosticLog.Info($"[Chat] Chat box channel {loggedChannel} -> {shell->ChatType}.");
        loggedChannel = shell->ChatType;
    }

    private static string Shown(int? tab) => tab is { } shown ? $"{shown + 1}" : "none";

    // Once it shows a tab: a new window has none yet.
    private static AddonChatLog* ChatWindow()
    {
        var agents = AgentModule.Instance();
        var agent = agents != null ? agents->GetAgentByInternalId(AgentId.ChatLog) : null;
        var units = RaptureAtkUnitManager.Instance();
        if (agent == null || units == null || agent->GetAddonId() is not (> 0 and var id)) return null;
        var window = (AddonChatLog*)units->GetAddonById((ushort)id);
        return window != null && window->IsReady && window->TabIndex < Tabs ? window : null;
    }

    public int? Open => ChatWindow() is var window && window != null ? window->TabIndex : null;

    public string Name(int tab) => RaptureLogModule.Instance()->GetTabName(tab)->ToString();

    // The window keeps its own copy of the name and only takes a new one from a refresh.
    public void Rename(int tab, string name)
    {
        var log = RaptureLogModule.Instance();
        var text = Utf8String.FromString(name);
        log->SetTabName(tab, text);
        text->Dtor(true);
        var window = ChatWindow();
        var atk = RaptureAtkModule.Instance();
        if (window == null || atk == null) return;
        var values = stackalloc AtkValue[RefreshValues];
        new Span<AtkValue>(values, RefreshValues).Clear();
        values[0].SetUInt(TabNameRefresh);
        values[TabNameValue].SetString(log->GetTabName(tab)->StringPtr);
        values[TabIndexValue].SetUInt((uint)tab);
        atk->RefreshAddon(window->Id, RefreshValues, values);
    }

    public void ShowPartyOnly(int tab)
    {
        var log = RaptureLogModule.Instance();
        clearKinds!(log, tab);
        ChatLines.FilterToParty(kind => hideKind!(log, tab, kind), kind => showKind!(log, tab, kind));
        log->ChatTabIsPendingReload[tab] = true;
    }

    public void ShowSaved(int tab)
    {
        var config = LogFilterConfig.Instance();
        if (config != null) rebuildHook!.Original(config);
        RaptureLogModule.Instance()->ChatTabIsPendingReload[tab] = true;
    }

    public void Print(string sender, string text)
        => Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.Party, Name = new SeString(new Dalamud.Game.Text.SeStringHandling.Payloads.TextPayload(sender)), Message = text });

    private void CommandDetour(ShellCommandModule* module, Utf8String* command, UIModule* uiModule)
    {
        try
        {
            var shell = RaptureShellModule.Instance();
            if (claimed && command != null && shell != null
                && ChatLines.PartyText(command->ToString(), shell->ChatType == ChatLines.PartyChannel, partyCommands) is { } text)
            {
                own.Add(text);
                return;
            }
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Chat] Reading a chat box entry threw: {e.Message}");
            if (claimed) return;
        }
        commandHook!.Original(module, command, uiModule);
    }

    private void RebuildDetour(LogFilterConfig* config)
    {
        rebuildHook!.Original(config);
        if (claimed && lent.Tab is { } tab && RaptureLogModule.Instance() != null) ShowPartyOnly(tab);
    }

    // A linkshell's channel goes by its index; a tell keeps the module's own target. setChatType
    // false: true also writes the channel to the character's saved settings.
    private static void ChangeChannel(RaptureShellModule* shell, int channel)
    {
        var target = Utf8String.FromString("");
        var (kind, index) = channel >= FirstLinkshell ? (FirstLinkshell, channel - FirstLinkshell)
            : channel is >= FirstCrossWorldLinkshell and <= LastCrossWorldLinkshell ? (FirstCrossWorldLinkshell, channel - FirstCrossWorldLinkshell)
            : (channel, 0);
        shell->ChangeChatChannel(kind, (uint)index, channel == TellChannel ? &shell->TellName : target, false);
        target->Dtor(true);
    }

    public void Dispose()
    {
        if (claimed) Claim(false);
        commandHook?.Dispose();
        rebuildHook?.Dispose();
    }
}
