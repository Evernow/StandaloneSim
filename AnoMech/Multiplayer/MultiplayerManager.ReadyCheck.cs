using System.Collections.Generic;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Multiplayer;

// The session runs its own ready check, the host in the server's place. A start or an answer from any
// client goes to the host, which tells everyone as the server would: who began it and who it asks
// (the starter is marked ready at once, as is every bot), then each answer, and at its time limit
// "not ready" for anyone who never gave one. In the inn, where the client may have no party to begin
// one with, the session strip begins it and a window shows it. In offline mode's stay the
// client's own ready check is the session's. In the real game the client's own always goes to the
// server untouched, and the session's shows only in the window.
public sealed partial class MultiplayerManager
{
    // The client asks for 30 s; past this the host answers "not ready" for whoever hasn't.
    public const float ReadyCheckSeconds = 35f;
    // How long the inn's window shows the result.
    public const float ReadyCheckResultSeconds = 5f;

    // Host: the running check's answers so far, and its party.
    private Dictionary<PartyRole, bool>? readyCheckAnswers;
    private List<PartyRole> readyCheckMembers = [];
    private float readyCheckOpenFor;

    // This client's check in the inn, as its window shows it.
    private InnCheck? innCheck;

    private sealed class InnCheck(PartyRole starter, IReadOnlyList<PartyRole> members)
    {
        public readonly PartyRole Starter = starter;
        public readonly IReadOnlyList<PartyRole> Members = members;
        public readonly Dictionary<PartyRole, bool> Marks = [];
        public bool Answered;
        public float OpenFor;
        public float DoneFor;
        public bool Done => Members.All(Marks.ContainsKey);
    }

    // The inn's ready check window: who began it, each seat's answer so far (null still awaited),
    // and whether it waits on this player.
    public sealed record InnReadyCheckView(PartyRole Starter, IReadOnlyList<(PartyRole Seat, bool? Ready)> Seats, bool AsksYou, bool Done);

    public InnReadyCheckView? InnReadyCheck => innCheck is not { } check ? null
        : new(check.Starter, check.Members.Select(m => (m, check.Marks.TryGetValue(m, out var r) ? r : (bool?)null)).ToList(),
            AsksYou(check), check.Done);

    // The inn's Ready check button, for a seated player.
    public bool InnReadyCheckOffered => InSession && InInn && MyClaimedRole != null;

    public void BeginInnReadyCheck()
    {
        if (InnReadyCheckOffered && innCheck == null) OnOwnReadyCheckStarted();
    }

    public void AnswerInnReadyCheck(bool ready)
    {
        if (innCheck is not { } check || !AsksYou(check)) return;
        check.Answered = true;
        OnOwnReadyCheckAnswer(ready);
    }

    private bool AsksYou(InnCheck check)
        => !check.Answered && MyClaimedRole is { } me && check.Members.Contains(me) && !check.Marks.ContainsKey(me);

    private bool InInn => !(IsHost ? HostInStay : PeerInStay);

    private void SubscribeReadyCheck()
    {
        Natives.ReadyCheck.Started += OnOwnReadyCheckStarted;
        Natives.ReadyCheck.Answered += OnOwnReadyCheckAnswer;
    }

    private void TickReadyCheck(float deltaSeconds)
    {
        Natives.ReadyCheck.Intercepting = IsOfflineMode() && InSession;
        TickInnCheck(deltaSeconds);
        if (readyCheckAnswers == null || (readyCheckOpenFor += deltaSeconds) < ReadyCheckSeconds) return;
        var unanswered = readyCheckMembers.Where(m => !readyCheckAnswers.ContainsKey(m)).ToList();
        DiagnosticLog.Info($"[Multiplayer] Ready check: {unanswered.Count} never answered.");
        foreach (var member in unanswered) HostReadyCheckAnswer(member, false);
    }

    // A check the host never finished goes once its result would have.
    private void TickInnCheck(float deltaSeconds)
    {
        if (innCheck is not { } check) return;
        check.OpenFor += deltaSeconds;
        if (check.Done) check.DoneFor += deltaSeconds;
        if (check.DoneFor >= ReadyCheckResultSeconds || check.OpenFor >= ReadyCheckSeconds + ReadyCheckResultSeconds) innCheck = null;
    }

    private void EndReadyCheck()
    {
        readyCheckAnswers = null;
        innCheck = null;
    }

    private void OnOwnReadyCheckStarted()
    {
        if (!InSession) return;
        if (!IsHost) _ = Send(new ReadyCheckRequestMessage(MyPeerId, null));
        else if (MyClaimedRole is { } role) HostReadyCheckStart(role);
    }

    private void OnOwnReadyCheckAnswer(bool ready)
    {
        if (!InSession) return;
        if (!IsHost) _ = Send(new ReadyCheckRequestMessage(MyPeerId, ready));
        else if (MyClaimedRole is { } role) HostReadyCheckAnswer(role, ready);
    }

    private void OnReadyCheckRequest(ReadyCheckRequestMessage request)
    {
        if (Session.RoleOf(request.PeerId) is not { } role) return;
        if (request.Ready is { } ready) HostReadyCheckAnswer(role, ready);
        else HostReadyCheckStart(role);
    }

    private void HostReadyCheckStart(PartyRole starter)
    {
        if (readyCheckAnswers != null)
        {
            DiagnosticLog.Info($"[Multiplayer] Ready check from {starter} refused: one is running.");
            return;
        }
        // In the inn the party is whoever took a seat; nobody stands in the others.
        var members = HostInStay ? PartyRoles() : Session.ClaimedBy.Keys.Order().ToList();
        if (!members.Contains(starter)) return;
        readyCheckAnswers = [];
        readyCheckMembers = members;
        readyCheckOpenFor = 0f;
        DiagnosticLog.Info($"[Multiplayer] Ready check begun by {starter}.");
        Tell(new ReadyCheckMessage(starter, null, members.ToArray()));
        HostReadyCheckAnswer(starter, true);
        foreach (var bot in members.Where(r => !Session.ClaimedBy.ContainsKey(r))) HostReadyCheckAnswer(bot, true);
    }

    private void HostReadyCheckAnswer(PartyRole member, bool ready)
    {
        if (readyCheckAnswers == null || !readyCheckMembers.Contains(member) || !readyCheckAnswers.TryAdd(member, ready)) return;
        Tell(new ReadyCheckMessage(member, ready));
        if (readyCheckAnswers.Count < readyCheckMembers.Count) return;
        DiagnosticLog.Info($"[Multiplayer] Ready check done: {readyCheckAnswers.Count(a => a.Value)}/{readyCheckMembers.Count} ready.");
        readyCheckAnswers = null;
    }

    private void Tell(ReadyCheckMessage message)
    {
        _ = Send(message);
        ShowReadyCheck(message);
    }

    private void ShowReadyCheck(ReadyCheckMessage message)
    {
        if (message.Ready is { } ready)
        {
            if (innCheck is { } check && check.Members.Contains(message.Member)) check.Marks[message.Member] = ready;
            else if (IsOfflineMode()) Natives.ReadyCheck.Mark(message.Member, ready);
            return;
        }
        var members = message.Members?.Where(r => System.Enum.IsDefined(r)).Distinct().ToList() ?? PartyRoles();
        // The client's own only where it holds the party, and never in the real game.
        if (IsOfflineMode() && !InInn) Natives.ReadyCheck.Open(message.Member, members);
        else innCheck = new InnCheck(message.Member, members);
    }

    // The party as this client's party list shows it.
    private static List<PartyRole> PartyRoles()
        => Plugin.Game.World.Party.AllMembers().OfType<ISimPartyMember>().Select(m => m.Role).ToList();
}
