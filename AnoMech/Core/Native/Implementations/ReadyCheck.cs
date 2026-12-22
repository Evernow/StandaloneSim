using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using Dalamud.Utility.Signatures;
using FFXIVClientStructs.FFXIV.Client.Game.Group;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using InteropGenerator.Runtime;

namespace AnoMech.Core.Native.Implementations;

// The client's same-world ready check (UNVERIFIED in game):
// - AgentReadyCheck's start checks the player may begin one, then sends the request (StartSend) and
//   shows nothing until the server's party event (kind 16) comes back to everyone, the starter too.
//   Its handler prints LogMessage 3790 to the starter, 3791 with the starter's name to the rest, then
//   calls ReceivedStart: the starter waits, everyone else is asked (SelectYesno, 30 s) when the client
//   counts itself in a party (MainGroup.MemberCount > 1).
// - An answer goes out through AnswerSend (1 ready, 0 not ready). The server's kind 17 is the whole
//   party's state, which the client writes to AgentReadyCheck's entries by party slot; once nobody is
//   still awaited it finishes the check (Complete: LogMessage 3794 with the counts), and it redraws the
//   marks (Refresh).
// Offline there is no server: the session plays its part, and the entries come from the party list
// (MainGroup, as PartyHud fills it) where the client reads InfoProxyPartyMember's. A signature a patch
// broke leaves the client's own ready check alone.
internal sealed unsafe class ReadyCheck : IReadyCheck, IDisposable
{
    private const uint YouBegan = 3790;
    private const uint SomeoneBegan = 3791;
    // The party event's check kinds: 0 a ready check, 1 the duty recorder's.
    private const int ReadyCheckKind = 0;
    private const byte ReadyAnswer = 1;

    private delegate byte StartSendDelegate(nint unused);
    private delegate byte AnswerSendDelegate(InfoProxyPartyMember* proxy, int kind, byte answer);
    private delegate void ReceivedStartDelegate(InfoProxyPartyMember* proxy, byte isSelf, ulong starterContentId, byte kind);
    private delegate void CompleteDelegate(AgentReadyCheck* agent);
    private delegate void RefreshDelegate(AgentReadyCheck* agent, byte redraw);

    [Signature("40 53 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 70 0F 00 00 48 8B 0D ?? ?? ?? ?? E8 ?? ?? ?? ?? 48 8B D8 48 85 C0 74 4D",
        DetourName = nameof(StartSendDetour), Fallibility = Fallibility.Fallible)]
    private Hook<StartSendDelegate>? startSendHook = null;

    [Signature("48 89 5C 24 08 48 89 74 24 10 57 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 70 0F 00 00 48 8B 0D ?? ?? ?? ?? 41 0F B6 F8",
        DetourName = nameof(AnswerSendDetour), Fallibility = Fallibility.Fallible)]
    private Hook<AnswerSendDelegate>? answerSendHook = null;

    [Signature("48 89 5C 24 08 48 89 6C 24 10 48 89 74 24 18 57 48 83 EC 20 48 8B F9 41 0F B6 F1", Fallibility = Fallibility.Fallible)]
    private ReceivedStartDelegate? receivedStart = null;

    [Signature("40 53 48 83 EC 50 80 B9 C3 03 00 00 00", Fallibility = Fallibility.Fallible)]
    private CompleteDelegate? complete = null;

    [Signature("48 89 5C 24 10 48 89 74 24 18 57 48 81 EC ?? ?? ?? ?? 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 84 24 A0 0F 00 00", Fallibility = Fallibility.Fallible)]
    private RefreshDelegate? refresh = null;

    // The content ids of the check's party, as Open found them, while it runs.
    private readonly List<ulong> members = [];
    private bool open;

    public ReadyCheck(IGameInteropProvider interop)
    {
        interop.InitializeFromAttributes(this);
        if (startSendHook == null || answerSendHook == null || receivedStart == null || complete == null || refresh == null)
        {
            DiagnosticLog.Warn("[ReadyCheck] A ready check signature wasn't found; offline multiplayer leaves ready checks to the client.");
            startSendHook?.Dispose();
            answerSendHook?.Dispose();
            startSendHook = null;
            answerSendHook = null;
            receivedStart = null;
            complete = null;
            refresh = null;
            return;
        }
        startSendHook.Enable();
        answerSendHook.Enable();
    }

    public bool Intercepting { get; set; }

    public event Action? Started;
    public event Action<bool>? Answered;

    private byte StartSendDetour(nint unused)
    {
        if (!Intercepting) return startSendHook!.Original(unused);
        DiagnosticLog.Info("[ReadyCheck] The player began a ready check.");
        Started?.Invoke();
        return 1;
    }

    private byte AnswerSendDetour(InfoProxyPartyMember* proxy, int kind, byte answer)
    {
        if (!Intercepting || kind != ReadyCheckKind) return answerSendHook!.Original(proxy, kind, answer);
        DiagnosticLog.Info($"[ReadyCheck] The player answered {(answer == ReadyAnswer ? "ready" : "not ready")}.");
        Answered?.Invoke(answer == ReadyAnswer);
        return 1;
    }

    public void Open(PartyRole starter, IReadOnlyList<PartyRole> roles)
    {
        var proxy = InfoProxyPartyMember.Instance();
        var agent = AgentReadyCheck.Instance();
        var log = RaptureLogModule.Instance();
        var begun = Slot(starter);
        if (receivedStart == null || proxy == null || agent == null || log == null || begun == null) return;
        members.Clear();
        foreach (var role in roles)
        {
            var slot = Slot(role);
            if (slot != null) members.Add(slot->ContentId);
        }
        var self = Plugin.Game?.World.Party.PlayerRole == starter;
        if (self)
            log->ShowLogMessage(YouBegan);
        else
            fixed (byte* name = begun->Name)
                log->ShowLogMessageSourceTarget(SomeoneBegan, new CStringPointer(null), 0xFF, new CStringPointer(name), begun->Sex, 0, begun->HomeWorld);
        receivedStart(proxy, (byte)(self ? 1 : 0), begun->ContentId, ReadyCheckKind);
        open = true;
        foreach (var contentId in members) SetStatus(agent, contentId, ReadyCheckStatus.AwaitingResponse);
        refresh!(agent, 1);
    }

    public void Mark(PartyRole member, bool ready)
    {
        var agent = AgentReadyCheck.Instance();
        var slot = Slot(member);
        if (!open || complete == null || agent == null || slot == null) return;
        SetStatus(agent, slot->ContentId, ready ? ReadyCheckStatus.Ready : ReadyCheckStatus.NotReady);
        var awaited = false;
        foreach (var entry in agent->ReadyCheckEntries)
            if (members.Contains(entry.ContentId) && entry.Status == ReadyCheckStatus.AwaitingResponse) awaited = true;
        if (!awaited)
        {
            complete(agent);
            open = false;
        }
        refresh!(agent, 1);
    }

    // As the client's own: the member's entry, or the first free one.
    private static void SetStatus(AgentReadyCheck* agent, ulong contentId, ReadyCheckStatus status)
    {
        var entries = agent->ReadyCheckEntries;
        for (var i = 0; i < entries.Length; i++)
        {
            if (entries[i].ContentId != contentId && entries[i].ContentId != 0) continue;
            entries[i].ContentId = contentId;
            entries[i].Status = status;
            return;
        }
    }

    // The party list's slot for the sim's member in that seat.
    private static PartyMember* Slot(PartyRole role)
    {
        var group = GroupManager.Instance();
        if (group == null || Plugin.Game?.World.Party.Get(role) is not { EntityId: not 0 } member) return null;
        for (var i = 0; i < group->MainGroup.MemberCount; i++)
        {
            ref var slot = ref group->MainGroup.PartyMembers[i];
            if (slot.EntityId == member.EntityId) return (PartyMember*)Unsafe.AsPointer(ref slot);
        }
        return null;
    }

    public void Dispose()
    {
        startSendHook?.Dispose();
        answerSendHook?.Dispose();
    }
}
