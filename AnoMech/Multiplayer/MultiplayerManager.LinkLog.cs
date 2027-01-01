using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Multiplayer;

public sealed partial class MultiplayerManager
{
    // ---- For the log: how the connection does, and what the lobby is set to ----

    private const float LinkLogSeconds = 10f;
    private const long BehindMs = 1000;
    private const long StuckSendMs = 500;

    private float sinceLinkLog;
    private int linkFrames;
    private float longestLinkFrame;
    private readonly Dictionary<Guid, int> takenFrom = new();
    private long longestTakeWaitMs;
    private int repeatRequestsIgnored;

    private void TickLinkLog(float deltaSeconds)
    {
        LogLobbyIfChanged(deltaSeconds);
        LogStuckPose();
        linkFrames++;
        longestLinkFrame = Math.Max(longestLinkFrame, deltaSeconds);
        sinceLinkLog += deltaSeconds;
        if (!running || relay is not { IsConnected: true })
        {
            if (sinceLinkLog >= LinkLogSeconds) StartLinkLogOver();
            return;
        }
        if (sinceLinkLog >= (SomeoneIsBehind() ? PingIntervalSeconds : LinkLogSeconds)) LogLink();
    }

    private bool SomeoneIsBehind()
        => IsHost ? PeersPlaying().Any(id => PingsBehindMs(id) > BehindMs) : SecondsSinceHostMessage * 1000f > BehindMs;

    // Everyone's part in it, at the moment something goes wrong too.
    internal void LogLink()
    {
        if (!running || relay is not { } link || sinceLinkLog <= 0f) return;
        string From(Guid id) => $"{takenFrom.GetValueOrDefault(id) / sinceLinkLog:F0} messages/s";
        var others = IsHost
            ? string.Join(", ", Session.ClaimedBy.Where(c => c.Value != MyPeerId).Select(c =>
                $"{c.Key} {PingsBehindMs(c.Value) / 1000f:F1} s behind{(peerLatencyMs.TryGetValue(c.Value, out var ms) ? $", {ms:F0} ms" : "")}, {From(c.Value)}"))
            : $"host heard {SecondsSinceHostMessage:F1} s ago, {From(Session.HostId)}";
        var traffic = RelayStats.Current;
        var parts = new List<string>
        {
            others,
            $"{traffic.ReceivedBytesPerSecond / 1024} KB/s in, {traffic.SentBytesPerSecond / 1024} KB/s out, largest message sent {traffic.LargestMessageBytes / 1024f:F1} KB",
            LinkDiagnostics(link),
            $"a message waited {longestTakeWaitMs} ms at most for its frame",
            repeatRequestsIgnored > 0 ? $"{repeatRequestsIgnored} repeated requests left alone" : "",
            $"frames {sinceLinkLog / Math.Max(linkFrames, 1) * 1000f:F1} ms on average, {longestLinkFrame * 1000f:F0} ms the longest",
        };
        DiagnosticLog.Info($"[Multiplayer] Connection over {sinceLinkLog:F0} s: {string.Join("; ", parts.Where(part => part.Length > 0))}.");
        StartLinkLogOver();
    }

    private void StartLinkLogOver()
    {
        (sinceLinkLog, linkFrames, longestLinkFrame, longestTakeWaitMs, repeatRequestsIgnored) = (0f, 0, 0f, 0, 0);
        takenFrom.Clear();
    }

    private void NoteTaken(Guid sender, long arrivedAt)
    {
        takenFrom[sender] = takenFrom.GetValueOrDefault(sender) + 1;
        longestTakeWaitMs = Math.Max(longestTakeWaitMs, (long)Time.GetElapsedTime(arrivedAt).TotalMilliseconds);
    }

    private void NoteResend(Guid asker, long from, IReadOnlyList<MpMessage> again)
    {
        if (again.Count == 0) repeatRequestsIgnored++;
        else DiagnosticLog.Info($"[Multiplayer] {(Session.RoleOf(asker) is { } seat ? $"{seat}" : Session.NameOf(asker))} missed messages from #{from} on: sending {again.Count} again.");
    }

    // A guest's own upload: one position that won't leave holds back every later one.
    private bool poseStuck;

    private void LogStuckPose()
    {
        var waiting = pendingSelfPoseSend is { IsCompleted: false };
        if (waiting && !poseStuck && NowMs - lastSelfPoseMs > StuckSendMs)
        {
            poseStuck = true;
            DiagnosticLog.Info($"[Multiplayer] A position has been waiting to leave for over {StuckSendMs} ms.");
        }
        else if (!waiting && poseStuck)
        {
            poseStuck = false;
            DiagnosticLog.Info($"[Multiplayer] That position left after at most {(NowMs - lastSelfPoseMs) / 1000f:F1} s.");
        }
    }

    private const float LobbyLogSeconds = 1f;
    private float sinceLobbyLog;
    private string? loggedLobby;

    // Seats, picks and the host's settings, whoever changed them; as a guest's client has them too.
    private void LogLobbyIfChanged(float deltaSeconds)
    {
        if (!InSession)
        {
            loggedLobby = null;
            return;
        }
        if ((sinceLobbyLog += deltaSeconds) < LobbyLogSeconds) return;
        sinceLobbyLog = 0f;
        var scenarios = Plugin.Game.Catalog.Scenarios;
        var scenario = NetGuard.InRange(Session.ScenarioIndex, scenarios.Count) ? scenarios[Session.ScenarioIndex] : null;
        var strat = scenario != null && NetGuard.InRange(Session.SelectedAi, scenario.AiStrats.Count) ? scenario.AiStrats[Session.SelectedAi].Name : "none";
        var seats = Session.ClaimedBy.OrderBy(c => c.Key).Select(c => $"{c.Key} {Session.NameOf(c.Value)}{(c.Value == Session.HostId ? " (host)" : "")}");
        var lobby = $"{scenario?.FullName() ?? "no scenario"}, strat {strat}, waymarks {Session.SelectedWaymark}; seats: {string.Join(", ", seats)}; "
                    + $"own actions resolved {(Session.ResolveOwnActions ? "on" : "off")}, tank mitigation {(Session.RequireTankMitigation ? "needed" : "not needed")}, mit plan {Session.MitPlanMode}"
                    + $"{(Session.ScenarioSettings.Count > 0 ? $"; {string.Join("; ", Session.ScenarioSettings)}" : "")}";
        if (lobby == loggedLobby) return;
        loggedLobby = lobby;
        DiagnosticLog.Info($"[Multiplayer] Lobby: {lobby}.");
    }
}
